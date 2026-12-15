using System;
using System.Collections.Generic;

public enum SpecialStatus { None, OnBoard, Turnover, Sold, Unavailable, Closed, NoWalkIns }

[Serializable]
public struct WindowSpecial
{
    public int day, room, listed, price;
    public RoomTier tier;
    public bool sold;
}

public sealed partial class HotelSim
{
    // A restored economy room only needs its first customer. Repeated cuts on
    // the lowest rate displace full-price sales without funding better service.
    public static int SpecialDiscount(RoomTier tier) =>
        tier == RoomTier.Better ? 15 : tier == RoomTier.Basic ? 8 : 0;
    public WindowSpecial Special { get; private set; }

    public int RemainingWalkIns
    {
        get
        {
            int left = 0;
            foreach (var entry in _deskQueue) if (entry.ticket == 0) ++left;
            foreach (int ticket in _pendingArrivals) if (ticket == 0) ++left;
            return left;
        }
    }

    public int NextWalkInMinute()
    {
        foreach (var entry in _deskQueue) if (entry.ticket == 0) return Clock.CurrentMinute;
        int slot = _arrivalsReleasedToday;
        foreach (var ticket in _pendingArrivals)
        {
            ++slot;
            if (ticket == 0) return ReleaseMinuteFor(slot);
        }
        return -1;
    }

    // A window card advertises one real room at a posted rate. It never
    // reserves space, moves an existing guest, or creates an extra queue entry.
    private bool CanAdvertise(int number)
    {
        if (!Rooms.Contains(number) || HasActiveStay(number)
            || Renovations.IsRenovating(number) || Clearing.IsClearing(number)) return false;
        var room = Rooms.At(number);
        if (room.state != RoomSimState.Ready && room.state != RoomSimState.Dirty &&
            room.state != RoomSimState.Cleaning && room.state != RoomSimState.AwaitingInspection) return false;
        if (room.tier == RoomTier.Old && ReceiptsFor(number)?.nights != 0) return false;
        return Furniture.RequiredFurnitureWorking(number)
            && RenovationPreview.MeetsQuality(DeliveredQualityOf(number),room.tier);
    }

    private static int SpecialPrice(int listed, RoomTier tier) =>
        Math.Max(1, SimMath.RoundToInt(listed * ((100 - SpecialDiscount(tier)) / 100f)));

    private bool OpenForSpecial => _payrollDay == 0 && Clock.CurrentMinute < SimClock.DayEndMinute;
    private bool SpecialSold => Special.day == Clock.CurrentDay && Special.sold;

    public bool QuoteSpecial(int number, out WindowSpecial card)
    {
        card = default;
        if (!OpenForSpecial || SpecialSold || RemainingWalkIns == 0 || !CanAdvertise(number)) return false;
        var tier = Rooms.At(number).tier;
        int price = Pricing.PriceFor(Clock.CurrentDay, tier);
        if (price <= 1) return false;
        card = new WindowSpecial { day = Clock.CurrentDay, room = number,
            tier = tier, listed = price, price = SpecialPrice(price, tier) };
        return true;
    }

    public void ReadSpecials(List<WindowSpecial> cards)
    {
        cards.Clear();
        if (!OpenForSpecial || SpecialSold || RemainingWalkIns == 0) return;
        for (int i = 0; i < Rooms.Count; ++i)
            if (QuoteSpecial(Rooms.Peek(i).number, out var card)) cards.Add(card);
        cards.Sort((a,b) => {
            if (a.price != b.price) return b.price.CompareTo(a.price);
            bool readyA = Rooms.At(a.room).state == RoomSimState.Ready;
            bool readyB = Rooms.At(b.room).state == RoomSimState.Ready;
            if (readyA != readyB) return readyA ? -1 : 1;
            return a.room.CompareTo(b.room);
        });
    }

    public bool TryPostSpecial(WindowSpecial card)
    {
        if (!QuoteSpecial(card.room, out var current) || !current.Equals(card) || current.Equals(Special)) return false;
        Special = current;
        return true;
    }

    public bool WithdrawSpecial(WindowSpecial card)
    {
        if (!OpenForSpecial || SpecialSold || card.room == 0 || !Special.Equals(card)) return false;
        Special = default;
        return true;
    }

    // QuoteSpecial checks the queue. The actual clerk has already dequeued the
    // walk-in, so the final admission check must use only room and rate facts.
    private bool SpecialStillValid()
    {
        var card = Special;
        return card.day == Clock.CurrentDay && card.room > 0 && !card.sold && OpenForSpecial
            && CanAdvertise(card.room) && Rooms.At(card.room).tier == card.tier
            && Pricing.PriceFor(card.day, card.tier) == card.listed
            && SpecialPrice(card.listed, card.tier) == card.price;
    }

    public SpecialStatus ReadSpecialStatus()
    {
        var card = Special;
        if (card.room == 0) return SpecialStatus.None;
        if (card.sold) return SpecialStatus.Sold;
        if (card.day != Clock.CurrentDay || !OpenForSpecial) return SpecialStatus.Closed;
        if (RemainingWalkIns == 0) return SpecialStatus.NoWalkIns;
        if (!SpecialStillValid()) return SpecialStatus.Unavailable;
        return GuestRoomReady(Rooms.At(card.room)) ? SpecialStatus.OnBoard : SpecialStatus.Turnover;
    }

    private bool AdmitSpecial(GuestSegment segment, float ratio, int waitMinutes)
    {
        if (!SpecialStillValid() || PendingOverbookings.Count != 0) return false;
        var card = Special;
        if (!GuestRoomReady(Rooms.At(card.room))) return false;
        card.sold = true;
        Special = card;
        AdmitToReadyRoom(card.room, null, segment, ratio * card.price / card.listed, waitMinutes, card.price);
        return true;
    }

    private void RestoreSpecial(SimRuntimeCheckpoint checkpoint)
    {
        var card = checkpoint?.special ?? default;
        Special = default;
        if (card.day <= 0 || card.day > Clock.CurrentDay || card.day < Clock.CurrentDay - 1 ||
            !Rooms.Contains(card.room) || card.listed <= 1 || card.price != SpecialPrice(card.listed, card.tier)
            || card.tier < RoomTier.Old || card.tier > RoomTier.Better) return;
        Special = card;
    }
}
