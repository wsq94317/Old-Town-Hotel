using System;
using System.Collections.Generic;

// 模拟内核聚合根（架构 A.1 的"唯一状态权威"）。纯 C#，不引用 UnityEngine。
//
// 一天的完整循环（M-B 打通，无预订簿——当日需求模型）：
//   BeginDay   排班落表 → 退房潮（结算收入/满意度/房变脏）→ 掷今日到店人数
//   StepMinute 管线（员工/清洁）+ 到店客按阶段权重滴入 → 占用 Ready 房
//   SettleDay  固定成本前置结算 → 净利入保险箱/溢出 → 磨损 → 员工日结
//
// 压力网在此闭环：排班精简 → 清洁慢 → 可售房少 → 到店的人住不进去 → 收入低
//                → 现金紧 → 被迫清仓价 → 客群恶化 → 事件/清洁负担升。
public sealed partial class HotelSim
{
    public HotelJourney Journey { get; } = new HotelJourney();
    public void RecordCashCredit(int amount)
    {
        if (amount > 0) Cash += amount;
    }
    /// <summary>一次住宿。身份由 BookingBook 的 Reservation 承载，这里只留结算要用的快照。</summary>
    [Serializable]
    public struct Stay
    {
        public int nightlyRate;
        public GuestSegment segment;
        public float priceRatio;
        public int waitMinutes;   // Original wait is preserved for the arrival record.
        public int specialListPrice; // Pre-discount sign price of a direct window sale, or zero.
        public int nightsBilled;  // Includes only nights that actually reached checkout.
        public GuestVisit visit;
        public int greetingVariant; // 0 = unattended or legacy. Personal greetings retain their appearance.
        public bool flawedRoom;   // 没验房就上架的房：有概率带瑕疵
        public float delivered;   // 入住时的实际交付水平（家具装饰度）
        public RoomTier band;     // 当时的挂牌档
        public int reservationId; // 0 = walk-in
        public int channelId;     // 抽成按渠道走：直营 0%，平台 A 18%
        public int nightsLeft;    // 还要住几晚。>0 的人早上不退房（连住占多个间夜）
        public int checkInMinute; // 入住时刻（表现层排外出行程的起点：放好行李才出门）
    }

    /// <summary>用胶带糊上一件坏家具：**不花钱**，房间立刻能重新开卖，
    /// 代价是交付水平掉下去（客人看得见胶带）而且明天照坏。
    ///
    /// 这条出路是试玩逼出来的：现金归零时故障会把房一间间永久封死，
    /// 玩家第 23 天有 20 间房卡在 Blocked 里、既看不见也修不动，局面实际已死。
    /// 修理要钱，钱要靠卖房，卖房要有能用的房——这个环必须有一个零成本的缺口。</summary>
    public bool TryTapeFurniture(int instanceId, out string reason)
    {
        reason = "";
        if (!Furniture.TryGet(instanceId, out FurnitureInstance f)) { reason = "Nothing to fix there."; return false; }
        if (!f.IsFaulted) { reason = "That one works fine."; return false; }
        if (f.IsUnderRepair) { reason = "Someone's already on it."; return false; }
        if (f.taped) { reason = "It's already held together with tape."; return false; }
        // **塌掉的也能糊**：胶带是永不关闭的出路，否则现金归零 + 一次塌陷
        // 就等于永久少一间房（同"清垃圾免费"的铁律）

        f.taped = true;
        f.patchedUp = true;             // 胶带是最将就的将就法：塌得最快
        TapedTodayCount++;
        SyncRoomBlocksFromFurniture();      // 房间立刻放回可售流程
        return true;
    }

    /// <summary>今日糊了几件（晨报提醒玩家这些明天会复发）。</summary>
    public int TapedTodayCount { get; private set; }

    /// <summary>昨夜有几件胶带失效了（晨报的"复发"提示）。</summary>
    public int TapeExpiredToday { get; private set; }

    /// <summary>退款申请（虚报价的代价）。玩家在手机上批准/拒绝。</summary>
    [Serializable]
    public sealed class RefundRequest
    {
        public int requestId;
        public int billedDay;
        public int roomNumber;
        public int amount;
        public GuestSegment segment;
        public float gap;          // 负值：交付比挂牌差多少
        public string line;        // 客人的原话（英文）
    }

    private readonly Random _rng;
    private readonly Dictionary<int, Stay> _stays = new Dictionary<int, Stay>();
    private int _arrivalsReleasedToday;   // 今日已放进前台队列的人数（累计目标制的游标）
    private double _deskCredit;      // 前台处理进度

    // 到店"票据"：正数 = 预订单号，0 = walk-in。今日该来的人先排在 _pendingArrivals，
    // 按阶段权重滴到 _deskQueue，前台按速率逐个消化。
    // 用票据而不是纯计数，是因为 check-in 时要知道**这位客人订的是哪一档**——
    // RoomMatcher 要靠它做库存保护（别把 Better 房贱卖给订 Old 的人）。
    private readonly Queue<int> _pendingArrivals = new Queue<int>();
    private readonly struct DeskArrival
    {
        public readonly int ticket;
        public readonly int joinedMinute;

        public DeskArrival(int ticket, int joinedMinute)
        {
            this.ticket = ticket;
            this.joinedMinute = joinedMinute;
        }
    }

    private readonly Queue<DeskArrival> _deskQueue = new Queue<DeskArrival>();
    private int _grossIncomeToday;
    private int _roomIncomeToday;
    private int _miscIncomeToday;
    private int _commissionToday;
    private int _checkoutsToday;

    public SimClock Clock { get; }
    public RoomLedger Rooms { get; }
    public StaffRoster Staff { get; }
    public ShiftPlan Shifts { get; }
    public PricingPolicy Pricing { get; }
    public Safebox Safebox { get; }
    public OverflowLedger Overflow { get; }
    public ReputationLedger Reputation { get; }
    public SimPipeline Pipeline { get; }
    public DemandConfig DemandCfg { get; }
    public SimRenovationQueue Renovations { get; }
    public MaterialStore Materials { get; }
    public FurnitureLedger Furniture { get; }
    public BookingBook Bookings { get; }
    public AvailabilityCalendar Calendar { get; }

    /// <summary>破败房的垃圾清理进度（只花人工那条路，见 JunkClearing）。</summary>
    public JunkClearingQueue Clearing { get; } = new JunkClearingQueue();

    /// <summary>事故专用随机源。**必须与主流隔离**：主 _rng 的抽取次序被
    /// 十几个种子测试钉着，往里插一次掷骰会把所有对照实验重排（审计点名的坑）。</summary>
    private readonly Random _accidentRng;

    /// <summary>仓库容量（"仓库会满"，见 Warehouse）。默认不设上限——
    /// 容量是场景参数，两个游戏场景各自设一个真实值。</summary>
    public Warehouse Warehouse { get; } = new Warehouse();

    /// <summary>工资账：日结只记账，等玩家亲手按下支付（见 PayrollAccount）。</summary>
    public PayrollAccount Payroll { get; } = new PayrollAccount();

    /// <summary>还款信用：逾期涨利率、掉评级、卡额度（见 CreditStanding）。</summary>
    public CreditStanding Credit { get; } = new CreditStanding();

    /// <summary>当日声誉明细（晨报读它回答"今天为什么涨/为什么掉"）。</summary>
    public ReputationBreakdown Breakdown { get; } = new ReputationBreakdown();

    /// <summary>一位有预订却没房的客人。玩家在手机上三选一（升级/赔钱/硬赶）。</summary>
    [Serializable]
    public sealed class OverbookingIncident
    {
        public int incidentId;
        public int reservationId;
        public RoomTier bookedBand;
        public int lockedPrice;
        public GuestSegment segment;
        public int waitMinutes;
        public int joinedMinute;

        /// <summary>赔钱送走要花多少现金。</summary>
        public int CompensationCost => OverbookingPolicy.CompensationFor(lockedPrice);
    }

    private readonly List<RefundRequest> _refunds = new List<RefundRequest>();
    private int _nextRefundId;
    private readonly List<OverbookingIncident> _overbookings = new List<OverbookingIncident>();
    private int _nextOverbookingId;

    /// <summary>待处理的退款申请（进手机通知）。</summary>
    public IReadOnlyList<RefundRequest> PendingRefunds => _refunds;

    public int RefundsApprovedToday { get; private set; }
    public int RefundsRejectedToday { get; private set; }

    /// <summary>待处置的超售客（进手机通知，三选一）。</summary>
    public IReadOnlyList<OverbookingIncident> PendingOverbookings => _overbookings;

    /// <summary>今日超售了几位客人（赌输了的账单）。</summary>
    public int OverbookingsToday { get; private set; }
    public int OverbookingsUpgradedToday { get; private set; }
    public int OverbookingsCompensatedToday { get; private set; }
    public int OverbookingsWalkedToday { get; private set; }
    public int OverbookingCompensationToday { get; private set; }

    /// <summary>今日前台实际最长等待分钟数，含仍在排队的人和已经成功安置的超售客。</summary>
    public int PeakCheckInWaitToday { get; private set; }

    /// <summary>此刻在前台排队等办入住的人数。UI 要显示它——
    /// 前台空岗时客人只是无声地排队，玩家看到的是"没人来"而不是"没人办"
    /// （解雇前台后玩家一脸茫然的那个 bug 修完就轮到这个可读性问题）。</summary>
    public int DeskQueueLength => _deskQueue.Count;
    public int DeskOldestWaitMinutes => _deskQueue.Count == 0 ? 0 : WaitFor(_deskQueue.Peek());

    private int WaitFor(DeskArrival guest) => Math.Max(0, Clock.CurrentMinute - guest.joinedMinute);

    /// <summary>等补房时仍在等入住。旧档没有到达分钟时保留旧等待时长。</summary>
    public int OverbookingWaitMinutes(OverbookingIncident incident)
    {
        if (incident == null) return 0;
        return incident.joinedMinute >= SimClock.DayStartMinute
            ? Math.Max(0, Clock.CurrentMinute - incident.joinedMinute) : incident.waitMinutes;
    }

    /// <summary>
    /// 场景层上报的真实前台覆盖。纯模拟和离线结算默认视为开放；运行中的世界场景会按
    /// Reception 实体是否真的站在岗位上逐帧覆盖，避免“账面在岗、柜台没人”仍自动入住。
    /// </summary>
    public bool FrontDeskCoverageAvailable { get; set; } = true;
    public ISet<StaffMember> FrontDeskMembersAtPost { get; set; }

    public int ActiveDeskPosts
    {
        get
        {
            if (!FrontDeskCoverageAvailable) return 0;
            ServiceCapacityModel.CheckInsPerHour(Staff, FrontDeskMembersAtPost, out int count);
            return count;
        }
    }

    public int DeskStandbyCount =>
        Math.Max(0, Staff.OnDutyCountOfRole(StaffRole.Reception) - ServiceCapacityModel.MaxDeskPosts);

    /// <summary>当前真实可用的入住吞吐；经营 UI 和入住队列必须读取同一个权威值。</summary>
    public float CurrentCheckInsPerHour =>
        FrontDeskCoverageAvailable ? ServiceCapacityModel.CheckInsPerHour(Staff, FrontDeskMembersAtPost, out _) : 0f;

    /// <summary>今日所有入住客承受的等待分钟总和——满意度实际吃的就是它。</summary>
    public int TotalCheckInWaitToday { get; private set; }

    public int FlawedStaysToday { get; private set; }

    /// <summary>可支配现金：只能靠收保险箱补充，主动支出（装修/还款/招聘）只花它。</summary>
    public int Cash { get; private set; }

    /// <summary>历史遗留的单一佣金率。M-D 起抽成**按渠道**走（BookingChannels），
    /// 这个属性只留给设施/杂项收入之类没有渠道概念的入账口径。</summary>
    public float CommissionRate { get; set; } = 0.18f;

    /// <summary>今日排定的到店人数（晨报展示）= 今日预订 + walk-in。</summary>
    public int ArrivalsPlannedToday { get; private set; }
    public int ArrivalsCheckedInToday { get; private set; }
    public int ArrivalsTurnedAwayToday { get; private set; }
    public int CheckoutsToday => _checkoutsToday;
    public int GrossIncomeToday => _grossIncomeToday;
    public int RoomIncomeToday => _roomIncomeToday;
    public int MiscIncomeToday => _miscIncomeToday;

    /// <summary>Checked-in room value awaiting checkout settlement.
    /// This is the locked nightly rate before satisfaction adjustments and fees.</summary>
    public int UnsettledRoomRevenue
    {
        get
        {
            int total = 0;
            foreach (Stay stay in _stays.Values) total += Math.Max(0, stay.nightlyRate);
            return total;
        }
    }

    /// <summary>今日渠道佣金（晨报要列明细：保险箱只收净额）。</summary>
    public int CommissionToday => _commissionToday;

    /// <summary>今日到店里有多少是提前预订的（其余为 walk-in）。</summary>
    public int ReservationArrivalsToday { get; private set; }
    public int WalkInArrivalsToday { get; private set; }

    /// <summary>今晨被取消的预订数（晨报"坏消息"栏）。</summary>
    public int CancellationsToday { get; private set; }

    /// <summary>没来的预订：占了一晚库存却分文未收，这是超售赌注的另一面。</summary>
    public int NoShowsToday { get; private set; }

    /// <summary>因为库存不够而没接下来的订单数——晨报据此提示"该开房了"。</summary>
    public int BookingsDeclinedToday { get; private set; }

    /// <summary>玩家设的"故意超售"档：赌渠道取消率，赌输了当天要处置超售客。</summary>
    public int OverbookingAllowance { get; set; }

    /// <summary>已了结的单在簿子里多留几天供晨报回看。</summary>
    public const int CompletedBookingGraceDays = 3;

    /// <summary>预订视野是否已铺开（第一个早晨要把 today..+13 一次填满，
    /// 之后每晨只填刚进入视野的那一天，否则同一天会被反复下单）。</summary>
    private bool _horizonSeeded;

    /// <summary>最近一次日结结果（晨报读它）。</summary>
    public DaySettlementResult LastSettlement { get; private set; }

    public HotelSim(RoomLedger rooms, StaffRoster staff, RoomRateTable rates,
                    DemandConfig demandConfig, int startingCash, int rngSeed,
                    int reputationWindow = 20, HotelScale scale = HotelScale.Classic)
    {
        Scale = scale;
        Journey.State.sales = new ExpansionSales { hotel = scale };
        Clock = new SimClock();
        Rooms = rooms;
        Staff = staff;
        Shifts = new ShiftPlan();
        Pricing = new PricingPolicy(rates);
        Safebox = new Safebox();
        Overflow = new OverflowLedger();
        Reputation = new ReputationLedger(reputationWindow);
        DemandCfg = demandConfig;
        Cash = startingCash;
        _rng = new Random(rngSeed);
        _accidentRng = new Random(rngSeed ^ 0x5EED1);   // 与主流隔离，见字段注释
        Pipeline = new SimPipeline(Clock, rooms, staff, rngSeed);
        Renovations = new SimRenovationQueue();
        Materials = new MaterialStore();
        Furniture = new FurnitureLedger();
        Furniture.DesignBonusProvider=RoomDesigns.QualityBonus;
        Furniture.DesignAppealProvider=RoomDesigns.AppealFor;
        Bookings = new BookingBook();
        Bookings.ReservationCancelled += RemoveCancelledArrival;
        Calendar = new AvailabilityCalendar();
    }

