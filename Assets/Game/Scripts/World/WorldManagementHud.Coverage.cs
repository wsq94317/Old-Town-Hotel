public sealed partial class WorldManagementHud
{
    // Compare today's outstanding work, with the same tickets on both sides.
    // One-off cash costs are shown separately from today's recurring payroll.
    private static string CoverageHeadline(ShiftCapacity current)
    {
        var f = current.forecast;
        if (f.Closed) return L("Trading day closed", "今天已结账");
        if (f.Remaining == 0) return L("No arrivals left today", "今日没有待接订单");
        return L("Delegated estimate   ", "托管预计可接   ") + f.CanServe + " / " + f.Remaining
            + L(" arrivals", " 单");
    }

    private string CoverageHint(ShiftCapacity current)
    {
        if (current.forecast.TooLate > 0)
            return L("Desk may run late. Try another post or night cover.", "前台可能来不及办完，试排白班或夜班。");
        if (Sim.Clock.CurrentMinute >= PhaseScheduler.CheckInPeakStart)
            return current.forecast.ShortOfRooms > 0
                ? L("Delegated cleaning is over. Check repairs or help a guest in person.",
                    "托管保洁已收工。可检查维修或亲自整备房间。")
                : L("Cleaning is done for this shift. Check reception cover.", "托管保洁已收工，可检查前台和夜班。");
        if (current.forecast.ShortOfRooms > 0)
        {
            if (current.clearing > 0 && current.cleared == 0 && current.workload > current.turned)
                return L("Clearing may stall. Compare the two priorities or add staff.",
                    "清废可能排不上。先比较优先顺序，或加派人手。");
            return current.workload > current.turned
                ? L("Rooms may run short. Try cleaning or inspection.", "可能缺房，试排保洁和验房。")
                : L("Rooms may run short. Check repairs and projects.", "可用房源不足，先看维修和工程。");
        }
        if (current.clearedReady < current.clearing && current.forecast.Remaining > 0)
            return L("Enough for tonight. Extra staff could help reopen rooms.",
                "今晚预计够住。若想早开新房，可试排更多人手。");
        return L("Compare a shift before you commit.", "点岗位试排，确认后才生效。");
    }

    private static string HireImpact(ShiftCapacity current, ShiftCapacity trial, StaffRole role)
    {
        int added = trial.forecast.CanServe - current.forecast.CanServe;
        int jobs = trial.turned - current.turned;
        if (added != 0)
            return (added > 0 ? L("Extra stays ", "多接 ") : L("Fewer stays ", "少接 ")) +
                System.Math.Abs(added) + L("   ·   After wages ", " 单   ·   扣工资后 ") +
                BookSigned(trial.AfterWagesChange(current));
        if (trial.clearedReady > current.clearedReady)
            return L("More ruins ready by 16:00   +", "16:00 前清废房可多开 ")
                + (trial.clearedReady - current.clearedReady) + L("", " 间");
        if (jobs > 0) return L("More rooms by 16:00   +", "16:00 前可多整理 ") + jobs + L("", " 间");
        if (role == StaffRole.Reception && trial.posts > current.posts)
            return L("Same bookings, shorter waits possible", "可接单量相同，可缩短排队");
        if (role == StaffRole.Housekeeper && trial.cleaners > current.cleaners)
            return L("Faster cleaning, same bookings", "可加快保洁，可接单量相同");
        if (role == StaffRole.Inspector && trial.inspectors > current.inspectors)
            return L("Faster checks, same bookings", "可加快验房，可接单量相同");
        return L("No extra bookings today", "今日可接单量不增加");
    }

    private void CoverageCard(ShiftCapacity trial, StaffRole role, bool hiring = false)
    {
        ShiftCapacity current = Sim.CurrentCoverage();
        if (current.forecast.Closed) return;
        int after = trial.AfterWagesChange(current);
        int income = trial.TodayRoomSales - current.TodayRoomSales;
        int next = trial.forecast.NextCloseNet - current.forecast.NextCloseNet;
        int pay = trial.wages - current.wages;
        string heading = L("Change after wages   ", "扣工资后合计变化   ") + BookSigned(after)
            + (hiring ? L("   ·   Fee separate", "   ·   签约费另计") : "");
        string body = L("Today after fees ", "今日房费扣佣金 ") + BookSigned(income)
            + L("   ·   Pay ", "   ·   工资 ") + BookSigned(pay);
        if (next != 0)
            body += L("\nNight arrivals, due next close ", "\n夜班房费扣佣金，次日结算 ") + BookSigned(next);
        var f = trial.forecast;
        body += "\n" + (f.Remaining == 0 ? L("No arrivals left", "已无待接订单")
            : L("Can serve ", "预计可接 ") + current.forecast.CanServe + " → " + f.CanServe + " / " + f.Remaining
              + L("", " 单"));
        if (role == StaffRole.Reception)
        {
            if (trial.nightSlots + current.nightSlots > 0)
                body += L("   ·   By night ", "   ·   其中夜班 ") + current.forecast.ViaNight + " → " + f.ViaNight;
            else body += L("   ·   Desks ", "   ·   日间柜台 ") + current.posts + " → " + trial.posts;
        }
        else if (Sim.Clock.CurrentMinute < PhaseScheduler.CheckInPeakStart)
        {
            body += L("\nTurnovers by 16:00   ", "\n16:00 前整理 ") + current.turned + " → " + trial.turned +
                " / " + trial.workload + L(" jobs", " 间");
            if (current.clearing > 0)
                body += L("\nRuins cleared ", "\n清废完成 ") + current.cleared + " → " + trial.cleared
                    + L("  ·  Ready ", "  ·  其中可住 ") + current.clearedReady + " → " + trial.clearedReady;
        }
        else body += L("\nCleaning shift ended at 16:00.", "\n16:00 托管保洁已结束。");
        body += L("\nEstimate at delegated pace. Excludes extras.", "\n按托管速度估算，只计待接订单房费和工资变化。");
        AddInfoCard(heading, body, after > 0 ? Teal : after < 0 ? Gold : BookRule, 112);
        _drawerContent.GetChild(_drawerContent.childCount - 1).name = "ShiftImpact";
    }
}
