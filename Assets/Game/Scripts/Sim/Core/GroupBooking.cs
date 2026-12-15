using System;
using System.Collections.Generic;

// A local party is a batch of real one-night direct bookings. The contract
// survives a move to the next property. Its totals are a breakdown of normal
// room receipts, never a second source of cash.
[Serializable]
public struct GroupBooking
{
    public int arrival, firstTicket, rooms, rate, paidRooms, receipts, lastBillDay;
    public RoomTier band;
    public float priceRatio;
    public bool referred;
    public int Total => rooms * rate;
    public static int TargetFor(int total) => (int)((95L * total + 99) / 100);
    public int ReferralTarget => TargetFor(Total);
    public bool Exists => arrival > 0 && firstTicket > 0 && rooms >= 2 && rooms <= 9 && rate > 0;
    public bool Includes(int ticket) => Exists && ticket >= firstTicket && ticket - firstTicket < rooms;
    public bool Recommended => Exists && paidRooms == rooms && receipts >= ReferralTarget;
}

public readonly struct GroupCapacity
{
    public readonly int vacant, service, reserve, arrivals, desk, turns;
    public int RoomLimit => Math.Max(0, Math.Min(vacant, service));
    internal GroupCapacity(int vacant, int reserve, int arrivals, int desk, int turns)
    {
        this.vacant = vacant;
        this.reserve = reserve;
        this.arrivals = arrivals;
        this.desk = desk;
        this.turns = turns;
        service = Math.Min(desk, turns) - arrivals - reserve;
    }
}

public readonly struct GroupOffer
{
    public readonly int day, rooms, rate, publicRate, standardRate, matching, maximum;
    public int ReferralGain => (rate - standardRate) * rooms;
    public readonly RoomTier band;
    public readonly bool referred;
    public readonly float ratio;
    public int Total => rooms * rate;
    public bool Available => rooms >= 2 && rate > 0;
    public GuestSegment Segment => band == RoomTier.Old ? GuestSegment.Budget : GuestSegment.Business;

    internal GroupOffer(int day, RoomTier band, int maximum, int matching, int limit,
                        int publicRate, int rate, int standardRate, float ratio, bool referred)
    {
        this.day = day;
        this.band = band;
        this.maximum = maximum;
        this.matching = matching;
        this.rooms = Math.Max(0, Math.Min(limit, Math.Min(matching, maximum)));
        this.publicRate = publicRate;
        this.rate = rate;
        this.standardRate = standardRate;
        this.ratio = ratio;
        this.referred = referred;
    }
}

public readonly struct GroupProgress
{
    public readonly int due, missed, inHouseNet, billRoom, visitRoom, projected;
    internal GroupProgress(GroupBooking g, int due, int staying, int inHouseNet, int billRoom, int visitRoom)
    {
        this.due = due;
        this.missed = Math.Max(0, g.rooms - g.paidRooms - due - staying);
        this.inHouseNet = inHouseNet;
        this.billRoom = billRoom;
        this.visitRoom = visitRoom;
        projected = g.receipts + inHouseNet;
    }
}

public sealed partial class HotelSim
{
    public GroupBooking Group => Journey.State.group;
    public bool TakesGroups => Scale == HotelScale.Townhouse || Scale == HotelScale.Courtyard || Scale == HotelScale.Grand;

    public int GroupInHouse
    {
        get
        {
            var group = Group;
            if (!group.Exists) return 0;
            int count = 0;
            foreach (var stay in _stays.Values)
                if (group.Includes(stay.reservationId)) ++count;
            return count;
        }
    }

    public bool GroupUnderway => Group.Exists && (Group.arrival >= Clock.CurrentDay || GroupInHouse > 0);
    public bool CanTakeGroup => TakesGroups && _horizonSeeded && _payrollDay == 0
        && Clock.CurrentMinute < SimClock.DayEndMinute && !GroupUnderway;

    // Only count group stays already checked in. An empty bed cannot fund
    // a referral. A room received on the night shift appears after opening.
    public GroupProgress ReadGroupProgress(List<int> rooms)
    {
        rooms.Clear();
        var g = Group;
        if (!g.Exists) return default;
        int due = 0, net = 0, bill = 0, loss = int.MaxValue, visit = 0, gain = 0;
        for (int i = 0; i < g.rooms; ++i)
            if (Bookings.Find(g.firstTicket + i)?.state == ReservationState.Booked) ++due;
        foreach (var pair in _stays)
        {
            if (!g.Includes(pair.Value.reservationId)) continue;
            int n = pair.Key;
            rooms.Add(n);
            if (!PreviewRoomBill(n, out var current)) continue;
            net += current.Net;
            if (current.Adjustment < loss || (current.Adjustment == loss && n < bill))
            {
                loss = current.Adjustment;
                bill = n;
            }
            if (!PreviewVisit(n, out var offer)) continue;
            int extra = offer.bestNet - current.Net;
            if (extra > gain || (extra == gain && n < visit))
            {
                visit = n;
                gain = extra;
            }
        }
        rooms.Sort();
        if (TodaysVisit.day == Clock.CurrentDay && rooms.Contains(TodaysVisit.room)) visit = TodaysVisit.room;
        return new GroupProgress(g, due, rooms.Count, net, bill, visit);
    }