    // ── 挂牌档：玩家声称房间有多好（家具系统设计 §2） ──────────────────────────
    // RoomTier 不再表示品质，而是**挂出去的价格档**。品质由家具装饰度决定。
    // 按楼层批量设 + 个别房覆盖（与区域聚合、批量装修同一交互思路，不做逐间填表）。

    public bool SetPriceBand(int roomNumber, RoomTier band)
    {
        if (!Rooms.Contains(roomNumber)) return false;
        ref RoomRecord room = ref Rooms.At(roomNumber);
        room.tier = band;
        Renovations.JobFor(roomNumber)?.relist.Remove(roomNumber);
        return true;
    }

    /// <summary>整层批量设挂牌档。返回改了多少间。</summary>
    public int SetPriceBandForFloor(int floor, RoomTier band)
    {
        int n = 0;
        for (int i = 0; i < Rooms.Count; i++)
        {
            if (Rooms.Peek(i).floor != floor) continue;
            SetPriceBand(Rooms.Peek(i).number, band);
            n++;
        }
        return n;
    }

    /// <summary>某房的实际交付水平（家具装饰度，含崭新度折扣）。</summary>
    public float DeliveredQualityOf(int roomNumber) => Furniture.DeliveredQuality(roomNumber);

    /// <summary>全店平均交付水平——喂需求乘数（"更好的酒店更有人来"）。</summary>
    public float AverageDeliveredQuality()
    {
        int open = 0;
        float sum = 0f;
        for (int i = 0; i < Rooms.Count; i++)
        {
            RoomRecord room = Rooms.Peek(i);
            if (room.state == RoomSimState.Ruined) continue;
            open++;
            sum += Furniture.DeliveredQuality(room.number);
        }
        return open == 0 ? 0f : sum / open;
    }

    /// <summary>开局：给已开放的房配上继承来的破家具（崭新度与健康度都很低）。</summary>
    public void FurnishInheritedRooms(float minNewness = 0.05f, float maxNewness = 0.15f)
    {
        for (int i = 0; i < Rooms.Count; i++)
        {
            RoomRecord room = Rooms.Peek(i);
            if (room.state == RoomSimState.Ruined) continue;
            if (Furniture.InRoom(room.number).Count > 0) continue;
            float newness = minNewness + (float)_rng.NextDouble() * (maxNewness - minNewness);
            float health = 0.2f + (float)_rng.NextDouble() * 0.3f;
            float care = HotelGrowth.IsCampaign(Scale) ? HotelGrowth.InheritedCare : 0f;
            Furniture.FurnishDerelictRoom(room.number, SimMath.Clamp01(newness + care), SimMath.Clamp01(health + care));
        }
    }


    // ── 家具买卖与维修 ────────────────────────────────────────────────────────

    /// <summary>买一件家具摆进房（新买即全新）。可选位满了就失败。</summary>
    public bool TryBuyFurniture(int roomNumber, int kindId, out string reason)
    {
        reason = "";
        if (!Rooms.Contains(roomNumber)) { reason = "No such room."; return false; }
        if (!FurnitureCatalog.TryGet(kindId, out FurnitureKind kind)) { reason = "No such furniture."; return false; }

        var existing = Furniture.InRoom(roomNumber);
        for (int i = 0; i < existing.Count; i++)
        {
            FurnitureKind oldKind = FurnitureCatalog.Get(existing[i].kindId);
            if (oldKind.slot != kind.slot) continue;
            if (oldKind.kindId == kindId)
            {
                reason = "That furniture is already selected.";
                return false;
            }
            if (!TrySpendCash(kind.cashCost))
            {
                reason = "That costs $" + kind.cashCost + ".";
                return false;
            }
            Cash += FurnitureWearModel.SalvageValue(oldKind.cashCost, existing[i].newness);
            Furniture.Remove(existing[i].instanceId);
            FurnitureInstance replacement = Furniture.Place(roomNumber, kindId);
            if (Renovations.IsRenovating(roomNumber))
                Furniture.MarkSelectedForRenovation(replacement.instanceId);
            return true;
        }

        if (!kind.IsRequired)
        {
            int optional = 0;
            for (int i = 0; i < existing.Count; i++)
                if (!FurnitureCatalog.Get(existing[i].kindId).IsRequired) optional++;
            if (optional >= FurnitureCatalog.OptionalSlotCount)
            {
                reason = "No free decor slot in that room (" + FurnitureCatalog.OptionalSlotCount + " max).";
                return false;
            }
        }

        if (!TrySpendCash(kind.cashCost)) { reason = "That costs $" + kind.cashCost + " and you have $" + Cash + "."; return false; }
        FurnitureInstance purchased = Furniture.Place(roomNumber, kindId);
        if (Renovations.IsRenovating(roomNumber))
            Furniture.MarkSelectedForRenovation(purchased.instanceId);
        return true;
    }

    public bool TrySetFurnitureVisual(int instanceId, int visualVariantId, out string reason)
    {
        reason = "";
        if (!Furniture.TryGet(instanceId, out FurnitureInstance instance))
        {
            reason = "No such furniture.";
            return false;
        }
        if (visualVariantId < 0)
        {
            reason = "No such visual option.";
            return false;
        }
        bool changed = Furniture.TrySetVisualVariant(instance.instanceId, visualVariantId);
        if (changed && Renovations.IsRenovating(instance.roomNumber))
            Furniture.MarkSelectedForRenovation(instance.instanceId);
        return changed;
    }

    /// <summary>卖掉一件家具（残值很低）。必备家具卖掉会让房间不可售。</summary>
    public int SellFurniture(int instanceId)
    {
        if (!Furniture.TryGet(instanceId, out FurnitureInstance f)) return 0;
        int value = FurnitureWearModel.SalvageValue(FurnitureCatalog.Get(f.kindId).cashCost, f.newness);
        Furniture.Remove(instanceId);
        Cash += value;
        return value;
    }

    /// <summary>安排维修：花钱 + 占用工期。修好只回健康度，崭新度不动。</summary>
    public bool TryRepairFurniture(int instanceId, out string reason)
    {
        reason = "";
        if (!Furniture.TryGet(instanceId, out FurnitureInstance f)) { reason = "Nothing to fix there."; return false; }
        if (!f.IsFaulted) { reason = "That one works fine."; return false; }
        if (f.IsUnderRepair) { reason = "Someone's already on it."; return false; }

        // 塌了的修不动——这是"一直修不换"的终点。只能换新，或者先糊胶带顶着
        if (f.wrecked) { reason = "That one's wrecked. Buy a new one - or tape it and pray."; return false; }

        FurnitureKind kind = FurnitureCatalog.Get(f.kindId);
        if (!TrySpendCash(kind.repairCost))
        {
            reason = "Repair costs $" + kind.repairCost + " and you have $" + Cash + ".";
            return false;
        }
        Furniture.StartPaidRepair(f, kind);
        return true;
    }

    // ── 退款申请 ─────────────────────────────────────────────────────────────

    /// <summary>批准退款：退还房费，声誉不再额外受损。</summary>
    /// <summary>批准退款：**从现金掏**。打烊结账（M-F）之后，退款申请出现时房费
    /// 已经入箱结算完了——再扣当日毛收入等于扣了个寂寞。现金不够就退不了，
    /// 只能拒绝并吃声誉（和赔偿超售客同一逻辑：没钱时最贵的是口碑）。</summary>
    public bool ApproveRefund(int requestId)
    {
        RefundRequest request = FindRefund(requestId);
        if (request == null) return false;
        if (!TrySpendCash(request.amount)) return false;
        _refunds.Remove(request);
        ReceiptsFor(request.roomNumber)?.Refund(request.billedDay, request.amount);
        RefundsApprovedToday++;
        return true;
    }

    /// <summary>拒绝退款：钱保住，但再补一记差评（且可能升级成客诉事件）。</summary>
    public bool RejectRefund(int requestId)
    {
        RefundRequest request = FindRefund(requestId);
        if (request == null) return false;
        Reputation.RecordGuest(ReputationLedger.MinSatisfaction);
        Breakdown.Add(ReputationCause.RefundRefused, ReputationLedger.MinSatisfaction - 1f);
        _refunds.Remove(request);
        RefundsRejectedToday++;
        return true;
    }

    private RefundRequest FindRefund(int requestId)
    {
        for (int i = 0; i < _refunds.Count; i++)
            if (_refunds[i].requestId == requestId) return _refunds[i];
        return null;
    }

    // ── 超售处置（三选一，架构 §B.4） ────────────────────────────────────────

    private OverbookingIncident FindOverbooking(int incidentId)
    {
        for (int i = 0; i < _overbookings.Count; i++)
            if (_overbookings[i].incidentId == incidentId) return _overbookings[i];
        return null;
    }

    /// <summary>这位超售客现在能不能升级安顿下来（要有房才行；房可能是刚打扫好的）。</summary>
    public bool CanUpgradeOverbooking(int incidentId)
        => TryPreviewOverbookingRoom(incidentId, out _);

    public bool TryPreviewOverbookingRoom(int incidentId, out int roomNumber)
    {
        roomNumber = 0;
        OverbookingIncident incident = FindOverbooking(incidentId);
        if (incident == null) return false;
        return TryPickRoomFor(incident.bookedBand, incident.segment, out roomNumber);
    }

    /// <summary>处置一位超售客。升级要有房、赔钱要有现金，硬赶永远可行（代价是声誉）。</summary>
    public bool TryResolveOverbooking(int incidentId, OverbookingResolution resolution, out string reason)
    {
        reason = "";
        OverbookingIncident incident = FindOverbooking(incidentId);
        if (incident == null) { reason = "Nobody's waiting on that."; return false; }

        Reservation reservation = Bookings.Find(incident.reservationId);

        switch (resolution)
        {
            case OverbookingResolution.Upgrade:
            {
                if (!TryPickRoomFor(incident.bookedBand, incident.segment, out int roomNumber))
                {
                    reason = "Still nothing free to put them in.";
                    return false;
                }
                // 按**原价**收——升级是你的赔礼，不是加价的机会
                CheckInResolvedGuest(incident, reservation, roomNumber);
                OverbookingsUpgradedToday++;
                break;
            }

            case OverbookingResolution.Compensate:
            {
                int cost = incident.CompensationCost;
                if (!TrySpendCash(cost))
                {
                    reason = "Compensation is $" + cost + " and you have $" + Cash + ".";
                    return false;
                }
                if (reservation != null) Bookings.MarkTurnedAway(reservation.id);
                ArrivalsTurnedAwayToday++;
                OverbookingsCompensatedToday++;
                OverbookingCompensationToday += cost;
                break;
            }

            default:   // WalkAway
            {
                if (reservation != null) Bookings.MarkTurnedAway(reservation.id);
                ArrivalsTurnedAwayToday++;
                OverbookingsWalkedToday++;
                break;
            }
        }

        float satisfaction = OverbookingPolicy.SatisfactionFor(resolution);
        Reputation.RecordGuest(satisfaction);
        Breakdown.Add(CauseOf(resolution), satisfaction - 1f);
        _overbookings.Remove(incident);
        return true;
    }

    private static ReputationCause CauseOf(OverbookingResolution resolution)
    {
        switch (resolution)
        {
            case OverbookingResolution.Upgrade: return ReputationCause.OverbookingUpgraded;
            case OverbookingResolution.Compensate: return ReputationCause.OverbookingPaid;
            default: return ReputationCause.OverbookingWalked;
        }
    }

    /// <summary>升级换房安顿下来：与正常入住走同一套记账，只是房价用原来锁定的。</summary>
    private void CheckInResolvedGuest(OverbookingIncident incident, Reservation reservation, int roomNumber)
    {
        RoomTier band = Rooms.At(roomNumber).tier;
        int wait = OverbookingWaitMinutes(incident);
        TotalCheckInWaitToday += wait;
        PeakCheckInWaitToday = Math.Max(PeakCheckInWaitToday, wait);

        RecordDesignInspection(roomNumber);
        Rooms.SetState(roomNumber, RoomSimState.Occupied);
        ref RoomRecord record = ref Rooms.At(roomNumber);
        record.occupantResvId = incident.reservationId;

        _stays[roomNumber] = new Stay
        {
            nightlyRate = incident.lockedPrice,
            checkInMinute = Clock.CurrentMinute,
            segment = incident.segment,
            priceRatio = GroupPriceRatio(incident.reservationId, Pricing.PriceRatioFor(Clock.CurrentDay)),
            waitMinutes = wait,
            flawedRoom = false,
            delivered = Furniture.DeliveredQuality(roomNumber),
            band = band,
            reservationId = incident.reservationId,
            channelId = reservation != null ? reservation.channelId : BookingChannels.DirectId,
            nightsLeft = reservation != null ? reservation.nights : 1,
        };

        if (reservation != null) Bookings.CheckIn(reservation.id, roomNumber);
        ArrivalsCheckedInToday++;
        Journey.CheckIn();
        RecordPostcardArrival(roomNumber);
    }

    /// <summary>无视到日结的超售客：按硬赶处理，并额外扣声誉——拖着不处理绝不能划算。</summary>
    private void AutoResolveIgnoredOverbookings()
    {
        for (int i = 0; i < _overbookings.Count; i++)
        {
            OverbookingIncident incident = _overbookings[i];
            if (Bookings.Find(incident.reservationId) != null)
                Bookings.MarkTurnedAway(incident.reservationId);
            ArrivalsTurnedAwayToday++;
            OverbookingsWalkedToday++;

            float walked = OverbookingPolicy.SatisfactionFor(OverbookingResolution.WalkAway);
            Reputation.RecordGuest(walked);
            float logged = walked - 1f;
            for (int k = 0; k < OverbookingPolicy.IgnoredExtraReputationSamples; k++)
            {
                Reputation.RecordGuest(ReputationLedger.MinSatisfaction);
                logged += ReputationLedger.MinSatisfaction - 1f;
            }
            Breakdown.Add(ReputationCause.OverbookingWalked, logged);
        }
        _overbookings.Clear();
    }

