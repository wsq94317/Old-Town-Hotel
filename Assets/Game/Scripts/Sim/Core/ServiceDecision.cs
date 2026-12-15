using System;
using System.Collections.Generic;

// A response is a single receipt, not a new source of recurring daily income.
// Only the stays already present when we respond can remember this incident.
[Serializable]
public struct ServiceDecision
{
    public string id;
    public int day, option, amount, points, first, second, third, estimate;
    public int Count => first==0 ? 0 : second==0 ? 1 : third==0 ? 2 : 3;
    public bool Includes(int room) => room>0 && (room==first || room==second || room==third);
    public int NetChange => amount + estimate;
    public HotelEventDef Definition => new ServiceCall { id=id }.Definition();
}

public sealed partial class HotelSim
{
    public ServiceDecision LastService => Journey.State.service;
    public bool InspectionClear => Rooms.CountOf(RoomSimState.Blocked)==0 && Rooms.DirtyBacklog==0;

    // The writer already has a separately priced referral contract. Wage
    // negotiations affect staff. Neither changes a guest's room bill.
    public ServiceDecision PreviewService(ServiceCall call, int index)
    {
        if (!call.received || !call.InWindow(Clock.CurrentDay,Clock.CurrentMinute) ||
            LastService.day >= call.day || _payrollDay != 0 || Journey.State.lastClosedDay >= call.day ||
            call.id=="influencer" || call.id=="raise_demand") return default;
        var def = call.Definition();
        if (def == null || index<0 || index>=def.Options.Length) return default;
        var effect = def.Options[index].Effect;
        int points = call.id=="health_inspector" && index==1 ? (InspectionClear ? 2 : -2) : effect.Satisfaction;
        var quote = new ServiceDecision { id=call.id, day=call.day, option=index,
            amount=effect.Cash, points=points };
        if (points == 0) return quote;
        var rooms = new List<int>();
        foreach (int room in _stays.Keys)
            if (Rooms.Contains(room) && (def.Anchor!=EventAnchor.RandomOccupiedRoom || room==call.room))
                rooms.Add(room);
        // A room incident is private. In common areas, follow up with the
        // three most recent arrivals. Sort ties the same way after a reload.
        rooms.Sort((a,b) =>
        {
            Stay u=_stays[a], v=_stays[b];
            int nights=u.nightsBilled.CompareTo(v.nightsBilled);
            if (nights!=0) return nights;
            int checkIn=v.checkInMinute.CompareTo(u.checkInMinute);
            return checkIn!=0 ? checkIn : a.CompareTo(b);
        });
        for (int i=0; i<rooms.Count && i<3; ++i)
        {
            int n=rooms[i];
            var stay=_stays[n];
            var before=PriceNight(stay,n,false);
            var after=PriceNight(stay,n,false,points);
            quote.estimate += after.Net-before.Net;
            if (i==0) quote.first=n;
            else if (i==1) quote.second=n;
            else quote.third=n;
        }
        return quote;
    }

    public bool TrySettleService(ServiceCall call, ServiceDecision quote)
    {
        if (quote.day==0 || !PreviewService(call,quote.option).Equals(quote)) return false;
        if (quote.amount<0 && !TrySpendCash(-quote.amount)) return false;
        if (quote.amount>0) RecordMiscIncome(quote.amount);
        Journey.State.service=quote;
        return true;
    }
}
