using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private readonly List<GroupOffer> _groupOffers = new List<GroupOffer>();
    private GroupOffer? _reviewGroup;

    private static string GroupName(RoomTier tier) => tier switch
    {
        RoomTier.Old => L("Old Town walkers", "老街徒步团"),
        RoomTier.Basic => L("Architecture club", "古建考察团"),
        _ => L("Gallery curators", "美术馆策展团")
    };

    private static string GroupBand(RoomTier tier) => tier switch
    {
        RoomTier.Old => L("Old rooms", "旧房"),
        RoomTier.Basic => L("Basic rooms", "标准房"),
        _ => L("Better rooms", "优质房")
    };

    private void OpenGroups()
    {
        if (Sim == null || !Sim.TakesGroups || _hudMode != WorldHudMode.Operations) return;
        _tab = DeskTab.Pricing;
        ChangePage(4);
        _empireMapOpen = false;
        SetDrawerOpen(true);
    }

    private void GroupLink()
    {
        if (!Sim.TakesGroups) return;
        var group = Sim.Group;
        string label;
        if (Sim.GroupUnderway)
            label = GroupName(group.band) + L("   ·   Booked ", "   ·   已订 ") + NumberOfRooms(group.rooms);
        else
        {
            int best = 0;
            Sim.ReadGroupOffers(_groupOffers);
            foreach (var q in _groupOffers)
                if (q.Available) best = Mathf.Max(best, q.Total);
            label = best > 0 ? L("Groups tomorrow   ·   Up to ", "明晚团单   ·   最高报价 ") + BookAmount(best)
                : L("Groups tomorrow   ·   Check availability", "明晚团单   ·   查看接待条件");
        }
        BatchButton("GroupEnquiries", label + "    ›", OpenGroups, Ink);
    }

    private string GroupKey()
    {
        var g = Sim.Group;
        return g.firstTicket + "|" + Sim.GroupInHouse + "|" + Sim.Clock.CurrentMinute/10
            + "|" + Sim.Staff.OnDutyCount + "|" + Sim.ServiceableRooms + "|" + Sim.HasPersonalCheckIn()
            + "|" + Sim.TodaysVisit.room + "|" + Sim.DeskQueueLength
            + "|" + Sim.Pricing.TemplateFor(Sim.Clock.CurrentDay+1) + "|" + Sim.Rooms.SellableCount;
    }

    private static string GroupDeal(int rooms, int rate) =>
        NumberOfRooms(rooms) + "   ×   " + BookAmount(rate) + "   =   " + BookAmount(rooms*rate);

    private static string GroupDay(int day) => L("Day ", "第 ") + day + L("   ·   One night", " 天   ·   住一晚");

    private void GroupTicket(RoomTier band, int day, int rooms, int rate, string status, string note)
    {
        var panel = CreatePanel("TourTicket",_drawerContent,BookInk);
        panel.gameObject.AddComponent<LayoutElement>().preferredHeight = 137;
        var brass = Hex("#FFDA8B");
        BookLine(panel,"TourName",GroupName(band),8,27,15,158,17,BookPaper,true);
        BookLine(panel,"TourStatus",status,8,27,188,15,15,brass,true,true);
        BookLine(panel,"TourDay",GroupDay(day) + "    ·    " + GroupBand(band),34,24,15,15,14,BookPaper);
        BookLine(panel,"TourPrice",GroupDeal(rooms,rate),58,38,15,15,22,brass,true);
        BookLine(panel,"TourNote",note,99,26,15,15,14,BookPaper);
    }

    private void BuildGroupDesk()
    {
        if (Sim.GroupUnderway) { BuildBookedGroup(); return; }
        if (_reviewGroup.HasValue) { ReviewGroup(_reviewGroup.Value); return; }

        var cap = Sim.ReadGroupOffers(_groupOffers);
        var previous = Sim.Group;
        int tomorrow = Sim.Clock.CurrentDay + 1;
        AddSection(L("Direct groups   ·   ", "团体直订   ·   ") + GroupDay(tomorrow),
            L("Choose one group. No commission. Paid after the stay.",
                "任选一团，免佣金。客人住完后结算。"));
        if (previous.Exists)
            AddInfoCard(GroupName(previous.band) + L("   ·   Received ", "   ·   上团实收 ") + BookAmount(previous.receipts),
                previous.Recommended ? L("Referred by guests. The discount falls by 5 points for this booking.",
                    "上团推荐，本次团价折扣少 5 个百分点。")
                : L("Earn a referral by hosting the whole group and collecting 95% of the quote.",
                    "全团结清，实收达锁价的 95%，下团可获推荐价。"), previous.Recommended ? Teal : Gold,76);
        if (_groupOffers.Count == 0) return;
        string head = L("Spare rooms ", "房源余量 ") + Mathf.Max(0,cap.vacant)
            + L("    ·    Staff can cover ", "    ·    人手可多接 ") + Mathf.Max(0,cap.service) + L(" more", " 单");
        string body = L("Held for walk-ins and backup ", "预留散客与备用房 ") + cap.reserve
            + L("   ·   Booked arrivals ", " 间   ·   已订到店 ") + cap.arrivals + L("", " 单")
            + L("\nTurnovers ", "\n预计可整理 ") + cap.turns + L("   ·   Check-ins ", " 间   ·   前台可办 ") + cap.desk + L("", " 单");
        AddInfoCard(head,body,cap.RoomLimit >= 2 ? Teal : Gold,90);
        if (cap.RoomLimit < 2)
        {
            bool staff = cap.service < cap.vacant;
            AddInfoCard(L("Minimum two rooms", "两间起订"), staff
                ? cap.desk < cap.turns ? L("Try more day staff at reception.", "试着增加白班前台，分担入住高峰。")
                : L("Try a fuller cleaning or inspection shift.", "试排更多白班保洁或验房员。")
                : L("Check tomorrow's bookings and rooms under repair.", "先查明晚已售房和待修房间。"), Gold, 76);
            BatchButton("GroupCapacity",staff ? L("Compare shifts", "去试排班表") : L("Review bookings","查看未来七晚"),
                () => { if (staff) ShowRota(); else ChangePage(2); },Teal);
            return;
        }

        foreach (var quote in _groupOffers)
        {
            var q = quote;
            string title = GroupName(q.band) + "   ·   " + GroupBand(q.band);
            string detail;
            if (q.Available)
            {
                title += "    " + BookAmount(q.Total);
                detail = NumberOfRooms(q.rooms) + " × " + BookAmount(q.rate)
                    + (q.ReferralGain > 0 ? L("   ·   Referral +", "   ·   推荐多得 +") + BookAmount(q.ReferralGain)
                    : q.band == RoomTier.Old ? L("   ·   Budget guests", "   ·   经济客") :
                        L("   ·   Business guests", "   ·   商务客"));
            }
            else
            {
                detail = L("Need 2 available. Matching rooms ", "至少需空余 2 间，符合条件 ") + q.matching + L("", " 间")
                    + (q.band == RoomTier.Old ? "" : L("\nMeet the quality target and list at this tier.",
                        "\n家具品质要达标，并按这一档挂牌。"));
            }
            AddPlanButton(title,detail,() =>
            {
                if (!_drawerOpen || _tab != DeskTab.Pricing || _ratePage != 4 || _reviewGroup.HasValue || !Sim.CanTakeGroup) return;
                _reviewGroup = q;
                _drawerScrollReset = true;
                ForceDrawerRefresh();
            },Teal,q.Available,id:"Tour"+q.band);
        }
        BatchButton("TourSchedule",L("Compare shifts", "查看排班"),ShowRota,Ink);
    }

    private void ReviewGroup(GroupOffer q)
    {
        var fresh = Sim.QuoteGroup(q.band);
        bool current = fresh.Available && fresh.rooms == q.rooms && fresh.rate == q.rate
            && fresh.publicRate == q.publicRate && fresh.day == q.day;
        GroupTicket(q.band,q.day,q.rooms,q.rate,L("Quote","待确认"),
            L("Direct   ·   Zero fees   ·   No cash yet", "直营免佣   ·   此时不收款"));
        AddInfoCard(L("Public rate ", "明晚挂牌 ") + BookAmount(q.publicRate)
            + (q.referred ? L("  ·  Referral ", "  ·  推荐价 ") : L("  ·  Group rate ", "  ·  团价 ")) + BookAmount(q.rate),
            q.referred ? L("Same night without referral ", "同晚普通团价 ") + BookAmount(q.standardRate)
                + L("/room. Quoted total +", "/间。全团锁价多 ") + BookAmount(q.ReferralGain) + L(".", "。")
            : L("Based on the lower of your rate and market. Today's quote locks when accepted.",
                "按挂牌价和市价中较低的价格给团购折扣，接单后锁价。"), Teal,78);
        AddInfoCard(L("Earn the next referral", "争取下一团推荐价"),
            L("Host all guests and collect at least ", "全团结清并实收至少 ") + BookAmount(GroupBooking.TargetFor(q.Total))
            + L(" (95%). The next group's discount falls by 5 points.",
                "（锁价的 95%），下团折扣少 5 个百分点。"), Gold,78);
        AddInfoCard(L("Keep rooms and staff ready","为明晚留足房间和人手"),
            L("Reviews affect payment. Changes to shifts or room works can leave guests without a room.",
                "等候和体验影响实收。撤班、开工或改挂牌可能造成缺房。"),Teal,78);
        BatchButton("AcceptTour",current ? L("Confirm booking   ·   ", "确认接团   ·   ") + BookAmount(q.Total)
            : L("Quote changed. Review again.", "报价有变，请重新查看"),() =>
        {
            if (!_drawerOpen || _tab != DeskTab.Pricing || _ratePage != 4 || _hudMode != WorldHudMode.Operations
                || !_reviewGroup.HasValue || !_reviewGroup.Value.Equals(q)) return;
            _reviewGroup = null;
            _drawerScrollReset = true;
            if (Sim.TryAcceptGroup(q))
            {
                FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
                ShowMoneyBurst(GroupName(q.band) + "    ·    " + L("Booked ", "锁价 ") + BookAmount(q.Total), Gold);
            }
            else ShowToast(L("Review the latest offer.", "房态或报价有变，请重新查看。"));
            ForceAllRefresh();
        },Teal,current);
        BatchButton("OtherTours",L("Back without booking", "返回，不接单"),OpenGroups,Ink);
    }

    private void BuildBookedGroup()
    {
        var g = Sim.Group;
        int day = Sim.Clock.CurrentDay;
        var rooms = new List<int>();
        var progress = Sim.ReadGroupProgress(rooms);
        int due = progress.due;
        GroupTicket(g.band,g.arrival,g.rooms,g.rate,g.arrival > day ? L("Confirmed","已预订") :
            L("In progress","接待中"),L("Checked in ", "在住 ") + rooms.Count + L("    ·    Due ", "    ·    待接 ") + due
            + L("    ·    Billed ", "    ·    已结 ") + g.paidRooms);
        string action = g.arrival > day ? L("Allow time for cleaning before the check-in rush.", "安排好保洁和验房，赶在入住高峰前备好房。")
            : rooms.Count > 0 ? L("Staying in ", "在住房号   ") + RoomRanges(rooms)
            : due > 0 ? L("Watch the front desk. Staff can handle arrivals.", "关注前台等候，也可交给员工接待。")
            : L("No more arrivals. Check the ledger at close.", "已无待接团客，打烊后核对账单。");
        AddInfoCard(L("Collected ", "已结房费 ") + BookAmount(g.receipts)
            + L("    ·    In-house est. ", "    ·    在住预估 ") + BookAmount(progress.inHouseNet), action,Teal,78);
        int gap = g.ReferralTarget - progress.projected;
        string next = progress.missed > 0
            ? L("Missed rooms ", "未能接待 ") + progress.missed + L(". A referral needs every room billed.", " 间。本团无法取得全员推荐。")
            : g.arrival > day ? L("Bill the whole group to qualify. Night arrivals pay at the following close.",
                "全团结清且实收达标，下团报价提高。夜班订单延至下次结账。")
            : due > 0 ? L("Still to arrive ", "还需接待 ") + due + L(". Their rates are excluded from the estimate.", " 间。未入住的订单不计入预估。")
            : gap > 0 ? L("To go ", "还差 ") + BookAmount(gap) + L(". Check the bills for unhappy guests.", "。查查哪些团客对入住不满意。")
            : L("On track for a referral. Final bills decide the reward.", "有望拿到推荐价，最终按全团实收判定。");
        AddInfoCard(L("Referral est. ", "推荐进度预估 ") + BookAmount(progress.projected) + "  /  "
            + BookAmount(g.ReferralTarget), next, progress.missed == 0 && gap <= 0 ? Teal : Gold,80);
        if (g.arrival == day && due > 0 && Sim.HasPersonalCheckIn())
            BatchButton("TourWelcome",L("Go to reception", "去前台接待"),() => { SetDrawerOpen(false); OpenKeyService(); },Teal);
        if (rooms.Count > 0)
        {
            BatchButton("TourBills",L("See room bills", "核对在住房费"),() => {
                OpenFinancials();
                ShowBills(false,false,0,progress.billRoom);
            },Teal);
            if (progress.visitRoom > 0) VisitLink(progress.visitRoom);
        }
        BatchButton("TourSchedule",L("Review staff and shifts","查看员工与班表"),ShowRota,Ink);
        BatchButton("TourCalendar",L("Check the week ahead","查看未来七晚"),()=>ChangePage(2),Ink);
    }

    private void MorningGroup(int day)
    {
        var g = Sim.Group;
        if (!g.Exists) return;
        if (g.arrival == day+1)
        {
            AddMorningInfo(L("Due today   ·   ", "今天到店   ·   ") + GroupName(g.band),
                GroupDeal(g.rooms,g.rate) + L("\nBooked. Prepare rooms before check-in.", "\n已预订，注意安排班表和清洁。"), Teal,86);
            return;
        }
        if (g.arrival != day && g.lastBillDay != day) return;
        string outcome = Sim.GroupInHouse > 0 ? L("Late arrivals pay at next close.", "夜班接待的团客下次结算。")
            : g.Recommended ? L("Referral earned. Better terms next time.", "拿到推荐！下一团报价提高。")
            : L("For a referral, bill all rooms and reach ", "下次争取全团结清并实收 ") + BookAmount(g.ReferralTarget);
        AddMorningInfo(GroupName(g.band) + L("   ·   Billed ", "   ·   已结 ") + g.paidRooms + "/" + g.rooms,
            L("Booked ", "锁价 ") + BookAmount(g.Total) + L("    ·    Received ", "    ·    全团累计实收 ") + BookAmount(g.receipts)
            + "\n" + outcome,g.Recommended ? Teal : Gold,88);
    }
}
