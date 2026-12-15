using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private int _chartDay = -1, _reportChartDay = -1;

    internal static bool TryCheckTill()
    {
        var hud = ActiveInstance;
        if (hud == null || SceneCameraInputBlocked || hud.Sim == null || hud._hudMode != WorldHudMode.Operations)
            return false;
        hud.OpenFinancials();
        if (hud.Sim.Journal.Latest.Exists) hud.SelectTradingDay(false,0);
        return hud._drawerOpen;
    }

    private void SelectTradingDay(bool report, int day)
    {
        if (Sim == null) return;
        if (report)
        {
            if (_hudMode != WorldHudMode.MorningReport || _morningPage != MorningPage.Statement) return;
            _reportChartDay = day;
            _reportBillPage = -1;
            _reportResetScroll = true;
            _morningStateKey = "";
            ForceAllRefresh();
        }
        else
        {
            if (_hudMode != WorldHudMode.Operations || !_drawerOpen || _tab != DeskTab.Overview || _hotelPage != 1) return;
            _chartDay = day;
            _drawerScrollReset = true;
            ForceDrawerRefresh();
        }
    }

    private void AddJournalLink(bool report)
    {
        var j = Sim.Journal;
        if (!j.Latest.Exists) return;
        string count = j.entries.Count == 1 ? L("Last night", "上一晚") :
            L("Last ", "近 ") + j.entries.Count + L(" nights", " 晚");
        string title = L("Profit history    ·    ", "利润走势    ·    ") + count + "  " + BookSigned(j.Profit) + "    ›";
        if (report) AddMorningAction(title,() => SelectTradingDay(true,0),Teal,true,"ReportJournal");
        else BatchButton("OpenJournal",title,() => SelectTradingDay(false,0),Ink);
    }

    private static string JournalDate(int day) => L("Day ", "第 ") + day + L("", " 天");

    private void BuildTradingJournal(bool report)
    {
        var book = Sim.Journal;
        var days = book.entries;
        int count = days.Count;
        int requested = report ? _reportChartDay : _chartDay;
        int index = days.FindIndex(t=>t.day == requested);
        if (index < 0 && requested != book.best.day) index = count - 1;
        if (requested == 0) index = count - 1;
        var focus = index >= 0 ? days[index] : book.best;
        RectTransform Row(string title,float height)
        {
            if (report) return ReportRow(title,height);
            var row = CreateRect(title,_drawerContent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return row;
        }

        var nav = Row("JournalNav",48);
        CreateButton("BackFromJournal",nav,out var back,out var caption,report ? L("Statement", "返回利润明细")
            : L("Today's estimate", "返回今晚估算"),Ink,() => SelectTradingDay(report,-1));
        SetAnchors(back,Vector2.zero,new Vector2(.40f,1),new Vector2(1,1),new Vector2(-2,-1));
        FitLine(caption,11,15);
        if (!focus.Exists) return;
        var sum = BookLine(nav,"JournalTotal",count + (count == 1 ? L(" night  "," 晚合计  ") : L(" nights  "," 晚合计  "))
            + BookSigned(book.Profit),0,48,0,7,17,book.Profit < 0 ? Coral : Teal,true,true);
        sum.rectTransform.anchorMin = new Vector2(.41f,1);

        var graph = Row("WeeklyProfit",200);
        BookLine(graph,"Heading",L("Operating profit   ·   $","每日营业利润   ·   $"),1,30,5,160,15,BookInk,true);
        BookLine(graph,"Hint",L("Tap a day for details","点日期看明细"),1,30,190,5,13,BookMuted,false,true);
        float peak = 0, low = 0;
        foreach (var day in days) { peak = Mathf.Max(peak,day.profit); low = Mathf.Min(low,day.profit); }
        float factor = 90f / Mathf.Max(1,peak-low);
        float zero = 56 + peak * factor;
        var line = CreatePanel("Zero",graph,BookMuted);
        line.GetComponent<Image>().raycastTarget = false;
        SetAnchors(line, Vector2.up, Vector2.one, new Vector2(3,-zero-1), new Vector2(-3,-zero));

        for (int i = 0; i < count; ++i)
        {
            var day = days[i];
            bool on = index == i;
            var ink = day.profit < 0 ? Hex("#AA482E") : Teal;
            float width = Mathf.Min(.30f,1f/count);
            float left = (1f-width*count)*.5f + width*i;
            var tap = CreateButton("TradingDay"+day.day,graph,out var col,out var blank,"",
                on ? day.profit < 0 ? Hex("#F5DFCC") : Hex("#DCEADC") : Color.clear,
                () => SelectTradingDay(report,day.day));
            SetAnchors(col,new Vector2(left,0),new Vector2(left+width,1),new Vector2(1,2),new Vector2(-1,-32));
            tap.GetComponent<Outline>().enabled = false;
            blank.gameObject.SetActive(false);
            float baseline = zero - 32;
            float end = baseline - day.profit * factor;
            float top = Mathf.Min(baseline,end), bottom = Mathf.Max(baseline,end);
            if (day.profit != 0)
            {
                var bar = CreatePanel("Bar",col,ink);
                SetAnchors(bar,new Vector2(.24f,1),new Vector2(.76f,1),
                    new Vector2(0,-bottom),new Vector2(0,-top));
                bar.GetComponent<Image>().raycastTarget = false;
            }
            var amount = BookLine(col,"Value",day.profit.ToString(),day.profit < 0 ? bottom + 1 : top - 22,
                21,0,0,14,ink,true);
            amount.alignment = TextAlignmentOptions.Center;
            var label = BookLine(col,"Day",L("D","第") + day.day + L("","天"),138,26,1,1,14,on ? BookInk : BookMuted,on);
            label.alignment = TextAlignmentOptions.Center;
        }
        BookDivider(graph);

        var slip = Row("JournalEntry",244);
        var shade = CreatePanel("Paper",slip,BookPaper);
        Stretch(shade,0);
        shade.GetComponent<Image>().raycastTarget = false;
        BookLine(slip,"Property",JournalDate(focus.day) + "    ·    " + PropertyTitle(focus.property),
            4,29,12,101,17,BookInk,true);
        BookLine(slip,"Profit",BookSigned(focus.profit),3,30,206,12,19,focus.profit<0 ? Coral : Teal,true,true);
        var prev = index > 0 ? days[index-1] : default;
        string comparison = prev.Exists && prev.day == focus.day-1
            ? L("vs prior day ", "较前一晚 ") + BookSigned(focus.profit - prev.profit)
            : L("Net after wages and interest", "净利已扣工资和利息");
        string right = focus.record ? L("New high","刷新纪录") : "";
        BookLine(slip,"Comparison",comparison,33,24,12,93,13,BookMuted);
        BookLine(slip,"Record",right,33,24,197,12,13,Teal,true,true);
        var rule = CreatePanel("Rule",slip,BookRule);
        SetAnchors(rule,Vector2.up,Vector2.one,new Vector2(12,-62),new Vector2(-12,-61));
        rule.GetComponent<Image>().raycastTarget = false;
        void Detail(int n,string title,int amount)
        {
            BookLine(slip,"Account",title,66+24*n,24,12,98,14,BookInk);
            BookLine(slip,"Amount",BookSigned(amount),66+24*n,24,196,12,15,amount < 0 ? BookMuted : Teal,true,true);
        }
        Detail(0,L("Rooms  ","客房  ") + focus.nights + L(" nights  ·  after fees"," 间夜  ·  扣佣后"),focus.RoomSales);
        Detail(1,L("Other income", "其他收入"),focus.other);
        Detail(2,L("Wages", "应计工资"),-focus.wages);
        Detail(3,L("Interest", "贷款利息"),-focus.interest);
        Detail(4,L("Other costs, net", "其他实际扣费"),-focus.Expenses);
        BookLine(slip,"SeparateTips",L("Tips outside profit  ", "亲自接待小费另计  ") + BookSigned(focus.tips),
            189,24,12,8,14,Teal,true);
        BookLine(slip,"GuestCount",L("Arrived ", "入住 ") + focus.arrivals + L("    ·    Lost ", "    ·    流失 ") + focus.lost
            + L("    ·    Fees ", "    ·    已扣佣金 ") + BookAmount(focus.fees),214,24,12,8,13,BookMuted);

        if (book.best.Exists)
        {
            var best = book.best;
            string title = L("Best profit    ·    ", "最高净利    ·    ") + JournalDate(best.day)
                + "    " + BookSigned(best.profit) + (best.day != focus.day ? "    ›" : "    ◆");
            if (report) AddMorningAction(title,()=>SelectTradingDay(true,best.day), Ink,true,"BestTradingDay");
            else BatchButton("BestTradingDay",title,()=>SelectTradingDay(false,best.day),Ink);
        }
        if (!report && focus.day == book.Latest.day && Sim.LastRoomBills.Count > 0 && Sim.LastRoomBills[0].day == focus.day)
            BatchButton("JournalBills",L("See last night's room bills", "核对昨晚逐房账单"),
                () => { _chartDay = -1; ShowBills(false,true,0); }, Teal);

        var paid = book.MorningFor(focus.day);
        if (paid.HasActivity)
        {
            var receipt = Row("MorningMoves", paid.fromSafe > 0 ? 90 : 66);
            BookLine(receipt, "PaymentDate", L("Next morning   ·   ", "次晨收付款   ·   ") + JournalDate(focus.day + 1),
                3, 25, 12, 12, 15, Teal, true);
            BookLine(receipt, "PaymentAmounts", MorningMoves(paid), 30, 25, 12, 12, 14, BookInk);
            if (paid.fromSafe > 0)
                BookLine(receipt, "PaidFromSafe", SafePaymentNote(paid), 55, 25, 12, 12, 13, BookMuted);
            BookDivider(receipt);
        }
    }
}
