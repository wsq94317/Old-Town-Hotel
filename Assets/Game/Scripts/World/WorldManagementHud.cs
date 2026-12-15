using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// WorldHudMode / WorldHudVisibilityPolicy 已拆到 WorldHudVisibilityPolicy.cs
// （纯逻辑，脱离 Unity 可测）。同一程序集，调用方无需改动。

/// <summary>
/// Scene-first management HUD for the v3 simulation. The hotel remains visible,
/// while economy decisions are grouped by the question the player is answering.
/// </summary>
[DisallowMultipleComponent]
public sealed partial class WorldManagementHud : MonoBehaviour
{
    private enum DeskTab
    {
        Overview,
        Pricing,
        Staff,
        Assets,
        Rooms
    }

    private enum OpportunityKind
    {
        None,
        StopLoss,
        ReclaimRoom,
        UpgradeRoom,
        Reception,
        UnlockFacility,
        AcquireHotel
    }

    // Old hotel front-desk language: smoked glass, walnut, oxidized brass and
    // muted ledger paper. Parchment is reserved for type, never large surfaces.
    private static readonly Color Ink = Hex("#1B1713");
    private static readonly Color InkSoft = Hex("#B9AB96");
    private static readonly Color Cream = Hex("#E9D9BC");
    private static readonly Color Paper = Hex("#F8EBD0");
    private static readonly Color Gold = Hex("#C99A45");
    private static readonly Color GoldDark = Hex("#765426");
    private static readonly Color Teal = Hex("#2E6D61");
    private static readonly Color TealSoft = Hex("#86A99D");
    private static readonly Color Coral = Hex("#A64E40");
    private static readonly Color Slate = Hex("#6E685E");
    private static readonly Color White = Hex("#F5EAD4");
    private static readonly Color Glass = Hex("#FFF2D9");
    private static readonly Color Ledger = Hex("#F4E5C7");
    private static readonly Color Walnut = Hex("#365D50");
    private static readonly Color BrassLine = new Color(0.79f, 0.60f, 0.27f, 0.55f);

    private static WorldManagementHud _instance;
    private static Sprite _roundedSprite;
    private static TMP_FontAsset _runtimeFont;

    private Canvas _canvas;
    private RectTransform _safeRoot;
    private RectTransform _topPanel;
    private RectTransform _bottomNav;
    private RectTransform _drawer;
    private RectTransform _drawerContent;
    private RectTransform _roomCard;
    private RectTransform _alertStrip;
    private RectTransform _opportunityBar;
    private RectTransform _returnToManager;
    private RectTransform _contextSheet;
    private RectTransform _contextContent;
    private RectTransform _toastPanel;
    private RectTransform _morningBackdrop;
    private RectTransform _morningReport;
    private RectTransform _morningContent;
    private CanvasGroup _toastGroup;

    private TextMeshProUGUI _dayTimeLabel;
    private TextMeshProUGUI _cashLabel;
    private TextMeshProUGUI _earnedLabel;
    private TextMeshProUGUI _occupancyLabel;
    private TextMeshProUGUI _netRateLabel;
    private TextMeshProUGUI _todayProgressLabel;
    private TextMeshProUGUI _goalTitleLabel;
    private TextMeshProUGUI _goalBenefitLabel;
    private TextMeshProUGUI _opportunityTitle;
    private TextMeshProUGUI _opportunityDetail;
    private TextMeshProUGUI _safeboxLabel;
    private TextMeshProUGUI _drawerTitle;
    private TextMeshProUGUI _roomTitle;
    private TextMeshProUGUI _roomHeadline;
    private TextMeshProUGUI _roomDetail;
    private TextMeshProUGUI _roomPrimaryLabel;
    private TextMeshProUGUI _roomSecondaryLabel;
    private TextMeshProUGUI _alertLabel;
    private TextMeshProUGUI _alertGoLabel;
    private TextMeshProUGUI _toastLabel;
    private TextMeshProUGUI _morningTitle;
    private TextMeshProUGUI _morningSubtitle;
    private TextMeshProUGUI _openDoorsLabel;

    private Image _safeboxFill;
    private Image _todayProgressFill;
    private Image _goalProgressFill;
    private Image _safeboxButtonImage;
    private Button _safeboxButton;
    private Button _roomPrimary;
    private Button _roomSecondary;
    private Button _alertGoButton;
    private Button _goalButton;
    private Button _opportunityButton;
    private Button _openDoorsButton;

    private readonly List<Button> _navButtons = new List<Button>();
    private readonly List<TextMeshProUGUI> _navLabels = new List<TextMeshProUGUI>();

    private DeskTab _tab;
    private bool _drawerOpen;
    private bool _drawerScrollReset = true;
    private bool _initializedValues;
    private int _lastCash;
    private int _lastGross;
    private int _lastSafebox;
    private int _lastSelectedRoom = -1;
    private string _roomStateKey = "";
    private string _drawerStateKey = "";
    private string _contextStateKey = "";
    private float _refreshTimer;
    private float _speed = 1f;
    private int _skipTargetMinute = -1;
    private int _skipDay = -1;
    private Rect _lastSafeArea;
    private Vector2Int _lastScreenSize;
    private Coroutine _toastRoutine;
    private Coroutine _moneyBurstRoutine;
    private TextMeshProUGUI _moneyBurstText;
    private ManagerPhone.Note _displayedNote;
    private HotelBusinessHotspot _selectedBusiness;
    private OpportunityModel _opportunity;
    private OpportunityModel _pinnedOpportunity;
    private bool _opportunityCardOpen;
    private HotelEconomySnapshot _economySnapshot;
    private readonly Dictionary<int, RoomSimState> _observedRoomStates =
        new Dictionary<int, RoomSimState>();
    private int _lastCheckIns = -1;
    private int _lastTurnedAway = -1;
    private WorldHudMode _hudMode = WorldHudMode.Hidden;
    private string _morningStateKey = "";

    private sealed class ContextAction
    {
        public string Label;
        public Action Invoke;
        public bool Enabled;
        public Color Color;
    }

    private sealed class ContextModel
    {
        public string Key;
        public string Title;
        public string Body;
        public readonly List<ContextAction> Actions = new List<ContextAction>();
    }

    private sealed class OpportunityModel
    {
        public string Key;
        public OpportunityKind Kind;
        public string Title;
        public string Detail;
        public string PrimaryLabel;
        public int Cost;
        public float GainPerMinute;
        public float LossAvoidedPerMinute;
        public int RoomNumber;
        public HotelBusinessHotspot Business;
        public Vector3 Anchor;
        public Action PrimaryAction;
        public float Score;
    }

    private HotelSim Sim =>
        HotelSimSceneBridge.Instance != null ? HotelSimSceneBridge.Instance.Sim : null;

    private static WorldManagementHud ActiveInstance
    {
        get
        {
            if (_instance == null)
                _instance = FindFirstObjectByType<WorldManagementHud>();
            return _instance;
        }
    }

    public static bool IsActive
    {
        get
        {
            WorldManagementHud instance = ActiveInstance;
            return instance != null
                   && instance.isActiveAndEnabled
                   && instance._canvas != null;
        }
    }

    // A celebration on its own card belongs to that surface. Hotel-wide
    // rewards must yield to the desk, a ledger or the settings screen,
    // even if one opens while the effect is already travelling.
    internal static bool AllowsReward(RectTransform surface)
    {
        var hud = _instance;
        if (hud == null) return true;
        if (hud._sessionMenu != null && hud._sessionMenu.gameObject.activeInHierarchy) return false;
        if (surface != hud._safeRoot) return true;
        return hud._hudMode == WorldHudMode.Operations && !hud._drawerOpen && !hud._ledgerOpen
            && !hud._studioOpen && !hud._frontDeskOpen && !hud._touring && !hud._opportunityCardOpen;
    }

    public static bool SuppressesWorldImGui
    {
        get
        {
            WorldManagementHud instance = ActiveInstance;
            return IsActive
                   && instance._safeRoot != null
                   && instance._safeRoot.gameObject.activeInHierarchy
                    && (instance._ledgerOpen || instance._drawerOpen || instance._frontDeskOpen);
        }
    }

    public static void SelectRoom(int roomNumber)
    {
        WorldManagementHud instance = ActiveInstance;
        if (instance == null || roomNumber <= 0) return;

        instance._selectedBusiness = null;
        RoomSelection.Select(roomNumber);
        instance._roomStateKey = "";
        instance._refreshTimer = 0f;

        if (RoomSelection.Selected == roomNumber) instance.FocusRoom(roomNumber);
        else instance._sceneRig?.ReleaseFraming();
    }

    public static void SelectBusiness(HotelBusinessHotspot business)
    {
        WorldManagementHud instance = ActiveInstance;
        if (instance == null || business == null) return;

        RoomSelection.Clear();
        instance._selectedBusiness =
            instance._selectedBusiness == business ? null : business;
        instance._roomStateKey = "";
        instance._refreshTimer = 0f;
    }

    public static void ClearWorldSelection()
    {
        RoomSelection.Clear();
        WorldManagementHud instance = ActiveInstance;
        if (instance == null) return;

        instance._sceneRig?.ReleaseFraming();
        instance._selectedBusiness = null;
        instance._pinnedOpportunity = null;
        instance._opportunityCardOpen = false;
        instance._roomStateKey = "";
        instance._refreshTimer = 0f;
    }

    internal static void InstallForWorldScene()
    {
        var bridge = FindFirstObjectByType<HotelSimSceneBridge>();
        if (bridge == null) return;

        var existing = FindFirstObjectByType<WorldManagementHud>();
        if (existing != null)
        {
            _instance = existing;
            return;
        }

        bridge.gameObject.AddComponent<WorldManagementHud>();
    }

    // A toast reserves visual space for world labels but remains transparent to taps.
    internal static bool TryGetToastBounds(out Rect bounds)
    {
        bounds = default;
        if (_instance == null || !_instance.isActiveAndEnabled || _instance._toastGroup == null
            || _instance._toastGroup.alpha < .05f) return false;
        var panel = _instance._toastPanel;
        if (panel == null || !panel.gameObject.activeInHierarchy) return false;
        // The toast is axis aligned on the screen-space overlay canvas.
        Vector2 min = panel.TransformPoint(panel.rect.min);
        Vector2 max = panel.TransformPoint(panel.rect.max);
        bounds = new Rect(min, max - min);
        return true;
    }

    public static bool ContainsScreenPoint(Vector2 screenPoint)
    {
        WorldManagementHud instance = ActiveInstance;
        if (!IsActive || !instance._safeRoot.gameObject.activeInHierarchy) return false;
        if (instance._touring) return Contains(instance._tourHead,screenPoint) || Contains(instance._tourFoot,screenPoint);
        if (instance._sessionMenu != null && instance._sessionMenu.gameObject.activeInHierarchy) return true;
        if (instance._hudMode == WorldHudMode.MorningReport) return true;
        if (instance._ledgerOpen || Contains(instance._sceneModeButton, screenPoint) || Contains(instance._showLink, screenPoint)
            || instance._frontDeskOpen || Contains(instance._frontDeskBadge, screenPoint)) return true;
        if (Contains(instance._topPanel, screenPoint)) return true;
        if (Contains(instance._bottomNav, screenPoint)) return true;
        if (Contains(instance._empireMap, screenPoint)) return true;
        if (Contains(instance._sceneToolbar,screenPoint)||Contains(instance._sceneTimeControls,screenPoint)||Contains(instance._sceneViewPanel,screenPoint)
            ||Contains(instance._sceneFloorPanel,screenPoint)||Contains(instance._sceneNavigator,screenPoint)) return true;
        if (Contains(instance._opportunityBar, screenPoint)) return true;
        if (Contains(instance._alertStrip, screenPoint)) return true;
        if (Contains(instance._returnToManager, screenPoint)) return true;
        if (Contains(instance._sessionMenuButton, screenPoint)) return true;
        if (Contains(instance._contextSheet, screenPoint)) return true;
        if (instance._drawerOpen && Contains(instance._drawer, screenPoint)) return true;
        return instance._roomCard.gameObject.activeInHierarchy
               && Contains(instance._roomCard, screenPoint);
    }

