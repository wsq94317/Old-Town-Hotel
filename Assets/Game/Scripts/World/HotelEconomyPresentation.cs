using UnityEngine;

public readonly struct HotelEconomySnapshot
{
    // Contract value uses the listed prices. Show AdjustedSales beside
    // net profit, which includes the effect of the current guest experience.
    public readonly int ExpectedDailyGross;
    public readonly TonightForecast Tonight;
    public int AdjustedSales => ExpectedDailyGross + Tonight.GuestAdjustment + Tonight.ArrivalAdjustment + Tonight.WalkInChange;
    public int NetOnCurrentBusiness => ExpectedDailyNet - Tonight.AdditionalNet;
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
        float expectedOccupancy, int expectedCommission = 0, TonightForecast tonight = default)
    {
        Tonight = tonight;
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
        float portfolioIncomePerMinute = 0f, int dailyInterest = 0, int dailyOperatingCosts = 0,
        System.Collections.Generic.IReadOnlyList<RoomOpening> serviceQueue = null)
    {
        if (sim == null)
            return new HotelEconomySnapshot(0, 0, 100, 0f, 0f, 0f, DefaultOccupancy);

        var tonight = sim.PreviewTonight(serviceQueue);
        int wages = tonight.Closed ? sim.WagesAccruedToday
            : sim.Shifts.DailyWageCost(sim.Staff, sim.Clock.CurrentDay);
        int branches = tonight.Closed ? 0 : Mathf.RoundToInt(
            Mathf.Max(0f, portfolioIncomePerMinute) * RealMinutesPerGameDay);
        int expectedSales = tonight.ProjectedSales + branches;
        int expectedNet = expectedSales - tonight.TotalFees - wages - Mathf.Max(0, dailyInterest)
                          - Mathf.Max(0, dailyOperatingCosts) - sim.EventFeeToday - sim.AlarmChargeToday;
        int dailyGoal = Mathf.Max(100, Mathf.CeilToInt(expectedSales / 100f) * 100);
        float occupancy = (tonight.InHouse + tonight.CanServe) / (float)Mathf.Max(1, sim.Rooms.OpenRoomCount);
        // A broken room may prevent a sale. The missing sale is already
        // absent from available inventory, so never debit the forecast twice.
        return new HotelEconomySnapshot(
            expectedSales - tonight.GuestAdjustment - tonight.ArrivalAdjustment - tonight.WalkInChange, expectedNet, dailyGoal,
            expectedSales / RealMinutesPerGameDay, expectedNet / RealMinutesPerGameDay,
            Mathf.Max(0f, incidentLossPerMinute), Mathf.Clamp01(occupancy), tonight.TotalFees, tonight);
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

    // Long-term estimate for a single room. A renovation can pay for
    // itself across many days even if there are no more arrivals tonight.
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
