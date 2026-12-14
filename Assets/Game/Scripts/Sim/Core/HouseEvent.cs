using System;

// Venue tickets are local day visitors. A guest can refer a visitor, but is not
// charged a second room bill or cloned into the guest ledger.
public enum HouseVenue { None, GardenTea, Piano }

[Serializable]
public sealed class HouseEventState
{
    public int day, start, seats, tickets, price, fee, localBuyers;
    public HouseVenue venue;
    public bool premium;
    public int lifetimeTickets, soldOutCount, venuesPlayed;
    public bool HasRegulars => lifetimeTickets >= 12 && (venuesPlayed & 3) == 3;
    public int Gross => tickets * price;
    public int Margin => Gross - fee;
    public int Finish => start + HotelSim.EventMinutes;
    public HouseEventState Copy() => (HouseEventState)MemberwiseClone();
}

public readonly struct HouseEventQuote
{
    public readonly HouseVenue venue;
    public readonly bool premium;
    public readonly int day, minute, price, fee, seats, tickets, locals;
    public int Gross => price * tickets;
    public int Margin => Gross - fee;
    public int BreakEven => (fee + price - 1) / price;

    internal HouseEventQuote(HouseVenue venue, bool premium, int day, int minute, int price,
        int fee, int seats, int locals, int referrals)
    {
        this.venue = venue;
        this.premium = premium;
        this.day = day;
        this.minute = minute;
        this.price = price;
        this.fee = fee;
        this.seats = seats;
        this.locals = Math.Min(seats, locals);
        tickets = Math.Min(seats, locals + referrals);
    }
}

public sealed partial class HotelSim
{
    public const int EventMinutes = 60;
    public HouseEventState HouseEvent => Journey.State.houseEvent;
    public bool HasEventToday => HouseEvent.day == Clock.CurrentDay && HouseEvent.venue != HouseVenue.None;
    public bool EventIsLive => HasEventToday && Clock.CurrentMinute < HouseEvent.Finish;
    public bool CanHostEvent => !HasEventToday && Clock.MinutesRemainingToday >= EventMinutes
        && Journey.State.lastClosedDay < Clock.CurrentDay;
    public int EventSalesToday => HasEventToday ? HouseEvent.Gross : 0;
    public int EventFeeToday => HasEventToday ? HouseEvent.fee : 0;
    public int EventCapacity
    {
        get
        {
            int n = Journey.State.restored.Count;
            return n >= 16 ? 8 : n >= 8 ? 7 : n >= 4 ? 6 : n >= 1 ? 5 : 4;
        }
    }
    public int NextSeatTarget => EventCapacity switch { 4 => 1, 5 => 4, 6 => 8, 7 => 16, _ => 0 };

    // The town market favours different venues. Day one teaches the quieter
    // tea service. A concert attracts more passing trade the following day.
    public HouseVenue PopularVenue => Clock.CurrentDay % 4 <= 1
        ? HouseVenue.GardenTea : HouseVenue.Piano;

    private int EventReferrals(HouseVenue venue, bool premium)
    {
        int count = 0;
        foreach (var stay in _stays.Values)
        {
            bool music = stay.segment == GuestSegment.Vip || stay.segment == GuestSegment.Party;
            bool fit = music == (venue == HouseVenue.Piano);
            if (!fit) continue;
            // A great personal welcome can persuade even a budget guest to
            // recommend the premium service to friends.
            bool delighted = PersonalDesk.day == Clock.CurrentDay && PersonalDesk.favourites.Contains(stay.reservationId);
            if (premium && !delighted && stay.segment != GuestSegment.Vip) continue;
            count++;
        }
        return count;
    }

    public HouseEventQuote QuoteEvent(HouseVenue venue, bool premium)
    {
        if (venue != HouseVenue.GardenTea && venue != HouseVenue.Piano) return default;
        bool tea = venue == HouseVenue.GardenTea;
        int price = tea ? (premium ? 23 : 14) : (premium ? 36 : 22);
        int fee = tea ? 22 : 44;
        int locals = (venue == PopularVenue ? 3 : 1) + (HouseEvent.HasRegulars ? 1 : 0);
        if (premium) locals = Math.Max(0, locals - 2);
        return new HouseEventQuote(venue, premium, Clock.CurrentDay, Clock.CurrentMinute, price,
            fee, EventCapacity, locals, EventReferrals(venue, premium));
    }

    public bool TryOpenEvent(HouseEventQuote offer)
    {
        if (!CanHostEvent || offer.venue == HouseVenue.None || offer.day != Clock.CurrentDay
            || offer.minute != Clock.CurrentMinute) return false;
        var q = QuoteEvent(offer.venue, offer.premium);
        if (q.tickets == 0 || q.tickets != offer.tickets || q.seats != offer.seats ||
            q.fee != offer.fee || q.price != offer.price || Cash < -q.Margin) return false;
        var show = HouseEvent;
        show.day = q.day;
        show.start = q.minute;
        show.venue = q.venue;
        show.premium = q.premium;
        show.seats = q.seats;
        show.price = q.price;
        show.fee = q.fee;
        show.localBuyers = q.locals;
        show.tickets = 0;
        show.venuesPlayed |= q.venue == HouseVenue.GardenTea ? 1 : 2;
        SellEventTickets(q.tickets);
        return true;
    }

    // Sold seats cannot be lost when a resident leaves. Local demand and
    // capacity are locked at opening. Loyalty unlocks only affect later days.
    private void UpdateEventVisitors()
    {
        var show = HouseEvent;
        if (!EventIsLive || show.tickets >= show.seats) return;
        int demand = show.localBuyers + EventReferrals(show.venue, show.premium);
        SellEventTickets(Math.Min(demand, show.seats));
    }

    private void SellEventTickets(int tickets)
    {
        var show = HouseEvent;
        int added = tickets - show.tickets;
        if (added <= 0) return;
        show.tickets = tickets;
        show.lifetimeTickets += added;
        if (show.tickets == show.seats) show.soldOutCount++;
        RecordMiscIncome(added * show.price);
    }
}
