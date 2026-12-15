// A swap replaces one faulty item at its current anchor. Keep the furnishing
// id stable so custom floor plans and the player's chosen visual survive.
public readonly struct FaultExchange
{
    public readonly int room, id, kind, price, credit, repairCredit;
    public readonly bool reopens;
    public int Due => price - credit - repairCredit;

    internal FaultExchange(FurnitureInstance item, FurnitureKind type, bool reopens)
    {
        this.reopens = reopens;
        room = item.roomNumber;
        id = item.instanceId;
        kind = item.kindId;
        price = type.cashCost;
        credit = item.wrecked ? 0 : FurnitureWearModel.SalvageValue(price, item.newness);
        repairCredit = type.IsRequired ? SimMath.Clamp(item.repairCredit,0,
            System.Math.Min(type.repairCost,price - credit)) : 0;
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
        offer = new FaultExchange(item, kind, Furniture.RequiredFurnitureAfterSwap(number,id));
        return true;
    }

    public bool TryExchangeFault(FaultExchange offer)
    {
        if (!QuoteFaultExchange(offer.room, offer.id, out var current)
            || !current.Equals(offer)
            || !Furniture.TryGet(offer.id, out var item) || !TrySpendCash(current.Due)) return false;

        InstallExchange(current, item);
        return true;
    }

    private void InstallExchange(FaultExchange offer, FurnitureInstance item)
    {
        item.newness = item.health = 1f;
        item.faultLineIndex = -1;
        item.taped = item.wrecked = item.patchedUp = false;
        item.repairCredit = 0;
        ref RoomRecord room = ref Rooms.At(offer.room);
        room.wear = SimMath.Clamp01(1f - Furniture.AverageHealth(offer.room));
        if (Furniture.RequiredFurnitureWorking(offer.room))
        {
            Rooms.RemoveFlags(offer.room, RoomFlags.Problem);
            Rooms.SetState(offer.room, RoomSimState.Dirty);
        }
    }
}
