using System;

// The business can grow by reopening many rooms or by renovating a smaller inn.
// The closing inspection records an entitlement, claiming it never mints cash.
public sealed partial class HotelSim
{
    private static readonly int[] WingSizes = { 12, 24, 48, 80 };
    private static readonly int[] WorkshopSizes = { 4, 12, 24, 40 };

    public int ServiceableRooms
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Rooms.Count; ++i)
            {
                var room = Rooms.Peek(i);
                if (room.state != RoomSimState.Ruined && room.state != RoomSimState.Blocked
                    && !Renovations.IsRenovating(room.number)) count++;
            }
            return count;
        }
    }

    public bool NeedsRecovery
    {
        get
        {
            if (Rooms.Count < 8) return false;
            return Rooms.OpenRoomCount - Rooms.BlockedCount <= 4
                || (Rooms.BlockedCount >= 5 && Cash + Safebox.Balance < 700 && Renovations.Active.Count == 0);
        }
    }

    public int NextWingSize => WingSizes[Math.Min(Safebox.Level, WingSizes.Length) - 1];
    public int NextWorkshopSize => WorkshopSizes[Math.Min(Safebox.Level, WorkshopSizes.Length) - 1];
    public bool AllChaptersDone => Safebox.Level == SafeboxLevels.MaxLevel;
    public bool CanClaimChapter => !AllChaptersDone && Journey.State.earnedSafeLevel > Safebox.Level;
    public int NextSafeCapacity => SafeboxLevels.CapacityFor(Safebox.Level + 1);

    private void InspectHotelChapter()
    {
        if (Journey.Stage < 5 || AllChaptersDone) return;
        int serviceable = ServiceableRooms;
        int upgraded = ServiceableRenovations;
        // A single excellent night can qualify several previous milestones.
        int earned = Safebox.Level;
        while (earned < SafeboxLevels.MaxLevel &&
            (serviceable >= WingSizes[earned - 1] || upgraded >= WorkshopSizes[earned - 1])) earned++;
        Journey.State.earnedSafeLevel = Math.Max(earned, Journey.State.earnedSafeLevel);
    }

    public int ServiceableRenovations
    {
        get
        {
            int count = 0;
            foreach (int number in Journey.State.renovated)
            {
                if (!Rooms.Contains(number)) continue;
                var state = Rooms.At(number).state;
                if (state != RoomSimState.Blocked && state != RoomSimState.Ruined && !Renovations.IsRenovating(number)) count++;
            }
            return count;
        }
    }

    public bool ClaimChapterUpgrade(int expectedLevel)
    {
        return expectedLevel == Safebox.Level && CanClaimChapter && Safebox.Upgrade();
    }

    public bool RecoveryCreditLocked => Journey.State.recoveryPrincipal > 0;
    public void OffsetRecoveryPrincipal(int paid)
    {
        if (paid > 0 && RecoveryCreditLocked) Journey.State.recoveryPrincipal = Math.Max(0, Journey.State.recoveryPrincipal - paid);
    }
}
