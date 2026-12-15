using System.Collections.Generic;
using UnityEngine;

// At most one local service call per day, subject to the shared incident limit.
public class DailyEventInteraction : MonoBehaviour
{
    [SerializeField] private Room2DDemoDayController dayController;
    [SerializeField] private Room2DPrototypeDemandLoop demandLoop;
    [SerializeField] private EconomySystem economy;
    [SerializeField] private StaffAgentSpawner spawner;
    [SerializeField] private ManagerController manager;
    [SerializeField] private int rngSeed = 4242;
    [SerializeField] private Vector3 frontDeskPoint = new Vector3(0.9f, 0f, 2.4f);
    [SerializeField] private Vector3 loungePoint = new Vector3(-6f, 0f, 2.2f);

    private System.Random _rng;
    private ServiceCall _call;
    private int _legacyDay, _legacyMinute;
    public ServiceCall Today => _call;
    // 当前浮现的事件
    private HotelEventDef _activeDef;
    private Vector3 _activeAnchor;
    private GameObject _icon;
    private bool _panelOpen;
    private string _story = "";
    private float _storyUntil;

    public bool PanelOpen => _panelOpen;

    // 手机通知中心轮询用
    public bool HasActiveEvent => _activeDef != null;
    public string ActiveEventTitle => _activeDef != null ? _activeDef.Title : "";
    public string ActiveEventBlurb => _activeDef != null ? _activeDef.Blurb : "";
    public int ActiveOptionCount => _activeDef != null && _activeDef.Options != null
        ? _activeDef.Options.Length
        : 0;
    public Vector3 ActiveEventAnchor => _activeAnchor;

    internal bool TappedLetter(Camera camera,Vector2 screen,int floor)
    {
        if (_icon==null || !HasActiveEvent || FloorMath.FloorIndexForY(_activeAnchor.y)!=floor) return false;
        Vector3 centre=camera.WorldToScreenPoint(_icon.transform.position);
        float unit=camera.pixelHeight / (2*camera.orthographicSize);
        return centre.z>0 && Mathf.Abs(centre.x-screen.x)<.48f*unit && Mathf.Abs(centre.y-screen.y)<.39f*unit;
    }

    public string ActiveOptionLabel(int index)
    {
        return _activeDef != null
               && _activeDef.Options != null
               && index >= 0
               && index < _activeDef.Options.Length
            ? _activeDef.Options[index].Label
            : "";
    }

    private void Awake()
    {
        _rng = new System.Random(rngSeed);
        if (dayController == null) dayController = FindFirstObjectByType<Room2DDemoDayController>();
        if (demandLoop == null) demandLoop = FindFirstObjectByType<Room2DPrototypeDemandLoop>();
        if (economy == null) economy = FindFirstObjectByType<EconomySystem>();
        if (spawner == null) spawner = FindFirstObjectByType<StaffAgentSpawner>();
        if (manager == null) manager = FindFirstObjectByType<ManagerController>();
    }

    public void RestoreFrom(WorldState state, SimState sim)
    {
        ClearActive();
        _call = state.serviceCall;
        // A previous version didn't say whether an earlier incident had paid.
        _legacyDay = sim?.day ?? 0;
        _legacyMinute = sim?.minute ?? 0;
    }

    private void Update()
    {
        var world = HotelSimSceneBridge.Instance;
        if (dayController == null || world != null && (world.IsSuspended || world.Sim == null)) return;
        if (world != null && world.AwaitingMorningReport)
        {
            if (_activeDef != null) ClearActive();
            return;
        }
        int day = world != null ? world.Clock.CurrentDay : dayController.CurrentDay;
        int now = world != null ? world.Clock.CurrentMinute : Mathf.FloorToInt(dayController.Clock.CurrentHour * 60);
        if (day <= 0) return;
        if (_call.day != day || string.IsNullOrEmpty(_call.id) && !_call.closed)
        {
            ClearActive();
            _call = ServiceCall.Plan(day,rngSeed,FacilityAnchorAccessible);
            if (_legacyDay == day && _legacyMinute >= _call.minute) _call.closed = true;
        }

        if (_call.closed || now < _call.minute) return;
        if (!_call.InWindow(day,now))
        {
            FinishCall();
            return;
        }
        if (_activeDef == null)
        {
            var def = _call.Definition();
            if (def == null || !FacilityAnchorAccessible(def.Anchor)
                || !IncidentDailyBudget.TryClaim(day,"daily_event"))
            {
                FinishCall();
                return;
            }
            _rng = new System.Random(unchecked(rngSeed + day * 3571));
            Activate(def);
            _call.received = true;
        }

        // 经理走近 → 开面板
        if (!_panelOpen && manager != null)
        {
            Vector3 d = manager.transform.position - _activeAnchor;
            d.y = 0f;
            if (FloorMath.FloorIndexForY(manager.transform.position.y) == FloorMath.FloorIndexForY(_activeAnchor.y)
                && d.magnitude < 2.5f)
            {
                _panelOpen = true;
            }
        }
    }

