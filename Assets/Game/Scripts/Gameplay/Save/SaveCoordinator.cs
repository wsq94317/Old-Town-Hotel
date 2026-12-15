using UnityEngine;

// Gathers state from the economy + renovation systems into a GameState, autosaves
// on day-end, and loads on boot. v1: single slot, economy progression only.
[DisallowMultipleComponent]
public sealed class SaveCoordinator : MonoBehaviour
{
    [SerializeField] private EconomySystem economy;
    [SerializeField] private RenovationSystem renovation;
    [SerializeField] private Room2DDemoDayController dayController;
    [SerializeField] private Room2DPrototypeDemandLoop demandLoop;
    private BreakdownSystem _breakdowns; // v2 经理场景才有；v1 场景为 null
    private GameState _lastLoaded;       // 本场景缺席的系统，其存档段落原样带过（防 v1 场景日结清掉 v2 数据）
    [SerializeField] private bool autoLoadOnStart = true;
    [SerializeField] private bool autoSaveOnDayEnd = true;
    public GameState LastLoaded => _lastLoaded;
    private string _savedAt;
    private bool _saveFailed;
    private int _unreadableSlot;
    public bool CanWriteActiveSlot => _unreadableSlot != SaveSlots.ActiveSlot;
    public bool HasSaveStatus => !CanWriteActiveSlot || _saveFailed || _savedAt != null;
    public string StatusText => !CanWriteActiveSlot
        ? (GameText.UseChinese ? "无法读取存档，已暂停保存。请切换槽位。" : "Unreadable save. Saving paused. Switch slots.")
        : _saveFailed
        ? (GameText.UseChinese ? "保存失败，请检查存储空间并重试。" : "Save failed. Check storage and retry.")
        : _savedAt != null
            ? (GameText.UseChinese ? "已保存至槽位 " : "Saved to slot ") + _savedAt
            : (GameText.UseChinese ? "日结和切到后台时自动保存，也可随时手动保存。"
                : "Autosaves at day end and in the background. You can also save manually.");
    private bool _saveAfterSettlement;
    public void RequestProgressAutosave()
    {
        if (autoSaveOnDayEnd) _saveAfterSettlement = true;
    }

    private void LateUpdate()
    {
        if (!_saveAfterSettlement || (_simBridge != null && _simBridge.Sim == null)) return;
        _saveAfterSettlement = false;
        SaveGame(); // All day-end listeners, including the Sim host, have finished.
    }

    private long _pauseUtcTicks;
    private float _timeScaleBeforePause = 1f;
    private void OnApplicationPause(bool paused)
    {
        if (_simBridge == null || _simBridge.Sim == null) return;
        if (paused) {
            _pauseUtcTicks = System.DateTime.UtcNow.Ticks;
            _simBridge.IsSuspended = true;
            _timeScaleBeforePause = Time.timeScale;
            Time.timeScale = 0f;
            SaveGame();
        }
        else if (_pauseUtcTicks > 0) {
            double elapsed = (System.DateTime.UtcNow.Ticks - _pauseUtcTicks) / (double)System.TimeSpan.TicksPerSecond;
            _pauseUtcTicks = 0;
            _simBridge.ApplyElapsedDelegation(elapsed);
            _simBridge.IsSuspended = false;
            Time.timeScale = _timeScaleBeforePause;
            SaveGame();
        }
    }

    private void OnApplicationQuit()
    {
#if !UNITY_EDITOR
        if (_pauseUtcTicks == 0 && _simBridge != null && _simBridge.Sim != null) SaveGame();
#endif
    }

    private void Awake()
    {
        if (economy == null) economy = FindFirstObjectByType<EconomySystem>();
        if (renovation == null) renovation = FindFirstObjectByType<RenovationSystem>();
        if (dayController == null) dayController = FindFirstObjectByType<Room2DDemoDayController>();
        if (demandLoop == null) demandLoop = FindFirstObjectByType<Room2DPrototypeDemandLoop>();
        _breakdowns = FindFirstObjectByType<BreakdownSystem>();
        _simBridge = FindFirstObjectByType<HotelSimSceneBridge>();

        // 老的单槽存档搬进 1 号槽（只在 1 号槽空着时搬）——加槽位不能让老玩家丢进度
        IncidentDailyBudget.RestoreFrom(null);
        SaveSlots.MigrateLegacySlotIfNeeded();
        SaveSlots.SelectOnStartup();
    }

    private HotelSimSceneBridge _simBridge;
    private bool _worldPrepared;
    private GameState _preparedSave;

