using System;

public enum AlarmOutcome { Pending, Insured, GuestPaid, CardDeclined, FrontDesk }

[Serializable]
public sealed class HotelAlarmCase
{
    public const int Notice = 1615;
    public const int PolicyShare = 80;
    public const int DisputedShare = 240;
    public const int DeclinePercent = 30;
    public int day, room, deadline;
    public bool declined;
    public AlarmOutcome outcome;
    public int HotelShare => outcome == AlarmOutcome.Pending || outcome == AlarmOutcome.GuestPaid ? 0
        : outcome == AlarmOutcome.CardDeclined ? DisputedShare : PolicyShare;
    public int Recovered => outcome == AlarmOutcome.GuestPaid ? Notice : 0;
    public int Insurer => outcome == AlarmOutcome.Pending ? 0 : Notice - HotelShare - Recovered;
    public HotelAlarmCase Copy() => (HotelAlarmCase)MemberwiseClone();
}

public sealed partial class HotelSim
{
    // The hotel is covered for a fixed excess. Contesting the charge has a
    // higher excess if collection fails. Insurance and guest reimbursements
    // pay the issuer directly, never passing through room sales or the safe.
    public HotelAlarmCase Alarm => Journey.State.alarm;
    public bool AlarmPending => Alarm.day == Clock.CurrentDay && Alarm.room > 0
        && Alarm.outcome == AlarmOutcome.Pending;
    public int AlarmChargeToday => Alarm.day == Clock.CurrentDay ? Alarm.HotelShare : 0;

    public bool TryOpenAlarm(int room, double draw)
    {
        if (Alarm.day == Clock.CurrentDay || Clock.CurrentMinute >= SimClock.DayEndMinute ||
            Journey.State.lastClosedDay >= Clock.CurrentDay || !Rooms.Contains(room)
            || Rooms.At(room).state != RoomSimState.Occupied) return false;
        Journey.State.alarm = new HotelAlarmCase {
            day = Clock.CurrentDay, room = room,
            deadline = Math.Min(SimClock.DayEndMinute,Clock.CurrentMinute + 120),
            declined = draw < HotelAlarmCase.DeclinePercent / 100.0
        };
        return true;
    }

    public bool DecideAlarm(HotelAlarmCase ticket, bool dispute)
    {
        if (!AlarmPending || ticket != Alarm || Clock.CurrentMinute >= ticket.deadline) return false;
        ticket.outcome = !dispute ? AlarmOutcome.Insured
            : ticket.declined ? AlarmOutcome.CardDeclined : AlarmOutcome.GuestPaid;
        return true;
    }

    public bool RouteLateAlarm()
    {
        if (!AlarmPending || Clock.CurrentMinute < Alarm.deadline) return false;
        Alarm.outcome = AlarmOutcome.FrontDesk;
        return true;
    }
}
