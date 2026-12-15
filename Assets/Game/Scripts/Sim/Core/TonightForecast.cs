using System;
using System.Collections.Generic;

// A read-only projection of tonight's settlement. No room assignment, random
// draw, staff action, reservation mutation or review is performed by a preview.
public struct TonightForecast
{
    public int InHouse, Contract, GuestAdjustment, CurrentFees;
    public int PostedRooms, PostedMisc, SupperOnOpenStays;
    public int Ready, Remaining, CanServe, ShortOfRooms, TooLate, WalkIns, RelyOnTurnover;
    public int PossibleRates, PossibleFees, PossibleSupper, ViaNight, NextCloseNet;
    public int SpecialRoom, SpecialPrice;
    public int ArrivalAdjustment, ArrivalFeeChange, EstimatedBills;
    public int WalkInChange;
    public RoomNightBill NextBill;
    public bool Closed;

    public int CurrentSales => PostedRooms + Contract + GuestAdjustment + PostedMisc + SupperOnOpenStays;
    public int AdditionalSales => PossibleRates + ArrivalAdjustment + WalkInChange + PossibleSupper;
    // Capacity comparisons use locked prices and their original commissions.
    // The profit forecast also accounts for guest satisfaction and revised fees.
    public int ContractNet => PossibleRates + PossibleSupper - PossibleFees;
    public int AdditionalNet => ContractNet + ArrivalAdjustment - ArrivalFeeChange + WalkInChange;
    public int ProjectedSales => CurrentSales + AdditionalSales;
    public int TotalFees => CurrentFees + PossibleFees + ArrivalFeeChange;
}

public readonly struct RestorationOutlook
{
    public readonly TonightForecast before, staff, workshop;
    public readonly int staffReady, workshopDue;
    public bool HasWorkshop => workshopDue > 0;
    public int ExtraCheckIns => workshop.CanServe - staff.CanServe;
    public int ExtraTonight => workshop.AdditionalNet - staff.AdditionalNet;
    public int ExtraNextClose => workshop.NextCloseNet - staff.NextCloseNet;

    internal RestorationOutlook(TonightForecast before, TonightForecast staff, TonightForecast workshop,
                                int ready, int due)
    {
        this.before = before;
        this.staff = staff;
        this.workshop = workshop;
        staffReady = ready;
        workshopDue = due;
    }
}

public sealed partial class HotelSim
{
    private struct ForecastInventory
    {
        public int old, basic, better;
        public int Count => old + basic + better;

        public void Add(RoomTier tier)
        {
            if (tier == RoomTier.Old) ++old;
            else if (tier == RoomTier.Basic) ++basic;
            else ++better;
        }

        // The reservation price is locked even if we have to move a guest.
        // For a walk-in we quote the cheapest remaining tier, without rolling
        // the guest segment early or promising a higher rate than we can sell.
        public RoomTier Take(RoomTier wanted)
        {
            if (wanted == RoomTier.Old && old > 0) { --old; return RoomTier.Old; }
            if (wanted == RoomTier.Better && better > 0) { --better; return RoomTier.Better; }
            if (basic > 0) { --basic; return RoomTier.Basic; }
            if (better > 0) { --better; return RoomTier.Better; }
            --old;
            return RoomTier.Old;
        }
    }

    // Use the real room matcher when the fittings and keys are known.
    // Workshop trials with rooms yet to be built fall back to tier counts.
    private int ForecastKey(List<int> keys, List<RoomCandidate> options, RoomTier tier,
        Reservation booking, bool useCard, bool allKnown)
    {
        if (keys.Count == 0) return 0;
        if (useCard && keys.Remove(Special.room)) return Special.room;
        int chosen = 0, windowIndex = -1;
        bool exact = false;
        options.Clear();
        foreach (int n in keys)
        {
            var band = Rooms.At(n).tier;
            if (band != tier && (!allKnown || booking == null)) continue;
            if (booking == null) { chosen = n; break; }
            if (n == Special.room) windowIndex = options.Count;
            if (band == booking.tier) exact = true;
            options.Add(new RoomCandidate(n,band,Furniture.DeliveredQuality(n),
                Furniture.SegmentAppeal(n,booking.segment),false,true,
                booking.segment == GuestSegment.Budget && booking.tier == RoomTier.Old && FirstSalePriority(n)));
        }
        if (booking != null)
            MatchKey(booking.tier, booking.segment, options, windowIndex, exact, out chosen);
        if (chosen != 0) keys.Remove(chosen);
        return chosen;
    }