    /// <summary>无视到日结：按拒绝处理，且额外掉一记声誉（比主动拒绝更亏）。</summary>
    private void AutoResolveIgnoredRefunds()
    {
        for (int i = 0; i < _refunds.Count; i++)
        {
            Reputation.RecordGuest(ReputationLedger.MinSatisfaction);
            Reputation.RecordGuest(ReputationLedger.MinSatisfaction);
            Breakdown.Add(ReputationCause.RefundIgnored, (ReputationLedger.MinSatisfaction - 1f) * 2f);
        }
        _refunds.Clear();
    }

    // ── 装修（核心长线玩法） ──────────────────────────────────────────────────

    /// <summary>某批房按某方案装修的报价（UI 展示批量折扣）。</summary>
    public int QuoteRenovation(RenovationPlanKind kind, int roomCount)
    {
        var plan = RenovationTerms(kind);
        return WorkshopPrice(plan.cashPerRoom, roomCount, RenovationPricing.CashCostFor(plan, roomCount));
    }

    /// <summary>下装修单。房间立刻 Block（当期不可售——这才是装修的真代价）。
    /// 现金或材料不够则整单失败，不做部分成交。</summary>
    public bool TryStartRenovation(RenovationPlanKind kind, IList<int> roomNumbers, out string reason,
                                   bool relistOnCompletion = false, bool buyMissing = false)
    {
        reason = "";
        if (roomNumbers == null || roomNumbers.Count == 0) { reason = "Pick some rooms first."; return false; }

        var plan = RenovationTerms(kind);
        var eligible = new List<int>();
        foreach (int number in roomNumbers)
        {
            if (!CanRenovateRoom(number, kind)) continue;
            if (!eligible.Contains(number)) eligible.Add(number);
        }
        if (eligible.Count == 0) { reason = "None of those rooms can take this plan right now."; return false; }

        int cash = QuoteRenovation(kind, eligible.Count);
        int materials = RenovationPricing.MaterialCostFor(plan, eligible.Count);

        if (!TryFundWork(cash, materials, buyMissing, out int invoice, out reason)) return false;
        Renovations.Enqueue(plan, eligible, relistOnCompletion, invoice);
        foreach (int number in eligible)
        {
            Rooms.SetState(number, RoomSimState.Blocked);
            Rooms.AddFlags(number, RoomFlags.Renovating);
        }

        // 库存立刻少了这几间：不在这里重算的话，今天剩下的时间里前台还在
        // 按老容量接单，界面上的分母也还是旧的
        RefreshCapacityForHorizon();
        return true;
    }



    /// <summary>找一间还没复原的破败房。</summary>
    public bool TryFindRuinedRoom(out int roomNumber) =>
        Rooms.TryFindFirstInState(RoomSimState.Ruined, out roomNumber);

    // ── 破败房复原：派客房部清废与付费复原二选一 ───────────────────────────

    public bool CanReclaimRoom(int roomNumber) =>
        Rooms.Contains(roomNumber) && Rooms.At(roomNumber).state == RoomSimState.Ruined
        && !Clearing.IsClearing(roomNumber) && !Renovations.IsRenovating(roomNumber);

    // ── 破败房清理：只花人工的那条路 ────────────────────────────────────────

    /// <summary>指派清理一间破败房。**不花钱不花材料**——代价是占客房部的工时，
    /// 和今天的退房脏房抢同一批人手。这条路永远走得通，所以现金归零也锁不死玩家
    /// （同"胶带糊家具"一样的自救设计）。</summary>
    public bool TryStartJunkClearing(int roomNumber, out string reason)
    {
        reason = "";
        if (!Rooms.Contains(roomNumber)) { reason = "No such room."; return false; }
        if (Rooms.At(roomNumber).state != RoomSimState.Ruined)
        {
            reason = "Only derelict rooms need clearing out.";
            return false;
        }
        if (Renovations.IsRenovating(roomNumber))
        {
            reason = "That room is already a building site.";
            return false;
        }
        if (!Clearing.Begin(roomNumber))
        {
            reason = "Already being cleared out.";
            return false;
        }
        return true;
    }

    /// <summary>工作人员进屋干了一趟。清满了就把房间转成脏房——
    /// **沿用原有的破家具**（没有家具的房会现配一套继承货），于是它以 Old 档
    /// 进入正常循环：还得再打扫一次才可售，这一次由客房部照常处理。
    /// 返回 true 表示这一趟把房清完了（世界场景据此播完工动效）。</summary>
    public bool ApplyJunkClearingVisit(int roomNumber, int workUnits)
    {
        if (!Rooms.Contains(roomNumber) || Rooms.At(roomNumber).state != RoomSimState.Ruined
            || Renovations.IsRenovating(roomNumber)) return false;
        if (!Clearing.ApplyVisit(roomNumber, workUnits)) return false;

        Rooms.SetState(roomNumber, RoomSimState.Dirty);
        if (Furniture.InRoom(roomNumber).Count == 0)
        {
            // Ten rooms under one roof. The same previous owner maintained
            // the old beds and baths, even in the four rooms closed to guests.
            float newness = 0.05f + (float)_rng.NextDouble() * 0.10f;
            float health = 0.2f + (float)_rng.NextDouble() * 0.3f;
            float care = Scale == HotelScale.LaneInn ? HotelGrowth.InheritedCare : 0f;
            Furniture.FurnishDerelictRoom(roomNumber, newness + care, health + care);
        }
        Journey.RestoreRoom(roomNumber);
        RoomTier previous = Rooms.At(roomNumber).tier;
        SetPriceBand(roomNumber, RoomTier.Old);       // 交付垫底就只配挂 Old（M-C2 的规矩）

        RecordHandover(roomNumber, previous);
        // 这间房刚从"破败"变回库存——**多出来的容量也要立刻算进去**。
        // 只处理"减少"不处理"增加"，玩家清完房会发现今晚还是卖不出去
        RefreshCapacityForHorizon();
        return true;
    }

    /// <summary>放弃清理（进度一并丢掉——半途而废就是白干）。</summary>
    public bool CancelJunkClearing(int roomNumber) => Clearing.Cancel(roomNumber);

    /// <summary>正在清理的房号，进度高的在前（工作人员先把快完的干完）。</summary>
    public List<int> RoomsBeingCleared() => Clearing.RoomsByProgress();

    /// <summary>能指派清理的破败房号（还没在清、也没在装修的）。</summary>
    public List<int> RoomsNeedingClearing(int max) => ReclaimableRooms(max);

    /// <summary>能开工复原的破败房号。</summary>
    public List<int> ReclaimableRooms(int max)
    {
        var result = new List<int>();
        for (int i = 0; i < Rooms.Count && result.Count < max; i++)
        {
            RoomRecord room = Rooms.Peek(i);
            if (!CanReclaimRoom(room.number)) continue;
            result.Add(room.number);
        }
        return result;
    }

    /// <summary>某批破败房按某方案复原的报价（UI 展示批量折扣）。</summary>
    public int QuoteReclaim(ReclaimPlanKind kind, int roomCount)
    {
        var plan = RestorationTerms(kind);
        return WorkshopPrice(plan.cashPerRoom, roomCount, ReclaimPricing.CashCostFor(plan, roomCount));
    }

    /// <summary>开工复原破败房。房间保持 Ruined（施工中依然不可售），
    /// 交付时装家具。巷口加急修旧包含整备，其他方案由客房部打扫。
    /// 现金或材料不够则整单失败，不做部分成交（与装修同一规矩）。</summary>
    public bool TryStartReclaim(ReclaimPlanKind kind, IList<int> roomNumbers, out string reason,
                                bool relistOnCompletion = false, bool buyMissing = false)
    {
        reason = "";
        if (roomNumbers == null || roomNumbers.Count == 0) { reason = "Pick some rooms first."; return false; }

        var plan = RestorationTerms(kind);
        var eligible = new List<int>();
        foreach (int number in roomNumbers)
        {
            if (!CanReclaimRoom(number)) continue;
            if (!eligible.Contains(number)) eligible.Add(number);
        }
        if (eligible.Count == 0) { reason = "No derelict rooms available to work on."; return false; }

        int cash = QuoteReclaim(kind, eligible.Count);
        int materials = ReclaimPricing.MaterialCostFor(plan, eligible.Count);

        if (!TryFundWork(cash, materials, buyMissing, out int invoice, out reason)) return false;
        int due = WorkshopDue(kind, eligible.Count);
        Renovations.EnqueueReclaim(plan, eligible, relistOnCompletion, invoice);
        if (due > 0) Renovations.JobFor(eligible[0]).ScheduleWorkshop(due, Clock.CurrentMinute);
        return true;
    }

    /// <summary>按工单交付。只有加急修旧由街坊工坊负责清洁验收。</summary>
    private void CompleteReclaim(SimRenovationJob job, bool daytime = false)
    {
        var plan = RestorationTerms(job.reclaimKind);
        for (int r = 0; r < job.roomNumbers.Count; r++)
        {
            int number = job.roomNumbers[r];
            if (!Rooms.Contains(number)) continue;

            if (plan.keepsOldFurniture)
            {
                // 请维修工把原来的破家具修到能用：健康度回满，**崭新度一点不回**
                // （"维修不能动崭新度"是铁律）。所以这条路交付垫底，只配挂 Old。
                if (Furniture.InRoom(number).Count == 0)
                {
                    float care = job.Express || Scale == HotelScale.LaneInn ? HotelGrowth.InheritedCare : 0f;
                    Furniture.FurnishDerelictRoom(number, DerelictNewnessFloor + care, health: 1f);
                }
                else
                    Furniture.ReviveRoomHealth(number);
            }
            else if (plan.fitsOptionalSlots)
            {
                Furniture.ReplaceRoomWithTopTier(number);      // 全套换新，够挂 Better
            }
            else
            {
                Furniture.FurnishWithNewRequired(number);      // 新床 + 新卫浴，够挂 Basic
            }

            Journey.RestoreRoom(number);
            if (Refurnishes(job.reclaimKind)) Journey.RenovateRoom(number);
            RoomTier previous = Rooms.At(number).tier;
            ApplyHandoverRate(job, number);
            RecordHandover(number, previous, job, r, daytime);
            Rooms.RemoveFlags(number, RoomFlags.Renovating);
            Rooms.TryUnlockRuinedRoom(number);
            if (job.Express && Rooms.At(number).state == RoomSimState.Dirty
                && Furniture.RequiredFurnitureWorking(number))
                Rooms.SetState(number, RoomSimState.Ready);
        }
    }

    /// <summary>修旧家具那条路给出的崭新度（就是继承破家具的水平——它本来就是这个房里的旧东西）。</summary>
    private const float DerelictNewnessFloor = 0.10f;

    /// <summary>可以翻新的房号。挂牌由玩家决定，不能用挂牌档推断是否需要翻新。</summary>
    public List<int> RenovatableRooms(RenovationPlanKind kind, int max)
    {
        var result = new List<int>();
        for (int i = 0; i < Rooms.Count && result.Count < max; i++)
        {
            RoomRecord room = Rooms.Peek(i);
            if (!CanRenovateRoom(room.number, kind)) continue;
            result.Add(room.number);
        }
        return result;
    }

    /// <summary>这个方案对这间房还有没有意义（避免白花钱）。</summary>
    private bool RenovationWouldHelp(RenovationPlanKind kind, int roomNumber)
    {
        var items = Furniture.InRoom(roomNumber);
        if (items.Count == 0) return true;             // 空房：装了才有家具

        switch (kind)
        {
            case RenovationPlanKind.Economy:
                return Furniture.AverageNewness(roomNumber) < 0.95f;   // 还有崭新度可翻
            case RenovationPlanKind.Standard:
                for (int i = 0; i < items.Count; i++)
                {
                    FurnitureKind k = FurnitureCatalog.Get(items[i].kindId);
                    if (k.IsRequired && FurnitureCatalog.UpgradedRequiredKind(items[i].kindId) != items[i].kindId)
                        return true;                                    // 必备家具还能升
                }
                return Furniture.AverageNewness(roomNumber) < 0.95f;
            default: // Luxury
                return Furniture.DeliveredQuality(roomNumber) < 0.99f;  // 还没到顶配
        }
    }

    /// <summary>买材料。</summary>
    /// <summary>买材料。**仓库装不下就一份也不收、一分钱也不扣**——
    /// 部分收货会让玩家付了 10 份的钱只拿到 3 份，那是最难被原谅的一种"惩罚"。
    /// UI 该先问 `Warehouse.UnitsThatFit` 把能买的份数告诉玩家（见 MaterialsThatFit）。</summary>
    public bool TryBuyMaterials(int units)
    {
        if (units <= 0) return true;
        if (Warehouse.UnitsThatFit(Materials.Stock, units) < units) return false;
        int price = Materials.PriceFor(units);
        if (!TrySpendCash(price)) return false;
        Materials.Add(units);
        return true;
    }

    /// <summary>这一批里仓库还能收下几份（UI 用它把话说清楚：
    /// "仓库只剩 3 格" 而不是干巴巴一句失败）。</summary>
    public int MaterialsThatFit(int wantedUnits) =>
        Warehouse.UnitsThatFit(Materials.Stock, wantedUnits);

    /// <summary>仓库满了吗（顶栏据此变红）。</summary>
    public bool WarehouseIsFull => Warehouse.IsFullAt(Materials.Stock);

    /// <summary>仓库还剩几格（不设上限时返回 -1，UI 据此不显示分数）。</summary>
    public int WarehouseSpaceLeft =>
        Warehouse.HasLimit ? Warehouse.SpaceLeftWith(Materials.Stock) : -1;

    // ── 一天开始 ─────────────────────────────────────────────────────────────

    /// <summary>开门：排班落表 → 退房潮 → 掷今日客量。</summary>
    /// <summary>开新的一天。loanPaymentWasDue：昨天有没有一笔该还的贷款
    /// （有债务就算有；玩家在晨报上没按还款键就记一次逾期）。</summary>
    public void BeginDay(bool loanPaymentWasDue = false)
    {
        // 先收口昨天的两笔账：发薪日拖着没付 = 欠薪，该还没还 = 逾期。
        // 必须在 Shifts.ApplyTo 之前——士气影响今天的产能。
        Inspection.closed = true;
        SettleYesterdaysBills(loanPaymentWasDue);
        if (Special.day != Clock.CurrentDay) Special = default;
        if (TodaysVisit.day != Clock.CurrentDay) TodaysVisit = default;

        Shifts.ApplyTo(Staff);
        Pipeline.BeginDay();        // 清空"今日已清洁间数"

        // 先清零再跑退房潮——顺序反了会把刚结算的房费当场抹掉（踩过）。
        // 语义：晨间退房收的是昨夜的房费，计入**今天**的日结。
        _grossIncomeToday = 0;
        _roomIncomeToday = 0;
        _miscIncomeToday = 0;
        _commissionToday = 0;
        ArrivalsCheckedInToday = 0;
        ArrivalsTurnedAwayToday = 0;
        _arrivalsReleasedToday = 0;
        _deskQueue.Clear();
        _pendingArrivals.Clear();
        _deskCredit = 0d;
        PeakCheckInWaitToday = 0;
        TotalCheckInWaitToday = 0;
        FlawedStaysToday = 0;
        ReservationArrivalsToday = 0;
        WalkInArrivalsToday = 0;
        NoShowsToday = 0;
        NightCheckInsToday = 0;
        NightLockedOutToday = 0;
        OverbookingsToday = 0;
        OverbookingsUpgradedToday = 0;
        OverbookingsCompensatedToday = 0;
        OverbookingsWalkedToday = 0;
        OverbookingCompensationToday = 0;
        TapedTodayCount = 0;

        // 声誉明细清零：晨报显示的是昨日累计的账（玩家点"开门营业"才走到这里，
        // 报告已经看完了）。退房潮已挪到 SettleDay（打烊结账），这里不再跑。
        Breakdown.Reset();

        RefundsApprovedToday = 0;
        RefundsRejectedToday = 0;

        RunBookingMorning();
        BuildTodaysArrivalQueue();
        ArrivalsPlannedToday = _pendingArrivals.Count;
    }