    // sceneLoaded precedes Start. Decide the geometry here, then apply the same
    // snapshot after the world and its navigation mesh have been built.
    internal HotelScale PrepareWorld()
    {
        _worldPrepared = true;
        var fresh = SaveSlots.ConsumeNewHotel();
        int requested = SaveSlots.ConsumePendingLoad();
        if (SaveSlots.IsValid(requested)) SaveSlots.SetActiveSlot(requested);
        if (!fresh.HasValue && (SaveSlots.IsValid(requested) || autoLoadOnStart) && SaveService.HasSave())
        {
            _preparedSave = SaveService.Load();
            if (_preparedSave == null) _unreadableSlot = SaveSlots.ActiveSlot;
        }
        if (_preparedSave != null)
        {
            if (SaveSlots.IsValid(requested)) SaveSlots.RememberSelectedHotel();
            return HotelGrowth.FromSave(_preparedSave.sim);
        }

        var scale = fresh ?? SaveSlots.DefaultStart;
        // Even an unopened slot needs fresh static state after a scene reload.
        HotelSessionState.Current = new HotelPresentationState();
        ManagerReputation.ResetForNewGame();
        FacilitySystem.ResetForNewGame();
        HotelEmpireProgress.ResetForNewGame();
        // Only an explicit request to start over can replace the previous slot.
        if (fresh.HasValue) _saveAfterSettlement = true;
        if (scale == HotelScale.LaneInn && economy != null)
            economy.BeginInn(HotelGrowth.StartingLoan);
        return scale;
    }

    // Subscribe in Start so RenovationSystem (subscribes in Awake) ticks the day
    // BEFORE we capture — the autosave then reflects post-tick tiers.
    private void Start()
    {
        if (dayController != null) dayController.OnDaySettled += HandleDaySettled;

        if (_worldPrepared)
        {
            if (_preparedSave != null) RestoreGame(_preparedSave);
            _preparedSave = null;
            return;
        }

        // 玩家在存档界面点了"读取 2 号槽"→ 场景重载 → 现在把意向消费掉。
        // 读档必须走重载：第 12 天读第 3 天的档，场上有走到一半的客人、在途的
        // 施工单、正在打扫的管家——逐个系统改回去不可能改干净（见 SaveSlots 注释）。
        int requested = SaveSlots.ConsumePendingLoad();
        if (SaveSlots.IsValid(requested))
        {
            SaveSlots.SetActiveSlot(requested);
            LoadGame();
            return;
        }

        if (autoLoadOnStart && SaveService.HasSave()) LoadGame();
    }

    private bool _roomsSynced;

    // 装修表对齐场景真实房号（v2 房号 2xx/3xx 而序列化默认 101-108；读档也可能带来
    // 别的场景的号）。放首帧 Update：Start 时 demandLoop.rooms 可能还没填（时序坑）。
    private void Update()
    {
        if (_roomsSynced || renovation == null || demandLoop == null || demandLoop.rooms == null) return;
        var numbers = new System.Collections.Generic.List<int>();
        foreach (var r in demandLoop.rooms) if (r != null) numbers.Add(r.roomNumber);
        if (numbers.Count == 0) return; // 还没填好，下帧再试
        numbers.Sort();
        renovation.SyncRooms(numbers);
        _roomsSynced = true;
    }

    private void OnDestroy()
    {
        if (dayController != null) dayController.OnDaySettled -= HandleDaySettled;
    }