    // In mirror mode the scene controls departure, cleaning and inspection.
    // A default preview must use the same queue as the on-screen handover.
    public Func<HotelSim,IReadOnlyList<RoomOpening>> LiveRoomOpenings { get; set; }
    public TonightForecast PreviewTonight(IReadOnlyList<RoomOpening> serviceQueue = null) =>
        ForecastForDesk(serviceQueue, null);

    // The same desk queue and rates, with the proposed workshop order added.
    // This includes no labour expense and never counts a future room as ready.
    public TonightForecast PreviewWorkshop(int count, IReadOnlyList<RoomOpening> serviceQueue = null)
    {
        int due = WorkshopDue(ReclaimPlanKind.PatchUp, count);
        if (!OpensToday(due) || ReclaimableRooms(count).Count < count) return PreviewTonight(serviceQueue);
        return ForecastForDesk(serviceQueue, null, trialDue: due, trialCount: count);
    }

    // Hold tickets and staffing fixed and compare three ways to deal with
    // the selected rooms. A free order competes with existing checkout jobs.
    // Contractors deliver the entire batch, including inspection.
    public bool TryCompareRestoration(IReadOnlyList<int> numbers, out RestorationOutlook outlook)
    {
        outlook = default;
        if (_payrollDay > 0 || numbers == null || numbers.Count == 0 || numbers.Count > Rooms.Count) return false;
        var selected = new HashSet<int>();
        foreach (int n in numbers)
            if (!CanReclaimRoom(n) || HasActiveStay(n) || !selected.Add(n)) return false;

        var rates = new ShiftRates(Staff, Clock.CurrentMinute, Pipeline.SupplyFactor);
        int night = NightDeskModel.CapacityFor(Math.Min(ServiceCapacityModel.MaxDeskPosts,
            Shifts.NightCountOnDuty(Staff, StaffRole.Reception)));
        var baseline = ShiftTurnovers.ForRoster(this, rates, ClearRuinsFirst, out _, out _, out _);
        var trial = ShiftTurnovers.ForRoster(this, rates, ClearRuinsFirst, out _, out _, out _, selected);
        int ready = 0;
        for (int i = 0; i < trial.Count; ++i)
            if (selected.Contains(trial[i].room) && trial[i].Today) ++ready;

        int due = WorkshopDue(ReclaimPlanKind.PatchUp, selected.Count);
        var before = ForecastForDesk(baseline, rates.desk, night);
        var crew = ForecastForDesk(trial, rates.desk, night, plannedClearing: selected);
        var express = OpensToday(due)
            ? ForecastForDesk(baseline, rates.desk, night, due, selected.Count) : before;
        outlook = new RestorationOutlook(before, crew, express, ready, due);
        return true;
    }

