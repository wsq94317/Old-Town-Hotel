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
            _roomDetail.text = GameText.T(kind.name) + " · "
                + (broken.IsUnderRepair ? L("Repair days left ", "维修剩余天数 ") + broken.repairDaysRemaining
                : broken.wrecked ? L("Wrecked. Replace or renovate.", "已损毁，需要替换或翻新。")
                : warranty ? L("Restore condition. Age unchanged.", "恢复健康度，保留家具磨损和原有设计。")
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
        ShowToast(L("Warranty used. Housekeeping can take over.", "保修完成，等待客房部周转。"));
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ForceAllRefresh();
    }

    private void AddFaultChoices(int number)
    {
        if (Sim.HasOpeningWarranty(number))
            AddActionButton(L("COMPLIMENTARY SERVICE", "首间复原房 · 免费保修一次"), () => UseWarranty(number), Teal, true);
        foreach (var item in Sim.Furniture.InRoom(number))
        {
            if (!item.IsFaulted) continue;
            var kind = FurnitureCatalog.Get(item.kindId);
            int id = item.instanceId;
            string fault = GameText.T(kind.name);
            if (item.IsUnderRepair)
            {
                AddInfoCard(fault, L("Repair days left ", "维修剩余天数 ") + item.repairDaysRemaining, Teal, 70);
                continue;
            }
            if (item.IsRepairable)
                AddPlanButton(fault + L(" · repair $", " · 修理 $") + kind.repairCost,
                    kind.repairDays + L(" days · age remains unchanged.", " 天 · 保留旧家具磨损，仍有复发风险。"),
                    () => ServiceFault(number, id, false), GoldDark, Sim.Cash >= kind.repairCost, true);
            else AddInfoCard(fault, L("Wrecked · replace or renovate.", "已损毁，建议换新或翻新。"), Coral, 72);
            if (!item.taped)
                AddPlanButton(fault + L(" · temporary patch $0", " · 应急修补 $0"),
                    L("One night only. Risk of poor reviews, failure and compensation.",
                        "临时应急，次日复发。可能招致差评、损坏和事故赔付。"),
                    () => ServiceFault(number, id, true), Coral, true, true);
        }
    }

    private void ServiceFault(int number, int id, bool patch)
    {
        if (RoomSelection.Selected != number || Sim.Renovations.IsRenovating(number)
            || !Sim.Furniture.TryGet(id, out var item) || item.roomNumber != number) return;
        string reason;
        bool ok = patch ? Sim.TryTapeFurniture(id, out reason) : Sim.TryRepairFurniture(id, out reason);
        if (ok) FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ShowToast(ok ? (patch ? L("Temporary patch applied", "已临时修补一件家具") : L("Repair ordered", "已安排维修"))
            : GameText.T(reason));
        ForceAllRefresh();
    }

    private sealed class WorkQuote
    {
        public int room, baseCost, materials, days, missing, total, risk;
        public ReclaimPlanKind? restoration;
        public RenovationPlanKind renovation;
        public bool cancel;
        public string title, delivery;
    }

    private string SelectedWorkKey()
    {
        int n = RoomSelection.Selected;
        if (n <= 0 || !Sim.Rooms.Contains(n)) return "";
        var room = Sim.Rooms.At(n);
        return room.state + "|" + room.tier + "|" + Sim.Clearing.IsClearing(n)
            + "|" + Sim.Clearing.WorkDoneOn(n) + "|" + Sim.Renovations.DaysRemainingFor(n)
            + "|" + Sim.Payroll.Owed;
    }

    private void ShowRoomPlans(int number, bool rates = false)
    {
        if (!Sim.Rooms.Contains(number)) return;
        if (RoomSelection.Selected != number) SelectRoom(number);
        _leadWithRates = rates;
        _workReview = null;
        _drawerScrollReset = true;
        OpenAssetsForSelectedRoom();
    }

    private string ClearingProgress(int n)
    {
        int visits = JunkClearingModel.VisitsRemaining(Sim.Clearing.WorkDoneOn(n));
        return L("Clearing ", "清废 ") + Sim.Clearing.ProgressOf(n).ToString("P0")
            + L("  ·  trips left ", "  ·  剩余 ") + visits + L("", " 趟");
    }

    private void ConfigureRestorationCard(int number)
    {
        if (Sim.Clearing.IsClearing(number))
        {
            _roomHeadline.text = ClearingProgress(number);
            _roomDetail.text = (Sim.ClearRuinsFirst
                ? L("Housekeeping prioritizes ruins.", "客房部优先清废。")
                : L("Housekeeping prioritizes turnover.", "客房部优先处理退房周转。"))
                + L(" Cleaning and inspection follow.", " 清废后还需清洁、验房。");
            SetRoomButton(_roomPrimary, _roomPrimaryLabel, L("VIEW WORK ORDER", "查看清理工单"),
                () => ShowRoomPlans(number), true, Teal);
            SetRoomButton(_roomSecondary, _roomSecondaryLabel, L("LOCATE", "查看位置"),
                () => FocusRoom(number), true, Ink);
            return;
        }

        _roomHeadline.text = L("REOPEN THIS ROOM", "让这间房重新接客");
        _roomDetail.text = L("Free · ", "免费 · 保洁往返 ") + JunkClearingModel.VisitsForOneRoom
            + L(" trips for an old room. Paid work uses materials and time.",
                " 趟，恢复为旧房。\n付费复原会占用材料和工期，可以更换家具。");
        SetRoomButton(_roomPrimary, _roomPrimaryLabel, L("CLEAR FOR FREE", "免费清理"),
            () => StartFreeClearing(number), Sim.CanReclaimRoom(number), Teal);
        SetRoomButton(_roomSecondary, _roomSecondaryLabel, L("COMPARE", "比较方案"),
            () => ShowRoomPlans(number), true, Ink);
    }

    private void ConfigureInvestmentCard(RoomRecord room)
    {
        int n = room.number;
        float quality = Sim.DeliveredQualityOf(n);
        bool priceGap = !RenovationPreview.MeetsQuality(quality, room.tier);
        bool canRaise = room.tier != RoomTier.Better && RenovationPreview.MeetsQuality(quality,
            room.tier == RoomTier.Old ? RoomTier.Basic : RoomTier.Better);
        bool rates = priceGap || canRaise || room.state == RoomSimState.Occupied;
        if (Sim.TryGetActiveStay(n, out var stay))
            _roomHeadline.text = RecoverySegment(stay.segment) + L(" · locked $", " · 锁价 $")
                + stay.nightlyRate + L("/night", "/晚");
        else if (room.state == RoomSimState.Occupied)
            _roomHeadline.text = L("Inherited stay · no new bill", "接手前已入住 · 本晚不再计费");
        _roomDetail.text = L("Quality ", "实际品质 ") + quality.ToString("P0")
            + L(" · listed ", " · 挂牌 ") + GameText.T(room.tier.ToString()) + "\n"
            + (priceGap ? L("Quality falls short. Review rate or furnishings.", "品质低于承诺，有差评风险。可调价或改善家具。")
                : canRaise ? L("You can list higher for new bookings.", "验收品质已支持更高挂牌。已有订单保留原价。")
                : rates ? L("Existing bookings keep their agreed rate.", "已售房晚保留原价，下次接单前可调价。")
                : L("Renovation renews furniture. You set the rate.", "工程改善家具，挂牌需另行调整。室内设计可接特色委托。"));
        SetRoomButton(_roomPrimary, _roomPrimaryLabel,
            rates ? L("REVIEW RATES", "查看挂牌") : L("COMPARE RENOVATIONS", "比较翻新方案"),
            () => ShowRoomPlans(n, rates), true, Teal);
    }

    private void BuildWorkChoices(RoomRecord room)
    {
        int n = room.number;
        if (room.state == RoomSimState.Ruined)
        {
            if (Sim.Clearing.IsClearing(n))
            {
                AddInfoCard(ClearingProgress(n),
                    L("Your team will clean and inspect the old room after clearing.",
                        "客房部清废完成后会继续清洁、验房，随后可按旧房价接待。"), Teal, 94f);
                AddActionButton(L("CANCEL CLEARING…", "取消清理…"), () =>
                    ReviewWork(new WorkQuote { room = n, cancel = true }), Coral, true);
                return;
            }
            AddPlanButton(L("FREE CLEARING", "免费清理"),
                L("Housekeeping trips ", "保洁往返 ") + JunkClearingModel.VisitsForOneRoom
                + L(" · old room · clean and inspect before sale", " 趟 · 旧房 · 清洁验房后可售"),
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
        foreach (RenovationPlanKind kind in Enum.GetValues(typeof(RenovationPlanKind)))
            AddWorkPlan(QuoteWork(n, null, kind));
    }

    private WorkQuote QuoteWork(int n, ReclaimPlanKind? restore, RenovationPlanKind renovation)
    {
        var q = new WorkQuote { room = n, restoration = restore, renovation = renovation };
        if (restore.HasValue)
        {
            var p = ReclaimPlan.For(restore.Value);
            q.title = ReclaimName(restore.Value);
            q.baseCost = Sim.QuoteReclaim(restore.Value, 1);
            q.materials = p.materialsPerRoom;
            q.days = p.blockDays;
            q.delivery = p.keepsOldFurniture ? L("Repair old furniture", "修好旧家具，保留磨损")
                : p.fitsOptionalSlots ? L("Full furniture set", "换全套家具") : L("New bed and bath", "更换床和卫浴");
            q.delivery += L(" · rate retained", " · 挂牌不变");
        }
        else
        {
            var p = RenovationPlan.For(renovation);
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
                q.risk = AdditionalSoldNightsAtRisk(1, q.days);
        }
        q.missing = Mathf.Max(0, q.materials - Sim.Materials.Stock);
        q.total = q.baseCost + Sim.Materials.PriceFor(q.missing);
        return q;
    }

    private int AdditionalSoldNightsAtRisk(int roomCount, int days)
    {
        int risk = 0;
        for (int d = 0; d < days; d++)
        {
            var night = Sim.OccupancyForNight(Sim.Clock.CurrentDay + d);
            int after = Mathf.Max(0, night.capacity - roomCount);
            risk += Mathf.Max(0, Mathf.Min(night.sold, night.capacity) - after);
        }
        return risk;
    }

    private bool WorkAvailable(WorkQuote q) => q.restoration.HasValue
        ? Sim.CanReclaimRoom(q.room) : Sim.CanRenovateRoom(q.room, q.renovation);

    private void AddWorkPlan(WorkQuote q)
    {
        bool eligible = WorkAvailable(q);
        string reason = !eligible ? L(" · not applicable", " · 暂不适用")
            : Sim.Cash < q.total ? L(" · need $", " · 还差 $") + (q.total - Sim.Cash)
            : q.risk > 0 ? L(" · bookings at risk", " · 有缺房风险") : "";
        string terms = q.materials + L(" materials · ", " 材料 · ") + q.days + L(" days", " 天工期");
        if (q.missing > 0) terms += L(" · includes ", " · 含补购 ") + q.missing + L(" extra", " 份");
        AddPlanButton(q.title + "  $" + q.total + reason, terms + "\n" + q.delivery,
            () => ReviewWork(q), q.risk > 0 || Sim.Cash < q.total ? Coral : Teal, eligible, true);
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
                    ShowToast(L("Clearing cancelled", "已取消清废"));
                    FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
                }
                ForceAllRefresh();
            }, Coral, true);
            return true;
        }

        var q = QuoteWork(n, original.restoration, original.renovation);
        int afterPay = Sim.Cash - q.total;
        int wageReserve = Sim.Payroll.Owed + Sim.Shifts.DailyWageCost(Sim.Staff, Sim.Clock.CurrentDay);
        bool space = q.missing == 0 || Sim.MaterialsThatFit(q.missing) == q.missing;
        AddSection(L("ROOM ", "房间 ") + n + " · " + q.title, q.delivery);
        AddInfoCard(L("PAY NOW  $", "本次支付  $") + q.total,
            L("Work $", "工程费 $") + q.baseCost + L(" · materials ", " · 消耗材料 ") + q.materials
            + L(" · buy ", " · 补购 ") + q.missing + L(" for $", " 份 $") + (q.total - q.baseCost)
            + "\n" + L("Cash left $", "余款 $") + afterPay + L(" · after reserving wages $", " · 预留欠薪和今日工资后 $") + (afterPay - wageReserve),
            afterPay < wageReserve ? Coral : Teal, 110f);
        AddInfoCard(q.days + L(" CLOSES UNTIL HANDOVER", " 次日结后交付"),
            L("Clean and inspect before selling. Rates do not change automatically.",
                "完工后还需清洁验房，挂牌不会自动上涨。")
            + "\n" + (q.restoration.HasValue
                ? L("Counts as a restoration, not a renovation.", "记作复原，不计入百房翻新。")
                : L("Counts as a renovation. Extra booked nights at risk: ", "计入翻新。预计新增缺房风险 ") + q.risk + L("", " 间夜")),
            q.risk > 0 ? Coral : Ink, 110f);
        string label = !space ? L("NOT ENOUGH STORAGE", "仓库空间不足")
            : afterPay < 0 ? L("NEED $", "还差 $") + -afterPay
            : L("PAY AND START  $", "确认开工  $") + q.total;
        AddActionButton(label, () => CommitWork(q, original), Gold, afterPay >= 0 && space);
        AddActionButton(L("BACK TO PLANS", "返回比较方案"), () => ReviewWork(null), Teal, true);
        return true;
    }

    private void CommitWork(WorkQuote shown, WorkQuote original)
    {
        if (_workReview != original || RoomSelection.Selected != shown.room || !WorkAvailable(shown)) return;
        var q = QuoteWork(shown.room, shown.restoration, shown.renovation);
        if (q.total != shown.total || q.missing != shown.missing || q.risk != shown.risk
            || q.delivery != shown.delivery || Sim.Cash < q.total)
        {
            ShowToast(L("The quote changed. Review it again.", "房况或报价有变化，请重新确认。"));
            ForceAllRefresh();
            return;
        }

        if (q.missing > 0 && !Sim.TryBuyMaterials(q.missing))
        {
            ShowToast(L("Unable to restock. Check storage and cash.", "未能补料，请检查仓库和余款。"));
            ForceAllRefresh();
            return;
        }
        string reason;
        var target = new[] { q.room };
        bool ok = q.restoration.HasValue
            ? Sim.TryStartReclaim(q.restoration.Value, target, out reason)
            : Sim.TryStartRenovation(q.renovation, target, out reason);
        if (ok)
        {
            SetDrawerOpen(false);
            FindRoomBinder(q.room)?.Pulse(1.5f);
            FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
            ShowMoneyBurst(q.title + "  −$" + q.total, Coral);
            ShowToast(L("Work started · ", "已开工 · ") + q.days + L(" days, then housekeeping", " 天后交给客房部"));
        }
        else ShowToast(GameText.T(reason));
        ForceAllRefresh();
    }
}
