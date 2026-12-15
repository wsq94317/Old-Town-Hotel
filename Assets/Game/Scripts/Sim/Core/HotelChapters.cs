using System;
using System.Collections.Generic;

// The verdict belongs to the night, even if the player has since repaired rooms,
// spent materials, or claimed several safe levels.
[Serializable]
public sealed class ChapterInspection
{
    public int day, chapter;
    public int openBefore, refitBefore, openAfter, refitAfter;
    public int blockedRoom, lostCount, recheckRoom;
    public int qualifiedLevel;
    public bool rechecked, closed;
    public bool Passed => qualifiedLevel > chapter;
    public bool MissedOvernight => lostCount > 0 && !Passed;
    public ChapterInspection Copy() => (ChapterInspection)MemberwiseClone();
}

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

    public static int ChapterCount => WingSizes.Length;
    public static int WingTarget(int chapter) => WingSizes[SimMath.Clamp(chapter, 1, ChapterCount) - 1];
    public static int WorkshopTarget(int chapter) => WorkshopSizes[SimMath.Clamp(chapter, 1, ChapterCount) - 1];
    private static readonly int[] InnRooms = { 8, 15, 30, 72 };
    private static readonly int[] InnRefits = { 2, 6, 14, 36 };
    public int OperatingTarget(int chapter) => HotelGrowth.IsCampaign(Scale)
        ? InnRooms[SimMath.Clamp(chapter, 1, ChapterCount) - 1] : WingTarget(chapter);
    public int RefitTarget(int chapter) => HotelGrowth.IsCampaign(Scale)
        ? InnRefits[SimMath.Clamp(chapter, 1, ChapterCount) - 1] : WorkshopTarget(chapter);
    public int NextWingSize => OperatingTarget(Safebox.Level);
    public int NextWorkshopSize => RefitTarget(Safebox.Level);
    public bool MeetsCurrentTargets => !AllChaptersDone && !ExpansionSafeClaimed
        && (ServiceableRooms >= NextWingSize || ServiceableRenovations >= NextWorkshopSize);
    public bool AllChaptersDone => Safebox.Level == SafeboxLevels.MaxLevel;
    public bool CanClaimChapter => !AllChaptersDone && Journey.State.earnedSafeLevel > Safebox.Level;
    public int NextSafeCapacity => SafeboxLevels.CapacityFor(Safebox.Level + 1);

    public ChapterInspection Inspection => Journey.State.inspection;
    public const int RecheckMaterials = 2;

    private List<int> CaptureInspectionRooms()
    {
        var check = Journey.State.inspection = new ChapterInspection();
        if (AllChaptersDone || CanClaimChapter || ExpansionSafeClaimed || Journey.Stage < 4) return null;
        check.day = Clock.CurrentDay;
        check.chapter = Safebox.Level;
        check.openBefore = ServiceableRooms;
        check.refitBefore = ServiceableRenovations;
        if (check.openBefore < NextWingSize && check.refitBefore < NextWorkshopSize) return null;
        var rooms = new List<int>(check.openBefore);
        for (int i = 0; i < Rooms.Count; i++)
        {
            var r = Rooms.Peek(i);
            if (r.state != RoomSimState.Ruined && r.state != RoomSimState.Blocked &&
                !Renovations.IsRenovating(r.number)) rooms.Add(r.number);
        }
        return rooms;
    }

    private void InspectHotelChapter(List<int> rooms)
    {
        if (Journey.Stage < 5 || AllChaptersDone || ExpansionSafeClaimed) return;
        RecordChapterAward();
        var check = Inspection;
        if (check.chapter == 0) return; // Already has a banked award.
        check.openAfter = ServiceableRooms;
        check.refitAfter = ServiceableRenovations;
        check.qualifiedLevel = Journey.State.earnedSafeLevel;
        if (check.Passed || rooms == null) return;

        foreach (int n in rooms)
        {
            if (Rooms.At(n).state != RoomSimState.Blocked) continue;
            check.lostCount++;
            if (check.blockedRoom == 0) check.blockedRoom = n;
            if (!CanRestoreThreshold(n)) continue;
            if (check.recheckRoom == 0 || HasOpeningWarranty(n)) check.recheckRoom = n;
        }
    }

    private bool CanRestoreThreshold(int room)
    {
        if (!Rooms.Contains(room) || Rooms.At(room).state != RoomSimState.Blocked ||
            HasActiveStay(room) || Renovations.IsRenovating(room)) return false;
        if (ServiceableRooms + 1 < NextWingSize &&
            (!Journey.State.renovated.Contains(room) || ServiceableRenovations + 1 < NextWorkshopSize)) return false;
        bool bed = false, bath = false;
        foreach (var item in Furniture.InRoom(room))
        {
            if (item.wrecked || item.IsUnderRepair) return false;
            var slot = FurnitureCatalog.Get(item.kindId).slot;
            if (slot == FurnitureSlot.Bed) bed = true;
            if (slot == FurnitureSlot.Bathroom) bath = true;
        }
        return bed && bath && !Furniture.RequiredFurnitureWorking(room);
    }

    public bool CanRecheck => Inspection.MissedOvernight && !Inspection.closed && Inspection.recheckRoom > 0
        && Inspection.chapter == Safebox.Level && Inspection.day + 1 == Clock.CurrentDay
        && Journey.Stage >= 5 && !CanClaimChapter && !ExpansionSafeClaimed && !MeetsCurrentTargets && CanRestoreThreshold(Inspection.recheckRoom);

    // A last-chance service can only use the quoted stock or the first-room warranty,
    // never cash. It does not reset age or count as a new renovation or a second close.
    public bool TryRecheck(ChapterInspection quote, bool warranty)
    {
        if (!ReferenceEquals(Inspection, quote) || !CanRecheck) return false;
        int n = quote.recheckRoom;
        if (warranty != HasOpeningWarranty(n)) return false;
        if (warranty)
        {
            if (!UseOpeningWarranty(n)) return false;
        }
        else
        {
            if (!Materials.TryConsume(RecheckMaterials)) return false;
            Furniture.ReviveRoomHealth(n);
            Rooms.RemoveFlags(n, RoomFlags.Problem);
            Rooms.SetState(n, RoomSimState.Dirty);
        }

        RecordChapterAward();
        quote.qualifiedLevel = Journey.State.earnedSafeLevel;
        quote.rechecked = true;
        return true;
    }

    private void RecordChapterAward()
    {
        int serviceable = ServiceableRooms;
        int upgraded = ServiceableRenovations;
        // A single excellent night can qualify several previous milestones.
        int earned = Safebox.Level;
        int cap = HotelGrowth.IsCompact(Scale) ? (int)Scale + 1 : SafeboxLevels.MaxLevel;
        while (earned < cap && (serviceable >= OperatingTarget(earned) || upgraded >= RefitTarget(earned)))
            earned++;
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
