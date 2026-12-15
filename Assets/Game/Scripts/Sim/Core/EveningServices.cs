using System;

// Scene play and the delegated shift settle the same business day. These
// markers belong to the simulation so a new scene cannot pay the till twice.
[Serializable]
public struct EveningServices
{
    public int supperDay, supperGuests, casinoDay, casinoNet;
    public bool supperKnown, casinoKnown;

    public int SupperSales => supperKnown ? supperGuests * HotelSim.SupperPerRoom : 0;
}

public sealed partial class HotelSim
{
    public const int SupperMinute = 20 * 60;
    public const int SupperPerRoom = 8;
    public const int CasinoMinute = 21 * 60;
    private EveningServices _evening;
    public EveningServices Evening => _evening;

    public int ServeSupper()
    {
        int today = Clock.CurrentDay;
        if (Clock.CurrentMinute < SupperMinute || _evening.supperDay >= today) return 0;
        _evening.supperDay = today;
        _evening.supperKnown = true;
        _evening.supperGuests = ActiveStayCount;
        int amount = _evening.SupperSales;
        RecordMiscIncome(amount);
        return amount;
    }

    public bool CanRunCasino => (Amenities & HotelAmenities.Casino) != 0
        && Clock.CurrentMinute >= CasinoMinute && _evening.casinoDay < Clock.CurrentDay;

    public bool TryCloseCasino(int swing, out int net)
    {
        net = 0;
        if (!CanRunCasino || swing < -300 || swing >= 600) return false;
        _evening.casinoDay = Clock.CurrentDay;
        _evening.casinoKnown = true;
        if (swing >= 0) { RecordMiscIncome(swing); net = swing; }
        else if (TrySpendCash(-swing)) net = swing;
        _evening.casinoNet = net;
        return true;
    }

    private void RestoreServices(SimRuntimeCheckpoint checkpoint)
    {
        _evening = checkpoint?.services ?? default;
        if (checkpoint == null || checkpoint.servicesVersion > 0) return;
        // Older checkpoints only contain an aggregate. Keep the exact saved
        // total, and never estimate a historical venue split from today's mix.
        if (Clock.CurrentMinute >= SupperMinute) _evening.supperDay = Clock.CurrentDay;
        if (Clock.CurrentMinute >= CasinoMinute) _evening.casinoDay = Clock.CurrentDay;
    }
}
