using System;
using System.Collections.Generic;

public readonly struct RoomOpening
{
    public readonly int room, first, last;
    // Only the live checkout queue knows when a guest inherited from the
    // previous manager will leave. A normal occupied room has no such ETA.
    public readonly bool afterDeparture;
    public RoomOpening(int n, int a, int b, bool afterDeparture = false)
    {
        room = n; first = a; last = b;
        this.afterDeparture = afterDeparture;
    }
    public bool Known => first != int.MaxValue;
    public bool Today => last < SimClock.DayEndMinute;
}

// Scene play supplies the dispatcher's actual routes, queues and task progress.
// An unattended shift instead runs headless service credits until 16:00.
// Forecast just that pipeline here. Never dispatch work or run a random tick.
public static class ShiftTurnovers
{
    public static List<RoomOpening> Estimate(HotelSim sim)
    {
        if (!sim.Pipeline.ServiceEnabled) return null;
        return Estimate(sim, sim.Clock.CurrentMinute,
            ServiceCapacityModel.PlannedCleaningRate(sim.Staff, sim.Pipeline.SupplyFactor),
            ServiceCapacityModel.PlannedInspectionRate(sim.Staff));
    }

    // At delegated speed moving debris pauses the entire service pipeline.
    // Run a small copy of the queues with expected shift rates. Do not move
    // workers, roll breaks, create furniture or alter the credit balances.
    internal static IReadOnlyList<RoomOpening> ForRoster(HotelSim sim, ShiftRates rates, bool clearFirst,
        out int jobs, out int cleared, out int clearedReady, HashSet<int> proposal = null)
    {
        int now = sim.Clock.CurrentMinute;
        const int end = PhaseScheduler.CheckInPeakStart;
        var inspecting = new Queue<int>();
        var washing = new Queue<int>();
        var departures = new List<(int minute, int number)>();
        var hauling = sim.RoomsBeingCleared();
        if (proposal != null)
        {
            // Match Clearing.RoomsByProgress. Partial jobs finish first,
            // followed by all untouched rooms in room-number order.
            hauling.AddRange(proposal);
            hauling.Sort((a, b) =>
            {
                int work = sim.Clearing.WorkDoneOn(b).CompareTo(sim.Clearing.WorkDoneOn(a));
                return work != 0 ? work : a.CompareTo(b);
            });
        }
        for (int i = 0; i < sim.Rooms.Count; i++)
        {
            var r = sim.Rooms.Peek(i);
            if (r.state == RoomSimState.Cleaning) washing.Enqueue(r.number);
            else if (r.state == RoomSimState.AwaitingInspection) inspecting.Enqueue(r.number);
            else if (r.state == RoomSimState.Occupied && !sim.HasActiveStay(r.number))
            {
                int due = sim.ScheduledDepartureMinute?.Invoke(r.number) ?? 0;
                if (due > 0 && due < end) departures.Add((due, r.number));
            }
        }
        for (int i = 0; i < sim.Rooms.Count; i++)
        {
            var r = sim.Rooms.Peek(i);
            if (r.state == RoomSimState.Dirty) washing.Enqueue(r.number);
        }
        jobs = washing.Count + inspecting.Count + departures.Count + hauling.Count;
        cleared = clearedReady = 0;
        if (jobs == 0 || now >= end) return Array.Empty<RoomOpening>();

        departures.Sort();
        var openings = new List<RoomOpening>(jobs);
        double wash = sim.Pipeline.CleanProgress, check = sim.Pipeline.InspectionProgress;
        int next = 0, trips = 0, released = 0;
        double workers = 0.5;
        for (int t = now + 1; t < end; t++)
        {
            while (next < departures.Count && departures[next].minute <= t)
                washing.Enqueue(departures[next++].number);
            bool empty = washing.Count == 0 && inspecting.Count == 0;
            if (cleared < hauling.Count && (clearFirst || empty))
            {
                if (t % 15 != 0 || rates.cleaners == 0) continue;
                int room = hauling[cleared];
                if (trips == 0) trips = JunkClearingModel.VisitsRemaining(sim.Clearing.WorkDoneOn(room));
                // Carry fractional attendance between visits, not unused work.
                workers += rates.haulers;
                int available = (int)workers;
                workers -= available;
                trips = Math.Max(0, trips - available);
                if (trips == 0)
                {
                    ++cleared;
                    washing.Enqueue(room);
                }
                continue;
            }
            if (empty && next == departures.Count) break;

            wash += rates.clean / 60d;
            while (wash >= 1 && washing.Count > 0 && rates.cleaners > 0)
            {
                --wash;
                int room = washing.Dequeue();
                if (rates.inspectors > 0) inspecting.Enqueue(room);
                else Ready(room, t);
            }
            wash = Math.Min(wash, 1);
            check += rates.inspect / 60d;
            while (check >= 1 && inspecting.Count > 0 && rates.inspectors > 0)
            {
                --check;
                Ready(inspecting.Dequeue(), t);
            }
            check = Math.Min(check, 1);
        }
        clearedReady = released;
        return openings;

        void Ready(int number, int minute)
        {
            bool departure = sim.Rooms.At(number).state == RoomSimState.Occupied;
            if (sim.Clearing.IsClearing(number) || proposal?.Contains(number) == true) ++released;
            openings.Add(new RoomOpening(number, minute, minute, departure));
        }
    }

    internal static List<RoomOpening> Estimate(HotelSim sim, int now, float cleaning, float inspection)
    {
        int end = PhaseScheduler.CheckInPeakStart;
        if (now >= end) return null;
        if (cleaning <= 0 && inspection <= 0) return null;
        double wash = cleaning > 0 ? 60d / cleaning : double.PositiveInfinity;
        double check = inspection > 0 ? 60d / inspection : 0;
        var openings = new List<RoomOpening>();
        int inspected = 0;
        int cleaned = 0;
        // Waiting for inspection takes precedence over future cleaning jobs.
        // Idle progress may cover one room, never an entire queue.
        for (int phase = 0; phase < 3; ++phase)
        {
            RoomSimState state = phase == 0 ? RoomSimState.AwaitingInspection
                : phase == 1 ? RoomSimState.Cleaning : RoomSimState.Dirty;
            if (phase == 0 ? inspection <= 0 : cleaning <= 0) continue;
            for (int i = 0; i < sim.Rooms.Count; ++i)
            {
                var room = sim.Rooms.Peek(i);
                if (room.state != state) continue;
                double washed = phase == 0 ? 0 : (++cleaned - sim.Pipeline.CleanProgress) * wash;
                double inspectedBy = check > 0 ? (++inspected - sim.Pipeline.InspectionProgress) * check : 0;
                double ready = Math.Max(1, Math.Max(washed, inspectedBy));
                if (now + Math.Ceiling(ready) >= end) break;
                int minute = now + (int)Math.Ceiling(ready);
                openings.Add(new RoomOpening(room.number, minute, minute));
            }
        }
        return openings;
    }
}
