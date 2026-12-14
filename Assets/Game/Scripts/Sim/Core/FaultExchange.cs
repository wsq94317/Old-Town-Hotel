// A swap replaces one faulty item at its current anchor. Keep the furnishing
// id stable so custom floor plans and the player's chosen visual survive.
public readonly struct FaultExchange
{
    public readonly int room, id, kind, price, credit;
    public readonly bool reopens;
    public int Due => price - credit;

    internal FaultExchange(FurnitureInstance item, int retail, bool reopens)
    {
        this.reopens = reopens;
        room = item.roomNumber;
        id = item.instanceId;
        kind = item.kindId;
        price = retail;
        credit = item.wrecked ? 0 : FurnitureWearModel.SalvageValue(price, item.newness);
    }
}

public sealed partial class HotelSim
{
    public bool QuoteFaultExchange(int number, int id, out FaultExchange offer)
    {
        offer = default;
        if (!Rooms.Contains(number) || Rooms.At(number).state != RoomSimState.Blocked
            || Renovations.IsRenovating(number) || HasActiveStay(number)
            || !Furniture.TryGet(id, out var item) || item.roomNumber != number
            || !item.IsFaulted || item.IsUnderRepair || !FurnitureCatalog.TryGet(item.kindId, out var kind))
            return false;
        offer = new FaultExchange(item, kind.cashCost, Furniture.RequiredFurnitureAfterSwap(number,id));
        return true;
    }

    public bool TryExchangeFault(FaultExchange offer)
    {
        if (!QuoteFaultExchange(offer.room, offer.id, out var current)
            || current.kind != offer.kind || current.Due != offer.Due || current.reopens != offer.reopens
            || !Furniture.TryGet(offer.id, out var item) || !TrySpendCash(current.Due)) return false;

        item.newness = item.health = 1f;
        item.faultLineIndex = -1;
        item.taped = item.wrecked = item.patchedUp = false;
        ref RoomRecord room = ref Rooms.At(offer.room);
        room.wear = SimMath.Clamp01(1f - Furniture.AverageHealth(offer.room));
        if (Furniture.RequiredFurnitureWorking(offer.room))
        {
            Rooms.RemoveFlags(offer.room, RoomFlags.Problem);
            Rooms.SetState(offer.room, RoomSimState.Dirty);
        }
        return true;
    }
}
