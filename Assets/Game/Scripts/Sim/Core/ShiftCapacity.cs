using System;
using System.Collections.Generic;

// Compare the same outstanding tickets under two rosters. This is a service
// estimate at delegated speed, not a promise about guest ratings or profit.
public readonly struct ShiftCapacity
{
    public readonly TonightForecast forecast;
    public readonly int workload, turned, wages, cleaners, inspectors, posts, nightSlots;
    public readonly int clearing, cleared, clearedReady;
    public readonly float cleaningRate, inspectionRate, deskRate;
    public int TodayRoomSales => forecast.PossibleRates - forecast.PossibleFees;
    public int RoomSales => TodayRoomSales + forecast.NextCloseNet;
    public int AfterWagesChange(ShiftCapacity before) => RoomSales - before.RoomSales - (wages - before.wages);

    internal ShiftCapacity(TonightForecast sales, int jobs, int done, int payroll,
                           ShiftRates rates, int night, int orders, int hauled, int reopened)
    {
        forecast = sales;
        workload = jobs;
        turned = done;
        clearing = orders;
        cleared = hauled;
        clearedReady = reopened;
        wages = payroll;
        cleaners = rates.cleaners;
        inspectors = rates.inspectors;
        posts = rates.posts;
        nightSlots = night;
        cleaningRate = rates.clean;
        inspectionRate = rates.inspect;
        deskRate = rates.desk;
    }
}

// Expected productive time between breaks. Never roll the actual staff RNG
// while browsing a candidate. A missed work tick starts a break and already
// counts as its first minute. Break lengths are uniform on [Min, Max).
internal readonly struct ShiftRates
{
    public readonly float clean, inspect, desk, haulers;
    public readonly int cleaners, inspectors, posts;

    public ShiftRates(StaffRoster team, int now, float supplies)
    {
        cleaners = inspectors = posts = 0;
        clean = inspect = desk = haulers = 0f;
        float single = 0f, firstShare = 0f;
        foreach (var slot in team.Entries)
        {
            if (!slot.IsOnDuty || slot.member == null) continue;
            var person = slot.member;
            int end = person.Role == StaffRole.Reception ? SimClock.DayEndMinute : PhaseScheduler.CheckInPeakStart;
            int minutes = Math.Max(0, end - now);
            double p = StaffDayModel.SlackChancePerMinute(person, false);
            const double duration = (StaffDayModel.MinSlackMinutes + StaffDayModel.MaxSlackMinutes - 1) * .5;
            float fraction = (float)((1 - p) / (1 - p + p * duration));
            float fatigue = slot.fatigue + .5f * fraction * minutes * StaffDayModel.FatiguePerWorkedMinute;
            if (person.Role == StaffRole.Reception && posts < ServiceCapacityModel.MaxDeskPosts)
            {
                ++posts;
                desk += fraction * ServiceCapacityModel.CheckInsFor(person, fatigue);
            }
            if (person.Role == StaffRole.Inspector)
            {
                ++inspectors;
                inspect += fraction * StaffDayModel.CleanRoomsPerHour(person, fatigue)
                         * ServiceCapacityModel.InspectionSpeedFactor;
            }
            if (person.Role != StaffRole.Housekeeper) continue;
            float throughput = fraction * StaffDayModel.CleanRoomsPerHour(person, fatigue);
            if (cleaners == 0) firstShare = fraction;
            if (cleaners == 1) single = clean * (1 - fraction) + throughput * (1 - firstShare);
            haulers += fraction;
            ++cleaners;
            clean += throughput;
        }
        // When either member of a pair steps away the other works solo.
        if (cleaners == 2) clean -= single * (1f - HousekeepingTeamModel.SoloFactor);
        clean *= HousekeepingTeamModel.PerPersonFactor(cleaners) * SimMath.Clamp01(supplies);
    }
}

