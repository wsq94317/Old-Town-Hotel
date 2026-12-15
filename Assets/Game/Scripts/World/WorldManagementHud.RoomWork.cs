using System;
using UnityEngine;

// A tap on the room card never spends money. A paid job is quoted and then
// confirmed for that particular room, even if the hotel keeps running.
public sealed partial class WorldManagementHud
{
    private bool _leadWithRates;
    private WorkQuote _workReview;

    private void ConfigureFaultCard(int number)
    {
        var broken = FirstBrokenFurniture(number);
        bool warranty = Sim.HasOpeningWarranty(number);
        _roomHeadline.text = warranty ? L("ONE FREE SERVICE", "首间复原房 · 一次免费保修")
            : L("OFF SALE · CHECK FAULTS", "暂停销售 · 查看故障");
        _roomDetail.text = L("Review furnishings and renovation options.", "查看家具故障、维修与翻新方案。");
        if (broken != null)
        {
            var kind = FurnitureCatalog.Get(broken.kindId);
            if (!warranty && Sim.QuoteFaultExchange(number,broken.instanceId,out var swap))
            {
                _roomDetail.text = GameText.T(kind.name) + "  ·  "
                    + (broken.wrecked ? L("Wrecked", "已损毁") : L("Repair $", "修理 $") + kind.repairCost
                        + " / " + kind.repairDays + L("d", " 天"))
                    + L("  ·  Swap now $", "  ·  立即换新 $") + swap.Due;
            }
            else _roomDetail.text = GameText.T(kind.name) + " · "
                + (broken.IsUnderRepair ? L("Repair days left ", "维修剩余天数 ") + broken.repairDaysRemaining
                : broken.wrecked ? L("Wrecked. Replace or renovate.", "已损毁，需要替换或翻新。")
                : warranty ? L("Wear stays. Clean and inspect before sale.", "排除故障，家具仍是旧的。打扫验房后可住。")
                : L("Repair $", "修理 $") + kind.repairCost + L(" · days ", " · 工期 ") + kind.repairDays
                    + L(" · does not reset wear", " 天 · 仍会保留磨损"));
        }
        SetRoomButton(_roomPrimary, _roomPrimaryLabel, warranty ? L("USE WARRANTY", "使用免费保修") : L("REPAIR OPTIONS", "维修与翻新"),
            () => { if (warranty) UseWarranty(number); else ShowRoomPlans(number); }, true, Teal);
        SetRoomButton(_roomSecondary, _roomSecondaryLabel, warranty ? L("OTHER OPTIONS", "其他方案") : L("LOCATE", "查看位置"),
            () => { if (warranty) ShowRoomPlans(number); else FocusRoom(number); }, true, Ink);
    }

    private void UseWarranty(int n)
    {
        if (!Sim.UseOpeningWarranty(n)) return;
        HotelSimSceneBridge.Instance?.FinishClearingInScene(FindRoomEntity(n));
        ShowToast(n + L(" restored. Clean and inspect before sale.", " 房已恢复运营，打扫验房后可入住。"));
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ForceAllRefresh();
    }

    private int _faultChoice, _wholeRoom;
    private bool _reviewRepair;
    private FaultExchange? _exchange;

    private void ResetFaultChoices()
    {
        _faultChoice = _wholeRoom = 0;
        _reviewRepair = false;
        _exchange = null;
    }

    private void FaultPage(int item, int room = 0, FaultExchange? quote = null, bool repair = false)
    {
        _reviewRepair = repair;
        _faultChoice = item;
        _wholeRoom = room;
        _exchange = quote;
        _drawerScrollReset = true;
        ForceDrawerRefresh();
    }

