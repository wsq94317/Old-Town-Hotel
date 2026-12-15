using System;
using System.Collections.Generic;

// A new hotel keeps its own count of settled room sales. Count every room,
// including the old wing and continuing guests. The inspector still grants
// the larger safe as soon as the operating or refit threshold is met.
[Serializable]
public struct ExpansionSales
{
    public HotelScale hotel;
    public int lastDay, reachedDay;
    public int nights, total, newWing;
    public int lastNights, lastTotal, lastWing;

    public static int GoalFor(HotelScale hotel) => hotel switch
    {
        HotelScale.Townhouse => 2400,
        HotelScale.Courtyard => 8000,
        _ => 0
    };

    public int Goal => GoalFor(hotel);
    public int Remaining => Math.Max(0, Goal - total);

    internal void Close(int day, IReadOnlyList<RoomNightBill> bills)
    {
        if (Goal == 0 || lastDay >= day) return;
        lastDay = day;
        lastNights = lastTotal = lastWing = 0;
        foreach (var bill in bills)
        {
            if (bill.day != day || bill.Net <= 0 || !HotelGrowth.Contains(hotel,bill.room)) continue;
            ++lastNights;
            lastTotal += bill.Net;
            if (!HotelGrowth.Contains(hotel - 1,bill.room)) lastWing += bill.Net;
        }
        nights += lastNights;
        total += lastTotal;
        newWing += lastWing;
        if (reachedDay == 0 && total >= Goal) reachedDay = day;
    }
}

public sealed partial class HotelSim
{
    // No retroactive targets when loading a hotel acquired before this feature.
    public ExpansionSales PropertySales => Journey.State.sales.hotel == Scale ? Journey.State.sales : default;
    public bool ExpansionSafeClaimed => HotelGrowth.IsCompact(Scale) && Safebox.Level > (int)Scale;
    public bool AwaitingRoomSales => ExpansionSafeClaimed && PropertySales.Remaining > 0;
    public bool CanExpandHotel => ExpansionSafeClaimed && PropertySales.Remaining == 0;
}