// A break-even example over seven days with the proposed shifts held fixed.
// Only extra room nights count. No new bookings or repeat business are assumed.
public readonly struct HireWeek
{
    public readonly int extraPay, cost, reserve;
    public readonly RoomInvestment example;
    public int? Nights => example.SalesToCover(cost);

    internal HireWeek(int fee, int extraPay, int reserve, RoomInvestment example)
    {
        this.extraPay = extraPay;
        this.reserve = reserve;
        this.example = example;
        cost = fee + extraPay;
    }
}

public sealed partial class HotelSim
{
    public HireWeek ReviewHire(StaffMember hire, int fee, ShiftTier? tier = null)
    {
        if (hire == null) throw new ArgumentNullException(nameof(hire));
        if (fee < 0) throw new ArgumentOutOfRangeException(nameof(fee));
        int start = Clock.CurrentDay;
        var team = Shifts.PreviewRoster(Staff, hire.Role, tier, null, hire, null, out var plan, out _);
        // Today's shift may already be in progress. For later days apply
        // each plan to a fresh roster. Full coverage can also activate reserves.
        var baseline = Shifts.PreviewRoster(Staff, hire.Role, null, null, null, null, out var usual, out _);
        int today = plan.DailyWageCost(team, start);
        int extraPay = today - Shifts.DailyWageCost(Staff, start);
        for (int day = start + 1; day < start + RoomInvestment.Window; day++)
            extraPay += plan.DailyWageCost(team, day) - usual.DailyWageCost(baseline, day);
        int reserve = Cash - fee + Safebox.Balance - Payroll.Owed - today;
        return new HireWeek(fee, extraPay, reserve, ReviewInvestment(RoomTier.Old, 0));
    }

    // Only night-desk arrivals are still on their first, unbilled night
    // between RunCheckoutWave and the next BeginDay. Continuing stays have
    // already had at least one bill. Use the same locked rates after a reload.
    public int NightDeskBookedNet
    {
        get
        {
            if (_payrollDay <= 0 || NightCheckInsToday == 0) return 0;
            int net = 0;
            foreach (var stay in _stays.Values)
                if (stay.nightsBilled == 0)
                    net += stay.nightlyRate - ChannelFee(stay.nightlyRate, stay.channelId);
            return net;
        }
    }

    // The scene knows which inherited keys are about to come back. Zero
    // means no departure. This read-only provider is never part of a save.
    public Func<int, int> ScheduledDepartureMinute { get; set; }

    public ShiftCapacity CurrentCoverage() => CoverageFor(Staff, Shifts, ClearRuinsFirst);

    public ShiftCapacity PreviewServiceOrder(bool clearFirst) => CoverageFor(Staff, Shifts, clearFirst);

    public ShiftCapacity PreviewCoverage(StaffRole role, ShiftTier? tier = null, int? nights = null,
                                         StaffMember hire = null, StaffMember dismiss = null)
    {
        var copy = Shifts.PreviewRoster(Staff, role, tier, nights, hire, dismiss, out var draft, out _);
        return CoverageFor(copy, draft, ClearRuinsFirst);
    }

    private ShiftCapacity CoverageFor(StaffRoster team, ShiftPlan plan, bool clearFirst)
    {
        int payroll = plan.DailyWageCost(team, Clock.CurrentDay);
        int jobs = Rooms.DirtyBacklog + Rooms.CountOf(RoomSimState.Cleaning) + Rooms.CountOf(RoomSimState.AwaitingInspection);
        int night = NightDeskModel.CapacityFor(Math.Min(ServiceCapacityModel.MaxDeskPosts,
            plan.NightCountOnDuty(team, StaffRole.Reception)));
        var rates = new ShiftRates(team, Clock.CurrentMinute, Pipeline.SupplyFactor);
        // An empty trial queue must not fall back to the current roster.
        int cleared = 0, opened = 0;
        IReadOnlyList<RoomOpening> turns = Array.Empty<RoomOpening>();
        if (_payrollDay == 0)
            turns = ShiftTurnovers.ForRoster(this, rates, clearFirst, out jobs, out cleared, out opened);
        return new ShiftCapacity(ForecastForDesk(turns, rates.desk, night), jobs, turns.Count, payroll, rates,
            night, Clearing.Count, cleared, opened);
    }
}