    private bool ShowFaultChoices(int number)
    {
        var faults = new System.Collections.Generic.List<FurnitureInstance>();
        foreach (var f in Sim.Furniture.InRoom(number))
            if (f.IsFaulted) faults.Add(f);
        if (faults.Count == 0) return false;
        if (_wholeRoom == number)
        {
            AddActionButton(L("‹  Repair one item", "‹  返回单件维修"), () => FaultPage(0), Ink, true);
            return false;
        }
        int index = faults.FindIndex(x => x.instanceId == _faultChoice);
        if (index < 0) index = Mathf.Max(0, faults.IndexOf(FirstBrokenFurniture(number)));
        var item = faults[index];
        int id = item.instanceId;
        var kind = FurnitureCatalog.Get(item.kindId);
        string title = number + "   ·   " + GameText.T(kind.name);
        string more = faults.Count > 1 ? "    " + (index+1) + "/" + faults.Count : "";
        if (_exchange.HasValue && _exchange.Value.id == id && _exchange.Value.room == number)
        {
            ReviewExchange(title, _exchange.Value);
            return true;
        }
        if (_reviewRepair && _faultChoice == id && item.IsRepairable)
        {
            AddSection(title + L("  ·  Repair", "  ·  维修"), L("Age remains unchanged. Check the room after repair.",
                "维修保留磨损，完工后仍要检查其他故障。"));
            int left = Sim.Cash - kind.repairCost;
            AddInfoCard(WorkDays(kind.repairDays) + L("  ·  Cost $","工期  ·  支出 $") + kind.repairCost,
                left < 0 ? L("Short $","还差 $") + (-left)
                : L("Cash left $","付款后余额 $") + left + L("   ·   wages owed $","   ·   待付工资 $") + Sim.Payroll.Owed,
                left < Sim.Payroll.Owed ? Coral : Teal,80);
            if (kind.IsRequired)
                AddInfoCard(L("Repair receipt", "修理收据"),
                    L("If it breaks again, only the latest paid repair counts toward a like-for-like replacement.",
                        "再次故障时，同款换新可抵这件家具最近一次修理费。多次修理不能累加。"),Teal,91);
            AddActionButton(L("Confirm repair  −$","确认修理  −$") + kind.repairCost, () =>
            {
                if (!_reviewRepair || _faultChoice != id) return;
                _reviewRepair = false;
                ServiceFault(number,id,false);
            }, Teal,left >= 0,"ConfirmRepair");
            AddActionButton(L("‹  Compare options","‹  返回比较"), () => FaultPage(id),Ink,true,"CancelRepair");
            return true;
        }
        AddSection(title + more, L("Once the bed and bath work, clean and inspect before selling.",
            "床和卫浴都修好后，再打扫验房才能接客。"));
        if (faults.Count > 1)
        {
            var next = faults[(index + 1) % faults.Count];
            AddActionButton(L("Next fault  ›  ", "下一件故障  ›  ") + GameText.T(FurnitureCatalog.Get(next.kindId).name),
                () => FaultPage(next.instanceId), Ink, true);
        }
        if (Sim.HasOpeningWarranty(number))
            AddActionButton(L("Use free warranty  ·  once", "首间复原房 · 使用免费保修一次"), () => UseWarranty(number), Teal, true);
        if (item.IsUnderRepair)
            AddInfoCard(L("Under repair", "正在维修"), L("Days left  ", "剩余天数  ") + item.repairDaysRemaining, Teal, 70);
        else
        {
            string Risk(float health) => (100 * FurnitureWearModel.FaultChancePerDay(health)).ToString("0.#") + "%";
            if (item.IsRepairable)
            {
                float health = FurnitureWearModel.RepairedHealthCeiling(item.newness);
                AddPlanButton(L("Repair  ·  $", "修理  ·  $") + kind.repairCost,
                    WorkDays(kind.repairDays) + L("  ·  restored condition ", "  ·  修后健康度 ") + Mathf.RoundToInt(health * 100) + "%"
                    + L("  ·  base daily fault risk ", "  ·  基础日故障率 ") + Risk(health),
                    () => FaultPage(id,repair:true), GoldDark, true, true, "RepairItem");
            }
            else AddInfoCard(L("Wrecked", "已损毁"), L("This item cannot be repaired.", "无法维修，可换新或整间翻新。"), Coral, 72);
            if (Sim.QuoteFaultExchange(number,id,out var offer))
                AddPlanButton(L("Replace like for like  ·  $", "同款换新  ·  $") + offer.Due,
                    L("Installed now  ·  100% condition  ·  base daily fault risk ", "立即安装  ·  健康度 100%  ·  基础日故障率 ") + Risk(1f)
                    + (offer.repairCredit > 0 ? L("\nRepair credit ", "\n修理抵扣 ") + BookAmount(offer.repairCredit)
                        + (item.IsRepairable ? "   ·   " + CompareExchange(offer.Due,kind.repairCost) : "")
                        : L("\nCheck trade-in and cash remaining", "\n核对回收价和付款后余额")),
                    () => FaultPage(id,quote:offer), Teal, true, true, "QuoteExchange");
            if (!item.taped)
                AddPlanButton(L("Temporary patch  ·  $0", "临时修补  ·  $0"),
                    L("One night. Risk of complaints, collapse and compensation.", "只撑一晚，有差评、损坏和赔付风险。"),
                    () => ServiceFault(number,id,true), Coral,true,true,"PatchItem");
        }
        AddActionButton(L("See whole-room plans  ›", "比较整间翻新  ›"), () => FaultPage(id, number), Ink, true);
        return true;
    }

