/// <summary>
/// Standing orders for the hotel at closing time. A player can pay to rehouse
/// someone before closing. An unattended desk may not spend the player's cash.
/// Run before SettleDay so these guests aren't penalized as ignored requests.
/// </summary>
public static class FrontDeskRecovery
{
    public static int ResolveAtClose(HotelSim sim)
    {
        if (sim == null || !sim.Clock.DayEndReached) return 0;

        int handled = 0;
        while (sim.PendingOverbookings.Count > 0)
        {
            int id = sim.PendingOverbookings[0].incidentId;
            // A successful resolution removes exactly this incident. Pick again
            // for the next guest, since the last room may just have been taken.
            if (!sim.TryResolveOverbooking(id, OverbookingResolution.Upgrade, out _)
                && !sim.TryResolveOverbooking(id, OverbookingResolution.WalkAway, out _))
                break;
            handled++;
        }
        return handled;
    }
}
