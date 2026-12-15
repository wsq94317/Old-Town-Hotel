using System;
using System.Collections.Generic;

public sealed partial class WorldManagementHud
{
    private bool _batchRelist;

    private static string WorkDays(int count) => count + L(count == 1 ? " day" : " days", " 天");
    private static string WorkStock(int count) => count + L(count == 1 ? " supply" : " supplies", " 份材料");
    private int TodayRate(RoomTier band) => Sim.Pricing.PriceFor(Sim.Clock.CurrentDay, band);

    private static string WorkshopTime(int due) => HotelSim.OpensToday(due)
        ? OrderHour(due) : L("Tomorrow 08:00", "明早 08:00");

    // Keep the payment controls stable while time runs. Rebuild on a
    // change of delivery window or the loss of same-day handover.
    private int WorkshopKey(int count)
    {
        int due = Sim.WorkshopDue(ReclaimPlanKind.PatchUp, count);
        if (due == 0) return 0;
        if (!HotelSim.OpensToday(due)) return -1;
        return due / 5 + 1000 * ((due - Sim.Clock.CurrentMinute) / 5);
    }

    private string WorkshopWait(int due) => HotelSim.OpensToday(due)
        ? (due - Sim.Clock.CurrentMinute) + L(" min", " 分钟") : WorkshopTime(due);

    private string WorkshopNotice(int due) => L("Ready ", "可入住 ") + WorkshopTime(due)
        + L(" · inspected", " · 含清洁验收");

    private void DispatchComparison(IReadOnlyList<int> rooms, int payment)
    {
        if (!Sim.TryCompareRestoration(rooms, out var plan)) return;
        var crew = plan.staff;
        bool paid = payment > 0 && plan.HasWorkshop;
        string title = paid
            ? L("Delegated  ·  Free ", "若托管  ·  保洁接 ") + crew.CanServe
                + L("  /  Express ", " 单  ·  工坊接 ") + plan.workshop.CanServe + L(" check-ins", " 单")
            : L("Free clearing  ·  Check-ins ", "委派清废  ·  预计接待 ") + plan.before.CanServe + " → " + crew.CanServe
                + L(" / ", " 单  /  待接 ") + crew.Remaining;
        string detail = Sim.Clock.CurrentMinute >= PhaseScheduler.CheckInPeakStart
            ? L("Delegated cleaning ended at 16:00.", "16:00 托管保洁已收工。")
            : L("Ready by 16:00 with staff  ", "保洁预计在 16:00 前备好本批 ") + plan.staffReady + "/" + rooms.Count
                + L(" rooms.", " 间。");
        if (paid)
        {
            bool same = plan.ExtraCheckIns == 0 && plan.ExtraTonight == 0 && plan.ExtraNextClose == 0;
            int net = plan.ExtraTonight - payment;
            detail += "\n" + (same
                ? L("Same sales. Keep ", "预计回款相同，免费清废可省 ") + BookAmount(payment) + L(" with staff.", "。")
                : net < 0 ? L("Express leaves ", "今晚选加急比清废少留 ") + BookAmount(-net) + L(" less tonight.", "。")
                : net > 0 ? L("Express leaves ", "今晚选加急比清废多留 ") + BookAmount(net) + L(" more tonight.", "。")
                : L("Same net amount tonight.", "扣款后，两种方案今晚结余相同。"));
            if (plan.ExtraNextClose != 0)
                detail += L("  ·  Next close ", "  ·  次日晚结 ") + BookSigned(plan.ExtraNextClose);
        }
        else if (crew.CanServe < plan.before.CanServe)
            detail += L("\nClearing slows other jobs. Check shift priorities.",
                "\n占用保洁会耽误其他房间。可去排班调整优先顺序。");
        else if (crew.CanServe == plan.before.CanServe && crew.Remaining > 0)
            detail += L("\nNo extra arrivals served tonight.", "\n今晚预计不会多接客。");
        else if (crew.CanServe > plan.before.CanServe)
            detail += L("\nEst. sales after fees tonight  ", "\n预计当晚回款变化，已扣佣金  ")
                + BookSigned(crew.AdditionalNet - plan.before.AdditionalNet);
        AddInfoCard(title, detail, paid ? Walnut : Teal, 92);
        _drawerContent.GetChild(_drawerContent.childCount-1).name = "ClearingForecast";
    }

