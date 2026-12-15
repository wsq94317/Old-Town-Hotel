using System;
using System.Collections.Generic;

// A personal hand-off consumes a real booking from today's desk or arrivals.
// The displayed choices are a read-only preview. Commit always rechecks inventory.
public enum KeyRequest { NearHall, Garden, QuietEnd, Condition, Street, Style }

[Serializable]
public sealed class ManagerShift
{
    public int day, served, matches, streak, tips, paid, bestStreak, perfectDays, bonusMaterials;
    public List<int> bookings = new List<int>();
    public List<int> favourites = new List<int>();

    public ManagerShift Copy()
    {
        var copy = (ManagerShift)MemberwiseClone();
        copy.bookings = bookings == null ? new List<int>() : new List<int>(bookings);
        copy.favourites = favourites == null ? new List<int>() : new List<int>(favourites);
        return copy;
    }
}

public readonly struct GuestKey
{
    public readonly int room, hallDistance, condition;
    public readonly bool garden;
    public readonly bool hasPair;

    public GuestKey(int room, int hallDistance, bool garden, int condition)
        : this(room, hallDistance, garden, condition, false) { }

    internal GuestKey(int room, int hallDistance, bool garden, int condition, bool paired)
    {
        hasPair = paired;
        this.room = room;
        this.hallDistance = hallDistance;
        this.garden = garden;
        this.condition = condition;
    }

    public int Score(KeyRequest request)
    {
        switch (request)
        {
            case KeyRequest.NearHall: return -hallDistance;
            case KeyRequest.QuietEnd: return hallDistance;
            case KeyRequest.Garden: return garden ? 1 : 0;
            case KeyRequest.Street: return garden ? 0 : 1;
            case KeyRequest.Style: return hasPair ? 1 : 0;
            default: return condition;
        }
    }
}

public sealed class KeyOffer
{
    public int day, ticket, rate, nights, tip, served, streak, wait;
    public GuestSegment segment;
    public bool queued;
    public KeyRequest request;
    public int GreetingVariant => 1 + ((served + day) & 1);
    public int StyleBonus => request == KeyRequest.Style ? SignatureRequest.For(segment).bonus : 0;
    public readonly List<GuestKey> choices = new List<GuestKey>();
    public bool Matches(int number)
    {
        int best = int.MinValue;
        int selected = int.MinValue;
        foreach (var key in choices)
        {
            int score = key.Score(request);
            best = Math.Max(score, best);
            if (key.room == number) selected = score;
        }
        return best != int.MinValue && selected == best;
    }
}

public sealed partial class HotelSim
{
    public const int PersonalCheckInLimit = 3;
    public ManagerShift PersonalDesk => Journey.State.managerShift;
    public bool CanGreet => (PersonalDesk.day != Clock.CurrentDay || PersonalDesk.served < PersonalCheckInLimit)
        && _overbookings.Count == 0 && Clock.CurrentMinute < SimClock.DayEndMinute
        && CurrentTicket() > 0;

    private int CurrentTicket()
    {
        int ticket = _deskQueue.Count > 0 ? _deskQueue.Peek().ticket
            : _pendingArrivals.Count > 0 ? _pendingArrivals.Peek() : 0;
        return ticket > 0 && IsDueArrival(ticket) ? ticket : 0;
    }

    private bool GuestRoomReady(RoomRecord room) =>
        room.state == RoomSimState.Ready && !_stays.ContainsKey(room.number)
        && !Renovations.IsRenovating(room.number) && !Clearing.IsClearing(room.number)
        && (Furniture.InRoom(room.number).Count == 0 || Furniture.RequiredFurnitureWorking(room.number));

    public bool HasPersonalCheckIn() => HasPersonalCheckIn(out _);

    // The invitation must use the actual queue head, even when another
    // reservation would be easier to fill in the evening forecast.
    public bool HasPersonalCheckIn(out GuestSegment segment)
    {
        segment = default;
        if (!CanGreet) return false;
        var reservation = Bookings.Find(CurrentTicket());
        segment = reservation.segment;
        var band = reservation.tier;
        for (int i = 0; i < Rooms.Count; i++)
        {
            var room = Rooms.Peek(i);
            if (room.tier == band && GuestRoomReady(room)) return true;
        }
        return false;
    }

