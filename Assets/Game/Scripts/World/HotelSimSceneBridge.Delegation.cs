using System;
using UnityEngine;

public partial class HotelSimSceneBridge
{
    public bool IsSuspended { get; set; }
    public DelegationReport LastDelegation { get; private set; }

    public void RestoreDelegationReport(DelegationReport report) => LastDelegation = report;

    public void ApplyElapsedDelegation(double seconds)
    {
        int minutes = DelegationPolicy.MinutesFor(seconds);
        if (minutes <= 0 || Sim == null) return;
        AdvanceDelegatedMinutes(minutes);
    }

    public void DelegateUntilTomorrow()
    {
        if (Sim == null) return;
        AdvanceDelegatedMinutes(AwaitingMorningReport ? SimClock.MinutesPerDay : Clock.MinutesRemainingToday, true);
    }

    // Stop before checkout so the player, not the delegate, can make
    // today's single guest visit. Never settle a morning or rewind a clock.
    public bool TryDelegateToEvening()
    {
        if (Sim == null || AwaitingMorningReport || IsSuspended || !Sim.CanVisit) return false;
        int remaining = DelegationPolicy.VisitMinute - Clock.CurrentMinute;
        if (remaining <= 0 || Clock.PendingTicks > remaining) return false;
        AdvanceDelegatedMinutes(remaining, true, true);
        return !AwaitingMorningReport && Clock.CurrentMinute == DelegationPolicy.VisitMinute;
    }

