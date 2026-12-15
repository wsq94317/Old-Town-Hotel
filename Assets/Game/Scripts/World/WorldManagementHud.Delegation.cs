using UnityEngine;

public sealed partial class WorldManagementHud
{
    private static string MorningMoves(MorningReceipt slip)
    {
        return L("To cash ", "收进现金 ") + BookAmount(slip.collected)
            + L("   ·   Wages ", "   ·   发薪 ") + BookAmount(slip.wagesPaid)
            + L("   ·   Loan ", "   ·   还贷 ") + BookAmount(slip.loanPaid);
    }

    private static string DelegationTitle(DelegationReport report)
    {
        string kind = report.startDay <= 0 ? L("Last report   ·   Time unknown", "上次托管   ·   时段未记录")
            : report.requestedByPlayer ? L("Manager", "委托经理") : L("Away", "离线托管");
        if (report.startDay <= 0) return kind;
        int end = report.stoppedAtClose ? report.endDay - 1 : report.endDay;
        return kind + "   ·   " + JournalDate(report.startDay) + " " + OrderHour(report.startMinute) + " – "
            + (end != report.startDay ? JournalDate(end) + " " : "")
            + OrderHour(report.stoppedAtClose ? SimClock.DayEndMinute : report.endMinute);
    }

    private string DelegationText(DelegationReport report)
    {
        string income = L("Manager check-ins ", "托管接待 ") + report.guests
            + L("   ·   Days closed ", "   ·   日结 ") + report.daysClosed;
        if (report.daysClosed > 0)
            income += L("\nFull days' receipts ", "\n含亲自接待的整日回款 ") + BookAmount(report.receipts);
        string paid = L("Manager paid wages ", "经理已发薪 ") + BookAmount(report.wagesPaid)
            + (report.startDay > 0 ? L("   ·   Loan ", "   ·   已还贷 ") + BookAmount(report.loanPaid) : "");
        if (report.stoppedAtClose && report.wagesPaid == 0 && report.loanPaid == 0)
            paid = L("Wages and loan left for the morning.", "发薪和还贷留到晨间账本处理。");
        string handover = L("At handover   ·   Safe ", "交接时   ·   保险箱 ") + BookAmount(report.safeAfter)
            + L("\nDebt from start to handover ", "\n托管前到交接时的债务 ") + BookAmount(report.debtBefore)
            + " → " + BookAmount(report.debtAfter);
        if (report.overflowAfter != 0 || report.brokenRooms != 0)
            handover += L("\nOverflow ", "\n溢出 ") + BookAmount(report.overflowAfter)
                + L("   ·   Blocked ", "   ·   封房 ") + report.brokenRooms;
        return income + "\n" + paid + "\n" + handover;
    }

    private void AddHandoverBalances(DelegationReport report)
    {
        var slip = Sim.Journal.MorningFor(report.LastClosedDay);
        if (slip.HasActivity)
            AddInfoCard(L("Next morning   ·   ", "次晨收付款   ·   ") + JournalDate(report.endDay),
                MorningMoves(slip) + (slip.fromSafe > 0 ? "\n" + SafePaymentNote(slip) : ""), Teal, 78f);
        var bank = FindFirstObjectByType<EconomySystem>();
        string current = L("Safe ", "保险箱 ") + BookAmount(Sim.Safebox.Balance)
            + L("   ·   Unpaid wages ", "   ·   待付工资 ") + BookAmount(Sim.Payroll.Owed)
            + (bank?.Loan == null ? "" : L("   ·   Debt ", "   ·   债务 ") + BookAmount(bank.Loan.Balance));
        AddInfoCard(L("Now   ·   ", "当前余额   ·   ") + JournalDate(Sim.Clock.CurrentDay), current, Teal, 80f);
    }

    private static string SafePaymentNote(MorningReceipt slip) =>
        L("Paid directly from the safe ", "其中直接从保险箱支付 ") + BookAmount(slip.fromSafe);

    private int _guestPauseDay;

    private bool ManagementOpen(int day)
    {
        var bridge = HotelSimSceneBridge.Instance;
        return _drawerOpen && _hudMode == WorldHudMode.Operations && _tab == DeskTab.Overview
            && bridge != null && !bridge.IsSuspended && !bridge.AwaitingMorningReport
            && Sim != null && day == Sim.Clock.CurrentDay && !Sim.Clock.DayEndReached;
    }

