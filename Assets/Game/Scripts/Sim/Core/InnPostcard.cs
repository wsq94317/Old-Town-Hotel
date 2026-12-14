using System;

// An optional return booking attached to a real guest. No scene references or
// timers outside the simulation, so a save can resume any point of the visit.
[Serializable]
public sealed class InnPostcard
{
    public int firstDay, firstRoom, firstTicket, firstRate, firstPaid, departedOn;
    public GuestSegment segment;
    public int targetRoom;
    public bool invited, signature, quiet;
    public int visitDay, visitTicket, returnRate, returnPaid, returnScore, returnWait;
    public float returnSatisfaction;
    public bool settled, collected;
    public int grantDay, cashBeforeGrant;
    public int scoredFirstNights;
    public float firstSatisfactionTotal;
    public int Grant => signature ? 180 : 60;
    public InnPostcard Copy() => (InnPostcard)MemberwiseClone();
}

public enum PostcardStatus
{
    PickRoom, FirstGuest, FirstStay, NeedsInvitation, NeedsWork,
    NeedsDesign, NeedsService, TooEarly, NextDay, DeskBusy, OtherBookings,
    Expected, InResidence, Letter, Album
}

public sealed partial class HotelSim
{
    public InnPostcard Postcard => Journey.State.postcard;
    public const int SignatureScore = 8;

    public int RoomDesignScore(int number) => RoomDesignLedger.Score(RoomDesigns.For(number));

    // The first reopened room gets one complimentary service. It doesn't
    // replace destroyed fixtures or change the age, design or rate.
    public bool HasOpeningWarranty(int number)
    {
        var j = Journey.State;
        if (j.warrantyRoom != 0 || j.restored.Count == 0 || j.restored[0] != number
            || !Rooms.Contains(number) || Rooms.At(number).state != RoomSimState.Blocked
            || Renovations.IsRenovating(number) || HasActiveStay(number)) return false;
        bool broken = false;
        foreach (var item in Furniture.InRoom(number))
        {
            if (item.wrecked || item.IsUnderRepair) return false;
            if (item.IsFaulted) broken = true;
        }
        return broken;
    }

    public bool UseOpeningWarranty(int number)
    {
        if (!HasOpeningWarranty(number)) return false;
        Journey.State.warrantyRoom = number;
        Furniture.ReviveRoomHealth(number);
        SyncRoomBlocksFromFurniture();
        return true;
    }

    // In an older game with no remaining ruins, any room can tell its story.
    public bool CanFeatureRoom(int room)
    {
        if (!Rooms.Contains(room)) return false;
        return Rooms.At(room).state == RoomSimState.Ruined
            || Journey.State.restored.Contains(room) || Journey.State.renovated.Contains(room)
            || Rooms.CountOf(RoomSimState.Ruined) == 0;
    }

    public int SuggestedPostcardRoom()
    {
        if (Rooms.Contains(Postcard.targetRoom)) return Postcard.targetRoom;
        foreach (int n in Journey.State.restored) if (Rooms.Contains(n)) return n;
        for (int i = 0; i < Rooms.Count; i++)
        {
            int n = Rooms.Peek(i).number;
            if (Clearing.IsClearing(n) || Renovations.IsReclaiming(n)) return n;
        }
        if (TryFindRuinedRoom(out int number)) return number;
        return Rooms.Count > 0 ? Rooms.Peek(0).number : 0;
    }

    // A standing invitation can be changed until the room is actually handed
    // over. It does not block inventory or displace existing reservations.
    public bool InvitePostcardGuest(int number, bool signature)
    {
        var p = Postcard;
        if (p.visitDay != 0 || !CanFeatureRoom(number)) return false;
        p.targetRoom = number;
        p.invited = true;
        p.signature = signature;
        p.quiet = false;
        return true;
    }

    public bool WithdrawPostcardInvitation()
    {
        if (Postcard.visitDay != 0 || !Postcard.invited) return false;
        Postcard.invited = false;
        return true;
    }

