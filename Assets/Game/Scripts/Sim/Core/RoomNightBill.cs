using System;
using System.Collections.Generic;

// Price, quality and wait are captured at billing. Changing a rate or a
// piece of furniture tomorrow must never rewrite yesterday's explanation.
[Serializable]
public struct RoomNightBill
{
    public int day, room, locked, paid, commission, channel, waitMinutes, night;
    public int waitGrace, groupArrival;
    public int specialListPrice;
    public GuestVisit visit;
    public int beforeVisit, priorFees;
    public int serviceNet;
    public float serviceScore;
    public int Recovered => visit.day > 0 ? Net - (beforeVisit - priorFees) : 0;
    // Old itemized bills all used the original five-minute threshold.
    public int IncludedMinutes => waitGrace > 0 ? waitGrace : DemandModel.WaitGraceMinutes;
    public GuestSegment segment;
    public RoomTier band;
    public bool bandRecorded, fromReview;
    public ReputationCause main;
    public float satisfaction, delivered, satisfactionBeforeVisit;
    public bool HasVisitComparison => visit.day == day && day > 0 && visit.room == room &&
        satisfactionBeforeVisit >= ReputationLedger.MinSatisfaction && satisfactionBeforeVisit < 1f &&
        satisfaction >= satisfactionBeforeVisit && satisfaction <= 1f;
    public int ReviewWeight => GuestSegmentProfile.For(segment).satisfactionWeight >= 2f ? 2 : 1;
    public float QualityExpected => GuestSegmentProfile.For(segment).tierExpectation;
    public int Adjustment => paid - locked;
    public int Net => paid - commission;
}

public sealed partial class HotelSim
{
    private readonly List<RoomNightBill> _lastRoomBills = new List<RoomNightBill>();
    public IReadOnlyList<RoomNightBill> LastRoomBills => _lastRoomBills;

    // The inn has one receptionist. Normal service takes 9–10 minutes even
    // with no line. Larger properties need a staffed desk for the same rating.
    public int DeskGraceMinutes => Scale == HotelScale.LaneInn ? 10 : DemandModel.WaitGraceMinutes;

    // Focus on the largest weighted shortfall against the price paid in
    // full. If everyone was happy, show a highlight. The rolling rating
    // also includes incidents and previous days, not just these bills.
    public bool ReviewForNight(int day, out RoomNightBill focus, out int nights, out int samples)
    {
        focus = default;
        nights = samples = 0;
        float strongest = 0;
        foreach (var bill in _lastRoomBills)
        {
            if (bill.day != day || !(bill.satisfaction >= ReputationLedger.MinSatisfaction &&
                bill.satisfaction <= ReputationLedger.MaxSatisfaction)) continue;
            nights++;
            samples += bill.ReviewWeight;
            float swing = (bill.satisfaction - 1f) * bill.ReviewWeight;
            if (nights == 1 || (strongest < 0 ? swing < strongest : swing < 0 || swing > strongest)
                || (swing == strongest && bill.room < focus.room))
            {
                strongest = swing;
                focus = bill;
            }
        }
        return nights > 0;
    }

    public bool PreviewRoomBill(int number, out RoomNightBill bill)
    {
        bill = default;
        if (_payrollDay > 0 || !Rooms.Contains(number) || !TryGetActiveStay(number, out var stay)) return false;
        bill = PriceNight(stay, number, false);
        return true;
    }

    private void RestoreRoomBills(SimRuntimeCheckpoint checkpoint)
    {
        _lastRoomBills.Clear();
        if (checkpoint?.roomBills == null) return;
        var seen = new HashSet<int>();
        int day = 0;
        foreach (var b in checkpoint.roomBills)
        {
            if (!Rooms.Contains(b.room) || b.day < 1 || b.day > Clock.CurrentDay ||
                (day != 0 && day != b.day) || b.paid < 0 || b.locked < 0 ||
                b.commission < 0 || b.commission > b.paid || !seen.Add(b.room))
            {
                // Prefer the original summary to an incomplete statement.
                _lastRoomBills.Clear();
                return;
            }
            day = b.day;
            _lastRoomBills.Add(b);
        }
    }
}
