using System;
using System.Collections.Generic;

[Serializable]
public sealed class RuntimeStayEntry
{
    public int room;
    public HotelSim.Stay stay;
}

[Serializable]
public sealed class RuntimeReputationEntry
{
    public int cause, count;
    public float delta;
}

// In-day save data: assets alone cannot restore a running business. Keeping
// queues, stays and unpaid claims prevents reloads from duplicating guests/money.
[Serializable]
public sealed class SimRuntimeCheckpoint
{
    public WindowSpecial special;
    public List<RoomNightBill> roomBills = new List<RoomNightBill>();
    public int servicesVersion;
    public EveningServices services;
    public List<RuntimeStayEntry> stays = new List<RuntimeStayEntry>();
    public List<int> pending = new List<int>();
    public List<int> desk = new List<int>();
    public List<int> deskJoinedMinutes = new List<int>(); // 与 desk 一一对应；旧档只有票据
    public List<int> nightRoleCounts = new List<int>();
    public List<int> nightStaffIds = new List<int>();
    public int hiredCandidateSlots, nightCheckedIn, nightLockedOut;
    public int reservationArrivals, walkInArrivals, noShows;
    public List<HotelSim.RefundRequest> refunds = new List<HotelSim.RefundRequest>();
    public List<HotelSim.OverbookingIncident> overbookings = new List<HotelSim.OverbookingIncident>();
    public int gross, roomIncome, miscIncome, commission, released, planned;
    public int checkedIn, turnedAway, totalWait, peakWait, checkouts, wagesAccrued;
    public int nextRefundId, nextOverbookingId;
    public int deskIncidents, deskRescued, deskCompensated, deskWalked, deskCompensationPaid;
    public double deskCredit;
    public int deposited, overflowed, reservePaid, cashAfter, unpaid;
    public bool wagesPaid;
    public int payrollDay;
    public bool arrearsRecorded;
    public List<RuntimeReputationEntry> reputation = new List<RuntimeReputationEntry>();
}

public sealed partial class HotelSim
{
    // 招聘板由营业日的固定种子生成。只记已签下的原始位置，解雇或读档不会补货。
    private int _hiredCandidateSlots;
    private int _candidateBoardDay;

    private int HiredToday => _candidateBoardDay == Clock.CurrentDay ? _hiredCandidateSlots : 0;

    public bool WasCandidateHired(int slot) =>
        slot >= 0 && slot < 32 && (HiredToday & (1 << slot)) != 0;

    public void MarkCandidateHired(int slot)
    {
        if (slot < 0 || slot >= 32) return;
        _hiredCandidateSlots = HiredToday | (1 << slot);
        _candidateBoardDay = Clock.CurrentDay;
    }

    private SimRuntimeCheckpoint CaptureCheckpoint()
    {
        var c = new SimRuntimeCheckpoint {
            special = Special,
            servicesVersion = 1, services = _evening,
            gross = _grossIncomeToday, roomIncome = _roomIncomeToday,
            miscIncome = _miscIncomeToday, commission = _commissionToday,
            released = _arrivalsReleasedToday, deskCredit = _deskCredit,
            hiredCandidateSlots = HiredToday,
            nightCheckedIn = NightCheckInsToday, nightLockedOut = NightLockedOutToday,
            reservationArrivals = ReservationArrivalsToday, walkInArrivals = WalkInArrivalsToday,
            noShows = NoShowsToday,
            planned = ArrivalsPlannedToday, checkedIn = ArrivalsCheckedInToday,
            turnedAway = ArrivalsTurnedAwayToday, totalWait = TotalCheckInWaitToday,
            peakWait = PeakCheckInWaitToday, checkouts = _checkoutsToday,
            wagesAccrued = WagesAccruedToday, nextRefundId = _nextRefundId,
            payrollDay = _payrollDay, arrearsRecorded = _arrearsRecorded,
            nextOverbookingId = _nextOverbookingId,
            deskIncidents = OverbookingsToday, deskRescued = OverbookingsUpgradedToday,
            deskCompensated = OverbookingsCompensatedToday, deskWalked = OverbookingsWalkedToday,
            deskCompensationPaid = OverbookingCompensationToday,
            deposited = LastSettlement.netToSafebox, overflowed = LastSettlement.overflowed,
            reservePaid = LastSettlement.cashPaidFromReserve, cashAfter = LastSettlement.cashAfter,
            unpaid = LastSettlement.unpaidAmount, wagesPaid = LastSettlement.wagesPaid
        };
        foreach (var pair in _stays) c.stays.Add(new RuntimeStayEntry { room = pair.Key, stay = pair.Value });
        c.roomBills.AddRange(_lastRoomBills);
        c.pending.AddRange(_pendingArrivals);
        foreach (var guest in _deskQueue)
        {
            c.desk.Add(guest.ticket);
            c.deskJoinedMinutes.Add(guest.joinedMinute);
        }
        foreach (StaffRole role in Enum.GetValues(typeof(StaffRole)))
            c.nightRoleCounts.Add(Shifts.NightCountOf(role));
        foreach (var e in Staff.Entries)
            if (Shifts.IsOnNightShift(e.staffId)) c.nightStaffIds.Add(e.staffId);
        c.refunds.AddRange(_refunds);
        c.overbookings.AddRange(_overbookings);
        foreach (ReputationCause cause in Enum.GetValues(typeof(ReputationCause)))
            if (Breakdown.CountOf(cause) > 0) c.reputation.Add(new RuntimeReputationEntry {
                cause = (int)cause, count = Breakdown.CountOf(cause), delta = Breakdown.TotalOf(cause)
            });
        return c;
    }