    private TonightForecast ForecastForDesk(IReadOnlyList<RoomOpening> serviceQueue, float? deskRate, int nightSlots = 0,
        int trialDue = 0, int trialCount = 0, HashSet<int> plannedClearing = null)
    {
        var result = new TonightForecast {
            PostedRooms = RoomIncomeToday, PostedMisc = MiscIncomeToday, CurrentFees = CommissionToday,
            Closed = _payrollDay > 0
        };
        // A multi-night stay still occupies a room after checkout. At this
        // point tonight's bill is posted and its next bill belongs to tomorrow.
        if (result.Closed) return result;
        int now = Clock.CurrentMinute;
        int day = Clock.CurrentDay;
        bool beforeSupper = now < SupperMinute && Evening.supperDay != day;
        foreach (var entry in _stays)
        {
            if (!Rooms.Contains(entry.Key)) continue;
            var bill = PriceNight(entry.Value, entry.Key, false);
            result.InHouse++;
            result.Contract += bill.locked;
            result.GuestAdjustment += bill.Adjustment;
            result.CurrentFees += bill.commission;
        }
        if (beforeSupper) result.SupperOnOpenStays = result.InHouse * SupperPerRoom;

        var stock = new ForecastInventory();
        bool pending = _overbookings.Count + _deskQueue.Count + _pendingArrivals.Count > 0;
        var keys = pending ? new List<int>(Rooms.Count) : null;
        bool posted = SpecialStillValid() && _overbookings.Count == 0;
        bool onSale = posted && GuestRoomReady(Rooms.At(Special.room));
        for (int i = 0; i < Rooms.Count; ++i)
        {
            RoomRecord room = Rooms.Peek(i);
            if (!GuestRoomReady(room)) continue;
            stock.Add(room.tier);
            keys?.Add(room.number);
        }
        result.Ready = stock.Count;
        if (!pending) return result;
        var options = new List<RoomCandidate>(stock.Count);
        var openings = serviceQueue ?? LiveRoomOpenings?.Invoke(this) ?? ShiftTurnovers.Estimate(this);
        WalkInPreview street = null;
        float walkInChange = 0;
        int nextRoom = 0;
        double considered = -1;
        void AddFinishedJobs(double by)
        {
            // Workshop staff clean and inspect their rooms. Their keys come
            // back even after 16:00 and without any hotel housekeepers.
            if (by > considered)
            {
                if (OpensToday(trialDue) && trialDue > considered && trialDue <= by)
                    stock.old += trialCount;
                for (int i = 0; i < Renovations.Active.Count; i++)
                {
                    var work = Renovations.Active[i];
                    if (!OpensToday(work.workshopDue) || work.workshopDue <= considered || work.workshopDue > by)
                        continue;
                    foreach (int n in work.roomNumbers)
                        if (Rooms.Contains(n) && Rooms.At(n).state == RoomSimState.Ruined && !HasActiveStay(n))
                            stock.Add(Rooms.At(n).tier);
                }
                considered = by;
            }
            while (openings != null && nextRoom < openings.Count)
            {
                var job = openings[nextRoom];
                if (!job.Today || job.last > by) break;
                ++nextRoom;
                if (!Rooms.Contains(job.room) || HasActiveStay(job.room) || Renovations.IsRenovating(job.room)) continue;
                var room = Rooms.At(job.room);
                bool departure = job.afterDeparture && room.state == RoomSimState.Occupied;
                if (!departure && room.state != RoomSimState.Dirty && room.state != RoomSimState.Cleaning &&
                    room.state != RoomSimState.AwaitingInspection && !Clearing.IsClearing(job.room)
                    && plannedClearing?.Contains(job.room) != true) continue;
                if (Furniture.InRoom(job.room).Count > 0 && !Furniture.RequiredFurnitureWorking(job.room)) continue;
                stock.Add(room.tier);
                keys.Add(room.number);
                street?.Add(room.number);
                if (posted && job.room == Special.room) onSale = true;
            }
        }

        // Assume today's roster covers the shift. In the last hour use the
        // actual desk, as there is little time left for an absent clerk.
        float speed = deskRate ?? (Clock.MinutesRemainingToday <= 60 ? CurrentCheckInsPerHour
            : ServiceCapacityModel.ScheduledCheckInsPerHour(Staff));
        double service = speed > 0f ? 60d / speed : double.PositiveInfinity;
        double free = speed > 0f ? now - _deskCredit * service : now;
        int slot = _arrivalsReleasedToday;
        foreach (var incident in _overbookings) Consider(incident.reservationId, 0, true, incident.joinedMinute);
        foreach (var guest in _deskQueue) Consider(guest.ticket, 0, false, guest.joinedMinute);
        foreach (var ticket in _pendingArrivals) Consider(ticket, ++slot, false);
        result.WalkInChange=SimMath.RoundToInt(walkInChange);
        return result;

        void Consider(int ticket, int scheduledSlot, bool rescue, int joined=0)
        {
            if (!IsDueArrival(ticket)) return;
            ++result.Remaining;
            if (now >= SimClock.DayEndMinute) { ++result.TooLate; return; }

            bool atNight = false;
            double finish = now;
            if (!rescue)
            {
                if (scheduledSlot > 0)
                {
                    joined=ReleaseMinuteFor(scheduledSlot);
                    free = Math.Max(free, joined - 1);
                }
                free += service;
                finish = Math.Ceiling(free - 1e-6);
                if (finish > SimClock.DayEndMinute)
                {
                    // Staff trials can include the night shift. It handles only
                    // queued tickets, with no supper or evening offer.
                    if (nightSlots <= 0) { ++result.TooLate; return; }
                    --nightSlots;
                    atNight = true;
                    finish = SimClock.DayEndMinute;
                }
            }
            AddFinishedJobs(finish);
            if (stock.Count == 0) { ++result.ShortOfRooms; return; }
            var reservation = ticket > 0 ? Bookings.Find(ticket) : null;
            bool useCard = ticket == 0 && onSale && finish < SimClock.DayEndMinute;
            int key = 0;
            bool matched = reservation != null && keys.Count == stock.Count;
            if (matched)
                key = ForecastKey(keys, options, reservation.tier, reservation, false, true);
            RoomTier tier = stock.Take(key != 0 ? Rooms.At(key).tier :
                useCard ? Special.tier : reservation?.tier ?? RoomTier.Old);
            int rate = reservation?.lockedPrice ?? (useCard ? Special.price : Pricing.PriceFor(day, tier));
            if (useCard)
            {
                result.SpecialRoom = Special.room;
                result.SpecialPrice = rate;
            }
            // A reservation can take the advertised room before the walk-in.
            // Don't sell that room twice in the estimate.
            if (onSale && (matched ? key == Special.room : tier == Special.tier)) onSale = false;
            ++result.CanServe;
            if (result.CanServe > result.Ready) ++result.RelyOnTurnover;
            if (ticket == 0) ++result.WalkIns;
            int fee = ChannelFee(rate, reservation?.channelId ?? BookingChannels.DirectId);
            int wait=joined>0 ? Math.Max(0,(int)finish-joined) : 0;
            if (!atNight && ticket==0 && !deskRate.HasValue && keys.Count>0)
            {
                street ??= new WalkInPreview(this,keys);
                walkInChange += street.Sell(wait,useCard ? Special.room : 0,rate)-rate;
            }
            if (!matched) key = ForecastKey(keys, options, tier, reservation, useCard, false);
            if (!atNight && !rescue && reservation!=null && key>0 && Furniture.RequiredFurnitureWorking(key))
            {
                var stay = ArrivalStay(key,reservation,reservation.segment,Pricing.PriceRatioFor(day),wait);
                var bill = PriceNight(stay,key,false,0);
                if (result.Remaining==1) result.NextBill = bill;
                result.EstimatedBills++;
                result.ArrivalAdjustment += bill.Adjustment;
                result.ArrivalFeeChange += bill.commission-fee;
            }
            if (atNight)
            {
                ++result.ViaNight;
                result.NextCloseNet += rate - fee;
            }
            else
            {
                result.PossibleRates += rate;
                result.PossibleFees += fee;
            }
            if (beforeSupper && finish <= SupperMinute) result.PossibleSupper += SupperPerRoom;
        }
    }
}