    public GameState Capture()
    {
        var gs = new GameState();
        gs.presentation = HotelSessionState.Current;
        gs.presentation.layoutRevision = HotelFloorPlan.Revision;
        FindFirstObjectByType<ManagerCameraRig>()?.CaptureView(gs.presentation);
        var manager = FindFirstObjectByType<ManagerController>();
        if (manager != null) {
            gs.presentation.hasManagerPosition = true;
            gs.presentation.managerX = manager.transform.position.x;
            gs.presentation.managerY = manager.transform.position.y;
            gs.presentation.managerZ = manager.transform.position.z;
        }
        if (economy != null) gs.economy = economy.CaptureState();
        if (renovation != null) gs.renovation = renovation.CaptureState();
        gs.progress.day = dayController != null ? dayController.CurrentDay : 0;
        gs.progress.satisfaction = demandLoop != null ? demandLoop.prototypeSatisfactionScore : 0;
        gs.rooms = demandLoop != null ? demandLoop.CaptureOccupancy() : new RoomsState();
        // v3 世界层：设施解锁 / 威望 / 胶带复发 / 锁房
        FacilitySystem.CaptureTo(gs.world);
        HotelEmpireProgress.CaptureTo(gs.world);
        IncidentDailyBudget.CaptureTo(gs.world);
        var dailyEvents = FindFirstObjectByType<DailyEventInteraction>();
        if (dailyEvents != null) gs.world.serviceCall = dailyEvents.Today;
        FindFirstObjectByType<TaskDispatcher>()?.CaptureTo(gs.world);
        gs.world.prestige = ManagerReputation.Prestige;

        // **模拟内核**（v4-v7 的 sim 段）。以前这一段从来没被写过——SimState 结构
        // 完整、HotelSim.CaptureTo 也写好了，但**没有人调用它**。于是家具、预订簿、
        // 在途施工单、仓库、工资账、信用……读档一律回到出厂状态。
        // 玩家自建酒店（改墙/摆家具）的前提就是它：改完一读档全没，功能等于假的。
        if (_simBridge != null && _simBridge.Sim != null)
        {
            _simBridge.Sim.CaptureTo(gs.sim);
            if (!_simBridge.AwaitingMorningReport && !_simBridge.NeedsBeginDay)
            {
                FindFirstObjectByType<TaskDispatcher>()?.CaptureServiceWorkers(gs.rooms,_simBridge);
                FindFirstObjectByType<StaffAgentSpawner>()?.CapturePosts(gs.world,_simBridge);
            }
            gs.delegationReport = _simBridge.LastDelegation;
            gs.resumeWorld = true;
            gs.awaitingMorningReport = _simBridge.AwaitingMorningReport;
            gs.needsBeginDay = _simBridge.NeedsBeginDay;
            gs.lastInterestAccrued = _simBridge.LastInterestAccrued;
            gs.lastFacilityUpkeep = _simBridge.LastFacilityUpkeep;
            gs.progress.day = gs.sim.day;
            gs.sim.lastRealUtcTicks = System.DateTime.UtcNow.Ticks;
        }
        else if (_lastLoaded != null && _lastLoaded.sim != null)
        {
            // 本场景没有桥（v1 原型场景）：把读进来的 sim 段原样带过，
            // 别用空表覆盖掉经理模式的进度（同 world 段的处理）
            gs.sim = _lastLoaded.sim;
        }
        if (_breakdowns != null) _breakdowns.CaptureTo(gs.world);
        else if (_lastLoaded != null && _lastLoaded.world != null)
        {
            // 本场景没有损坏系统（v1 原型场景）：把读进来的跨日数据原样带过，别用空表覆盖
            gs.world.tapedBreakdowns = _lastLoaded.world.tapedBreakdowns;
            gs.world.lockedRooms = _lastLoaded.world.lockedRooms;
        }
        return gs;
    }

    private bool _switchingHotel;

    // Only the scene owning this hotel may publish a larger inventory. Both a late
    // autosave and a quit during the scene switch could write the old ledger back.
    public bool TrySaveExpansion(HotelScale destination)
    {
        var sim = _simBridge != null ? _simBridge.Sim : null;
        if (_switchingHotel || !CanWriteActiveSlot || sim == null || sim.Scale != HotelFloorPlan.Scale
            || !sim.TryPrepareExpansion(destination, out var moved)
            || HotelGrowth.FromSave(moved) != destination) return false;
        try
        {
            var checkpoint = Capture();
            if (checkpoint.sim == null || HotelGrowth.FromSave(checkpoint.sim) != sim.Scale) return false;
            string backup = SaveService.ArchivePath(SaveSlots.ActiveSlot);
            SaveService.SaveTo(backup, checkpoint);
            var original = SaveService.LoadFrom(backup);
            if (original == null || HotelGrowth.FromSave(original.sim) != sim.Scale) return false;

            moved.lastRealUtcTicks = checkpoint.sim.lastRealUtcTicks;
            checkpoint.sim = moved;
            // Keep camera mode and preferences, reset coordinates on different geometry.
            checkpoint.presentation = original.presentation ?? new HotelPresentationState();
            checkpoint.presentation.hasCameraView = false;
            checkpoint.presentation.hasManagerPosition = false;
            SaveService.Save(checkpoint);
            BeginHotelSwitch();
            SaveSlots.RequestLoad(SaveSlots.ActiveSlot);
            return true;
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("Unable to save the expansion. " + ex.Message);
            return false;
        }
    }

    public void BeginHotelSwitch()
    {
        _switchingHotel = true;
        _saveAfterSettlement = false;
    }

    public void SaveGame()
    {
        if (_switchingHotel || !CanWriteActiveSlot) return;
        try
        {
            SaveService.Save(Capture());
            SaveSlots.RememberSelectedHotel();
            _saveFailed = false;
            _savedAt = SaveSlots.ActiveSlot + " · " + System.DateTime.Now.ToString("HH:mm:ss");
        }
        catch (System.Exception ex)
        {
            _saveFailed = true;
            Debug.LogError("Save failed: " + ex.Message);
        }
    }

