using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class WorldManagementHud
{
    private StaffRole? _planFor;
    private ShiftTier _proposedTier;
    private int _proposedNights;

    private static string ShiftTitle(ShiftTier tier)
    {
        switch (tier)
        {
            case ShiftTier.Skeleton: return L("Minimum", "基础班");
            case ShiftTier.Lean: return L("Lean", "精简班");
            case ShiftTier.Normal: return L("Normal", "正常班");
            default: return L("Full", "全员班");
        }
    }

    private void RotaOption(Transform row, string id, string label, bool active, Action select)
    {
        AddEmployeeAction(row,label,() => { select(); ForceDrawerRefresh(); },active ? Teal : Paper,true);
        row.GetChild(row.childCount - 1).name = id;
    }

    private void SetOrder(bool clear)
    {
        if (Sim.ClearRuinsFirst == clear) return;
        Sim.ClearRuinsFirst = clear;
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ShowToast(L("Next assignment only. Current job continues.", "从下一单生效，当前任务继续。"));
        ForceAllRefresh();
    }

    private void ShowShiftPlan(StaffRole job)
    {
        _planFor = job;
        _proposedTier = Sim.Shifts.TierOf(job);
        _proposedNights = Sim.Shifts.NightCountOnDuty(Sim.Staff,job);
        _drawerScrollReset = true;
        ForceDrawerRefresh();
    }

    private void ShowServiceOrder(ShiftCapacity current)
    {
        if (current.clearing == 0 || Sim.Clock.CurrentMinute >= PhaseScheduler.CheckInPeakStart ||
            current.forecast.Closed) return;

        var other = Sim.PreviewServiceOrder(!Sim.ClearRuinsFirst);
        var checkout = Sim.ClearRuinsFirst ? other : current;
        var debris = Sim.ClearRuinsFirst ? current : other;
        string row(ShiftCapacity shift) =>
            L("Cleared ", "清完 ") + shift.cleared + "/" + shift.clearing
            + L("  ·  Ready ", "  ·  其中可住 ") + shift.clearedReady
            + L("  ·  Check-ins ", "  ·  全店接待 ") + shift.forecast.CanServe;
        string note = L("By 16:00 in these rooms  ·  All check-ins tonight",
            "清废房看 16:00 进度，接待看今晚全店");
        AddInfoCard(L("Delegated service  ·  ", "托管试算  ·  ") + NumberOfRooms(current.clearing)
            + L(" to clear", " 清废"), L("Checkouts   ", "先退房　") + row(checkout)
            + "\n" + L("Ruins first    ", "先清废　") + row(debris)
            + "\n" + note, Teal, 110);
        _drawerContent.GetChild(_drawerContent.childCount-1).name = "OrderForecast";
    }

    private void BuildRoster()
    {
        if (_planFor.HasValue) { PreviewRota(_planFor.Value); return; }
        int nights = Sim.Shifts.NightStaffOnDuty;
        int days = Sim.Staff.OnDutyCount;
        int off = Mathf.Max(0, Sim.Staff.Count-days-nights);
        string team = L("Day ", "白班 ") + days + L("    Night ", "    夜班 ") + nights + L("    Off ", "    轮休 ") + off;
        var urgent = _sceneDispatcher?.PriorityRooms;
        string queue = urgent != null && urgent.Count > 0
            ? L("Priority room ", "优先工单 ") + urgent[0] + L(" first. Other jobs follow this order.", " 先做。其余按下方顺序。")
            : L("Housekeeping  ·  Select what gets done first", "保洁先做什么？选中项从下一单生效。");
        AddInfoCard(team + L("    ·    Wages ", "    ·    今日工资 ") + BookAmount(TodayWages),
            HousekeepingLoad() + "\n" + queue, Teal, 94);
        var order = CreateEmployeeActionRow();
        RotaOption(order,"CheckoutsFirst",L("Checkouts first","先整理退房"),!Sim.ClearRuinsFirst,()=>SetOrder(false));
        RotaOption(order,"DebrisFirst",L("Ruins first","先清废"),Sim.ClearRuinsFirst,()=>SetOrder(true));
        var current = Sim.CurrentCoverage();
        ShowServiceOrder(current);
        AddSection(CoverageHeadline(current), CoverageHint(current));

        foreach (StaffRole role in new[]{StaffRole.Reception,StaffRole.Housekeeper,StaffRole.Inspector})
        {
            var named = role;
            int day = Sim.Staff.OnDutyCountOfRole(role), onSite = 0, onJob = 0;
            if (TeamSpawner != null)
                foreach (var actor in TeamSpawner.Agents)
                {
                    if (actor == null || actor.Member?.Role != role || actor.ShiftState != StaffShiftState.OnDuty) continue;
                    ++onSite;
                    if (actor.AssignedRoomNumber > 0) ++onJob;
                }
            string status = role == StaffRole.Reception ? DeskAttendance() + "\n" + CurrentCover()
                : L("Arrived ", "已到岗 ") + onSite + L("   ·   Assigned ", "   ·   已接任务 ") + onJob
                    + (onSite < day ? L("   ·   Arriving ", "   ·   到岗中 ") + (day-onSite) : "");
            AddPlanButton(RoleName(role) + L("   ·   Day ", "   ·   白班 ") + day + "/" + CountStaff(role)
                + "   ·   " + ShiftTitle(Sim.Shifts.TierOf(role)), status, () => ShowShiftPlan(named),
                onSite == 0 && day == 0 ? Coral : Teal, true, true);
            _drawerContent.GetChild(_drawerContent.childCount-1).name = "Shift" + role;
        }
        StaffButton("RecruitStaff",L("Recruit employees", "招聘员工"),() => SwitchTeamView(TeamView.Hiring),Ink);
    }

    private static string ShiftNames(List<string> entries)
    {
        int n = Mathf.Min(3,entries.Count);
        if (n == 0) return "—";
        return string.Join(GameText.UseChinese ? "、" : ", ",entries.GetRange(0,n)) +
            (n < entries.Count ? " +" + (entries.Count-n) : "");
    }

    private string CurrentCover()
    {
        var nights = new List<string>();
        foreach (var entry in Sim.Staff.Entries)
            if (entry.member?.Role == StaffRole.Reception && Sim.Shifts.IsOnNightShift(entry.staffId))
                nights.Add(StaffAgentSpawner.GivenName(entry.member));
        if (nights.Count > 0) return L("Night ", "夜班 ") + ShiftNames(nights) +
            L("   ·   Close queue limit ", "   ·   打烊最多接 ") + NightDeskModel.CapacityFor(nights.Count) + L("", " 单");
        return CountStaff(StaffRole.Reception) < 2 ? L("Night cover requires two receptionists.", "前台满两人才能排夜班。")
            : L("Tap to schedule night cover.", "点此安排夜班，处理打烊时的排队客人。");
    }

    private void PreviewRota(StaffRole role)
    {
        int total = CountStaff(role);
        var current = Sim.Shifts.TierOf(role);
        int night = Sim.Shifts.NightCountOnDuty(Sim.Staff,role);
        int max = Mathf.Max(0,Mathf.Min(ServiceCapacityModel.MaxDeskPosts,total-1));
        _proposedNights = Mathf.Clamp(_proposedNights,0,max);
        var dayTeam = new List<string>();
        var nightTeam = new List<string>();
        int nightBonus = 0;
        bool weekend = PricingPolicy.IsWeekend(Sim.Clock.CurrentDay);
        var preview = Sim.Shifts.Preview(Sim.Staff,Sim.Clock.CurrentDay,role,_proposedTier,_proposedNights,
            report: (member, working, atNight) =>
            {
                if (!working && !atNight) return;
                int basePay = ShiftPremium.WageFor(member.DailyWage,ShiftSlot.Day,weekend);
                int pay = atNight ? ShiftPremium.WageFor(member.DailyWage,ShiftSlot.Night,weekend) : basePay;
                nightBonus += pay-basePay;
                (atNight ? nightTeam : dayTeam).Add(StaffAgentSpawner.GivenName(member) + " " + BookAmount(pay));
            });
        int target = ShiftPlan.DayTarget(total,_proposedTier);
        int cap = total - preview.night;
        string heading = RoleName(role) + L("   ·   Staff ", "   ·   共 ") + total
            + L("   ·   Day target ", " 人   ·   白班目标 ") + target;
        string reason = target > cap ? L("Night staff rest. Only ", "夜班白天休息，最多 ") + cap + L(" can work by day.", " 人能上白班。")
            : L("Round the target to staff. Keep one by day.", "按总人数取整。先留夜班，白班至少留一人。");
        AddSection(heading, reason);
        var choices = CreateEmployeeActionRow();
        foreach (ShiftTier tier in Enum.GetValues(typeof(ShiftTier)))
        {
            var option = tier;
            RotaOption(choices, "Tier" + tier, ShiftTitle(tier) + " " + Mathf.RoundToInt(ShiftPlan.FractionOf(tier)*100) + "%",
                tier == _proposedTier,()=>_proposedTier=option);
        }
        if (role == StaffRole.Reception)
        {
            AddSection(L("Night cover  ·  ", "夜班前台  ·  ") + (max == 0 ? L("Need another hire", "需先增聘一人") :
                L("Up to ", "打烊最多接 ") + NightDeskModel.CapacityFor(preview.night) + L(" in queue"," 单")),
                L("Queue at closing only. Night premium +50% of base.", "仅处理打烊时剩余排队，夜班另加底薪的 50%。"));
            if (max > 0)
            {
                var nights = CreateEmployeeActionRow();
                for (int i = 0; i <= max; ++i)
                {
                    int n = i;
                    RotaOption(nights,"Night"+n,n == 0 ? L("None","不排夜班") : n + L(" at night"," 人值夜"),
                        _proposedNights == n,()=>_proposedNights=n);
                }
            }
        }
        else AddInfoCard(L("Work waiting", "当前积压"), HousekeepingLoad() + "\n" + RoleConsequence(role),Teal,82);

        int day = Sim.Staff.OnDutyCountOfRole(role);
        int change = preview.wages - TodayWages;
        bool different = current != _proposedTier || night != _proposedNights;
        string after = L("Day ","白班 ") + day + " → " + preview.day + L("    Night ","    夜班 ") + night + " → " + preview.night;
        string pay = L("Team wages ", "全店今日工资 ") + BookAmount(TodayWages) + " → " + BookAmount(preview.wages)
            + "   (" + BookSigned(change) + ")";
        string outcome = L("Day   ", "白班   ") + ShiftNames(dayTeam);
        if (role == StaffRole.Reception)
            outcome += "\n" + L("Night   ", "夜班   ") + ShiftNames(nightTeam) +
                (preview.night == 0 ? "" : L("   ·   incl. ", "   ·   含补贴 ") + BookSigned(nightBonus));
        else outcome += "\n" + (preview.day < day ? L("Active jobs may be interrupted.", "白班减少，可能中断正在处理的工单。")
            : L("On arrival, staff take new jobs.", "到岗后开始接新工单。"));
        AddInfoCard(after,outcome,preview.day < day ? Coral : Teal,92);
        string follow = weekend ? L("Includes weekend pay. The plan carries over.", "已含周末加薪。以后沿用这份班表。")
            : L("Shifts carry over. Weekends add 30% of base.", "以后沿用这份班表，周末另加底薪的 30%。");
        AddInfoCard(pay,follow,Teal,72);
        if (different) CoverageCard(Sim.PreviewCoverage(role,_proposedTier,_proposedNights), role);
        ShiftTier selected = _proposedTier;
        int pending = _proposedNights;
        StaffButton("ApplyShift",different ? L("Apply schedule","应用班表") : L("Current schedule","当前班表"),() =>
        {
            if (_planFor != role || _teamView != TeamView.Rota || !_drawerOpen || _tab != DeskTab.Staff) return;
            if (!different || selected != _proposedTier || pending != _proposedNights ||
                current != Sim.Shifts.TierOf(role) || night != Sim.Shifts.NightCountOnDuty(Sim.Staff,role)) return;
            var check = Sim.Shifts.Preview(Sim.Staff,Sim.Clock.CurrentDay,role,_proposedTier,_proposedNights);
            if (check != preview) { ForceDrawerRefresh(); return; }
            Sim.Shifts.SetTier(role,_proposedTier);
            if (role == StaffRole.Reception) Sim.Shifts.SetNightCount(role,_proposedNights);
            _planFor = null;
            ApplyRota();
        },Teal,different);
        StaffButton("KeepShift", L("Back without changes","返回班表，不改动"),()=>SwitchTeamView(TeamView.Rota),Ink);
    }
}