    private void ReviewExchange(string title, FaultExchange offer)
    {
        int left = Sim.Cash - offer.Due;
        AddSection(title + L("  ·  New unit","  ·  同款换新"), L(
            "Keeps placement and style. This does not count as a renovation.",
            "保留原有位置和样式。单件换新不计入整间翻新。"));
        string next = !offer.reopens
            ? L("Bed or bath still out of service. This room stays closed.", "另有床或卫浴未恢复，这间房仍将封闭。")
            : Sim.Journey.State.renovated.Contains(offer.room)
                ? L("Serviceable +1  ·  Refitted in service +1", "可运营 +1  ·  翻新在营恢复 1 间")
                : L("Serviceable +1  ·  No change to refit count", "可运营 +1  ·  翻新在营数不变");
        AddInfoCard(L("After installation","安装后"), next + (offer.reopens
            ? L("\nStill needs cleaning and inspection.", "\n先打扫验房，再接待客人。") : ""), offer.reopens ? Teal : Coral,78);
        AddInfoCard(L("Due  $","实付  $") + offer.Due,
            TradeInLine(offer),Teal,offer.repairCredit > 0 ? 96 : 80);
        AddInfoCard(left < 0 ? L("Short  $","还差  $") + (-left) : L("After purchase  $","付款后余额  $") + left,
            L("Cash now  $","现有现金  $") + Sim.Cash + L("   ·   wages owed  $","   ·   待付工资  $") + Sim.Payroll.Owed,
            left < Sim.Payroll.Owed ? Coral : Teal,80);
        AddActionButton(L("Confirm replacement  −$","确认换新  −$") + offer.Due, () =>
        {
            if (!_exchange.HasValue || _exchange.Value.id != offer.id || RoomSelection.Selected != offer.room) return;
            _exchange = null;
            if (Sim.TryExchangeFault(offer))
            {
                bool ready = Sim.Rooms.At(offer.room).state == RoomSimState.Dirty;
                if (ready)
                {
                    HotelSimSceneBridge.Instance?.FinishClearingInScene(FindRoomEntity(offer.room));
                    SetDrawerOpen(false);
                }
                FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
                ShowToast(offer.room + (ready ? L(" installed. Clean and inspect.", " 房换新 · 可运营 +1，待打扫验房。")
                    : L(" installed. Other faults remain.", " 房已换新，仍有其他故障。")));
            }
            else ShowToast(L("Offer changed. No charge.","状态已改变，未扣款。"));
            ForceAllRefresh();
        }, Teal,left >= 0,"ConfirmExchange");
        AddActionButton(L("‹  Compare options", "‹  返回比较"), () => FaultPage(offer.id),Ink,true,"CancelExchange");
    }

    private void ServiceFault(int number, int id, bool patch)
    {
        if (RoomSelection.Selected != number || Sim.Renovations.IsRenovating(number)
            || !Sim.Furniture.TryGet(id, out var item) || item.roomNumber != number) return;
        string reason;
        bool ok = patch ? Sim.TryTapeFurniture(id, out reason) : Sim.TryRepairFurniture(id, out reason);
        if (ok)
        {
            if (patch) HotelSimSceneBridge.Instance?.FinishClearingInScene(FindRoomEntity(number));
            FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        }
        ShowToast(ok ? (patch ? L("Temporary patch applied", "已临时修补一件家具") : L("Repair ordered", "已安排维修"))
            : GameText.T(reason));
        ForceAllRefresh();
    }

    private sealed class WorkQuote
    {
        public int room, baseCost, materials, days, missing, total, risk, workshopDue;
        public ReclaimPlanKind? restoration;
        public RenovationPlanKind renovation;
        public bool cancel, relist;
        public RoomTier handover;
        public string title, delivery;
    }

    private string SelectedWorkKey()
    {
        int n = RoomSelection.Selected;
        if (n <= 0 || !Sim.Rooms.Contains(n)) return "";
        var room = Sim.Rooms.At(n);
        return room.state + "|" + room.tier + "|" + Sim.Clearing.IsClearing(n)
            + "|" + Sim.Clearing.WorkDoneOn(n) + "|" + Sim.Renovations.DaysRemainingFor(n)
            + "|" + Sim.Payroll.Owed + "|" + ServicePriorityRevision + "|" + Sim.HasPersonalCheckIn()
            + "|" + (Sim.Renovations.JobFor(n)?.Express == true ? Sim.Clock.CurrentMinute / 5
                : room.state == RoomSimState.Ruined ? WorkshopKey(1) : 0)
            + "|" + (room.state == RoomSimState.Ruined ? Sim.Clock.CurrentMinute/5 : 0);
    }

    private void ShowRoomPlans(int number, bool rates = false)
    {
        if (!Sim.Rooms.Contains(number)) return;
        if (RoomSelection.Selected != number) SelectRoom(number);
        ResetFaultChoices();
        _leadWithRates = rates;
        _workReview = null;
        _drawerScrollReset = true;
        OpenAssetsForSelectedRoom();
    }

    private string ClearingProgress(int n)
    {
        return DispatchHeadline(n, out _, out _);
    }

    private string ReopeningEstimate(RoomTier band, int cost, int delay = 1)
    {
        var value = Sim.ReviewInvestment(band, delay);
        int? sales = value.SalesToCover(cost);
        return GameText.T(band.ToString()) + L(" · avg. $", " · 均价 $") + value.AverageRate
            + L(" · $", " · 每晚扣佣后 $") + value.NetPerSale + L(" after fees", "")
            + (sales > 0 ? L(" · ~", " · 约售 ") + sales + L(" nights to cover", " 晚抵回") : "");
    }