    // ── 预订流（架构 §B.4） ───────────────────────────────────────────────────
    //
    // 晨间顺序是有讲究的，换一步就出错：
    //   ① 按房态重算未来每天的容量（装修 Block 会让已卖出的间夜变成超售）
    //   ② 对未来的单掷取消骰（先取消再接新单，否则刚取消腾出的位当天用不上）
    //   ③ 生成新订单（第一个早晨铺满整个视野，之后只填刚进入视野的那天）
    //   ④ 按簿子**全量重算**日历需求（增量维护漏一处就永久对不上账）

    private void RunBookingMorning()
    {
        int today = Clock.CurrentDay;

        Calendar.PruneBefore(today);
        // 归档留几天缓冲：晨报要列"昨天住完的客人"，当天住完当天就删的话，
        // 退房潮刚结算完的单在同一次 BeginDay 里就被抹掉，界面和测试都看不见它。
        Bookings.PruneCompletedBefore(today - CompletedBookingGraceDays);
        RefreshCapacityForHorizon();

        CancellationsToday = Bookings.RollCancellations(today, _rng.NextDouble).Count;
        Bookings.RebuildCalendarDemand(Calendar);

        BookingsDeclinedToday = 0;
        if (!_horizonSeeded)
        {
            // 开局：整个视野一次铺开。不铺的话第一天没人订过房 = 空店开门
            for (int d = today; d < today + BookingGenerator.HorizonDays; d++) GenerateBookingsFor(d);
            _horizonSeeded = true;
        }
        else
        {
            GenerateBookingsFor(today + BookingGenerator.HorizonDays - 1);
        }
    }

    /// <summary>重算未来每天每档的可售房量。**是设置不是扣减**——
    /// 装修中的房在完工日之前不计入容量，于是已卖出的间夜自然把 remaining 压成负数。
    ///
    /// 铺的天数要比预订视野多出 MaxNights：视野最后一天的连住单会伸到视野之外，
    /// 那些天若没有容量（=0），CanAccept 会把所有连住单拒掉。
    ///
    /// **纯函数、幂等**：只看房态和"还要封几天"，不碰需求。所以任何时候
    /// 多算一次都安全，而"改了库存之后立刻算一次"是玩家能不能相信界面的关键——
    /// 原本它只在每天早晨跑一次，于是玩家中午点了装修，顶栏整天还把那间房
    /// 算作可卖（新加的入住日历会当场把这个谎言显示出来）。</summary>
    public void RefreshCapacityForHorizon()
    {
        int today = Clock.CurrentDay;
        var perBand = new int[3];
        int daysToCover = BookingGenerator.HorizonDays + BookingGenerator.MaxNights;

        for (int offset = 0; offset < daysToCover; offset++)
        {
            int day = today + offset;
            perBand[0] = perBand[1] = perBand[2] = 0;

            for (int i = 0; i < Rooms.Count; i++)
            {
                RoomRecord room = Rooms.Peek(i);
                if (room.state == RoomSimState.Ruined) continue;      // 没解锁的房不是库存

                // 装修中的房：完工那天才回到库存（施工队还剩几天是已知的）
                int blockedDays = Renovations.DaysRemainingFor(room.number);
                if (blockedDays > offset) continue;

                perBand[(int)room.tier]++;
            }

            Calendar.SetCapacity(day, RoomTier.Old, perBand[0]);
            Calendar.SetCapacity(day, RoomTier.Basic, perBand[1]);
            Calendar.SetCapacity(day, RoomTier.Better, perBand[2]);
        }
    }

    /// <summary>未来视野内**已经订满**的那些晚（按日号升序）。
    ///
    /// 玩家实测困惑："UI 看是可售有几个，但是结算的时候说没房可卖。"
    /// 两个数字说的不是一回事——顶栏的"可售"是**今天**的 Ready 间数，
    /// 而拒单说的是**未来某一晚**的间夜库存卖光了。实测那一局：今天可售 4 间，
    /// 而第 6、7 晚的剩余是 0，所以 6 张单被拒得完全正确。
    /// 措辞不点明是哪几晚，玩家只会以为这两个数字互相矛盾。</summary>
    public List<int> FullyBookedNights()
    {
        var nights = new List<int>();
        var bands = OfferedBands();
        if (bands.Count == 0) return nights;

        int today = Clock.CurrentDay;
        for (int offset = 0; offset < BookingGenerator.HorizonDays; offset++)
        {
            int day = today + offset;
            if (NightIsSoldOut(day, bands)) nights.Add(day);
        }
        return nights;
    }

    /// <summary>这一晚一间都接不了了。**拒单提示和日历共用这一个判据**——
    /// 各算一遍就会出现"日历说还有房、下单却被拒"的自相矛盾。</summary>
    private bool NightIsSoldOut(int day, List<RoomTier> bands)
    {
        for (int i = 0; i < bands.Count; i++)
            if (Calendar.RemainingOn(day, bands[i]) > 0) return false;
        return true;
    }

    /// <summary>某一晚的入住情况——玩家点名要的"卖了 6 间 / 总共 10 间"。
    ///
    /// **今晚和未来的分子不是同一个口径**，这不是偷懒而是事实：
    ///   · 今晚 = 在住间数（含上门客、含昨天住进来的连住客）+ 今天还没到店的预订。
    ///     也就是"今晚会有人睡在里面的房间数"，玩家抬头看大堂能数出来的那个数。
    ///   · 未来 = 那一晚已经卖掉的间夜（预订簿）。上门客还没走进门，
    ///     未来那一格不可能包含他们——写成包含就是在骗玩家。
    ///
    /// 分母两者相同：那一天的库存容量（非破败、且当天不在装修中）。
    /// 刻意**不用**"此刻 Ready 的间数"——那个数一天之内会随打扫/入住上下跳，
    /// 玩家会看到分母自己在动，比没有这个数字更糟。</summary>
    public NightOccupancy OccupancyForNight(int day)
    {
        var bands = OfferedBands();
        int capacity = Calendar.CapacityOn(day, RoomTier.Old)
                     + Calendar.CapacityOn(day, RoomTier.Basic)
                     + Calendar.CapacityOn(day, RoomTier.Better);

        bool tonight = day == Clock.CurrentDay;
        int sold;
        if (tonight)
        {
            // 在住的房 + 今天还会住进来的预订。check-in 会把预订从 Booked 翻成
            // CheckedIn，而 ArrivalsFor 只收 Booked，所以两边不会把同一个人算两次
            sold = ActiveStayCount + Bookings.ArrivalsFor(day).Count;
        }
        else
        {
            sold = Calendar.DemandOn(day, RoomTier.Old)
                 + Calendar.DemandOn(day, RoomTier.Basic)
                 + Calendar.DemandOn(day, RoomTier.Better);
        }

        return new NightOccupancy(day, sold, capacity, tonight,
                                  bands.Count > 0 && NightIsSoldOut(day, bands));
    }

    /// <summary>今晚起连续几晚的入住日历（玩家要求："未来给我搞成一个日历UI，
    /// 每天都是已售/全部这样显示"）。超出预订视野的天数不返回——
    /// 那些天还没铺容量，会显示成假的 0/0。</summary>
    public List<NightOccupancy> OccupancyCalendar(int days = OccupancyBoard.DefaultDays)
    {
        var list = new List<NightOccupancy>();
        int reachable = days < BookingGenerator.HorizonDays ? days : BookingGenerator.HorizonDays;
        for (int offset = 0; offset < reachable; offset++)
            list.Add(OccupancyForNight(Clock.CurrentDay + offset));
        return list;
    }

    /// <summary>酒店实际挂出来的档位（客人只能订这些）。</summary>
    private List<RoomTier> OfferedBands()
    {
        var bands = new List<RoomTier>(3);
        bool old = false, basic = false, better = false;
        for (int i = 0; i < Rooms.Count; i++)
        {
            RoomRecord room = Rooms.Peek(i);
            if (room.state == RoomSimState.Ruined) continue;
            if (room.tier == RoomTier.Old) old = true;
            else if (room.tier == RoomTier.Basic) basic = true;
            else better = true;
        }
        if (old) bands.Add(RoomTier.Old);
        if (basic) bands.Add(RoomTier.Basic);
        if (better) bands.Add(RoomTier.Better);
        return bands;
    }

    // A single new Basic room must not hide six honest Old rooms from search.
    // This is an inquiry, never a downgrade of a reservation already sold.
    // Keep the dates, segment and channel. Never upsell or split a stay.
    public bool TryQuoteAvailableBand(BookingIntent intent, out RoomTier band)
    {
        band = intent.tier;
        if (Calendar.CanAccept(intent.arrivalDay, intent.nights, band, OverbookingAllowance)) return true;
        if (!HotelGrowth.IsCampaign(Scale)) return false;
        for (int i = (int)intent.tier - 1; i >= 0; --i)
        {
            var other = (RoomTier)i;
            if (!Calendar.CanAccept(intent.arrivalDay, intent.nights, other)) continue;
            band = other;
            return true;
        }
        return false;
    }

    /// <summary>给未来日生成订单。所有可选档均无库存时记进 BookingsDeclinedToday。</summary>
    private void GenerateBookingsFor(int targetDay)
    {
        bool weekend = PricingPolicy.IsWeekend(targetDay);
        float ratio = Pricing.PriceRatioFor(targetDay);

        // 需求乘数用**实际交付水平**（家具装饰度），不是挂牌档——
        // 否则玩家把全店改标 Better 就能凭空拉来客人。
        int demand = DemandModel.ArrivalsFor(DemandCfg, Rooms.OpenRoomCount, Reputation.Stars,
                                             ratio, weekend, _rng.NextDouble(),
                                             AverageDeliveredQuality());

        var mix = DemandModel.SegmentMixFor(ratio, weekend);
        var bands = OfferedBands();
        var intents = BookingGenerator.IntentsFor(targetDay, BookingGenerator.AdvanceDemandFor(demand),
                                                  mix, bands, _rng.NextDouble);
        bool openingWeek = Scale == HotelScale.LaneInn && targetDay <= 7
            && Pricing.TemplateFor(targetDay) != PriceTemplate.Squeeze;
        bool hasVipBooking = false;

        for (int i = 0; i < intents.Count; i++)
        {
            BookingIntent intent = intents[i];
            // Leave one premium enquiry on the books. At ordinary opening
            // rates a local traveller fills the other enquiries. No rerolls,
            // date changes or edits to an existing guest's reservation.
            if (openingWeek && hasVipBooking && intent.segment == GuestSegment.Vip)
            {
                var local = intent.nights == 1 ? GuestSegment.Budget : GuestSegment.Business;
                intent = new BookingIntent(intent.channelId, intent.arrivalDay, intent.nights,
                    BookingGenerator.PreferredBandFor(local, bands), local);
            }
            if (!TryQuoteAvailableBand(intent, out RoomTier chosen))
            {
                BookingsDeclinedToday++;   // 满房 = 拒单，钱从指缝漏走（该开新房了）
                continue;
            }

            // 房价在下单当时锁定：之后调价不影响已售出的单（这才是"提前定价"的意义）
            int locked = Pricing.PriceFor(intent.arrivalDay, chosen);
            Bookings.Add(intent.channelId, intent.arrivalDay, intent.nights, chosen, locked,
                         intent.segment, bookedOnDay: Clock.CurrentDay);
            if (intent.segment == GuestSegment.Vip) hasVipBooking = true;
            Calendar.Reserve(intent.arrivalDay, intent.nights, chosen);
        }
    }

    /// <summary>今日到店队列 = 今日预订（打乱前先按单号，稳定可复现）+ walk-in 补足。</summary>
    private void BuildTodaysArrivalQueue()
    {
        int today = Clock.CurrentDay;
        var arrivals = Bookings.ArrivalsFor(today);
        for (int i = 0; i < arrivals.Count; i++) _pendingArrivals.Enqueue(arrivals[i].id);
        ReservationArrivalsToday = arrivals.Count;

        // walk-in 是剩余需求流：按今日总需求的 20% 折算，与预订无关地另算一次
        bool weekend = PricingPolicy.IsWeekend(today);
        float ratio = Pricing.PriceRatioFor(today);
        int demandToday = DemandModel.ArrivalsFor(DemandCfg, Rooms.OpenRoomCount, Reputation.Stars,
                                                  ratio, weekend, _rng.NextDouble(),
                                                  AverageDeliveredQuality());
        WalkInArrivalsToday = BookingGenerator.WalkInDemandFor(demandToday);
        for (int i = 0; i < WalkInArrivalsToday; i++) _pendingArrivals.Enqueue(0);
    }

