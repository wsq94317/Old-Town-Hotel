using System;

// A signed note may bring one friend after the regular arrivals. The
// note never reserves a key, replaces a booking or pays by itself.
[Serializable]
public struct GuestBook
{
    public int sourceDay, sourceRoom;
    public RoomTier band;
    public GuestSegment segment;
    public float delivered;
    public int arrivalDay, room, ticket;
    public int nights, receipts;
    public int LastEvening => sourceDay + HotelSim.RecommendationDays;

    public bool WaitingOn(int day) => sourceDay > 0 && day > sourceDay && day <= LastEvening
        && arrivalDay == 0 && ticket == 0;
}

public sealed partial class HotelSim
{
    public const int RecommendationDays = 3;
    public const float PraiseThreshold = 1.03f;
    public const int FriendArrivalMinute = 21 * 60;
    public GuestBook Recommendations => Journey.State.recommendations;

    // Keep a second voice beside the strongest complaint. This comes from
    // a real paid bill, even if that guest has already left the hotel.
    public bool TryReadPraise(int day, out RoomNightBill best)
    {
        best = default;
        foreach (var b in _lastRoomBills)
        {
            if (b.day != day || b.day <= 0 || b.locked <= 0 || b.paid <= b.locked || b.fromReview
                || !(b.satisfaction >= PraiseThreshold && b.satisfaction <= ReputationLedger.MaxSatisfaction)
                || b.segment < GuestSegment.Budget || b.segment > GuestSegment.Vip
                || !Rooms.Contains(b.room) || !(b.delivered >= 0f && b.delivered <= 1f)) continue;
            if (best.room == 0 || b.satisfaction > best.satisfaction ||
                (b.satisfaction == best.satisfaction && b.room < best.room)) best = b;
        }
        return best.room != 0;
    }

    public bool CanPostPraise(int sourceDay)
    {
        int day = Clock.CurrentDay;
        return sourceDay == day - 1 && Clock.CurrentMinute < FriendArrivalMinute
            && (Recommendations.sourceDay == 0 || day > Recommendations.LastEvening)
            && TryReadPraise(sourceDay, out _);
    }

    public bool TryPostPraise(int sourceDay, int number)
    {
        if (!CanPostPraise(sourceDay) || !TryReadPraise(sourceDay, out var bill) || number != bill.room)
            return false;
        var prior = Recommendations;
        Journey.State.recommendations = new GuestBook {
            sourceDay = sourceDay, sourceRoom = number, segment = bill.segment, delivered = bill.delivered,
            band = bill.bandRecorded ? bill.band : Rooms.At(number).tier,
            nights = prior.nights, receipts = prior.receipts
        };
        return true;
    }

    // A room of the same listed tier may stand in for the original.
    // Two percentage points allow for normal wear since yesterday.
    public int RecommendationRoom() => PickFriendRoom(out _);

    private int PickFriendRoom(out bool flexible)
    {
        flexible = false;
        var note = Recommendations;
        if (!note.WaitingOn(Clock.CurrentDay) || note.band < RoomTier.Old || note.band > RoomTier.Better
            || note.segment < GuestSegment.Budget || note.segment > GuestSegment.Vip
            || !(note.delivered >= 0f && note.delivered <= 1f) || !Rooms.Contains(note.sourceRoom)) return 0;

        int best = 0, spare = 0;
        float top = -1f, spareQuality = -1f;
        for (int i = 0; i < Rooms.Count; i++)
        {
            var r = Rooms.Peek(i);
            int n = r.number;
            if (!GuestRoomReady(r) || !Furniture.RequiredFurnitureWorking(n)
                || Postcard.invited && Postcard.visitDay == 0 && Postcard.targetRoom == n) continue;
            float quality = Furniture.DeliveredQuality(n);
            // On a later evening the friend will also consider a
            // plain room at its own price, never at a suite rate.
            if (Clock.CurrentDay > note.sourceDay + 1 && r.tier == RoomTier.Old
                && (quality > spareQuality || quality == spareQuality && n < spare))
            {
                spare = n;
                spareQuality = quality;
            }
            if (r.tier != note.band || quality + .02f < note.delivered) continue;
            if (n == note.sourceRoom) return n;
            if (quality > top || quality == top && n < best) { best = n; top = quality; }
        }
        flexible = best == 0 && spare != 0;
        return flexible ? spare : best;
    }

    private void ReceiveRecommendedGuest()
    {
        int minute = Clock.CurrentMinute, day = Clock.CurrentDay;
        if (minute < FriendArrivalMinute || minute >= SimClock.DayEndMinute || minute % 5 != 0
            || _payrollDay > 0 || !Recommendations.WaitingOn(day) || CurrentCheckInsPerHour <= 0f
            || ReadArrivalPlan().Remaining > 0) return;

        int number = PickFriendRoom(out bool flexible);
        if (number == 0) return;
        var note = Recommendations;
        var band = Rooms.At(number).tier;
        var guest = flexible ? GuestSegment.Budget : note.segment;
        int price = Pricing.PriceFor(day, band);
        var booking = Bookings.Add(BookingChannels.DirectId, day, 1, band, price, guest, day);
        note.ticket = booking.id;
        note.room = number;
        note.arrivalDay = day;
        Journey.State.recommendations = note;
        ++ReservationArrivalsToday;
        ++ArrivalsPlannedToday;
        AdmitToReadyRoom(number, booking, guest, Pricing.PriceRatioFor(day), 0);
    }

    private void RecordRecommendation(RoomNightBill bill)
    {
        if (!bill.fromReview) return;
        var note = Recommendations;
        ++note.nights;
        note.receipts += bill.Net;
        Journey.State.recommendations = note;
    }
}
