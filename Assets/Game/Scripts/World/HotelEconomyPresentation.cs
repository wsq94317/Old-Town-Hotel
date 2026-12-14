using UnityEngine;

public readonly struct HotelEconomySnapshot
{
    public readonly int ExpectedDailyGross;
    public readonly int ExpectedDailyNet;
    public readonly int DailyRevenueGoal;
    public readonly int ExpectedCommission;
    public readonly float GrossPerMinute;
    public readonly float NetPerMinute;
    public readonly float RevenueLossPerMinute;
    public readonly float ExpectedOccupancy;

    public HotelEconomySnapshot(
        int expectedDailyGross,
        int expectedDailyNet,
        int dailyRevenueGoal,
        float grossPerMinute,
        float netPerMinute,
        float revenueLossPerMinute,
        float expectedOccupancy, int expectedCommission = 0)
    {
        ExpectedDailyGross = expectedDailyGross;
        ExpectedDailyNet = expectedDailyNet;
        DailyRevenueGoal = dailyRevenueGoal;
        GrossPerMinute = grossPerMinute;
        NetPerMinute = netPerMinute;
        RevenueLossPerMinute = revenueLossPerMinute;
        ExpectedOccupancy = expectedOccupancy;
        ExpectedCommission = expectedCommission;
    }
}

public static class HotelEconomyPresentation
{
    // A stable rate normalisation unit, NOT wall-clock duration. UI converts all
    // rates back to an operating day; acceleration never changes investment value.
    public const float RealMinutesPerGameDay = 120f;
    public const float DefaultOccupancy = 0.72f;

    public static HotelEconomySnapshot Build(
        HotelSim sim,
        float incidentLossPerMinute = 0f,
        float portfolioIncomePerMinute = 0f, int dailyInterest = 0, int dailyOperatingCosts = 0)
    {
        if (sim == null)
            return new HotelEconomySnapshot(0, 0, 100, 0f, 0f, 0f, DefaultOccupancy);

        float occupancy = ExpectedOccupancy(sim);
        float gross = 0f;
        int lockedGross = 0;
        int lockedFees = 0;
        float roomLoss = 0f;
        for (int i = 0; i < sim.Rooms.Count; i++)
        {
            RoomRecord room = sim.Rooms.Peek(i);
            if (room.state == RoomSimState.Ruined || sim.Renovations.IsRenovating(room.number)) continue;

            int rate = sim.Pricing.PriceFor(sim.Clock.CurrentDay, room.tier);
            float contribution = rate * occupancy;
            switch (room.state)
            {
                case RoomSimState.Occupied:
                    // Scene occupants without a real stay do not settle a bill.
                    if (sim.TryGetActiveStay(room.number, out var stay))
                    {
                        lockedGross += stay.nightlyRate;
                        lockedFees += Mathf.RoundToInt(stay.nightlyRate *
                            Mathf.Clamp01(BookingChannels.Get(stay.channelId).commission));
                    }
                    break;
                case RoomSimState.Ready:
                    gross += contribution;
                    break;
                case RoomSimState.Dirty:
                case RoomSimState.Cleaning:
                case RoomSimState.AwaitingInspection:
                    gross += contribution * 0.55f;
                    roomLoss += contribution * 0.45f;
                    break;
                case RoomSimState.Blocked:
                    roomLoss += contribution;
                    break;
            }
        }

        int wages = sim.Shifts.DailyWageCost(sim.Staff, sim.Clock.CurrentDay);
        int expectedRoomGross = Mathf.Max(0, Mathf.RoundToInt(gross));
        int expectedPortfolioGross = Mathf.RoundToInt(
            Mathf.Max(0f, portfolioIncomePerMinute) * RealMinutesPerGameDay);
        int expectedGross = expectedRoomGross + lockedGross + expectedPortfolioGross + sim.EventSalesToday;
        int expectedCommission = lockedFees + Mathf.RoundToInt(expectedRoomGross * sim.CommissionRate);
        int expectedNet = expectedGross - expectedCommission - wages - Mathf.Max(0, dailyInterest)
                          - Mathf.Max(0, dailyOperatingCosts) - sim.EventFeeToday - sim.AlarmChargeToday;
        float grossPerMinute = expectedGross / RealMinutesPerGameDay;
        float lossPerMinute = roomLoss / RealMinutesPerGameDay
                              + Mathf.Max(0f, incidentLossPerMinute);
        float netPerMinute = expectedNet / RealMinutesPerGameDay - incidentLossPerMinute;
        int dailyGoal = Mathf.Max(100, Mathf.CeilToInt(expectedGross / 100f) * 100);

        return new HotelEconomySnapshot(
            expectedGross,
            expectedNet,
            dailyGoal,
            grossPerMinute,
            netPerMinute,
            lossPerMinute,
            occupancy, expectedCommission);
    }

    public static float ExpectedOccupancy(HotelSim sim)
    {
        if (sim == null || sim.Rooms.OpenRoomCount <= 0) return DefaultOccupancy;

        NightOccupancy tonight = sim.OccupancyForNight(sim.Clock.CurrentDay);
        float soldRatio = tonight.capacity > 0
            ? tonight.sold / (float)tonight.capacity
            : sim.ActiveStayCount / (float)sim.Rooms.OpenRoomCount;
        if (soldRatio <= 0.01f) return DefaultOccupancy;
        return Mathf.Clamp(soldRatio, 0.55f, 0.95f);
    }

    // A single open room, rounded to whole dollars for the room card. The
    // hotel total rounds only after summing unrounded revenue for all rooms.
    public readonly struct RoomEstimate
    {
        public readonly int NightlyRate, Gross, Commission;
        public int AfterCommission => Gross - Commission;

        public RoomEstimate(int rate, float occupancy, float fee)
        {
            NightlyRate = Mathf.Max(0, rate);
            Gross = Mathf.RoundToInt(NightlyRate * Mathf.Clamp01(occupancy));
            Commission = Mathf.RoundToInt(Gross * Mathf.Clamp01(fee));
        }

        public int DaysToCover(int cost) => AfterCommission > 0
            ? Mathf.CeilToInt(Mathf.Max(0,cost) / (float)AfterCommission) : 0;
    }

    public static float RoomRevenuePerMinute(
        HotelSim sim,
        RoomTier tier,
        float occupancy = DefaultOccupancy)
    {
        if (sim == null) return 0f;
        int rate = sim.Pricing.PriceFor(sim.Clock.CurrentDay, tier);
        return Mathf.Max(0f, rate * Mathf.Clamp01(occupancy) / RealMinutesPerGameDay);
    }

    public static int PaybackMinutes(int investment, float gainPerMinute)
    {
        if (investment <= 0) return 0;
        if (gainPerMinute <= 0.001f) return 99999;
        return Mathf.CeilToInt(investment / gainPerMinute);
    }

    public static float OpportunityScore(
        int cost,
        int availableCash,
        float gainPerMinute,
        float lossAvoidedPerMinute,
        bool strategicMilestone,
        bool urgent)
    {
        float returnRate = (Mathf.Max(0f, gainPerMinute)
                            + Mathf.Max(0f, lossAvoidedPerMinute) * 1.2f)
                           / Mathf.Max(1, cost);
        float affordability = cost <= availableCash
            ? 2f
            : Mathf.Clamp01(availableCash / (float)Mathf.Max(1, cost));
        return returnRate * 10000f
               + affordability
               + (strategicMilestone ? 1.5f : 0f)
               + (urgent ? 5f : 0f);
    }
}
