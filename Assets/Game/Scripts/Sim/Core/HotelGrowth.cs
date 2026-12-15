// Zero is intentional. Slots created before the inn campaign keep the original
// economics, geometry and chapter thresholds, regardless of their day or progress.
public enum HotelScale { Classic, LaneInn, Townhouse, Courtyard, Grand }

public static class HotelGrowth
{
    public const int FirstOpen = 6;
    public const int StartingLoan = 18000;
    public const int MorningDepartures = 1;
    public const float InheritedCare = .30f;

    public static bool IsCampaign(HotelScale size) => size >= HotelScale.LaneInn && size <= HotelScale.Grand;
    public static bool IsCompact(HotelScale size) => IsCampaign(size) && size != HotelScale.Grand;
    public static int GuestFloors(HotelScale size) => size == HotelScale.LaneInn ? 1 : 2;
    public static int RoomsPerFloor(HotelScale size) => size switch
    {
        HotelScale.LaneInn or HotelScale.Townhouse => 10,
        HotelScale.Courtyard => 20,
        _ => 50
    };

    public static int Floors(HotelScale size) => size switch
    {
        HotelScale.LaneInn => 2,
        HotelScale.Townhouse => 3,
        HotelScale.Courtyard => 5,
        _ => 7
    };

    public static int RoomCount(HotelScale size) => GuestFloors(size) * RoomsPerFloor(size);
    public static int StartingOpen(HotelScale size) => IsCampaign(size) ? FirstOpen : 8;
    public static int FurnishedOnArrival(HotelScale size) => size switch
    {
        HotelScale.Townhouse => 2,
        HotelScale.Courtyard => 4,
        HotelScale.Grand => 8,
        _ => 0
    };

    // The gift on a new floor starts at 301. Later wings extend both storeys,
    // with the first two or four new rooms on each floor ready on handover.
    public static int[] ArrivalKeys(HotelScale size)
    {
        int total = FurnishedOnArrival(size);
        var keys = new int[total];
        if (total == 0) return keys;
        int perFloor = size == HotelScale.Townhouse ? total : total / 2;
        int start = size == HotelScale.Townhouse ? 301 : 201 + RoomsPerFloor(size - 1);
        for (int i = 0; i < total; i++)
            keys[i] = start + 100 * (i / perFloor) + i % perFloor;
        return keys;
    }

    public static int RoomNumber(HotelScale size, int index)
    {
        if (index < 0 || index >= RoomCount(size)) return 0;
        int width = RoomsPerFloor(size);
        return (2 + index / width) * 100 + 1 + index % width;
    }

    public static bool Contains(HotelScale size, int number)
    {
        int floor = number / 100, n = number % 100;
        return floor >= 2 && floor < 2 + GuestFloors(size) && n >= 1 && n <= RoomsPerFloor(size);
    }

    public static HotelScale FromSave(SimState state)
    {
        // Never squeeze an unknown or inconsistent layout into a smaller ledger.
        if (state == null || !IsCampaign(state.hotelScale)) return HotelScale.Classic;
        var size = state.hotelScale;
        if (state.roomStates == null || state.roomStates.Count != RoomCount(size)) return HotelScale.Classic;
        var seen = new System.Collections.Generic.HashSet<int>();
        foreach (var item in state.roomStates)
            if (item == null || !Contains(size, item.room) || !seen.Add(item.room))
                return HotelScale.Classic;
        return size;
    }
}

public sealed partial class HotelSim
{
    public HotelScale Scale { get; private set; }
    public HotelScale NextHotel => HotelGrowth.IsCompact(Scale) ? Scale + 1 : Scale;

    // Expansion is a new scene and a new ledger. Prepare an independent checkpoint
    // first, so cancellation or a failed disk write cannot spend the deed or add stock.
    public bool TryPrepareExpansion(HotelScale destination, out SimState expanded)
    {
        expanded = null;
        if (!CanExpandHotel || NextHotel != destination || Rooms.Count != HotelGrowth.RoomCount(Scale))
            return false;
        for (int i = 0; i < Rooms.Count; i++)
            if (!Rooms.Contains(HotelGrowth.RoomNumber(Scale, i))) return false;

        var snapshot = new SimState();
        CaptureTo(snapshot);
        var furniture = new FurnitureLedger();
        furniture.RestoreIdSeed(snapshot.nextFurnitureId);
        var keys = HotelGrowth.ArrivalKeys(destination);
        for (int i = 0; i < HotelGrowth.RoomCount(destination); i++)
        {
            int number = HotelGrowth.RoomNumber(destination, i);
            if (Rooms.Contains(number)) continue;
            bool equipped = System.Array.IndexOf(keys, number) >= 0;
            snapshot.roomStates.Add(new RoomStateEntry
            {
                room = number, state = (int)(equipped ? RoomSimState.Ready : RoomSimState.Ruined)
            });
            snapshot.roomBands.Add(new RoomBandEntry { room = number, band = (int)RoomTier.Old });
            if (equipped) furniture.FurnishDerelictRoom(number, .55f, .75f);
        }
        AppendFurniture(snapshot, furniture);
        snapshot.hotelScale = destination;
        snapshot.journey.sales = new ExpansionSales { hotel = destination };
        expanded = snapshot;
        return true;
    }
}
