using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Morning review separates operating results from cash that the owner can move today.</summary>
public sealed partial class WorldManagementHud
{
    private enum MorningPage { Payments, Statement, Review }
    private MorningPage _morningPage;
    private readonly Image[] _morningUnderline = new Image[3];
    private readonly TextMeshProUGUI[] _morningTabs = new TextMeshProUGUI[3];
    private TextMeshProUGUI _reportCash, _reportProfit, _reportTips, _reportStatus, _reportReceipt;
    private ScrollRect _reportScroll;
    private bool _reportSettings, _reportResetScroll, _serviceDetails, _reviewRecheck;
    private static readonly Color BookInk = Hex("#173E35"), BookMuted = Hex("#645D4F");
    private static readonly Color BookRule = Hex("#DAC9A6"), BookPaper = Hex("#FFF7E5");

    private static string BookAmount(int amount) => "$" + amount.ToString("N0");
    private static string BookSigned(int amount) => (amount > 0 ? "+" : amount < 0 ? "−" : "") + BookAmount(Mathf.Abs(amount));

    // Offsets measure down from the top, with text spanning the available width.
    private static TextMeshProUGUI BookLine(Transform parent, string id, string value, float y,
        float height, float left, float right, float size, Color ink, bool bold = false, bool alignRight = false)
    {
        var label = CreateText(id, parent, size, ink, alignRight ? TextAlignmentOptions.MidlineRight
            : TextAlignmentOptions.MidlineLeft, bold);
        label.color = ink;
        label.text = value;
        FitLine(label, Mathf.Max(11, size * .73f), size);
        SetAnchors(label.rectTransform, Vector2.up, Vector2.one,
            new Vector2(left, -y - height), new Vector2(-right, -y));
        return label;
    }

    private static void BookDivider(Transform parent, float left = 0, float right = 0)
    {
        var rule = CreatePanel("Rule", parent, BookRule);
        rule.GetComponent<Image>().raycastTarget = false;
        SetAnchors(rule, Vector2.zero, Vector2.right, new Vector2(left, 0), new Vector2(-right, 1));
    }