    private string SaleRequirement(RoomInvestment value, int cost)
    {
        int? sales = value.SalesToCover(cost);
        if (sales == null) return L("No rate increase to cover the work.",
            "保留挂牌，不能靠提价抵回投入。");
        if (sales == 0) return L("No cash outlay.", "无需现金支出。");
        return (value.upliftOnly ? L("Extra $", "提价每晚多收 $") + value.GainPerSale : L("After fees $", "每晚扣佣后 $") + value.NetPerSale)
            + L(" · ~", " · 约售 ") + sales + L(" sold nights to cover", " 晚抵回");
    }

    private void InvestmentComparison(WorkQuote quote, RoomRecord room)
    {
        RoomTier applied = quote.relist ? quote.handover : room.tier;
        var value = Sim.ReviewRoomWork(room.number, applied, HotelSim.OpensToday(quote.workshopDue) ? 0 : quote.days);
        string period = L("Days ", "第 ") + value.start + "–" + value.LastDay + L("", " 天");
        string held = value.sameBand == 0 ? L("No bookings at this tier yet.", "该档暂无预订。")
            : L("At this tier ", "同档已订 ") + value.sameBand + L(" room nights.", " 间夜。");
        string why = !value.upliftOnly
            ? L("Guests may switch rooms.", "客人也可能从别间转来。")
            : value.GainPerSale == 0
            ? L("Better rooms can still improve reviews.", "改善品质仍有助于评价。")
            : L("Old bookings keep their price.", "原订单保留锁价。");
        string body = period + L(" · avg. $", " · 均价 $") + value.AverageRate + L(" · fee ", " · 佣金 ")
            + value.fee.ToString("P0") + L(" · before overhead.", " · 未扣固定费。")
            + "\n" + L("Hotel booked ", "全店已订 ") + value.booked + "/" + value.capacity
            + L(" room nights. ", " 间夜。") + held + " " + why;
        string title = (value.upliftOnly ? "" : L("Room only  ·  ", "本房  ·  ")) + SaleRequirement(value, quote.total);
        AddInfoCard(title, body, value.sameBand == 0 ? GoldDark : Teal, 100);
        _drawerContent.GetChild(_drawerContent.childCount-1).name = "WorkReturns";
    }

    private void ConfigureRestorationCard(int number)
    {
        if (Sim.Clearing.IsClearing(number))
        {
            _roomTitle.text = L("Room ", "房间 ") + number + L("   ·   Free clearing", "   ·   免费清废");
            _roomHeadline.text = DispatchHeadline(number, out _, out var detail);
            _roomDetail.text = detail + "\n" + (_speed == 0
                ? L("Paused. Resume for work to progress.", "已暂停。点「继续」让员工行动。")
                : L("Work continues when you leave. Clean and inspect before opening.", "离开也会继续，清完后还要清洁、验房。"));
            SetRoomButton(_roomPrimary, _roomPrimaryLabel, L("Work order", "查看工单与优先级"),
                () => ShowRoomPlans(number), true, Teal);
            if (Sim.CanRecoverKeepsake(number))
            {
                SetRoomButton(_roomSecondary, _roomSecondaryLabel, L("Search  ·  1 trip", "找旧物 · 抵 1 趟"),
                    () => BeginSearch(number), true, Walnut);
                return;
            }
            bool greet = Sim.HasPersonalCheckIn();
            SetRoomButton(_roomSecondary, _roomSecondaryLabel, greet ? L("Welcome a guest", "先去接待")
                : L("Go to desk", "回到前台"), () => GoBackToDesk(greet), true, Ink);
            return;
        }

        _roomHeadline.text = L("Reopen for free  ·  ", "免费清理  ·  保洁往返 ") + JunkClearingModel.VisitsForOneRoom
            + L(" housekeeping trips", " 趟");
        _roomDetail.text = L("After cleaning and inspection, list as an old room. Paid plans can replace furniture.",
            "清洁验房后即可接客。付费方案可更换家具。")
            + "\n" + L("Estimate  ·  ", "试算  ·  ") + ReopeningEstimate(RoomTier.Old, 0);
        if (Sim.DisplayCount > 0 && !Sim.HasKeepsake(HotelSim.KeepsakeFor(number)))
            _roomDetail.text = (Sim.Journey.State.lastSearchDay == Sim.Clock.CurrentDay
                ? L("New exhibit here. To search, start clearing tomorrow.", "这里有新展品。今天已找过，想收集可明天再开工。")
                : L("Look for an exhibit before free clearing ends.", "安排免费清废后，可在完工前找回一件新展品。"))
                + "\n" + ReopeningEstimate(RoomTier.Old, 0);
        SetRoomButton(_roomPrimary, _roomPrimaryLabel, L("CLEAR FOR FREE", "免费清理"),
            () => StartFreeClearing(number), Sim.CanReclaimRoom(number), Teal);
        SetRoomButton(_roomSecondary, _roomSecondaryLabel, L("COMPARE", "比较方案"),
            () => ShowRoomPlans(number), true, Ink);
    }