    public void LoadGame() => RestoreGame(SaveService.Load());

    private void RestoreGame(GameState gs)
    {
        if (gs == null) return;
        _lastLoaded = gs;
        HotelSessionState.Current = gs.presentation ?? new HotelPresentationState();
        HotelPreferences.RestoreAudio();
        var presentation=HotelSessionState.Current;
        if(presentation.layoutRevision<HotelFloorPlan.Revision) {
            if(presentation.hasManagerPosition) {
                var point=HotelFloorPlan.MigrateLegacyPoint(new Vector3(presentation.managerX,presentation.managerY,presentation.managerZ));
                presentation.managerX=point.x;presentation.managerY=point.y;presentation.managerZ=point.z;
            }
            if(presentation.hasCameraView) {
                var point=HotelFloorPlan.MigrateLegacyPoint(new Vector3(presentation.cameraX,presentation.cameraY,presentation.cameraZ));
                presentation.cameraX=point.x;presentation.cameraY=point.y;presentation.cameraZ=point.z;
            }
            presentation.layoutRevision=HotelFloorPlan.Revision;
        }
        if (HotelSessionState.Current.hasManagerPosition) {
            var manager = FindFirstObjectByType<ManagerController>();
            manager?.TryRestorePosition(new Vector3(gs.presentation.managerX, gs.presentation.managerY, gs.presentation.managerZ));
        }
        if (economy != null) economy.RestoreState(gs.economy);
        if (renovation != null) renovation.RestoreState(gs.renovation);
        if (dayController != null) dayController.demoDayIndex = gs.progress.day;
        if (demandLoop != null) demandLoop.prototypeSatisfactionScore = gs.progress.satisfaction;
        // 过夜占用（save v2）：此时是 Start 阶段，早于控制器首帧 TickClock 触发的
        // 晨间退房潮——恢复必然先于退房潮（wave 因此从 EnterPreparationPhase 移出）。
        if (demandLoop != null) demandLoop.RestoreOccupancy(gs.rooms);
        // v3 世界层（旧档缺省 = 默认 WorldState，安全）
        if (gs.world != null)
        {
            FacilitySystem.RestoreFrom(gs.world);
            HotelEmpireProgress.RestoreFrom(gs.world);
            IncidentDailyBudget.RestoreFrom(gs.world);
            FindFirstObjectByType<DailyEventInteraction>()?.RestoreFrom(gs.world,gs.sim);
            FindFirstObjectByType<TaskDispatcher>()?.RestoreFrom(gs.world);
            ManagerReputation.Restore(gs.world.prestige);
            if (_breakdowns != null) _breakdowns.RestoreFrom(gs.world);
        }
        // **Sim 段延迟应用**：此刻是 Start 阶段，而 Sim 是在
        // HotelSimSceneBridge.Update() → TryBuild() 里惰性建的（那时 demandLoop.rooms
        // 才填好）。Unity 所有 Start 先于任何 Update ⇒ 这里 _simBridge.Sim 保证是 null，
        // 直接灌不是"没生效"而是**存档损坏**（并行审计抓到的）。
        // 挂到 SaveSlots 上，桥建完账第一件事就是取用。
        if (gs.sim != null) SaveSlots.QueueSimRestore(gs.sim);

        // 顶栏现金对齐（否则读档当天一直显示序列化默认值）
        if (dayController != null) dayController.SyncCashFromEconomy();
    }

    public void NewGame()
    {
        SaveService.Delete();
        HotelSessionState.Current = new HotelPresentationState();
        // 静态世界状态一并归零，否则上一局的威望/解锁渗进新档
        ManagerReputation.ResetForNewGame();
        FacilitySystem.ResetForNewGame();
        HotelEmpireProgress.ResetForNewGame();
        SaveSlots.ResetForNewGame();
        _lastLoaded = null;
    }

    private void HandleDaySettled(int day, int served, DayLedger ledger)
    {
        if (!autoSaveOnDayEnd || _switchingHotel || !CanWriteActiveSlot) return;
        // 日结时 demoDayIndex 还没 ++（Continue 才推进）——存"明天"，读档即是次晨，
        // 否则读档重打第 N 天：收入重复赚、日历原地踏步。
        if (_simBridge != null) _saveAfterSettlement = true;
        else
        {
            var gs = Capture();
            gs.progress.day = day + 1;
            SaveService.Save(gs);
        }
    }
}
