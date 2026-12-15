using System;

// Venue tickets are local day visitors. A guest can refer a visitor, but is not
// charged a second room bill or cloned into the guest ledger.
public enum HouseVenue { None, GardenTea, Piano }

[Serializable]
public sealed class HouseEventState
{
    public int day, start, seats, tickets, price, fee, localBuyers;
    // The day of the most recent paid feature and the one used by this show
    // may differ if a new feature was bought after today's doors opened.
    public int featureDay, usedFeatureDay, readers;
    public HouseVenue venue;
    public bool premium;
    // Kept on the receipt. Loading an old receipt should never invent a sale.
    public bool regularTicket;
    public int regularsEarnedDay;
    public int lifetimeTickets, soldOutCount, venuesPlayed;
    public const int RegularTarget = 12;
    public bool HasRegulars => lifetimeTickets >= RegularTarget && (venuesPlayed & 3) == 3;
    public bool EarnedThisShow => day > 0 && regularsEarnedDay == day && HasRegulars;
    public bool WillEarnRegulars(HouseEventQuote offer) =>
        !HasRegulars && offer.tickets > 0 && lifetimeTickets + offer.tickets >= RegularTarget
        && ((venuesPlayed | (int)offer.venue) & 3) == 3;
    public int Gross => tickets * price;
    public int Margin => Gross - fee;
    public int Finish => start + HotelSim.EventMinutes;
    public HouseEventState Copy() => (HouseEventState)MemberwiseClone();
}

public readonly struct HouseEventQuote
{
    public readonly HouseVenue venue;
    public readonly bool premium, reserveReaders, regularTicket;
    public readonly int day, minute, price, fee, seats, tickets, locals;
    public readonly int featureDay, readers;
    public int Gross => price * tickets;
    public int Margin => Gross - fee;
    public int BreakEven => (fee + price - 1) / price;

    internal HouseEventQuote(HouseVenue venue, bool premium, int day, int minute, int price,
        int fee, int seats, int locals, int referrals, int featureDay, bool reserveReaders, bool regularTicket)
    {
        this.venue = venue;
        this.premium = premium;
        this.day = day;
        this.minute = minute;
        this.price = price;
        this.fee = fee;
        this.seats = seats;
        this.regularTicket = regularTicket;
        this.locals = Math.Min(seats, locals + (regularTicket ? 1 : 0));
        this.reserveReaders = reserveReaders;
        this.featureDay = featureDay;
        int regularSeats = Math.Min(seats,this.locals + referrals);
        readers = featureDay > 0 ? Math.Min(HotelSim.FeatureReaders,seats-regularSeats) : 0;
        tickets = regularSeats + readers;
    }
}

public sealed partial class HotelSim
{
    public const int EventMinutes = 60;
    public const int FeatureReaders = 3;
    public const int FeatureCost = 50;
    public int PendingFeature
    {
        get
        {
            int paid = HouseEvent.featureDay;
            return paid > 0 && paid <= Clock.CurrentDay && Clock.CurrentDay-paid <= 1 &&
                paid >= HouseEvent.day && paid > HouseEvent.usedFeatureDay ? paid : 0;
        }
    }
    public bool CanHostWriter => PendingFeature==0 && HouseEvent.featureDay < Clock.CurrentDay &&
        Clock.CurrentMinute<SimClock.DayEndMinute && Journey.State.lastClosedDay < Clock.CurrentDay && _payrollDay==0;

    // Payment is immediate. The first show opened by tomorrow's close can
    // attract the readers. No new room reservations and no credits to the till.
    public bool TryHostWriter(ServiceCall call)
    {
        if (!CanHostWriter || !call.received || call.id != "influencer" ||
            !call.InWindow(Clock.CurrentDay,Clock.CurrentMinute) || !TrySpendCash(FeatureCost)) return false;
        HouseEvent.featureDay = Clock.CurrentDay;
        return true;
    }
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

