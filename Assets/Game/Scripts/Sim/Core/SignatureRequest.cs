// Repeat business for rooms the owner has actually furnished. A pair of
// distinct props and a signature score are required, regardless of the preset
// name, surface, commission status or whether the guest can see a garden.
public readonly struct SignatureRequest
{
    public readonly GuestSegment segment;
    public readonly int first, second, bonus;

    private SignatureRequest(GuestSegment segment, int first, int second, int bonus)
    {
        this.segment = segment;
        this.first = first;
        this.second = second;
        this.bonus = bonus;
    }

    public static SignatureRequest For(GuestSegment segment)
    {
        switch (segment)
        {
            case GuestSegment.Budget:
                return new SignatureRequest(segment, RoomDecorCatalog.Fern, RoomDecorCatalog.BotanicalArt, 8);
            case GuestSegment.Business:
                return new SignatureRequest(segment, RoomDecorCatalog.Lamp, RoomDecorCatalog.Bookcase, 24);
            case GuestSegment.Vip:
                return new SignatureRequest(segment, RoomDecorCatalog.Mirror, RoomDecorCatalog.AbstractArt, 36);
            case GuestSegment.Party:
                return new SignatureRequest(segment, RoomDecorCatalog.Trunk, RoomDecorCatalog.Runner, 16);
            default: return default;
        }
    }

    public bool Fits(RoomDesignPlan plan)
    {
        if (bonus <= 0 || plan?.pieces == null) return false;
        bool a = false, b = false;
        foreach (var item in plan.pieces)
        {
            if (item == null) continue;
            if (item.kindId == first) a = true;
            if (item.kindId == second) b = true;
        }
        return a && b && RoomDesignLedger.Score(plan) >= HotelSim.SignatureScore;
    }
}

public sealed partial class HotelSim
{
    public bool AcceptsStyleRequests => Journey.State.firstSignatureStay > 0 && Postcard.firstDay > 0;

    // Avoid making and sorting a complete hand of keys in the home HUD.
    public bool TryStyleRequest(out SignatureRequest request)
    {
        request = default;
        if (!AcceptsStyleRequests || !CanGreet) return false;
        var reservation = Bookings.Find(CurrentTicket());
        var wish = SignatureRequest.For(reservation.segment);
        for (int i = 0; i < Rooms.Count; ++i)
        {
            var room = Rooms.Peek(i);
            if (room.tier != reservation.tier || room.state != RoomSimState.Ready
                || !wish.Fits(RoomDesigns.For(room.number)) || !GuestRoomReady(room)) continue;
            request = wish;
            return true;
        }
        return false;
    }
}