    public PostcardStatus PostcardProgress()
    {
        var p = Postcard;
        if (p.collected) return PostcardStatus.Album;
        if (p.settled) return PostcardStatus.Letter;
        if (p.visitDay > 0) return PostcardStatus.InResidence;
        if (!Rooms.Contains(p.targetRoom)) return PostcardStatus.PickRoom;
        if (!p.invited) return PostcardStatus.NeedsInvitation;
        if (p.firstDay == 0) return PostcardStatus.FirstGuest;
        if (p.departedOn == 0) return PostcardStatus.FirstStay;
        if (Clock.CurrentDay <= p.departedOn || Clock.CurrentMinute >= 21 * 60) return PostcardStatus.NextDay;
        int n = p.targetRoom;
        var room = Rooms.At(n);
        if (room.state == RoomSimState.Ruined || room.state == RoomSimState.Blocked || Renovations.IsRenovating(n))
            return PostcardStatus.NeedsWork;
        if (p.signature && RoomDesignScore(n) < SignatureScore) return PostcardStatus.NeedsDesign;
        if (room.state != RoomSimState.Ready || HasActiveStay(n)
            || (Furniture.InRoom(n).Count != 0 && !Furniture.RequiredFurnitureWorking(n)))
            return PostcardStatus.NeedsService;
        if (Clock.CurrentMinute < 10 * 60) return PostcardStatus.TooEarly;
        if (CurrentCheckInsPerHour <= 0f || _deskQueue.Count > 0) return PostcardStatus.DeskBusy;
        if (PendingOverbookings.Count > 0 || Rooms.SellableCount <= Bookings.ArrivalsFor(Clock.CurrentDay).Count)
            return PostcardStatus.OtherBookings;
        return PostcardStatus.Expected;
    }

    private void ReceivePostcardGuest()
    {
        var p = Postcard;
        if (!p.invited || p.visitDay > 0 || Clock.CurrentMinute % 5 != 0
            || PostcardProgress() != PostcardStatus.Expected) return;

        int day = Clock.CurrentDay;
        var band = Rooms.At(p.targetRoom).tier;
        int price = Pricing.PriceFor(day, band);
        var ticket = Bookings.Add(BookingChannels.DirectId, day, 1, band, price, p.segment, day);
        p.visitDay = day;
        p.visitTicket = ticket.id;
        p.returnScore = RoomDesignScore(p.targetRoom);
        p.returnRate = price;
        p.invited = false;
        // This guest is meeting the manager by appointment. The reservation
        // belongs in the ledger, never in the timed walk-in queue as well.
        ArrivalsPlannedToday++;
        ReservationArrivalsToday++;
        AdmitToReadyRoom(p.targetRoom, ticket, p.segment, Pricing.PriceRatioFor(day), 0);
    }

    private void RecordPostcardArrival(int room)
    {
        var p = Postcard;
        if (p.firstDay != 0) return;
        var stay = _stays[room];
        p.firstDay = Clock.CurrentDay;
        p.firstRoom = room;
        p.firstTicket = stay.reservationId;
        p.firstRate = stay.nightlyRate;
        p.segment = stay.segment;
    }

    // Point the guest objective at real work already in progress. A legacy
    // "occupied" placeholder has no bill and cannot complete a signature night.
    public int SignatureInProgress()
    {
        int best = 0, priority = 0;
        for (int i = 0; i < Rooms.Count; ++i)
        {
            var room = Rooms.Peek(i);
            if (RoomDesignScore(room.number) < SignatureScore || room.state == RoomSimState.Ruined
                || Renovations.IsRenovating(room.number)) continue;
            int rank = HasActiveStay(room.number) ? 6
                : room.state == RoomSimState.Ready ? 5
                : room.state == RoomSimState.AwaitingInspection ? 4
                : room.state == RoomSimState.Cleaning ? 3
                : room.state == RoomSimState.Dirty ? 2
                : room.state == RoomSimState.Blocked ? 1 : 0;
            if (rank <= priority) continue;
            priority = rank;
            best = room.number;
            if (rank == 6) break;
        }
        return best;
    }

    private void RecordPostcardNight(int number, Stay stay, int paid, float satisfaction)
    {
        if (Journey.State.firstSignatureStay == 0 && RoomDesignScore(number) >= SignatureScore)
        {
            var j = Journey.State;
            j.firstSignatureStay = number;
            j.firstSignatureDay = Clock.CurrentDay;
            j.firstSignatureScore = RoomDesignScore(number);
            j.firstSignatureRate = stay.nightlyRate;
            j.firstSignaturePaid = paid;
            j.firstSignatureSatisfaction = satisfaction;
        }
        var p = Postcard;
        if (p.firstDay > 0 && p.departedOn == 0 && p.firstRoom == number && p.firstTicket == stay.reservationId)
        {
            p.firstPaid += paid;
            ++p.scoredFirstNights;
            p.firstSatisfactionTotal += satisfaction;
            if (stay.nightsLeft <= 1) p.departedOn = Clock.CurrentDay;
        }
        if (p.visitDay == 0 || p.settled || p.visitTicket != stay.reservationId || p.targetRoom != number) return;
        p.returnPaid = paid;
        p.returnSatisfaction = satisfaction;
        p.returnWait = stay.waitMinutes;
        p.settled = true;
        p.quiet = false;
    }

    public int CollectPostcardGrant()
    {
        var p = Postcard;
        if (!p.settled || p.collected) return 0;
        p.collected = true;
        p.grantDay = Clock.CurrentDay;
        p.cashBeforeGrant = Cash;
        RecordCashCredit(p.Grant);
        return p.Grant;
    }
}