    /// <summary>晨间退房潮：结算房费与满意度，房间变脏（客群决定额外清洁负担）。
    ///
    /// **连住客不退房**：一张 n 晚的单在日历上占了 n 个间夜，房间也必须真的被占住 n 天，
    /// 否则库存说"占着"而房态说"空着"，超售检测立刻失去意义。
    /// 房费按晚计（住一晚收一晚），满意度与家具磨损同样按晚发生——
    /// 派对客住三晚就把家具磨三次，这是连住的真代价。</summary>
    private void RunCheckoutWave()
    {
        _checkoutsToday = 0;
        _lastRoomBills.Clear();
        if (_stays.Count == 0) return;

        var occupied = new List<int>(_stays.Keys);
        foreach (int roomNumber in occupied)
        {
            if (!Rooms.Contains(roomNumber)) continue;
            Stay stay = _stays[roomNumber];

            // 昨夜这一晚：照收房费、照记评价、照磨家具
            var bill = PriceNight(stay, roomNumber, true);
            _lastRoomBills.Add(bill);
            float satisfaction = bill.satisfaction;
            int paid = bill.paid;
            BookRoomRevenue(bill);
            RecordGroupBill(stay, bill);
            RecordRecommendation(bill);
            if (PersonalDesk.day == Clock.CurrentDay && PersonalDesk.bookings.Contains(stay.reservationId))
                PersonalDesk.paid += paid;
            RecordPostcardNight(roomNumber, stay, paid, satisfaction);
            MaybeRequestRefund(roomNumber, stay, paid);

            // VIP 的评价权重更高：多记一次样本（"差评更致命"的最简实现）
            for (int vote = 0; vote < bill.ReviewWeight; vote++)
                Reputation.RecordGuest(satisfaction);

            // 家具按这一晚磨一次（客群倍率：派对客把家具用得最狠）
            Furniture.ApplyGuestNight(roomNumber, GuestSegmentProfile.For(stay.segment).extraCleaningLoad);

            ++stay.nightsBilled;
            stay.nightsLeft--;
            if (stay.nightsLeft > 0)
            {
                // 还要续住：房间继续 Occupied，不进清洁池（今天也没有这间房可卖）
                _stays[roomNumber] = stay;
                continue;
            }

            if (stay.reservationId > 0) Bookings.Complete(stay.reservationId);
            Rooms.SetState(roomNumber, RoomSimState.Dirty);
            ref RoomRecord room = ref Rooms.At(roomNumber);
            room.occupantResvId = 0;

            _stays.Remove(roomNumber);
            _checkoutsToday++;
        }
    }

    /// <summary>满意度：每一项都是一根设计好的杠杆。</summary>
    /// <summary>满意度：每一项都是一根设计好的杠杆，**并且每一项都记进当日明细**。
    /// 以前这些项算完就扔，玩家只看到星级上下动却不知道原因（试玩原话："没玩明白"）。</summary>
    private RoomNightBill PriceNight(Stay stay, int roomNumber, bool record, int? previewService = null)
    {
        float priceExpectation = -DemandModel.ExpectationPenalty(stay.priceRatio);
        float bandVsDelivered = DemandModel.PriceBandSatisfactionDelta(stay.delivered, stay.band);
        float segmentStandards = -DemandModel.SegmentDisappointment(stay.segment, stay.delivered);
        int billedWait = stay.nightsBilled > 0 ? 0 : stay.waitMinutes;
        float queueWait = -DemandModel.WaitSatisfactionPenalty(stay.segment, billedWait, DeskGraceMinutes);
        float appeal = DemandModel.AppealBonus(Furniture.SegmentAppeal(roomNumber, stay.segment));
        float flawed = stay.flawedRoom ? -FlawedRoomPenalty : 0f;

        float amenities = AmenityBonus(stay.segment);
        bool matched = PersonalDesk.day == Clock.CurrentDay && PersonalDesk.favourites.Contains(stay.reservationId);
        if (record)
        {
            Breakdown.Add(ReputationCause.PriceExpectation, priceExpectation);
            Breakdown.Add(ReputationCause.BandVsDelivered, bandVsDelivered);
            Breakdown.Add(ReputationCause.SegmentStandards, segmentStandards);
            Breakdown.Add(ReputationCause.QueueWait, queueWait);
            Breakdown.Add(ReputationCause.FurnitureAppeal, appeal);
            if (stay.flawedRoom) Breakdown.Add(ReputationCause.FlawedRoom, flawed);
            if (amenities > 0) Breakdown.Add(ReputationCause.FacilityComfort, amenities);
            if (matched) Breakdown.Add(ReputationCause.PersonalService, .08f);
        }
        float sat = (matched ? .08f : 0) + amenities + 1f + priceExpectation + bandVsDelivered + segmentStandards
                       + queueWait + appeal + flawed;
        float satisfaction = SimMath.Clamp(sat, ReputationLedger.MinSatisfaction, ReputationLedger.MaxSatisfaction);
        // Show the same sequence on the receipt for every stay. First price
        // the incident, then recover part of any remaining loss with a visit.
        int points = previewService ?? (LastService.day==Clock.CurrentDay && LastService.Includes(roomNumber)
            ? LastService.points : 0);
        int serviceNet = 0;
        float serviceScore = 0;
        if (points != 0)
        {
            float revised = SimMath.Clamp(satisfaction + SimMath.Clamp(points,-3,3)*.045f,
                ReputationLedger.MinSatisfaction, ReputationLedger.MaxSatisfaction);
            serviceScore = revised - satisfaction;
            int before = SimMath.RoundToInt(stay.nightlyRate * satisfaction);
            int after = SimMath.RoundToInt(stay.nightlyRate * revised);
            serviceNet = after - ChannelFee(after, stay.channelId) - (before - ChannelFee(before, stay.channelId));
            satisfaction = revised;
            if (record) Breakdown.Add(ReputationCause.ServiceResponse, serviceScore);
        }
        int beforeVisit = 0, priorFees = 0;
        float priorRating = 0;
        GuestVisit visit = default;
        if (stay.visit.day == Clock.CurrentDay && stay.visit.room == roomNumber)
        {
            visit = stay.visit;
            priorRating = satisfaction;
            beforeVisit = SimMath.RoundToInt(stay.nightlyRate * satisfaction);
            priorFees = ChannelFee(beforeVisit, stay.channelId);
            float boost = ComfortBoost(satisfaction,visit.Matched);
            satisfaction += boost;
            if (record) Breakdown.Add(ReputationCause.GuestVisit, boost);
        }
        int paid = SimMath.RoundToInt(stay.nightlyRate * satisfaction);
        // A single primary reason keeps the statement readable. It describes
        // the direction of the actual change, never a precise dollar split
        // across factors, which would be misleading after clamping/rounding.
        bool gain = paid > stay.nightlyRate;
        float strongest = 0;
        ReputationCause main = ReputationCause.BandVsDelivered;
        void Compare(ReputationCause cause, float delta)
        {
            if ((gain ? delta > strongest : delta < strongest))
            {
                strongest = delta;
                main = cause;
            }
        }
        Compare(ReputationCause.PriceExpectation, priceExpectation);
        Compare(ReputationCause.BandVsDelivered, bandVsDelivered);
        Compare(ReputationCause.SegmentStandards, segmentStandards);
        Compare(ReputationCause.QueueWait, queueWait);
        Compare(ReputationCause.FurnitureAppeal, appeal);
        Compare(ReputationCause.FlawedRoom, flawed);
        Compare(ReputationCause.FacilityComfort, amenities);
        if (matched) Compare(ReputationCause.PersonalService, .08f);
        Compare(ReputationCause.ServiceResponse, serviceScore);
        return new RoomNightBill {
            day = Clock.CurrentDay, room = roomNumber, locked = stay.nightlyRate, paid = paid,
            commission = ChannelFee(paid, stay.channelId), channel = stay.channelId, waitMinutes = billedWait,
            waitGrace = DeskGraceMinutes, night = stay.nightsBilled + 1,
            band = stay.band, bandRecorded = true,
            fromReview = stay.reservationId > 0 && Recommendations.arrivalDay == Clock.CurrentDay
                && Recommendations.ticket == stay.reservationId && Recommendations.room == roomNumber,
            groupArrival = Group.Includes(stay.reservationId) ? Group.arrival : 0,
            specialListPrice = stay.specialListPrice, visit = visit,
            serviceScore = serviceScore, serviceNet = serviceNet,
            beforeVisit = beforeVisit, priorFees = priorFees, satisfactionBeforeVisit = priorRating,
            segment = stay.segment, main = main, satisfaction = satisfaction, delivered = stay.delivered
        };
    }

    /// <summary>虚报价的代价：交付远低于挂牌 → 按概率生成退款申请。</summary>
    private void MaybeRequestRefund(int roomNumber, Stay stay, int paid)
    {
        double chance = DemandModel.RefundChanceFor(stay.delivered, stay.band);
        if (chance <= 0d || _rng.NextDouble() >= chance) return;

        float gap = stay.delivered - DemandModel.ExpectedQualityOf(stay.band);
        _refunds.Add(new RefundRequest
        {
            requestId = ++_nextRefundId,
            billedDay = Clock.CurrentDay,
            roomNumber = roomNumber,
            amount = paid,
            segment = stay.segment,
            gap = gap,
            line = RefundLineFor(stay.segment),
        });
    }

    private static string RefundLineFor(GuestSegment segment)
    {
        switch (segment)
        {
            case GuestSegment.Business: return "I book fifty nights a year. Not here, apparently. Refund.";
            case GuestSegment.Party: return "We've seen better. And we were not sober. Refund.";
            case GuestSegment.Vip: return "I have told people about this place. I will tell more. Refund.";
            default: return "I paid for a room, not an experience. Refund.";
        }
    }

    /// <summary>住进带瑕疵的房间（没经验房就上架）扣的满意度。</summary>
    public const float FlawedRoomPenalty = 0.22f;

    /// <summary>没有验房员时，清洁完直接上架的房有多大概率带瑕疵。</summary>
    public const double UninspectedFlawChance = 0.35d;

    // ── 每分钟 ───────────────────────────────────────────────────────────────

    /// <summary>推进一个游戏分钟（调用方负责先 Clock.TryConsumeTick）。</summary>
    public void StepMinute()
    {
        AdvanceWorkshop();
        Pipeline.StepMinute();
        RecordDesignInspections();
        ReceivePostcardGuest();
        StepArrivals();
        StepFrontDesk();
        ReceiveRecommendedGuest();
        UpdateEventVisitors();
    }

    // Read the very same release schedule as the front desk. An early key
    // or a cancelled reservation consumes its slot without moving other guests.
    private int ScheduledArrivalsAt(int minute)
    {
        int scheduled = ArrivalsPlannedToday - (Postcard.visitDay == Clock.CurrentDay ? 1 : 0)
            - (Recommendations.arrivalDay == Clock.CurrentDay ? 1 : 0);
        return SimMath.RoundToInt(scheduled * PhaseScheduler.CumulativeArrivalFractionAt(minute));
    }

    public readonly struct ArrivalPlan
    {
        public readonly int upcoming, waiting, shortOfRooms, nextMinute, dueByPeak;
        public int Remaining => upcoming + waiting + shortOfRooms;

        public ArrivalPlan(int upcoming, int waiting, int shortOfRooms, int nextMinute, int dueByPeak)
        {
            this.upcoming = upcoming;
            this.waiting = waiting;
            this.shortOfRooms = shortOfRooms;
            this.nextMinute = nextMinute;
            this.dueByPeak = dueByPeak;
        }
    }

    private int ReleaseMinuteFor(int slot)
    {
        int from = Clock.CurrentMinute, to = SimClock.DayEndMinute;
        while (from < to)
        {
            int mid = (from + to) / 2;
            if (ScheduledArrivalsAt(mid) < slot) from = mid + 1;
            else to = mid;
        }
        return from;
    }

    public ArrivalPlan ReadArrivalPlan(List<int> scheduledTimes = null)
    {
        scheduledTimes?.Clear();
        int upcoming = 0, waiting = 0, due = 0, next = -1, slot = _arrivalsReleasedToday;
        int atPeak = ScheduledArrivalsAt(PhaseScheduler.CheckInPeakStart);
        foreach (var entry in _deskQueue) if (IsDueArrival(entry.ticket)) ++waiting;
        foreach (var ticket in _pendingArrivals)
        {
            ++slot;
            if (!IsDueArrival(ticket)) continue;
            ++upcoming;
            if (slot <= atPeak) ++due;
            if (next >= 0 && scheduledTimes == null) continue;
            int from = ReleaseMinuteFor(slot);
            if (next < 0) next = from;
            scheduledTimes?.Add(from);
        }
        return new ArrivalPlan(upcoming, waiting, _overbookings.Count, next, due);
    }

    /// <summary>到店客按阶段权重滴入：入住高峰吃掉大头（PhaseScheduler.ArrivalWeightOf）。</summary>
    private void StepArrivals()
    {
        if (_pendingArrivals.Count == 0) return;

        // 按**累计目标**放人，不用逐分钟累加信用额：
        // 到这一分钟为止该来的人数 = 排定人数 × 累计比例，还差几个就放几个。
        // 累计式在日终构造上等于 100%，不依赖任何浮点容差——
        // 逐分钟累加的写法会停在 99.97%，把当天最后一位客人静默吞掉（实测踩到）。
        int shouldHaveArrived = ScheduledArrivalsAt(Clock.CurrentMinute);
        while (_arrivalsReleasedToday < shouldHaveArrived && _pendingArrivals.Count > 0)
        {
            int ticket = _pendingArrivals.Dequeue();
            if (IsDueArrival(ticket)) _deskQueue.Enqueue(new DeskArrival(ticket, Clock.CurrentMinute));
            _arrivalsReleasedToday++;
        }
    }

    /// <summary>前台每分钟消化队列。人手不足 → 队伍变长 → 等待时间变长 →
    /// 商务客满意度掉得最狠（服务压力咬客流压力的另一条边）。</summary>
    private void StepFrontDesk()
    {
        if (_deskQueue.Count <= 0)
        {
            _deskCredit = 0d;
            return;
        }

        PeakCheckInWaitToday = Math.Max(PeakCheckInWaitToday, DeskOldestWaitMinutes);
        float perHour = CurrentCheckInsPerHour;
        if (perHour <= 0f)
        {
            // 前台无人：队伍只会变长（前台空岗惩罚已在 v2 的 StaffFacilitySystem 里有先例）
            // 柜台中断后不保留“幽灵办理进度”，否则员工返岗时可能立刻把客人送进房间。
            _deskCredit = 0d;
            return;
        }

        _deskCredit += perHour / 60d;
        while (_deskCredit >= 1d && _deskQueue.Count > 0)
        {
            _deskCredit -= 1d;
            DeskArrival guest = _deskQueue.Dequeue();
            AdmitOneGuest(guest.ticket, WaitFor(guest));
        }
        if (_deskQueue.Count == 0) _deskCredit = 0d;
    }

    private bool IsDueArrival(int ticket)
    {
        if (ticket == 0) return true;
        Reservation r = Bookings.Find(ticket);
        return r != null && r.arrivalDay == Clock.CurrentDay && r.state == ReservationState.Booked;
    }

    private void RemoveCancelledArrival(int ticket)
    {
        // 尚未到店的票据按原时刻跳过，后面的客人不提前到店。
        if (_deskQueue.Count > 0 && _deskQueue.Peek().ticket == ticket) _deskCredit = 0d;
        for (int i = _deskQueue.Count; i > 0; i--)
        {
            var guest = _deskQueue.Dequeue();
            if (guest.ticket != ticket) _deskQueue.Enqueue(guest);
        }
        for (int i = _overbookings.Count - 1; i >= 0; i--)
            if (_overbookings[i].reservationId == ticket) _overbookings.RemoveAt(i);
    }