    // Keep existing bookings, an allowance for walk-ins and one spare key.
    // Clean-room capacity is deliberately sustainable for a full shift, even
    // if today's unused stock would temporarily cover an understaffed desk.
    public GroupCapacity TomorrowGroupCapacity()
    {
        if (!CanTakeGroup) return default;
        int tomorrow = Clock.CurrentDay + 1;
        int open = ServiceableRooms;
        int used = Calendar.DemandOn(tomorrow, RoomTier.Old) + Calendar.DemandOn(tomorrow, RoomTier.Basic)
                 + Calendar.DemandOn(tomorrow, RoomTier.Better);
        int demand = DemandModel.ArrivalsFor(DemandCfg, open, Reputation.Stars, Pricing.PriceRatioFor(tomorrow),
            PricingPolicy.IsWeekend(tomorrow), .5, AverageDeliveredQuality());
        int reserve = BookingGenerator.WalkInDemandFor(demand) + 1;
        var rates = new ShiftRates(Staff, Clock.CurrentMinute, Pipeline.SupplyFactor);
        float pace = rates.inspectors > 0 ? Math.Min(rates.clean, rates.inspect) : rates.clean;
        int turns = (int)(pace * (PhaseScheduler.CheckInPeakStart - SimClock.DayStartMinute) / 60f);
        // Reserve time outside the main check-in wave for regular guests.
        int desk = (int)(rates.desk * 3.5f);
        return new GroupCapacity(open - used - reserve, reserve, Bookings.ArrivalsFor(tomorrow).Count, desk, turns);
    }

    // Each enquiry is for one published band. Relabelling a derelict room
    // cannot qualify the inn for the higher-paying groups.
    public GroupOffer QuoteGroup(RoomTier band)
    {
        if (!CanTakeGroup || band < RoomTier.Old || band > RoomTier.Better) return default;
        return QuoteGroup(band, TomorrowGroupCapacity());
    }

    public GroupCapacity ReadGroupOffers(List<GroupOffer> offers)
    {
        offers.Clear();
        var limit = TomorrowGroupCapacity();
        if (!CanTakeGroup) return limit;
        for (int i = (int)RoomTier.Old; i <= (int)RoomTier.Better; ++i)
            offers.Add(QuoteGroup((RoomTier)i, limit));
        return limit;
    }

    private GroupOffer QuoteGroup(RoomTier band, GroupCapacity limit)
    {
        int tomorrow = Clock.CurrentDay + 1;
        int matching = 0;
        for (int i = 0; i < Rooms.Count; ++i)
        {
            var r = Rooms.Peek(i);
            if (r.tier != band || !r.IsOpen || r.state == RoomSimState.Blocked || Renovations.IsRenovating(r.number)
                || !Furniture.RequiredFurnitureWorking(r.number)) continue;
            if (band == RoomTier.Old || RenovationPreview.MeetsQuality(DeliveredQualityOf(r.number), band))
                ++matching;
        }
        matching = Math.Max(0, matching - Calendar.DemandOn(tomorrow, band));
        int scale = Scale == HotelScale.Townhouse ? 1 : Scale == HotelScale.Courtyard ? 2 : 3;
        int maximum = scale * (band == RoomTier.Old ? 3 : 2);
        int listed = Pricing.PriceFor(tomorrow, band);
        float weekend = PricingPolicy.IsWeekend(tomorrow) ? PricingPolicy.WeekendMultiplier : 1f;
        int basis = Math.Max(1, Pricing.BaseRate(band));
        int market = SimMath.RoundToInt(basis * weekend);
        int PriceAt(int percent) => Math.Max(1, SimMath.RoundToInt(Math.Min(listed, market) * percent / 100f));
        int standard = band == RoomTier.Old ? 86 : 95;
        int price = PriceAt(standard + (Group.Recommended ? 5 : 0));
        return new GroupOffer(tomorrow, band, maximum, matching, limit.RoomLimit, listed,
                              price, PriceAt(standard), price / (float)basis, Group.Recommended);
    }

    public bool TryAcceptGroup(GroupOffer offer)
    {
        if (!offer.Available) return false;
        GroupOffer quote = QuoteGroup(offer.band);
        if (!quote.Available || quote.day != offer.day || quote.rooms != offer.rooms
            || quote.rate != offer.rate || quote.referred != offer.referred || quote.maximum != offer.maximum
            || quote.publicRate != offer.publicRate) return false;
        int first = Bookings.NextIdSeed;
        for (int i = 0; i < quote.rooms; ++i)
        {
            Bookings.Add(BookingChannels.DirectId, quote.day, 1, quote.band, quote.rate, quote.Segment, Clock.CurrentDay);
            Calendar.Reserve(quote.day, 1, quote.band);
        }
        Journey.State.group = new GroupBooking {
            arrival = quote.day, firstTicket = first, rooms = quote.rooms, rate = quote.rate,
            band = quote.band, priceRatio = quote.ratio, referred = quote.referred
        };
        return true;
    }

    private float GroupPriceRatio(int ticket, float fallback) =>
        Group.Includes(ticket) && Group.priceRatio > 0 ? Group.priceRatio : fallback;

    private void RecordGroupBill(Stay stay, RoomNightBill bill)
    {
        ref GroupBooking group = ref Journey.State.group;
        if (stay.nightsBilled != 0 || !group.Includes(stay.reservationId)) return;
        group.paidRooms++;
        group.receipts += bill.Net;
        group.lastBillDay = bill.day;
    }
}
