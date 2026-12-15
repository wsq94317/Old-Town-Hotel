using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private int _reportBillPage = -1, _cashBillPage = -1;
    private bool _cashBillsAreRecent;
    private int _focusBill;

    private static string BillReason(RoomNightBill b)
    {
        if (b.Adjustment == 0) return L("Paid the agreed rate", "按锁价结算");
        switch (b.main)
        {
            case ReputationCause.PriceExpectation: return L("Price above market", "房价高于市场");
            case ReputationCause.BandVsDelivered: return b.Adjustment > 0
                ? L("Better than listed", "品质超过挂牌档") : L("Below listed standard", "品质未达到挂牌档");
            case ReputationCause.SegmentStandards: return L("Below guest expectations", "未达这类客人的品质期望");
            case ReputationCause.QueueWait: return L("Front desk delay", "前台排队过久");
            case ReputationCause.FlawedRoom: return L("Room flaw", "客房有瑕疵");
            case ReputationCause.FurnitureAppeal: return L("Furniture they like", "家具合心意");
            case ReputationCause.FacilityComfort: return L("Hotel facilities", "公区设施加分");
            case ReputationCause.ServiceResponse: return b.serviceScore>0 ? L("Helpful service", "服务事件加分") : L("Service complaint", "服务事件扣分");
            case ReputationCause.PersonalService: return L("Your choice of room", "亲自选房合心意");
            default: return L("Guest experience", "入住体验");
        }
    }

    private static string BillAdvice(RoomNightBill b)
    {
        if (b.Adjustment == 0) return L("Meet a guest's request at check-in to raise their first-night rating.",
            "亲自接待并满足选房心愿，可以提升客人第一晚的评价。");
        switch (b.main)
        {
            case ReputationCause.QueueWait:
                int over = Mathf.Max(0, b.waitMinutes - b.IncludedMinutes);
                return L(over + " min over the " + b.IncludedMinutes + " min allowance. Welcome guests early or add desk staff.",
                    "超过 " + b.IncludedMinutes + " 分钟后开始扣分，本次超出 " + over + " 分钟。可提前接待或增派前台。");
            case ReputationCause.PriceExpectation:
                return L("Try a lower rate for unsold nights until the rooms improve.",
                    "提升房间品质前，先给还没卖出的房晚调低价格。");
            case ReputationCause.SegmentStandards:
                return L("Offer this guest type a better room or upgrade the furnishings.",
                    "下次给这类客人选品质更高的房间，也可以升级家具。");
            case ReputationCause.BandVsDelivered when b.Adjustment < 0:
                return L("Check the listed tier against the furniture before taking new bookings.",
                    "接新单前检查家具是否达到挂牌档，必要时先降档。");
            case ReputationCause.FlawedRoom:
                return L("Schedule an inspector to find flaws before check-in.",
                    "安排验房员上班，在客人入住前找出瑕疵。");
            case ReputationCause.ServiceResponse:
                return b.serviceScore>0
                    ? L("The guest appreciated your response. Check the service receipt in the morning review.",
                        "这位客人认可你的处理方式。次晨可在经营回顾核对事件收益。")
                    : L("Your response upset the guest. A personal visit before closing may recover some of the loss.",
                        "处理方式让客人不太满意。打烊前回访有机会挽回部分房费。");
            case ReputationCause.PersonalService:
                return L("Matching the guest's wish helped the first bill as well as earning a tip.",
                    "选房合心意，除了收到小费，还提高了第一晚的实收房费。");
            case ReputationCause.FacilityComfort:
                return L("The facilities you opened improved the stay.", "新开的设施让住客更满意了。");
            case ReputationCause.FurnitureAppeal:
                return L("Try the same furniture in another room for similar guests.",
                    "给偏好相近的住客安排同样的家具搭配。");
            default:
                return L("Quality beat the listed tier. Review the rate before taking new bookings.",
                    "实际品质超过挂牌档，接新单前可以再看看挂牌价。");
        }
    }

    private static string BillSource(int channel)
    {
        switch (channel)
        {
            case BookingChannels.PlatformAId: return L("MegaBooker", "平台 A");
            case BookingChannels.PlatformBId: return L("BizTravel", "平台 B");
            case BookingChannels.PlatformCId: return L("Boutique List", "平台 C");
            default: return L("Direct", "直营");
        }
    }

    private void ShowBills(bool report, bool recent, int page, int chosen = 0)
    {
        if (report && _billFromReview && page < 0)
        {
            ShowMorningPage(MorningPage.Review);
            _scrollToService = _serviceDetails = true;
            _focusBill = 0;
            return;
        }
        _focusBill = chosen;
        if (report)
        {
            _reportBillPage = page;
            _reportResetScroll = true;
            ForceAllRefresh();
        }
        else
        {
            _cashBillsAreRecent = recent;
            _cashBillPage = page;
            _drawerScrollReset = true;
            ForceDrawerRefresh();
        }
    }

    private void AddBillLinks()
    {
        if (Sim.ActiveStayCount > 0)
            BatchButton("OpenStayBills", L("Tonight by room    ·    ", "在住房费预估    ·    ")
                + NumberOfRooms(Sim.ActiveStayCount) + "    ›", () => ShowBills(false, false, 0),Teal);
        if (Sim.LastRoomBills.Count > 0)
            BatchButton("OpenPreviousBills", L("Last night's bills    ›", "查看昨晚逐房账单    ›"),
                () => ShowBills(false, true, 0),Ink);
    }

    private void ReportBillLink(int day)
    {
        var bills = Sim.LastRoomBills;
        if (bills.Count == 0 || bills[0].day != day) return;
        int gross = 0, difference = 0, fees = 0;
        foreach (var b in bills)
        {
            gross += b.paid;
            difference += b.Adjustment;
            fees += b.commission;
        }
        if (gross != Sim.RoomIncomeToday || fees != Sim.CommissionToday) return;
        var row = ReportRow("RoomBillLink", 52);
        var title = L("Room bills    ·    Change  ", "逐房账单    ·    满意度调整  ") + BookSigned(difference) + "    ›";
        CreateButton("ReportRoomBills", row, out var button, out var label, title, Teal, () => ShowBills(true, true, 0));
        SetAnchors(button, Vector2.zero, Vector2.one, new Vector2(3,3), new Vector2(-3,-3));
        FitLine(label,12,15);
    }

    private void BuildNightBills(bool report)
    {
        bool closed = report || _cashBillsAreRecent;
        var bills = new List<RoomNightBill>();
        if (closed) bills.AddRange(Sim.LastRoomBills);
        else for (int i = 0; i < Sim.Rooms.Count; ++i)
            if (Sim.PreviewRoomBill(Sim.Rooms.Peek(i).number, out var current)) bills.Add(current);
        bills.Sort((a,b) => a.Adjustment != b.Adjustment
            ? a.Adjustment.CompareTo(b.Adjustment) : a.room.CompareTo(b.room));

        RectTransform Row(string name, float height)
        {
            if (report) return ReportRow(name, height);
            var line = CreateRect(name, _drawerContent);
            line.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return line;
        }

        const int size = 4;
        int pages = Mathf.Max(1,(bills.Count + size - 1) / size);
        int page = Mathf.Clamp(report ? _reportBillPage : _cashBillPage, 0, pages - 1);
        if (_focusBill > 0)
        {
            int index = bills.FindIndex(b => b.room == _focusBill);
            if (index >= 0) page = index / size;
        }
        var nav = Row("BillsNav",50);
        void Link(string id, string title, float left, float right, int target, bool enabled)
        {
            var action = CreateButton(id, nav, out var rect, out var label, title,
                enabled ? target < 0 ? Ink : Teal : Slate, () => ShowBills(report, closed, target));
            SetAnchors(rect, new Vector2(left,0), new Vector2(right,1), new Vector2(2,3), new Vector2(-2,-3));
            FitLine(label,11,14);
            action.interactable = enabled;
        }
        Link("BackToTotals",report && _billFromReview ? L("Reviews", "返回回顾")
            : report ? L("Statement", "返回利润明细") : L("Back to money", "返回收支"),0,.41f,-1,true);
        if (pages > 1)
        {
            Link("EarlierBills", L("Prev", "上一页"), .42f,.60f,page-1,page>0);
            Link("LaterBills", L("Next", "下一页"), .80f,1,page+1,page+1<pages);
        }
        var pageText = BookLine(nav, "BillPage", (page+1)+" / "+pages,0,50,0,0,13,BookMuted,true);
        pageText.alignment = TextAlignmentOptions.Center;
        SetAnchors(pageText.rectTransform,new Vector2(pages > 1 ? .60f : .8f,0),
            new Vector2(pages > 1 ? .80f : 1f,1),Vector2.zero,Vector2.zero);
        if (bills.Count == 0) return;

        int gross = 0, quoted = 0, fees = 0;
        foreach (var b in bills) { gross += b.paid; quoted += b.locked; fees += b.commission; }
        var head = Row("NightBillSummary",63);
        string title = closed ? L("Day ", "第 ") + bills[0].day + L("   ·   Room bills", " 天的房费")
            : L("In-house estimate", "在住房费预估");
        BookLine(head, "Title", title + "    ·    " + NumberOfRooms(bills.Count), 0,27,5,108,16,BookInk,true);
        BookLine(head, "Difference", BookSigned(gross-quoted), 0,27,184,5,17,
            gross < quoted ? Hex("#AB4329") : Teal,true,true);
        BookLine(head, "Sum", L("Rates ", "锁价 ") + BookAmount(quoted) + (closed ? L("    Paid ", "    实收 ") : L("    Est. ", "    预计 "))
            + BookAmount(gross) + L("    After fees ", "    扣佣后 ") + BookAmount(gross-fees), 27,28,5,5,14,BookMuted);
        BookDivider(head);

        int end = Mathf.Min(bills.Count, (page+1)*size);
        var focus = bills[page*size];
        if (focus.Adjustment >= 0) focus = bills[end-1];
        for (int i = page*size; i < end; ++i)
            if (bills[i].room == _focusBill) focus = bills[i];
        for (int i = page*size; i < end; ++i)
        {
            var b = bills[i];
            bool visited = b.visit.day > 0;
            bool incident = b.serviceScore != 0;
            var row = Row("Bill_" + b.room, 82 + (visited ? 24 : 0) + (incident ? 24 : 0));
            bool selected = b.room == focus.room;
            CreateButton("ExplainBill" + b.room, row, out var pick, out var label, "",
                selected ? Hex("#E2EDE1") : Color.clear, () => ShowBills(report,closed,page,b.room));
            Stretch(pick,1);
            pick.GetComponent<Outline>().enabled = false;
            label.gameObject.SetActive(false);
            BookLine(row,"Pick",selected ? "◆" : "›",32,34,0,10,selected ? 13 : 19,Teal,true,true);
            var ink = b.Adjustment < 0 ? Hex("#AD402B") : b.Adjustment > 0 ? Teal : BookMuted;
            string guest = b.segment == GuestSegment.Vip ? L("VIP", "贵宾") : RecoverySegment(b.segment);
            BookLine(row,"Guest", b.room + "  ·  " + guest + "     " + BookAmount(b.locked)
                + "  →  " + BookAmount(b.paid), 1,28,6,78,15,BookInk,true);
            BookLine(row,"Adjustment",BookSigned(b.Adjustment),1,28,190,6,15,ink,true,true);
            var timing = b.night > 1 ? L("Night ", "续住第 ") + b.night + L("", " 晚")
                : L("Wait ", "等候 ") + b.waitMinutes + L(" min", " 分钟");
            BookLine(row,"Reason",BillReason(b) + "    ·    " + timing, 29,23,6,30,14,ink);
            var source = b.specialListPrice > 0
                ? L("Window · listed ", "推荐房 · 原价 ") + BookAmount(b.specialListPrice) + L("  Fee $0", "  免佣")
                : b.fromReview ? L("Guest referral  ·  Fee $0", "好评直订  ·  免佣")
                : b.groupArrival > 0 ? L("Direct group  ·  Fee $0", "团体直订  ·  免佣")
                : BillSource(b.channel) + L("    Fee ", "    佣金 ") + BookAmount(b.commission);
            BookLine(row,"Fees",source + L("    Net ", "    扣佣后 ") + BookAmount(b.Net),52,24,6,30,13,BookMuted);
            if (incident) BookLine(row,"ServiceEffect",L("Service  ","事件处理  ")
                + (100*b.serviceScore).ToString("+0.#;-0.#;0") + L(" pts   ·   After fees  "," 个百分点    ·    扣佣后  ")
                + BookSigned(b.serviceNet),77,23,6,20,13,b.serviceScore>0 ? Teal : Hex("#AD402B"),true);
            if (visited) BookLine(row,"Visit",L("Follow-up  ","回访  ") + RecoveryLine(b),incident ? 101 : 77,23,6,20,13,Teal,true);
            BookDivider(row);
        }
        var tip = Row("BillAdvice",66);
        string note = focus.room + "   ·   " + BillAdvice(focus);
        var advice = BookLine(tip,"Advice",note,0,40,5,5,14,Teal,true);
        advice.textWrappingMode = TextWrappingModes.Normal;
        BookLine(tip,"Note",L("Tap a bill for advice. Excludes tips and refunds.",
            "点房间看建议。只列主要因素，退款和小费另计。"),40,24,5,5,12,BookMuted);
        if (!closed) VisitLink(focus.room);
        if (!report)
            BatchButton("VisitBillRoom", L("Visit room ", "查看房间 ") + focus.room,
                () => VisitLetterRoom(focus.room), Teal);
    }
}
