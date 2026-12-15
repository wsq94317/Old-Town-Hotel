using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private readonly List<MorningRepair> _repairOrders = new List<MorningRepair>();
    private int _repairListPage = -1, _repairRoom;
    private MorningRepairKind? _repairDecision;

    private void RepairList(int page, int number = 0, MorningRepairKind? decision = null)
    {
        _repairListPage = page;
        _repairRoom = number;
        _repairDecision = decision;
        _reportResetScroll = true;
        ForceAllRefresh();
    }

    private void AddMorningRepairsLink()
    {
        Sim.ReadMorningRepairs(_repairOrders);
        if (_repairOrders.Count == 0) return;
        var first = _repairOrders[0];
        string hint = first.recheck ? L("Reinspection", "可复验") : first.warranty ? L("Free warranty", "有免费保修")
            : L("Repairs", "维修清单");
        AddMorningAction(NumberOfRooms(_repairOrders.Count) + L(" offline    ·    ", " 停卖    ·    ") + hint + "   ›",
            () => RepairList(0), Teal, true, "MorningRepairs");
    }

    private static string RequiredFix(MorningRepair job) => job.Count > 1 ? L("Bed + bathroom","床和卫浴")
        : job.bed > 0 ? L("Bed","床") : L("Bathroom","卫浴");

    private static string TradeInLine(FaultExchange q) =>
        L("Retail ", "原价 ") + BookAmount(q.price) + L("  −  salvage ", "  −  旧件折价 ") + BookAmount(q.credit)
        + (q.repairCredit > 0 ? L("  −  last repair ", "  −  上次修理费 ") + BookAmount(q.repairCredit) : "");

    private static string CompareExchange(int due, int repair)
    {
        int extra = due - repair;
        if (extra == 0) return L("Same cost as repair", "和修理同价");
        var amount = BookAmount(Mathf.Abs(extra));
        return extra > 0 ? L(amount+" more than repair", "比修理多付 "+amount)
            : L(amount+" less than repair", "比修理少付 "+amount);
    }

    private static string JobBrief(MorningRepair job)
    {
        if (job.recheck) return L("Reinspect", "可复验");
        if (job.warranty) return L("Free warranty", "免费保修");
        if (job.Count == 2 && (job.sleep.swap.HasValue || job.wash.swap.HasValue))
            return L("Compare both", "两件修换对比");
        if (job.exchange.HasValue && job.exchange.Value.repairCredit > 0)
            return L("Swap credit ", "换新可抵 ") + BookAmount(job.exchange.Value.repairCredit);
        if (job.canRepair) return BookAmount(job.cost) + "  ·  " + WorkDays(job.days);
        if (job.exchange.HasValue) return L("Replace ", "换新 ") + BookAmount(job.exchange.Value.Due);
        if (!job.requiresReplacement && job.cost == 0 && job.days > 0) return L("In shop  ", "维修中  ") + WorkDays(job.days);
        return L("Visit the room", "进房查看");
    }

    private void BuildRepairList()
    {
        Sim.ReadMorningRepairs(_repairOrders);
        const int size = 5;
        int pages = Mathf.Max(1,(_repairOrders.Count+size-1)/size);
        int page = _repairListPage = Mathf.Clamp(_repairListPage,0,pages-1);
        if (_repairRoom != 0 && Sim.QuoteMorningRepair(_repairRoom, out var job))
        {
            BuildRepairQuote(job);
            return;
        }
        AddMorningAction(L("Back to payments", "返回收付款"), () => RepairList(-1), Ink, true, "RepairBack");
        if (_repairOrders.Count == 0)
        {
            AddMorningInfo(L("No more repairs to schedule","已没有停卖房间需要派修"),
                L("Freshly fixed rooms still need cleaning and inspection.","刚修好的房间还需打扫、验房，之后才能入住。"),Teal,78);
            return;
        }
        AddMorningInfo(L("Repairs before opening   ", "开门前维修   ") + NumberOfRooms(_repairOrders.Count),
            L("Only faults blocking sales. Choose a room for costs and timing.",
              "只列因必备家具故障停卖的房间。点房间可先看费用和工期。"),Teal,80);
        for (int i = page*size; i < Mathf.Min(_repairOrders.Count,(page+1)*size); ++i)
        {
            var item = _repairOrders[i];
            var row = ReportRow("RepairQuote" + item.room, 62);
            CreateButton("ReviewFault"+item.room,row,out var rect,out var label,"",BookPaper,
                () => RepairList(page,item.room));
            Stretch(rect,2);
            label.gameObject.SetActive(false);
            BookLine(rect,"Room",item.room + "  ·  " + RequiredFix(item),2,28,10,147,15,BookInk,true);
            BookLine(rect,"Listed",L("Listed ", "挂牌 ") + BookAmount(item.listing) + L("/night","/晚"),29,24,10,144,13,BookMuted);
            BookLine(rect,"Status",JobBrief(item) + "    ›",1,52,146,9,15,Teal,true,true);
        }
        if (pages <= 1) return;
        var nav = ReportRow("RepairNavigation",50);
        void Nav(string id, string text, float left, int target)
        {
            var b = CreateButton(id,nav,out var rect,out var label,text,Teal,() => RepairList(target));
            SetAnchors(rect,new Vector2(left,0),new Vector2(left+.33f,1),new Vector2(3,3),new Vector2(-3,-3));
            b.interactable = target >= 0 && target < pages;
            FitLine(label,11,14);
        }
        Nav("PrevRepairs",L("Previous","上一页"),0,page-1);
        Nav("NextRepairs",L("Next","下一页"),.67f,page+1);
        BookLine(nav,"Page",(page+1)+" / "+pages,0,50,0,0,14,BookMuted,true).alignment = TMPro.TextAlignmentOptions.Center;
    }

    private void BuildRepairQuote(MorningRepair q)
    {
        int n = q.room, page = _repairListPage;
        string title = n + "   ·   " + RequiredFix(q) + "     " + BookAmount(q.listing) + L("/night", "/晚");
        AddMorningAction(L("Back to the repair list", "返回维修清单"), () => RepairList(page),
            Ink,true,"RepairBack");
        AddMorningInfo(title, L("New sales are on hold. A repaired room needs cleaning and inspection.",
            "房间暂停出售。修好后仍需打扫和验房。"),Teal,82);
        if (q.recheck)
        {
            AddMorningInfo(L("A chapter is within reach", "这间房关系到章节验收"),
                L("Use the review tab to repair and reinspect before opening.",
                  "开门前可以在验收页抢修并复验，保住这次升级机会。"),Gold,88);
            AddMorningAction(L("Review reinspection", "查看复验方案"),
                () => ShowMorningPage(MorningPage.Review),Teal,true,"RepairRecheck");
            return;
        }
        if (_repairDecision.HasValue)
        {
            ConfirmRepairQuote(q,_repairDecision.Value);
            return;
        }
        void Review(string text, MorningRepairKind choice)
        {
            AddMorningAction(text + "   ›", () => RepairList(page,n,choice), Teal, true,"Choose" + choice);
        }
        if (q.warranty)
        {
            AddMorningInfo(L("Opening warranty", "首间复原保修"),
                L("Free once. Send to housekeeping today. The fixtures keep their age.",
                  "可免费使用一次，今天交给客房部整备。家具仍保留原来的新旧程度。"),Gold,90);
            Review(L("Use free warranty", "免费保修"), MorningRepairKind.Warranty);
            return;
        }
        if (q.Count == 2 && (q.sleep.swap.HasValue || q.wash.swap.HasValue))
        {
            BuildPairOptions(q);
            return;
        }
        if (q.canRepair)
        {
            AddMorningInfo(L("Repair  ", "修理  ") + BookAmount(q.cost) + "   ·   " + WorkDays(q.days),
                L("Available for cleaning from day ", "预计第 ") + (q.day + q.days)
                + L(". Wear remains.", " 天可打扫。保留磨损。")
                + L("\nThe latest repair per item counts toward its next swap.", "\n再坏换同款可抵上次修理费，每件只算最近一次。"),Teal,99);
            Review(L("Review repairs", "核对修理费用"), MorningRepairKind.Repair);
        }
        if (q.exchange.HasValue)
        {
            var swap = q.exchange.Value;
            bool credit = swap.repairCredit > 0;
            string extra = q.canRepair ? "   ·   " + CompareExchange(swap.Due,q.cost) : "";
            AddMorningInfo(L("Replace today  ", "今天换新  ") + BookAmount(swap.Due) + extra,
                TradeInLine(swap)
                + L("\nNew fitting. Housekeeping can start today.", "\n换上全新部件，今天就能安排清洁。"),
                Gold,credit ? 105 : 92);
            Review(L("Review replacement", "核对换新费用"), MorningRepairKind.Replace);
        }
        if (!q.canRepair && !q.exchange.HasValue)
            AddMorningInfo(JobBrief(q),q.requiresReplacement
                ? L("Multiple faults. Visit the room after opening to replace damaged furniture.",
                    "有多件家具故障。开门后请到房间逐件更换损毁的家具。")
                : L("Already paid. The repair finishes at closing time.", "费用已支付，维修在打烊时推进。"),Teal,90);
    }

    private static string FixtureLine(FixtureQuote item, bool bed)
    {
        string name = bed ? L("Bed", "床") : L("Bathroom", "卫浴");
        if (item.inProgress)
            return name + L("   ·   Paid    ", "   ·   已支付    ") + WorkDays(item.days);
        string label = name + (item.repairable ? L("   Repair ", "   修理 ") + BookAmount(item.fee)
            : L("   Wrecked", "   已损毁"));
        if (!item.swap.HasValue) return label;
        var quote = item.swap.Value;
        return label + L("   /   Replace ", "   /   换新 ") + BookAmount(quote.Due)
            + (quote.repairCredit > 0 ? L("   ·   Saved ", "   ·   已抵修理费 ") + BookAmount(quote.repairCredit) : "");
    }

    private static string PairTitle(MorningRepair q, MorningRepairKind choice)
    {
        bool bed = choice == MorningRepairKind.NewBed || choice == MorningRepairKind.ReplaceBoth;
        bool bath = choice == MorningRepairKind.NewBath || choice == MorningRepairKind.ReplaceBoth;
        string first = bed ? L("New bed", "换床") : q.sleep.inProgress ? L("Bed in shop", "床维修中") : L("Repair bed", "修床");
        string second = bath ? L("new bath", "换卫浴") : q.wash.inProgress ? L("bath in shop", "卫浴维修中") : L("repair bath","修卫浴");
        return first + " + " + second;
    }

    private void BuildPairOptions(MorningRepair q)
    {
        AddMorningInfo(L("Item prices after credit", "逐件比价    ·    已扣回收和抵扣款"),
            FixtureLine(q.sleep,true) + "\n" + FixtureLine(q.wash,false), Teal,101);
        void Offer(MorningRepairKind choice)
        {
            if (!q.TryOrder(choice,out int cost,out int days)) return;
            string ready = days > 0 ? L("Clean Day ", "第 ") + (q.day+days) + L("", " 天打扫")
                : L("Clean today", "今天可打扫");
            AddMorningAction(PairTitle(q,choice) + "    " + BookAmount(cost) + "   ·   " + ready + "  ›",
                () => RepairList(_repairListPage,q.room,choice),days == 0 ? GoldDark : Teal,true,"Choose"+choice);
        }
        Offer(MorningRepairKind.Repair);
        Offer(MorningRepairKind.NewBed);
        Offer(MorningRepairKind.NewBath);
        Offer(MorningRepairKind.ReplaceBoth);
    }

    private static string OrderedItem(FixtureQuote item, bool replace, bool bed)
    {
        string label = bed ? L("Bed    ", "床    ") : L("Bathroom    ", "卫浴    ");
        if (replace) return label + TradeInLine(item.swap.Value);
        return label + (item.inProgress ? L("Repair already paid", "维修已付款")
            : L("Repair ", "修理 ") + BookAmount(item.fee) + L("    ·    Next swap credit ", "    ·    下次可抵 ")
                + BookAmount(item.fee));
    }

    private void ConfirmRepairQuote(MorningRepair q, MorningRepairKind choice)
    {
        bool swap = choice == MorningRepairKind.Replace;
        bool free = choice == MorningRepairKind.Warranty;
        if (!q.TryOrder(choice,out int cost,out int days))
        {
            _repairDecision = null;
            BuildRepairQuoteAfterChange();
            return;
        }
        int cash = Sim.Cash;
        if (q.Count == 2 && !free)
            AddMorningInfo(PairTitle(q,choice),
                OrderedItem(q.sleep,choice == MorningRepairKind.NewBed || choice == MorningRepairKind.ReplaceBoth,true) + "\n"
                + OrderedItem(q.wash,choice == MorningRepairKind.NewBath || choice == MorningRepairKind.ReplaceBoth,false),Teal,112);
        int reserve = cash - cost + Sim.Safebox.Balance - Sim.Payroll.Owed;
        string terms = free ? L("Use the one-time warranty", "使用一次免费保修")
            : q.Count == 2 ? L("Order total", "工单合计")
            : swap ? L("Replace now", "立即换新") : L("Book repairs", "安排修理");
        AddMorningInfo(terms + "   " + BookSigned(-cost),
            L("Cash ", "手头现金 ") + BookAmount(cash) + "  →  " + BookSigned(cash-cost)
            + L("\nWith safe, after wages  ", "\n含保险箱，预留工资后  ") + BookSigned(reserve)
            + L("\nCleaning from day ", "\n预计第 ") + (q.day + days)
            + L("", " 天可打扫。"),reserve < 0 ? Coral : Teal,118);
        if (cash < cost)
            AddMorningAction(L("Short on cash. Go to payments", "现金不足，返回收付款"),
                () => RepairList(-1), Ink,true,"RepairCollect");
        else
        {
            if (reserve < 0 && cost > 0)
                AddMorningInfo(L("Wage shortfall", "工资预留不足"),L("This job leaves too little to pay all wages.",
                    "支付这笔费用后，剩余资金无法结清待付工资。"),Coral,78);
            AddMorningAction(free ? L("Confirm warranty", "确认保修")
                : L("Confirm  ", "确认支付  ") + BookSigned(-cost), () => {
                    var host = HotelSimSceneBridge.Instance;
                    if (_hudMode != WorldHudMode.MorningReport || host == null || !host.AwaitingMorningReport
                        || _morningPage != MorningPage.Payments || _repairListPage < 0
                        || _repairRoom != q.room || _repairDecision != choice) return;
                    bool success = cash == Sim.Cash && Sim.ConfirmMorningRepair(q,choice);
                    RepairList(success ? -1 : _repairListPage);
                    if (!success)
                    {
                        _reportReceipt.text = L("Order changed. Check the new price.", "工单已变化，请重新核对。");
                        return;
                    }
                    host.FinishClearingInScene(FindRoomEntity(q.room));
                    _reportReceipt.text = q.room + (days == 0 ? L(" ready for cleaning", " 房待打扫")
                        : L(" in repair   ", " 房维修中   ") + WorkDays(days))
                        + (free ? L("  ·  Free","  ·  免费") : "   " + BookSigned(-cost));
                    SaveRevival();
                },reserve < 0 && cost > 0 ? Coral : Teal,true,"PayRepair");
        }
        AddMorningAction(L("Keep current furniture and cash","暂不处理，返回方案"),
            () => RepairList(_repairListPage,q.room),Ink,true,"CancelMorningRepair");
    }

    private void BuildRepairQuoteAfterChange()
    {
        AddMorningAction(L("Order changed. Check again", "工单已变化，重新核对"), () => RepairList(_repairListPage),
            Ink,true,"RefreshRepairs");
    }
}
