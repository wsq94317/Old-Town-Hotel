using System;
using System.Collections.Generic;

[Serializable]
public sealed class HotelJourneyState
{
    public int checkIns, collected, profitableStreak, longestStreak, lastClosedDay;
    public List<int> restored = new List<int>();
    public List<RoomReceipts> receipts = new List<RoomReceipts>();
    public List<int> renovated = new List<int>();
    public InnPostcard postcard = new InnPostcard();
    public ManagerShift managerShift = new ManagerShift();
    public ServiceDecision service;
    public HouseEventState houseEvent = new HouseEventState();
    public ChapterInspection inspection = new ChapterInspection();
    public HotelAlarmCase alarm = new HotelAlarmCase();
    public int firstSignatureStay;
    public int firstSignatureDay, firstSignatureRate, firstSignaturePaid, firstSignatureScore;
    public float firstSignatureSatisfaction;
    public int lastTurnDay;
    public int lastSearchDay;
    public List<int> keepsakeRooms = new List<int>();
    public int bookmarkRoom;
    public int warrantyRoom;
    public int earnedSafeLevel;
    public ExpansionSales sales;
    public TradingJournal trading = new TradingJournal();
    public GroupBooking group;
    public GuestBook recommendations;
    public bool recoverySigned;
    public int recoveryPrincipal;
    public int workingCapitalDrawn;
    public bool keepSmallInstallments;
    public HotelScale settledProperty;

    public HotelJourneyState Copy()
    {
        var result = (HotelJourneyState)MemberwiseClone();
        result.trading = trading?.Copy() ?? new TradingJournal();
        result.receipts = new List<RoomReceipts>();
        if (receipts != null)
            foreach (var item in receipts)
                if (item != null) result.receipts.Add(item.Copy());
        result.restored = restored == null ? new List<int>() : new List<int>(restored);
        result.renovated = renovated == null ? new List<int>() : new List<int>(renovated);
        result.keepsakeRooms = keepsakeRooms == null ? new List<int>() : new List<int>(keepsakeRooms);
        result.postcard = postcard?.Copy() ?? new InnPostcard();
        result.managerShift = managerShift?.Copy() ?? new ManagerShift();
        result.houseEvent = houseEvent?.Copy() ?? new HouseEventState();
        result.alarm = alarm?.Copy() ?? new HotelAlarmCase();
        result.inspection = inspection?.Copy() ?? new ChapterInspection();
        return result;
    }
}

// Progress is awarded by completed business actions, including actions completed
// before their objective is shown. Reloading never awards a day twice.
public sealed class HotelJourney
{
    public const int ProfitTarget = 3;
    private HotelJourneyState _state = new HotelJourneyState();
    public HotelJourneyState State => _state;
    public void CheckIn() => _state.checkIns++;
    public void Collect(int amount) { if (amount > 0) _state.collected += amount; }
    public void RestoreRoom(int room) { if (!_state.restored.Contains(room)) _state.restored.Add(room); }
    public void RenovateRoom(int room) { if (!_state.renovated.Contains(room)) _state.renovated.Add(room); }
    public void CloseDay(int day, int net)
    {
        if (day <= _state.lastClosedDay) return;
        _state.lastClosedDay = day;
        _state.profitableStreak = net > 0 ? _state.profitableStreak + 1 : 0;
        _state.longestStreak = Math.Max(_state.longestStreak, _state.profitableStreak);
    }
    public int Stage
    {
        get {
            if (_state.checkIns == 0) return 0;
            if (_state.collected == 0) return 1;
            if (_state.restored.Count == 0) return 2;
            if (_state.renovated.Count == 0 && _state.firstSignatureStay == 0) return 3;
            if (_state.longestStreak < ProfitTarget) return 4;
            return 5;
        }
    }
    public HotelJourneyState Capture() => _state.Copy();
    public void Restore(HotelJourneyState state) => _state = state?.Copy() ?? new HotelJourneyState();
}
