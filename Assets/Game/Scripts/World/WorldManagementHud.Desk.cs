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
    private readonly Button[] _pageButtons = new Button[5];
    private readonly TextMeshProUGUI[] _pageLabels = new TextMeshProUGUI[5];
    private readonly RectTransform[] _pageLines = new RectTransform[5];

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
        // The action IDs stay stable when a floor or a feature is unavailable.
        int visible = Array.FindAll(names, n => n != null).Length;
        int column = 0;
        for (int i = 0; i < _pageButtons.Length; i++)
        {
            var b = _pageButtons[i];
            bool show = i < names.Length && names[i] != null;
            b.gameObject.SetActive(show);
            if (!show) continue;
            b.name = _tab == DeskTab.Staff ? "EmployeeAction" : "DeskPage" + i;
            SetAnchors((RectTransform)b.transform, new Vector2((float)column / visible,0),
                new Vector2((column+1f) / visible,1), Vector2.zero, Vector2.zero);
            column++;
            _pageLabels[i].text = names[i];
            _pageLabels[i].color = i == selected ? Teal : BookMuted;
            _pageLines[i].gameObject.SetActive(i == selected);
        }
    }

    private void ResetReview()
    {
        _reviewGroup = null;
        _letterOpen = false;
        _goalPage = GoalPage.Today;
        _reviewLoan = 0;
        _chartDay = _receiptPage = _cashBillPage = -1;
        _visitFromKey = _visitsOpen = _praiseOpen = false;
        _receiptRoom = 0;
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
                _windowRoom = _windowIndex = 0;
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
        if (_hotelPage == 1)
        {
            if (_chartDay >= 0) BuildTradingJournal(false);
            else if (_visitsOpen) BuildGuestNotes();
            else if (_praiseOpen) BuildPraiseBook();
            else if (_cashBillPage >= 0) BuildNightBills(false);
            else if (_receiptPage >= 0) BuildRoomReceiptBook();
            else BuildCashBook();
            return;
        }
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

    private void ForecastSummary(HotelEconomySnapshot e)
    {
        var f = e.Tonight;
        string summary = L("With current guests  ", "按现有住客估算  ") + BookSigned(e.NetOnCurrentBusiness);
        if (f.Remaining == 0) summary += L("\nNo further arrivals on the books.", "\n今晚已无待接订单。");
        else
        {
            summary += L("\nReady rooms  ", "\n可接待 ") + f.Ready + L("   ·   Still due  ", " 间   ·   待接 ") + f.Remaining + L("", " 单");
            if (f.CanServe > 0)
                summary += L("\nServe ", "\n预计再接 ") + f.CanServe + L(" more   ", " 单   ") + BookSigned(f.AdditionalNet)
                    + L(" after fees", "  已扣佣金");
            if (f.RelyOnTurnover > 0)
                summary += L("\nNeeds rooms in service  ", "\n其中 ") + f.RelyOnTurnover
                    + L("   ·   Based on work orders", " 单需要按时完成工单。");
            if (f.ShortOfRooms > 0)
                summary += L("\nRoom shortage  ", "\n还缺 ") + NumberOfRooms(f.ShortOfRooms)
                    + L("   ·   Not counted", "可售房，缺房订单未计入。");
            if (f.TooLate > 0)
                summary += L("\nAt current desk speed, excluded  ", "\n按前台速度来不及办完 ") + f.TooLate
                    + L("", " 单，暂未计入。");
        }
        AddSection(L("Estimated profit tonight", "今晚预计利润") + "   " + BookSigned(e.ExpectedDailyNet), summary);
        if (f.Remaining == 0) return;
        bool greet = Sim.HasPersonalCheckIn();
        AddActionButton(greet ? L("Welcome the next guest  ›", "亲自接待下一位  ›")
            : L("Arrivals & room readiness  ›", "查看到店与备房安排  ›"), () => {
                if (Sim.HasPersonalCheckIn()) OpenKeyService();
                else OpenReadiness();
            }, Teal, true, "ForecastService");
    }

    private void BuildCashBook()
    {
        int wages = Sim.Shifts.DailyWageCost(Sim.Staff, Sim.Clock.CurrentDay);
        var e = _economySnapshot;
        var f = e.Tonight;
        ForecastSummary(e);
        VisitLink();
        AddBillLinks();
        AddJournalLink(false);
        AddPraiseLink();
        var book = CreatePanel("DailyEstimate", _drawerContent, BookPaper);
        float y = 5;
        void Line(string name, int value, bool total = false)
        {
            BookLine(book,"Name", name, y, 30, 14, 112, 14, total ? BookInk : BookMuted, total);
            BookLine(book,"Amount", BookSigned(value), y, 30, 180, 14, total ? 17 : 15,
                value < 0 ? Hex("#A7432E") : Teal, true, true);
            y += 30;
        }
        if (f.PostedRooms > 0) Line(L("Posted room bills", "已结算房费"), f.PostedRooms);
        Line(L("In-house rates", "在住锁定房费"), f.Contract);
        if (f.GuestAdjustment != 0) Line(L("Guest satisfaction", "在住满意度调整"), f.GuestAdjustment);
        if (f.CanServe > 0) Line(L("Arrivals at listed rates", "待接房费原价"), f.PossibleRates);
        if (f.ArrivalAdjustment!=0)
            Line(L("Expected guest adjustment", "待接满意度预估调整"), f.ArrivalAdjustment);
        if (f.WalkInChange!=0)
            Line(L("Walk-in mix and rates", "散客选房与房费调整"), f.WalkInChange);
        int supper = Sim.Evening.supperDay == Sim.Clock.CurrentDay ? Sim.Evening.SupperSales : 0;
        if (supper > 0) Line(L("Supper served", "晚市收入"), supper);
        if (f.SupperOnOpenStays + f.PossibleSupper > 0)
            Line(L("Supper estimate", "预计晚市收入"), f.SupperOnOpenStays + f.PossibleSupper);
        if (Sim.EventSalesToday > 0) Line(L("Event tickets", "活动票款"), Sim.EventSalesToday);
        int other = Sim.MiscIncomeToday - Sim.EventSalesToday - supper;
        if (other > 0) Line(L("Other sales", "其他收入"), other);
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
        Line(L("Profit tonight","今晚预计利润"), e.ExpectedDailyNet, true);
        book.gameObject.AddComponent<LayoutElement>().preferredHeight = y + 6;
        AddInfoCard(L("How this adds up", "估算依据"),
            L("Room bills reflect guest satisfaction. Supper earns $8 per occupied room at 20:00.",
              "在住房费按当前满意度调整。20 点晚市按当时住客每间 $8。")
            + (f.SpecialRoom > 0 ? L("\nIncludes a possible window sale for ", "\n含预计推荐成交 ") + f.SpecialRoom
                + "   " + BookAmount(f.SpecialPrice)
                : "")
            + (f.EstimatedBills>0 ? L("\nBooked guests with a known room include quality and desk wait.",
                "\n已知房间的预订单按品质、预计等候调整。") : "")
            + (f.WalkIns>0 ? L("\nWalk-in rates depend on guest mix and available rooms.",
                "\n散客按预计客群、可选房型和满意度估算。") : "")
            + (f.CanServe>0 ? L("\nPersonal check-ins can change these estimates.",
                "\n按前台接待估算，亲自选房可能改变结果。") : "")
            + L("\nTips and one-off spending affect cash separately.",
                "\n小费和一次性支出单独计入现金。"), Teal, 148 + (f.CanServe>0 ? 44 : 0));
        if (Sim.Special.room != 0 || Sim.ProjectReceipts.Count > 0 && Sim.RemainingWalkIns > 0)
            BatchButton("WindowOffers", L("Today's room offer    ›", "今日推荐房    ›"), () => OpenWindowSpecials(), Teal);
        AddRoomReceiptsLink();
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