    // The world supplies the same floor coordinates used by the room camera.
    public KeyOffer PreviewKeys(Func<int, int, GuestKey> layout)
    {
        if (layout == null || !CanGreet) return null;
        int ticket = CurrentTicket();
        var reservation = Bookings.Find(ticket);
        int day = Clock.CurrentDay;
        int served = PersonalDesk.day == day ? PersonalDesk.served : 0;
        int streak = PersonalDesk.day == day ? PersonalDesk.streak : 0;
        var offer = new KeyOffer
        {
            day = day, ticket = ticket, served = served, streak = streak,
            rate = reservation.lockedPrice, nights = reservation.nights, segment = reservation.segment,
            queued = _deskQueue.Count > 0, wait = DeskOldestWaitMinutes,
            tip = MatchingTip(streak)
        };
        var stock = new List<GuestKey>();
        SignatureRequest wish = AcceptsStyleRequests ? SignatureRequest.For(offer.segment) : default;
        bool hasMatch = false;
        for (int i = 0; i < Rooms.Count; i++)
        {
            var room = Rooms.Peek(i);
            if (room.tier != reservation.tier || !GuestRoomReady(room)) continue;
            int quality = SimMath.RoundToInt(1000 * Furniture.DeliveredQuality(room.number));
            var key = layout(room.number, quality);
            if (key.room != room.number) return null;
            bool fits = wish.Fits(RoomDesigns.For(room.number));
            hasMatch |= fits;
            stock.Add(new GuestKey(key.room, key.hallDistance, key.garden, key.condition, fits));
        }
        if (stock.Count == 0) return null;

        // The first shift teaches location, outlook, then condition. Later shifts rotate.
        int first = ((day - 1) * 3 + served) % 5;
        if (day == 1 && served == 2) first = (int)KeyRequest.Condition;
        if (hasMatch)
        {
            offer.request = KeyRequest.Style;
            offer.tip += offer.StyleBonus;
        }
        for (int i = 0; !hasMatch && i < 5; i++)
        {
            offer.request = (KeyRequest)((first + i) % 5);
            if (stock.Exists(k => k.Score(offer.request) != stock[0].Score(offer.request))) break;
        }
        stock.Sort((a,b) =>
        {
            int order = a.Score(offer.request).CompareTo(b.Score(offer.request));
            return order != 0 ? order : a.room.CompareTo(b.room);
        });
        offer.choices.Add(stock[stock.Count - 1]);
        if (stock.Count > 1) offer.choices.Add(stock[0]);
        if (stock.Count > 2) offer.choices.Add(stock[1 + ticket % (stock.Count - 2)]);
        offer.choices.Sort((a,b) => a.room.CompareTo(b.room));
        return offer;
    }

    public bool HandOverKey(int ticket, int roomNumber, Func<int, int, GuestKey> layout, out int tip)
    {
        tip = 0;
        var offer = PreviewKeys(layout);
        if (offer == null || ticket != offer.ticket || !offer.choices.Exists(key => key.room == roomNumber)) return false;
        var reservation = Bookings.Find(ticket);
        if (offer.queued)
        {
            _deskQueue.Dequeue();
            _deskCredit = 0;
            PeakCheckInWaitToday = Math.Max(PeakCheckInWaitToday, offer.wait);
        }
        else
        {
            _pendingArrivals.Dequeue();
            _arrivalsReleasedToday++;
        }
        AdmitToReadyRoom(roomNumber, reservation, reservation.segment, Pricing.PriceRatioFor(offer.day), offer.wait);
        var stay = _stays[roomNumber];
        stay.greetingVariant = offer.GreetingVariant;
        _stays[roomNumber] = stay;
        if (PersonalDesk.day != offer.day)
            Journey.State.managerShift = new ManagerShift { day = offer.day,
                bestStreak = PersonalDesk.bestStreak, perfectDays = PersonalDesk.perfectDays };
        var shift = PersonalDesk;
        shift.served++;
        shift.bookings.Add(ticket);
        if (offer.Matches(roomNumber))
        {
            shift.matches++;
            shift.streak++;
            shift.bestStreak = Math.Max(shift.bestStreak, shift.streak);
            if (shift.streak == PersonalCheckInLimit)
            {
                shift.perfectDays++;
                shift.bonusMaterials = MaterialsThatFit(1);
                Materials.Add(shift.bonusMaterials);
            }
            shift.favourites.Add(ticket);
            tip = offer.tip;
            shift.tips += tip;
            RecordCashCredit(tip);
        }
        else shift.streak = 0;
        UpdateEventVisitors();
        return true;
    }
}