    private void Activate(HotelEventDef def)
    {
        _activeDef = def;
        _activeAnchor = ResolveAnchor(def.Anchor);

        _icon = new GameObject("EventIcon_" + def.Id);
        _icon.transform.position = _activeAnchor + Vector3.up * 2.69f;
        if (_activeAnchor == frontDeskPoint)
            _icon.transform.position = HotelLobbyPlaque.ReceptionPosition + new Vector3(-1.91f, .32f, -.42f);
        HotelGalleryArt.ServiceLetter(_icon.transform);
        _icon.AddComponent<EventIconPulse>().faceCamera = true;
        _icon.AddComponent<AgentFloorVisibility>();
    }

    public static bool FacilityAnchorAccessible(EventAnchor anchor)
    {
        switch (anchor)
        {
            case EventAnchor.Restaurant: return FacilitySystem.FloorAccessible(FacilitySystem.RestaurantFloor);
            case EventAnchor.Gym: return FacilitySystem.FloorAccessible(FacilitySystem.GymFloor);
            case EventAnchor.Casino: return FacilitySystem.FloorAccessible(FacilitySystem.CasinoFloor);
            case EventAnchor.Pool: return FacilitySystem.FloorAccessible(FacilitySystem.PoolFloor);
            default: return true;
        }
    }

    private Vector3 ResolveAnchor(EventAnchor anchor)
    {
        switch (anchor)
        {
            case EventAnchor.Lounge: return loungePoint;
            case EventAnchor.Restaurant: return new Vector3(-5f, FloorMath.BaseYFor(FacilitySystem.RestaurantFloor), -1f);
            case EventAnchor.Gym: return new Vector3(0f, FloorMath.BaseYFor(FacilitySystem.GymFloor), 0f);
            case EventAnchor.Casino: return new Vector3(0f, FloorMath.BaseYFor(FacilitySystem.CasinoFloor), 0f);
            case EventAnchor.Pool: return new Vector3(0f, FloorMath.BaseYFor(FacilitySystem.PoolFloor), 0f);
            case EventAnchor.RandomOccupiedRoom:
                if (demandLoop != null && demandLoop.rooms != null)
                {
                    var occupied = new List<Room2DEntity>();
                    foreach (var r in demandLoop.rooms)
                    {
                        if (r == null || r.currentState != Room2DState.Occupied ||
                            !FacilitySystem.FloorAccessible(r.roomNumber / 100 - 1)) continue;
                        if (_call.received && _call.room == r.roomNumber) return r.transform.position;
                        occupied.Add(r);
                    }
                    if (!_call.received && occupied.Count > 0)
                    {
                        occupied.Sort((a,b) => a.roomNumber.CompareTo(b.roomNumber));
                        var selected = occupied[_rng.Next(occupied.Count)];
                        _call.room = selected.roomNumber;
                        return selected.transform.position;
                    }
                }
                return frontDeskPoint; // 没有入住房就退回前台
            default: return frontDeskPoint;
        }
    }

    private void FinishCall()
    {
        _call.closed = true;
        ClearActive();
    }

    private void ClearActive()
    {
        _activeDef = null;
        _panelOpen = false;
        ManagerPhone.Resolve("event");
        GuiModal.End(this);
        if (_icon != null) Destroy(_icon);
    }

    public readonly struct Offer
    {
        public readonly ServiceCall call;
        public readonly EventOption option;
        public readonly StaffMember applicant;
        public readonly GameEffect effect;
        public readonly ServiceDecision decision;
        public readonly string story;
        public readonly int index;
        public bool HostsWriter => call.id=="influencer" && index==0;
        internal Offer(ServiceCall c, EventOption o, StaffMember who, GameEffect outcome, string text, int i, ServiceDecision service)
        {
            call=c; option=o; applicant=who; effect=outcome; story=text; index=i; decision=service;
        }
    }

