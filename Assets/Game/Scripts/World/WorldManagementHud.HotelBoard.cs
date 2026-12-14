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
    private TextMeshProUGUI _boardIncome, _boardCosts, _boardNet, _boardCaption, _boardHint;
    private readonly TextMeshProUGUI[] _roomSummary = new TextMeshProUGUI[4];
    private readonly TextMeshProUGUI[] _filters = new TextMeshProUGUI[8];
    private readonly Button[] _keys = new Button[100];
    private readonly int[] _counts = new int[8];
    private int _boardFilter;

    // In a portrait game the visible centre moves when an action card opens.
    // Send actual overlay pixels, including the safe area, to the world camera.
    private void LateUpdate()
    {
        if (_sceneRig == null || _sceneTimeControls == null || _ledgerOpen
            || !_sceneTimeControls.gameObject.activeInHierarchy) return;
        bool free = !_alertStrip.gameObject.activeInHierarchy &&
                    (_frontDeskBadge == null || !_frontDeskBadge.gameObject.activeInHierarchy);
        if (_cycleCameraButton.gameObject.activeSelf != free) _cycleCameraButton.gameObject.SetActive(free);
        float left = 10f - _safeRoot.rect.width - _sceneTimeControls.offsetMin.x;
        if (!Mathf.Approximately(_cycleCameraButton.offsetMin.x, left))
            SetAnchors(_cycleCameraButton, Vector2.zero, Vector2.up, new Vector2(left, 0), new Vector2(left + 107, 0));
        _cycleCameraText.text = _sceneRig.IsFloorOverview && RoomSelection.Selected > 0
            ? L("Back to room", "回到整间") : L("Cycle view", "切换视角");
        RectTransform bottom = _contextSheet.gameObject.activeInHierarchy ? _contextSheet
            : _roomCard.gameObject.activeInHierarchy ? _roomCard
            : _opportunityBar.gameObject.activeInHierarchy ? _opportunityBar : _bottomNav;
        var min = _safeRoot.TransformPoint(_safeRoot.rect.min);
        var max = _safeRoot.TransformPoint(_safeRoot.rect.max);
        float low = bottom.TransformPoint(bottom.rect.max).y;
        float high = _sceneTimeControls.TransformPoint(_sceneTimeControls.rect.min).y;
        if (high > low && max.x > min.x) _sceneRig.SetSceneViewport(Rect.MinMaxRect(min.x, low, max.x, high));
    }

    private void BuildRoomSummary()
    {
        CreateButton("HotelOverview", _topPanel, out var band, out var empty, "", Hex("#EBE4CE"), OpenHotelBoard);
        SetAnchors(band, Vector2.up, Vector2.one, new Vector2(6, -106), new Vector2(-6, -69));
        empty.gameObject.SetActive(false);
        for (int i = 0; i < 4; i++)
        {
            var text = CreateText("RoomCount" + i, band, 13, i == 0 ? Teal : RevivalInk, TextAlignmentOptions.Center, true);
            SetAnchors(text.rectTransform, new Vector2(i * .206f, 0), new Vector2((i + 1) * .206f, 1),
                new Vector2(2, 2), new Vector2(-2, -2));
            FitLine(text, 9, 13);
            _roomSummary[i] = text;
        }
        var view = CreatePanel("LedgerTab", band, Hex("#976328"));
        SetAnchors(view, new Vector2(.83f, 0), Vector2.one, Vector2.one, -Vector2.one);
        var label = CreateText("ViewLabel", view, 13, RevivalPaper, TextAlignmentOptions.Center, true);
        label.text = L("ALL  >", "全店  >");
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

    private void RefreshRoomSummary()
    {
        System.Array.Clear(_counts, 0, _counts.Length);
        for (int i = 0; i < Sim.Rooms.Count; i++)
        {
            var room = Sim.Rooms.Peek(i);
            int bucket = Bucket(Sim, room);
            _counts[0]++;
            _counts[bucket]++;
            if (FirstRefit(room, bucket)) _counts[7]++;
        }
        _roomSummary[0].text = L("Ready ", "可入住 ") + _counts[1];
        _roomSummary[1].text = L("In use ", "在住 ") + _counts[2];
        _roomSummary[2].text = L("Refit ", "待翻新 ") + _counts[7];
        _roomSummary[3].text = L("Ruins ", "待复原 ") + _counts[5];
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
        if (_turnPage != null) LayoutTurn();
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
        HideKeyService();
        HideTurn();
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

    private void OpenHotelBoard()
    {
        if (!BeginLedger()) return;
        if (_hotelBoard == null) BuildHotelBoard();
        _hotelBoard.gameObject.SetActive(true);
        RefreshRoomSummary();
        RefreshEconomySnapshot();
        var e = _economySnapshot;
        int wages = Sim.Shifts.DailyWageCost(Sim.Staff, Sim.Clock.CurrentDay);
        int net = Mathf.RoundToInt(e.NetPerMinute * HotelEconomyPresentation.RealMinutesPerGameDay);
        int other = e.ExpectedDailyGross - e.ExpectedCommission - wages - net;
        _boardIncome.text = L("Est. sales  $", "预计营收  $") + e.ExpectedDailyGross.ToString("N0")
            + L("     ·     awaiting settlement  $", "     ·     其中在住待结  $") + Sim.UnsettledRoomRevenue.ToString("N0");
        _boardNet.text = L("Daily profit  ", "预计日利润  ") + (net < 0 ? "−$" : "+$") + Mathf.Abs(net).ToString("N0");
        _boardCosts.text = L("Wages $", "工资 $") + wages + L("    Fees $", "    佣金 $") + e.ExpectedCommission
            + L("    Upkeep, interest & losses $", "    维护、利息与损失 $") + other;
        _boardCaption.text = L("All rooms  /  ", "全店房态  /  ") + Sim.Rooms.Count
            + L("   ·   Refitted ", " 间    ·    已翻新 ") + Sim.Journey.State.renovated.Count;
        PaintBoard(0);
    }

    private void BuildHotelBoard()
    {
        _hotelBoard = CreateRect("HotelLedger", _ledgerPaper);
        Stretch(_hotelBoard, 0);
        var p = _hotelBoard;
        _boardCaption = LedgerLine(p, "BoardTitle", "", 21, RevivalInk, 16, 10, 380, 44);
        var net = CreatePanel("Net", p, Hex("#1E4D40"));
        LedgerBox(net, 12, 63, 438, 115);
        _boardNet = LedgerLine(net, "NetEstimate", "", 24, Hex("#FAD384"), 15, 5, 411, 35);
        _boardIncome = LedgerLine(net, "Income", "", 15, RevivalPaper, 15, 40, 411, 24);
        _boardCosts = LedgerLine(net, "Costs", "", 14, RevivalPaper, 15, 64, 411, 24);
        LedgerLine(net, "EstimateBasis", L("Operating forecast · excludes one-off spend and tips",
            "按当前房态和入住率估算，未计一次性投资与小费"), 12, Hex("#C1DBCE"), 15, 87, 411, 20, false);
        for (int i = 0; i < _filters.Length; i++)
        {
            int filter = i;
            CreateButton("BoardFilter" + i, p, out var rect, out var t, "", BoardInk(i), () => PaintBoard(filter));
            LedgerBox(rect, 13 + (i % 4) * 110, 188 + (i / 4) * 45, 105, 40);
            FitLine(t, 10, 14);
            _filters[i] = t;
        }
        _boardHint = LedgerLine(p, "BoardHint", "", 13, RevivalInk, 16, 277, 431, 29, false);
        for (int floor = 2; floor <= 3; floor++)
        {
            int y = 306 + (floor - 2) * 219;
            LedgerLine(p, "Floor" + floor, floor + "F  /  " + L("Guest rooms", "客房"), 13, Slate, 16, y, 270, 22);
            for (int i = 0; i < 50; i++)
            {
                int number = floor * 100 + i + 1;
                var key = CreateButton("BoardRoom" + number, p, out var rect, out var t, number.ToString(), Teal, () =>
                {
                    if (!_ledgerOpen || !Sim.Rooms.Contains(number)) return;
                    CloseLedger();
                    VisitLetterRoom(number);
                });
                LedgerBox(rect, 12 + (i % 10) * 44, y + 24 + (i / 10) * 38, 41, 35);
                Stretch(t.rectTransform, 1);
                FitLine(t, 11, 14);
                _keys[(floor - 2) * 50 + i] = key;
            }
        }
    }

    private void PaintBoard(int filter)
    {
        _boardFilter = filter;
        string[] captions = { L("All","全部"), L("Ready","可入住"), L("In use","在住"), L("Service","待整备"),
            L("Blocked","封房"), L("Ruins","待复原"), L("Works","施工中"), L("Refit","待翻新") };
        for (int i = 0; i < _filters.Length; i++)
        {
            _filters[i].text = (i == filter ? "• " : "") + captions[i] + " " + _counts[i];
            _filters[i].color = i == 5 ? RevivalInk : RevivalPaper;
        }
        int legacy = Mathf.Max(0, _counts[2] - Sim.ActiveStayCount);
        _boardHint.text = filter == 2 && legacy > 0
            ? L("No new bill for inherited stays · ", "其中接手前已入住、本晚不再计费的有 ") + legacy + L(" rooms", " 间")
            : filter == 7 ? L("Open stock never refitted · vacant rooms first",
            "待翻新含已开放、从未翻新的客房，优先选择空房")
            : filter == 5 ? L("Tap a room to send a crew or fund a restoration.", "点房号，可派人清废或投资复原。")
            : L("Filter by state above. Tap a room number to go straight there.", "点上方房态筛选，点房号直达整间客房。");
        for (int i = 0; i < _keys.Length; i++)
        {
            int number = (2 + i / 50) * 100 + i % 50 + 1;
            var button = _keys[i];
            bool exists = Sim.Rooms.Contains(number);
            button.gameObject.SetActive(exists);
            if (!exists) continue;
            var room = Sim.Rooms.At(number);
            int bucket = Bucket(Sim, room);
            bool selected = _boardFilter == 0 || bucket == filter || (filter == 7 && FirstRefit(room, bucket));
            button.interactable = selected;
            button.targetGraphic.color = selected ? BoardInk(bucket) : Hex("#E5DED0");
            button.GetComponentInChildren<TextMeshProUGUI>().color = !selected ? Hex("#C4BEAF")
                : bucket == 5 ? Hex("#685D4C") : RevivalPaper;
        }
    }
}
