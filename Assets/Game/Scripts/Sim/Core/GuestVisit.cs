using System;
using System.Collections.Generic;

public enum GuestComfort { None, Tea, Linen, Desk, Towels }

[Serializable]
public struct GuestVisit
{
    public int day, room;
    public ReputationCause concern;
    public GuestComfort asked, given;
    public bool Matched => given != GuestComfort.None && asked == given;

    // No money or rating is read from this record. The bill always computes
    // the actual difference with today's room, guest and booking channel.
    internal bool ValidFor(int number,int today) =>
        day > 0 && day <= today && room == number &&
        asked >= GuestComfort.Tea && asked <= GuestComfort.Towels &&
        given >= GuestComfort.Tea && given <= GuestComfort.Towels;
}

public readonly struct VisitOffer
{
    public readonly RoomNightBill before;
    public readonly GuestComfort wish;
    public readonly int bestNet, otherNet;
    private readonly int _ticket, _checkIn;

    internal VisitOffer(HotelSim.Stay stay, RoomNightBill bill, GuestComfort wish,
        int bestNet, int otherNet)
    {
        before = bill;
        this.wish = wish;
        this.bestNet = bestNet;
        this.otherNet = otherNet;
        _ticket = stay.reservationId;
        _checkIn = stay.checkInMinute;
    }
}

public sealed partial class HotelSim
{
    public GuestVisit TodaysVisit { get; private set; }
    public bool CanVisit => _payrollDay == 0 && Clock.CurrentMinute < SimClock.DayEndMinute
        && TodaysVisit.day != Clock.CurrentDay;

    private static GuestComfort ComfortFor(RoomNightBill bill)
    {
        if (bill.main == ReputationCause.QueueWait) return GuestComfort.Tea;
        if (bill.main == ReputationCause.FlawedRoom) return GuestComfort.Towels;
        if (bill.main == ReputationCause.BandVsDelivered) return GuestComfort.Linen;
        return bill.segment switch
        {
            GuestSegment.Business => GuestComfort.Desk,
            GuestSegment.Party => GuestComfort.Towels,
            GuestSegment.Vip => GuestComfort.Linen,
            _ => GuestComfort.Tea
        };
    }

    // Start with the experience the guest actually paid for after the
    // satisfaction floor. A kind gesture can only recover part of a loss.
    private static float ComfortBoost(float baseScore,bool matched)
    {
        float lost = Math.Max(0f,1f-baseScore);
        return matched ? Math.Min(.15f,lost*.70f) : Math.Min(.04f,lost*.25f);
    }

    public bool PreviewVisit(int number, out VisitOffer offer)
    {
        offer = default;
        if (!CanVisit || !_stays.TryGetValue(number,out var stay) || stay.visit.day > 0 ||
            !PreviewRoomBill(number,out var bill) || bill.Adjustment > -2) return false;
        int Net(bool matched)
        {
            int gross = SimMath.RoundToInt(bill.locked * (bill.satisfaction + ComfortBoost(bill.satisfaction,matched)));
            return gross - ChannelFee(gross,bill.channel);
        }
        int best = Net(true);
        if (best <= bill.Net) return false;
        offer = new VisitOffer(stay,bill,ComfortFor(bill),best,Net(false));
        return true;
    }

    public void ReadVisits(List<VisitOffer> offers)
    {
        offers.Clear();
        if (!CanVisit) return;
        foreach (int room in _stays.Keys)
            if (PreviewVisit(room,out var offer)) offers.Add(offer);
        offers.Sort((a,b) =>
        {
            int byGain = (b.bestNet-b.before.Net).CompareTo(a.bestNet-a.before.Net);
            if (byGain != 0) return byGain;
            int byRating = a.before.satisfaction.CompareTo(b.before.satisfaction);
            return byRating != 0 ? byRating : a.before.room.CompareTo(b.before.room);
        });
    }

    public bool TryVisitGuest(VisitOffer offer, GuestComfort choice, out RoomNightBill result)
    {
        result = default;
        int room = offer.before.room;
        if (choice < GuestComfort.Tea || choice > GuestComfort.Towels ||
            !PreviewVisit(room,out var current) || !current.Equals(offer)) return false;
        var stay = _stays[room];
        TodaysVisit = new GuestVisit {
            day = Clock.CurrentDay, room = room, concern = current.before.main,
            asked = current.wish, given = choice
        };
        stay.visit = TodaysVisit;
        _stays[room] = stay;
        result = PriceNight(stay,room,false);
        return true;
    }

    private void ReadVisitFromSave(ref Stay stay,int number)
    {
        var visit = stay.visit;
        int day = Clock.CurrentDay;
        if (!visit.ValidFor(number,day) || visit.day < day - stay.nightsBilled ||
            (visit.day == day && TodaysVisit.day == day))
        {
            stay.visit = default;
            return;
        }
        if (visit.day == day) TodaysVisit = visit;
    }
}