    private static bool Contains(RectTransform rect, Vector2 point) =>
        rect != null
        && rect.gameObject.activeInHierarchy
        && RectTransformUtility.RectangleContainsScreenPoint(rect, point, null);

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(this);
            return;
        }

        _instance = this;
        // The main menu opens when the sim is built. Freeze the world now so a
        // slow scene load cannot spend the first seconds of a restored shift.
        Time.timeScale = 0f;
        // Fast Enter Play Mode preserves static fields. A selection belongs to
        // this scene instance, never to whichever hotel was previously loaded.
        RoomSelection.Clear();
        EnsureEventSystem();
        BuildUi();
    }

    private void OnDestroy()
    {
        foreach (var badge in _badges.Values) if (badge != null) Destroy(badge);
        _badges.Clear();
        _studioPreview?.Dispose(); _studioPreview=null;
        if (_instance == this)
        {
            RoomSelection.Clear();
            _instance = null;
        }
    }

    private void OnDisable()
    {
        EndRoomTour(false);
        UnbindFloorGuide();
        if (_ledgerOpen) CloseLedger();
        ReleaseEventScene();
        if (_frontDeskOpen) CloseFrontDeskRecovery();
        if (Time.timeScale != 0f) Time.timeScale = 1f;
    }

    private void Update()
    {
        UpdateSafeArea();
        RefreshDeliveryFocus();
        if (_touring) { UpdateRoomTour(); return; }
        if (_ledgerOpen) { TickLedger(); return; }
        if (_frontDeskOpen && TickFrontDeskRecovery()) return;
        if (_studioOpen) { TickRoomStudio(); return; }
        if (Sim != null && TickSessionMenu()) return;

        var bridge = HotelSimSceneBridge.Instance;
        WorldHudMode mode = WorldHudVisibilityPolicy.Resolve(
            Sim != null,
            bridge != null && bridge.AwaitingMorningReport);
        if (_safeRoot.gameObject.activeSelf != (mode != WorldHudMode.Hidden))
            _safeRoot.gameObject.SetActive(mode != WorldHudMode.Hidden);
        if (mode == WorldHudMode.Hidden) return;

        ApplyHudMode(mode);

        if (mode == WorldHudMode.Operations && TickAlarmNotice()) return;
        TickSimulationSpeed();
        if (mode == WorldHudMode.Operations)
            DetectMoneyChanges();

        _refreshTimer -= Time.unscaledDeltaTime;
        if (_refreshTimer > 0f) return;
        _refreshTimer = 0.12f;

        if (mode == WorldHudMode.MorningReport)
        {
            RefreshMorningReport();
            return;
        }

        RefreshEconomySnapshot();
        RefreshTop();
        RefreshOpportunity();
        RefreshSceneControls();
        RefreshSceneEconomyFeedback();
        RefreshEventLink();
        TickJourneyPresentation();
        TickLetter();
        RefreshAlerts();
        RefreshCameraReturn();
        RefreshContextSheet();
        RefreshRoomCard();
        RefreshDrawerIfChanged();
        RefreshFrontDeskBadge();
        OpenGuideDestination();
    }

    private void ApplyHudMode(WorldHudMode mode)
    {
        if (_hudMode == mode) return;
        _hudMode = mode;

        bool operations = mode == WorldHudMode.Operations;
        if(_sceneToolbar!=null)_sceneToolbar.gameObject.SetActive(operations&&!_drawerOpen);
        if(_sceneTimeControls!=null)_sceneTimeControls.gameObject.SetActive(operations&&!_drawerOpen);
        if(!operations)CloseScenePanels();
        _topPanel.gameObject.SetActive(operations && !_drawerOpen);
        _bottomNav.gameObject.SetActive(operations);
        _opportunityBar.gameObject.SetActive(operations);
        _returnToManager.gameObject.SetActive(false);
        _drawer.gameObject.SetActive(operations && _drawerOpen);
        if (_empireMap != null) _empireMap.gameObject.SetActive(operations && _drawerOpen && _empireMapOpen);
        if (_empireMapOpen) _drawer.gameObject.SetActive(false);
        if (_sessionMenuButton != null) _sessionMenuButton.gameObject.SetActive(operations && !_drawerOpen);
        _roomCard.gameObject.SetActive(false);
        _alertStrip.gameObject.SetActive(false);
        _contextSheet.gameObject.SetActive(false);
        _morningBackdrop.gameObject.SetActive(mode == WorldHudMode.MorningReport);
        _morningReport.gameObject.SetActive(mode == WorldHudMode.MorningReport);

        if (mode == WorldHudMode.MorningReport)
            ShowMorningPage(MorningPage.Payments);
        else if (operations)
            ForceAllRefresh();
    }

    private void TickSimulationSpeed()
    {
        if (HotelSimSceneBridge.Instance != null && HotelSimSceneBridge.Instance.IsSuspended) return;
        if (_hudMode == WorldHudMode.MorningReport)
        {
            _skipTargetMinute = -1;
            if (Time.timeScale != 0f) Time.timeScale = 0f;
            return;
        }
        // Reading a note straight from a paused check-in keeps the desk
        // queue still. Closing the drawer restores the previous speed.
        if (_drawerOpen && _visitsOpen && _visitFromKey)
        {
            if (Time.timeScale != 0f) Time.timeScale = 0f;
            return;
        }
        if (_skipTargetMinute < 0)
        {
            if (Time.timeScale != _speed) Time.timeScale = _speed;
            return;
        }

        bool done = Sim == null
                    || Sim.Clock.CurrentDay != _skipDay
                    || Sim.Clock.CurrentMinute >= _skipTargetMinute;
        if (done)
        {
            _skipTargetMinute = -1;
            Time.timeScale = _speed;
            return;
        }

        Time.timeScale = 10f;
    }

    private void DetectMoneyChanges()
    {
        if (Sim == null) return;
        if (!_initializedValues)
        {
            _initializedValues = true;
            _lastCash = Sim.Cash;
            _lastGross = Sim.GrossIncomeToday;
            _lastSafebox = Sim.Safebox.Balance;
            return;
        }

        if (Sim.GrossIncomeToday > _lastGross)
            ShowMoneyBurst(L("REVENUE TODAY  +$", "今日营收增加  +$")
                           + (Sim.GrossIncomeToday - _lastGross), Gold);

        if (Sim.Cash != _lastCash)
        {
            int delta = Sim.Cash - _lastCash;
            ShowMoneyBurst(
                delta > 0 ? L("Cash  +$", "可用现金  +$") + delta : L("Paid  −$", "经营支出  −$") + Mathf.Abs(delta),
                delta > 0 ? Teal : Coral);
            StartCoroutine(BumpCash());
        }

        if (Sim.Safebox.Balance > _lastSafebox)
            ShowMoneyBurst(L("In the safe  +$", "保险箱入账  +$") + (Sim.Safebox.Balance - _lastSafebox), Gold);

        _lastCash = Sim.Cash;
        _lastGross = Sim.GrossIncomeToday;
        _lastSafebox = Sim.Safebox.Balance;
    }

    private int ExpectedDailyInterest()
    {
        var economy = FindFirstObjectByType<EconomySystem>();
        return economy != null && economy.Loan != null
            ? economy.Loan.InterestFor(economy.Loan.Balance) : 0;
    }

    private void RefreshEconomySnapshot()
    {
        BreakdownSystem breakdown = FindFirstObjectByType<BreakdownSystem>();
        float incidentLoss = breakdown != null
            ? breakdown.EstimatedLossPerMinute(Sim)
            : 0f;
        ReadOpenings(false);
        _economySnapshot = HotelEconomyPresentation.Build(
            Sim,
            incidentLoss,
            HotelEmpireProgress.IncomeForDay(Sim.Clock.CurrentDay) / HotelEconomyPresentation.RealMinutesPerGameDay,
            ExpectedDailyInterest(), Sim.FacilityDailyUpkeep, _turnovers);
    }

    private void RefreshOpportunity()
    {
        if (Walking) { ShowWalkingHint(); return; }
        OpportunityModel next = BuildBestOpportunity();
        _opportunity = next;

        _offerKeys = Sim.HasPersonalCheckIn(out var guest) && next?.Kind != OpportunityKind.StopLoss;
        _vipInvitation = _offerKeys && guest == GuestSegment.Vip && Sim.Postcard.firstDay > 0;
        _suggestedService = ServiceSuggestion();
        _eveningVisit = SuggestVisit();
        bool visible = (next != null || _offerKeys || _suggestedService > 0 || _eveningVisit)
                       && (_sceneRig == null || !_sceneRig.IsFloorOverview && _sceneRig.Zoom < 25)
                       && !_drawerOpen
                       && !_opportunityCardOpen
                       && RoomSelection.Selected <= 0
                       && _selectedBusiness == null;
        _opportunityBar.gameObject.SetActive(visible);
        if (!visible) return;

        RefreshKeyInvitation();
        if (_offerKeys) return;
        if (_eveningVisit) { ShowVisitHint(); return; }
        if (_suggestedService > 0) { ShowServiceSuggestion(); return; }
        int shortfall = Mathf.Max(0, next.Cost - Sim.Cash);
        _opportunityTitle.text = shortfall > 0
            ? L("EARN $", "再赚 $") + shortfall + L("  ·  ", "  ·  ") + next.Title
            : next.Title;
        _opportunityDetail.text = next.Detail;
        _opportunityButton.GetComponent<Image>().color =
            next.Kind == OpportunityKind.StopLoss ? Walnut : Paper;
    }

    private OpportunityModel BuildBestOpportunity()
    {
        if (Sim == null) return null;

        OpportunityModel best = null;
        BreakdownSystem breakdown = FindFirstObjectByType<BreakdownSystem>();
        if (breakdown != null
            && breakdown.TryGetHighestLossIncident(
                Sim,
                out Vector3 incidentAnchor,
                out int incidentRoom,
                out string incidentTitle,
                out float incidentLoss))
        {
            bool urgent = incidentLoss >= Mathf.Max(0.8f, Mathf.Abs(_economySnapshot.NetPerMinute) * 0.2f);
            ConsiderOpportunity(ref best, new OpportunityModel
            {
                Key = "repair|" + incidentTitle + "|" + incidentRoom,
                Kind = OpportunityKind.StopLoss,
                Title = L("STOP THE LOSS", "立即止损"),
                Detail = incidentTitle + "  ·  -$" + FormatRate(incidentLoss)
                         + L("/day until fixed", "/营业日，直到修复"),
                PrimaryLabel = L("SEND MANAGER TO INSPECT", "派经理检查"),
                Cost = 0,
                LossAvoidedPerMinute = incidentLoss,
                RoomNumber = incidentRoom,
                Anchor = incidentAnchor,
                PrimaryAction = () => NavigateManagerTo(incidentAnchor),
                Score = HotelEconomyPresentation.OpportunityScore(
                    1, Sim.Cash, 0f, incidentLoss, false, urgent)
            });
        }

        for (int i = 0; i < Sim.Rooms.Count; i++)
        {
            RoomRecord room = Sim.Rooms.Peek(i);
            if (!Sim.CanReclaimRoom(room.number)) continue;

            int capturedRoom = room.number;
            ConsiderOpportunity(ref best, new OpportunityModel
            {
                Key = "reclaim|" + capturedRoom,
                Kind = OpportunityKind.ReclaimRoom,
                Title = L("RESTORE ROOM ", "复原客房 ") + capturedRoom,
                Detail = L("Clear for free or compare the building plans", "免费清理占用保洁人手，也可查看工程方案"),
                PrimaryLabel = L("COMPARE PLANS", "比较复原方案"),
                RoomNumber = capturedRoom,
                Anchor = RoomWorldPosition(capturedRoom),
                PrimaryAction = () => ShowRoomPlans(capturedRoom),
                Score = Sim.Clearing.Count == 0 ? 2.5f : 0.2f
            });
            break;
        }

        if (Sim.DeskQueueLength >= 2 || Sim.DeskOldestWaitMinutes >= 10
            || (Sim.ActiveDeskPosts == 0 && Sim.DeskQueueLength > 0))
        {
            ConsiderOpportunity(ref best, new OpportunityModel
            {
                Key = "reception|" + Sim.DeskQueueLength + "|" + Sim.ActiveDeskPosts,
                Kind = OpportunityKind.Reception,
                Title = DeskAttendance(),
                Detail = DeskAdvice(),
                PrimaryLabel = L("REVIEW SHIFTS", "检查排班"),
                Business = FindBusiness(HotelBusinessKind.Reception),
                Anchor = BusinessAnchor(HotelBusinessKind.Reception),
                PrimaryAction = ShowRota,
                Score = Sim.ActiveDeskPosts == 0 ? 100f : 5f + Sim.DeskOldestWaitMinutes
            });
        }

        // A real guest-ready room can be worth more without any new construction.
        if (Sim.Clearing.Count == 0)
        {
            for (int i = 0; i < Sim.Rooms.Count; i++)
            {
                RoomRecord room = Sim.Rooms.Peek(i);
                if (room.state != RoomSimState.Ready || room.tier == RoomTier.Better) continue;
                float delivered = Sim.DeliveredQualityOf(room.number);
                RoomTier next = room.tier == RoomTier.Old ? RoomTier.Basic : RoomTier.Better;
                if (!RenovationPreview.MeetsQuality(delivered, next)) continue;
                int captured = room.number;
                ConsiderOpportunity(ref best, new OpportunityModel
                {
                    Key = "rate|" + captured + "|" + next,
                    Kind = OpportunityKind.UpgradeRoom,
                    Title = L("REVIEW THE RATE · ", "可以调整挂牌 · ") + captured,
                    Detail = L("Quality ", "交付品质 ") + delivered.ToString("P0")
                        + L(" · review ", " · 可考虑") + GameText.T(next.ToString()) + L(" for new sales", "档"),
                    PrimaryLabel = L("REVIEW RATES", "查看挂牌"),
                    RoomNumber = captured, Anchor = RoomWorldPosition(captured),
                    PrimaryAction = () => ShowRoomPlans(captured, true),
                    Score = 3.5f
                });
                break;
            }
        }

        if (Sim.NeedsRecovery) return best;
        OpportunityModel facility = BuildFacilityOpportunity();
        ConsiderOpportunity(ref best, facility);

        if (best == null && HotelEmpireProgress.NextAvailableSite != null)
        {
            int hotelCost = HotelEmpireProgress.NextHotelCost;
            var nextHotel = HotelEmpireProgress.NextAvailableSite;
            best = new OpportunityModel
            {
                Key = "empire|hotel" + (HotelEmpireProgress.HotelCount + 1),
                Kind = OpportunityKind.AcquireHotel,
                Title = L("ACQUIRE ", "收购") + L(nextHotel.EnglishName, nextHotel.Name),
                Detail = L("District expansion · net $", "街区扩张 · 日净回款 $")
                    + (HotelEmpireProgress.GrossOf(nextHotel.Kind)-HotelEmpireProgress.UpkeepOf(nextHotel.Kind)),
                PrimaryLabel = L("ACQUIRE  $", "收购  $") + hotelCost,
                Cost = hotelCost,
                GainPerMinute = 4f,
                PrimaryAction = AcquireNextHotel,
                Score = 0f
            };
        }

        return best;
    }

    private static void ConsiderOpportunity(ref OpportunityModel best, OpportunityModel candidate)
    {
        if (candidate == null) return;
        if (best == null || candidate.Score > best.Score) best = candidate;
    }

    private OpportunityModel BuildFacilityOpportunity()
    {
        int floor;
        int cost;
        HotelBusinessKind kind;
        string title;
        float gain;
        if (!FacilitySystem.GymUnlocked)
        {
            floor = FacilitySystem.GymFloor;
            cost = FacilitySystem.GymCost;
            kind = HotelBusinessKind.Gym;
            title = L("OPEN THE GYM", "开放健身房");
            gain = 1.5f;
        }
        else if (!FacilitySystem.CasinoUnlocked)
        {
            floor = FacilitySystem.CasinoFloor;
            cost = FacilitySystem.CasinoCost;
            kind = HotelBusinessKind.Casino;
            title = L("OPEN THE CASINO", "开放赌场");
            gain = 3.5f;
        }
        else if (!FacilitySystem.PoolUnlocked)
        {
            floor = FacilitySystem.PoolFloor;
            cost = FacilitySystem.PoolCost;
            kind = HotelBusinessKind.Pool;
            title = L("OPEN THE ROOFTOP POOL", "开放屋顶泳池");
            gain = 5f;
        }
        else
        {
            return null;
        }

        if (floor >= HotelFloorPlan.Floors) return null;
        int capturedFloor = floor;
        HotelBusinessHotspot business = FindBusiness(kind);
        bool businessVisible = business != null && business.gameObject.activeInHierarchy;
        return new OpportunityModel
        {
            Key = "facility|" + floor,
            Kind = OpportunityKind.UnlockFacility,
            Title = title,
            Detail = FacilityImpactText(kind),
            PrimaryLabel = L("UNLOCK  $", "解锁  $") + cost,
            Cost = cost,
            GainPerMinute = gain,
            Business = businessVisible ? business : null,
            Anchor = businessVisible ? business.Anchor : Vector3.zero,
            PrimaryAction = () => UnlockFacility(capturedFloor),
            Score = HotelEconomyPresentation.OpportunityScore(
                cost, Sim.Cash, gain, 0f, true, false)
        };
    }

    private static string ClockPhase(SimDayPhase phase) => phase switch
    {
        SimDayPhase.CheckoutPeak => L("Checkout", "退房高峰"),
        SimDayPhase.Midday => L("Midday", "午间整备"),
        SimDayPhase.CheckInPeak => L("Check-in", "入住高峰"),
        SimDayPhase.Evening => L("Evening", "晚间收尾"),
        _ => L("Closing", "打烊结算")
    };

    private void RefreshTop()
    {
        var clock = Sim.Clock;
        string speed = _ledgerOpen || _speed == 0f ? L("  Paused", "  暂停") : _skipTargetMinute >= 0
            ? "  >>>"
            : (_speed == 1f ? "" : "  x" + _speed.ToString("0.##"));

        _dayTimeLabel.text = L(
            "DAY " + clock.CurrentDay + "  " + clock.TimeFormatted,
            "第 " + clock.CurrentDay + " 天  " + clock.TimeFormatted)
            + "  " + ClockPhase(PhaseScheduler.PhaseFor(clock.CurrentMinute))
            + speed;
        _cashLabel.text = "$" + Sim.Cash.ToString("N0");
        _netRateLabel.text = L("Tonight est. ", "今晚预计利润 ") + BookSigned(_economySnapshot.ExpectedDailyNet) + "  ›";
        _netRateLabel.color = _economySnapshot.NetPerMinute >= 0f ? Teal : Coral;

        int planned = Sim.ArrivalsPlannedToday;
        float dailyProgress = planned > 0 ? Mathf.Clamp01((float)Sim.ArrivalsCheckedInToday / planned) : 0f;
        _todayProgressFill.rectTransform.anchorMax =
            new Vector2(dailyProgress, 1f);

        RefreshRoomSummary();
        RefreshJourneyGoal();

        bool safeboxVisible = Sim.Safebox.Balance > 0;
        RefreshReadiness(safeboxVisible);
        _safeboxButton.gameObject.SetActive(safeboxVisible);
        if (!safeboxVisible) return;

        _safeboxLabel.text = L("SAFE  +$", "待收  +$")
                             + Sim.Safebox.Balance.ToString("N0");
        _safeboxFill.rectTransform.anchorMax =
            new Vector2(Mathf.Clamp01(Sim.Safebox.FillRatio), 1f);
        _safeboxButton.interactable = true;
        _safeboxButtonImage.color = Gold;
        _safeboxLabel.color = Ink;
    }

    private void RefreshLegacyTop()
    {
        var clock = Sim.Clock;
        var tonight = Sim.OccupancyForNight(clock.CurrentDay);
        string speed = _skipTargetMinute >= 0
            ? "  >>>"
            : (_speed == 1f ? "" : "  x" + _speed.ToString("0.##"));

        _dayTimeLabel.text = L(
            "DAY " + clock.CurrentDay + "  " + clock.TimeFormatted,
            "第 " + clock.CurrentDay + " 天  " + clock.TimeFormatted)
            + "  " + GameText.T(PhaseScheduler.Label(
                PhaseScheduler.PhaseFor(clock.CurrentMinute)))
            + speed;
        _cashLabel.text = L("CASH  $", "现金  $") + Sim.Cash.ToString("N0");
        _earnedLabel.text = L("EARNED TODAY", "今日已赚")
                            + "  <color=#E8BB54>+$"
                            + Sim.GrossIncomeToday.ToString("N0") + "</color>";
        _occupancyLabel.text = L("TONIGHT", "今晚入住")
                               + "  " + tonight.Fraction;

        _safeboxLabel.text = Sim.Safebox.Balance > 0
            ? L("COLLECT RECEIPTS  +$", "收取回款  +$") + Sim.Safebox.Balance.ToString("N0")
            : L("SAFEBOX PROFIT  $0", "保险箱利润  $0");
        _safeboxFill.rectTransform.anchorMax =
            new Vector2(Mathf.Clamp01(Sim.Safebox.FillRatio), 1f);
        _safeboxButton.interactable = Sim.Safebox.Balance > 0;
        _safeboxButtonImage.color = Sim.Safebox.Balance > 0 ? Gold : Slate;
        _safeboxLabel.color = ContrastText(_safeboxButtonImage.color);
    }

    private void RefreshRoomCard()
    {
        int number = RoomSelection.Selected;
        bool contextOpen = _contextSheet != null && _contextSheet.gameObject.activeSelf;
        bool hasRoom = number > 0 && Sim.Rooms.Contains(number);
        bool hasBusiness = _selectedBusiness != null;
        bool hasOpportunity = _opportunityCardOpen && _pinnedOpportunity != null;
        bool visible = !_drawerOpen && !contextOpen && (_sceneRig == null || !_sceneRig.IsFloorOverview)
                       && (hasRoom || hasBusiness || hasOpportunity);
        _roomCard.gameObject.SetActive(visible);
        if (_designPaymentRoom != 0 && (!visible || number != _designPaymentRoom
            || _designPaymentDay != Sim.Clock.CurrentDay || !hasRoom || Sim.Rooms.At(number).state != RoomSimState.Ready))
            _designPaymentRoom = 0;
        if (visible) SetBrowseButton(hasRoom);
        if (!visible)
        {
            _roomStateKey = "";
            return;
        }

        _opportunityBar.gameObject.SetActive(false);
        _alertStrip.gameObject.SetActive(false);

        if (hasRoom)
        {
            RoomRecord room = Sim.Rooms.At(number);
            string key = "room|" + number + "|" + room.state + "|" + room.tier
                         + "|" + Sim.Clearing.IsClearing(number)
                         + "|" + _economySnapshot.ExpectedOccupancy + "|" + Sim.Pricing.PriceFor(Sim.Clock.CurrentDay, room.tier)
                         + "|" + Sim.Cash + "|" + Sim.Materials.Stock
                         + "|" + Sim.Clearing.ProgressOf(number).ToString("0.00")
                         + "|" + Sim.Renovations.DaysRemainingFor(number)+"|"+ServicePriorityRevision+"|"+Mathf.FloorToInt(RoomWorkProgress(number)*20)
                         + "|" + Sim.Journey.State.lastTurnDay + "|" + Sim.Clock.CurrentDay
                         + (Sim.Clearing.IsClearing(number) || HasTurnoverJob(room.state) ? DispatchKey(number) : "")
                         + (ListedForReturn(number) ? "|" + Sim.PostcardProgress() + "|" + Sim.Rooms.SellableCount : "");
            if (_roomStateKey == key) return;
            _roomStateKey = key;
            ConfigureRoomCard(room);
            FitSceneActionCard();
            return;
        }

        if (hasBusiness)
        {
            string key = "business|" + _selectedBusiness.Kind + "|" + Sim.Cash
                         + "|" + Sim.DeskQueueLength + "|" + Sim.Staff.Count + "|" + Sim.HasPersonalCheckIn()
                         + "|" + Sim.ActiveDeskPosts + "|" + Sim.DeskOldestWaitMinutes;
            if (_roomStateKey == key) return;
            _roomStateKey = key;
            ConfigureBusinessCard(_selectedBusiness);
            FitSceneActionCard();
            return;
        }

        string opportunityKey = "opportunity|" + _pinnedOpportunity.Key + "|" + Sim.Cash;
        if (_roomStateKey == opportunityKey) return;
        _roomStateKey = opportunityKey;
        ConfigureOpportunityCard(_pinnedOpportunity);
        FitSceneActionCard();
    }

    private void RefreshLegacyRoomCard()
    {
        int number = RoomSelection.Selected;
        bool contextOpen = _contextSheet != null && _contextSheet.gameObject.activeSelf;
        bool valid = !_drawerOpen && !contextOpen && number > 0 && Sim.Rooms.Contains(number);
        _roomCard.gameObject.SetActive(valid);
        if (!valid)
        {
            _lastSelectedRoom = number;
            _roomStateKey = "";
            return;
        }

        RoomRecord room = Sim.Rooms.At(number);
        string key = number + "|" + room.state + "|"
                     + Sim.Clearing.ProgressOf(number).ToString("0.00") + "|"
                     + Sim.Renovations.DaysRemainingFor(number) + "|"
                     + Sim.Cash + "|" + Sim.Materials.Stock;
        if (_lastSelectedRoom == number && _roomStateKey == key) return;

        _lastSelectedRoom = number;
        _roomStateKey = key;
        ConfigureRoomCard(room);
    }

    private void ConfigureRoomCard(RoomRecord room)
    {
        int number = room.number;
        var construction = Sim.Renovations.JobFor(number);
        _roomTitle.text = L("ROOM ", "房间 ") + number + "  ·  "
            + (construction != null ? L(construction.isReclaim ? "RESTORING" : "RENOVATING", construction.isReclaim ? "修复中" : "装修中")
                : room.state == RoomSimState.Ruined ? StateCaption(5) : GameText.T(RoomStatePalette.WordOf(room.state)));

        if (Sim.Renovations.IsRenovating(number))
        {
            int days = Sim.Renovations.DaysRemainingFor(number);
            _roomHeadline.text = L("WORK PROGRESS ", "施工进度 ") + Mathf.RoundToInt(construction.Progress * 100f) + "%";
            _roomDetail.text = construction.Express
                ? WorkshopNotice(construction.workshopDue) + "\n" + L("Old room · paid in full.", "按老房挂牌，已付清工程款。")
                : WorkDays(days) + L(" until handover. Clean and inspect before selling.",
                "后交付，清洁验房后可接待。") + "\n"
                + ListingTerms(construction, number);
            SetRoomButton(
                _roomPrimary,
                _roomPrimaryLabel,
                L("FOCUS IN HOTEL", "查看场景位置"),
                () => FocusRoom(number),
                true,
                Teal);
            SetRoomButton(
                _roomSecondary,
                _roomSecondaryLabel,
                L("WORK DETAILS", "查看施工详情"),
                OpenAssetsForSelectedRoom,
                true,
                Ink);
            return;
        }

        if (room.state == RoomSimState.Ruined)
        {
            ConfigureRestorationCard(number);
            return;
        }

        if (room.state == RoomSimState.Blocked)
        {
            ConfigureFaultCard(number);
            return;
        }

        if (room.state == RoomSimState.Occupied && !Sim.HasActiveStay(number))
        {
            ConfigureDepartureCard(number);
            return;
        }
        if(ConfigureServiceRoom(room))return;
        ConfigureInvestmentCard(room);

        SetRoomButton(
            _roomSecondary,
            _roomSecondaryLabel,
            StudioEntrance(number),
            () => OpenRoomStudio(RoomSelection.Selected),
            true,
            Ink);
        AddRoomHandover(room);
    }

    private void ConfigureLegacyRoomCard(RoomRecord room)
    {
        int number = room.number;
        int currentRate = room.state == RoomSimState.Ruined
            ? 0
            : Sim.Pricing.PriceFor(Sim.Clock.CurrentDay, room.tier);
        var construction = Sim.Renovations.JobFor(number);
        _roomTitle.text = L("ROOM ", "房间 ") + number + "  ·  "
            + (construction != null ? L(construction.isReclaim ? "RESTORING" : "RENOVATING", construction.isReclaim ? "修复中" : "装修中")
                : GameText.T(RoomStatePalette.WordOf(room.state)));

        if (Sim.Renovations.IsRenovating(number))
        {
            int days = Sim.Renovations.DaysRemainingFor(number);
            _roomHeadline.text = L("WORK IN PROGRESS", "施工进行中");
            _roomDetail.text = L(
                WorkDays(days) + " until handover. Clean before sale.",
                days + " 天后交付，完工后仍需清洁才能重新出售。");
            SetRoomButton(_roomPrimary, _roomPrimaryLabel, L("GO TO ROOM", "前往房间"),
                () => NavigateToRoom(number), true, Teal);
            SetRoomButton(_roomSecondary, _roomSecondaryLabel, L("VIEW PROJECT", "查看项目"),
                OpenAssetsForSelectedRoom, true, Ink);
            return;
        }

        if (room.state == RoomSimState.Ruined)
        {
            int nightly = Sim.Pricing.PriceFor(Sim.Clock.CurrentDay, RoomTier.Basic);
            _roomHeadline.text = L("OFF MARKET", "尚未营业")
                                 + "  ·  <color=#297A6E>$" + nightly
                                 + L("/night potential", "/晚潜力") + "</color>";
            _roomDetail.text = Sim.Clearing.IsClearing(number)
                ? L("Housekeeping recovery ", "客房部清理进度 ")
                  + Sim.Clearing.ProgressOf(number).ToString("P0") + "."
                : L(
                    "Inspect the room in the hotel. Investment plans stay in Assets.",
                    "先在场景中查看房间；复原成本、停业时间和回本统一放在“资产”。");

            SetRoomButton(_roomPrimary, _roomPrimaryLabel, L("GO TO ROOM", "前往房间"),
                () => NavigateToRoom(number), true, Teal);
            SetRoomButton(_roomSecondary, _roomSecondaryLabel, L("INVESTMENT PLANS", "投资方案"),
                OpenAssetsForSelectedRoom, true, Ink);
            return;
        }

        if (room.state == RoomSimState.Blocked)
        {
            FurnitureInstance broken = FirstBrokenFurniture(number);
            _roomHeadline.text = L("REVENUE STOPPED", "收入已中断")
                                 + "  ·  <color=#C65B46>-$" + currentRate
                                 + L("/sellable night", "/可售夜") + "</color>";
            _roomDetail.text = broken == null
                ? L("This room is blocked. Go to the door to inspect the live problem.",
                    "房间已封闭；前往门口查看现场问题。")
                : L(
                    "A required " + FurnitureCatalog.Get(broken.kindId).name
                    + " is broken. Repair decisions are available from Assets.",
                    "必要家具 " + FurnitureCatalog.Get(broken.kindId).name
                    + " 已故障；维修支出统一在“资产”中处理。");
            SetRoomButton(_roomPrimary, _roomPrimaryLabel, L("GO TO INCIDENT", "前往故障点"),
                () => NavigateToRoom(number), true, Teal);
            SetRoomButton(_roomSecondary, _roomSecondaryLabel, L("VIEW REPAIR", "查看维修"),
                OpenAssetsForSelectedRoom, true, Ink);
            return;
        }

        _roomHeadline.text = "<color=#297A6E>$" + currentRate + "</color> / "
                             + L("night", "晚") + "  ·  "
                             + OperationalRoomHeadline(room.state);
        _roomDetail.text = OperationalRoomDetail(room.state);
        SetRoomButton(_roomPrimary, _roomPrimaryLabel,
            room.state == RoomSimState.Occupied
                ? L("GO TO DOOR", "前往门口")
                : L("GO TO ROOM", "前往房间"),
            () => NavigateToRoom(number),
            true,
            Teal);
        SetRoomButton(_roomSecondary, _roomSecondaryLabel, L("ROOM VALUE", "房间价值"),
            OpenAssetsForSelectedRoom, true, Ink);
    }

    private void ConfigureBusinessCard(HotelBusinessHotspot business)
    {
        _roomTitle.text = business.DisplayName.ToUpperInvariant();

        if (business.Kind == HotelBusinessKind.Reception)
        {
            _roomTitle.text = L("Front desk", "前台接待");
            if (Sim.HasPersonalCheckIn())
            {
                _roomHeadline.text = Sim.Postcard.firstDay == 0
                    ? L("Ms Lin is here for her first stay", "林女士抵达  ·  第一次入住")
                    : L("A guest needs a room", "有客人可以办理入住");
                _roomDetail.text = L("Match the guest's wish to earn a tip. Staff can handle the rest.",
                    "为旅客选一间合心意的房，赚取小费。其余订单由前台接手。");
                SetRoomButton(_roomPrimary, _roomPrimaryLabel, L("Choose a key", "亲自接待"), OpenKeyService, true, Teal);
                SetRoomButton(_roomSecondary, _roomSecondaryLabel, L("Review shifts", "查看班表"), ShowRota, true, Walnut);
                return;
            }
            HiringInteraction hiring = FindFirstObjectByType<HiringInteraction>();
            StaffMember candidate = BestCandidate(hiring, StaffRole.Reception);
            int fee = candidate != null ? hiring.SigningCostFor(candidate) : 0;
            bool offer = candidate != null && CountStaff(StaffRole.Reception) < ServiceCapacityModel.MaxDeskPosts
                && Sim.Cash >= fee && Sim.Staff.OnDutyCountOfRole(StaffRole.Reception) == CountStaff(StaffRole.Reception);
            _roomHeadline.text = DeskAttendance();
            _roomDetail.text = Sim.CurrentCheckInsPerHour.ToString("0.0") + L("/hour · ", " 单/小时 · ")
                + (offer ? candidate.DisplayName + L(" wage $", " 日薪 $") + candidate.DailyWage : DeskAdvice());
            SetRoomButton(
                _roomPrimary, _roomPrimaryLabel,
                offer ? L("Review ", "查看应聘者 ") + candidate.DisplayName + "  $" + fee : L("REVIEW SHIFTS", "查看班表"),
                offer ? (System.Action)(() => ReviewCandidate(candidate)) : ShowRota, true, Gold);
            SetRoomButton(
                _roomSecondary,
                _roomSecondaryLabel,
                offer ? L("REVIEW SHIFTS", "查看班表") : L("FOCUS LOCATION", "查看位置"),
                offer ? (System.Action)ShowRota : () => FocusBusiness(business),
                true,
                Ink);
            return;
        }

        bool unlocked;
        int floor;
        int cost;
        float gain;
        switch (business.Kind)
        {
            case HotelBusinessKind.Gym:
                unlocked = FacilitySystem.GymUnlocked;
                floor = FacilitySystem.GymFloor;
                cost = FacilitySystem.GymCost;
                gain = 1.5f;
                break;
            case HotelBusinessKind.Casino:
                unlocked = FacilitySystem.CasinoUnlocked;
                floor = FacilitySystem.CasinoFloor;
                cost = FacilitySystem.CasinoCost;
                gain = 3.5f;
                break;
            case HotelBusinessKind.Pool:
                unlocked = FacilitySystem.PoolUnlocked;
                floor = FacilitySystem.PoolFloor;
                cost = FacilitySystem.PoolCost;
                gain = 5f;
                break;
            default:
                unlocked = true;
                floor = FacilitySystem.RestaurantFloor;
                cost = 0;
                gain = Sim.ActiveStayCount * 8f / HotelEconomyPresentation.RealMinutesPerGameDay;
                break;
        }

        _roomHeadline.text = unlocked ? L("FACILITY OPEN", "设施已经开放") : L("EXPANSION AVAILABLE", "可以扩建");
        _roomDetail.text = FacilityImpactText(business.Kind)
            + (unlocked ? "" : "\n" + L("Investment $", "投资 $") + cost);

        if (unlocked)
        {
            SetRoomButton(
                _roomPrimary,
                _roomPrimaryLabel,
                L("VIEW HOTEL PULSE", "查看酒店经营"),
                () => SelectTab(DeskTab.Overview),
                true,
                Teal);
        }
        else
        {
            int capturedFloor = floor;
            SetRoomButton(
                _roomPrimary,
                _roomPrimaryLabel,
                Sim.Cash >= cost
                    ? L("UNLOCK  $", "解锁  $") + cost
                    : L("EARN $", "还差 $") + (cost - Sim.Cash),
                () => UnlockFacility(capturedFloor),
                Sim.Cash >= cost,
                Gold);
        }

        SetRoomButton(
            _roomSecondary,
            _roomSecondaryLabel,
            L("FOCUS LOCATION", "查看位置"),
            () => FocusBusiness(business),
            true,
            Ink);
    }

    private void ConfigureOpportunityCard(OpportunityModel opportunity)
    {
        _roomTitle.text = L("BEST OPPORTUNITY", "当前最佳机会");
        _roomHeadline.text = opportunity.Title;
        _roomDetail.text = opportunity.Detail
                           + (opportunity.Cost > 0
                               ? "\n" + L("Available $", "可用现金 $") + Sim.Cash
                                 + L("  ·  investment $", "  ·  投资 $") + opportunity.Cost
                               : "");
        SetRoomButton(
            _roomPrimary,
            _roomPrimaryLabel,
            opportunity.PrimaryLabel,
            opportunity.PrimaryAction,
            opportunity.Cost <= Sim.Cash || opportunity.Cost == 0,
            opportunity.Kind == OpportunityKind.StopLoss ? Coral : Gold);
        SetRoomButton(
            _roomSecondary,
            _roomSecondaryLabel,
            L("FOCUS LOCATION", "查看位置"),
            () => FocusOpportunity(opportunity),
            opportunity.RoomNumber > 0
            || opportunity.Business != null
            || opportunity.Anchor != Vector3.zero,
            Ink);
    }

    private bool _serviceAlert;

    private void RefreshAlerts()
    {
        _serviceAlert = false;
        BreakdownSystem breakdown = FindFirstObjectByType<BreakdownSystem>();
        int active = breakdown != null ? breakdown.ActiveCount : 0;
        float loss = breakdown != null ? breakdown.EstimatedLossPerMinute(Sim) : 0f;
        ManagerPhone phone = ManagerPhone.Instance;
        if (Sim.AlarmPending && !_drawerOpen && _sceneTimeControls != null && _sceneTimeControls.gameObject.activeInHierarchy)
        {
            _alertStrip.gameObject.SetActive(true);
            _alertLabel.text = L("Alarm ", "火警 ") + Sim.Alarm.room + L("    ·    Due ", " 房   ·   截至 ") + EventTime(Sim.Alarm.deadline);
            _alertLabel.color = RevivalPaper;
            _alertGoLabel.text = L("Review", "处理");
            return;
        }
        int serviceNotes = phone != null ? phone.Notes.Count : 0;
        bool visible = (active > 0 || serviceNotes > 0)
                       && !_drawerOpen
                       && _sceneTimeControls != null && _sceneTimeControls.gameObject.activeInHierarchy
                       && !_opportunityCardOpen
                       && RoomSelection.Selected <= 0
                       && _selectedBusiness == null;
        _alertStrip.gameObject.SetActive(visible);
        if (!visible) return;

        if (active > 0)
        {
            _alertLabel.text = L("AT RISK -$", "损失 -$")
                               + FormatRate(loss)
                               + L("/day · ", "/天 · ")
                               + active
                               + L(active == 1 ? " issue" : " issues", " 个问题");
            _alertLabel.color = RevivalPaper;
        }
        else
        {
            _serviceAlert = true;
            var note = phone.Notes[serviceNotes - 1];
            _alertLabel.text = (note.Floor + 1) + L("F  Service", "F  服务事件")
                + (serviceNotes > 1 ? "  +" + (serviceNotes - 1) : "");
            _alertLabel.color = RevivalPaper;
        }
        _alertGoLabel.text = _serviceAlert && Walking ? L("Walk", "前往") : L("Review", "查看");
    }

    private void RefreshCameraReturn()
    {
        ManagerCameraRig rig = FindFirstObjectByType<ManagerCameraRig>();
        bool visible = _hudMode == WorldHudMode.Operations
                       && rig != null
                       && !rig.IsFollowingTarget
                       && !_drawerOpen;
        if(_sceneInput!=null&&_sceneInput.IsDirectorMode)visible=false;
        _returnToManager.gameObject.SetActive(visible);
        if (visible)
        {
            var manager = FindFirstObjectByType<ManagerController>();
            var label = _returnToManager.GetComponentInChildren<TextMeshProUGUI>();
            if (manager != null && label != null)
                label.text = L("< MANAGER · ", "< 返回经理 · ")
                    + (FloorMath.FloorIndexForY(manager.transform.position.y) + 1) + L("F", "楼");
        }
    }

    private void RefreshLegacyAlerts()
    {
        ManagerPhone phone = ManagerPhone.Instance;
        bool visible = phone != null && phone.Notes.Count > 0 && !_drawerOpen;
        _alertStrip.gameObject.SetActive(visible);
        if (!visible) return;

        _displayedNote = phone.Notes[phone.Notes.Count - 1];
        int count = phone.Notes.Count;
        _alertLabel.text = "<color=#D5A447>"
                           + (_displayedNote.Floor + 1) + "F</color>  "
                           + GameText.T(_displayedNote.Title)
                           + (count > 1 ? L("  ·  +", "  ·  另有 ") + (count - 1) : "");
        _alertLabel.color = Color.Lerp(Cream, _displayedNote.Tint, 0.35f);
        _alertGoLabel.text = L("GO", "前往");
    }

    private void NavigateToDisplayedAlert()
    {
        if (Sim.AlarmPending) { ShowAlarmNotice(); return; }
        OpportunityModel loss = BuildBestOpportunity();
        if (loss != null && loss.Kind == OpportunityKind.StopLoss)
        {
            _pinnedOpportunity = loss;
            _opportunityCardOpen = true;
            FocusOpportunity(loss);
            ForceAllRefresh();
            return;
        }

        ManagerPhone phone = ManagerPhone.Instance;
        if (phone != null && phone.Notes.Count > 0)
        {
            ManagerPhone.Note note = phone.Notes[phone.Notes.Count - 1];
            if (Walking)
            {
                if (StartWalk(note.Anchor))
                    ShowToast(_speed == 0 ? L("Route ready. Tap Play to walk.", "路线已标记，点继续后前往。")
                        : L("Walking to the service event.", "正在前往服务现场。"));
                return;
            }
            if (note.Id == "event" && OpenCall(FindFirstObjectByType<DailyEventInteraction>())) return;
            // Reviewing from another floor must never park the manager in the lift.
            FocusWorldPoint(note.Anchor);
            ShowToast(L("Event in view. Choose Walk around to go there.", "已定位，切换亲自走动可前往。"));
            return;
        }

        ShowToast(L("No active service issue.", "当前没有服务问题。"));
    }

    private void NavigateToLegacyAlert()
    {
        ManagerPhone.Instance?.NavigateTo(_displayedNote);
        ShowToast(L("Route set to the latest incident.", "已规划前往最新事件的路线。"));
    }

    private void RefreshContextSheet()
    {
        ContextModel model = BuildContextModel();
        bool visible = model != null && !_drawerOpen;
        _contextSheet.gameObject.SetActive(visible);
        if (!visible)
        {
            _contextStateKey = "";
            return;
        }
        _opportunityBar.gameObject.SetActive(false);
        string key = model.Key + "|" + model.Title + "|" + model.Body + "|" + _safeRoot.rect.width;
        foreach (var item in model.Actions) key += "|" + item.Label + item.Enabled;
        if (_contextStateKey == key) return;

        _contextStateKey = key;
        for (int i = _contextContent.childCount - 1; i >= 0; i--)
        {
            var old = _contextContent.GetChild(i).gameObject;
            old.SetActive(false);
            Destroy(old);
        }

        var title = CreateText("Title", _contextContent, 18f, BookInk, TextAlignmentOptions.MidlineLeft, true);
        title.text = model.Title;
        FitLine(title, 13, 18);
        var titleLayout = title.gameObject.AddComponent<LayoutElement>();
        titleLayout.minHeight = titleLayout.preferredHeight = 30;
        var body = CreateText("Body", _contextContent, 14f, BookMuted, TextAlignmentOptions.TopLeft, false);
        body.text = model.Body;
        body.textWrappingMode = TextWrappingModes.Normal;
        float width = Mathf.Max(240, _safeRoot.rect.width - 56);
        var bodyLayout = body.gameObject.AddComponent<LayoutElement>();
        float bodyHeight = Mathf.Max(23, Mathf.Ceil(body.GetPreferredValues(body.text, width, 0).y) + 5);
        bodyLayout.minHeight = bodyLayout.preferredHeight = bodyHeight;

        // Small decisions share a row. Longer event responses retain the
        // full width. Preserve the touch area even when several jobs are due.
        bool paired = model.Actions.Count == 2 || model.Actions.Count >= 4;
        if (paired)
            foreach (var option in model.Actions)
                if (option.Label.Length > (GameText.UseChinese ? 15 : 24) && model.Actions.Count <= 4) paired = false;
        int rows = 0;
        for (int i = 0; i < model.Actions.Count;)
        {
            int columns = paired && i+1 < model.Actions.Count ? 2 : 1;
            var row = CreateRect("ChoiceRow" + rows++, _contextContent);
            var rowLayout = row.gameObject.AddComponent<LayoutElement>();
            rowLayout.minHeight = rowLayout.preferredHeight = 48;
            for (int j = 0; j < columns; ++j)
            {
                var captured = model.Actions[i++];
                Color tint = captured.Color == Ink || captured.Color == Slate ? Hex("#E9DFCB") : captured.Color;
                Button button = CreateButton("Action", row, out var rect, out var label, captured.Label, tint, () =>
                {
                    if (_contextStateKey != key || !_contextSheet.gameObject.activeInHierarchy) return;
                    _contextStateKey = "";
                    captured.Invoke?.Invoke();
                    ForceAllRefresh();
                });
                SetAnchors(rect, new Vector2((float)j/columns,0), new Vector2((float)(j+1)/columns,1),
                    new Vector2(j == 0 ? 0 : 4,0), new Vector2(j+1 == columns ? 0 : -4,0));
                button.interactable = captured.Enabled;
                if (tint != captured.Color) label.color = BookInk;
                FitLine(label, 11, 15);
            }
        }
        float height = 26 + 8 + 30 + bodyHeight + (rows+1)*5 + rows*48;
        SetAnchors(_contextSheet, Vector2.zero, Vector2.right, new Vector2(10,88), new Vector2(-8,88+height));
    }

    private StaffAgent _inspectedWorker;

    private ContextModel BuildContextModel()
    {
        _inspectedWorker = null;
        BreakdownSystem breakdown = FindFirstObjectByType<BreakdownSystem>();
        if (breakdown != null && breakdown.PanelOpen)
        {
            var model = NewContext(
                "breakdown|" + breakdown.PanelTitle + "|" + breakdown.PanelDetail,
                breakdown.PanelTitle,
                breakdown.PanelDetail);
            AddContext(model, L("FIX IT YOURSELF", "经理亲自处理"),
                () => breakdown.ResolvePanel(BreakdownFix.DIY), true, Gold);
            AddContext(model, L("SEND HOUSEKEEPING", "派客房部处理"),
                () => breakdown.ResolvePanel(BreakdownFix.SendStaff),
                breakdown.HasHousekeeper, Teal);
            AddContext(model, L("DUCT TAPE · TEMPORARY", "胶带应急 · 明天复发"),
                () => breakdown.ResolvePanel(BreakdownFix.DuctTape), true, Ink);
            if (breakdown.CanLockPanelRoom)
                AddContext(model, L("CLOSE THE ROOM", "封闭房间"),
                    () => breakdown.ResolvePanel(BreakdownFix.LockRoom), true, Coral);
            return model;
        }

        FireAlarmIncident fire = FindFirstObjectByType<FireAlarmIncident>();
        if (fire != null && fire.PanelOpen)
        {
            var model = NewContext(
                "fire|" + fire.ActiveRoomNumber,
                L("FIRE ALARM · ROOM ", "火警 · 房间 ") + fire.ActiveRoomNumber,
                L("A guest is smoking in bed. The fire department is already writing the $"
                  + FireAlarmIncident.FineAmount + " fine.",
                  "住客在床上吸烟；消防部门已经开出 $" + FireAlarmIncident.FineAmount + " 罚单。"));
            AddContext(model, L("REMOVE THE GUEST", "请住客离店"),
                () => fire.ResolvePanel(true), true, Coral);
            AddContext(model, L("LET IT SLIDE", "暂不追究"),
                () => fire.ResolvePanel(false), true, Ink);
            return model;
        }

        DailyEventInteraction daily = FindFirstObjectByType<DailyEventInteraction>();
        if (daily != null && daily.PanelOpen && daily.HasActiveEvent)
        {
            var model = NewContext(
                "event|" + daily.ActiveEventTitle,
                GameText.T(daily.ActiveEventTitle),
                GameText.T(daily.ActiveEventBlurb));
            AddContext(model,L("Review options    ·    Due ","比较方案    ·    截至 ") + EventTime(daily.Today.Deadline),
                () => OpenCall(daily),true,Gold);
            return model;
        }

        ComplaintInteraction complaint = FindFirstObjectByType<ComplaintInteraction>();
        if (complaint != null && complaint.PanelOpen)
        {
            var model = NewContext(
                "complaint",
                L("ANGRY GUEST AT RECEPTION", "前台有愤怒住客"),
                L("Choose a response. This affects cash, rating and staff morale.",
                  "处理方式会影响现金、评分与员工士气。"));
            AddContext(model, L("COMPENSATE HALF A NIGHT", "赔偿半晚房费"),
                () => complaint.ResolvePanel(ComplaintChoice.Pay), true, Gold);
            AddContext(model, L("REFUSE COMPENSATION", "拒绝赔偿"),
                () => complaint.ResolvePanel(ComplaintChoice.ColdShoulder), true, Ink);
            AddContext(model, L("ESCALATE THE ARGUMENT", "升级争执"),
                () => complaint.ResolvePanel(ComplaintChoice.Fight), true, Coral);
            return model;
        }

        ManagerInteraction staffInteraction = FindFirstObjectByType<ManagerInteraction>();
        if (staffInteraction != null
            && staffInteraction.ActiveHudState != ManagerInteraction.HudState.None)
        {
            StaffAgent agent = staffInteraction.ActiveHudAgent;
            StaffMember member = agent != null ? agent.Member : null;
            switch (staffInteraction.ActiveHudState)
            {
                case ManagerInteraction.HudState.ToiletGuest:
                {
                    var model = NewContext(
                        "toilet_guest",
                        L("PRIVACY COMPLAINT", "厕所隐私投诉"),
                        L("You opened an occupied public-toilet stall. The guest demands an apology.",
                          "你打开了有人使用的公共厕所隔间，住客要求正式道歉。"));
                    AddContext(model, L("APOLOGIZE + $30", "道歉并赔偿 $30"),
                        staffInteraction.ResolveToiletGuestWithCompensation, true, Gold);
                    AddContext(model, L("APOLOGIZE ONLY", "只道歉"),
                        staffInteraction.ResolveToiletGuestWithApology, true, Ink);
                    AddContext(model, L("ARGUE WITH THE GUEST", "与住客争辩"),
                        staffInteraction.ResolveToiletGuestByArguing, true, Coral);
                    return model;
                }
                case ManagerInteraction.HudState.CaughtSlacking:
                {
                    var model = NewContext(
                        "caught|" + member?.DisplayName,
                        L("CAUGHT SLACKING · ", "抓到摸鱼 · ") + StaffAgentSpawner.GivenName(member),
                        RoleName(member != null ? member.Role : StaffRole.Manager)
                        + L(" · morale ", " · 士气 ") + member?.Morale);
                    AddContext(model, L("URGE BACK TO WORK", "督促返岗"),
                        () => staffInteraction.ResolveCaughtStaff(CatchChoice.Urge), true, Teal);
                    AddContext(model, L("SCOLD HARD", "严厉训斥"),
                        () => staffInteraction.ResolveCaughtStaff(CatchChoice.Scold), true, Coral);
                    AddContext(model, L("LOOK AWAY", "装作没看见"),
                        () => staffInteraction.ResolveCaughtStaff(CatchChoice.Ignore), true, Ink);
                    return model;
                }
                case ManagerInteraction.HudState.Staff:
                {
                    if (member == null) return null;
                    _inspectedWorker = agent;
                    bool onDuty = agent.ShiftState == StaffShiftState.OnDuty;
                    bool field = member.Role == StaffRole.Housekeeper || member.Role == StaffRole.Inspector;
                    string detail = WorkerStatus(member) + L("   ·   Morale ", "   ·   士气 ") + member.Morale;
                    if (agent.ShiftState == StaffShiftState.Arriving)
                        detail += Time.timeScale == 0 ? L("\nPaused. Resume to reach the post.", "\n营业暂停。继续后前往岗位。")
                            : L("\nNot taking orders yet.", "\n正在前往岗位，尚未接单。");
                    var model = NewContext("staff|" + agent.GetInstanceID(), EmployeeName(member), detail);
                    if (onDuty && field)
                    {
                        AddContext(model, L("Assign a room", "指定房间"), staffInteraction.BeginAssignActiveStaff, true, Teal);
                        AddContext(model, L("Hurry · morale −3", "催促加快 · 士气 −3"), staffInteraction.HurryActiveStaff, true, Ink);
                    }
                    if (staffInteraction.ActiveStaffCanBeInterrogated)
                        AddContext(model, L("Question delay", "质询延误"), staffInteraction.InterrogateActiveStaff, true, Gold);
                    AddContext(model, L("Employee profile", "员工档案"), () =>
                    {
                        staffInteraction.CloseActiveStaff();
                        ShowEmployee(member);
                    }, true, Ink);
                    AddContext(model, L("Close", "关闭"), staffInteraction.CloseActiveStaff, true, Slate);
                    return model;
                }
                case ManagerInteraction.HudState.AssignRoom:
                {
                    IReadOnlyList<Room2DEntity> candidates = staffInteraction.CommandRoomCandidates;
                    var model = NewContext(
                        "assign|" + member?.DisplayName + "|" + candidates.Count,
                        L("ASSIGN ROOM · ", "指定房间 · ") + StaffAgentSpawner.GivenName(member),
                        candidates.Count > 0
                            ? L("Choose from the live queue. You can also tap another valid room in the hotel.",
                                "从实时任务列表中选择；也可以直接点击场景中的其他有效房间。")
                            : L("No rooms currently need this role.", "当前没有房间需要该岗位。"));
                    int visibleCount = Mathf.Min(6, candidates.Count);
                    for (int i = 0; i < visibleCount; i++)
                    {
                        Room2DEntity room = candidates[i];
                        int floor = FloorMath.FloorIndexForY(room.transform.position.y) + 1;
                        AddContext(model,
                            L("ROOM ", "房间 ") + room.roomNumber + " · " + floor + "F · "
                            + room.GetStateDisplayName(),
                            () => staffInteraction.AssignCommandRoom(room), true, Teal);
                    }
                    AddContext(model, L("CANCEL", "取消"),
                        staffInteraction.CancelCommandRoom, true, Ink);
                    return model;
                }
                case ManagerInteraction.HudState.RoomFlaw:
                {
                    var model = NewContext(
                        "room_flaw",
                        L("INSPECTION FLAW FOUND", "验房发现问题"),
                        L("Return the nearby room to housekeeping before it reaches a guest.",
                          "在住客入住前，把附近房间退回客房部重新清洁。"));
                    AddContext(model, L("RETURN TO CLEANING", "退回清洁"),
                        staffInteraction.SendNearbyFlawedRoomBack, true, Coral);
                    return model;
                }
            }
        }

        ElevatorController elevator = ElevatorController.Instance;
        // A save can place the manager inside the car while the player is
        // inspecting a different floor. Only a walk at the lift needs the picker.
        if (Walking && elevator != null && elevator.PanelOpen && RoomSelection.Selected <= 0 &&
            _selectedBusiness == null && (_sceneRig == null || _sceneRig.ViewedFloor == elevator.CurrentFloor) &&
            (Walker == null || !Walker.HasWalk))
        {
            var model = NewContext(
                "elevator|" + elevator.CurrentFloor,
                L("ELEVATOR", "电梯"),
                HotelFloorPlan.Floors <= FacilitySystem.GymFloor
                ? L("Choose your destination.", "选择要去的楼层。")
                : L("Locked floors open an estimate. No charge for viewing.", "未开放楼层可查看扩建方案，查看不扣款。"));
            for (int f = HotelFloorPlan.Floors - 1; f >= 0; f--)
            {
                int floor = f;
                bool accessible = FacilitySystem.FloorAccessible(floor);
                string label = SceneFloorName(floor);
                if (!accessible) label += L(" · Quote", " · 造价");
                else if (floor == elevator.CurrentFloor) label += L(" · HERE", " · 当前");
                AddContext(model, label, () =>
                {
                    if (!FacilitySystem.FloorAccessible(floor))
                    {
                        OpenInvestmentPage(0);
                        _facilityQuote = floor;
                        ForceDrawerRefresh();
                        return;
                    }
                    if (!elevator.SelectFloor(floor, out string message)
                        && !string.IsNullOrEmpty(message))
                        ShowToast(GameText.T(message));
                }, floor != elevator.CurrentFloor, accessible ? Teal : Gold);
            }
            return model;
        }

        RoomDoor door = RoomDoor.ActivePrompt;
        if (door != null && door.Room != null)
        {
            int number = door.Room.roomNumber;
            string hint = door.StateHint;
            if (Sim.Rooms.Contains(number))
            {
                int state = Bucket(Sim, Sim.Rooms.At(number));
                if (state == 5) hint = L("Not open. Clear the debris or fund restoration.", "客房待复原，可派人清废或出资复原。");
                if (state == 6) hint = L("Work in progress.", "员工正在施工。");
            }
            var model = NewContext(
                "door|" + door.Room.roomNumber + "|" + door.Room.currentState,
                Walking ? L("At door ", "已到 ") + door.Room.roomNumber + L("", " 房门口")
                    : L("ROOM ", "房间 ") + door.Room.roomNumber,
                hint
                + (door.Room.currentState == Room2DState.Occupied
                    ? L(" Entry is optional; incidents can be handled from the corridor.",
                        " 无需为处理故障强行进入，门外即可维修。")
                    : ""));
            AddContext(model, L("SWIPE KEY & ENTER", "刷卡进入"),
                door.ConfirmEntry, true,
                door.Room.currentState == Room2DState.Occupied ? Coral : Teal);
            AddContext(model, L("Stay outside", "留在门外"),
                door.DeclineEntry, true, Ink);
            return model;
        }

        return null;
    }

    private static ContextModel NewContext(string key, string title, string body)
    {
        return new ContextModel { Key = key, Title = title, Body = body };
    }

    private static void AddContext(
        ContextModel model,
        string label,
        Action action,
        bool enabled,
        Color color)
    {
        model.Actions.Add(new ContextAction
        {
            Label = label,
            Invoke = action,
            Enabled = enabled,
            Color = color,
        });
    }

    private void RefreshDrawerIfChanged()
    {
        if (!_drawerOpen) return;
        if (_empireMapOpen) { RefreshEmpireMap(); return; }
        string key = BuildDrawerStateKey();
        if (_drawerStateKey == key)
        {
            RefreshOpeningOrder();
            return;
        }
        _drawerStateKey = key;
        RebuildDrawer();
    }

    private string BuildDrawerStateKey()
    {
        if (Sim == null) return "";
        if (_tab == DeskTab.Overview && _letterOpen)
            return "postcard|" + LetterStateKey() + "|" + Sim.Clock.CurrentDay + "|" + Sim.Postcard.collected;
        string common = _tab + "|" + ManagerReputation.Prestige + "|" + _economySnapshot.ExpectedDailyNet + "|" + Sim.Clock.CurrentDay + "|" + Sim.Cash + "|"
                        + Sim.GrossIncomeToday + "|" + Sim.Safebox.Balance + "|"
                        + Sim.RoomIncomeToday + "|" + Sim.MiscIncomeToday + "|"
                        + Sim.UnsettledRoomRevenue + "|" + Sim.Materials.Stock + "|"
                        + Sim.Rooms.BlockedCount + "|" + Sim.Safebox.Level + "|" + Sim.Payroll.Owed + "|"
                        + RoomSelection.Selected + "|" + Sim.OperatingStyle + "|" + Sim.ClearRuinsFirst + "|" + Sim.Journey.Stage + "|" + Sim.Journey.State.profitableStreak;
        if (_tab == DeskTab.Overview && _hotelPage == 3)
            common += "|" + Sim.CanVisit + "|" + (Sim.Clock.CurrentMinute >= DelegationPolicy.VisitMinute);
        if (_tab == DeskTab.Overview && _hotelPage == 0 && Sim.Scale == HotelScale.LaneInn && Sim.Journey.Stage < 5)
        {
            var first = Sim.Journey.State;
            common += "|" + first.longestStreak + "|" + first.firstSignatureStay + "|"
                + first.restored.Count + "|" + first.renovated.Count + "|" + Sim.ServiceableRooms + "|"
                + Sim.ServiceableRenovations + "|" + Sim.HasPersonalCheckIn() + "|" + LetterStateKey();
        }
        switch (_tab)
        {
            case DeskTab.Rooms: return common + "|" + (_roomPage == 2 ? Sim.Clock.CurrentMinute/5 : 0) + "|" + (_paidRestore
                    ? WorkshopKey(_floorReview?.numbers.Count ?? Mathf.Max(1,_restoreBatchSize)) : 0)
                    + "|" + Sim.Clearing.Count + "|" + Sim.Clearing.RemainingVisits + "|" + Sim.Rooms.DirtyBacklog + "|" + Sim.Rooms.SellableCount + "|" + Sim.Renovations.RoomsUnderRenovation;
            case DeskTab.Overview when _hotelPage == 0 && Sim.PropertySales.Goal>0:
                return common + "|" + Sim.ServiceableRooms + "|" + Sim.ServiceableRenovations + "|" + Sim.PendingOpenings
                    + "|" + Sim.PropertySales.total + "|" + GroupKey() + "|" + OccupiedRoomSales() + "|" + Sim.HasPersonalCheckIn()
                    + "|" + Sim.TodaysVisit.room + "|" + Sim.Special.room + "|" + Sim.RemainingWalkIns
                    + "|" + Sim.Rooms.DirtyBacklog + "|" + Sim.Overflow.Balance + "|" + Sim.Clearing.RemainingVisits
                    + "|" + Sim.DeskQueueLength + "|" + Sim.OccupancyForNight(Sim.Clock.CurrentDay).Fraction;
            case DeskTab.Overview when _hotelPage == 1 && _receiptPage < 0:
                var tonight = _economySnapshot.Tonight;
                return common + "|" + tonight.Ready + "|" + tonight.Remaining + "|" + tonight.CanServe
                    + "|" + tonight.TooLate + "|" + Sim.HasPersonalCheckIn() + "|" + Sim.Overflow.Balance
                    + "|" + Sim.TodaysVisit.room + "|" + _visitsOpen
                    + "|" + Sim.Special.room + "|" + Sim.Special.sold + "|" + tonight.SpecialRoom + "|" + Sim.ProjectReceipts.Count;
            case DeskTab.Pricing:
                return common + "|" + Sim.Pricing.DefaultTemplate + (_ratePage == 3 ? "|" + SpecialKey()
                    : Sim.TakesGroups && (_ratePage == 2 || _ratePage == 4) ? "|" + GroupKey() : "");
            case DeskTab.Staff:
                return common + "|" + Sim.Staff.OnDutyCount + "|" + PeopleKey() + "|" + Sim.Rooms.DirtyBacklog
                       + "|" + Sim.Clearing.RemainingVisits + "|" + Sim.Rooms.CountOf(RoomSimState.AwaitingInspection) + "|" + _teamView + "|" + ServicePriorityRevision + "|"
                       + Sim.ActiveDeskPosts + "|" + Sim.DeskQueueLength + "|" + Sim.DeskOldestWaitMinutes / 5 + "|"
                       + Sim.Rooms.SellableCount + "|" + Sim.Clock.CurrentMinute / 10 + "|"
                       + Sim.Shifts.NightStaffOnDuty + "|"
                       + Sim.Shifts.TierOf(StaffRole.Reception) + "|"
                       + Sim.Shifts.TierOf(StaffRole.Housekeeper) + "|"
                       + Sim.Shifts.TierOf(StaffRole.Inspector);
            case DeskTab.Assets:
                return common + "|" + SelectedWorkKey() + "|" + Sim.Rooms.SellableCount + "|"
                       + Sim.Rooms.CountOf(RoomSimState.Ruined) + "|"
                       + Sim.Rooms.CountOf(RoomSimState.Blocked) + "|"
                       + Sim.Renovations.RoomsUnderRenovation + "|"
                       + HotelEmpireProgress.HotelCount + "|"
                       + FacilitySystem.GymUnlocked + "|"
                       + FacilitySystem.CasinoUnlocked + "|"
                       + FacilitySystem.PoolUnlocked;
            default:
                return common + "|" + Sim.Rooms.DirtyBacklog + "|" + Sim.Overflow.Balance + "|"
                       + Sim.Clearing.Count + "|" + Sim.Rooms.OpenRoomCount + "|" + Sim.Renovations.RoomsUnderRenovation + "|"
                       + Sim.DeskQueueLength + "|"
                       + Sim.OccupancyForNight(Sim.Clock.CurrentDay).Fraction;
        }
    }

    private void RebuildDrawer()
    {
        _orderStatus = null;
        var previousScroll = _drawer.GetComponentInChildren<ScrollRect>();
        float previousScrollPosition = previousScroll != null ? previousScroll.verticalNormalizedPosition : 1f;
        for (int i = _drawerContent.childCount - 1; i >= 0; i--)
        {
            _drawerContent.GetChild(i).gameObject.SetActive(false);
            Destroy(_drawerContent.GetChild(i).gameObject);
        }

        _deskCash.text = L("Cash ", "现金 ") + BookAmount(Sim.Cash);
        switch (_tab)
        {
            case DeskTab.Rooms:
                _drawerTitle.text = L("Rooms", "客房");
                BuildRoomOperations();
                break;
            case DeskTab.Pricing:
                _drawerTitle.text = L("Rates", "房价");
                BuildPricingDesk();
                break;
            case DeskTab.Staff:
                _drawerTitle.text = L("Team", "员工");
                BuildStaffDesk();
                break;
            case DeskTab.Assets:
                _drawerTitle.text = _investmentPage == 3 ? L("District", "街区分店") : L("Invest", "本店投资");
                BuildAssetsDesk();
                break;
            default:
                _drawerTitle.text = _letterOpen ? L("Postcard", "客人来信") : L("Hotel", "我的酒店");
                BuildOverviewDesk();
                break;
        }

        UpdateNavState();
        Canvas.ForceUpdateCanvases();
        var scroll = _drawer.GetComponentInChildren<ScrollRect>();
        if (scroll != null)
        {
            if (_drawerScrollReset) scroll.StopMovement();
            scroll.verticalNormalizedPosition = _drawerScrollReset ? 1f : Mathf.Clamp01(previousScrollPosition);
        }
        _drawerScrollReset = false;
    }

    private void BuildPricingDesk()
    {
        SetPages(_ratePage, L("Rates","房价"), L("Strategy","经营路线"), L("Week","未来七晚"), L("Window","推荐房"),
            Sim.TakesGroups ? L("Groups","团单") : null);
        if (_ratePage == 4 && Sim.TakesGroups) { BuildGroupDesk(); return; }
        if (_ratePage == 3) { BuildSpecialDesk(); return; }
        if (_ratePage == 1) { BuildOperatingStyles(); return; }
        if (_ratePage == 2) { BuildWeeklyRates(); return; }
        AddSection(L("Prices for new bookings", "新订单报价"),
            L("Higher prices raise guest expectations. Current bookings keep the original rate.",
                "高价会提高客人的品质预期。已售订单保留原价。"));

        foreach (PriceTemplate template in Enum.GetValues(typeof(PriceTemplate)))
        {
            PriceTemplate captured = template;
            bool active = Sim.Pricing.DefaultTemplate == template;
            int oldRate = RateForTemplate(template, RoomTier.Old);
            int basicRate = RateForTemplate(template, RoomTier.Basic);
            int betterRate = RateForTemplate(template, RoomTier.Better);
            string label = PriceTemplateName(template)
                           + (active ? L("  · ACTIVE", "  · 当前") : "");
            string detail = PriceTemplateConsequence(template)
                            + L("\nOld $", "\n旧房 $") + oldRate + L("   Basic $", "   标准 $") + basicRate
                            + L("   Better $", "   优质 $") + betterRate + "\n" + PriceForecast(template);
            AddPlanButton(label, detail, () =>
            {
                Sim.Pricing.DefaultTemplate = captured;
                ShowToast(L("New quotes updated. Existing reservations keep their locked price.", "新报价已更新；已售预订仍按下单时锁定的价格结算。"));
                ForceDrawerRefresh();
            }, active ? Gold : Ink, true);
        }

    }

    private void BuildWeeklyRates()
    {
        GroupLink();
        AddSection(L("THE WEEK AHEAD", "未来七晚"),
            L("Sold rooms / available rooms", "已售房间 / 可售容量"));
        foreach (NightOccupancy night in Sim.OccupancyCalendar(7))
        {
            AddInfoCard(
                night.isTonight ? L("TONIGHT", "今晚") : L("DAY ", "第 ") + night.day + L("", " 天"),
                night.Fraction + "   "
                + L("Old room $", "旧房 $") + Sim.Pricing.PriceFor(night.day, RoomTier.Old),
                night.IsFull ? Coral : (night.sold > 0 ? Gold : Slate),
                64f);
        }
    }

    private enum TeamView { Rota, People, Hiring }
    private TeamView _teamView;

    private void SwitchTeamView(TeamView page)
    {
        _teamView = page;
        _planFor = null;
        _drawerScrollReset = true;
        _candidate = _employee = null;
        _personnelChoice = PersonnelChoice.None;
        if (page != TeamView.People) _staffPage = 0;
        ForceDrawerRefresh();
    }

    private string DeskAttendance() =>
        L("Open desks ", "开放柜台 ") + Sim.ActiveDeskPosts + "/" + ServiceCapacityModel.MaxDeskPosts
        + L("  ·  waiting ", "  ·  排队 ") + Sim.DeskQueueLength
        + (Sim.DeskQueueLength > 0 ? L("  ·  oldest ", "  ·  最久 ") + Sim.DeskOldestWaitMinutes + L("m", " 分") : "");

    private string DeskAdvice()
    {
        if (Sim.ActiveDeskPosts == ServiceCapacityModel.MaxDeskPosts)
            return L("All posts full. New staff can cover breaks and nights.", "三岗已满，多招的人只替班或值夜。");
        if (Sim.ActiveDeskPosts < Mathf.Min(ServiceCapacityModel.MaxDeskPosts, Sim.Staff.OnDutyCountOfRole(StaffRole.Reception)))
            return L("Staff in transit or on break. Service starts at the desk.", "有人在途中或暂离，到柜台后开始接单。");
        if (Sim.Staff.OnDutyCountOfRole(StaffRole.Reception) < CountStaff(StaffRole.Reception))
            return L("Check for off-duty staff before you hire.", "有员工轮休或值夜，可以先调整排班。");
        return L("More posts shorten waits. Check the daily wage before hiring.", "增员可分担排队，请先核对每日工资。");
    }

    private void ShowRota()
    {
        SwitchTeamView(TeamView.Rota);
        _empireMapOpen = _letterOpen = false;
        _tab = DeskTab.Staff;
        SetDrawerOpen(true);
    }

    private void ApplyRota()
    {
        HotelSimSceneBridge.Instance?.ApplyShiftPlan();
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ShowToast(L("Roster updated. Today's wages $", "班表已更新，今日工资 $")
            + Sim.Shifts.DailyWageCost(Sim.Staff, Sim.Clock.CurrentDay));
        ForceAllRefresh();
    }

    private void BuildStaffDesk()
    {
        SetPages(_teamView == TeamView.Rota ? 0 : _teamView == TeamView.Hiring ? 1 : 2,
            L("Shifts", "排班"), L("Hire", "招聘"), L("People", "员工档案"));
        if (_teamView == TeamView.People) { BuildEmployeeActions(); return; }
        if (_teamView == TeamView.Hiring) { BuildHiringBoard(); return; }
        BuildRoster();
    }

    private void BuildSelectedRoomPlans(RoomRecord room)
    {
        if (room.state == RoomSimState.Blocked && !Sim.Renovations.IsRenovating(room.number)
            && ShowFaultChoices(room.number)) return;
        AddSection(
            L("ROOM ", "房间 ") + room.number + "  ·  "
            + (Sim.Renovations.IsRenovating(room.number) ? L("UNDER CONSTRUCTION", "施工中") : GameText.T(RoomStatePalette.WordOf(room.state))),
            Sim.Renovations.JobFor(room.number)?.Express == true
                ? L("The workshop restores, cleans and inspects this room.", "街坊工坊负责修旧、打扫和验房。")
            : room.state == RoomSimState.Ruined && !Sim.Clearing.IsClearing(room.number) && !Sim.Renovations.IsRenovating(room.number)
                ? L("Includes extra supplies. After work, compare 7 nights at a ", "含缺料补购。按完工后七晚均价和 ")
                    + Sim.CommissionRate.ToString("P0") + L(" fee. Only sold nights count. Before overhead.",
                        " 佣金试算，未扣固定开支。仅计实际售出晚数。")
                : L("Includes extra supplies. Clean and inspect after handover. Existing bookings keep their rates.",
                    "报价含缺料补购。完工后需清洁验房，旧订单保留锁价。"));

        if (Sim.Renovations.IsRenovating(room.number))
        {
            var job = Sim.Renovations.JobFor(room.number);
            AddInfoCard(
                L(job.isReclaim ? "RESTORING" : "RENOVATING", job.isReclaim ? "房间正在修复" : "房间正在装修")
                    + "  " + Mathf.RoundToInt(job.Progress * 100f) + "%",
                job.Express ? WorkshopNotice(job.workshopDue) + "\n" + L("Order paid  ", "整单已付  ") + BookAmount(job.invoice)
                : WorkDays(job.daysRemaining) + L(" left. Work progresses at closing time.\nPaid in full. Clean after handover.",
                    "后完工，进度在每日结算后更新。\n已支付并开工，交付后还需打扫。"),
                Gold,
                108f);
            var progress = CreatePanel("ConstructionProgressTrack", _drawerContent, BrassLine);
            progress.gameObject.AddComponent<LayoutElement>().preferredHeight = 10f;
            var fill = CreatePanel("CompletedWork", progress, Gold);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(job.Progress, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            DuringConstruction(job, room.number);
            return;
        }

        BuildWorkChoices(room);
    }

    private void BuildFurnitureConfiguration(RoomRecord room)
    {
        var slots = (FurnitureSlot[])Enum.GetValues(typeof(FurnitureSlot));
        for (int start = 0; start < slots.Length; start += 4)
        {
            var row = CreateEmployeeActionRow();
            for (int index = start; index < Mathf.Min(start + 4, slots.Length); index++)
            {
                var selectedSlot = slots[index];
                AddEmployeeAction(row, FurnitureSlotName(selectedSlot),
                    () => { _viewSlot = selectedSlot; _drawerScrollReset = true; ForceDrawerRefresh(); },
                    selectedSlot == _viewSlot ? Teal : Paper, true);
            }
        }
        bool occupied = room.state == RoomSimState.Occupied;
        AddSection(
            L("FURNITURE LOADOUT", "家具配置"),
            occupied
                ? L("The guest is using this room. Choose replacements after checkout.",
                    "客人正在使用房间；退房后才能更换家具。")
                : L("Replace models by slot. Gameplay stats stay tied to the furniture kind; visual variants are cosmetic.",
                    "按位置替换家具。经营数值由家具品类决定，外观方案只改变模型和材质。"));

        IReadOnlyList<FurnitureInstance> roomItems = Sim.Furniture.InRoom(room.number);
        int optionalCount = 0;
        for (int i = 0; i < roomItems.Count; i++)
            if (!FurnitureCatalog.Get(roomItems[i].kindId).IsRequired) optionalCount++;

        {
            FurnitureSlot slot = _viewSlot;
            FurnitureInstance current = FurnitureInSlot(roomItems, slot);
            FurnitureKind currentKind = current == null
                ? default
                : FurnitureCatalog.Get(current.kindId);
            string currentLabel = current == null
                ? L("Empty slot", "空置")
                : GameText.T(currentKind.name) + L(" · condition ", " · 状态 ")
                  + Mathf.RoundToInt(current.health * 100f) + "%";

            AddInfoCard(
                FurnitureSlotName(slot),
                currentLabel,
                current == null ? Slate : Teal,
                60f);

            foreach (FurnitureKind candidate in FurnitureCatalog.All)
            {
                if (candidate.slot != slot) continue;
                FurnitureKind captured = candidate;
                bool selected = current != null && current.kindId == candidate.kindId;
                int salvage = current == null ? 0 : FurnitureWearModel.SalvageValue(
                    currentKind.cashCost, current.newness);
                FurnitureVisualCatalogSO visualCatalog = FurnitureVisualCatalogSO.LoadDefault();
                int configuredStyles = visualCatalog == null
                    ? 0
                    : visualCatalog.ConfiguredVariantsFor(candidate.kindId).Count;
                bool hasCapacity = candidate.IsRequired || current != null
                                   || optionalCount < FurnitureCatalog.OptionalSlotCount;
                bool canBuy = !occupied && !selected && hasCapacity
                              && Sim.Cash >= candidate.cashCost;
                string title = selected
                    ? L("Selected · ", "当前 · ") + GameText.T(candidate.name)
                    : GameText.T(candidate.name) + "   " + BookAmount(candidate.cashCost);
                string detail = L("Decor +", "装饰 +") + candidate.decorPoints
                                + (salvage > 0
                                    ? L(" · trade-in +$", " · 旧家具回收 +$") + salvage
                                    : "")
                                + (configuredStyles > 1
                                    ? L(" · styles ", " · 可选外观 ") + configuredStyles
                                    : "");
                AddPlanButton(
                    title,
                    detail,
                    () => BuyFurniture(room.number, captured.kindId),
                    selected ? Teal : Ink,
                    canBuy);
            }

            if (current != null)
                BuildFurnitureVisualOptions(current);
        }

        AddActionButton(
            L("FOCUS ROOM IN HOTEL", "查看房间位置"),
            () => FocusRoom(room.number),
            Teal,
            true);
    }

    private void BuildFurnitureVisualOptions(FurnitureInstance item)
    {
        FurnitureVisualCatalogSO catalog = FurnitureVisualCatalogSO.LoadDefault();
        if (catalog == null) return;
        List<FurnitureVisualVariant> variants = catalog.ConfiguredVariantsFor(item.kindId);
        if (variants.Count <= 1) return;

        for (int i = 0; i < variants.Count; i += 2)
        {
            var row = CreateEmployeeActionRow();
            for (int j = i; j < Mathf.Min(i + 2, variants.Count); j++)
            {
                var variant = variants[j];
                int id = variant.variantId;
                string style = variant.displayName;
                if (GameText.UseChinese)
                    style = style == "Heritage" ? "怀旧" : style == "Garden" ? "花园" :
                        style == "Concierge" ? "礼宾" : style == "Midnight" ? "午夜" : style;
                bool selected = item.visualVariantId == id;
                AddEmployeeAction(row, (selected ? L("Now · ", "当前 · ") : L("Use · ", "换成 · ")) + style,
                    () => { if (item.visualVariantId != id) SetFurnitureVisual(item.instanceId, id); },
                    selected ? Teal : Paper, true);
            }
        }
    }

    private static FurnitureInstance FurnitureInSlot(
        IReadOnlyList<FurnitureInstance> items,
        FurnitureSlot slot)
    {
        for (int i = 0; i < items.Count; i++)
            if (FurnitureCatalog.Get(items[i].kindId).slot == slot) return items[i];
        return null;
    }

    private static string FurnitureSlotName(FurnitureSlot slot)
    {
        switch (slot)
        {
            case FurnitureSlot.Bed: return L("BED", "床");
            case FurnitureSlot.Bathroom: return L("BATHROOM", "卫浴");
            case FurnitureSlot.Entertainment: return L("ENTERTAINMENT", "娱乐");
            case FurnitureSlot.Seating: return L("SEATING", "座椅");
            case FurnitureSlot.Desk: return L("DESK", "书桌");
            case FurnitureSlot.Floor: return L("FLOOR DECOR", "地面装饰");
            default: return L("WALL DECOR", "墙面装饰");
        }
    }

    private void RefreshSceneEconomyFeedback()
    {
        if (Sim == null) return;

        if (_lastCheckIns < 0)
        {
            _lastCheckIns = Sim.ArrivalsCheckedInToday;
            _lastWindowSale = Sim.Special.sold ? Sim.Special.day : 0;
            _lastTurnedAway = Sim.ArrivalsTurnedAwayToday;
            _observedRoomStates.Clear();
            for (int i = 0; i < Sim.Rooms.Count; i++)
            {
                RoomRecord initial = Sim.Rooms.Peek(i);
                _observedRoomStates[initial.number] = initial.state;
            }
            return;
        }

        AnnounceWindowSale();
        if (Sim.ArrivalsCheckedInToday > _lastCheckIns)
        {
            int count = Sim.ArrivalsCheckedInToday - _lastCheckIns;
            FloatingTextFx.Spawn(
                BusinessAnchor(HotelBusinessKind.Reception) + Vector3.up * 1.2f,
                L("CHECK-IN  +", "入住  +") + count,
                new Color(0.90f, 0.69f, 0.28f),
                1.15f);
        }

        if (Sim.ArrivalsTurnedAwayToday > _lastTurnedAway)
        {
            FloatingTextFx.Spawn(
                BusinessAnchor(HotelBusinessKind.Reception) + Vector3.up * 1.2f,
                L("GUEST LOST", "客人离开"),
                Coral,
                1.1f);
        }

        _lastCheckIns = Sim.ArrivalsCheckedInToday;
        _lastTurnedAway = Sim.ArrivalsTurnedAwayToday;

        for (int i = 0; i < Sim.Rooms.Count; i++)
        {
            RoomRecord room = Sim.Rooms.Peek(i);
            if (!_observedRoomStates.TryGetValue(room.number, out RoomSimState previous))
            {
                _observedRoomStates[room.number] = room.state;
                continue;
            }
            if (previous == room.state) continue;

            _observedRoomStates[room.number] = room.state;
            RoomSceneBinder binder = FindRoomBinder(room.number);
            if (binder != null) binder.Pulse();
            Vector3 position = binder != null ? binder.transform.position : RoomWorldPosition(room.number);

            if (RoomSelection.Selected == room.number || _speed == 0 || (_sceneRig != null && _sceneRig.IsRoomFramed))
                continue;
            if (room.state == RoomSimState.Occupied && Sim.TryGetActiveStay(room.number, out var stay))
            {
                FloatingTextFx.Spawn(
                    position + Vector3.up * 1.4f,
                    room.number + "  $" + stay.nightlyRate + L("/NIGHT", "/晚"),
                    new Color(0.90f, 0.69f, 0.28f),
                    1.1f);
            }
            else if (room.state == RoomSimState.Ready)
            {
                FloatingTextFx.Spawn(
                    position + Vector3.up * 1.4f,
                    room.number + L("  READY", "  可入住"),
                    TealSoft,
                    1.15f);
            }
        }
    }

    private void UnlockFacility(int floor)
    {
        int cost = floor == FacilitySystem.GymFloor
            ? FacilitySystem.GymCost
            : floor == FacilitySystem.CasinoFloor
                ? FacilitySystem.CasinoCost
                : FacilitySystem.PoolCost;
        bool ok = FacilitySystem.TryUnlockWithSim(floor, Sim, out string message);
        ShowToast(GameText.T(message));
        if (ok)
        {
            ShowMoneyBurst(L("EXPANSION  -$", "扩建支出  -$") + cost, Coral);
            FloatingTextFx.Spawn(
                OpportunityAnchor(_opportunity) + Vector3.up,
                L("NOW OPEN!", "正式开放！"),
                Gold,
                1.4f);
        }
        ForceAllRefresh();
    }

    private void AcquireNextHotel()
    {
        int cost = HotelEmpireProgress.NextHotelCost;
        bool ok = HotelEmpireProgress.TryAcquireNextHotel(Sim, out string message);
        ShowToast(GameText.T(message));
        if (ok)
        {
            FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
            ShowMoneyBurst(L("HOTEL ACQUIRED  -$", "收购酒店  -$") + cost, Coral);
            StartCoroutine(BumpCash());
        }
        ForceAllRefresh();
    }

    private void CloseDetailCard()
    {
        ClearWorldSelection();
        _selectedBusiness = null;
        _pinnedOpportunity = null;
        _opportunityCardOpen = false;
        _roomStateKey = "";
        ForceAllRefresh();
    }

    private void ReturnToManagerView()
    {
        ManagerCameraRig rig = FindFirstObjectByType<ManagerCameraRig>();
        if (rig != null) rig.ReturnToTarget();

        RoomSelection.Clear();
        _selectedBusiness = null;
        _pinnedOpportunity = null;
        _opportunityCardOpen = false;
        _roomStateKey = "";
        ShowToast(L("Back with the manager.", "已返回经理位置。"));
        ForceAllRefresh();
    }

    private void FocusOpportunity(OpportunityModel opportunity)
    {
        if (opportunity == null) return;
        if (opportunity.RoomNumber > 0)
        {
            FocusRoom(opportunity.RoomNumber);
            return;
        }
        if (opportunity.Business != null)
        {
            FocusBusiness(opportunity.Business);
            return;
        }

        FocusWorldPoint(opportunity.Anchor);
    }

    private void OpenOpportunity()
    {
        if (Walking) { WalkingAction(); return; }
        if (_offerKeys) { OpenKeyService(); return; }
        if (_eveningVisit) { OpenGuestNotes(); return; }
        if (_suggestedService > 0) { OpenServiceSuggestion(); return; }
        if (_opportunity == null) return;
        if (_opportunity.Kind == OpportunityKind.AcquireHotel)
        {
            SelectTab(DeskTab.Assets);
            return;
        }

        if (_opportunity.RoomNumber > 0)
        {
            RoomSelection.Clear();
            SelectRoom(_opportunity.RoomNumber);
        }
        else if (_opportunity.Business != null)
        {
            SelectBusiness(_opportunity.Business);
        }
        else
        {
            _pinnedOpportunity = _opportunity;
            _opportunityCardOpen = true;
        }

        FocusOpportunity(_opportunity);
        ForceAllRefresh();
    }

    private void FocusRoom(int roomNumber)
    {
        RoomSceneBinder binder = FindRoomBinder(roomNumber);
        if (binder != null) binder.Pulse(1.4f);
        if (_sceneRig == null) _sceneRig = FindFirstObjectByType<ManagerCameraRig>();
        _sceneRig?.FocusPreferredRoom(roomNumber);
    }

    private static void FocusBusiness(HotelBusinessHotspot business)
    {
        if (business == null) return;
        business.Pulse();
        ManagerCameraRig rig = FindFirstObjectByType<ManagerCameraRig>();
        if (rig != null) rig.FocusOnPoint(business.Anchor);
    }

    private static void FocusWorldPoint(Vector3 worldPoint)
    {
        ManagerCameraRig rig = FindFirstObjectByType<ManagerCameraRig>();
        if (rig != null) rig.FocusOnPoint(worldPoint);
    }

    private static void NavigateManagerTo(Vector3 worldPoint)
    {
        ManagerController manager = FindFirstObjectByType<ManagerController>();
        if (manager != null)
        {
            int managerFloor = FloorMath.FloorIndexForY(manager.transform.position.y);
            if (managerFloor == FloorMath.FloorIndexForY(worldPoint.y)) manager.MoveTo(worldPoint);
            else NotifyMessage(L("Manager is on floor ", "经理仍在 ")
                + (managerFloor + 1) + L(". Use stairs or lift.", " 楼，请通过楼梯或电梯前往。"));
        }
        FocusWorldPoint(worldPoint);
    }

    private static StaffMember BestCandidate(HiringInteraction hiring, StaffRole role)
    {
        if (hiring == null) return null;
        IReadOnlyList<StaffMember> candidates = hiring.Candidates;
        StaffMember best = null;
        for (int i = 0; i < candidates.Count; i++)
        {
            StaffMember candidate = candidates[i];
            if (candidate == null || candidate.Role != role) continue;
            if (best == null
                || candidate.Attributes.Quality + candidate.Attributes.Speed
                > best.Attributes.Quality + best.Attributes.Speed)
                best = candidate;
        }
        return best;
    }


    private static HotelBusinessHotspot FindBusiness(HotelBusinessKind kind)
    {
        HotelBusinessHotspot[] all = FindObjectsByType<HotelBusinessHotspot>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null && all[i].Kind == kind) return all[i];
        return null;
    }

    private static Vector3 BusinessAnchor(HotelBusinessKind kind)
    {
        HotelBusinessHotspot hotspot = FindBusiness(kind);
        return hotspot != null ? hotspot.Anchor : Vector3.zero;
    }

    private static Vector3 OpportunityAnchor(OpportunityModel opportunity)
    {
        return opportunity != null ? opportunity.Anchor : Vector3.zero;
    }

    private static RoomSceneBinder FindRoomBinder(int roomNumber)
    {
        RoomSceneBinder[] binders = FindObjectsByType<RoomSceneBinder>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < binders.Length; i++)
            if (binders[i] != null && binders[i].RoomNumber == roomNumber)
                return binders[i];
        return null;
    }

    private static Vector3 RoomWorldPosition(int roomNumber)
    {
        RoomSceneBinder binder = FindRoomBinder(roomNumber);
        if (binder != null) return binder.transform.position;
        Room2DEntity entity = FindRoomEntity(roomNumber);
        return entity != null ? entity.transform.position : Vector3.zero;
    }

    private static string FormatRate(float amount) =>
        (amount * HotelEconomyPresentation.RealMinutesPerGameDay).ToString("0");

    private static string OpenWord(bool open) =>
        open ? L("OPEN", "已开放") : L("LOCKED", "未开放");

    private void StartFreeClearing(int roomNumber)
    {
        bool ok = Sim.TryStartJunkClearing(roomNumber, out string reason);
        if (ok)
        {
            FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
            if (_drawerOpen) SetDrawerOpen(false);
            if (RoomSelection.Selected != roomNumber) SelectRoom(roomNumber);
        }
        ShowToast(ok
            ? L("Clearing queued · ", "已排入清理队列 · ") + roomNumber
            : GameText.T(reason));
        ForceAllRefresh();
    }

    private void BuyFurniture(int roomNumber, int kindId)
    {
        bool ok = Sim.TryBuyFurniture(roomNumber, kindId, out string reason);
        ShowToast(ok
            ? L("Furniture delivered and installed.", "家具已送达并完成安装。")
            : GameText.T(reason));
        ForceAllRefresh();
    }

    private void SetFurnitureVisual(int instanceId, int visualVariantId)
    {
        if (!Sim.Furniture.TryGet(instanceId, out FurnitureInstance item))
        {
            ShowToast(L("Furniture no longer exists.", "该家具已不存在。"));
            return;
        }

        FurnitureVisualCatalogSO catalog = FurnitureVisualCatalogSO.LoadDefault();
        if (catalog == null
            || !catalog.TryGetVariant(item.kindId, visualVariantId, out FurnitureVisualVariant _))
        {
            ShowToast(L("That visual slot is not configured yet.", "该外观插槽尚未配置。"));
            return;
        }

        bool ok = Sim.TrySetFurnitureVisual(instanceId, visualVariantId, out string reason);
        ShowToast(ok
            ? L("Furniture appearance updated.", "家具外观已更新。")
            : GameText.T(reason));
        ForceAllRefresh();
    }

    private FurnitureInstance FirstBrokenFurniture(int roomNumber)
    {
        FurnitureInstance fallback = null;
        foreach (var item in Sim.Furniture.InRoom(roomNumber))
        {
            if (!item.IsFaulted) continue;
            fallback ??= item;
            if (!item.IsUnderRepair && !item.taped && FurnitureCatalog.Get(item.kindId).IsRequired) return item;
        }
        return fallback;
    }

    private void CollectSafebox()
    {
        int amount = Sim.CollectSafebox();
        ShowToast(amount > 0
            ? L("Receipts collected  +$", "回款已收取  +$") + amount
            : L("The safebox is empty.", "保险箱目前是空的。"));
        ForceAllRefresh();
    }

    private void BuyMaterials()
    {
        bool ok = Sim.TryBuyMaterials(10);
        ShowToast(ok
            ? L("10 materials delivered.", "10 份材料已入库。")
            : L("Not enough cash or warehouse space.", "现金不足或仓库空间不够。"));
        ForceAllRefresh();
    }

    private void PayBank(int amount)
    {
        EconomySystem economy = FindFirstObjectByType<EconomySystem>();
        if (economy == null || economy.Loan == null)
        {
            ShowToast(L("Loan account unavailable.", "贷款账户不可用。"));
            return;
        }

        var bridge = HotelSimSceneBridge.Instance;
        if (bridge == null || !bridge.AwaitingMorningReport || Sim.Credit.PaidToday) return;
        int paid = economy.RepayInstallment(amount,bridge.LastInterestAccrued);
        ShowToast(paid > 0
            ? BankReceipt(paid,bridge.LastInterestAccrued,economy.Loan.Balance)
            : L("Review the updated bank offer.", "还款条件已变，请核对新金额。"));
        ForceAllRefresh();
    }

    private void NavigateToRoom(int roomNumber)
    {
        Room2DEntity entity = FindRoomEntity(roomNumber);
        ManagerController manager = FindFirstObjectByType<ManagerController>();
        if (entity == null || manager == null)
        {
            ShowToast(L("Room route is unavailable.", "暂时无法规划到该房间。"));
            return;
        }

        Vector3 target = RoomDoor.ExteriorPointFor(entity);
        manager.MoveTo(target);
        ShowToast(L("Walking to Room ", "正在前往房间 ") + roomNumber + ".");
        RoomSelection.Clear();
    }

    private static Room2DEntity FindRoomEntity(int roomNumber)
    {
        Room2DPrototypeDemandLoop loop = FindFirstObjectByType<Room2DPrototypeDemandLoop>();
        if (loop == null || loop.rooms == null) return null;
        foreach (Room2DEntity room in loop.rooms)
            if (room != null && room.roomNumber == roomNumber) return room;
        return null;
    }

    private static string OperationalRoomHeadline(RoomSimState state)
    {
        switch (state)
        {
            case RoomSimState.Occupied: return L("GUEST IN HOUSE", "住客入住中");
            case RoomSimState.Dirty: return L("TURNOVER REQUIRED", "等待清洁");
            case RoomSimState.Cleaning: return L("HOUSEKEEPING ACTIVE", "清洁进行中");
            case RoomSimState.AwaitingInspection: return L("AWAITING INSPECTION", "等待验房");
            default: return L("READY TO SELL", "可立即出售");
        }
    }

    private static string OperationalRoomDetail(RoomSimState state)
    {
        switch (state)
        {
            case RoomSimState.Occupied:
                return L(
                    "The room is earning tonight. Entering may upset the guest.",
                    "该房今晚正在产生收入；擅自进入可能激怒住客。");
            case RoomSimState.Dirty:
                return L(
                    "Every minute dirty is lost selling time. Housekeeping assigns automatically.",
                    "脏房每多停留一分钟都在损失可售时间；客房部会自动接活。");
            case RoomSimState.Cleaning:
                return L(
                    "Housekeeping is turning this room over.",
                    "客房部正在完成退房清洁。");
            case RoomSimState.AwaitingInspection:
                return L(
                    "An inspector must release this room before it can be sold.",
                    "验房员确认后，房间才能重新出售。");
            default:
                return L(
                    "Clean, inspected and available for the next guest.",
                    "房间已清洁并通过验房，可接待下一位住客。");
        }
    }

    private void SaveIntoSlot(int slot)
    {
        SaveCoordinator coordinator = FindFirstObjectByType<SaveCoordinator>();
        if (coordinator == null)
        {
            ShowToast(L("Save system unavailable.", "存档系统不可用。"));
            return;
        }

        SaveService.SaveToSlot(slot, coordinator.Capture());
        SaveSlots.SetActiveSlot(slot);
        ShowToast(L("Saved into slot ", "已保存至槽位 ") + slot + ".");
        ForceDrawerRefresh();
    }

    private void LoadFromSlot(int slot)
    {
        if (!SaveSlots.Exists(slot))
        {
            ShowToast(L("That slot is empty.", "该槽位为空。"));
            return;
        }

        SaveSlots.RequestLoad(slot);
        Time.timeScale = 1f;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        UnityEngine.SceneManagement.SceneManager.LoadScene(
            scene.buildIndex >= 0 ? scene.name : scene.path);
    }

    private void SkipToNextPhase()
    {
        if (_skipTargetMinute >= 0 || Sim == null) return;
        if (!PhaseScheduler.CanSkip(Sim.Clock.CurrentMinute, HotelSimSceneBridge.Instance != null ? HotelSimSceneBridge.Instance.BlockingIncidentCount : 0, out string reason))
        {
            ShowToast(GameText.T(reason));
            return;
        }

        _skipTargetMinute = PhaseScheduler.NextKeyMinuteAfter(Sim.Clock.CurrentMinute);
        _skipDay = Sim.Clock.CurrentDay;
        ForceDrawerRefresh();
    }

    private void SetSpeed(float speed)
    {
        _speed = speed;
        if (_skipTargetMinute < 0) Time.timeScale = speed;
        ForceDrawerRefresh();
    }

    private void OpenAssetsForSelectedRoom() => OpenRoomDesk(false);

    private void OpenRoomDesk(bool workOrder)
    {
        _editingRoom = RoomSelection.Selected > 0 && Sim.Rooms.Contains(RoomSelection.Selected);
        _workOrderRoom = _editingRoom && (workOrder || Sim.Clearing.IsClearing(RoomSelection.Selected))
            ? RoomSelection.Selected : 0;
        _investmentPage = _editingRoom && _leadWithRates ? 1 : 0;
        _leadWithRates = false;
        _drawerScrollReset = true;
        _viewSlot = FurnitureSlot.Bed;
        _empireMapOpen = false;
        _tab = DeskTab.Assets;
        SetDrawerOpen(true);
    }

    private void SetDrawerOpen(bool open)
    {
        ResetFloorOrder();
        if (!open || _tab != DeskTab.Overview)
        {
            _letterOpen = false;
            _goalPage = GoalPage.Today;
            _chartDay = _receiptPage = _cashBillPage = -1;
            _visitFromKey = _visitsOpen = false;
            _receiptRoom = 0;
            _reviewLoan = 0;
            _reviewRecovery = null;
            _reviewBatch = false;
        }
        if(open){CloseScenePanels();if(_sceneToolbar!=null)_sceneToolbar.gameObject.SetActive(false);if(_sceneTimeControls!=null)_sceneTimeControls.gameObject.SetActive(false);}
        if (_tab != DeskTab.Assets) _empireMapOpen = false;
        if (!open || _tab != DeskTab.Assets)
        {
            _empireMapOpen = false;
            _leadWithRates = _editingRoom = false;
            _workOrderRoom = 0;
            _facilityQuote = -1;
            _workReview = null;
            ResetFaultChoices();
        }
        if (open && !_drawerOpen) _drawerScrollReset = true;
        _drawerOpen = open;
        if (!open)
        {
            _reviewGroup = null;
            _refreshTimer = 0f; // Restore the world actions on the very next frame, including while paused.
        }
        if (open && _moneyBurstText != null) _moneyBurstText.gameObject.SetActive(false);
        if (_toastRoutine != null) PositionNotice();
        _drawer.gameObject.SetActive(open && !_empireMapOpen);
        if (_empireMap != null) _empireMap.gameObject.SetActive(open && _empireMapOpen);
        if (_sessionMenuButton != null) _sessionMenuButton.gameObject.SetActive(!open && _hudMode == WorldHudMode.Operations);
        _topPanel.gameObject.SetActive(!open && _hudMode == WorldHudMode.Operations);
        if (open)
        {
            _contextSheet.gameObject.SetActive(false);
            _alertStrip.gameObject.SetActive(false);
            _opportunityBar.gameObject.SetActive(false);
        }
        _roomCard.gameObject.SetActive(!open
                                       && !_contextSheet.gameObject.activeSelf
                                       && Sim != null
                                       && ((RoomSelection.Selected > 0
                                            && Sim.Rooms.Contains(RoomSelection.Selected))
                                           || _selectedBusiness != null
                                           || (_opportunityCardOpen
                                               && _pinnedOpportunity != null)));
        if (open)
        {
            _drawerStateKey = "";
            RefreshDrawerIfChanged();
        }
        UpdateNavState();
    }

    private void SelectTab(DeskTab tab)
    {
        if (tab == DeskTab.Staff && (!_drawerOpen || _tab != tab))
            SwitchTeamView(TeamView.Rota);
        if (tab == DeskTab.Assets)
        {
            if (_drawerOpen && _empireMapOpen) SetDrawerOpen(false);
            else OpenEmpireMap();
            return;
        }
        _empireMapOpen = false;
        if (_tab != tab) _drawerScrollReset = true;
        if (_drawerOpen && _tab == tab)
        {
            SetDrawerOpen(false);
            return;
        }

        _tab = tab;
        if (tab == DeskTab.Rooms) _roomPage = _roomFloor - 1;
        if (tab == DeskTab.Pricing) _ratePage = _windowIndex = _windowRoom = 0;
        if (tab == DeskTab.Overview) { _hotelPage = 0; _goalPage = GoalPage.Today; }
        SetDrawerOpen(true);
    }

    private void UpdateNavState()
    {
        for (int i = 0; i < _navButtons.Count; i++)
        {
            bool active = _drawerOpen && i == (int)_tab;
            _navButtons[i].GetComponent<Image>().color = active ? Teal : RevivalPaper;
            var icon = _navButtons[i].GetComponentInChildren<HotelGlyph>();
            if (icon != null) icon.color = active ? Cream : Teal;
            _navLabels[i].color = active ? Cream : RevivalInk;
        }
    }

    private void ForceAllRefresh()
    {
        _roomStateKey = "";
        _drawerStateKey = "";
        _contextStateKey = "";
        _morningStateKey = "";
        _refreshTimer = 0f;
    }

    private void ForceDrawerRefresh()
    {
        _drawerStateKey = "";
        _refreshTimer = 0f;
    }

    private void OpenNextDay()
    {
        if (Sim == null || Sim.PendingRefunds.Count > 0)
        {
            ShowMorningPage(MorningPage.Payments);
            return;
        }

        HotelSimSceneBridge bridge = HotelSimSceneBridge.Instance;
        // A completed delegation may have left the manager page behind
        // the report. Open the doors onto the hotel, preserving play speed.
        if (_drawerOpen)
        {
            SetDrawerOpen(false);
            ResetReview();
            _hotelPage = 0;
        }
        if (bridge != null) bridge.ContinueToNextDay();
        ForceAllRefresh();
    }

    private void RecoverOverflowForReport()
    {
        int amount = Sim != null ? Sim.RecoverOverflow() : 0;
        ShowToast(amount > 0
            ? L("Recovered overflow cash  +$", "已抢救溢出现金  +$") + amount
            : L("No overflow cash remains.", "没有可抢救的溢出现金。"));
        ForceAllRefresh();
    }

    private void PayWagesForReport()
    {
        if (Sim == null) return;
        PayrollPayment payment = Sim.PayWages();
        ShowToast(payment.cleared
            ? L("Payroll cleared  -$", "工资已结清  -$") + payment.paid
            : L("Paid $", "已支付 $") + payment.paid
              + L(", still owed $", "，仍欠 $") + payment.stillOwed);
        ForceAllRefresh();
    }

    private void TogglePayrollCycleForReport()
    {
        if (Sim == null) return;
        PayrollCycle next = Sim.Payroll.Cycle == PayrollCycle.Weekly
            ? PayrollCycle.Daily
            : PayrollCycle.Weekly;
        bool changed = Sim.Payroll.TrySetCycle(next, out string reason);
        ShowToast(changed
            ? (next == PayrollCycle.Weekly
                ? L("Payroll changed to weekly.", "工资已改为每周发放。")
                : L("Payroll changed to daily.", "工资已改为每日发放。"))
            : GameText.T(reason));
        ForceAllRefresh();
    }

    private void ResolveMorningRefund(int requestId, bool approve)
    {
        if (Sim == null) return;
        bool resolved = approve
            ? Sim.ApproveRefund(requestId)
            : Sim.RejectRefund(requestId);
        if (resolved) FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ShowToast(resolved
            ? (approve
                ? L("Refund approved.", "退款已同意。")
                : L("Refund refused. The rating will take the hit.", "退款已拒绝，评分将受到影响。"))
            : L("Not enough cash for that refund.", "现金不足，无法完成退款。"));
        ForceAllRefresh();
    }

    private void BuildUi()
    {
        var canvasObject = new GameObject(
            "WorldManagementHUD",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        _canvas = canvasObject.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 80;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        // Width governs phone typography. Extra height on a long phone belongs to the scene.
        // On tablets and landscape displays keep enough vertical room for the fixed controls.
        scaler.referenceResolution = new Vector2(480f, 800f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        _safeRoot = CreateRect("SafeArea", canvasObject.transform);
        Stretch(_safeRoot);
        BuildTop();
        BuildAlertStrip();
        BuildReturnToManagerButton();
        BuildOpportunityBar();
        BuildBottomNavigation();
        BuildDrawer();
        BuildRoomCard();
        BuildContextSheet();
        BuildMorningReport();
        BuildToast();
        BuildSessionButton();
        BuildSceneControls();
        UpdateSafeArea(force: true);
        SetDrawerOpen(false);
    }

    private void BuildFirstPassTop()
    {
        _topPanel = CreatePanel("EconomyHeader", _safeRoot, Glass);
        SetAnchors(
            _topPanel,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(8f, -154f),
            new Vector2(-8f, -8f));
        AddOutline(_topPanel, BrassLine, 1.2f);

        var accent = CreatePanel("Accent", _topPanel, Gold);
        SetAnchors(
            accent,
            new Vector2(0f, 1f),
            Vector2.one,
            Vector2.zero,
            new Vector2(0f, -4f));
        accent.GetComponent<Image>().raycastTarget = false;

        _dayTimeLabel = CreateText(
            "DayTime",
            _topPanel,
            12.5f,
            Cream,
            TextAlignmentOptions.TopLeft,
            true);
        _dayTimeLabel.enableAutoSizing = true;
        _dayTimeLabel.fontSizeMin = 9.5f;
        _dayTimeLabel.fontSizeMax = 12.5f;
        _dayTimeLabel.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        _dayTimeLabel.overflowMode = TextOverflowModes.Ellipsis;
        SetAnchors(
            _dayTimeLabel.rectTransform,
            new Vector2(0f, 0.73f),
            new Vector2(0.50f, 1f),
            new Vector2(14f, 0f),
            new Vector2(-4f, -10f));

        _cashLabel = CreateText(
            "Cash",
            _topPanel,
            22f,
            Gold,
            TextAlignmentOptions.TopRight,
            true);
        _cashLabel.enableAutoSizing = true;
        _cashLabel.fontSizeMin = 15f;
        _cashLabel.fontSizeMax = 22f;
        SetAnchors(
            _cashLabel.rectTransform,
            new Vector2(0.50f, 0.70f),
            Vector2.one,
            new Vector2(4f, 0f),
            new Vector2(-14f, -8f));

        _netRateLabel = CreateText(
            "NetRate",
            _topPanel,
            14f,
            TealSoft,
            TextAlignmentOptions.MidlineLeft,
            true);
        SetAnchors(
            _netRateLabel.rectTransform,
            new Vector2(0f, 0.49f),
            new Vector2(0.48f, 0.75f),
            new Vector2(14f, 0f),
            Vector2.zero);

        _todayProgressLabel = CreateText(
            "TodayProgress",
            _topPanel,
            11.5f,
            Cream,
            TextAlignmentOptions.MidlineRight,
            true);
        SetAnchors(
            _todayProgressLabel.rectTransform,
            new Vector2(0.42f, 0.49f),
            new Vector2(0.70f, 0.75f),
            Vector2.zero,
            new Vector2(-14f, 0f));

        var todayTrack = CreatePanel(
            "TodayTrack",
            _topPanel,
            new Color(0f, 0f, 0f, 0.32f));
        SetAnchors(
            todayTrack,
            new Vector2(0f, 0.47f),
            new Vector2(1f, 0.47f),
            new Vector2(14f, -2f),
            new Vector2(-14f, 2f));
        _todayProgressFill = CreatePanel("TodayFill", todayTrack, Teal).GetComponent<Image>();
        Stretch(_todayProgressFill.rectTransform);
        _todayProgressFill.raycastTarget = false;

        RectTransform goalRect;
        TextMeshProUGUI unusedGoalLabel;
        _goalButton = CreateButton(
            "NextGoal",
            _topPanel,
            out goalRect,
            out unusedGoalLabel,
            "",
            Paper,
            OpenJourneyObjective);
        SetAnchors(
            goalRect,
            new Vector2(0f, 0f),
            new Vector2(1f, 0.44f),
            new Vector2(10f, 8f),
            new Vector2(-10f, -2f));
        unusedGoalLabel.gameObject.SetActive(false);

        _goalTitleLabel = CreateText(
            "GoalTitle",
            goalRect,
            13.5f,
            Gold,
            TextAlignmentOptions.TopLeft,
            true);
        SetAnchors(
            _goalTitleLabel.rectTransform,
            new Vector2(0f, 0.48f),
            Vector2.one,
            new Vector2(10f, 1f),
            new Vector2(-8f, -5f));

        _goalBenefitLabel = CreateText(
            "GoalBenefit",
            goalRect,
            10.5f,
            InkSoft,
            TextAlignmentOptions.TopLeft,
            false);
        _goalBenefitLabel.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        _goalBenefitLabel.overflowMode = TextOverflowModes.Ellipsis;
        SetAnchors(
            _goalBenefitLabel.rectTransform,
            Vector2.zero,
            new Vector2(1f, 0.56f),
            new Vector2(10f, 5f),
            new Vector2(-8f, -1f));

        var goalTrack = CreatePanel(
            "GoalTrack",
            goalRect,
            new Color(0f, 0f, 0f, 0.35f));
        SetAnchors(
            goalTrack,
            Vector2.zero,
            new Vector2(1f, 0f),
            new Vector2(8f, 2f),
            new Vector2(-8f, 5f));
        _goalProgressFill = CreatePanel("GoalFill", goalTrack, GoldDark).GetComponent<Image>();
        Stretch(_goalProgressFill.rectTransform);
        _goalProgressFill.raycastTarget = false;

        RectTransform safeRect;
        _safeboxButton = CreateButton(
            "Safebox",
            _topPanel,
            out safeRect,
            out _safeboxLabel,
            "",
            Gold,
            CollectSafebox);
        _safeboxButtonImage = _safeboxButton.GetComponent<Image>();
        SetAnchors(
            safeRect,
            new Vector2(0.68f, 0.50f),
            new Vector2(1f, 0.70f),
            Vector2.zero,
            new Vector2(-12f, 0f));
        var safeTrack = CreatePanel(
            "SafeboxTrack",
            safeRect,
            new Color(0f, 0f, 0f, 0.22f));
        SetAnchors(
            safeTrack,
            Vector2.zero,
            new Vector2(1f, 0f),
            new Vector2(7f, 3f),
            new Vector2(-7f, 6f));
        _safeboxFill = CreatePanel("Fill", safeTrack, Teal).GetComponent<Image>();
        Stretch(_safeboxFill.rectTransform);
        _safeboxFill.raycastTarget = false;
    }

    private void BuildLegacyTop()
    {
        _topPanel = CreatePanel("EconomyHeader", _safeRoot, Glass);
        SetAnchors(_topPanel, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(8f, -114f), new Vector2(-8f, -8f));
        AddOutline(_topPanel, BrassLine, 1.2f);

        var accent = CreatePanel("Accent", _topPanel, Gold);
        SetAnchors(accent, new Vector2(0f, 0f), new Vector2(0f, 1f),
            Vector2.zero, new Vector2(5f, 0f));

        _dayTimeLabel = CreateText("DayTime", _topPanel, 14f, Cream,
            TextAlignmentOptions.TopLeft, true);
        SetAnchors(_dayTimeLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.64f, 1f),
            new Vector2(16f, 2f), new Vector2(-2f, -8f));

        _cashLabel = CreateText("Cash", _topPanel, 22f, Gold,
            TextAlignmentOptions.TopRight, true);
        _cashLabel.enableAutoSizing = true;
        _cashLabel.fontSizeMin = 16f;
        _cashLabel.fontSizeMax = 22f;
        SetAnchors(_cashLabel.rectTransform, new Vector2(0.54f, 0.48f), new Vector2(1f, 1f),
            new Vector2(0f, 0f), new Vector2(-16f, -8f));

        _earnedLabel = CreateText("Earned", _topPanel, 13f, Cream,
            TextAlignmentOptions.MidlineLeft, true);
        SetAnchors(_earnedLabel.rectTransform, new Vector2(0f, 0.22f), new Vector2(0.58f, 0.58f),
            new Vector2(16f, 0f), Vector2.zero);

        _occupancyLabel = CreateText("Occupancy", _topPanel, 13f, Cream,
            TextAlignmentOptions.MidlineLeft, true);
        SetAnchors(_occupancyLabel.rectTransform, new Vector2(0f, 0f), new Vector2(0.58f, 0.30f),
            new Vector2(16f, 3f), Vector2.zero);

        RectTransform safeButtonRect;
        _safeboxButton = CreateButton("Safebox", _topPanel, out safeButtonRect,
            out _safeboxLabel, "", Gold, CollectSafebox);
        _safeboxButtonImage = _safeboxButton.GetComponent<Image>();
        SetAnchors(safeButtonRect, new Vector2(0.62f, 0.05f), new Vector2(1f, 0.45f),
            new Vector2(0f, 0f), new Vector2(-14f, 0f));

        var progress = CreatePanel("SafeboxProgress", safeButtonRect, new Color(0f, 0f, 0f, 0.25f));
        SetAnchors(progress, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(8f, 5f), new Vector2(-8f, 9f));
        _safeboxFill = CreatePanel("Fill", progress, Teal).GetComponent<Image>();
        Stretch(_safeboxFill.rectTransform);
        _safeboxFill.raycastTarget = false;
    }

    private void BuildOpportunityBar()
    {
        RectTransform barRect;
        TextMeshProUGUI unused;
        _opportunityButton = CreateButton(
            "OpportunityBar",
            _safeRoot,
            out barRect,
            out unused,
            "",
            Paper,
            OpenOpportunity);
        _opportunityBar = barRect;
        SetAnchors(
            _opportunityBar,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(10f, 88f),
            new Vector2(-8f, 132f));
        AddOutline(_opportunityBar, BrassLine, 1f);
        unused.gameObject.SetActive(false);

        var icon = CreateText(
            "AdvisorIcon",
            _opportunityBar,
            18f,
            Gold,
            TextAlignmentOptions.Center,
            true);
        _inviteIcon = icon;
        icon.text = "◆";
        SetAnchors(
            icon.rectTransform,
            Vector2.zero,
            new Vector2(0.12f, 1f),
            new Vector2(4f, 4f),
            new Vector2(0f, -4f));

        _opportunityTitle = CreateText(
            "Title",
            _opportunityBar,
            13.5f,
            Cream,
            TextAlignmentOptions.TopLeft,
            true);
        SetAnchors(
            _opportunityTitle.rectTransform,
            new Vector2(0.12f, 0.43f),
            new Vector2(0.92f, 1f),
            Vector2.zero,
            new Vector2(0f, -5f));

        _opportunityDetail = CreateText(
            "Detail",
            _opportunityBar,
            10.5f,
            InkSoft,
            TextAlignmentOptions.TopLeft,
            false);
        _opportunityDetail.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        _opportunityDetail.overflowMode = TextOverflowModes.Ellipsis;
        SetAnchors(
            _opportunityDetail.rectTransform,
            new Vector2(0.12f, 0f),
            new Vector2(0.92f, 0.52f),
            new Vector2(0f, 4f),
            Vector2.zero);

        _inviteArrow = CreateText(
            "Arrow",
            _opportunityBar,
            21f,
            Gold,
            TextAlignmentOptions.Center,
            true);
        _inviteArrow.text = "›";
        SetAnchors(
            _inviteArrow.rectTransform,
            new Vector2(0.92f, 0f),
            Vector2.one,
            Vector2.zero,
            Vector2.zero);
    }

    private void BuildFirstPassBottomNavigation()
    {
        _bottomNav = CreatePanel("BottomNavigation", _safeRoot, Glass);
        SetAnchors(
            _bottomNav,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(8f, 8f),
            new Vector2(-8f, 66f));
        AddOutline(_bottomNav, BrassLine, 1.2f);
        var layout = _bottomNav.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(5, 5, 5, 5);
        layout.spacing = 5f;
        layout.childControlWidth = true;
        layout.childForceExpandWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = true;

        AddNavButton(DeskTab.Overview, L("HOTEL", "酒店"));
        AddNavButton(DeskTab.Pricing, L("RATES", "房价"));
        AddNavButton(DeskTab.Staff, L("TEAM", "员工"));
        AddNavButton(DeskTab.Assets, L("EMPIRE", "帝国"));
        AddNavButton(DeskTab.Rooms, L("ROOMS", "客房"));
    }

    private void BuildLegacyBottomNavigation()
    {
        _bottomNav = CreatePanel("BottomNavigation", _safeRoot, Glass);
        SetAnchors(_bottomNav, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(8f, 8f), new Vector2(-8f, 66f));
        AddOutline(_bottomNav, BrassLine, 1.2f);
        var layout = _bottomNav.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(5, 5, 5, 5);
        layout.spacing = 5f;
        layout.childControlWidth = true;
        layout.childForceExpandWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = true;

        AddNavButton(DeskTab.Overview, L("PULSE", "经营"));
        AddNavButton(DeskTab.Pricing, L("RATES", "房价"));
        AddNavButton(DeskTab.Staff, L("TEAM", "员工"));
        AddNavButton(DeskTab.Assets, L("ASSETS", "资产"));
    }

    private void BuildAlertStrip()
    {
        _alertStrip = CreatePanel("IncidentStrip", _safeRoot, Walnut);
        SetAnchors(_alertStrip, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(10f, -271f), new Vector2(-166f, -227f));
        AddOutline(_alertStrip, BrassLine, 1f);

        var accent = CreatePanel("Accent", _alertStrip, Coral);
        SetAnchors(accent, Vector2.zero, new Vector2(0f, 1f),
            Vector2.zero, new Vector2(5f, 0f));

        _alertLabel = CreateText("Alert", _alertStrip, 12.5f, Cream,
            TextAlignmentOptions.MidlineLeft, true);
        SetAnchors(_alertLabel.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(12f, 2f), new Vector2(-76f, -2f));
        _alertLabel.enableAutoSizing = true;
        _alertLabel.fontSizeMin = 9;
        _alertLabel.fontSizeMax = 12.5f;

        RectTransform goRect;
        _alertGoButton = CreateButton("Go", _alertStrip, out goRect, out _alertGoLabel,
            L("GO", "前往"), Gold, NavigateToDisplayedAlert);
        SetAnchors(goRect, Vector2.right, Vector2.one,
            new Vector2(-72f, 3f), new Vector2(-4f, -3f));
        _alertStrip.gameObject.SetActive(false);
    }

    private void BuildReturnToManagerButton()
    {
        RectTransform rect;
        TextMeshProUGUI label;
        CreateButton(
            "ReturnToManager",
            _safeRoot,
            out rect,
            out label,
            L("<  MANAGER", "<  返回经理"),
            Teal,
            ReturnToManagerView);
        _returnToManager = rect;
        SetAnchors(
            _returnToManager,
            Vector2.one,
            Vector2.one,
            new Vector2(-144f, -319f),
            new Vector2(-10f, -276f));
        AddOutline(_returnToManager, BrassLine, 1f);
        label.fontSize = 12.5f;
        label.fontStyle = FontStyles.Bold;
        _returnToManager.gameObject.SetActive(false);
    }

    private void AddNavButton(DeskTab tab, string label)
    {
        RectTransform rect;
        TextMeshProUGUI text;
        Button button = CreateButton(tab.ToString(), _bottomNav, out rect, out text,
            label, Paper, () => SelectTab(tab));
        var element = button.gameObject.AddComponent<LayoutElement>();
        element.flexibleWidth = 1f;
        _navButtons.Add(button);
        _navLabels.Add(text);
    }

    private void BuildDrawer()
    {
        _drawer = CreatePanel("ManagementDesk", _safeRoot, Ledger);
        SetAnchors(_drawer, Vector2.zero, Vector2.one, new Vector2(10,88), new Vector2(-10,-10));
        AddOutline(_drawer, BrassLine, 1.2f);
        var band = CreatePanel("HeaderBand", _drawer, BookInk);
        SetAnchors(band, Vector2.up, Vector2.one, new Vector2(0,-56), Vector2.zero);
        _drawerTitle = BookLine(band, "Title", "", 5, 46, 15, 205, 20, BookPaper, true);
        _deskCash = BookLine(band, "Cash", "", 5, 46, 133, 66, 16, Hex("#F4D698"), true, true);
        CreateButton("Close", band, out var closeRect, out var closeText, "", Teal, () => SetDrawerOpen(false));
        SetAnchors(closeRect, Vector2.one, Vector2.one, new Vector2(-53,-50),new Vector2(-9,-6));
        closeText.gameObject.SetActive(false);
        AddCloseGlyph(closeRect);
        BuildPageStrip();

        var viewport = CreatePanel("Viewport", _drawer, Color.clear);
        SetAnchors(viewport, Vector2.zero, Vector2.one, new Vector2(10,6),new Vector2(-10,-112));
        var mask = viewport.gameObject.AddComponent<RectMask2D>();
        mask.padding = Vector4.zero;

        _drawerContent = CreateRect("Content", viewport);
        _drawerContent.anchorMin = new Vector2(0f, 1f);
        _drawerContent.anchorMax = new Vector2(1f, 1f);
        _drawerContent.pivot = new Vector2(0.5f, 1f);
        _drawerContent.anchoredPosition = Vector2.zero;
        _drawerContent.sizeDelta = Vector2.zero;
        var vertical = _drawerContent.gameObject.AddComponent<VerticalLayoutGroup>();
        vertical.padding = new RectOffset(2, 2, 2, 18);
        vertical.spacing = 8f;
        vertical.childControlHeight = true;
        vertical.childControlWidth = true;
        vertical.childForceExpandHeight = false;
        vertical.childForceExpandWidth = true;
        var fitter = _drawerContent.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = _drawer.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = _drawerContent;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28f;
    }

    private void BuildRoomCard()
    {
        _roomCard = CreatePanel("SelectedRoomInvestment", _safeRoot, Ledger);
        SetAnchors(_roomCard, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(8f, 88f), new Vector2(-8f, 288f));
        AddOutline(_roomCard, BrassLine, 1.4f);

        var accent = CreatePanel("Accent", _roomCard, Gold);
        SetAnchors(accent, new Vector2(0f, 0f), new Vector2(0f, 1f),
            Vector2.zero, new Vector2(6f, 0f));

        _roomTitle = CreateText("RoomTitle", _roomCard, 18f, Gold,
            TextAlignmentOptions.TopLeft, true);
        SetAnchors(_roomTitle.rectTransform,Vector2.up,new Vector2(.82f,1),new Vector2(16,-35),new Vector2(0,-7));

        _roomHeadline = CreateText("RoomHeadline", _roomCard, 18f, Cream,
            TextAlignmentOptions.TopLeft, true);
        SetAnchors(_roomHeadline.rectTransform,Vector2.up,Vector2.one,new Vector2(16,-63),new Vector2(-14,-36));
        FitLine(_roomTitle, 12, 18);
        AddBrowseButton();
        FitLine(_roomHeadline, 12, 16);

        _roomDetail = CreateText("RoomDetail", _roomCard, 12.5f, InkSoft,
            TextAlignmentOptions.TopLeft, false);
        _roomDetail.textWrappingMode = TMPro.TextWrappingModes.Normal;
        SetAnchors(_roomDetail.rectTransform,Vector2.up,Vector2.one,new Vector2(16,-145),new Vector2(-14,-67));
        _roomDetail.fontSize=13.5f;
        _roomDetail.color=Hex("#4D564C");
        _roomDetail.lineSpacing=3f;
        _roomDetail.overflowMode = TextOverflowModes.Truncate;

        RectTransform closeRect;
        TextMeshProUGUI closeText;
        CreateButton("CloseRoom", _roomCard, out closeRect, out closeText,
            "×", Walnut, CloseDetailCard);
        SetAnchors(closeRect, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-49f, -43f), new Vector2(-10f, -8f));

        RectTransform primaryRect;
        _roomPrimary = CreateButton("Primary", _roomCard, out primaryRect,
            out _roomPrimaryLabel, "", Teal, null);
        SetAnchors(primaryRect,Vector2.zero,new Vector2(.58f,0),new Vector2(14,8),new Vector2(-4,48));

        RectTransform secondaryRect;
        _roomSecondary = CreateButton("Secondary", _roomCard, out secondaryRect,
            out _roomSecondaryLabel, "", Ink, null);
        SetAnchors(secondaryRect,new Vector2(.58f,0),Vector2.right,new Vector2(4,8),new Vector2(-12,48));
        FitLine(_roomPrimaryLabel, 11, 14);
        FitLine(_roomSecondaryLabel, 11, 14);
    }

    private void BuildContextSheet()
    {
        _contextSheet = CreatePanel("WorldActionSheet", _safeRoot, Ledger);
        SetAnchors(_contextSheet, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(10f, 88f), new Vector2(-8f, 260f));
        AddOutline(_contextSheet, BrassLine, 1.4f);

        var accent = CreatePanel("Accent", _contextSheet, Gold);
        SetAnchors(accent, Vector2.zero, new Vector2(0f, 1f),
            Vector2.zero, new Vector2(6f, 0f));

        _contextContent = CreateRect("Content", _contextSheet);
        Stretch(_contextContent, 12f);
        _contextContent.offsetMin += new Vector2(6f, 2f);
        var layout = _contextContent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 5f;
        layout.padding = new RectOffset(4, 4, 4, 4);
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        _contextSheet.gameObject.SetActive(false);
    }

    private void BuildToast()
    {
        _toastPanel = CreatePanel("Toast", _safeRoot, BookInk);
        _toastGroup = _toastPanel.gameObject.AddComponent<CanvasGroup>();
        _toastGroup.alpha = 0f;
        _toastGroup.blocksRaycasts = false;
        _toastLabel = CreateText("ToastLabel", _toastPanel, 14f, Cream,
            TextAlignmentOptions.Center, true);
        _toastLabel.enableAutoSizing = true;
        _toastLabel.fontSizeMin = 10;
        _toastLabel.fontSizeMax = 14;
        _toastLabel.color = RevivalPaper;
        _toastLabel.textWrappingMode = TextWrappingModes.Normal;
        PositionNotice();
    }

    private void PositionNotice()
    {
        // Inside management, use the title slot. Leave close, tabs, balance
        // and tappable rows uncovered while an action is acknowledged.
        if (_drawerOpen)
        {
            _toastLabel.fontSizeMax = 12.5f;
            float edge = _empireMapOpen ? 244 : 199;
            SetAnchors(_toastPanel, Vector2.up, Vector2.one, new Vector2(15,-64), new Vector2(-edge,-12));
            SetAnchors(_toastLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(5,2), new Vector2(-5,-2));
        }
        else
        {
            _toastLabel.fontSizeMax = 14;
            SetAnchors(_toastPanel,new Vector2(.08f,1),new Vector2(.92f,1),new Vector2(0,-373),new Vector2(0,-321));
            SetAnchors(_toastLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(10,3), new Vector2(-10,-3));
        }
    }

    private void SetRoomButton(
        Button button,
        TextMeshProUGUI label,
        string text,
        Action action,
        bool interactable,
        Color color)
    {
        label.text = text;
        button.onClick.RemoveAllListeners();
        if (action != null) button.onClick.AddListener(() => action());
        button.interactable = interactable;
        button.GetComponent<Image>().color = interactable ? color : Slate;
        label.color = ContrastText(interactable ? color : Slate);
    }

    private void AddSection(string title, string subtitle)
    {
        DeskCopy(CreateRect("Section", _drawerContent), title, subtitle, BookRule, false, true, true);
    }

    private void AddInfoCard(string title, string body, Color accent, float height)
    {
        var item = CreatePanel("InfoCard", _drawerContent, BookPaper);
        DeskCopy(item, title, body, accent, false, true);
    }

    private void AddActionButton(
        string label,
        Action action,
        Color color,
        bool interactable,
        string id = "Action")
    {
        RectTransform rect;
        TextMeshProUGUI text;
        Button button = CreateButton(id, _drawerContent, out rect, out text,
            label, interactable ? (color == Ink ? BookPaper : color) : Slate, action);
        button.interactable = interactable;
        var element = button.gameObject.AddComponent<LayoutElement>();
        FitLine(text, 11, 15);
        element.preferredHeight = 48f;
    }

    private void AddMorningInfo(string title, string body, Color accent, float height)
    {
        var item = CreatePanel("ReportCard", _morningContent, Paper);
        item.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        AddOutline(item, new Color(BrassLine.r, BrassLine.g, BrassLine.b, 0.35f), 0.8f);

        var stripe = CreatePanel("Stripe", item, accent);
        SetAnchors(stripe, Vector2.zero, new Vector2(0f, 1f),
            Vector2.zero, new Vector2(5f, 0f));

        var titleText = CreateText("Title", item, 15.5f, Cream,
            TextAlignmentOptions.TopLeft, true);
        SetAnchors(titleText.rectTransform, new Vector2(0f, 1f), Vector2.one,
            new Vector2(14f, -32f), new Vector2(-10f, -6f));
        titleText.text = title;

        var bodyText = CreateText("Body", item, 13.5f, BookMuted,
            TextAlignmentOptions.TopLeft, false);
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        SetAnchors(bodyText.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(14f, 8f), new Vector2(-10f, -36f));
        bodyText.text = body;
        float w = Mathf.Max(250, _safeRoot.rect.width - 62);
        item.GetComponent<LayoutElement>().preferredHeight = Mathf.Max(height, bodyText.GetPreferredValues(body,w,0).y + 48);
    }

    private void AddMorningAction(
        string label,
        Action action,
        Color color,
        bool interactable,
        string actionName = "ReportAction")
    {
        RectTransform rect;
        TextMeshProUGUI text;
        Button button = CreateButton(
            actionName,
            _morningContent,
            out rect,
            out text,
            label,
            interactable ? color : Slate,
            action);
        button.interactable = interactable;
        FitLine(text, 11, 15);
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
    }

    private void AddPlanButton(
        string title,
        string detail,
        Action action,
        Color color,
        bool interactable,
        bool comparison = false,
        string id = "Plan")
    {
        RectTransform rect;
        TextMeshProUGUI ignored;
        Color background = interactable ? (color == Gold && !comparison ? Hex("#F8E5B6") : Hex("#F6F9EB"))
            : Hex("#EFE5D1");
        var button = CreateButton(id, _drawerContent, out rect, out ignored, "", background, action);
        button.interactable = interactable;
        var colors = button.colors;
        colors.disabledColor = Color.white;
        button.colors = colors;
        ignored.gameObject.SetActive(false);
        DeskCopy(rect, title, detail, interactable ? color : Slate, true, interactable);
    }

    private void AddSpeedButtons()
    {
        var row = CreateRect("SpeedRow", _drawerContent);
        var element = row.gameObject.AddComponent<LayoutElement>();
        element.preferredHeight = 42f;
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 6f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;
        foreach (float speed in new[] { 0f, 0.25f, 1f, 2f })
        {
            float captured = speed;
            RectTransform rect;
            TextMeshProUGUI text;
            Button button = CreateButton(
                "Speed" + speed,
                row,
                out rect,
                out text,
                (_speed == speed ? "● " : "") + (speed == 0 ? L("PAUSE", "暂停") : speed.ToString("0.##") + "x"),
                _speed == speed ? Gold : Ink,
                () => SetSpeed(captured));
            button.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }
    }

    private void ShowMoneyBurst(string message, Color color)
    {
        if (_safeRoot == null || !_safeRoot.gameObject.activeInHierarchy) return;
        if (_drawerOpen || _ledgerOpen || _studioOpen || _frontDeskOpen || _hudMode == WorldHudMode.MorningReport)
        {
            // The desk already shows the balance. A specific confirmation
            // takes priority over the generic cash delta on the next frame.
            if (_drawerOpen && _toastRoutine == null) ShowToast(message);
            return;
        }
        if (_moneyBurstRoutine != null) StopCoroutine(_moneyBurstRoutine);
        if (_moneyBurstText != null) Destroy(_moneyBurstText.gameObject);
        _moneyBurstRoutine = StartCoroutine(MoneyBurstRoutine(message, color));
    }

    private IEnumerator MoneyBurstRoutine(string message, Color color)
    {
        TextMeshProUGUI text = CreateText(
            "MoneyBurst",
            _safeRoot,
            21f,
            color,
            TextAlignmentOptions.Center,
            true);
        _moneyBurstText = text;
        text.enableAutoSizing = true;
        text.fontSizeMin = 14f;
        text.fontSizeMax = 21f;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        SetAnchors(text.rectTransform, new Vector2(.1f, 1), new Vector2(.9f, 1),
            new Vector2(0f,-314f), new Vector2(0f,-278f));
        text.color = color == Coral ? Hex("#FFC0A9") : color == Teal ? Hex("#A9F9D6") : Hex("#FFE5A9");
        AddOutline(text.rectTransform, BookInk, 1.4f);
        text.text = message;
        var group = text.gameObject.AddComponent<CanvasGroup>();
        float t = 0f;
        Vector2 start = text.rectTransform.anchoredPosition;
        while (t < 1.1f)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / 1.1f);
            if (!HotelPreferences.ReduceMotion) text.rectTransform.anchoredPosition = start + Vector2.up * (8f * p);
            group.alpha = 1f - Mathf.Clamp01((p - 0.55f) / 0.45f);
            yield return null;
        }
        Destroy(text.gameObject);
    }

    private IEnumerator BumpCash()
    {
        if (_cashLabel == null || HotelPreferences.ReduceMotion) yield break;
        RectTransform rect = _cashLabel.rectTransform;
        rect.localScale = Vector3.one * 1.14f;
        float t = 0f;
        while (t < 0.2f)
        {
            t += Time.unscaledDeltaTime;
            rect.localScale = Vector3.Lerp(Vector3.one * 1.14f, Vector3.one, t / 0.2f);
            yield return null;
        }
        rect.localScale = Vector3.one;
    }

    private void ShowToast(string message)
    {
        if (_hudMode == WorldHudMode.MorningReport && _reportReceipt != null && _morningReport.gameObject.activeInHierarchy)
        {
            _reportReceipt.text = message;
            return;
        }
        if (_toastRoutine != null) StopCoroutine(_toastRoutine);
        _toastRoutine = StartCoroutine(ToastRoutine(message));
    }

    private IEnumerator ToastRoutine(string message)
    {
        PositionNotice();
        _toastLabel.text = message;
        _toastGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(2.2f);
        float t = 0f;
        while (t < 0.25f && !_drawerOpen)
        {
            t += Time.unscaledDeltaTime;
            _toastGroup.alpha = 1f - t / 0.25f;
            yield return null;
        }
        _toastGroup.alpha = 0f;
        _toastRoutine = null;
    }

    private void UpdateSafeArea(bool force = false)
    {
        if (_safeRoot == null || Screen.width <= 0 || Screen.height <= 0) return;
        var display = new Vector2Int(Screen.width, Screen.height);
        Rect safe = Screen.safeArea;
#if UNITY_EDITOR
        // Game View and Device Simulator can report different targets while switching tabs.
        // Only apply a simulated cutout to the overlay whose viewport matches the device.
        Vector2Int viewport = Vector2Int.RoundToInt(_canvas.pixelRect.size);
        if (viewport.x > 0 && viewport.y > 0 && viewport != display)
        {
            display = viewport;
            safe = viewport.x == UnityEngine.Device.Screen.width && viewport.y == UnityEngine.Device.Screen.height
                ? UnityEngine.Device.Screen.safeArea : new Rect(Vector2.zero, viewport);
        }
#endif
        if (!force && safe == _lastSafeArea && display == _lastScreenSize) return;
        _lastScreenSize = display;
        _lastSafeArea = safe;

        safe = ValidatedSafeArea(safe, display.x, display.y);
        _safeRoot.anchorMin = new Vector2(safe.xMin / display.x, safe.yMin / display.y);
        _safeRoot.anchorMax = new Vector2(safe.xMax / display.x, safe.yMax / display.y);
        _safeRoot.offsetMin = Vector2.zero;
        _safeRoot.offsetMax = Vector2.zero;
        FitBackdrop(_menuBackdrop);
        FitBackdrop(_studioBackdrop);
    }

    public static Rect ValidatedSafeArea(Rect safe, int width, int height)
    {
        if (!(safe.width > 0 && safe.height > 0 && safe.xMin >= 0 && safe.yMin >= 0
              && safe.xMax <= width + 1 && safe.yMax <= height + 1))
            return new Rect(0, 0, Mathf.Max(1, width), Mathf.Max(1, height));
        return Rect.MinMaxRect(safe.xMin, safe.yMin, Mathf.Min(width, safe.xMax), Mathf.Min(height, safe.yMax));
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var go = new GameObject(
            "EventSystem",
            typeof(EventSystem),
            typeof(InputSystemUIInputModule));
        go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static RectTransform CreatePanel(string name, Transform parent, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = RoundedSprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        if (name == "ManagementDesk" || name == "SelectedRoomInvestment" || name == "WorldActionSheet" || name == "MorningReport" || name == "MenuCard") rect.gameObject.AddComponent<HotelPanelReveal>();
        if (name == "EconomyHeader" || name == "BottomNavigation" || name == "ManagementDesk" || name == "MenuCard" || name == "InfoCard" || name == "EmployeePortraitCard") {
            var shadow = rect.gameObject.AddComponent<Shadow>(); shadow.effectColor = new Color(.12f,.16f,.12f,.20f); shadow.effectDistance = new Vector2(0,-4);
        }
        return rect;
    }

    private static Button CreateButton(
        string name,
        Transform parent,
        out RectTransform rect,
        out TextMeshProUGUI label,
        string text,
        Color color,
        Action onClick)
    {
        rect = CreateRect(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = RoundedSprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        AddOutline(rect, new Color(BrassLine.r, BrassLine.g, BrassLine.b, 0.38f), 0.8f);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1.08f,1.08f,1.08f,1);
        colors.pressedColor = new Color(.84f,.84f,.84f,1);
        colors.disabledColor = new Color(.7f,.7f,.7f,.6f);
        colors.colorMultiplier = 1f;
        button.colors = colors;
        rect.gameObject.AddComponent<HotelButtonMotion>();
        if (onClick != null) button.onClick.AddListener(() => { HotelAudio.Click(); onClick(); });

        label = CreateText("Label", rect, 13.5f, ContrastText(color),
            TextAlignmentOptions.Center, true);
        label.text = text;
        Stretch(label.rectTransform, 6f);
        return button;
    }

    private static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        float size,
        Color color,
        TextAlignmentOptions alignment,
        bool bold)
    {
        RectTransform rect = CreateRect(name, parent);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = RuntimeFont;
        text.fontSize = size;
        Image surface = null;
        for (Transform node=parent;node!=null;node=node.parent) {
            var candidate=node.GetComponent<Image>();
            if(candidate!=null && candidate.color.a>.3f){surface=candidate;break;}
        }
        bool lightSurface = surface != null && surface.color.a > .3f && (surface.color.r*.2126f+surface.color.g*.7152f+surface.color.b*.0722f) > .55f;
        text.color = lightSurface && (color == Cream || color == White || color == Gold || color == InkSoft)
            ? (color == InkSoft ? Hex("#726A56") : RevivalInk) : color;
        text.alignment = alignment;
        text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        text.characterSpacing = 0.35f;
        text.raycastTarget = false;
        text.overflowMode = TextOverflowModes.Truncate;
        text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        return text;
    }

    private static void AddCloseGlyph(RectTransform parent)
    {
        RectTransform forward = CreatePanel("SlashForward", parent, Cream);
        RectTransform back = CreatePanel("SlashBack", parent, Cream);
        SetAnchors(forward, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-8f, -1.5f), new Vector2(8f, 1.5f));
        SetAnchors(back, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-8f, -1.5f), new Vector2(8f, 1.5f));
        forward.localRotation = Quaternion.Euler(0f, 0f, 45f);
        back.localRotation = Quaternion.Euler(0f, 0f, -45f);
        forward.GetComponent<Image>().raycastTarget = false;
        back.GetComponent<Image>().raycastTarget = false;
    }

    private static void AddOutline(RectTransform rect, Color color, float distance)
    {
        var outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(distance, -distance);
        outline.useGraphicAlpha = true;
    }

    private static Color ContrastText(Color background)
    {
        float luminance =
            background.r * 0.2126f +
            background.g * 0.7152f +
            background.b * 0.0722f;
        return luminance > 0.43f ? Ink : Cream;
    }

    internal static TMP_FontAsset PresentationFont => RuntimeFont;

    private static TMP_FontAsset RuntimeFont
    {
        get
        {
            if (_runtimeFont != null) return _runtimeFont;
            _runtimeFont = Resources.Load<TMP_FontAsset>("HotelFonts/HotelCjk");
            if (_runtimeFont != null) return _runtimeFont;

            string[] installed = Font.GetOSInstalledFontNames();
            string[] preferredFamilies =
            {
                "Microsoft YaHei UI",
                "PingFang SC",
                "Noto Sans CJK SC",
                "Noto Sans SC",
                "Droid Sans Fallback",
                "Arial Unicode MS",
                "SimHei"
            };
            const string probe = "酒店经营现金房间员工收益回本";
            for (int i = 0; i < preferredFamilies.Length && _runtimeFont == null; i++)
            {
                string family = preferredFamilies[i];
                bool available = false;
                for (int j = 0; j < installed.Length; j++)
                {
                    if (!string.Equals(installed[j], family, StringComparison.OrdinalIgnoreCase))
                        continue;
                    family = installed[j];
                    available = true;
                    break;
                }
                if (!available) continue;

                TMP_FontAsset candidate = TMP_FontAsset.CreateFontAsset(family, "Regular", 48);
                if (candidate == null) continue;
                candidate.TryAddCharacters(probe, out _);
                if (candidate.HasCharacters(probe))
                {
                    candidate.name = "Runtime CJK UI";
                    _runtimeFont = candidate;
                }
                else
                {
                    Destroy(candidate);
                }
            }

            if (_runtimeFont == null)
                _runtimeFont = TMP_Settings.defaultFontAsset;
            return _runtimeFont;
        }
    }

    private static void Stretch(RectTransform rect, float inset = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static void SetAnchors(
        RectTransform rect,
        Vector2 min,
        Vector2 max,
        Vector2 offsetMin,
        Vector2 offsetMax)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    private int RateForTemplate(PriceTemplate template, RoomTier tier)
    {
        float multiplier = PricingPolicy.MultiplierOf(template);
        if (PricingPolicy.IsWeekend(Sim.Clock.CurrentDay))
            multiplier *= PricingPolicy.WeekendMultiplier;
        int market = RoomRateTable.Default.For(tier);
        return SimMath.RoundToInt(market * multiplier);
    }

    private int CountStaff(StaffRole role)
    {
        int count = 0;
        foreach (StaffSimEntry entry in Sim.Staff.Entries)
            if (entry.member != null && entry.member.Role == role) count++;
        return count;
    }

    private static RoomTier ReclaimTarget(ReclaimPlanKind kind)
    {
        switch (kind)
        {
            case ReclaimPlanKind.Refit: return RoomTier.Basic;
            case ReclaimPlanKind.FullFit: return RoomTier.Better;
            default: return RoomTier.Old;
        }
    }

    private static string RoleName(StaffRole role)
    {
        if (!GameText.UseChinese) return role.ToString().ToUpperInvariant();
        switch (role)
        {
            case StaffRole.Reception: return "前台";
            case StaffRole.Housekeeper: return "客房清洁";
            case StaffRole.Inspector: return "验房";
            default: return role.ToString();
        }
    }

    private static string RoleConsequence(StaffRole role)
    {
        if (!GameText.UseChinese)
        {
            switch (role)
            {
                case StaffRole.Reception: return "Faster check-in protects arrivals and ratings.";
                case StaffRole.Housekeeper: return "More clean rooms become sellable sooner.";
                default: return "Inspection releases cleaned rooms back to sale.";
            }
        }

        switch (role)
        {
            case StaffRole.Reception: return "提高入住办理速度，减少排队流失和差评。";
            case StaffRole.Housekeeper: return "更快清理退房，缩短房间停止销售的时间。";
            default: return "验房越快，清洁完成的房间越早恢复销售。";
        }
    }

    private static string StaffStateName(StaffOperationalState state)
    {
        if (!GameText.UseChinese) return state.ToString();
        switch (state)
        {
            case StaffOperationalState.Available: return "在班待命";
            case StaffOperationalState.Assigned: return "前往任务";
            case StaffOperationalState.Working: return "工作中";
            case StaffOperationalState.Break: return "休息中";
            case StaffOperationalState.Slacking: return "摸鱼中";
            case StaffOperationalState.Absent: return "缺勤";
            default: return "下班";
        }
    }

    private static string PriceTemplateName(PriceTemplate template)
    {
        if (!GameText.UseChinese) return template.ToString().ToUpperInvariant();
        switch (template)
        {
            case PriceTemplate.Clearance: return "清仓价  70%";
            case PriceTemplate.Conservative: return "稳健价  90%";
            case PriceTemplate.Squeeze: return "榨利价  125%";
            default: return "市场价  100%";
        }
    }

    private static string PriceTemplateConsequence(PriceTemplate template)
    {
        if (!GameText.UseChinese) return GameText.T(PricingPolicy.LabelOf(template));
        switch (template)
        {
            case PriceTemplate.Clearance: return "入住率更高，但客群更杂、清洁压力更大";
            case PriceTemplate.Conservative: return "较容易售出，利润和期待都偏低";
            case PriceTemplate.Squeeze: return "单房利润最高，但客人期待与差评风险上升";
            default: return "需求、利润和期待保持平衡";
        }
    }

    private static string ReclaimName(ReclaimPlanKind kind)
    {
        switch (kind)
        {
            case ReclaimPlanKind.PatchUp: return L("PATCH UP", "修旧复原");
            case ReclaimPlanKind.Refit: return L("REFIT", "基础换新");
            default: return L("FULL FIT", "全套翻新");
        }
    }

    private static string RenovationName(RenovationPlanKind kind)
    {
        if (!GameText.UseChinese) return kind.ToString().ToUpperInvariant();
        switch (kind)
        {
            case RenovationPlanKind.Economy: return "经济装修";
            case RenovationPlanKind.Standard: return "标准装修";
            default: return "豪华装修";
        }
    }

    private static string L(string english, string chinese) =>
        GameText.UseChinese ? chinese : english;

    private static Color Hex(string value)
    {
        return ColorUtility.TryParseHtmlString(value, out Color color)
            ? color
            : Color.magenta;
    }

    private static Sprite RoundedSprite
    {
        get
        {
            if (_roundedSprite != null) return _roundedSprite;
            const int size = 32;
            const float radius = 8f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RuntimeRoundedRect",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(radius - x, 0f);
                    dx = Mathf.Max(dx, x - (size - 1 - radius));
                    float dy = Mathf.Max(radius - y, 0f);
                    dy = Mathf.Max(dy, y - (size - 1 - radius));
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius + 0.5f - distance);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            texture.Apply();
            _roundedSprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
            _roundedSprite.name = "RuntimeRoundedRect";
            return _roundedSprite;
        }
    }
}

public static class RoomInvestmentMath
{
    public static int TotalInvestment(int cashCost, int materialUnits, int materialUnitPrice)
    {
        return Mathf.Max(0, cashCost)
               + Mathf.Max(0, materialUnits) * Mathf.Max(0, materialUnitPrice);
    }

    public static int SoldNightsToPayback(int totalInvestment, int nightlyGain)
    {
        if (totalInvestment <= 0) return 0;
        if (nightlyGain <= 0) return 999;
        return Mathf.CeilToInt(totalInvestment / (float)nightlyGain);
    }
}