    private void BuildMorningReport()
    {
        _morningBackdrop = CreatePanel("MorningReportBackdrop", _canvas.transform, BookPaper);
        Stretch(_morningBackdrop);
        _morningBackdrop.GetComponent<Image>().sprite = null;
        _morningBackdrop.SetAsFirstSibling();
        _morningBackdrop.gameObject.SetActive(false);

        _morningReport = CreatePanel("MorningReport", _safeRoot, BookPaper);
        Stretch(_morningReport);
        var cover = CreatePanel("DaySummary", _morningReport, BookInk);
        SetAnchors(cover, Vector2.up, Vector2.one, new Vector2(12, -166), new Vector2(-12, -10));
        _morningTitle = BookLine(cover, "Title", "", 8, 35, 18, 188, 21, BookPaper, true);
        _morningSubtitle = BookLine(cover, "Day", "", 9, 32, 186, 18, 14, Hex("#F3CE85"), true, true);
        var heading = BookLine(cover, "NetTitle", L("Operating profit", "昨日营业利润"), 49, 22, 18, 0, 14, Hex("#D0E6D5"));
        heading.rectTransform.anchorMax = new Vector2(.5f,1);
        heading = BookLine(cover, "CashTitle", L("Cash now", "手头现金"), 49, 22, 0, 18, 14, Hex("#D0E6D5"), false, true);
        heading.rectTransform.anchorMin = new Vector2(.5f,1);
        _reportProfit = BookLine(cover, "Profit", "", 68, 48, 16, 0, 34, BookPaper, true);
        _reportProfit.rectTransform.anchorMax = new Vector2(.52f,1);
        _reportCash = BookLine(cover, "Cash", "", 68, 48, 2, 18, 28, BookPaper, true, true);
        _reportCash.rectTransform.anchorMin = new Vector2(.52f,1);
        _reportTips = BookLine(cover, "Tips", "", 118, 27, 18, 18, 13.5f, Hex("#F4D698"));

        var tabs = CreateRect("ReportNavigation", _morningReport);
        SetAnchors(tabs, Vector2.up, Vector2.one, new Vector2(16,-224),new Vector2(-16,-174));
        BookDivider(tabs);
        for (int i = 0; i < 3; i++)
        {
            var page = (MorningPage)i;
            var tab = CreateButton("Report" + page, tabs, out var rect, out var text, "", Color.clear,
                () => ShowMorningPage(page));
            tab.GetComponent<Outline>().enabled = false;
            SetAnchors(rect, new Vector2(i / 3f,0), new Vector2((i + 1) / 3f,1), Vector2.zero, Vector2.zero);
            FitLine(text, 12, 16);
            _morningTabs[i] = text;
            var line = CreatePanel("Selected", rect, Teal);
            SetAnchors(line, Vector2.zero, Vector2.right, new Vector2(5,0), new Vector2(-5,4));
            _morningUnderline[i] = line.GetComponent<Image>();
            _morningUnderline[i].raycastTarget = false;
        }

        var viewport = CreatePanel("Viewport", _morningReport, Color.clear);
        SetAnchors(viewport, Vector2.zero, Vector2.one, new Vector2(18,143),new Vector2(-18,-231));
        viewport.gameObject.AddComponent<RectMask2D>();
        _morningContent = CreateRect("Content", viewport);
        _morningContent.anchorMin = Vector2.up;
        _morningContent.anchorMax = Vector2.one;
        _morningContent.pivot = new Vector2(.5f, 1f);
        _morningContent.anchoredPosition = _morningContent.sizeDelta = Vector2.zero;
        var layout = _morningContent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(1, 1, 3, 14);
        layout.spacing = 6;
        layout.childControlHeight = layout.childControlWidth = layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = _morningContent.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _reportScroll = viewport.gameObject.AddComponent<ScrollRect>();
        _reportScroll.viewport = viewport;
        _reportScroll.content = _morningContent;
        _reportScroll.horizontal = false;
        _reportScroll.vertical = true;
        _reportScroll.movementType = ScrollRect.MovementType.Clamped;
        _reportScroll.scrollSensitivity = 32;

        _reportReceipt = CreateText("ReportReceipt", _morningReport, 14, Teal, TextAlignmentOptions.Center, true);
        SetAnchors(_reportReceipt.rectTransform, Vector2.zero, Vector2.right,
            new Vector2(17,103), new Vector2(-17,141));
        FitLine(_reportReceipt, 11, 15);
        var footer = CreateRect("ReportFooter", _morningReport);
        SetAnchors(footer, Vector2.zero, Vector2.right, new Vector2(18,14), new Vector2(-18,102));
        _reportStatus = BookLine(footer, "Hint", "", 0, 27, 0, 0, 14, BookMuted);
        _reportStatus.alignment = TextAlignmentOptions.Center;
        _openDoorsButton = CreateButton("OpenDoors", footer, out var openRect, out _openDoorsLabel,
            "", Teal, OpenNextDay);
        SetAnchors(openRect, Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0,54));
        FitLine(_openDoorsLabel, 13, 18);
        _openDoorsLabel.color = BookPaper;
        _morningReport.gameObject.SetActive(false);
    }

    private void ShowMorningPage(MorningPage page)
    {
        _morningPage = page;
        _reportReceipt.text = "";
        _reportResetScroll = true;
        _reportSettings = false;
        _reviewRecheck = false;
        _serviceDetails = false;
        _morningStateKey = "";
        _refreshTimer = 0;
    }

    private RectTransform ReportRow(string name, float height)
    {
        var row = CreateRect(name, _morningContent);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        return row;
    }

    private void RefreshMorningReport()
    {
        if (Sim == null) return;
        var economy = FindFirstObjectByType<EconomySystem>();
        int loan = economy?.Loan?.Balance ?? 0;
        var claims = Sim.PendingRefunds;
        var key = string.Join("|", Sim.Clock.CurrentDay, Sim.Cash, Sim.Safebox.Balance, Sim.Overflow.Balance,
            Sim.Safebox.Level, Sim.Payroll.Owed, Sim.Payroll.Cycle, claims.Count,
            claims.Count == 0 ? 0 : claims[0].requestId, loan, Sim.Credit.PaidToday, _morningPage, _reportSettings,
            _serviceDetails, Sim.Postcard.collected, _reviewRecheck, Sim.Materials.Stock, Sim.Inspection.rechecked);
        if (_morningStateKey == key) return;
        _morningStateKey = key;
        float offset = _morningContent.anchoredPosition.y;
        _reportScroll.StopMovement();
        for (int i = _morningContent.childCount - 1; i >= 0; i--)
        {
            var old = _morningContent.GetChild(i).gameObject;
            old.SetActive(false);
            Destroy(old);
        }
        int day = Mathf.Max(1, Sim.Clock.CurrentDay - 1);
        var bridge = HotelSimSceneBridge.Instance;
        int interest = bridge != null ? bridge.LastInterestAccrued : 0;
        int upkeep = bridge != null ? bridge.LastFacilityUpkeep : 0;
        int fee = Sim.HouseEvent.day == day ? Sim.HouseEvent.fee : 0;
        var shift = Sim.PersonalDesk;
        int tips = shift.day == day ? shift.tips : 0;
        int net = Sim.LastSettlement.NetProfit - Sim.WagesAccruedToday - interest;
        _morningTitle.text = L("Daily ledger", "昨日账本");
        _morningSubtitle.text = L("DAY ", "第 ") + day + L("  /  Closed", " 天   ·   已结算");
        _reportCash.text = BookAmount(Sim.Cash);
        _reportProfit.text = BookSigned(net);
        _reportProfit.color = net < 0 ? Hex("#FFB295") : Hex("#FFDD93");
        _reportTips.text = tips > 0
            ? L("Tips already in cash  ", "小费已到账  ") + BookSigned(tips) + L("   ·   Excluded from profit", "    ·    单独计入现金")
            : L("Profit includes wages and interest.", "利润已扣除应计工资和利息。");

        _morningTabs[0].text = L("Payments", "收付款");
        _morningTabs[1].text = L("Statement", "利润明细");
        bool recheck = RecheckAffordable;
        _morningTabs[2].text = recheck ? L("Reinspect  •", "验收 · 可补救")
            : Sim.Inspection.MissedOvernight && Sim.Inspection.day == day ? L("Setback  •", "验收 · 未通过")
            : Sim.CanClaimChapter ? L("Claim safe  •","验收 · 领扩容")
            : ReportRewardsAvailable() ? L("Rewards  •", "回顾 · 有奖励")
            : Sim.Journey.State.firstSignatureDay == day ? L("First stay  •", "回顾 · 首住达成") : L("Review", "经营回顾");
        for (int i = 0; i < 3; i++)
        {
            bool on = (int)_morningPage == i;
            _morningUnderline[i].enabled = on;
            _morningTabs[i].color = on ? Teal : BookMuted;
            _morningTabs[i].fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
        }
        if (_morningPage == MorningPage.Payments) BuildMorningPayments(loan);
        else if (_morningPage == MorningPage.Statement) BuildMorningStatement(day, net, interest, upkeep, fee);
        else BuildMorningReview(day);

        bool blocked = claims.Count > 0;
        _openDoorsButton.interactable = !blocked || _morningPage != MorningPage.Payments;
        _openDoorsButton.targetGraphic.color = blocked ? Coral : Teal;
        _openDoorsLabel.text = blocked
            ? L("Review claims  ", "先处理退款  ") + claims.Count + L("", " 笔")
            : L("Open hotel    /    Day ", "开门营业    ·    第 ") + Sim.Clock.CurrentDay + L("", " 天");
        if (recheck && !blocked)
            _openDoorsLabel.text = L("Open Day ", "开门营业 · 第 ") + Sim.Clock.CurrentDay + L("  /  Skip recheck", " 天 · 放弃复验");
        _reportStatus.color = blocked || recheck ? Coral : BookMuted;
        _reportStatus.text = blocked ? L("Every claim needs a decision before opening.", "开门前，需逐笔决定是否退款。")
            : recheck ? (_morningPage == MorningPage.Review
                ? L("Optional. Opening ends this offer.", "可以暂不抢修，开门后复验机会失效。")
                : L("Tap the reinspection tab before opening.", "夜间故障影响了升级，开门前点「验收」查看。"))
            : Sim.Payroll.Owed > 0 && Sim.PayrollWasDueToday
                ? L("You may open, but unpaid wages hurt morale.", "可以开门，今天拖欠工资会影响士气。")
                : Sim.Safebox.Balance > 0 ? L("Uncollected receipts stay in the safe.", "开门后，未收的回款仍留在保险箱。")
                : loan > 0 && !Sim.Credit.PaidToday ? L("You can open now. Repaying protects credit.", "可以开门，按时还款可维护信用。")
                : L("Ready to welcome today's guests.", "准备就绪，可以迎接今天的客人了。");

        Canvas.ForceUpdateCanvases();
        float range = Mathf.Max(0, _morningContent.rect.height - _reportScroll.viewport.rect.height);
        _morningContent.anchoredPosition = Vector2.up * (_reportResetScroll ? 0 : Mathf.Clamp(offset, 0, range));
        _reportResetScroll = false;
    }

    private bool ReportRewardsAvailable()
    {
        if (Sim.CanClaimChapter || Sim.Postcard.settled && !Sim.Postcard.collected) return true;
        foreach (var c in RoomDesignCommissions.All)
            if (!Sim.DesignCommissionClaimed(c.id) && Sim.EligibleDesignRoom(c.id) != 0) return true;
        return false;
    }

    private void PaymentLine(string id, string title, string detail, string sum, string verb,
        Action action, bool enabled, bool credit = false)
    {
        var row = ReportRow(id, 84);
        BookDivider(row);
        var heading = BookLine(row, "Account", title, 9, 31, 3, 2, 17, BookInk, true);
        heading.rectTransform.anchorMax = new Vector2(.45f,1);
        var amount = BookLine(row, "Amount", sum, 9, 31, 2, 133, 18, credit ? Teal : BookInk, true, true);
        amount.rectTransform.anchorMin = new Vector2(.45f,1);
        BookLine(row, "Detail", detail, 41, 30, 3, 128, 13.5f, BookMuted);
        if (action == null)
        {
            BookLine(row, "Status", verb, 17, 46, 0, 12, 15, Teal, true, true);
            return;
        }
        var button = CreateButton(id + "Action", row, out var rect, out var text,
            verb, credit ? Teal : Hex("#EAE0C8"), () => {
                if (!enabled || Sim == null || _hudMode != WorldHudMode.MorningReport) return;
                action();
                FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
                ForceAllRefresh();
            });
        button.interactable = enabled;
        SetAnchors(rect, Vector2.one, Vector2.one, new Vector2(-116,-64), new Vector2(-2,-16));
        FitLine(text, 12, 15);
        text.color = credit ? BookPaper : BookInk;
    }

    private void BuildMorningPayments(int loan)
    {
        int safe = Sim.Safebox.Balance;
        int available = Sim.Cash + safe;
        int owed = Sim.Payroll.Owed;
        bool weekly = Sim.Payroll.Cycle == PayrollCycle.Weekly;
        bool due = Sim.PayrollWasDueToday;
        bool repaid = Sim.Credit.PaidToday;
        int suggested = DebtPolicy.ScheduledRepaymentFor(loan, Sim.LastSettlement.netToSafebox, available, 150);
        int pay = Mathf.Min(suggested, available);
        if (Sim.PendingRefunds.Count > 0) BuildMorningClaim();
        PaymentLine("Safe", L("Receipts", "保险箱回款"),
            safe > 0 ? L("Transfers to spendable cash", "收取后转入手头现金") : L("Nothing left to collect", "没有待收款项"),
            BookSigned(safe), safe > 0 ? L("Collect", "收取回款") : L("Empty", "已收妥"),
            safe > 0 ? CollectSafebox : (Action)null, true, true);
        if (Sim.Overflow.Balance > 0)
            PaymentLine("Overflow", L("Overflow", "溢出款"), L("Only 65% is recoverable", "只可追回溢出金额的 65%"),
                BookSigned(Mathf.FloorToInt(Sim.Overflow.Balance * OverflowLedger.RecoveryRate)),
                L("Recover", "追回款项"), RecoverOverflowForReport, true, true);

        string cycle = weekly ? L("Weekly", "周薪") : L("Daily", "日薪");
        string wagesNote = owed <= 0 ? cycle + L("  ·  No wages due", "    ·    暂无待付工资")
            : available < owed ? L("Can pay ", "当前能付 ") + BookAmount(available) + L("  ·  Includes safe", "，含保险箱")
            : due ? cycle + L("  ·  Due today", "    ·    今天发薪")
            : cycle + L("  ·  Due in ", "    ·    距发薪还有 ") + Sim.Payroll.DaysUntilPayday(Sim.PayrollDay) + L(" days", " 天");
        PaymentLine("Payroll", L("Wages owed", "待付工资"), wagesNote, BookSigned(-owed),
            owed <= 0 ? L("Settled", "已结清") : available <= 0 ? L("No funds", "资金不足")
            : available < owed ? L("Pay part", "部分支付") : due ? L("Pay wages", "支付工资") : L("Pay early", "提前发薪"),
            owed > 0 ? PayWagesForReport : (Action)null, available > 0);

        bool canPay = !repaid && loan > 0;
        PaymentLine("Bank", L("Bank loan", "银行贷款"),
            loan > 0 ? L("Owe ", "尚欠 ") + BookAmount(loan) + L("   ·   Credit ", "   ·   信用 ") + Sim.Credit.Score
                : L("No outstanding loan", "没有待还贷款"),
            canPay && pay > 0 ? BookSigned(-pay) : "", loan == 0 ? L("Settled", "已还清")
                : repaid ? L("Paid today", "本期已还") : pay > 0 ? L("Repay now", "偿还本期") : L("No funds", "暂无可还"),
            canPay ? () => PayBank(pay) : (Action)null, pay > 0);

        if (safe + owed + pay > 0 && Sim.PendingRefunds.Count == 0)
        {
            int projected = available - owed - (canPay ? pay : 0);
            var after = ReportRow("PaymentProjection", 46);
            var what = projected < 0 ? L("Shortfall if all three are settled", "办完以上各项还缺")
                : L("Cash after the above payments", "办完以上收付款后预计可用");
            BookLine(after, "Projection", what, 3, 39, 3, 139, 14, BookMuted);
            BookLine(after, "Value", BookAmount(Mathf.Abs(projected)), 3, 39, 0, 5, 18,
                projected < 0 ? Coral : BookInk, true, true);
        }
        var settings = ReportRow("PayOptions", 48);
        CreateButton("PaySchedule", settings, out var box, out var label,
            L("Pay schedule", "发薪设置") + (_reportSettings ? L("   −  Hide", "    −   收起") : "    +"),
            Color.clear, () => { _reportSettings = !_reportSettings; ForceAllRefresh(); });
        SetAnchors(box, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        box.GetComponent<Outline>().enabled = false;
        label.color = Teal;
        FitLine(label, 12, 14);
        if (_reportSettings)
        {
            AddMorningInfo(L("Payment terms", "发薪规则"), L("Wages and bank payments draw on cash, then the safe. Clear wages before changing the schedule.",
                "发工资和还款优先使用现金，不足时从保险箱补。结清工资后才能切换发薪方式。"), Gold, 90);
            AddMorningAction(weekly ? L("Switch to daily", "改为每日发薪") : L("Switch to weekly", "改为每周发薪"),
                TogglePayrollCycleForReport, Teal, owed == 0);
        }
    }

    private void BuildMorningClaim()
    {
        var r = Sim.PendingRefunds[0];
        int id = r.requestId;
        AddMorningInfo(L("Claim  ·  Room ", "退款申请    ·    ") + r.roomNumber + L("    ", " 房    ") + BookAmount(r.amount)
            + L("   /   Pending ", "    ·    待处理 ") + Sim.PendingRefunds.Count, GameText.T(r.line), Coral, 82);
        var row = ReportRow("RefundOptions", 48);
        bool affordable = Sim.Cash >= r.amount;
        var approve = CreateButton("ApproveRefund", row, out var yes, out var yesText,
            affordable ? L("Refund ", "同意退款  ") + BookSigned(-r.amount) : L("Need more cash", "手头现金不足"),
            Teal, () => ResolveMorningRefund(id, true));
        SetAnchors(yes, Vector2.zero, new Vector2(.5f,1), Vector2.zero, new Vector2(-4,0));
        FitLine(yesText, 11, 14);
        approve.interactable = affordable;
        CreateButton("DeclineRefund", row, out var no, out var noText, L("Refuse  ·  Lose rating", "拒绝    ·    评分下降"),
            Hex("#F2D6C4"), () => ResolveMorningRefund(id, false));
        SetAnchors(no, new Vector2(.5f,0), Vector2.one, new Vector2(4,0), Vector2.zero);
        noText.color = Coral;
        FitLine(noText, 11, 14);
    }

    private void StatementLine(string key, string title, int amount, bool total = false)
    {
        var row = ReportRow(key, total ? 49 : 37);
        var left = BookLine(row,"Account",title,0,total ? 44 : 35,4,4,total ? 18 : 15,BookInk,total);
        left.rectTransform.anchorMax = new Vector2(.66f,1);
        var right = BookLine(row,"Value",BookSigned(amount),0,total ? 44 : 35,0,4,total ? 20 : 16,
            amount < 0 ? Coral : amount > 0 ? Teal : BookMuted, true, true);
        right.rectTransform.anchorMin = new Vector2(.66f,1);
        BookDivider(row);
    }

    private void BuildMorningStatement(int day, int net, int interest, int upkeep, int fee)
    {
        int tickets = Sim.HouseEvent.day == day ? Sim.HouseEvent.Gross : 0;
        StatementLine("Revenue", L("Total sales", "全部营收"), Sim.GrossIncomeToday);
        if (tickets > 0)
        {
            var row = ReportRow("IncludedTickets",24);
            BookLine(row,"Part", L("Includes event tickets  ", "其中活动票款  ") + BookAmount(tickets),0,22,15,2,13,BookMuted);
        }
        StatementLine("ChannelFees", L("Channel fees", "平台佣金"), -Sim.CommissionToday);
        if (upkeep > 0) StatementLine("Upkeep", L("Facility upkeep", "设施维护"), -upkeep);
        if (fee > 0) StatementLine("EventFee", L("Event cost", "活动成本"), -fee);
        if (Sim.Alarm.day == day && Sim.Alarm.room > 0)
            StatementLine("AlarmCharge",Sim.Alarm.room + L("   Alarm excess", " 房    火警自付额"),-Sim.Alarm.HotelShare);
        StatementLine("Wages", L("Accrued wages", "应计工资"), -Sim.WagesAccruedToday);
        StatementLine("Interest", L("Interest added to debt", "计入贷款的利息"), -interest);
        var last = Sim.LastSettlement;
        if (last.unpaidAmount > 0)
            StatementLine("Unfunded", L("Shortfall not deducted", "未扣除的资金缺口"), last.unpaidAmount);
        StatementLine("Profit", L("Operating profit", "营业利润"), net, true);
        string flow = L("Deposited yesterday  ", "昨日存入保险箱  ") + BookAmount(last.netToSafebox);
        if (last.overflowed > 0) flow += L("   ·   Overflow ", "   ·   溢出 ") + BookAmount(last.overflowed);
        if (last.cashPaidFromReserve > 0) flow += L("   ·   From cash ", "   ·   现金垫付 ") + BookAmount(last.cashPaidFromReserve);
        var proof = ReportRow("Reconciliation", 111);
        BookLine(proof, "Destination", flow, 5, 29, 5, 5, 15, BookInk, true);
        string formula = L("Net receipts ", last.NetProfit < 0 ? "当日净额 " : "回款 ")
            + (last.NetProfit < 0 ? BookSigned(last.NetProfit) : BookAmount(last.NetProfit))
            + L(" − wages ", " − 工资 ") + BookAmount(Sim.WagesAccruedToday)
            + L(" − interest ", " − 利息 ") + BookAmount(interest) + " = " + BookSigned(net);
        BookLine(proof, "Formula", formula, 35, 35, 5, 5, 16, net >= 0 ? Teal : Coral, true);
        BookLine(proof, "Note", L("Interest adds to debt. Paying principal does not affect profit.",
            "工资另付，利息计入贷款，还本金不再扣减利润。"), 74, 30, 5, 5, 14, BookMuted);
    }

    private void BuildMorningReview(int day)
    {
        AddChapterMorning();
        var j = Sim.Journey.State;
        if (j.firstSignatureDay > 0 && j.firstSignatureDay == day)
        {
            string factor = j.firstSignatureSatisfaction > 0
                ? L(" × satisfaction ", " × 满意度 ") + (100*j.firstSignatureSatisfaction).ToString("0.0") + "%"
                : L("   ·   Adjustment ", "   ·   满意度调整 ") + BookSigned(j.firstSignaturePaid-j.firstSignatureRate);
            AddMorningInfo(j.firstSignatureStay + L("   ·   First signature night", " 房   ·   特色房首住达成")
                + "   ·   " + j.firstSignatureScore + L(" pts", " 分"),
                L("Locked $", "锁价 $") + j.firstSignatureRate + factor + L("   →   $", "   →   实收 $") + j.firstSignaturePaid
                + L("\nIncluded in sales. Commissions are separate.", "\n已计入昨日房费，委托奖励单独到账。"), Teal, 92f);
        }
        AddMorningLetter();
        var ticket = Sim.Alarm;
        if (ticket.day == day && ticket.room > 0)
            AddMorningInfo(ticket.room + L("   ·   ", " 房   ·   ") + CaseResult(ticket),
                L("Notice ", "火警罚单 ") + BookAmount(HotelAlarmCase.Notice) + L("    Guest ", "    住客承担 ") + BookAmount(ticket.Recovered)
                + "\n" + L("Insurer ", "保险承担 ") + BookAmount(ticket.Insurer) + L("    Hotel ", "    酒店自付 ")
                + BookAmount(ticket.HotelShare),ticket.HotelShare == 0 ? Teal : Coral,88);
        var metrics = ReportRow("ServiceMetrics",78);
        var values = new[] { Sim.ArrivalsCheckedInToday.ToString(), Sim.ArrivalsTurnedAwayToday.ToString(),
            Sim.Reputation.Stars.ToString("0.00") + "★" };
        var labels = new[] { L("Arrivals","办理入住"), L("Lost guests","流失客人"), L("Rating","酒店评分") };
        for (int i = 0; i < 3; i++)
        {
            var col = CreateRect("Statistic" + i, metrics);
            SetAnchors(col, new Vector2(i/3f,0),new Vector2((i+1)/3f,1),Vector2.zero,Vector2.zero);
            BookLine(col,"Value",values[i],4,37,0,0,22,BookInk,true).alignment = TextAlignmentOptions.Center;
            BookLine(col,"Metric",labels[i],42,27,0,0,14,BookMuted).alignment = TextAlignmentOptions.Center;
        }
        BookDivider(metrics);
        AddMorningFrontDesk();
        AddEventMorning(day);
        var detail = ReportRow("ServiceBreakdown", 48);
        CreateButton("ShowServiceDetails", detail, out var rect, out var label,
            _serviceDetails ? L("Hide details    −", "收起服务明细    −") : L("Reviews, tips & wait times    +", "评价、接待与等候明细    +"),
            Color.clear, () => { _serviceDetails = !_serviceDetails; ForceAllRefresh(); });
        SetAnchors(rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        rect.GetComponent<Outline>().enabled = false;
        label.color = Teal;
        FitLine(label, 12, 15);
        if (!_serviceDetails) return;
        AddMorningDiagnosis();
        AddKeyMorning(day);
        float average = Sim.TotalCheckInWaitToday / (float)Mathf.Max(1, Sim.ArrivalsCheckedInToday);
        AddMorningInfo(L("Front desk wait", "到店等候"), L("Average ", "平均 ") + average.ToString("0.0")
            + L(" min   ·   Peak ", " 分钟    ·    最久 ") + Sim.PeakCheckInWaitToday + L(" min"," 分钟"), Teal, 68);
        AddMorningDelegation();
    }
}