    private void ConfigureDepartureCard(int n)
    {
        var bridge = HotelSimSceneBridge.Instance;
        bool waiting = bridge != null && bridge.CanCheckOutDeparture(n);
        _roomTitle.text = L("Room ", "房间 ") + n + "   ·   " + RoomCaption(2, true);
        _roomHeadline.text = L("Previous owner's guest · no new bill", "接手前入住 · 本店不再收房费");
        _roomDetail.text = L("Check out now or let the guest leave automatically.\nClean and inspect before selling again.",
            "可以现在办理，时间推进后客人也会自行离店。\n退房后，保洁打扫并验房即可重新接客。");
        SetRoomButton(_roomPrimary, _roomPrimaryLabel,
            waiting ? L("Check out now", "办理退房") : L("Leaving", "退房中"), () =>
            {
                bool ok = bridge != null && bridge.TryCheckOutDeparture(n);
                ForceAllRefresh();
                if (ok) ShowToast(n + L(" checked out · ready for cleaning", " 房已退房 · 待清洁"));
            }, waiting, Teal);
        bool greet = Sim.HasPersonalCheckIn();
        SetRoomButton(_roomSecondary, _roomSecondaryLabel, greet ? L("Welcome a guest", "先去接待")
            : L("Go to desk", "回到前台"), () => GoBackToDesk(greet), true, Ink);
    }

    private void ConfigureInvestmentCard(RoomRecord room)
    {
        int n = room.number;
        float quality = Sim.DeliveredQualityOf(n);
        bool priceGap = !RenovationPreview.MeetsQuality(quality, room.tier);
        bool canRaise = room.tier != RoomTier.Better && RenovationPreview.MeetsQuality(quality,
            room.tier == RoomTier.Old ? RoomTier.Basic : RoomTier.Better);
        bool rates = priceGap || canRaise || room.state == RoomSimState.Occupied;
        var p = Sim.Postcard;
        bool isLin = false;
        if (Sim.TryGetActiveStay(n, out var stay))
        {
            isLin = GuestLifeDirector.IsPostcardStay(p, n, stay.reservationId);
            var who = !isLin ? RecoverySegment(stay.segment) : p.visitDay > 0
                ? L("Ms Lin returned", "林女士回访") : L("Ms Lin's first stay", "林女士初住");
            _roomHeadline.text = who + L(" · locked $", " · 锁价 $") + stay.nightlyRate + L("/night", "/晚");
        }
        string listing = L("Quality ", "品质 ") + quality.ToString("P0") + "  ·  " + GameText.T(room.tier.ToString())
            + L(" target ", "标准 ") + DemandModel.ExpectedQualityOf(room.tier).ToString("P0");
        if (room.state == RoomSimState.Ready)
        {
            int price = TodayRate(room.tier);
            int fee = SimMath.RoundToInt(price * SimMath.Clamp01(Sim.CommissionRate));
            _roomTitle.text = n + L("  ·  Ready  ·  $", " 房 · 可入住 · 挂牌 $") + price + L("/night", "/晚");
            _roomHeadline.text = L("If sold $", "如售出 $") + price
                + L(" − fee $", " − 佣金 $") + fee + "  =  $" + (price-fee) + L("/night","/晚");
            listing = L("Example fee ", "按佣金 ") + Sim.CommissionRate.ToString("P0")
                + L(". Empty rooms earn $0. Before fixed costs.", " 试算，未扣固定开支。空置当天无房费。") + "\n" + listing;
        }
        _roomDetail.text = listing + "  ·  "
            + (priceGap ? L("Improve furnishings or reduce the rate.", "低于承诺，可改善家具或调低挂牌。")
                : canRaise ? L("You can list higher for new bookings.", "验收品质已支持更高挂牌。已有订单保留原价。")
                : rates ? L("Existing bookings keep their agreed rate.", "已售房晚保留原价，下次接单前可调价。")
                : L("Review prices after renovating.", "翻新后可按品质调整挂牌。"));
        if (!canRaise && Sim.FirstSalePriority(n))
            _roomDetail.text = L("First sale · staff favour this room for budget guests when old rooms are similar.",
                "首单优先 · 经济客订老房，条件相近时前台优先安排本房。")
                + "\n" + L("No sale, no revenue. Quality ", "空置不收房费。品质 ") + quality.ToString("P0")
                + L("  ·  target ", "  ·  挂牌标准 ") + DemandModel.ExpectedQualityOf(room.tier).ToString("P0");
        if (isLin && p.visitDay > 0)
            _roomDetail.text = L("Direct stay · room bill depends on satisfaction.", "直营免佣，按满意度结算房费。")
                + "\n" + L("Read her letter after close for a grant of $", "打烊后读她的回信，另领纪念金 $") + p.Grant;
        else if (ListedForReturn(n))
        {
            var when = Sim.PostcardProgress();
            _roomDetail.text = L("Ms Lin's return  ·  ", "林女士的回访房  ·  ") + LetterHint()
                + (room.state == RoomSimState.Ready ? "\n" + (when == PostcardStatus.NeedsDesign ?
                    L("Use the studio to reach 8 design points.", "点「设计客房」提高设计评分。")
                    : L("Existing bookings come first. Her invitation remains active.", "已订客人优先。有人入住就等下一次空房。")) : "");
        }
        if (Sim.PreviewVisit(n,out var v))
        {
            if (!isLin) _roomDetail.text = BillReason(v.before) + L("   ·   Net tonight ","   ·   今晚扣佣后 ")
                + BookAmount(v.before.Net) + "\n" + L("Check on this guest before 22:00.", "22 点前可回访，每天一间。");
            SetRoomButton(_roomPrimary,_roomPrimaryLabel,
                L("Check in   ·   Up to ", "回访   ·   最多挽回 ") + BookAmount(v.bestNet-v.before.Net),
                () => OpenGuestNotes(n),true,Teal);
            return;
        }
        SetRoomButton(_roomPrimary, _roomPrimaryLabel,
            rates ? L("REVIEW RATES", "查看挂牌") : L("COMPARE RENOVATIONS", "比较翻新方案"),
            () => ShowRoomPlans(n, rates), true, Teal);
    }