    private static int PhaseMinutesOf(SimDayPhase phase)
    {
        switch (phase)
        {
            case SimDayPhase.CheckoutPeak: return PhaseScheduler.MiddayStart - PhaseScheduler.CheckoutPeakStart;
            case SimDayPhase.Midday: return PhaseScheduler.CheckInPeakStart - PhaseScheduler.MiddayStart;
            case SimDayPhase.CheckInPeak: return PhaseScheduler.EveningStart - PhaseScheduler.CheckInPeakStart;
            case SimDayPhase.Evening: return PhaseScheduler.SettleStart - PhaseScheduler.EveningStart;
            default: return 0;
        }
    }

    /// <summary>办一位客人入住。ticket >0 = 预订单号，0 = walk-in。
    /// **两条流在这里合并**：都经 RoomMatcher 挑房，所以永远不会漂移成两套规则。</summary>
    private void AdmitOneGuest(int ticket, int waitMinutes, bool allowSpecial = true)
    {
        int day = Clock.CurrentDay;
        float ratio = Pricing.PriceRatioFor(day);

        Reservation reservation = ticket > 0 ? Bookings.Find(ticket) : null;
        if (ticket > 0 && (reservation == null || reservation.state != ReservationState.Booked))
            return;   // 单子在到店前被取消/已处理，队列里的票据作废

        GuestSegment segment;
        RoomTier wantedBand;
        if (reservation != null)
        {
            segment = reservation.segment;
            wantedBand = reservation.tier;      // 订单承诺的档位
        }
        else
        {
            var mix = DemandModel.SegmentMixFor(ratio, PricingPolicy.IsWeekend(day));
            segment = mix.Pick(_rng.NextDouble());
            if (allowSpecial && AdmitSpecial(segment, ratio, waitMinutes)) return;
            // walk-in 没订单，按客群期待去要一档（VIP 上门也会先问最好的房）
            wantedBand = BookingGenerator.PreferredBandFor(segment, OfferedBands());
        }

        if (!TryPickRoomFor(wantedBand, segment, out int roomNumber))
        {
            if (reservation == null)
            {
                // walk-in 没房就只能走：他没有预订，你也没承诺过什么
                ArrivalsTurnedAwayToday++;
                return;
            }

            // 有预订却没房 = 超售落地。**不当场赶人**，挂成待处置事件让玩家三选一。
            // 拖着不管到日结按"硬赶"处理并额外扣声誉（与退款链同一个规矩）。
            _overbookings.Add(new OverbookingIncident
            {
                incidentId = ++_nextOverbookingId,
                reservationId = reservation.id,
                bookedBand = reservation.tier,
                lockedPrice = reservation.lockedPrice,
                segment = segment,
                waitMinutes = waitMinutes,
                joinedMinute = Clock.CurrentMinute - waitMinutes,
            });
            OverbookingsToday++;
            return;
        }

        AdmitToReadyRoom(roomNumber, reservation, segment, ratio, waitMinutes);
    }

    // Price both an arrival preview and a real admission from the same inputs.
    // A preview never touches the room, the booking or the random stream.
    private Stay ArrivalStay(int roomNumber, Reservation reservation, GuestSegment segment,
        float ratio, int waitMinutes, int specialRate = 0, bool flawed = false)
    {
        int day = Clock.CurrentDay;
        RoomTier band = Rooms.At(roomNumber).tier;
        return new Stay
        {
            // 预订单用下单时锁定的价；walk-in 按今天的挂牌价
            nightlyRate = reservation != null ? reservation.lockedPrice
                : specialRate > 0 ? specialRate : Pricing.PriceFor(day, band),
            specialListPrice = specialRate > 0 ? Special.listed : 0,
            segment = segment,
            priceRatio = GroupPriceRatio(reservation?.id ?? 0, ratio),
            waitMinutes = waitMinutes,
            flawedRoom = flawed,
            delivered = Furniture.DeliveredQuality(roomNumber), // 家具决定实际交付
            band = band,
            reservationId = reservation != null ? reservation.id : 0,
            channelId = reservation != null ? reservation.channelId : BookingChannels.DirectId,
            nightsLeft = reservation != null ? reservation.nights : 1,   // walk-in 一律一晚
            checkInMinute = Clock.CurrentMinute,
        };
    }

    private void AdmitToReadyRoom(int roomNumber, Reservation reservation, GuestSegment segment,
        float ratio, int waitMinutes, int specialRate = 0)
    {
        RecordDesignInspection(roomNumber);
        // 没有验房员在班时清洁完直接上架 → 这间房有概率带瑕疵（"快"的代价）
        bool flawed = !ServiceCapacityModel.HasInspectorOnDuty(Staff)
                      && _rng.NextDouble() < UninspectedFlawChance;
        if (flawed) FlawedStaysToday++;
        TotalCheckInWaitToday += waitMinutes;

        Rooms.SetState(roomNumber, RoomSimState.Occupied);
        ref RoomRecord record = ref Rooms.At(roomNumber);
        record.occupantResvId = reservation != null ? reservation.id : 0;

        _stays[roomNumber] = ArrivalStay(roomNumber,reservation,segment,ratio,waitMinutes,specialRate,flawed);

        if (reservation != null) Bookings.CheckIn(reservation.id, roomNumber);
        ArrivalsCheckedInToday++;
        Journey.CheckIn();
        RecordPostcardArrival(roomNumber);
    }

    // ── 家具塌了会伤人（用户设计）────────────────────────────────────────────

    /// <summary>一天最多一起事故。**这是"记得住的事故"和"死亡螺旋"之间的那条线**——
    /// 一晚塌三张床赔三笔钱，玩家只会觉得游戏在惩罚他，而不是在讲一个故事。</summary>
    public const int MaxInjuriesPerDay = 1;

    /// <summary>赔偿 = 房价的这个倍数，再夹进上下限。用户要求"不要太狠"：
    /// 12 间房日毛收入约 $500，所以 $200-900 是"疼一到两天"而不是终局。</summary>
    /// 一开始设成 2 倍房价 / $200-900，被 FullSafebox_NeverBlocksPayroll 抓到：
    /// 12 间房的店日净利约 $268，一次事故就把当天的钱吃光，连带发不出工资——
    /// 那是"太狠"的定义。降到 1 倍房价 / $120-400：疼小半天，不动摇当天的运营。
    public const float InjuryCompensationRateFactor = 1f;
    public const int MinInjuryCompensation = 120;
    public const int MaxInjuryCompensation = 400;

    /// <summary>今晚有几起家具伤人事故（晨报读它）。</summary>
    public int InjuriesToday { get; private set; }

    /// <summary>今晚为事故赔了多少钱。</summary>
    public int InjuryCompensationToday { get; private set; }

    /// <summary>事故原话（晨报直接显示）。</summary>
    public string LastInjuryLine { get; private set; } = "";

