using System;
using System.Collections.Generic;

// Cash moved while the morning ledger was open, keyed to the previous
// trading date. The safe may also contain receipts from earlier nights.
[Serializable]
public struct MorningReceipt
{
    public int day, collected, wagesPaid, loanPaid, fromSafe;
    public bool Exists => day > 0;
    public bool HasActivity => collected > 0 || wagesPaid > 0 || loanPaid > 0;
}

// Hotel accounts belong to their closing date. Repayments, repairs, refunds
// and tips that change cash separately must not rewrite the operating result.
[Serializable]
public struct TradingDay
{
    public int day, nights, rooms, fees, other, wages, interest, profit;
    public int arrivals, lost, tips;
    public float ratingAtClose;
    public HotelScale property;
    public bool record;

    public int RoomSales => rooms - fees;
    public int Expenses => RoomSales + other - wages - interest - profit;
    public bool Exists => day > 0;
}

[Serializable]
public sealed class TradingJournal
{
    public const int Capacity = 7;
    public List<TradingDay> entries = new List<TradingDay>();
    public List<MorningReceipt> mornings = new List<MorningReceipt>();
    public TradingDay best;
    public int firstDay, debtClearedDay;

    public TradingDay Latest => entries == null || entries.Count == 0 ? default : entries[entries.Count-1];

    public int Profit
    {
        get
        {
            int total = 0;
            if (entries != null)
                foreach (var entry in entries) total += entry.profit;
            return total;
        }
    }

    public MorningReceipt MorningFor(int day)
    {
        if (day > 0 && mornings != null)
            for (int i = mornings.Count - 1; i >= 0; --i)
                if (mornings[i].day == day) return mornings[i];
        return default;
    }

    internal void Pay(int day, int collected = 0, int wages = 0, int loan = 0, int fromSafe = 0)
    {
        // No receipt for a settlement made before this ledger was introduced.
        if (day <= 0 || day != Latest.day || mornings == null || mornings.Count == 0) return;
        var slip = mornings[mornings.Count - 1];
        if (slip.day != day) return;
        slip.collected += collected;
        slip.wagesPaid += wages;
        slip.loanPaid += loan;
        slip.fromSafe += fromSafe;
        mornings[mornings.Count - 1] = slip;
    }

    internal TradingJournal Copy()
    {
        var copy = (TradingJournal)MemberwiseClone();
        copy.entries = new List<TradingDay>(Capacity);
        copy.mornings = new List<MorningReceipt>(Capacity);
        if (entries == null) return copy;
        for (int i = Math.Max(0,entries.Count-Capacity); i < entries.Count; ++i)
        {
            var entry = entries[i];
            if (entry.day <= copy.Latest.day || entry.nights < 0 || entry.fees < 0 ||
                entry.rooms < 0 || entry.wages < 0 || entry.tips < 0 || entry.interest < 0) continue;
            copy.entries.Add(entry);
            var slip = MorningFor(entry.day);
            if (slip.Exists && slip.collected >= 0 && slip.wagesPaid >= 0 && slip.loanPaid >= 0 &&
                slip.fromSafe >= 0 && slip.fromSafe <= (long)slip.wagesPaid + slip.loanPaid)
                copy.mornings.Add(slip);
        }
        return copy;
    }

    internal void Close(TradingDay entry)
    {
        if (entry.day <= Latest.day) return;
        if (firstDay <= 0) firstDay = entry.day;
        entry.record = entry.profit > 0 && (!best.Exists || entry.profit > best.profit);
        if (entry.record) best = entry;
        if (entries == null) entries = new List<TradingDay>(Capacity);
        if (entries.Count >= Capacity) entries.RemoveRange(0,entries.Count - Capacity + 1);
        entries.Add(entry);
        if (mornings == null) mornings = new List<MorningReceipt>(Capacity);
        if (mornings.Count >= Capacity) mornings.RemoveRange(0, mornings.Count - Capacity + 1);
        mornings.Add(new MorningReceipt { day = entry.day });
    }
}

public sealed partial class HotelSim
{
    public TradingJournal Journal => Journey.State.trading ??= new TradingJournal();

    private void RecordTradingDay(int interest, int profit)
    {
        if (Clock.CurrentDay <= Journey.State.lastClosedDay) return;
        Journal.Close(new TradingDay {
            day = Clock.CurrentDay, property = Scale, nights = _lastRoomBills.Count,
            rooms = RoomIncomeToday, fees = CommissionToday, other = MiscIncomeToday,
            wages = WagesAccruedToday, interest = Math.Max(0,interest), profit = profit,
            arrivals = ArrivalsCheckedInToday, lost = ArrivalsTurnedAwayToday,
            ratingAtClose = Reputation.Stars,
            tips = PersonalDesk.day == Clock.CurrentDay ? PersonalDesk.tips : 0
        });
    }

    public void RecordDebtCleared()
    {
        // An owner who borrows again keeps the original date on the plaque.
        if (Journal.debtClearedDay == 0)
            Journal.debtClearedDay = _payrollDay > 0 ? _payrollDay : Clock.CurrentDay;
    }
}