    private void BuildWorkChoices(RoomRecord room)
    {
        int n = room.number;
        if (room.state == RoomSimState.Ruined)
        {
            DispatchComparison(new[] { n }, 0);
            AddPlanButton(L("FREE CLEARING", "免费清理"),
                L("Housekeeping trips ", "保洁往返 ") + JunkClearingModel.VisitsForOneRoom
                + L(" · old furniture", " 趟 · 保留旧家具") + "\n" + ReopeningEstimate(RoomTier.Old, 0),
                () => StartFreeClearing(n), Teal, Sim.CanReclaimRoom(n), true);
            foreach (ReclaimPlanKind kind in Enum.GetValues(typeof(ReclaimPlanKind)))
                AddWorkPlan(QuoteWork(n, kind, default));
            return;
        }
        if (room.state == RoomSimState.Occupied)
        {
            AddInfoCard(L("GUEST IN RESIDENCE", "客人正在入住"),
                L("Check out before renovating.", "待退房后可安排翻新，现有订单保持原价。"), Ink, 78f);
            return;
        }
        if (Sim.CanDecorateRoom(n,out _))
            AddPlanButton(L("Design a signature room   ›", "设计特色房   ›"),
                L("Try a theme free. Reach 8 points, then host a paying guest for a night.",
                    "设计满 8 分，再接待客人结一晚账。\n免费试装，应用时付款。"),
                () => OpenRoomStudio(n), Walnut, true, true);
        foreach (RenovationPlanKind kind in Enum.GetValues(typeof(RenovationPlanKind)))
            AddWorkPlan(QuoteWork(n, null, kind));
    }

    private WorkQuote QuoteWork(int n, ReclaimPlanKind? restore, RenovationPlanKind renovation)
    {
        var q = new WorkQuote { room = n, restoration = restore, renovation = renovation };
        if (restore.HasValue)
        {
            var p = Sim.RestorationTerms(restore.Value);
            q.workshopDue = Sim.WorkshopDue(restore);
            q.title = q.workshopDue > 0 ? L("EXPRESS REPAIR", "加急修旧") : ReclaimName(restore.Value);
            q.baseCost = Sim.QuoteReclaim(restore.Value, 1);
            q.materials = p.materialsPerRoom;
            q.days = p.blockDays;
            q.delivery = q.workshopDue > 0 ? L("Clean & inspected", "含清洁验收，保留磨损")
                : p.keepsOldFurniture ? L("Repair old furniture", "修好旧家具，保留磨损")
                : p.fitsOptionalSlots ? L("Full furniture set", "换全套家具") : L("New bed and bath", "更换床和卫浴");
        }
        else
        {
            var p = Sim.RenovationTerms(renovation);
            q.title = RenovationName(renovation);
            q.baseCost = Sim.QuoteRenovation(renovation, 1);
            q.materials = p.materialsPerRoom;
            q.days = p.blockDays;
            var preview = Sim.PreviewRenovation(n, renovation);
            q.delivery = L("Quality ", "品质 ") + preview.qualityBefore.ToString("P0")
                + " → " + preview.qualityAfter.ToString("P0") + " · "
                + (!preview.hasEssentials ? L("Missing essentials", "缺必需家具")
                    : preview.CanRaiseBand ? L("Can relist as ", "验房后可改挂") + GameText.T(preview.recommendedBand.ToString())
                    : !preview.MeetsRetainedBand ? L("Below current promise", "低于当前承诺")
                    : L("Keep ", "保留") + GameText.T(preview.retainedBand.ToString()) + L(" rate", "档"));
            if (Sim.Rooms.At(n).state != RoomSimState.Blocked)
                q.risk = Sim.AdditionalSoldNightsAtRisk(1, q.days);
        }
        q.handover = Sim.HandoverBand(n, restore, renovation);
        q.relist = HotelGrowth.IsCampaign(Sim.Scale) && q.handover > Sim.Rooms.At(n).tier;
        q.missing = Mathf.Max(0, q.materials - Sim.Materials.Stock);
        q.total = q.baseCost + Sim.Materials.PriceFor(q.missing);
        return q;
    }

