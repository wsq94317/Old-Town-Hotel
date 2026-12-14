using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private int _hotelPage, _ratePage, _roomPage, _investmentPage, _roomListPage;
    private int _facilityQuote = -1;
    private bool _editingRoom;
    private TextMeshProUGUI _deskCash;
    private readonly Button[] _pageButtons = new Button[4];
    private readonly TextMeshProUGUI[] _pageLabels = new TextMeshProUGUI[4];
    private readonly RectTransform[] _pageLines = new RectTransform[4];

    private void BuildPageStrip()
    {
        var tabs = CreatePanel("DeskPages", _drawer, BookPaper);
        SetAnchors(tabs, Vector2.up, Vector2.one, new Vector2(0,-105), new Vector2(0,-56));
        BookDivider(tabs);
        for (int i = 0; i < _pageButtons.Length; i++)
        {
            int page = i;
            var button = CreateButton("DeskPage" + page, tabs, out var rect, out var label, "", Color.clear,
                () => ChangePage(page));
            button.GetComponent<Outline>().enabled = false;
            FitLine(label, 11, 15);
            Stretch(label.rectTransform, 3);
            _pageButtons[i] = button;
            _pageLabels[i] = label;
            var line = CreatePanel("Selected", rect, Teal);
            SetAnchors(line, Vector2.zero, Vector2.right, new Vector2(5,0), new Vector2(-5,4));
            line.GetComponent<Image>().raycastTarget = false;
            _pageLines[i] = line;
        }
    }

    private void SetPages(int selected, params string[] names)
    {
        for (int i = 0; i < _pageButtons.Length; i++)
        {
            var b = _pageButtons[i];
            b.gameObject.SetActive(i < names.Length);
            if (i >= names.Length) continue;
            b.name = _tab == DeskTab.Staff ? "EmployeeAction" : "DeskPage" + i;
            SetAnchors((RectTransform)b.transform, new Vector2((float)i / names.Length,0),
                new Vector2((i+1f) / names.Length,1), Vector2.zero, Vector2.zero);
            _pageLabels[i].text = names[i];
            _pageLabels[i].color = i == selected ? Teal : BookMuted;
            _pageLines[i].gameObject.SetActive(i == selected);
        }
    }

    private void ResetReview()
    {
        _letterOpen = false;
        _goalPage = GoalPage.Today;
        _reviewLoan = 0;
        _reviewRecovery = null;
        _reviewBatch = false;
        ResetFloorOrder();
        _facilityQuote = -1;
        _workReview = null;
        _drawerScrollReset = true;
    }

    private void ChangePage(int index)
    {
        ResetReview();
        switch (_tab)
        {
            case DeskTab.Overview:
                _hotelPage = index;
                break;
            case DeskTab.Pricing:
                _ratePage = index;
                break;
            case DeskTab.Staff:
                SwitchTeamView(index == 0 ? TeamView.Rota : index == 1 ? TeamView.Hiring : TeamView.People);
                break;
            case DeskTab.Rooms:
                _roomPage = index;
                if (index < 2)
                {
                    _roomFloor = index + 1;
                    _roomListPage = 0;
                }
                break;
            case DeskTab.Assets:
                _investmentPage = index;
                break;
        }
        ForceDrawerRefresh();
    }

    private void OpenFinancials()
    {
        if (Sim == null || _hudMode != WorldHudMode.Operations) return;
        _tab = DeskTab.Overview;
        ChangePage(1);
        SetDrawerOpen(true);
    }

    private void BuildOverviewDesk()
    {
        SetPages(_letterOpen ? -1 : _hotelPage, L("Goals","目标"), L("Money","收支"),
            L("Loans","贷款"), L("Manage","托管"));
        if (_letterOpen) { BuildLetterDesk(); return; }
        if (_hotelPage == 1) { BuildCashBook(); return; }
        if (_hotelPage == 2) { BuildFinanceActions(); return; }
        if (_hotelPage == 3)
        {
            BuildDelegationDesk();
            AddSection(L("Clock speed", "营业速度"),
                L("Changes time for guests and staff as well.", "客人和员工也会按此速度行动。"));
            AddSpeedButtons();
            AddActionButton(_skipTargetMinute >= 0 ? L("Fast-forwarding…", "正在快进…")
                : L("Skip to next phase", "跳到下一时段"), SkipToNextPhase, Ink, _skipTargetMinute < 0);
            var save = FindFirstObjectByType<SaveCoordinator>();
            if (save != null)
                AddActionButton(L("Save now", "立即保存进度"), () => {
                    save.SaveGame(); ShowToast(save.StatusText); ForceDrawerRefresh();
                }, Teal, true);
            return;
        }
        if (_goalPage == GoalPage.Route) { BuildChapterRoute(); return; }
        if (_goalPage == GoalPage.History) { BuildJourneyHistory(); return; }
        if (Sim.NeedsRecovery || _reviewBatch)
        {
            if (_goalPage != GoalPage.Journey) { BuildRecoveryOptions(); return; }
            RecoveryBack();
        }
        BuildJourneyDesk();
    }

    private void BuildCashBook()
    {
        int wages = Sim.Shifts.DailyWageCost(Sim.Staff, Sim.Clock.CurrentDay);
        var e = _economySnapshot;
        AddSection(L("Daily forecast", "预计日利润") + "   " + BookSigned(e.ExpectedDailyNet),
            L("At today's room mix and occupancy. Open stays use their locked rate.",
                "按当前房态和预计入住率估算，在住房按锁定价格计。"));
        var book = CreatePanel("DailyEstimate", _drawerContent, BookPaper);
        float y = 5;
        void Line(string name, int value, bool total = false)
        {
            BookLine(book,"Name", name, y, 30, 14, 112, 14, total ? BookInk : BookMuted, total);
            BookLine(book,"Amount", BookSigned(value), y, 30, 180, 14, total ? 17 : 15,
                value < 0 ? Hex("#A7432E") : Teal, true, true);
            y += 30;
        }
        Line(L("Room revenue", "预计客房收入"), e.ExpectedDailyGross - Sim.EventSalesToday - HotelEmpireProgress.IncomeForDay(Sim.Clock.CurrentDay));
        if (Sim.EventSalesToday > 0) Line(L("Event tickets", "活动票款"), Sim.EventSalesToday);
        int branches = HotelEmpireProgress.IncomeForDay(Sim.Clock.CurrentDay);
        if (branches > 0) Line(L("Other hotels, net", "分店净回款"), branches);
        Line(L("Commissions", "预计平台佣金"), -e.ExpectedCommission);
        Line(L("Wages", "排班工资"), -wages);
        Line(L("Interest", "贷款利息"), -ExpectedDailyInterest());
        if (Sim.FacilityDailyUpkeep != 0) Line(L("Facility upkeep","设施维护"), -Sim.FacilityDailyUpkeep);
        if (Sim.AlarmChargeToday > 0) Line(L("Alarm excess","火警自付额"), -Sim.AlarmChargeToday);
        if (Sim.EventFeeToday != 0) Line(L("Event cost","活动成本"), -Sim.EventFeeToday);
        var rule = CreatePanel("Rule", book, BookRule);
        SetAnchors(rule, Vector2.up, Vector2.one, new Vector2(14,-y-3), new Vector2(-14,-y-2));
        y += 6;
        Line(L("Expected daily profit","预计日利润"), e.ExpectedDailyNet, true);
        book.gameObject.AddComponent<LayoutElement>().preferredHeight = y + 6;
        AddInfoCard(L("Booked & settled today", "今日实际订单"),
            L("Settled rooms ", "已结算房费 ") + BookAmount(Sim.RoomIncomeToday)
            + L("  ·  other ", "  ·  其他 ") + BookAmount(Sim.MiscIncomeToday)
            + L("\nIn house ", "\n在住待结算 ") + BookAmount(Sim.UnsettledRoomRevenue)
            + L("  ·  fees ", "  ·  已扣佣金 ") + BookAmount(Sim.CommissionToday)
            + L("\nReceipts reach the safe at day close.", "\n退房才结算房费。打烊后，回款存入保险箱。"), Teal, 100);
        AddInfoCard(L("Reserves", "可动用资金"),
            L("Safe ", "保险箱 ") + BookAmount(Sim.Safebox.Balance) + " / " + BookAmount(Sim.Safebox.Capacity)
            + L("  ·  unpaid wages ", "  ·  待付工资 ") + BookAmount(Sim.Payroll.Owed)
            + L("\nCash after wages ", "\n现金预留工资后 ") + BookSigned(Sim.Cash - Sim.Payroll.Owed), Gold, 84);
        if (Sim.Safebox.Balance > 0)
            AddActionButton(L("Collect ", "收取回款  ") + BookSigned(Sim.Safebox.Balance), CollectSafebox, Teal, true);
        if (Sim.Overflow.Balance > 0)
            AddActionButton(OverflowText(), RecoverOverflowForReport, Teal, true);
    }

    // A plan is a tappable row, while information has no chevron. Keep title and
    // description together even when localized text wraps to several lines.
    private void DeskCopy(RectTransform rect, string title, string body, Color accent,
        bool plan, bool enabled, bool section = false)
    {
        int left = section ? 6 : 14, right = plan && enabled ? 34 : 12;
        if (!section)
        {
            var edge = CreatePanel("Stripe", rect, accent);
            SetAnchors(edge, Vector2.zero, Vector2.up, new Vector2(0,5), new Vector2(4,-5));
            edge.GetComponent<Image>().raycastTarget = false;
        }
        if (plan && enabled)
        {
            var arrow = Glyph(rect,"chevron",Teal,Vector2.right,Vector2.one);
            SetAnchors(arrow.rectTransform, new Vector2(1,.5f), new Vector2(1,.5f),
                new Vector2(-27,-10),new Vector2(-7,10));
        }
        var heading = BookLine(rect, "Title", title, section ? 1 : 5, 26, left, right,
            section ? 17 : 15.5f, enabled ? BookInk : BookMuted, true);
        float width = Mathf.Max(170, _safeRoot.rect.width - 46 - left - right);
        float top = section ? 28 : 32;
        if (heading.GetPreferredValues(title, Mathf.Infinity, 0).x > width * 1.3f)
        {
            heading.enableAutoSizing = false;
            heading.fontSize = 14;
            heading.textWrappingMode = TextWrappingModes.Normal;
            float size = Mathf.Ceil(heading.GetPreferredValues(title, width, 0).y) + 4;
            heading.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size);
            heading.rectTransform.anchoredPosition = new Vector2(heading.rectTransform.anchoredPosition.x, -5 - size / 2);
            top = size + 7;
        }
        var copy = CreateText(section ? "Subtitle" : plan ? "Detail" : "Body", rect, 14f,
            Hex("#514C3E"), TextAlignmentOptions.TopLeft, false);
        copy.textWrappingMode = TextWrappingModes.Normal;
        copy.text = body;
        SetAnchors(copy.rectTransform, Vector2.zero, Vector2.one, new Vector2(left,7), new Vector2(-right,-top));
        float height = top + Mathf.Ceil(copy.GetPreferredValues(body, width, 0).y) + 11;
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = Mathf.Max(section ? 50 : 61, height);
        if (section) BookDivider(rect,6,6);
    }
}