    /// <summary>承重家具在健康度极低时会**塌**，把住在里面的客人压伤：
    /// 送医院 + 赔钱 + 差评，那件家具从此**修不动**（只能换新或先糊胶带顶着）。
    ///
    /// 这是"修一张破床只能修成一张能用的破床"的下游后果：一直修不换，
    /// 健康度上限就一直压在故障线以下，早晚会塌。经营良好的酒店
    /// （家具健康度在阈值之上）**永远见不到这套机制**。</summary>
    private void RollFurnitureCollapse()
    {
        InjuriesToday = 0;
        InjuryCompensationToday = 0;
        LastInjuryLine = "";
        if (_stays.Count == 0) return;

        foreach (var pair in _stays)
        {
            if (InjuriesToday >= MaxInjuriesPerDay) break;

            var items = Furniture.InRoom(pair.Key);
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.wrecked) continue;
                if (!FurnitureCatalog.TryGet(item.kindId, out FurnitureKind kind)) continue;
                if (!FurnitureCatalog.BearsWeight(kind.slot)) continue;

                // **只有被将就过的家具会塌**（修过或糊过胶带）。全新酒店开局那批
                // 破家具在玩家还没做任何决定之前就塌人，是在惩罚一个他没做过的选择；
                // 用户的原话也是"修好的床还是有塌陷的可能"——它是"修而不换"的后果。
                if (!item.patchedUp) continue;

                double chance = FurnitureWearModel.CollapseChancePerNight(item.health, item.taped);
                if (chance <= 0d || _accidentRng.NextDouble() >= chance) continue;

                WreckFurnitureAndInjureGuest(pair.Key, item, kind, pair.Value);
                break;
            }
        }
    }

    private void WreckFurnitureAndInjureGuest(int roomNumber, FurnitureInstance item,
                                              FurnitureKind kind, Stay stay)
    {
        item.wrecked = true;
        if (!item.IsFaulted) item.faultLineIndex = 0;   // 塌了当然算坏：房间要封
        item.taped = false;                            // 胶带跟着塌了

        InjuriesToday++;

        int claim = SimMath.Clamp(
            SimMath.RoundToInt(stay.nightlyRate * InjuryCompensationRateFactor),
            MinInjuryCompensation, MaxInjuryCompensation);

        // 赔偿从现金掏、不够动保险箱（同工资/还贷）。**赔不出来就赔口碑**：
        // 不能因为没钱把玩家卡死，也不能让他白赚一次事故。
        int paid = 0;
        int fromCash = claim < Cash ? claim : Cash;
        Cash -= fromCash;
        paid += fromCash;
        int remaining = claim - fromCash;
        if (remaining > 0) paid += Safebox.Withdraw(remaining);

        InjuryCompensationToday += paid;

        bool paidInFull = paid >= claim;
        Reputation.RecordGuest(paidInFull ? 0.6f : ReputationLedger.MinSatisfaction);
        Breakdown.Add(ReputationCause.GuestInjured, paidInFull ? -0.4f : -1f);

        LastInjuryLine = paidInFull
            ? "R" + roomNumber + ": the " + kind.name + " collapsed with a guest on it. "
              + "Ambulance, apologies, $" + paid + " settled."
            : "R" + roomNumber + ": the " + kind.name + " collapsed with a guest on it. "
              + "You could not cover the claim - that review will hurt.";
    }

    // ── 支付：玩家亲手按的两笔钱（用户要求）────────────────────────────────

    /// <summary>今天记上账的工资（晨报显示"今天欠下多少"）。</summary>
    public int WagesAccruedToday { get; private set; }

    /// <summary>昨天是不是发薪日（拖过去没付就要罚士气）。</summary>
    public bool PayrollWasDueToday => _payrollDay > 0 && Payroll.IsPaydayOn(_payrollDay);
    private int _payrollDay;
    private bool _arrearsRecorded;

    // A morning report displays the shift that just closed. The clock has
    // already advanced to tomorrow, including at a weekly payday boundary.
    public int PayrollDay => _payrollDay > 0 ? _payrollDay : Clock.CurrentDay;

    public void ResumeMorningPayroll()
    {
        if (_payrollDay == 0) _payrollDay = Math.Max(1, Clock.CurrentDay - 1);
    }

    /// <summary>上一次发工资付了多少（晨报回执）。</summary>
    public int WagesPaidLastTime { get; private set; }

    /// <summary>发工资：**从现金扣，不够就动保险箱**。
    ///
    /// 为什么允许动保险箱（这条不是偷懒，是修订版 3 定过的铁律）：
    /// 早期设计让工资只能从"玩家收取过的现金"里出，结果是①叙事荒唐——前台自己
    /// 收的钱不能拆开发薪？②留存自杀——离线几天回来全员士气归零集体离职。
    /// 所以按钮直接把箱子当收银台使。玩家照样亲手付、照样看见钱流走（这就是"肉疼"），
    /// 但**永远不会因为"忘了按收取"而欠薪**——欠薪只源于真实亏损。
    ///
    /// 真正的赌注在周付：钱留在手上六天，你可能已经拿它装修了，发薪日才发现凑不齐。</summary>
    public PayrollPayment PayWages()
    {
        int available = Cash + Safebox.Balance;
        PayrollPayment payment = Payroll.Pay(available, !_arrearsRecorded && Payroll.IsPaydayOn(PayrollDay));

        int remaining = payment.paid;
        int fromCash = remaining < Cash ? remaining : Cash;
        Cash -= fromCash;
        remaining -= fromCash;
        // 现金不够就从箱子里**按需**取——不整箱收上来，
        // 那会抢走玩家按下"收款"时数字跳动的那一刻（成就感的来源）
        if (remaining > 0) Safebox.Withdraw(remaining);

        if (payment.paid > 0 && _payrollDay > 0) Journal.Pay(_payrollDay, wages: payment.paid, fromSafe: remaining);
        WagesPaidLastTime = payment.paid;
        if (payment.moralePenalty > 0)
        {
            _arrearsRecorded = true;
            ApplyPayrollArrearsMorale(payment.moralePenalty);
        }
        return payment;
    }

    /// <summary>还贷：同样从现金扣、不够动保险箱。付了就不算逾期。
    /// 返回实还金额（调用方负责减少贷款余额——贷款账本在巡查层/原型层）。</summary>
    public int PayLoanInstallment(int amount)
    {
        if (amount <= 0) return 0;
        int available = Cash + Safebox.Balance;
        int paid = amount < available ? amount : available;
        if (paid <= 0) return 0;

        int fromCash = paid < Cash ? paid : Cash;
        Cash -= fromCash;
        int remaining = paid - fromCash;
        if (remaining > 0) Safebox.Withdraw(remaining);   // 同上：按需取，别清箱

        if (_payrollDay > 0) Journal.Pay(_payrollDay, loan: paid, fromSafe: remaining);
        Credit.RecordPayment();
        return paid;
    }

    /// <summary>新的一天开始时收口昨天的账：发薪日拖着没付 = 欠薪（罚士气），
    /// 该还的贷款没还 = 逾期（涨利率、掉评级）。
    /// **放在 BeginDay** 是因为玩家是在晨报上支付的——日结当时还没给他机会。</summary>
    private void SettleYesterdaysBills(bool loanPaymentWasDue)
    {
        if (PayrollWasDueToday && !_arrearsRecorded && Payroll.Owed > 0)
        {
            // 拖过了发薪日：按 Pay 的同一套规则算惩罚，但一分钱也没付
            PayrollPayment missed = Payroll.Pay(0, isPayday: true);
            if (missed.moralePenalty > 0) ApplyPayrollArrearsMorale(missed.moralePenalty);
        }
        _payrollDay = 0;
        _arrearsRecorded = false;

        Credit.CloseDay(loanPaymentWasDue);
    }

    /// <summary>欠薪的士气代价：按缺口天数摊到每个人头上。</summary>
    private void ApplyPayrollArrearsMorale(int penalty)
    {
        foreach (var entry in Staff.Entries)
            entry.member?.AdjustMorale(-penalty);
    }

    /// <summary>夜间前台：把打烊时还在排队的客人处理掉。
    ///
    /// 有夜班前台 → 通宵办入住（一人一夜有上限，见 NightDeskModel），
    ///              这些客人今夜就住进房间，房费明晚退房时才收。
    /// 没有夜班   → 客人对着锁着的门站到天亮：记差评、算劝走。
    ///              **比 no-show 更伤**——人家是真的到了门口没人理。</summary>
    private void RunNightDesk()
    {
        NightCheckInsToday = 0;
        NightLockedOutToday = 0;
        if (_deskQueue.Count == 0) return;

        int capacity = NightDeskModel.CapacityFor(Math.Min(ServiceCapacityModel.MaxDeskPosts,
            Shifts.NightCountOnDuty(Staff, StaffRole.Reception)));

        while (_deskQueue.Count > 0)
        {
            DeskArrival guest = _deskQueue.Dequeue();
            int ticket = guest.ticket;
            if (!IsDueArrival(ticket)) continue;

            if (capacity > 0)
            {
                capacity--;
                int before = ArrivalsCheckedInToday;
                // 夜班在打烊时接手。已实际排了多久，就按多久记。
                AdmitOneGuest(ticket, WaitFor(guest), allowSpecial: false);
                if (ArrivalsCheckedInToday > before)
                {
                    NightCheckInsToday++;
                    Reputation.RecordGuest(1f);   // 深夜有人接待，这本身就是好体验
                    Breakdown.Add(ReputationCause.NightDeskSaved, 0f);
                    continue;
                }
                // 夜间新产生的超售没有手动决策窗口，仅拒单一次，不追加忽视惩罚。
                if (ticket > 0 && _overbookings.Count > 0)
                    TryResolveOverbooking(_nextOverbookingId, OverbookingResolution.WalkAway, out _);
                continue;
            }

            // 没人值夜（或夜班也忙不过来）：吃一记差评
            if (ticket > 0) Bookings.MarkTurnedAway(ticket);
            NightLockedOutToday++;
            ArrivalsTurnedAwayToday++;
            Reputation.RecordGuest(
                SimMath.Clamp(1f - NightDeskModel.LockedOutPenalty,
                              ReputationLedger.MinSatisfaction, ReputationLedger.MaxSatisfaction));
            Breakdown.Add(ReputationCause.NightDeskClosed, -NightDeskModel.LockedOutPenalty);
        }
    }

    /// <summary>夜班前台通宵接下了几位客人（晨报展示：夜班挣回来的钱）。</summary>
    public int NightCheckInsToday { get; private set; }

    /// <summary>几位客人深夜到店发现没人（晨报展示：不排夜班的代价）。</summary>
    public int NightLockedOutToday { get; private set; }

    /// <summary>打烊时还没出现的今日预订 = no-show。
    /// 不收钱、不扣声誉（人没来，怪不到服务上），但那一晚的库存已经白占了——
    /// 这正是"故意超售"赌注的另一面：赌取消/no-show，赌赢了多赚，赌输了要处置人。</summary>
    private void ResolveNoShows()
    {
        var stillWaiting = Bookings.ArrivalsFor(Clock.CurrentDay);
        for (int i = 0; i < stillWaiting.Count; i++)
        {
            Bookings.MarkNoShow(stillWaiting[i].id);
            NoShowsToday++;
        }
    }

    /// <summary>把所有能卖的房交给 RoomMatcher 打分，挑最该给这位客人的那间。</summary>
    private bool TryPickRoomFor(RoomTier wantedBand, GuestSegment segment, out int roomNumber)
    {
        var candidates = new List<RoomCandidate>();
        int windowIndex = -1;
        bool exact = false;
        for (int i = 0; i < Rooms.Count; i++)
        {
            RoomRecord room = Rooms.Peek(i);
            if (!GuestRoomReady(room)) continue;

            if (room.tier == wantedBand) exact = true;
            if (room.number == Special.room) windowIndex = candidates.Count;
            candidates.Add(new RoomCandidate(room.number, room.tier,
                                             Furniture.DeliveredQuality(room.number),
                                             Furniture.SegmentAppeal(room.number, segment),
                                             flawed: false, sellable: true,
                                             firstSale: segment == GuestSegment.Budget && wantedBand == RoomTier.Old
                                                 && FirstSalePriority(room.number)));
        }

        return MatchKey(wantedBand, segment, candidates, windowIndex, exact, out roomNumber);
    }

    private bool MatchKey(RoomTier wantedBand, GuestSegment segment, List<RoomCandidate> candidates,
        int windowIndex, bool exact, out int roomNumber)
    {
        // Do not give away an advertised upgrade if the desk can still
        // honour the booked band. Never turn a booking away for a sign.
        if (windowIndex >= 0 && exact && Special.tier > wantedBand &&
            RemainingWalkIns > 0 && SpecialStillValid())
            candidates.RemoveAt(windowIndex);

        return RoomMatcher.TryPick(new RoomRequest(wantedBand, segment), candidates, out roomNumber,
            Postcard.invited && Postcard.visitDay == 0 ? Postcard.targetRoom : 0);
    }

    /// <summary>这间房当前有客人住着（台账事实，与 state 无关）。
    /// 桥的镜像模式据此跳过覆写：Sim 持有 stay 的房，房态归 Sim 管到退房为止。</summary>
    public bool HasActiveStay(int roomNumber) => _stays.ContainsKey(roomNumber);

    public bool TryGetActiveStay(int roomNumber, out Stay stay) => _stays.TryGetValue(roomNumber, out stay);

    /// <summary>台账里在住的间数（守恒律测试用：入住数 = 退房数 + 在住数）。</summary>
    public int ActiveStayCount => _stays.Count;

    /// <summary>一位在住客人的对外快照（表现层用，改不回来）。</summary>
    public struct StayView
    {
        public int roomNumber;
        public GuestSegment segment;
        public int checkInMinute;
        public int nightsLeft;
    }

    /// <summary>当前所有在住客人。**表现层唯一的客人来源**——
    /// 世界场景里走路的客人必须来自台账，不能自己发明（B1b 定的规矩：
    /// 两套账同时收客会互相抢房，而且钱对不上）。</summary>
    public List<StayView> ActiveStays()
    {
        var list = new List<StayView>(_stays.Count);
        foreach (var pair in _stays)
            list.Add(new StayView
            {
                roomNumber = pair.Key,
                segment = pair.Value.segment,
                checkInMinute = pair.Value.checkInMinute,
                nightsLeft = pair.Value.nightsLeft,
            });
        return list;
    }

    /// <summary>房费入账。抽成**按渠道**走：直营 0%，平台 A 18%——
    /// 这就是"把客人从平台养成回头客"的回报，也是 CommissionRate 只作兜底的原因。</summary>
    private static int ChannelFee(int amount, int channelId) =>
        SimMath.RoundToInt(amount * SimMath.Clamp01(BookingChannels.Get(channelId).commission));

    private void BookRoomRevenue(RoomNightBill bill)
    {
        if (bill.paid <= 0) return;
        _grossIncomeToday += bill.paid;
        _roomIncomeToday += bill.paid;
        _commissionToday += bill.commission;
        ReceiptsFor(bill.room)?.Record(bill.day, bill.paid, bill.commission);
    }

    /// <summary>设施/小费等杂项收入（不进星级样本）。</summary>
    public void RecordMiscIncome(int amount)
    {
        if (amount <= 0) return;
        _grossIncomeToday += amount;
        _miscIncomeToday += amount;   // 杂项不抽佣金
    }

    // ── 日结 ─────────────────────────────────────────────────────────────────

    /// <summary>打烊结算。返回结果供晨报展示。</summary>
    public DaySettlementResult SettleDay(int interest = 0, int scheduledRepayment = 0, int supplies = 0, int capitalisedInterest = 0)
    {
        // 顺序要紧：超售客的单在待处置期间仍是 Booked，
        // 先跑 no-show 会把"人来了、是你没房"错记成"人没来"。
        AutoResolveIgnoredOverbookings();

        // 昨晚晨报上没处理的退款先按拒绝清掉（拖着不处理绝不能划算）——
        // 必须排在退房潮**之前**，否则今晚新产生的退款申请当场就被没收，
        // 玩家在晨报上永远见不到它们。
        AutoResolveIgnoredRefunds();

        // **打烊结账**（M-F 调整）：退房结算从次日早晨挪到 22:00。
        // 原时序下"今天卖了 7 间房"的钱要第二天早上才入账、日结永远晚一拍，
        // 晨报上没有任何可收的钱——收款是成就感的来源，不该被记账口径偷走。
        // 也与世界场景 v1 的"打烊清场"对齐：客人本来就是日终离场的。
        RunCheckoutWave();
        if (Journey.State.sales.hotel == Scale) Journey.State.sales.Close(Clock.CurrentDay,_lastRoomBills);

        // **夜间前台**（用户要求加夜班）：打烊时还站在前台排队的客人以前在
        // BeginDay 被静默清掉——白丢一笔房费，而且玩家完全看不到。
        // 现在有人值夜就通宵办入住，没人值夜他们就对着锁门站到天亮（差评照记）。
        // 排在退房潮之后：夜里能给的房是"本来就干净着的"，刚退的房还没打扫。
        RunNightDesk();
        ResolveNoShows();  // 夜班接手的预订已到店，不能提前作废。

        // **工资不再自动扣**（用户要求：支付必须是玩家的动作，要肉疼）。
        // 日结只把今天的工资记上账，玩家在晨报上亲手按"发工资"。
        // 周末/夜班加成在 DailyWageCost 里生效。
        WagesAccruedToday = Shifts.DailyWageCost(Staff, Clock.CurrentDay);
        Payroll.Accrue(WagesAccruedToday);
        _payrollDay = Clock.CurrentDay;
        _arrearsRecorded = false;

        // A close or a delegated day cannot skip a notified charge.
        if (AlarmPending) Alarm.outcome = AlarmOutcome.FrontDesk;
        var input = new DaySettlementInput(
            grossIncome: _grossIncomeToday,
            commission: _commissionToday,
            wages: 0,                                   // ↑ 走 Payroll，不在这里扣
            interest: interest,
            scheduledRepayment: scheduledRepayment,
            supplies: supplies + EventFeeToday + AlarmChargeToday,
            cashOnHand: Cash);

        DaySettlementResult result = DaySettlement.Resolve(input, Safebox.RoomLeft);

        Safebox.Deposit(result.netToSafebox);
        Overflow.Add(result.overflowed);
        Overflow.RollTheft(_rng.NextDouble());
        Cash = result.cashAfter;

        // 顺序要紧：先算当晚老化，再让装修/维修完工——反过来会让"翻新重置"当场被覆盖
        var inspectionRooms = CaptureInspectionRooms();
        Furniture.ApplyIdleDay();
        FurnitureFaultsToday = Furniture.RollDailyFaults(() => _rng.NextDouble());
        // 胶带过夜失效（要排在 TickRepairs 之前：真修完的那件会自己撕掉胶带，
        // 只糊没修的次晨重新封房——这才是"明日复发"）
        TapeExpiredToday = Furniture.ExpireTape();
        RollFurnitureCollapse();
        Furniture.TickRepairs();
        ApplyNightlyWear();
        AdvanceRenovations();
        SyncRoomWearFromFurniture();
        SyncRoomBlocksFromFurniture();

        // 欠薪士气链改由**发薪日拖着没付**驱动（见 BeginDay 的 SettlePayrollArrears），
        // 日结这里一律按"没欠薪"处理：钱还没到该付的时候，谈不上欠。
        Pipeline.SettleDay(wagesPaid: true); // Owns the same roster: settle it only once.

        LastSettlement = result;
        Journey.State.settledProperty = Scale;
        int profit = result.NetProfit - WagesAccruedToday - capitalisedInterest;
        RecordTradingDay(interest + capitalisedInterest, profit);
        Journey.CloseDay(Clock.CurrentDay, profit);
        InspectHotelChapter(inspectionRooms);
        return result;
    }

    /// <summary>本日新出故障的家具（交给 BreakdownSystem / 手机通知呈现）。</summary>
    public List<FurnitureInstance> FurnitureFaultsToday { get; private set; } = new List<FurnitureInstance>();

    /// <summary>装修推进一天。完工时按方案处理家具（家具系统设计 §5）——
    /// 仅在玩家委托时，按交付品质上调挂牌档。原有订单保持锁价。</summary>
    private void AdvanceRenovations()
    {
        var finished = Renovations.TickDay();
        for (int i = 0; i < finished.Count; i++)
        {
            var job = finished[i];

            // 破败房复原走另一套完工处理（装家具而不是翻新家具）
            if (job.isReclaim)
            {
                CompleteReclaim(job);
                continue;
            }

            for (int r = 0; r < job.roomNumbers.Count; r++)
            {
                int number = job.roomNumbers[r];
                if (!Rooms.Contains(number)) continue;

                Furniture.CompleteRenovation(number, job.planKind);
                Furniture.ClearRenovationSelections(number);
                Journey.RenovateRoom(number);
                RoomTier previous = Rooms.At(number).tier;
                ApplyHandoverRate(job, number);
                RecordHandover(number, previous, job, r);

                ref RoomRecord room = ref Rooms.At(number);
                room.wear = 0f;
                Rooms.RemoveFlags(number, RoomFlags.Renovating);
                Rooms.SetState(number, RoomSimState.Dirty); // 收工要清一遍才能卖
            }
        }

        // 工期各少了一天、完工的房也回到了库存——两件事都动容量。
        // 幂等，所以放在末尾统一算一次就够（不必在上面每个分支里各写一遍）
        RefreshCapacityForHorizon();
    }

    /// <summary>房间磨损由家具平均健康度派生（避免两套衰减系统）。</summary>
    private void SyncRoomWearFromFurniture()
    {
        for (int i = 0; i < Rooms.Count; i++)
        {
            int number = Rooms.Peek(i).number;
            if (Furniture.InRoom(number).Count == 0) continue;
            ref RoomRecord room = ref Rooms.AtIndex(i);
            room.wear = SimMath.Clamp01(1f - Furniture.AverageHealth(number));
        }
    }

    /// <summary>必备家具坏了/在修 → 房间封锁；修好且房态是封锁 → 放回脏房待清。</summary>
    private void SyncRoomBlocksFromFurniture()
    {
        for (int i = 0; i < Rooms.Count; i++)
        {
            RoomRecord snapshot = Rooms.Peek(i);
            if (snapshot.state == RoomSimState.Ruined || snapshot.state == RoomSimState.Occupied) continue;
            if (Rooms.IsSurfaced(snapshot.number) && Renovations.IsRenovating(snapshot.number)) continue;
            if (Furniture.InRoom(snapshot.number).Count == 0) continue;

            bool usable = Furniture.RequiredFurnitureWorking(snapshot.number);
            if (!usable && snapshot.state != RoomSimState.Blocked)
            {
                Rooms.SetState(snapshot.number, RoomSimState.Blocked);
                Rooms.AddFlags(snapshot.number, RoomFlags.Problem);
            }
            else if (usable && snapshot.state == RoomSimState.Blocked
                     && !Renovations.IsRenovating(snapshot.number))
            {
                Rooms.RemoveFlags(snapshot.number, RoomFlags.Problem);
                Rooms.SetState(snapshot.number, RoomSimState.Dirty);
            }
        }
    }

    /// <summary>过夜磨损：住过的房磨损更快（满房加速磨损 → 损坏概率升）。</summary>
    private void ApplyNightlyWear()
    {
        for (int i = 0; i < Rooms.Count; i++)
        {
            ref RoomRecord room = ref Rooms.AtIndex(i);
            if (room.state == RoomSimState.Ruined) continue;
            bool occupied = room.state == RoomSimState.Occupied || room.state == RoomSimState.Dirty;
            room.wear = SimMath.Clamp01(room.wear + 0.02f * (occupied ? 1f : 0.2f));
        }
    }

    // ── 玩家动作 ─────────────────────────────────────────────────────────────

    /// <summary>收保险箱 → 现金。</summary>
    public int CollectSafebox()
    {
        int collected = Safebox.Collect();
        Cash += collected;
        if (collected > 0 && _payrollDay > 0) Journal.Pay(_payrollDay, collected: collected);
        Journey.Collect(collected);
        return collected;
    }

    /// <summary>找回溢出账本（只有 65%）。</summary>
    public int RecoverOverflow()
    {
        int recovered = Overflow.Recover();
        Cash += recovered;
        return recovered;
    }

    /// <summary>主动支出（装修/材料/提前还款/升级/招聘）。付不起返回 false。</summary>
    public bool TrySpendCash(int amount)
    {
        if (amount <= 0) return true;
        if (Cash < amount) return false;
        Cash -= amount;
        return true;
    }

    // ── 存档（v4 增量第一批） ─────────────────────────────────────────────────

    /// <summary>捕获 Sim 跨日状态。房态在 RoomsState/装修表里，这里只存内核自己的东西。</summary>
    public void CaptureTo(SimState state)
    {
        if (state == null) return;
        state.roomDesigns=RoomDesigns.Capture();
        state.heldRoomPreviews=CaptureRoomPreviews();
        state.claimedDesignCommissions=new List<int>(_claimedDesignCommissions);
        CaptureDesignCommissionReceipts(state);
        state.designBlueprints=new List<RoomDesignBlueprint>();
        foreach(var blueprint in RoomDesigns.Blueprints)state.designBlueprints.Add(new RoomDesignBlueprint{slot=blueprint.slot,name=blueprint.name,plan=blueprint.plan.Clone()});
        state.runtime = CaptureCheckpoint();
        state.journey = Journey.Capture();
        state.operatingStyle = (int)OperatingStyle;
        state.clearRuinsFirst = ClearRuinsFirst;

        // 声誉样本（v8）：以前没存，于是玩了二十天的口碑一读档就归零。
        // 这是把存档真接上之后第一批暴露出来的缺口。
        state.reputationSamples = Reputation.ExportSamples();

        // v8 的其余三套账：不存就同样读档归零
        state.warehouseCapacity = Warehouse.Capacity;
        state.payrollCycle = (int)Payroll.Cycle;
        state.payrollOwed = Payroll.Owed;
        state.payrollDaysAccrued = Payroll.DaysAccrued;
        state.payrollMissedPaydays = Payroll.MissedPaydays;
        state.creditScore = Credit.Score;
        state.creditMissedPayments = Credit.MissedPayments;
        state.creditPaidToday = Credit.PaidToday;

        state.junkClearing = new List<JunkClearEntry>();
        foreach (var pair in Clearing.Export())
            state.junkClearing.Add(new JunkClearEntry { room = pair.Key, workDone = pair.Value });

        state.day = Clock.CurrentDay;
        state.minute = Clock.CurrentMinute;
        state.totalMinutesElapsed = Clock.TotalMinutesElapsed;

        state.safeboxLevel = Safebox.Level;
        state.safeboxBalance = Safebox.Balance;
        state.overflowBalance = Overflow.Balance;
        state.cash = Cash;

        state.defaultPriceTemplate = (int)Pricing.DefaultTemplate;
        state.priceOverrides.Clear();
        foreach (var kv in Pricing.Overrides)
            state.priceOverrides.Add(new PriceOverrideEntry { day = kv.Key, template = (int)kv.Value });

        state.shiftTiers.Clear();
        foreach (StaffRole role in System.Enum.GetValues(typeof(StaffRole)))
            state.shiftTiers.Add(new ShiftTierEntry { role = (int)role, tier = (int)Shifts.TierOf(role) });

        // v5：家具 + 材料 + 挂牌档
        state.materialStock = Materials.Stock;
        state.hotelScale = Scale;
        state.furniture.Clear();
        AppendFurniture(state, Furniture);
        state.roomBands.Clear();
        for (int i = 0; i < Rooms.Count; i++)
        {
            RoomRecord room = Rooms.Peek(i);
            state.roomBands.Add(new RoomBandEntry { room = room.number, band = (int)room.tier });
        }

        // v6：预订簿逐单入档。**日历不存**——容量每晨按房态重算、需求由簿子全量重算，
        // 存一份派生数据只会多出一个会对不上账的地方。
        state.nextReservationId = Bookings.NextIdSeed;
        state.overbookingAllowance = OverbookingAllowance;
        state.bookingHorizonSeeded = _horizonSeeded;
        state.reservations.Clear();
        var book = Bookings.All;
        for (int i = 0; i < book.Count; i++)
        {
            Reservation r = book[i];
            state.reservations.Add(new ReservationSaveEntry
            {
                id = r.id,
                channelId = r.channelId,
                bookedOnDay = r.bookedOnDay,
                arrivalDay = r.arrivalDay,
                nights = r.nights,
                tier = (int)r.tier,
                lockedPrice = r.lockedPrice,
                segment = (int)r.segment,
                state = (int)r.state,
                assignedRoomNumber = r.assignedRoomNumber,
            });
        }

        // v7：在建施工单 + 房态。以前两者都不存——花了钱的工单读档后凭空消失，
        // 而房态回落成默认值（装修中/破败/脏房全变可售）。
        state.nextBuildJobId = Renovations.NextJobIdSeed;
        state.buildJobs.Clear();
        var jobs = Renovations.Active;
        for (int i = 0; i < jobs.Count; i++)
        {
            var job = jobs[i];
            var entry = new BuildJobEntry
            {
                jobId = job.jobId,
                planKind = (int)job.planKind,
                targetTier = (int)job.targetTier,
                daysRemaining = job.daysRemaining,
                totalDays = job.totalDays,
                invoice = job.invoice,
                workshopDue = job.workshopDue,
                isReclaim = job.isReclaim,
                reclaimKind = (int)job.reclaimKind,
            };
            entry.rooms.AddRange(job.roomNumbers);
            entry.relist.AddRange(job.relist);
            state.buildJobs.Add(entry);
        }

        state.roomStates.Clear();
        for (int i = 0; i < Rooms.Count; i++)
        {
            RoomRecord room = Rooms.Peek(i);
            state.roomStates.Add(new RoomStateEntry { room = room.number, state = (int)room.state });
        }

        state.nextStaffId = Staff.NextIdSeed;
        state.staff.Clear();
        var entries = Staff.Entries;
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            state.staff.Add(new StaffSimState
            {
                staffId = e.staffId,
                rosterIndex = i,
                operationalState = (int)e.state,
                fatigue = e.fatigue,
                slackMinutesRemaining = e.slackMinutesRemaining,
            });
        }
    }

    private static void AppendFurniture(SimState state, FurnitureLedger source)
    {
        state.nextFurnitureId = source.NextIdSeed;
        var items = source.All;
        for (int i = 0; i < items.Count; i++)
        {
            var f = items[i];
            state.furniture.Add(new FurnitureSaveEntry
            {
                instanceId = f.instanceId,
                kindId = f.kindId,
                roomNumber = f.roomNumber,
                visualVariantId = f.visualVariantId,
                selectedForRenovation = f.selectedForRenovation,
                posX = f.posX,
                posY = f.posY,
                newness = f.newness,
                health = f.health,
                faultLineIndex = f.faultLineIndex,
                repairDaysRemaining = f.repairDaysRemaining,
                repairCredit = f.repairCredit,
                taped = f.taped, patchedUp = f.patchedUp, wrecked = f.wrecked,
                anchorId = f.anchorId,
            });
        }
    }

    /// <summary>恢复 Sim 跨日状态。名册须已按同样顺序重建（从 Payroll 建）。</summary>
    public void RestoreFrom(SimState state)
    {
        if (state == null) return;

        Scale = HotelGrowth.FromSave(state);
        if (state.reputationSamples != null && state.reputationSamples.Count > 0)
            Reputation.ImportSamples(state.reputationSamples);

        // v8：仓库容量 / 工资账 / 信用。清理进度要等付费工单恢复之后再处理。
        // 容量为 0 的旧档保持"不设上限"，由场景在建账时设真实值——
        // 别在这里塞默认值，否则读档会悄悄改掉场景参数。
        if (state.warehouseCapacity > 0) Warehouse.SetCapacity(state.warehouseCapacity);
        Payroll.Restore((PayrollCycle)state.payrollCycle, state.payrollOwed,
                        state.payrollDaysAccrued, state.payrollMissedPaydays);
        Credit.Restore(state.creditScore, state.creditMissedPayments, state.creditPaidToday);

        Clock.RestoreFromSave(state.day, state.minute, state.totalMinutesElapsed);

        Safebox.RestoreFromSave(state.safeboxLevel, state.safeboxBalance);
        Overflow.RestoreFromSave(state.overflowBalance);
        Cash = state.cash < 0 ? 0 : state.cash;

        Pricing.DefaultTemplate = (PriceTemplate)state.defaultPriceTemplate;
        Pricing.ClearAllOverrides();
        if (state.priceOverrides != null)
            foreach (var entry in state.priceOverrides)
                Pricing.SetOverride(entry.day, (PriceTemplate)entry.template);

        if (state.shiftTiers != null)
            foreach (var entry in state.shiftTiers)
                Shifts.SetTier((StaffRole)entry.role, (ShiftTier)entry.tier);

        // v5：家具 + 材料 + 挂牌档（旧档这些段为空 → 沿用当前场景状态，不覆盖）
        RoomDesigns.Restore(state.roomDesigns,state.designBlueprints);
        _claimedDesignCommissions.Clear();if(state.claimedDesignCommissions!=null)foreach(int id in state.claimedDesignCommissions)if(id>=1&&id<=4)_claimedDesignCommissions.Add(id);
        Materials.RestoreFromSave(state.materialStock);
        if (state.furniture != null && state.furniture.Count > 0)
        {
            Furniture.Clear();
            foreach (var f in state.furniture)
            {
                var item = Furniture.RestoreInstance(f.instanceId, f.kindId, f.roomNumber, f.posX, f.posY,
                    f.newness, f.health, f.faultLineIndex, f.anchorId, f.visualVariantId, f.selectedForRenovation);
                item.repairDaysRemaining = f.repairDaysRemaining;
                item.taped = f.taped;
                item.patchedUp = f.patchedUp;
                item.wrecked = f.wrecked;
                if (f.repairCredit > 0 && (item.IsUnderRepair || item.patchedUp || item.wrecked)
                    && FurnitureCatalog.TryGet(item.kindId,out var paid) && paid.IsRequired)
                    item.repairCredit = Math.Min(paid.repairCost, f.repairCredit);
            }
            Furniture.RestoreIdSeed(state.nextFurnitureId);
            // **必须在全部恢复之后**才补派锚点：旧档没有 anchorId，
            // 逐条补派会让它抢走新档条目明确记着的位置（两件家具叠在一起）
            Furniture.AssignMissingAnchors();
        }
        if (state.roomBands != null)
            foreach (var entry in state.roomBands)
                SetPriceBand(entry.room, (RoomTier)entry.band);

        // v6：预订簿。日历不读档——次晨 BeginDay 会按房态重算容量、按簿子重算需求。
        OverbookingAllowance = state.overbookingAllowance;
        _horizonSeeded = state.bookingHorizonSeeded;
        Bookings.Clear();
        if (state.reservations != null)
        {
            foreach (var r in state.reservations)
                Bookings.RestoreReservation(r.id, r.channelId, r.arrivalDay, r.nights,
                                            (RoomTier)r.tier, r.lockedPrice, (GuestSegment)r.segment,
                                            (ReservationState)r.state, r.assignedRoomNumber,
                                            r.bookedOnDay);
            Bookings.RestoreIdSeed(state.nextReservationId);
            Bookings.RebuildCalendarDemand(Calendar);
        }

        // v7：房态先恢复，再恢复工单（工单只是记着"这几间在施工"，不改房态）
        if (state.roomStates != null)
            foreach (var entry in state.roomStates)
                Rooms.SetState(entry.room, (RoomSimState)entry.state);

        Renovations.Clear();
        if (state.buildJobs != null)
            foreach (var job in state.buildJobs)
                Renovations.RestoreJob(job.jobId, (RenovationPlanKind)job.planKind,
                                       (RoomTier)job.targetTier, job.daysRemaining, job.rooms,
                                       job.isReclaim, (ReclaimPlanKind)job.reclaimKind, job.totalDays, job.relist, job.invoice,
                                       job.workshopDue, Clock.CurrentMinute);

        // 旧档可能给同一间房派了两份工。保留已付款的工单，其他房间的清废进度照常恢复。
        Clearing.Clear();
        if (state.junkClearing != null)
        {
            var entries = new List<KeyValuePair<int, int>>();
            foreach (var e in state.junkClearing)
                if (e != null && CanReclaimRoom(e.room)) entries.Add(new KeyValuePair<int, int>(e.room, e.workDone));
            Clearing.Restore(entries);
        }

        Staff.RestoreIdSeed(state.nextStaffId);
        if (state.staff != null)
            foreach (var s in state.staff)
                Staff.RestoreEntryState(s.rosterIndex, s.staffId,
                                        (StaffOperationalState)s.operationalState,
                                        s.fatigue, s.slackMinutesRemaining);
        RestoreCheckpoint(state.runtime);
        Journey.Restore(state.journey);
        RestoreDesignCommissionReceipts(state);
        RestoreRoomPreviews(state.heldRoomPreviews);
        OperatingStyle = (HotelOperatingStyle)state.operatingStyle;
        ClearRuinsFirst = state.clearRuinsFirst;
    }

    /// <summary>跑完当天剩余的所有 tick（测试与跳段用）。</summary>
    public void RunToEndOfDay()
    {
        Clock.FastForwardTo(SimClock.DayEndMinute);
        while (Clock.TryConsumeTick()) StepMinute();
    }
}