    public bool Quote(int index, out Offer offer)
    {
        offer = default;
        if (_activeDef == null || index < 0 || index >= ActiveOptionCount) return false;
        var world = HotelSimSceneBridge.Instance;
        if (world != null && (world.AwaitingMorningReport ||
            !_call.InWindow(world.Clock.CurrentDay,world.Clock.CurrentMinute))) return false;
        var option = _activeDef.Options[index];
        var effect = option.Effect;
        var story = option.Story;
        if (_activeDef.Id == "health_inspector" && index == 1)
        {
            var sim = world?.Sim;
            bool passed = sim != null && sim.InspectionClear;
            effect = new GameEffect(0, passed ? 2 : -2, 0, passed ? 1 : 0);
            story = passed ? "Inspection passed. Your actual cleaning and maintenance did the talking."
                : "Inspection failed: dirty rooms or blocked rooms need attention.";
        }
        StaffMember applicant = null;
        if (option.Special != EventSpecial.None && economy?.Payroll != null)
        {
            var staff = new List<StaffMember>();
            foreach (var person in economy.Payroll.Roster)
                if (person != null && person.Role != StaffRole.Manager) staff.Add(person);
            if (staff.Count == 0) return false;
            applicant = staff[new System.Random(unchecked(rngSeed + _call.day*3571)).Next(staff.Count)];
        }
        var decision = world?.Sim?.PreviewService(_call,index) ?? default;
        if (world?.Sim != null && _activeDef.Id!="influencer" && option.Special==EventSpecial.None && decision.day==0)
            return false;
        offer = new Offer(_call,option,applicant,effect,story,index,decision);
        return true;
    }

    internal bool Respond(Offer offer)
    {
        if (!Quote(offer.index,out var actual) || !actual.Equals(offer)) return false;
        var effect=actual.effect;
        var sim = HotelSimSceneBridge.Instance?.Sim;
        if (actual.HostsWriter && sim != null)
        {
            if (!sim.TryHostWriter(actual.call)) return false;
        }
        else if (actual.decision.day>0)
        {
            if (sim==null || !sim.TrySettleService(actual.call,actual.decision)) return false;
        }
        else
        {
            if (effect.Cash < 0 && (economy == null || !economy.TrySpend(-effect.Cash))) return false;
            if (effect.Cash > 0) economy.RecordMiscIncome(effect.Cash);
        }
        if (demandLoop != null) demandLoop.prototypeSatisfactionScore += effect.Satisfaction;
        if (effect.StaffMorale != 0 && spawner != null)
            foreach (var a in spawner.Agents) a?.Member?.AdjustMorale(effect.StaffMorale);
        ManagerReputation.Add(effect.Prestige);
        if (actual.applicant != null)
        {
            if (actual.option.Special == EventSpecial.RaiseRandomStaff)
                economy.GiveRaise(actual.applicant,actual.applicant.DailyWage + 5);
            else economy.RefuseRaise(actual.applicant,10);
        }
        _story = actual.story;
        _storyUntil = Time.time + 4.5f;
        FinishCall();
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        return true;
    }

    public void ChooseActiveOption(int index)
    {
        if (!_panelOpen || !Quote(index,out var offer)) return;
        if (Respond(offer)) WorldManagementHud.NotifyMessage(GameText.T(offer.story));
        else WorldManagementHud.NotifyMessage(GameText.UseChinese ? "请重新确认方案和手头现金。" : "Check the offer and available cash.");
    }

    private void OnGUI()
    {
        if (WorldManagementHud.IsActive) return;
        // 全屏晨报期间全体让位：IMGUI 没有 z 序，谁画谁上；报告必须是唯一的画手，
        // 否则警报/HIRE/庆祝框会压在报告上，而且它们的按钮还会抢走转发的点击。
        if (HotelSimSceneBridge.Instance != null && HotelSimSceneBridge.Instance.AwaitingMorningReport) return;
        Vector2 v = GuiScale.Begin();
        float w = v.x, h = v.y;

        if (Time.time < _storyUntil)
            GUI.Box(UiLayout.NextToast(w, h), _story);

        // （顶部事件提醒已删：与手机通知重复，且压在 HUD 第一行文字上）

        if (!_panelOpen || _activeDef == null) return;
        if (!GuiModal.Begin(this, w, h, 128f, out Rect box)) return;
        GUI.Box(box, GameText.T(_activeDef.Title) + "\n" + GameText.T(_activeDef.Blurb));
        for (int i = 0; i < _activeDef.Options.Length; i++)
        {
            // 标题+说明占两行，按钮从第 62 虚拟像素起排
            if (GuiInput.Button(GuiModal.Row(box, i, top: 62f), GameText.T(_activeDef.Options[i].Label)))
            {
                ChooseActiveOption(i);
                break;
            }
        }
    }
}

// Animate relative to a fixed point. Paused frames must never add up to drift.
public class EventIconPulse : MonoBehaviour
{
    public bool faceCamera;
    private Vector3 _base, _anchor;
    private Camera _camera;
    private void Awake()
    {
        _base=transform.localScale;
        _anchor=transform.localPosition;
    }
    private void LateUpdate()
    {
        if (faceCamera)
        {
            if (_camera==null) _camera=Camera.main;
            if (_camera!=null) transform.rotation=_camera.transform.rotation;
        }
        float motion = HotelPreferences.ReduceMotion ? 0f : Mathf.Sin(Time.time * 2f);
        transform.localScale = _base * (1f + motion*.045f);
        transform.localPosition = _anchor + Vector3.up * (.05f * motion);
    }
}
