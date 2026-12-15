using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private RectTransform _cycleCameraButton;
    private TextMeshProUGUI _cycleCameraText;
    private bool _ledgerOpen;
    private HotelSimSceneBridge _ledgerHost;
    private RectTransform _ledgerShade, _ledgerPaper, _hotelBoard;
    private TextMeshProUGUI _boardEstimateBasis, _boardIncome, _boardCosts, _boardNet, _boardCaption, _boardHint;
    private readonly TextMeshProUGUI[] _roomSummary = new TextMeshProUGUI[5];
    private readonly TextMeshProUGUI[] _filters = new TextMeshProUGUI[8];
    private Button[] _keys;
    private TextMeshProUGUI[] _keyDetails;
    private readonly int[] _counts = new int[8];
    private TextMeshProUGUI _boardRefit;
    private int _boardFilter;

    // In a portrait game the visible centre moves when an action card opens.
    // Send actual overlay pixels, including the safe area, to the world camera.
    private void LateUpdate()
    {
        if (_touring) return;
        UpdateEventScene();
        if (_sceneRig == null || _sceneTimeControls == null || _ledgerOpen
            || !_sceneTimeControls.gameObject.activeInHierarchy) return;
        bool free = !_alertStrip.gameObject.activeInHierarchy &&
                    (_frontDeskBadge == null || !_frontDeskBadge.gameObject.activeInHierarchy);
        bool modeVisible = free || Walking || (_serviceAlert && _alertStrip.gameObject.activeInHierarchy &&
            (_frontDeskBadge == null || !_frontDeskBadge.gameObject.activeInHierarchy));
        if (_sceneModeButton.gameObject.activeSelf != modeVisible) _sceneModeButton.gameObject.SetActive(modeVisible);
        float start = modeVisible ? 124 : 10;
        if (!Mathf.Approximately(_alertStrip.offsetMin.x, start))
            _alertStrip.offsetMin = new Vector2(start, _alertStrip.offsetMin.y);
        float left = 10f - _safeRoot.rect.width - _sceneTimeControls.offsetMin.x;
        PlaceEventLink(free, left);
        if (!Mathf.Approximately(_sceneModeButton.offsetMin.x, left))
            SetAnchors(_sceneModeButton, Vector2.zero, Vector2.up, new Vector2(left,0),new Vector2(left+107,0));
        _cycleCameraText.text = _sceneRig.PreviousRoom > 0 ? L("To ", "回 ") + _sceneRig.PreviousRoom
            : _sceneRig.IsFloorOverview
            ? RoomSelection.Selected > 0 ? L("Room","回房间") : L("Back","返回")
            : _sceneRig.IsRoomFramed && _sceneRig.IsAbove == HotelPreferences.RoomsFromAbove
                ? _sceneRig.IsAbove ? L("Angle","斜视房间") : L("Above","俯视房间")
            : !_sceneRig.IsRoomFramed && RoomSelection.Selected > 0 ? L("Frame","看全房间")
            : L("Full floor","整层");
        RectTransform bottom = _contextSheet.gameObject.activeInHierarchy ? _contextSheet
            : _roomCard.gameObject.activeInHierarchy ? _roomCard
            : _opportunityBar.gameObject.activeInHierarchy ? _opportunityBar : _bottomNav;
        var min = _safeRoot.TransformPoint(_safeRoot.rect.min);
        var max = _safeRoot.TransformPoint(_safeRoot.rect.max);
        // Reserve the full card from its first frame. HotelPanelReveal
        // scales it from 96% while fading in. Measuring that animation made
        // the camera breathe on every room selection and preview return.
        float low = bottom.parent.TransformPoint(bottom.localPosition + (Vector3)bottom.rect.max).y;
        float high = _sceneTimeControls.TransformPoint(_sceneTimeControls.rect.min).y;
        if (high > low && max.x > min.x)
        {
            var visible = Rect.MinMaxRect(min.x,low,max.x,high);
            _sceneRig.SetSceneViewport(visible);
            if (_guideRig != _sceneRig)
            {
                UnbindFloorGuide();
                _guideRig = _sceneRig;
                _guideRig.ViewComposed += RefreshFloorGuide;
            }
        }
    }

    private void BuildRoomSummary()
    {
        CreateButton("HotelOverview", _topPanel, out var band, out var empty, "", Hex("#EBE4CE"), OpenHotelBoard);
        SetAnchors(band, Vector2.up, Vector2.one, new Vector2(6, -106), new Vector2(-6, -69));
        empty.gameObject.SetActive(false);
        for (int i = 0; i < _roomSummary.Length; i++)
        {
            var text = CreateText("RoomCount" + i, band, 13, i == 0 ? Teal : RevivalInk, TextAlignmentOptions.Center, true);
            SetAnchors(text.rectTransform, new Vector2(i * .165f, 0), new Vector2((i + 1) * .165f, 1),
                new Vector2(2, 2), new Vector2(-2, -2));
            FitLine(text, 9, 13);
            _roomSummary[i] = text;
        }
        var view = CreatePanel("LedgerTab", band, Hex("#976328"));
        SetAnchors(view, new Vector2(.83f, 0), Vector2.one, Vector2.one, -Vector2.one);
        var label = CreateText("ViewLabel", view, 13, RevivalPaper, TextAlignmentOptions.Center, true);
        label.text = L("Map  ›", "房态  ›");
        Stretch(label.rectTransform, 2);
    }

    private static int Bucket(HotelSim sim, RoomRecord room)
    {
        if (sim.Renovations.IsRenovating(room.number) || sim.Clearing.IsClearing(room.number)) return 6;
        switch (room.state)
        {
            case RoomSimState.Ready: return 1;
            case RoomSimState.Occupied: return 2;
            case RoomSimState.Blocked: return 4;
            case RoomSimState.Ruined: return 5;
            default: return 3;
        }
    }

    private bool FirstRefit(RoomRecord room, int bucket) =>
        bucket <= 4 && !Sim.Journey.State.renovated.Contains(room.number);

    private int _leaving;

    private static string RoomCaption(int bucket, bool leaving) =>
        leaving ? L("Leaving", "待退房") : bucket == 2 ? L("In use","在住") : StateCaption(bucket);

    private string RoomCaption(int bucket, int number) =>
        RoomCaption(bucket, bucket == 2 && !Sim.HasActiveStay(number));

    private string ResidentsSummary()
    {
        if (_leaving == 0) return L("In use ", "在住 ") + _counts[2];
        int paid = _counts[2] - _leaving;
        if (paid == 0) return RoomCaption(2, true) + " " + _leaving;
        return L("In ", "住 ") + paid + L(" Out ", " 退 ") + _leaving;
    }

    private void RefreshRoomSummary()
    {
        _leaving = 0;
        System.Array.Clear(_counts, 0, _counts.Length);
        for (int i = 0; i < Sim.Rooms.Count; i++)
        {
            var room = Sim.Rooms.Peek(i);
            int bucket = Bucket(Sim, room);
            _counts[0]++;
            _counts[bucket]++;
            if (bucket == 2 && !Sim.HasActiveStay(room.number)) _leaving++;
            RecordGuideRoom(room.number, bucket);
            if (FirstRefit(room, bucket)) _counts[7]++;
        }
        _roomSummary[0].text = L("Ready ", "可入住 ") + _counts[1];
        _roomSummary[1].text = ResidentsSummary();
        // These counts partition the hotel. Refit history is a separate
        // attribute of opened rooms and must never be added to the room total.
        _roomSummary[2].text = L("Prep ", "整备 ") + _counts[3];
        _roomSummary[3].text = (_counts[6] == 0 ? L("Faults ", "故障 ") :
            _counts[4] == 0 ? L("Works ", "施工 ") : L("Closed ", "停售 ")) + (_counts[4] + _counts[6]);
        _roomSummary[4].text = L("Ruins ", "待复原 ") + _counts[5];
    }

    private bool BeginLedger()
    {
        var host = HotelSimSceneBridge.Instance;
        if (_ledgerOpen || host == null || host.IsSuspended || host.AwaitingMorningReport
            || _hudMode != WorldHudMode.Operations || Sim == null || !UiLayout.TryOpenModal(this)) return false;
        CloseScenePanels();
        _ledgerOpen = true;
        _ledgerHost = host;
        _ledgerHost.IsSuspended = true;
        _skipTargetMinute = -1;
        Time.timeScale = 0;
        if (_ledgerShade == null)
        {
            _ledgerShade = CreatePanel("LedgerShade", _safeRoot, new Color(.03f, .09f, .08f, .84f));
            Stretch(_ledgerShade, 0);
            _ledgerPaper = CreatePanel("LedgerPaper", _ledgerShade, RevivalPaper);
            _ledgerPaper.anchorMin = _ledgerPaper.anchorMax = new Vector2(.5f, .5f);
            _ledgerPaper.sizeDelta = new Vector2(462, 750);
            _ledgerPaper.anchoredPosition = Vector2.zero;
            CreateButton("CloseLedger", _ledgerPaper, out var x, out var empty, "", Walnut, CloseLedger);
            SetAnchors(x, Vector2.one, Vector2.one, new Vector2(-54, -55), new Vector2(-10, -11));
            empty.gameObject.SetActive(false);
            AddCloseGlyph(x);
        }
        _ledgerPaper.sizeDelta = new Vector2(462, 750);
        _ledgerShade.SetAsLastSibling();
        _ledgerShade.gameObject.SetActive(true);
        FitLedger();
        return true;
    }

    private void FitLedger()
    {
        var size = _safeRoot.rect.size;
        if (size.x > 12 && ((_hotelBoard != null && _hotelBoard.gameObject.activeSelf)
            || (_sceneNavigator != null && _sceneNavigator.gameObject.activeSelf)))
        {
            float height = Mathf.Clamp((size.y - 12) * 462 / (size.x - 12), 750, 970);
            if (!Mathf.Approximately(height, _ledgerPaper.sizeDelta.y))
                _ledgerPaper.sizeDelta = new Vector2(462, height);
        }
        _ledgerPaper.localScale = Vector3.one * Mathf.Min((size.x - 12) / 462, (size.y - 12) / _ledgerPaper.sizeDelta.y);
    }

    private void TickLedger()
    {
        if (_ledgerHost == null || _ledgerHost != HotelSimSceneBridge.Instance || Sim == null
            || _ledgerHost.AwaitingMorningReport || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame))
        {
            CloseLedger();
            return;
        }
        Time.timeScale = 0;
        if (_programPage != null) LayoutProgram();
        else if (_turnPage != null) LayoutTurn();
        else FitLedger();
    }

    private void CloseLedger()
    {
        if (!_ledgerOpen) return;
        _ledgerOpen = false;
        UiLayout.CloseModal(this);
        if (_ledgerHost != null) _ledgerHost.IsSuspended = false;
        _ledgerHost = null;
        if (_ledgerShade != null) _ledgerShade.gameObject.SetActive(false);
        if (_hotelBoard != null) _hotelBoard.gameObject.SetActive(false);
        if (_sceneNavigator != null) _sceneNavigator.gameObject.SetActive(false);
        HideAlarmNotice();
        HideCallPage();
        HideReadyList();
        HideKeyService();
        HideTurn();
        HideSearch();
        CloseProgram();
        Time.timeScale = _speed;
        ForceAllRefresh();
    }

    private static void LedgerBox(RectTransform rect, float x, float top, float width, float height)
    {
        SetAnchors(rect, Vector2.up, Vector2.up, new Vector2(x, -top - height), new Vector2(x + width, -top));
    }

    private static TextMeshProUGUI LedgerLine(Transform parent, string name, string value, int font, Color tint,
        float x, float y, float width, float height, bool bold = true)
    {
        var t = CreateText(name, parent, font, tint, TextAlignmentOptions.MidlineLeft, bold);
        LedgerBox(t.rectTransform, x, y, width, height);
        FitLine(t, Mathf.Min(font, 10), font);
        t.text = value;
        return t;
    }

    private static Color BoardInk(int bucket)
    {
        switch (bucket)
        {
            case 1: return Hex("#236D56");
            case 2: return Hex("#365D7A");
            case 3: return Hex("#916020");
            case 4: return Hex("#A14333");
            case 5: return Hex("#DFD6BF");
            case 6: return Hex("#78506B");
            case 7: return Hex("#79472C");
            default: return RevivalInk;
        }
    }

    private static string StateCaption(int bucket)
    {
        switch (bucket)
        {
            case 1: return L("Ready","可入住");
            case 2: return L("Guests","住客");
            case 3: return L("Service","待整备");
            case 4: return L("Blocked","封房");
            case 5: return L("Ruins","待复原");
            case 6: return L("Works","施工中");
            case 7: return L("Not refitted","待翻新");
            default: return L("All","全部");
        }
    }

    private void OpenHotelBoard()
    {
        if (!BeginLedger()) return;
        if (_hotelBoard == null) BuildHotelBoard();
        _hotelBoard.gameObject.SetActive(true);
        RefreshRoomSummary();
        RefreshEconomySnapshot();
        var e = _economySnapshot;
        int wages = Sim.Shifts.DailyWageCost(Sim.Staff, Sim.Clock.CurrentDay);
        int net = e.ExpectedDailyNet;
        _boardIncome.text = L("Sales est. $", "预计营收  $") + e.AdjustedSales.ToString("N0")
            + L("  ·  Unsettled $", "    ·    在住待结 $") + Sim.UnsettledRoomRevenue.ToString("N0")
            + (Sim.HasEventToday ? L("    ·    Tickets $", "    ·    活动票款 $") + Sim.EventSalesToday : "");
        _boardNet.text = L("Tonight est.  ", "今晚预计利润  ") + (net < 0 ? "−$" : "+$") + Mathf.Abs(net).ToString("N0");
        _boardEstimateBasis.text = L("Current guests  ", "现有住客预计利润  ") + BookSigned(e.NetOnCurrentBusiness)
            + (e.Tonight.Remaining > 0
                ? L("   ·   Extra check-ins  ", "   ·   预计再接 ") + e.Tonight.CanServe + "/" + e.Tonight.Remaining
                    + L("    ", " 单   ") + BookSigned(e.Tonight.AdditionalNet)
                : L("   ·   No more arrivals", "   ·   无待接订单"));
        _boardCosts.text = L("Wages $", "工资 $") + wages + L("    Fees $", "    佣金 $") + e.ExpectedCommission
            + L("   Interest $", "   利息 $") + ExpectedDailyInterest()
            + (Sim.FacilityDailyUpkeep > 0 ? L("   Upkeep $", "   维护 $") + Sim.FacilityDailyUpkeep : "")
            + (Sim.AlarmChargeToday > 0 ? L("   Alarm $","   火警自付 $") + Sim.AlarmChargeToday : "")
            + (Sim.HasEventToday ? L("    Event fee $", "    活动成本 $") + Sim.EventFeeToday : "");
        _boardCaption.text = L("Rooms  /  ", "全店房态  /  ") + Sim.Rooms.Count + L(" rooms", " 间");
        _boardRefit.text = L("Open ", "开放 ") + Sim.Rooms.OpenRoomCount + L("  ·  Operating ", "  ·  可运营 ") + Sim.ServiceableRooms
            + L("  ·  Refitted ", "  ·  已翻新 ") + Sim.Journey.State.renovated.Count;
        FitLedger();
        PaintBoard(0);
    }

    private void BuildHotelBoard()
    {
        _hotelBoard = CreateRect("HotelLedger", _ledgerPaper);
        Stretch(_hotelBoard, 0);
        var p = _hotelBoard;
        _boardCaption = LedgerLine(p, "BoardTitle", "", 20, RevivalInk, 16, 10, 169, 44);
        CreateButton("ViewPlan", p, out var plan, out var planLabel, L("Map  ›", "平面图  ›"), Teal,
            () => { CloseLedger(); OpenSceneNavigator(); });
        LedgerBox(plan, 192, 11, 102, 44);
        FitLine(planLabel, 11, 15);
        var net = CreatePanel("Net", p, Hex("#1E4D40"));
        LedgerBox(net, 12, 61, 438, 100);
        _boardNet = LedgerLine(net, "NetEstimate", "", 22, Hex("#FAD384"), 14, 3, 288, 29);
        _boardIncome = LedgerLine(net, "Income", "", 15, RevivalPaper, 14, 32, 289, 22);
        _boardCosts = LedgerLine(net, "Costs", "", 14, RevivalPaper, 14, 54, 411, 22);
        CreateButton("BoardPlanToday", net, out var outlook, out var planText, L("Arrivals  ›", "到店预报  ›"),
            Teal, () => { CloseLedger(); OpenReadiness(); });
        LedgerBox(outlook, 308, 4, 125, 42);
        FitLine(planText, 11, 14);
        _boardEstimateBasis = LedgerLine(net, "EstimateBasis", "", 12, Hex("#D2E8DB"), 14, 76, 411, 20, false);
        var refit = CreatePanel("RefitHistory", p, Hex("#EEE2C6"));
        LedgerBox(refit, 12, 258, 438, 46);
        _boardRefit = LedgerLine(refit, "Refitted", "", 15, Walnut, 12, 0, 235, 46);
        for (int i = 0; i < _filters.Length; i++)
        {
            int filter = i;
            CreateButton("BoardFilter" + i, p, out var rect, out var t, "", BoardInk(i), () => PaintBoard(filter));
            if (i == 0) LedgerBox(rect, 300, 11, 94, 44);
            else if (i == 7) LedgerBox(rect, 265, 261, 182, 40);
            else LedgerBox(rect, 12 + ((i - 1) % 3) * 148, 168 + ((i - 1) / 3) * 44, 142, 39);
            FitLine(t, 11, 15);
            _filters[i] = t;
        }
        _boardHint = LedgerLine(p, "BoardHint", "", 14, RevivalInk, 16, 305, 431, 27, false);
        var floors = CreateRect("RoomNumbers", p);
        SetAnchors(floors, Vector2.zero, Vector2.one, new Vector2(10, 8), new Vector2(-10, -332));
        int storeys = HotelFloorPlan.GuestFloors;
        int keys = HotelFloorPlan.KeysPerFloor;
        bool inn = HotelFloorPlan.Compact;
        int cols = storeys == 1 ? 2 : inn ? 5 : 10;
        int rows = keys / cols;
        _keys = new Button[storeys * keys];
        _keyDetails = new TextMeshProUGUI[_keys.Length];
        for (int floor = 2; floor < storeys + 2; floor++)
        {
            var wing = CreateRect("Storey" + floor, floors);
            float top = 1f - (floor - 2f) / storeys;
            SetAnchors(wing, new Vector2(0,top - 1f/storeys), new Vector2(1,top), Vector2.zero, Vector2.zero);
            string caption = floor + "F  /  " + L("Guest rooms", "客房");
            if (inn) caption += L("   ·   Nightly rates", "   ·   每晚房价");
            LedgerLine(wing, "Floor" + floor, caption, inn ? 15 : 13, Slate, 4, 0, 430, 21);
            var grid = CreateRect("Numbers", wing);
            SetAnchors(grid, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0,-21));
            for (int i = 0; i < keys; i++)
            {
                int number = floor * 100 + i + 1;
                var key = CreateButton("BoardRoom" + number, grid, out var rect, out var t, number.ToString(), Teal, () =>
                {
                    if (!_ledgerOpen || !Sim.Rooms.Contains(number)) return;
                    CloseLedger();
                    GoToRoomNumber(number);
                });
                int index = (floor - 2) * keys + i;
                float x = (i % cols) / (float)cols, y = 1f - (i / cols) / (float)rows;
                float gap = cols == 2 ? 3 : 1.4f;
                SetAnchors(rect, new Vector2(x, y - 1f/rows), new Vector2(x + 1f/cols, y),
                    new Vector2(gap, gap), new Vector2(-gap, -gap));
                _keys[index] = key;
                if (!inn)
                {
                    Stretch(t.rectTransform, 1);
                    FitLine(t, 12, 16);
                    continue;
                }
                SetAnchors(t.rectTransform, new Vector2(0, .44f), Vector2.one, new Vector2(3, 0), new Vector2(-3, -2));
                FitLine(t, 11, cols == 2 ? 20 : 17);
                var line = CreateText("Terms", rect, 15, RevivalPaper, TextAlignmentOptions.Center, false);
                SetAnchors(line.rectTransform, Vector2.zero, new Vector2(1, .44f), new Vector2(3, 2), new Vector2(-3, 0));
                FitLine(line, 9, cols == 2 ? 16 : 13);
                _keyDetails[index] = line;
            }
        }
    }

    private string KeyTerms(RoomRecord room, int bucket, bool full)
    {
        int n = room.number;
        switch (bucket)
        {
            case 1:
                string rate = "$" + Sim.Pricing.PriceFor(Sim.Clock.CurrentDay, room.tier);
                if (!full) return rate;
                if (Sim.FirstSalePriority(n)) return rate + L(" · First sale priority", " · 首单优先");
                return rate + "  ·  " + GameText.T(room.tier.ToString())
                    + (RenovationPreview.MeetsQuality(Sim.DeliveredQualityOf(n), room.tier)
                        ? L(" · Meets rate", "达标") : L(" · Below rate", "未达标"));
            case 2:
                return Sim.TryGetActiveStay(n, out var stay) ? L("Locked $", "锁价 $") + stay.nightlyRate
                    : full ? L("No bill · auto checkout", "自动退房 · 不计费") : L("No bill", "不计费");
            case 3:
                return room.state == RoomSimState.AwaitingInspection ? L("Inspect", "待验房")
                    : room.state == RoomSimState.Cleaning ? L("Cleaning", "清洁中") : L("To clean", "待清洁");
            case 4: return L("Repair", "待维修");
            case 5: return full ? L("Clear free  /  Restore", "免费清废  /  出资复原") : StateCaption(bucket);
            default:
                var project = Sim.Renovations.JobFor(n);
                if (project?.Express == true) return L("Ready ", "可住 ") + WorkshopTime(project.workshopDue);
                return Sim.Clearing.IsClearing(n) ? L("Clear ", "清废 ") + Sim.Clearing.ProgressOf(n).ToString("P0")
                    : L("Refit ", "翻新 ") + (Sim.Renovations.JobFor(n)?.Progress ?? 0f).ToString("P0");
        }
    }

    private void PaintBoard(int filter)
    {
        _boardFilter = filter;
        for (int i = 0; i < _filters.Length; i++)
        {
            _filters[i].text = (i == filter ? "•  " : "")
                + (i == 2 ? ResidentsSummary() : StateCaption(i) + "  " + _counts[i]);
            _filters[i].color = i == 5 ? RevivalInk : RevivalPaper;
        }
        int marked = MarkedRoom;
        _boardHint.text = filter == 0 && marked > 0 ? L("★  Marked room  ", "★  已标记房间  ") + marked
            + L("  ·  Tap the number to visit","  ·  点房号查看")
            : filter == 2 && _leaving > 0
            ? L("Leaving ", "其中待退房 ") + _leaving + L(" · No new bill. Tap a room or wait.", " 间 · 不计费。点房号可提前办理，也可等客人自行离店。")
            : filter == 7 ? L("Open stock never refitted · vacant rooms first",
            "待翻新含已开放、从未翻新的客房，优先选择空房")
            : filter == 5 ? L("Tap a room to send a crew or fund a restoration.", "点房号，可派人清废或投资复原。")
            : filter == 0 ? L("Tap a state to filter or a room number to visit.", "点房态筛选，点房号看实景。翻新进度单独统计。")
            : L("Showing ", "只看") + StateCaption(filter) + L("   ·   Tap All to reset", "   ·   点「全部」恢复所有房间");
        int keys = HotelFloorPlan.KeysPerFloor;
        bool full = HotelFloorPlan.GuestFloors == 1;
        for (int i = 0; i < _keys.Length; i++)
        {
            int number = (2 + i / keys) * 100 + i % keys + 1;
            var button = _keys[i];
            bool exists = Sim.Rooms.Contains(number);
            button.gameObject.SetActive(exists);
            if (!exists) continue;
            var room = Sim.Rooms.At(number);
            int bucket = Bucket(Sim, room);
            bool selected = _boardFilter == 0 || bucket == filter || (filter == 7 && FirstRefit(room, bucket));
            button.interactable = selected;
            button.targetGraphic.color = selected ? BoardInk(bucket) : Hex("#E5DED0");
            var roomLabel = button.GetComponentInChildren<TextMeshProUGUI>();
            roomLabel.text = (number == marked ? "★" : "") + number
                + (full ? "   " + RoomCaption(bucket, number) : "");
            roomLabel.color = !selected ? Hex("#C4BEAF")
                : bucket == 5 ? Hex("#685D4C") : RevivalPaper;
            if (_keyDetails[i] == null) continue;
            _keyDetails[i].text = KeyTerms(room, bucket, full);
            _keyDetails[i].color = roomLabel.color;
        }
    }
}
