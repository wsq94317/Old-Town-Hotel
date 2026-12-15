using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class WorldManagementHud
{
    private enum PersonnelChoice { None, Manage, Raise, Dismiss }
    private StaffMember _candidate, _employee;
    private bool _hireFullDay;
    private PersonnelChoice _personnelChoice;
    private StaffAgentSpawner _teamSpawner;
    private int _staffPage;

    private int TodayWages => Sim.Shifts.DailyWageCost(Sim.Staff, Sim.Clock.CurrentDay);
    private StaffAgentSpawner TeamSpawner => _teamSpawner != null ? _teamSpawner :
        _teamSpawner = FindFirstObjectByType<StaffAgentSpawner>();

    private StaffAgent WorkerFor(StaffMember member)
    {
        var spawner = TeamSpawner;
        if (spawner != null)
            foreach (var agent in spawner.Agents)
                if (agent != null && agent.Member == member) return agent;
        return null;
    }

    private static string EmployeeName(StaffMember member)
    {
        string name = StaffAgentSpawner.GivenName(member);
        return name == member.Role.ToString() ? RoleName(member.Role) : name + "  ·  " + RoleName(member.Role);
    }

    private string WorkerStatus(StaffMember member)
    {
        var host = HotelSimSceneBridge.Instance;
        if (host != null && host.TryGetStaffEntry(member, out var entry))
        {
            if (Sim.Shifts.IsOnNightShift(entry.staffId)) return L("Night shift","值夜班");
            if (!entry.IsOnDuty) return L("Off duty","今天轮休");
        }
        var actor = WorkerFor(member);
        if (actor == null || actor.ShiftState == StaffShiftState.OffShift) return L("Joining shift","准备到岗");
        int number = actor.AssignedRoomNumber;
        int floor = number > 0 && Sim.Rooms.Contains(number) ? Sim.Rooms.At(number).floor : actor.CurrentFloor;
        return (floor+1) + "F   " + (number > 0 ? number + "   " : "") + WorkerTaskFeedback.Activity(actor);
    }

    // The roster records pay eligibility. A newly hired actor may still be
    // crossing the lobby. Refresh on status changes, not every metre walked.
    private int PeopleKey()
    {
        if (_teamView == TeamView.Hiring || TeamSpawner == null) return 0;
        int key = 0;
        unchecked
        {
            foreach (var a in TeamSpawner.Agents)
            {
                if (a == null) continue;
                key = key*31 + a.GetInstanceID();
                key = key*31 + (int)a.ShiftState;
                key = key*31 + (int)a.ActivityState;
                key = key*31 + a.AssignedRoomNumber;
                key = key*31 + a.CurrentFloor;
                key = key*31 + (a.Member?.Morale ?? 0);
            }
        }
        return key;
    }

    private static string Skills(StaffMember member) =>
        L("Speed ", "速度 ") + member.Attributes.Speed + L("    Quality ", "    质量 ") + member.Attributes.Quality
        + L("    Stamina ", "    体力 ") + member.Attributes.Stamina;

    private void ReviewCandidate(StaffMember member)
    {
        SwitchTeamView(TeamView.Hiring);
        _candidate = member;
        _hireFullDay = false;
        _tab = DeskTab.Staff;
        if (!_drawerOpen) SetDrawerOpen(true);
    }

    private void BuildHiringBoard()
    {
        var board = FindFirstObjectByType<HiringInteraction>();
        if (board == null) return;
        var pool = board.Candidates;
        if (_candidate != null)
        {
            foreach (var item in pool)
            {
                if (item != _candidate) continue;
                ReviewContract(board, item);
                return;
            }
            _candidate = null;
        }
        var current = Sim.CurrentCoverage();
        AddSection(L("Candidates today  ·  ", "今日候选  ·  ") + pool.Count,
            CoverageHeadline(current) + L(". Fee separate. New names tomorrow.", "。签约费另计，明天更新。"));
        foreach (var p in pool)
        {
            var candidate = p;
            var quote = Sim.Shifts.Preview(Sim.Staff, Sim.Clock.CurrentDay, p.Role, hire:p);
            var trial = Sim.PreviewCoverage(p.Role, hire:p);
            string effect = quote.startsToday || quote.startsTonight ? HireImpact(current,trial,p.Role)
                : L("Compare a full shift before signing", "签约前可试排全员班");
            AddPlanButton(EmployeeName(p) + L("   ·   Fee $","   ·   签约费 $") + board.SigningCostFor(p),
                (board.IsLocalReferral(p) ? L("Local referral · ", "街坊推荐 · ") : "")
                + L("Base $", "日薪 $") + p.DailyWage + "   ·   " + (quote.startsToday ? L("Day shift", "今天白班")
                : quote.startsTonight ? L("Night shift", "今晚值班") : L("Off today", "今天轮休"))
                + "\n" + effect, () => ReviewCandidate(candidate),
                trial.forecast.CanServe > current.forecast.CanServe ? Gold : Teal, true);
        }
    }

    private void ReviewContract(HiringInteraction board, StaffMember candidate)
    {
        int fee = board.SigningCostFor(candidate);
        StaffRole role = candidate.Role;
        var standard = Sim.Shifts.Preview(Sim.Staff, Sim.Clock.CurrentDay, role, hire:candidate);
        bool choice = !standard.startsToday && !standard.startsTonight && Sim.Shifts.TierOf(role) != ShiftTier.Full;
        bool full = _hireFullDay && choice;
        ShiftTier tier = full ? ShiftTier.Full : Sim.Shifts.TierOf(role);
        var quote = full ? Sim.Shifts.Preview(Sim.Staff, Sim.Clock.CurrentDay, role, tier, hire:candidate) : standard;
        int people = Sim.Staff.OnDutyCountOfRole(role);
        string shift = quote.startsToday ? L("Day shift", "今天白班") :
            quote.startsTonight ? L("Night shift", "今晚值班") : L("Off today", "今天轮休");
        AddSection(EmployeeName(candidate) + "   ·   " + shift,
            (board.IsLocalReferral(candidate) ? L("Local referral   ·   ", "街坊推荐   ·   ") : "") + Skills(candidate));
        AddInfoCard(L("Signing fee ", "签约费 ") + BookAmount(fee) +
            (Sim.Cash >= fee ? L("   ·   Cash left ", "   ·   剩余现金 ") + BookAmount(Sim.Cash-fee)
                             : L("   ·   Short ", "   ·   现金还差 ") + BookAmount(fee-Sim.Cash)),
            L("One payment of two base days. Base wage $", "一次支付两天底薪。约定日薪 $") + candidate.DailyWage
            + L(" per day.", "。"), Gold, 72);
        if (choice)
        {
            var row = CreateEmployeeActionRow();
            RotaOption(row, "HireKeepRota", L("Keep shifts", "沿用班表"), !full, () => _hireFullDay = false);
            RotaOption(row, "HireFullRota", L("Try full shift", "试排全员班"), full, () => _hireFullDay = true);
        }
        AddInfoCard(RoleName(role) + L(" by day ", "白班 ") + people + " → " + quote.day
            + L("   ·   Team wages ", "   ·   今日工资 ") + BookAmount(TodayWages) + " → " + BookAmount(quote.wages),
            full ? L("Full days for this role from now on. Nights stay the same.", "本岗位今后全员上白班，已排夜班的人除外。")
                : quote.startsToday ? RoleConsequence(role) : quote.startsTonight
                ? L("Covers the queue at closing.", "只处理打烊时的排队客人。")
                : L("Off today. Change shifts first.", "今天轮休，调整班表后才能上岗。"), Teal, 76);
        CoverageCard(Sim.PreviewCoverage(role,tier,hire:candidate), role, hiring:true);
        HireWeekCard(Sim.ReviewHire(candidate, fee, tier), fee, quote.startsToday || quote.startsTonight);
        StaffButton("HireConfirm", Sim.Cash < fee ? L("Short $","还差 $") + (fee-Sim.Cash)
            : (full ? L("Sign & apply full shift · ", "签约并应用全员班 · ") : L("Sign ", "签约 ")) + candidate.DisplayName + "  " + BookSigned(-fee), () =>
        {
            if (_candidate != candidate || _teamView != TeamView.Hiring || _tab != DeskTab.Staff || !_drawerOpen) return;
            if (full != (_hireFullDay && choice) || fee != board.SigningCostFor(candidate)
                || quote != Sim.Shifts.Preview(Sim.Staff,Sim.Clock.CurrentDay,role,
                    full ? ShiftTier.Full : Sim.Shifts.TierOf(role),hire:candidate))
            { ForceDrawerRefresh(); return; }
            _candidate = null;
            if (board.HireCandidate(candidate, full)) ShowEmployee(candidate);
            else ForceAllRefresh();
            ShowToast(board.LatestStory);
        }, Teal, Sim.Cash >= fee);
        StaffButton("HireCancel", L("Back to candidates", "返回候选名单"), () => SwitchTeamView(TeamView.Hiring), Ink);
    }

    private void HireWeekCard(HireWeek week, int fee, bool scheduled)
    {
        string title = L("7 days incl. today   ·   Extra cost ", "从今天起 7 天   ·   多支出 ") + BookAmount(week.cost);
        string body = L("Fee ", "签约费 ") + BookAmount(fee) + L("   ·   Payroll change ", "   ·   工资变化 ")
            + BookSigned(week.extraPay) + L(" over 7 days.", "，按这份班表。");
        if (!scheduled)
            body += L("\nNo shifts for this hire. Change the rota to put them to work.",
                "\n按这份班表，新人整周轮休。可试排全员班。");
        else if (week.cost > 0 && week.Nights.HasValue)
            body += L("\nTo cover it, sell about ", "\n约需多卖 ") + week.Nights.Value
                + L(" extra nights at the old room rate, ~", " 晚旧房，平均扣佣后 ")
                + BookAmount(week.example.NetPerSale) + L(" per night after fees.", " / 晚。");
        else if (week.cost > 0)
            body += L("\nThe old room rate cannot cover this after fees.", "\n旧房房费扣佣后无法抵回。");
        if (week.reserve < 0 && Sim.Cash >= fee)
            body += L("\nWages through today exceed cash + safe by ", "\n签约后现金与保险箱预留工资还差 ") + BookAmount(-week.reserve)
                + L(".", "，未计新收入。");
        AddInfoCard(title, body, !scheduled || week.reserve < 0 ? Gold : Teal, 98);
        _drawerContent.GetChild(_drawerContent.childCount - 1).name = "HireWeek";
    }

    private void StaffButton(string id, string text, Action action, Color color, bool enabled = true)
    {
        AddActionButton(text, action, color, enabled);
        _drawerContent.GetChild(_drawerContent.childCount-1).name = id;
    }

    private string HousekeepingLoad()
    {
        int wash = Sim.Rooms.CountOf(RoomSimState.Dirty) + Sim.Rooms.CountOf(RoomSimState.Cleaning);
        int inspect = Sim.Rooms.CountOf(RoomSimState.AwaitingInspection);
        return L("Cleaning ", "待扫及打扫中 ") + wash + L("   ·   Inspect ", "   ·   待验 ") + inspect
            + L("   ·   Clearing trips ", "   ·   清废还需 ") + Sim.Clearing.RemainingVisits + L("", " 趟");
    }

    private void ShowEmployee(StaffMember member)
    {
        SwitchTeamView(TeamView.People);
        _employee = member;
        _tab = DeskTab.Staff;
        if (!_drawerOpen) SetDrawerOpen(true);
        else ForceAllRefresh();
    }

    private void LocateEmployee(StaffMember member)
    {
        var agent = WorkerFor(member);
        if (agent == null || agent.ShiftState == StaffShiftState.OffShift)
        {
            ShowToast(L("Off the floor","暂未在场") + "  ·  " + WorkerStatus(member));
            return;
        }
        SetDrawerOpen(false);
        ClearWorldSelection();
        var rig = FindFirstObjectByType<ManagerCameraRig>();
        if (rig != null)
        {
            rig.FocusOnPoint(agent.transform.position, true);
            var visual = agent.transform.Find("Visual");
            float angle = visual != null ? visual.eulerAngles.y + 148f : 0;
            rig.OrbitBy(angle-rig.Yaw, 43f-rig.Pitch);
            rig.SetZoom(5.1f);
        }
        FindFirstObjectByType<ManagerInteraction>()?.InspectStaffRemotely(agent);
    }

    private void BuildEmployeeActions()
    {
        var economy = FindFirstObjectByType<EconomySystem>();
        if (economy?.Payroll == null) return;
        var team = new List<StaffMember>();
        foreach (var member in economy.Payroll.Roster)
            if (member != null && member.Role != StaffRole.Manager) team.Add(member);
        if (_employee != null && team.Contains(_employee))
        {
            EmployeeDetails(economy, _employee);
            return;
        }
        _employee = null;
        _personnelChoice = PersonnelChoice.None;
        int size = _safeRoot.rect.height >= 800 ? 4 : 3;
        int pages = Mathf.Max(1, (team.Count+size-1)/size);
        _staffPage = Mathf.Clamp(_staffPage, 0, pages-1);
        AddSection(L("Employees ", "在册 ") + team.Count + L("   ·   Team wages ", " 人   ·   今日工资 ") + BookAmount(TodayWages),
            L("Open a profile to locate them or review pay.", "点员工查看现场位置、工作安排与薪资。"));
        if (pages > 1)
        {
            var row = CreateEmployeeActionRow();
            AddEmployeeAction(row,L("Previous","上一页"),()=>{ _staffPage--; ForceDrawerRefresh(); },Paper,_staffPage>0);
            AddEmployeeAction(row,(_staffPage+1)+" / "+pages,null,Paper,false);
            AddEmployeeAction(row,L("Next","下一页"),()=>{ _staffPage++; ForceDrawerRefresh(); },Paper,_staffPage+1<pages);
        }
        for (int i = _staffPage*size; i < Mathf.Min((_staffPage+1)*size,team.Count); i++)
            AddEmployeeVisualCard(team[i], true);
    }

    private void EmployeeDetails(EconomySystem economy, StaffMember member)
    {
        AddEmployeeVisualCard(member, false);
        StaffRole role = member.Role;
        if (_personnelChoice == PersonnelChoice.None)
        {
            var agent = WorkerFor(member);
            int room = agent != null ? agent.AssignedRoomNumber : 0;
            bool arriving = agent != null && agent.ShiftState == StaffShiftState.Arriving;
            bool onFloor = agent != null && agent.ShiftState != StaffShiftState.OffShift;
            string note = role == StaffRole.Housekeeper ? HousekeepingLoad() : role == StaffRole.Reception
                ? DeskAttendance() : L("Rooms awaiting inspection ", "等待验房 ") + Sim.Rooms.CountOf(RoomSimState.AwaitingInspection);
            if (arriving) note += "\n" + (Time.timeScale == 0 ? L("Paused. Resume to start work.", "营业暂停，继续后前往岗位。")
                : L("Not yet taking orders.", "正在前往岗位，尚未接单。"));
            AddInfoCard(Skills(member), note, Teal, 82);
            StaffButton("StaffLocate", onFloor ? L("Locate  ·  ", "定位  ·  ") + WorkerStatus(member)
                : WorkerStatus(member), () => LocateEmployee(member), Teal, onFloor);
            if (room > 0) StaffButton("StaffRoom", L("View assigned room ", "查看工单房间 ") + room,
                () => VisitLetterRoom(room), Ink);
            StaffButton("StaffManage", L("Review pay and employment", "薪资与雇佣  ›"), () =>
            { _personnelChoice = PersonnelChoice.Manage; ForceDrawerRefresh(); }, Ink);
        }
        else if (_personnelChoice == PersonnelChoice.Manage)
        {
            bool canDismiss = CountStaff(role) > 1;
            AddInfoCard(L("Base wage ", "日薪 ") + BookAmount(member.DailyWage),
                L("Raises affect future pay. Keep one person per role.", "加薪持续生效。同岗位至少留一名员工。"), Gold, 78);
            StaffButton("OfferRaise",L("Review raise  +$5/day", "查看加薪方案  +$5/天"),() =>
            { _personnelChoice = PersonnelChoice.Raise; ForceDrawerRefresh(); }, Teal);
            StaffButton("Dismiss",canDismiss ? L("Review dismissal","查看解雇影响") :
                L("Only person in role","本岗仅一人，不能解雇"),() =>
            { _personnelChoice = PersonnelChoice.Dismiss; ForceDrawerRefresh(); },Ink,canDismiss);
        }
        else
        {
            bool raise = _personnelChoice == PersonnelChoice.Raise;
            if (raise)
                AddInfoCard(L("Daily base ", "日薪 ") + BookAmount(member.DailyWage) + " → " + BookAmount(member.DailyWage+5),
                    L("Morale ", "士气 ") + member.Morale + " → " + Mathf.Min(100,member.Morale+15)
                    + L(". Applies from today, including future shifts.", "。从今天起，之后排班也按新工资结算。"), Gold, 82);
            else
            {
                var plan = Sim.Shifts.Preview(Sim.Staff,Sim.Clock.CurrentDay,role,dismiss:member);
                AddInfoCard(RoleName(role) + L(" by day ", "白班 ") + Sim.Staff.OnDutyCountOfRole(role) + " → " + plan.day,
                    L("Team wages ", "今日工资 ") + BookAmount(TodayWages) + " → " + BookAmount(plan.wages)
                    + L("\nStops current work. The employee leaves.", "\n解除雇佣将中断当前任务，员工离场。"), Coral, 96);
                CoverageCard(Sim.PreviewCoverage(role,dismiss:member), role);
            }
            StaffButton("StaffConfirm", (raise ? L("Raise pay · ", "确认加薪  ·  ") : L("Dismiss · ", "确认解雇  ·  "))
                + EmployeeName(member), () =>
            {
                if (!_drawerOpen || _tab != DeskTab.Staff || member != _employee ||
                    _personnelChoice != (raise ? PersonnelChoice.Raise : PersonnelChoice.Dismiss)) return;
                if (!raise && CountStaff(role) <= 1) return;
                _personnelChoice = PersonnelChoice.None;
                if (raise) economy.GiveRaise(member,member.DailyWage+5);
                else
                {
                    economy.FireStaff(member);
                    _employee = null;
                    HotelSimSceneBridge.Instance?.ApplyShiftPlan();
                }
                FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
                ForceAllRefresh();
                ShowToast(raise ? L("Raise agreed", "已加薪") : L("Contract ended", "已解除雇佣"));
            }, raise ? Teal : Coral, raise || CountStaff(role)>1);
        }
        if (_personnelChoice != PersonnelChoice.None)
            StaffButton("StaffBack", L("Back to profile", "返回个人档案"),()=>ShowEmployee(member),Ink);
        StaffButton("AllStaff", L("All employees","全部员工"),()=>ShowEmployee(null),Ink);
    }
}
