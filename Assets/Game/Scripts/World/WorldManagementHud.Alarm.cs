using UnityEngine;

public sealed partial class WorldManagementHud
{
    private RectTransform _alarmPage;
    private HotelAlarmCase _alarmSeen;

    private bool TickAlarmNotice()
    {
        if (!Sim.AlarmPending) return false;
        if (Sim.RouteLateAlarm())
        {
            SaveRevival();
            ShowToast(L("Front desk filed the claim. Hotel share ", "前台已报保险，酒店自付 ") +
                BookAmount(Sim.AlarmChargeToday));
            return false;
        }
        if (_alarmSeen == Sim.Alarm) return false;
        return ShowAlarmNotice();
    }

    private bool ShowAlarmNotice()
    {
        if (!Sim.AlarmPending || !BeginLedger()) return false;
        _alarmSeen = Sim.Alarm;
        DrawAlarmNotice(_alarmSeen);
        return true;
    }

    private void HideAlarmNotice()
    {
        if (_alarmPage == null) return;
        _alarmPage.gameObject.SetActive(false);
        Destroy(_alarmPage.gameObject);
        _alarmPage = null;
    }

    private static string CaseResult(HotelAlarmCase ticket)
    {
        return ticket.outcome switch
        {
            AlarmOutcome.Insured => L("Insurance filed", "保险已受理"),
            AlarmOutcome.FrontDesk => L("Front desk filed at deadline", "到期由前台报保险"),
            AlarmOutcome.GuestPaid => L("Guest paid in full", "住客已全额支付"),
            AlarmOutcome.CardDeclined => L("Card declined · fallback cover", "扣款被拒，已转保底理赔"),
            _ => L("Awaiting your decision", "等待经理决定")
        };
    }

    private void DrawAlarmNotice(HotelAlarmCase ticket)
    {
        HideAlarmNotice();
        RefreshEconomySnapshot();
        RefreshTop();
        RefreshSceneControls();
        bool pending = ticket.outcome == AlarmOutcome.Pending;
        _ledgerPaper.sizeDelta = new Vector2(462, pending ? 534 : 420);
        FitLedger();
        var page = _alarmPage = CreateRect("AlarmNotice", _ledgerPaper);
        Stretch(page);
        LedgerLine(page,"AlarmTitle",L("Room ", "") + ticket.room + L("  ·  Alarm charge", " 房  ·  火警罚单"),
            21,RevivalInk,17,11,378,42);
        var receipt = CreatePanel("Notice",page,BookInk);
        LedgerBox(receipt,13,67,436,105);
        LedgerLine(receipt,"Case",pending ? L("Guest smoked in room · Hotel is insured", "住客室内吸烟触发火警    ·    酒店已投保")
            : CaseResult(ticket),15,RevivalPaper,14,6,408,28);
        string notice = L("Hotel pays at most ", "酒店最多自付  ") + BookAmount(HotelAlarmCase.DisputedShare);
        string due = L("Your share  ", "酒店自付  ") + BookAmount(ticket.HotelShare);
        LedgerLine(receipt,"Amount", pending ? notice : due,23,Hex("#FFDC93"),14,34,408,35);
        LedgerLine(receipt,"Timing",pending ? L("Fine ", "罚单总额 ") + BookAmount(HotelAlarmCase.Notice) + L("  ·  Paused. Settle at close.", "  ·  已暂停，打烊时结算自付额。")
            : (ticket.HotelShare == 0 ? L("Nothing due from hotel.", "住客已付清，酒店无需支付。")
                : L("In today\'s costs. Cash unchanged until close.", "已计入今日费用，打烊时结算。当前现金不变。")),14,RevivalPaper,14,69,408,28,false);

        if (!pending)
        {
            void Item(string id, string title, int amount, int row)
            {
                int y = 179+row*37;
                LedgerLine(page,id,title,15,BookMuted,21,y,285,35,false);
                LedgerLine(page,id+"Sum",BookAmount(amount),17,BookInk,307,y,132,35)
                    .alignment = TMPro.TextAlignmentOptions.MidlineRight;
            }
            Item("Fine",L("Total notice", "罚单总额"),HotelAlarmCase.Notice,0);
            Item("Guest",L("Paid by guest", "住客承担"),ticket.Recovered,1);
            Item("Policy",L("Insurance", "保险承担"),ticket.Insurer,2);
            Item("Own",L("Hotel expense at close", "酒店承担，打烊结算"),ticket.HotelShare,3);
            CreateButton("AlarmDone",page,out var done,out _,L("Back to hotel","返回经营"),Teal,CloseLedger);
            LedgerBox(done,14,349,434,56);
            return;
        }

        void Decide(bool dispute)
        {
            if (!_ledgerOpen || page!=_alarmPage || !Sim.DecideAlarm(ticket,dispute)) return;
            FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
            DrawAlarmNotice(ticket);
        }
        string insured = BookAmount(HotelAlarmCase.PolicyShare);
        string disputed = BookAmount(HotelAlarmCase.DisputedShare);
        int decline = HotelAlarmCase.DeclinePercent;
        LedgerLine(page,"Insurer",L("Fixed excess   ·   Insurance pays ", "固定自付    ·    保险承担 ") +
            BookAmount(HotelAlarmCase.Notice-HotelAlarmCase.PolicyShare),16,RevivalInk,18,184,425,32);
        CreateButton("AlarmInsure",page,out var cover,out var coverText,
            L("Use insurance   ·   Pay ", "走保险    ·    自付 ") + insured,Teal,()=>Decide(false));
        LedgerBox(cover,15,222,432,55);
        FitLine(coverText,13,18);
        LedgerLine(page,"Risk",L("Bill the guest   ·   ", "尝试向住客追偿    ·    ") + (100-decline) +
            L("% pay in full","% 全额追回"),16,RevivalInk,18,293,425,31);
        LedgerLine(page,"Decline",decline + L("% card declined. Insurance leaves you paying ", "% 扣款被拒，转保底理赔后自付 ") + disputed,
            14,BookMuted,18,323,425,26,false);
        CreateButton("AlarmDispute",page,out var dispute,out var disputeText,
            L("Bill guest   ·   Pay $0 or ", "向住客追偿    ·    自付 $0 或 ") + disputed,Walnut,()=>Decide(true));
        LedgerBox(dispute,15,358,432,55);
        FitLine(disputeText,13,18);
        var rule = CreatePanel("Line",page,BookRule);
        LedgerBox(rule,16,431,430,1);
        LedgerLine(page,"Deadline",EventTime(ticket.deadline) + L("  ·  Auto-file if unanswered. Cost ", " 前未决定，前台自动走保险，自付 ") +
            insured,14,BookMuted,18,435,426,28,false);
        CreateButton("AlarmLater",page,out var later,out var laterText,L("Decide later   ·   Review from the top alert", "稍后再选    ·    点顶部火警提醒返回"),
            BookPaper,()=>{ if (_drawerOpen) SetDrawerOpen(false); CloseLedger(); });
        FitLine(laterText,11,15);
        LedgerBox(later,15,469,432,50);
    }
}
