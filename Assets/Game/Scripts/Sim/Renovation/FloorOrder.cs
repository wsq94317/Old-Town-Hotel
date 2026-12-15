using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

public sealed partial class HotelSim
{
    public int PendingOpenings => Clearing.Count + Renovations.RoomsUnderRenovation;

    // A dispatch order can be fulfilled across multiple shifts. Count open jobs
    // on both floors before suggesting any additional rooms for this chapter.
    public int ExpansionGap => Journey.Stage < 5 || AllChaptersDone || CanClaimChapter || ExpansionSafeClaimed || MeetsCurrentTargets
        ? 0 : Math.Max(0, NextWingSize - ServiceableRooms - PendingOpenings);

    public int AdditionalSoldNightsAtRisk(int roomCount, int days)
    {
        int risk = 0;
        if (roomCount <= 0) return 0;
        for (int d = 0; d < days; d++)
        {
            var night = OccupancyForNight(Clock.CurrentDay + d);
            int after = Math.Max(0, night.capacity - roomCount);
            risk += Math.Max(0, Math.Min(night.sold, night.capacity) - after);
        }
        return risk;
    }

    public sealed class FloorOrder
    {
        public readonly int floor, eligible, days, labor, supplies, buy, discount, total, visits;
        public readonly int operating, ready, newRefits, risk, workshopDue;
        public readonly bool blockedOnly;
        public readonly ReadOnlyCollection<int> numbers;
        public readonly ReclaimPlanKind? restoration;
        public readonly RenovationPlanKind? renovation;
        public bool Free => !restoration.HasValue && !renovation.HasValue;

        internal FloorOrder(HotelSim sim, int floor, int count, ReclaimPlanKind? restore,
            RenovationPlanKind? refit, bool faults)
        {
            this.floor = floor;
            restoration = restore;
            renovation = refit;
            blockedOnly = faults;
            var selection = new List<int>();
            for (int i = 0; i < sim.Rooms.Count; i++)
            {
                var room = sim.Rooms.Peek(i);
                int n = room.number;
                if (room.floor != floor || sim.HasActiveStay(n)) continue;
                if (refit.HasValue)
                {
                    if (faults && room.state != RoomSimState.Blocked) continue;
                    if (room.state == RoomSimState.Cleaning || !sim.CanRenovateRoom(n,refit.Value)) continue;
                }
                else if (!sim.CanReclaimRoom(n)) continue;
                selection.Add(n);
            }
            int Rank(int n)
            {
                var state = sim.Rooms.At(n).state;
                return state == RoomSimState.Blocked ? 0 : state == RoomSimState.Ready ? 2 : 1;
            }
            selection.Sort((a,b) => Rank(a) == Rank(b) ? a.CompareTo(b) : Rank(a).CompareTo(Rank(b)));
            eligible = selection.Count;
            count = Math.Max(0, Math.Min(count, eligible));
            if (count < eligible) selection.RemoveRange(count, eligible-count);
            selection.Sort();
            numbers = selection.AsReadOnly();
            if (count == 0) return;
            if (Free)
            {
                visits = count * JunkClearingModel.VisitsForOneRoom;
                return;
            }
            if (restore.HasValue)
            {
                var p = sim.RestorationTerms(restore.Value);
                days = ReclaimPricing.BlockDaysFor(p, count);
                workshopDue = sim.WorkshopDue(restore, count);
                labor = sim.QuoteReclaim(restore.Value, count);
                supplies = ReclaimPricing.MaterialCostFor(p, count);
                discount = p.cashPerRoom * count - labor;
                if (sim.Refurnishes(restore.Value)) newRefits = count;
            }
            else
            {
                var p = sim.RenovationTerms(refit.Value);
                days = RenovationPricing.BlockDaysFor(p, count);
                labor = sim.QuoteRenovation(refit.Value, count);
                supplies = RenovationPricing.MaterialCostFor(p, count);
                discount = p.cashPerRoom * count - labor;
                foreach (int n in numbers)
                {
                    var state = sim.Rooms.At(n).state;
                    if (state != RoomSimState.Blocked) operating++;
                    if (state == RoomSimState.Ready) ready++;
                    if (!sim.Journey.State.renovated.Contains(n) || state == RoomSimState.Blocked) newRefits++;
                }
                risk = sim.AdditionalSoldNightsAtRisk(operating, days);
            }
            buy = Math.Max(0, supplies - sim.Materials.Stock);
            total = labor + sim.Materials.PriceFor(buy);
        }

        public bool Matches(HotelSim sim)
        {
            var now = new FloorOrder(sim,floor,numbers.Count,restoration,renovation,blockedOnly);
            if (numbers.Count == 0 || now.numbers.Count != numbers.Count || now.total != total
                || now.days != days || OpensToday(workshopDue) != OpensToday(now.workshopDue)
                || (workshopDue == 0) != (now.workshopDue == 0)
                || now.buy != buy || now.risk != risk || now.ready != ready
                || now.operating != operating || now.newRefits != newRefits) return false;
            for (int i = 0; i < numbers.Count; ++i)
                if (now.numbers[i] != numbers[i]) return false;
            return true;
        }
    }

    public FloorOrder PlanRestoration(int floor, int count, ReclaimPlanKind? kind = null)
        => new FloorOrder(this, floor, count, kind, null, false);
    public FloorOrder PlanRenovation(int floor, int count, RenovationPlanKind kind, bool blockedOnly = false)
        => new FloorOrder(this, floor, count, null, kind, blockedOnly);

    public bool TryPlaceFloorOrder(FloorOrder order, bool relistOnCompletion = false)
    {
        // The individual project APIs can filter a selection. Validate every
        // room and all costs together before consuming stock or starting jobs.
        if (order == null || !order.Matches(this)) return false;
        if (order.Free)
        {
            foreach (int n in order.numbers) Clearing.Begin(n);
            return true;
        }
        if (Cash < order.total) return false;
        return order.restoration.HasValue
            ? TryStartReclaim(order.restoration.Value, order.numbers, out _, relistOnCompletion, buyMissing: true)
            : TryStartRenovation(order.renovation.Value, order.numbers, out _, relistOnCompletion, buyMissing: true);
    }
}