    public bool CanReserveReaders => PendingFeature == Clock.CurrentDay && CanHostEvent;
    public HouseEventQuote QuoteEvent(HouseVenue venue, bool premium, bool reserveReaders = false)
    {
        bool later=reserveReaders && CanReserveReaders;
        return QuoteEventFor(venue,premium,later ? 0 : PendingFeature,later);
    }

    // A quote for the writer's proposal compares the two best available
    // programs right now. No reservation or attendance is added by previewing.
    public HouseEventQuote BestProgram(bool withWriter)
    {
        if (!CanHostEvent) return default;
        int day=withWriter ? Clock.CurrentDay : 0;
        var best=default(HouseEventQuote);
        for(int i=0; i<4; ++i)
        {
            var option=QuoteEventFor(i<2 ? HouseVenue.GardenTea : HouseVenue.Piano,(i&1)!=0,day,false);
            if (option.tickets>0 && (best.venue==HouseVenue.None || option.Margin>best.Margin ||
                option.Margin==best.Margin && option.tickets>best.tickets)) best=option;
        }
        return best;
    }

    private HouseEventQuote QuoteEventFor(HouseVenue venue, bool premium,int featureDay,bool later)
    {
        if (venue != HouseVenue.GardenTea && venue != HouseVenue.Piano) return default;
        bool tea = venue == HouseVenue.GardenTea;
        int price = tea ? (premium ? 23 : 14) : (premium ? 36 : 22);
        int fee = tea ? 22 : 44;
        // Price sensitivity applies to passers-by. The returning customer
        // reserves one of the actual seats, even on a quiet premium evening.
        int locals = venue == PopularVenue ? 3 : 1;
        if (premium) locals = Math.Max(0, locals - 2);
        return new HouseEventQuote(venue, premium, Clock.CurrentDay, Clock.CurrentMinute, price,
            fee, EventCapacity, locals, EventReferrals(venue, premium), featureDay,later,HouseEvent.HasRegulars);
    }

    public bool TryOpenEvent(HouseEventQuote offer)
    {
        if (!CanHostEvent || offer.venue == HouseVenue.None || offer.day != Clock.CurrentDay
            || offer.minute != Clock.CurrentMinute) return false;
        var q = QuoteEvent(offer.venue, offer.premium, offer.reserveReaders);
        if (q.tickets == 0 || q.tickets != offer.tickets || q.seats != offer.seats ||
            q.fee != offer.fee || q.price != offer.price || Cash < -q.Margin ||
            q.featureDay != offer.featureDay || q.readers != offer.readers || q.locals != offer.locals ||
            q.reserveReaders != offer.reserveReaders || q.regularTicket != offer.regularTicket) return false;
        var show = HouseEvent;
        show.day = q.day;
        show.start = q.minute;
        show.venue = q.venue;
        show.premium = q.premium;
        show.seats = q.seats;
        show.price = q.price;
        show.fee = q.fee;
        show.localBuyers = q.locals;
        show.regularTicket = q.regularTicket;
        show.usedFeatureDay = q.featureDay;
        show.readers = q.readers;
        show.tickets = 0;
        SellEventTickets(q.tickets);
        return true;
    }

    // Sold seats cannot be lost when a resident leaves. Local demand and
    // capacity are locked at opening. Loyalty unlocks only affect later days.
    private void UpdateEventVisitors()
    {
        var show = HouseEvent;
        if (!EventIsLive || show.tickets >= show.seats) return;
        int demand = show.localBuyers + show.readers + EventReferrals(show.venue, show.premium);
        SellEventTickets(Math.Min(demand, show.seats));
    }

    private void SellEventTickets(int tickets)
    {
        var show = HouseEvent;
        int added = tickets - show.tickets;
        if (added <= 0) return;
        bool alreadyEarned = show.HasRegulars;
        show.venuesPlayed |= show.venue == HouseVenue.GardenTea ? 1 : 2;
        show.tickets = tickets;
        show.lifetimeTickets += added;
        if (!alreadyEarned && show.HasRegulars) show.regularsEarnedDay = show.day;
        if (show.tickets == show.seats) show.soldOutCount++;
        RecordMiscIncome(added * show.price);
    }
}
