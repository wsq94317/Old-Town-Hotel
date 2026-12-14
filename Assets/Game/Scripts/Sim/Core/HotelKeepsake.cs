// Each wing contains several examples of all five old fittings. Only one
// example per type goes on display. A cancelled order cannot farm another.
public enum HotelKeepsake
{
    Register, Ewer, BrassKey, AlarmClock, RoseGlass
}

public sealed partial class HotelSim
{
    public const int CollectionSize = 5;
    public static HotelKeepsake KeepsakeFor(int number)
    {
        int index = number % 100 - 1 + (number / 100 - 2) * 2;
        return (HotelKeepsake)((index % CollectionSize + CollectionSize) % CollectionSize);
    }

    public bool HasKeepsake(HotelKeepsake item) =>
        FoundIn(item) > 0;

    public int FoundIn(HotelKeepsake item)
    {
        foreach (var number in Journey.State.keepsakeRooms)
            if (number > 0 && KeepsakeFor(number) == item) return number;
        return 0;
    }

    public int DisplayCount
    {
        get
        {
            int total = 0;
            for (int i = 0; i < CollectionSize; i++)
                if (HasKeepsake((HotelKeepsake)i)) total++;
            return total;
        }
    }

    public const int BaseMatchTip = 12;
    public static int StreakBonus(int streak) => streak >= 2 ? 24 : streak == 1 ? 8 : 0;
    public int MatchingTip(int streak) => BaseMatchTip + StreakBonus(streak) + DisplayCount;

    public bool CanRecoverKeepsake(int number) =>
        Rooms.Contains(number) && Rooms.At(number).state == RoomSimState.Ruined &&
        Clearing.IsClearing(number) && !Renovations.IsRenovating(number) && !HasActiveStay(number) &&
        !HasKeepsake(KeepsakeFor(number)) && Journey.State.lastSearchDay != Clock.CurrentDay;

    // A bonus trip uses the standard clearing pipeline, including its normal
    // dirty-room handoff. It cannot grant a second opening, even on the last trip.
    public bool TryRecoverKeepsake(int number, HotelKeepsake found, out bool cleared)
    {
        cleared = false;
        if (!CanRecoverKeepsake(number) || found != KeepsakeFor(number)) return false;
        int before = Clearing.WorkDoneOn(number);
        cleared = ApplyJunkClearingVisit(number, JunkClearingModel.WorkUnitsPerVisit);
        if (!cleared && Clearing.WorkDoneOn(number) <= before) return false;
        Journey.State.keepsakeRooms.Add(number);
        Journey.State.lastSearchDay = Clock.CurrentDay;
        return true;
    }
}
