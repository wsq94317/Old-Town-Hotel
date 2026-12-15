using System;

// The book says how much demand already exists. The rate scenario says
// what one new sale could contribute. Neither predicts an empty room's income.
public readonly struct RoomInvestment
{
    public const int Window = 7;
    public readonly int start, booked, capacity, sameBand, sameCapacity;
    public readonly RoomTier band;
    public readonly bool upliftOnly;
    public readonly float fee;
    private readonly int _gross, _net, _existing;
    public int LastDay => start + Window - 1;
    public int AverageRate => Mean(_gross);
    public int NetPerSale => Mean(_net);
    internal long WeekGain => (long)_net - _existing;
    public int GainPerSale => Mean(_net - _existing);
    public int FeePerSale => AverageRate - NetPerSale;

    internal RoomInvestment(int start, RoomTier band, float fee, bool uplift,
        int booked, int capacity, int sameBand, int sameCapacity, int gross, int net, int existing)
    {
        this.start = start;
        this.band = band;
        this.fee = fee;
        upliftOnly = uplift;
        this.booked = booked;
        this.capacity = capacity;
        this.sameBand = sameBand;
        this.sameCapacity = sameCapacity;
        _gross = gross;
        _net = net;
        _existing = existing;
    }

    private static int Mean(int value) => SimMath.RoundToInt(value / (float)Window);

    // Zero gain means that a better rate alone cannot repay the work.
    public int? SalesToCover(int investment) => RequiredSales(investment, WeekGain);

    internal static int? RequiredSales(int investment, long gain)
    {
        if (investment <= 0) return 0;
        if (gain <= 0) return null;
        return (int)Math.Min(int.MaxValue, (investment * (long)Window + gain - 1) / gain);
    }
}

public sealed partial class HotelSim
{
    public RoomInvestment ReviewRoomWork(int number, RoomTier tier, int delay)
    {
        var room = Rooms.At(number);
        bool reopening = room.state == RoomSimState.Ruined || room.state == RoomSimState.Blocked;
        return ReviewInvestment(tier, delay, reopening ? (RoomTier?)null : room.tier);
    }

    public int? ReviewFloorWork(FloorOrder order, bool raise, out int gainPerFullNight)
    {
        gainPerFullNight = 0;
        if (order == null || order.numbers.Count == 0 || !order.Matches(this)) return null;
        long gain = 0;
        foreach (int number in order.numbers)
        {
            RoomTier tier = raise && !order.Free
                ? HandoverBand(number, order.restoration, order.renovation.GetValueOrDefault())
                : Rooms.At(number).tier;
            gain += ReviewRoomWork(number, tier, OpensToday(order.workshopDue) ? 0 : order.days).WeekGain;
        }
        gainPerFullNight = SimMath.RoundToInt(gain / (float)RoomInvestment.Window);
        return RoomInvestment.RequiredSales(order.total, gain);
    }

    // Compare the same seven dates after handover. Rates and actual bookings
    // must remain distinct, since a re-listing cannot change a locked price.
    public RoomInvestment ReviewInvestment(RoomTier band, int delay = 1, RoomTier? oldBand = null)
    {
        int start = Clock.CurrentDay + Math.Max(0, delay);
        float fee = SimMath.Clamp01(CommissionRate);
        int gross = 0, net = 0, existing = 0, booked = 0, capacity = 0, same = 0, stock = 0;
        for (int day = start; day < start + RoomInvestment.Window; ++day)
        {
            int price = Pricing.PriceFor(day, band);
            gross += price;
            net += price - SimMath.RoundToInt(price * fee);
            if (oldBand.HasValue)
            {
                int oldPrice = Pricing.PriceFor(day, oldBand.Value);
                existing += oldPrice - SimMath.RoundToInt(oldPrice * fee);
            }
            same += Calendar.DemandOn(day, band);
            stock += Calendar.CapacityOn(day, band);
            for (int tier = 0; tier < 3; tier++)
            {
                booked += Calendar.DemandOn(day, (RoomTier)tier);
                capacity += Calendar.CapacityOn(day, (RoomTier)tier);
            }
        }
        return new RoomInvestment(start, band, fee, oldBand.HasValue, booked, capacity, same, stock, gross, net, existing);
    }
}