    private bool AtGuestPause => _guestPauseDay == Sim.Clock.CurrentDay && _speed == 0
        && _skipTargetMinute < 0 && Sim.Clock.CurrentMinute >= DelegationPolicy.VisitMinute;

    private void PauseForRequests(int day)
    {
        if (!ManagementOpen(day) || _hotelPage != 3 || !Sim.CanVisit) return;
        bool advance = Sim.Clock.CurrentMinute < DelegationPolicy.VisitMinute;
        if (advance && !HotelSimSceneBridge.Instance.TryDelegateToEvening()) return;
        _skipTargetMinute = -1;
        SetSpeed(0);
        _guestPauseDay = day;
        RefreshEconomySnapshot();
        ForceAllRefresh();
        OpenGuestNotes();
        if (advance) FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
    }

    private void DelegateToClose(int day, bool afterNotes)
    {
        if (!ManagementOpen(day) || (afterNotes ? !_visitsOpen || !AtGuestPause : _hotelPage != 3)) return;
        _guestPauseDay = 0;
        if (afterNotes) ChangePage(3);
        HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
        ShowToast(L("Delegation finished. Review the new morning ledger.", "托管结束，请查看新的晨间经营报告。"));
        ForceAllRefresh();
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
    }

    private void VisitCloseButton(bool unanswered)
    {
        if (!AtGuestPause) return;
        int day = Sim.Clock.CurrentDay;
        BatchButton("CloseAfterVisits", unanswered ? L("Skip the visit and delegate to close", "跳过回访，托管到打烊")
            : L("Delegate to close   ·   22:00", "交给经理打烊   ·   22:00"), () => DelegateToClose(day, true), Ink);
    }

    private void BuildDelegationDesk()
    {
        var bridge = HotelSimSceneBridge.Instance;
        if (bridge == null) return;
        AddSection(L("MANAGER DELEGATION", "经理托管"),
            L("Stop at close to handle bills yourself. Offline, each hour runs one day, up to eight. Your manager covers wages and affordable repayments before reopening. No investments or bets.",
                "委托到打烊，次晨由你收款、发薪和还贷。离线每小时经营一天，最多八天。经理开门前优先发薪、按能力还贷，不投资或下注。"));
        if (HasDelegation(bridge.LastDelegation))
        {
            AddInfoCard(DelegationTitle(bridge.LastDelegation), DelegationText(bridge.LastDelegation), Gold, 145f);
            AddHandoverBalances(bridge.LastDelegation);
        }
        int day = Sim.Clock.CurrentDay;
        AddActionButton(L("DELEGATE UNTIL DAY CLOSE", "委托经理经营到打烊"), () => DelegateToClose(day, false), Gold, true);
        if (Sim.CanVisit)
        {
            bool later = Sim.Clock.CurrentMinute < DelegationPolicy.VisitMinute;
            AddActionButton(later ? L("Delegate to 21:00   ·   Pause for requests", "托管到 21:00    ·    暂停看住客留言")
                : L("Pause now   ·   Read guest requests", "现在暂停    ·    看住客留言"),
                () => PauseForRequests(day), Teal, true, "PauseForRequests");
        }
    }

    private static bool HasDelegation(DelegationReport report) =>
        report != null && (report.stoppedForVisits || report.daysClosed > 0 || report.guests > 0
            || report.receipts != 0 || report.wagesPaid != 0 || report.debtBefore != report.debtAfter
            || report.brokenRooms > 0 || report.overflowAfter != 0);

    private void AddMorningDelegation()
    {
        var bridge = HotelSimSceneBridge.Instance;
        var report = bridge != null ? bridge.LastDelegation : null;
        if (!HasDelegation(report) || report.acknowledged || report.LastClosedDay != Sim.Clock.CurrentDay - 1) return;
        AddMorningInfo(DelegationTitle(report), DelegationText(report), Gold, 158f);
        AddMorningAction(L("REPORT REVIEWED", "已查看托管报告"), () => {
            report.acknowledged = true;
            ForceAllRefresh();
        }, Teal, true);
    }
}