    private void ReviewWorkshop(IReadOnlyList<int> numbers, int total)
    {
        int count = numbers.Count;
        int due = Sim.WorkshopDue(ReclaimPlanKind.PatchUp,count);
        int work = HotelSim.WorkshopMinutes * count;
        int wait = Math.Max(0, due - Sim.Clock.CurrentMinute - work);
        string title = HotelSim.OpensToday(due)
            ? L("Ready in ", "预计 ") + WorkshopWait(due) + L("  ·  inspected", "后可入住 · 含清洁验收")
            : L("Ready tomorrow at 08:00", "明早 08:00 直接可住 · 含清洁验收");
        string terms = (wait == 0 ? "" : L("Queue ", "排队 ") + wait + L(" min + ", " 分钟 + "))
            + L("Crew ", "外包 ") + work + L(" min", " 分钟")
            + (count == 1 ? L(" · Keeps old rate", " · 老房原档") : L(" · All rooms together", " · 整批交付"));
        AddInfoCard(title, terms + "\n" + L("Restored +", "复原 +") + count
            + L(" · No refit credit. The crew cleans.", " · 不计翻新，不占保洁人手。"), Teal, 94);

        var before = Sim.PreviewTonight(_turnovers);
        var after = Sim.PreviewWorkshop(count, _turnovers);
        int more = after.CanServe - before.CanServe;
        int receipts = after.AdditionalNet - before.AdditionalNet;
        string caption = L("In person tonight  ", "现场预计再接 ") + before.CanServe + " → " + after.CanServe
            + L("  /  ", " 单  /  待接 ") + before.Remaining;
        // This comparison is with no order. It includes supper and commissions
        // on the same arrival list, not income from migrating a guest between rooms.
        string reason = L("Est. extra sales ", "全店回款变化 ") + BookSigned(receipts)
            + L("  ·  Less work cost ", "  ·  扣款后净变化 ") + BookSigned(receipts - total) + "\n"
            + (!HotelSim.OpensToday(due)
                ? L("Too late for tonight. Free clearing takes staff time.",
                    "赶不上今晚接客。也可派保洁免费清废，需要占用人手。")
                : more > 0 || receipts > 0
                    ? L("Versus no work. Rooms and supper, after fees. Sales may vary.",
                        "与暂不施工相比，含扣佣房费和晚餐。以实际入住为准。")
                    : L("No extra guests expected. Free clearing saves cash if staff have time.",
                        "今晚预计不会多接客。保洁有空可免费清废，省下工程款。"));
        AddInfoCard(caption, reason, receipts > 0 ? Teal : Walnut, 97);
        _drawerContent.GetChild(_drawerContent.childCount-1).name = "WorkshopForecast";
        DispatchComparison(numbers, total);
    }

    private string ListingTerms(SimRenovationJob job, int n)
    {
        bool raise = job.relist.Contains(n);
        return raise ? L("Raise the rate if quality allows. Existing bookings keep their price.",
            "完工后按品质提档，已有订单保留原价。")
            : L("Keep the current rate. You can change this in Work details.", "完工后保留挂牌，可在施工详情修改。");
    }

    private void ShowListingChoice(bool raise, Action<bool> change, string keep, string up)
    {
        var row = CreateEmployeeActionRow();
        BatchChoice(row, "KeepWorkRate", keep, () => change(false), !raise);
        BatchChoice(row, "RaiseWorkRate", up, () => change(true), raise);
    }

    // Today's prices are a comparison. The tier is chosen when work finishes,
    // so a weekend, a new multiplier or an existing reservation may differ.
    private void RoomListingChoice(int number, RoomTier target, bool raise, Action<bool> change)
    {
        RoomTier current = Sim.Rooms.At(number).tier;
        int old = TodayRate(current), next = TodayRate(target);
        AddSection(L("New bookings  ·  up to +$", "新单挂牌  ·  每晚可上调 $") + (next - old)
            + L(" a night", ""),
            L("Today's prices. Raise only if quality allows. Bookings keep their original rate.",
              "按今日价格对比。完工品质达标才提档，已有订单仍按原价结算。"));
        ShowListingChoice(raise, change, L("Keep  $", "保留  $") + old, L("Raise to  $", "提档至  $") + next);
    }

    private void DuringConstruction(SimRenovationJob job, int number)
    {
        if (job.Express)
        {
            AddInfoCard(L("Rate at handover", "交付挂牌"), L("Old room · ready for guests on delivery.",
                "仍按老房挂牌，验收交付后即可接客。"), Ink, 68);
            return;
        }
        ReclaimPlanKind? plan = job.isReclaim ? job.reclaimKind : (ReclaimPlanKind?)null;
        var target = Sim.HandoverBand(number, plan, job.planKind);
        if (target <= Sim.Rooms.At(number).tier)
        {
            AddInfoCard(L("Rate at handover", "交付挂牌"), L("Current band. Review after inspection.",
                "保留当前挂牌档，验房后可重新定价。"), Ink, 68);
            return;
        }
        RoomListingChoice(number, target, job.relist.Contains(number), raise =>
        {
            if (RoomSelection.Selected != number || !Sim.SetHandoverListing(number, job.jobId, raise)) return;
            _roomStateKey = "";
            FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
            ShowToast(raise ? L("Rate review scheduled", "已安排完工后按品质提档")
                : L("Current rate kept", "已改为保留原挂牌"));
        });
    }

    private int EligibleForRaise(HotelSim.FloorOrder order)
    {
        if (order.Free) return 0;
        int count = 0;
        foreach (int room in order.numbers)
            if (Sim.HandoverBand(room, order.restoration, order.renovation.GetValueOrDefault())
                > Sim.Rooms.At(room).tier) count++;
        return count;
    }

    private void BatchListingChoice(HotelSim.FloorOrder order)
    {
        int count = EligibleForRaise(order);
        if (count == 0) { _batchRelist = false; return; }
        AddSection(L("Eligible at handover  ·  ", "预计可提档  ·  ") + NumberOfRooms(count),
            L("Review each room at handover. Existing bookings keep their price.",
                "逐间按实际交付品质判断，达标才提档。原预订保留锁价。"));
        ShowListingChoice(_batchRelist, value => _batchRelist = value,
            L("Keep rates", "保留原挂牌"), L("Raise if eligible", "达标后提档"));
    }
}