    private bool WorkAvailable(WorkQuote q) => q.restoration.HasValue
        ? Sim.CanReclaimRoom(q.room) : Sim.CanRenovateRoom(q.room, q.renovation);

    private void AddWorkPlan(WorkQuote q)
    {
        bool eligible = WorkAvailable(q);
        string reason = !eligible ? L(" · not applicable", " · 暂不适用")
            : Sim.Cash < q.total ? L(" · need $", " · 还差 $") + (q.total - Sim.Cash)
            : q.risk > 0 ? L(" · bookings at risk", " · 有缺房风险") : "";
        string terms = WorkStock(q.materials) + " · "
            + (q.workshopDue > 0 ? WorkshopWait(q.workshopDue) : WorkDays(q.days) + L("", "工期"));
        if (q.missing > 0) terms += L(" · includes ", " · 含补购 ") + q.missing + L(" extra", " 份");
        string description = terms + "\n" + q.delivery;
        if (q.restoration.HasValue)
        {
            var p = Sim.RestorationTerms(q.restoration.Value);
            var band = p.keepsOldFurniture ? RoomTier.Old : p.fitsOptionalSlots ? RoomTier.Better : RoomTier.Basic;
            description = terms + " · " + q.delivery
                + "\n" + ReopeningEstimate(band, q.total, HotelSim.OpensToday(q.workshopDue) ? 0 : q.days);
        }
        AddPlanButton(q.title + "  $" + q.total + reason, description,
            () => ReviewWork(q), q.risk > 0 || Sim.Cash < q.total ? Coral : Teal, eligible, true);
        _drawerContent.GetChild(_drawerContent.childCount - 1).name = "ReviewRoom"
            + (q.restoration?.ToString() ?? q.renovation.ToString());
    }

    private void ReviewWork(WorkQuote q)
    {
        _workReview = q;
        _drawerScrollReset = true;
        ForceDrawerRefresh();
    }