    private void AdvanceDelegatedMinutes(int minutes, bool requestedByPlayer = false, bool stopForVisits = false)
    {
        int debtBefore = economy != null && economy.Loan != null ? economy.Loan.Balance : 0;
        var report = new DelegationReport { minutes = minutes, debtBefore = debtBefore, safeBefore = Sim.Safebox.Balance };
        report.startDay = Clock.CurrentDay;
        report.startMinute = Clock.CurrentMinute;
        report.requestedByPlayer = requestedByPlayer;
        report.stoppedForVisits = stopForVisits;
        // A second button press at the same frozen minute resumes the same
        // manager's shift. A player-run interval or offline catch-up is separate.
        var prior = LastDelegation;
        if (requestedByPlayer && !stopForVisits && !AwaitingMorningReport && prior != null
            && prior.stoppedForVisits && prior.endMinute == Clock.CurrentMinute
            && prior.startDay == Clock.CurrentDay && prior.endDay == Clock.CurrentDay)
        {
            report.minutes += prior.minutes;
            report.guests = prior.guests;
            report.startMinute = prior.startMinute;
            report.debtBefore = prior.debtBefore;
            report.safeBefore = prior.safeBefore;
        }
        SyncAmenities();
        if (demandLoop != null && SimOwnsGuestFlow)
        {
            demandLoop.guestFlowOwnedBySim = true;
            demandLoop.PrepareDelegatedDepartures(Sim);
        }
        float secondsPerMinute = 1f / Mathf.Max(.01f, GameMinutesPerSecond);
        bool wasServiceEnabled = Sim.Pipeline.ServiceEnabled;
        bool wasCovered = Sim.FrontDeskCoverageAvailable;
        var membersAtPost = Sim.FrontDeskMembersAtPost;
        Sim.Pipeline.ServiceEnabled = true;
        Sim.Pipeline.ManagerOnFloor = false;
        Sim.FrontDeskCoverageAvailable = true;
        Sim.FrontDeskMembersAtPost = null; // 委托期间实体不走动，按当班且工作的员工计算。
        try {
            while (minutes > 0) {
                if (AwaitingMorningReport || _needsBeginDay) {
                    if (AwaitingMorningReport) {
                        report.wagesPaid += Sim.PayWages().paid;
                        if (economy != null && economy.Loan != null && economy.Loan.Balance > 0) {
                            int due = Sim.SuggestedInstallment(economy.Loan.Balance, LastInterestAccrued, delegated: true);
                            report.loanPaid += economy.RepayInstallment(due, LastInterestAccrued, delegated: true);
                        }
                        // A delegated manager honours affordable refund claims.
                        for (int i = Sim.PendingRefunds.Count - 1; i >= 0; i--) {
                            var request = Sim.PendingRefunds[i];
                            if (Sim.Cash >= request.amount) Sim.ApproveRefund(request.requestId);
                            else Sim.RejectRefund(request.requestId);
                        }
                    }
                    AwaitingMorningReport = false;
                    bool owes = economy != null && economy.Loan != null && economy.Loan.Balance > 0;
                    Sim.BeginDay(Clock.CurrentDay > 1 && owes);
                    _needsBeginDay = false;
                }
                int step = Math.Min(minutes, Clock.MinutesRemainingToday);
                int before = Sim.ArrivalsCheckedInToday;
                Clock.FastForwardTo(Clock.CurrentMinute + step);
                while (Clock.TryConsumeTick()) {
                    if (demandLoop != null && demandLoop.DepartureCount > 0)
                        demandLoop.AdvanceDelegatedDepartures(Sim, Clock.DayEndReached ? float.MaxValue : secondsPerMinute);
                    bool clearing = Clock.CurrentMinute < PhaseScheduler.CheckInPeakStart
                        && Sim.Clearing.Count > 0
                        && (Sim.ClearRuinsFirst || (Rooms.DirtyBacklog == 0
                            && Rooms.CountOf(RoomSimState.Cleaning) == 0
                            && Rooms.CountOf(RoomSimState.AwaitingInspection) == 0));
                    Sim.Pipeline.ServiceEnabled = !clearing;
                    StepBusinessMinute(false);
                    if (clearing && Clock.CurrentMinute % 15 == 0) {
                        int workers = Staff.ProductiveCountOfRole(StaffRole.Housekeeper);
                        var jobs = Sim.RoomsBeingCleared();
                        if (workers > 0 && jobs.Count > 0)
                            Sim.ApplyJunkClearingVisit(jobs[0], workers * JunkClearingModel.WorkUnitsPerVisit);
                    }
                }
                if (Clock.DayEndReached)
                    LastAutoHandledAtDesk = FrontDeskRecovery.ResolveAtClose(Sim);
                report.guests += Math.Max(0, Sim.ArrivalsCheckedInToday - before);
                minutes -= step;
                if (Clock.DayEndReached) {
                    Sim.RecordMiscIncome(HotelEmpireProgress.IncomeForDay(Clock.CurrentDay));
                    // Conservative venue income; no unattended casino gambling.
                    Sim.ServeSupper();
                    LastInterestAccrued = economy != null && economy.Loan != null ? economy.Loan.AccrueDailyInterest() : 0;
                    LastFacilityUpkeep = Sim.FacilityDailyUpkeep;
                    Sim.SettleDay(supplies: LastFacilityUpkeep, capitalisedInterest: LastInterestAccrued);
                    report.guests += Sim.NightCheckInsToday;
                    report.receipts += Sim.LastSettlement.netToSafebox + Sim.LastSettlement.overflowed;
                    report.daysClosed++;
                    Clock.BeginNextDay();
                    AwaitingMorningReport = true;
                }
            }
            report.safeAfter = Sim.Safebox.Balance;
            report.overflowAfter = Sim.Overflow.Balance;
            report.debtAfter = economy != null && economy.Loan != null ? economy.Loan.Balance : 0;
            report.brokenRooms = Rooms.CountOf(RoomSimState.Blocked);
            report.endDay = Clock.CurrentDay;
        report.endMinute = Clock.CurrentMinute;
        report.stoppedAtClose = AwaitingMorningReport;
        LastDelegation = report;
            // Live staff no longer own tasks completed by the delegated service.
            if (spawner != null) foreach (var agent in spawner.Agents) if (agent != null) agent.AbortTask();
            if (demandLoop != null && demandLoop.rooms != null) foreach (var room in demandLoop.rooms)
                if (room != null && Rooms.Contains(room.roomNumber)) {
                    var state = Rooms.At(room.roomNumber).state;
                    var target = state == RoomSimState.Ruined ? Room2DState.Blocked : ToLegacy(state);
                    if (room.currentState != target) room.SetState(target);
                    room.GetComponent<Room2DController>()?.ApplyStateVisual();
                }
            FindFirstObjectByType<GuestLifeDirector>()?.ResumeResidents(Sim);
            dayController?.RestoreOperationalClock(Clock.CurrentDay, Clock.CurrentMinute, AwaitingMorningReport);
            _mirrorTimer = 0;
        }
        finally {
            Sim.Pipeline.ServiceEnabled = wasServiceEnabled;
            Sim.FrontDeskCoverageAvailable = wasCovered;
            Sim.FrontDeskMembersAtPost = membersAtPost;
        }
    }
}