    private void RestoreCheckpoint(SimRuntimeCheckpoint c)
    {
        RestoreServices(c);
        RestoreRoomBills(c);
        RestoreSpecial(c);
        TodaysVisit = default;
        _hiredCandidateSlots = c?.hiredCandidateSlots ?? 0;
        _candidateBoardDay = Clock.CurrentDay;
        Shifts.RestoreNights(Staff, c?.nightRoleCounts, c?.nightStaffIds);
        if (c == null) return; // v9 saves keep their original morning behaviour.
        _stays.Clear();
        if (c.stays != null) foreach (var e in c.stays)
            if (Rooms.Contains(e.room)) {
                var stay = e.stay;
                // Recover the number of billed nights from older reservations.
                // A night-desk guest still has all nights left, even in the morning.
                if (stay.nightsBilled <= 0 && stay.reservationId > 0 && stay.nightsLeft > 0)
                {
                    var ticket = Bookings.Find(stay.reservationId);
                    if (ticket != null && ticket.state == ReservationState.CheckedIn && ticket.assignedRoomNumber == e.room)
                        stay.nightsBilled = Math.Max(0, ticket.nights - stay.nightsLeft);
                }
                ReadVisitFromSave(ref stay,e.room);
                _stays[e.room] = stay;
                Rooms.At(e.room).occupantResvId = e.stay.reservationId;
            }
        _pendingArrivals.Clear();
        if (c.pending != null) foreach (int ticket in c.pending) _pendingArrivals.Enqueue(ticket);
        _deskQueue.Clear();
        _deskCredit = 0d;
        if (c.desk != null)
            for (int i = 0; i < c.desk.Count; i++)
            {
                if (!IsDueArrival(c.desk[i])) continue;
                if (i == 0) _deskCredit = c.deskCredit;
                // 旧档没有进队时间，从存档所在分钟继续计时，不凭空加罚。
                int joined = c.deskJoinedMinutes != null && i < c.deskJoinedMinutes.Count
                    ? c.deskJoinedMinutes[i] : Clock.CurrentMinute;
                if (joined < SimClock.DayStartMinute || joined > Clock.CurrentMinute) joined = Clock.CurrentMinute;
                _deskQueue.Enqueue(new DeskArrival(c.desk[i], joined));
            }
        _refunds.Clear(); if (c.refunds != null) _refunds.AddRange(c.refunds);
        _overbookings.Clear();
        if (c.overbookings != null)
            foreach (var incident in c.overbookings)
                if (incident != null && incident.reservationId > 0 && IsDueArrival(incident.reservationId))
                    _overbookings.Add(incident);
        _nextRefundId = c.nextRefundId; _nextOverbookingId = c.nextOverbookingId;
        OverbookingsToday = Math.Max(c.deskIncidents, _overbookings.Count);
        OverbookingsUpgradedToday = c.deskRescued;
        OverbookingsCompensatedToday = c.deskCompensated;
        OverbookingsWalkedToday = c.deskWalked;
        OverbookingCompensationToday = c.deskCompensationPaid;
        _grossIncomeToday = c.gross; _roomIncomeToday = c.roomIncome;
        _miscIncomeToday = c.miscIncome; _commissionToday = c.commission;
        _arrivalsReleasedToday = c.released;
        NightCheckInsToday = c.nightCheckedIn; NightLockedOutToday = c.nightLockedOut;
        ReservationArrivalsToday = c.reservationArrivals; WalkInArrivalsToday = c.walkInArrivals;
        NoShowsToday = c.noShows;
        ArrivalsPlannedToday = c.planned; ArrivalsCheckedInToday = c.checkedIn;
        ArrivalsTurnedAwayToday = c.turnedAway; TotalCheckInWaitToday = c.totalWait;
        PeakCheckInWaitToday = c.peakWait; _checkoutsToday = c.checkouts;
        WagesAccruedToday = c.wagesAccrued;
        _payrollDay = c.payrollDay;
        _arrearsRecorded = c.arrearsRecorded;
        Breakdown.Reset();
        if (c.reputation != null) foreach (var entry in c.reputation)
            for (int i = 0; i < entry.count; i++)
                Breakdown.Add((ReputationCause)entry.cause, entry.delta / entry.count);
        LastSettlement = new DaySettlementResult(c.deposited, c.overflowed, c.reservePaid,
            c.cashAfter, c.wagesPaid, c.unpaid);
        RefreshCapacityForHorizon();
    }
}