    private bool BuildWorkReview(RoomRecord room)
    {
        var original = _workReview;
        if (original == null) return false;
        if (original.room != room.number || (original.cancel
            ? !Sim.Clearing.IsClearing(room.number) : !WorkAvailable(original)))
        {
            _workReview = null;
            return false;
        }

        int n = room.number;
        if (original.cancel)
        {
            AddSection(L("ROOM ", "房间 ") + n + " · " + ClearingProgress(n),
                L("Cancelling loses all progress. Restarting begins at zero.", "取消后已完成的清废进度会丢失，重新派工从零开始。"));
            AddActionButton(L("KEEP CLEARING", "继续清理"), () => ReviewWork(null), Teal, true);
            AddActionButton(L("DISCARD PROGRESS", "确认放弃进度"), () => {
                if (RoomSelection.Selected != n || _workReview != original) return;
                ReviewWork(null);
                if (Sim.CancelJunkClearing(n))
                {
                    var worker = _sceneDispatcher?.StaffAtRoom(n);
                    if (worker != null && worker.IsClearingDebris) worker.AbortTask();
                    _sceneDispatcher?.RemovePriority(n);
                    _workOrderRoom = 0;
                    ShowToast(L("Clearing cancelled", "已取消清废"));
                    FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
                }
                ForceAllRefresh();
            }, Coral, true);
            return true;
        }

        var q = QuoteWork(n, original.restoration, original.renovation);
        if (HotelSim.OpensToday(original.workshopDue) != HotelSim.OpensToday(q.workshopDue))
        {
            bool later = HotelSim.OpensToday(original.workshopDue);
            AddSection(n + L(" · Delivery changed", " 房 · 交付时间已变"),
                L("No charge. Materials are untouched.", "未扣款，也未消耗材料。"));
            AddInfoCard(later ? L("Ready tomorrow at 08:00", "明早 08:00 可入住")
                    : L("Ready today", "当日可入住"),
                later ? L("Work would now finish after closing. Review the new timing before paying.",
                    "此时开工已赶不上今晚营业。可重新查看报价，或返回选择免费清废。")
                    : L("The workshop schedule changed. Please check the new offer.", "工坊排期有变化，请重新核对报价。"),
                Coral, 94);
            AddActionButton(L("Review new offer", "查看新报价"), () =>
            {
                if (RoomSelection.Selected == n && _workReview == original && WorkAvailable(q))
                    ReviewWork(QuoteWork(n, q.restoration, q.renovation));
            }, Teal, true, "ReviewNewTime");
            AddActionButton(L("Back to plans", "返回比较方案"), () => ReviewWork(null), Ink, true);
            return true;
        }
        int afterPay = Sim.Cash - q.total;
        int wageReserve = Sim.Payroll.Owed + Sim.Shifts.DailyWageCost(Sim.Staff, Sim.Clock.CurrentDay);
        bool space = q.missing == 0 || Sim.MaterialsThatFit(q.missing) == q.missing;
        AddSection(L("ROOM ", "房间 ") + n + " · " + q.title, q.delivery);
        AddInfoCard(L("PAY NOW  $", "本次支付  $") + q.total,
            L("Work $", "工程费 $") + q.baseCost + L(" · materials ", " · 消耗材料 ") + q.materials
            + L(" · buy ", " · 补购 ") + q.missing + L(" for $", " 份 $") + (q.total - q.baseCost)
            + "\n" + L("Cash left $", "余款 $") + afterPay + L(" · after reserving wages $", " · 预留欠薪和今日工资后 $") + (afterPay - wageReserve),
            afterPay < wageReserve ? Coral : Teal, 110f);
        bool choice = q.handover > room.tier;
        q.relist = choice && original.relist;
        string credit = !q.restoration.HasValue
            ? L("Refit · extra booked nights at risk ", "计入翻新 · 新增缺房风险 ") + q.risk + L("", " 间夜")
            : Sim.Refurnishes(q.restoration.Value)
                ? L("Restoration +1  ·  Refitted room +1", "复原 +1  ·  翻新 +1")
                : L("Restoration +1", "复原 +1");
        if (q.workshopDue > 0) ReviewWorkshop(new[] { n }, q.total);
        else
            AddInfoCard(L("Handover after day ", "预计第 ") + (Sim.Clock.CurrentDay + q.days - 1) + L("", " 天打烊后交付"),
                credit + "\n" + (choice ? L("Clean and inspect before selling.", "完工后需清洁验房才能接客。")
                  : L("Clean and inspect before selling. Current rate kept.", "完工后需清洁验房，保留原挂牌。")),
                q.risk > 0 ? Coral : Ink, 96f);
        if (choice) RoomListingChoice(n, q.handover, q.relist, raise => original.relist = raise);
        InvestmentComparison(q, room);
        string label = !space ? L("NOT ENOUGH STORAGE", "仓库空间不足")
            : afterPay < 0 ? L("NEED $", "还差 $") + -afterPay
            : L("PAY AND START  $", "确认开工  $") + q.total;
        AddActionButton(label, () => CommitWork(q, original), Gold, afterPay >= 0 && space, "ConfirmRoomWork");
        if (q.workshopDue > 0)
            AddActionButton(L("Assign free clearing  ·  Save ", "改派保洁清废  ·  省下 ") + BookAmount(q.total), () =>
            {
                if (!_drawerOpen || _workReview != original || RoomSelection.Selected != n || !Sim.CanReclaimRoom(n)) return;
                _workReview = null;
                StartFreeClearing(n);
            }, Teal, true, "SwitchToClearing");
        AddActionButton(L("BACK TO PLANS", "返回比较方案"), () => ReviewWork(null), Ink, true);
        return true;
    }

    private void CommitWork(WorkQuote shown, WorkQuote original)
    {
        if (_workReview != original || RoomSelection.Selected != shown.room || !WorkAvailable(shown)) return;
        var q = QuoteWork(shown.room, shown.restoration, shown.renovation);
        if (q.total != shown.total || q.missing != shown.missing || q.risk != shown.risk
            || HotelSim.OpensToday(q.workshopDue) != HotelSim.OpensToday(shown.workshopDue)
            || q.delivery != shown.delivery || q.handover != shown.handover || Sim.Cash < q.total
            || (shown.relist && (!original.relist || q.handover <= Sim.Rooms.At(q.room).tier)))
        {
            ShowToast(L("The quote changed. Review it again.", "房况或报价有变化，请重新确认。"));
            ForceAllRefresh();
            return;
        }

        string reason;
        var target = new[] { q.room };
        bool ok = q.restoration.HasValue
            ? Sim.TryStartReclaim(q.restoration.Value, target, out reason, shown.relist, buyMissing: true)
            : Sim.TryStartRenovation(q.renovation, target, out reason, shown.relist, buyMissing: true);
        if (ok)
        {
            SetDrawerOpen(false);
            FindRoomBinder(q.room)?.Pulse(1.5f);
            FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
            ShowMoneyBurst(q.title + "  −$" + q.total, Coral);
            ShowToast(q.workshopDue > 0 ? WorkshopNotice(q.workshopDue)
                : L("Work started · ", "已开工 · ") + q.days + L(q.days == 1 ? " day" : " days", " 天工期")
                + (shown.relist ? L(" · rate review on handover", " · 完工达标后提档") : L(" · rate kept", " · 保留挂牌")));
        }
        else ShowToast(GameText.T(reason));
        ForceAllRefresh();
    }
}
