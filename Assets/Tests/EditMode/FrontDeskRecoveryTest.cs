using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class FrontDeskRecoveryTest
    {
        // One room can be turned around only when the test releases it.
        // Disable ambient demand so the desk sees exactly the four locked rates.
        private static HotelSim Build()
        {
            var rooms = new[] {
                new RoomDefinition(201, 1, 1, Room2DRoomCategory.Single, RoomTier.Old, RoomSimState.Ready),
                new RoomDefinition(202, 1, 1, Room2DRoomCategory.Single, RoomTier.Better, RoomSimState.Dirty)
            };
            var staff = new StaffRoster();
            staff.Register(new StaffMember(StaffRole.Reception, "Desk", 50));
            return new HotelSim(new RoomLedger(rooms), staff, RoomRateTable.Default,
                new DemandConfig(0, 0, 0, 0), 1000, 8888);
        }

        private static HotelSim Pending(int minute = SimClock.DayEndMinute)
        {
            var sim = Build();
            for (int i = 0; i < 4; i++)
                sim.Bookings.Add(BookingChannels.DirectId, 1, 1, RoomTier.Old, 80 + i, GuestSegment.Business, 1);
            sim.BeginDay();
            sim.Clock.FastForwardTo(minute);
            while (sim.Clock.TryConsumeTick()) sim.StepMinute();
            Assert.That(sim.PendingOverbookings.Count, Is.EqualTo(3));
            return sim;
        }

        private static HotelSim Reload(HotelSim sim)
        {
            var state = new SimState();
            sim.CaptureTo(state);
            var restored = Build();
            restored.RestoreFrom(state);
            return restored;
        }

        [Test]
        public void DuringService_PreviewAndClosingPolicyLeaveOrderUntouched()
        {
            var sim = Pending(21 * 60 + 55);
            int id = sim.PendingOverbookings[0].incidentId;
            Assert.That(sim.TryPreviewOverbookingRoom(id, out _), Is.False);
            sim.Rooms.SetState(202, RoomSimState.Ready);
            Assert.That(sim.TryPreviewOverbookingRoom(id, out int room), Is.True);
            Assert.That(room, Is.EqualTo(202));
            Assert.That(FrontDeskRecovery.ResolveAtClose(sim), Is.Zero);
            Assert.That(sim.PendingOverbookings.Count, Is.EqualTo(3));
            Assert.That(sim.HasActiveStay(room), Is.False);
            int earned = sim.UnsettledRoomRevenue;
            int locked = sim.PendingOverbookings[0].lockedPrice;
            Assert.That(sim.TryResolveOverbooking(id, OverbookingResolution.Upgrade, out _), Is.True);
            Assert.That(sim.UnsettledRoomRevenue, Is.EqualTo(earned + locked));
            Assert.That(sim.ActiveStays().Find(stay => stay.roomNumber == room).checkInMinute,
                Is.EqualTo(sim.Clock.CurrentMinute));
            Assert.That(sim.TryPreviewOverbookingRoom(id, out _), Is.False);
            Assert.That(sim.TryResolveOverbooking(id, OverbookingResolution.Compensate, out _), Is.False);
            Assert.That(sim.OverbookingCompensationToday, Is.Zero);
            Assert.That(sim.PendingOverbookings.Count, Is.EqualTo(2));
        }

        [Test]
        public void AtClosing_OneNewRoomGoesToFirstGuest_OthersAreHandledOnceWithoutExtraPenalty()
        {
            var sim = Pending();
            int first = sim.PendingOverbookings[0].reservationId;
            int money = sim.Cash;
            int samples = sim.Reputation.SampleCount;
            sim.Rooms.SetState(202, RoomSimState.Ready);
            Assert.That(FrontDeskRecovery.ResolveAtClose(sim), Is.EqualTo(3));
            Assert.That(FrontDeskRecovery.ResolveAtClose(sim), Is.Zero);
            Assert.That(sim.Bookings.Find(first).assignedRoomNumber, Is.EqualTo(202));
            Assert.That(sim.PendingOverbookings, Is.Empty);
            Assert.That(sim.OverbookingsUpgradedToday, Is.EqualTo(1));
            Assert.That(sim.OverbookingsWalkedToday, Is.EqualTo(2));
            Assert.That(sim.Cash, Is.EqualTo(money));
            Assert.That(sim.Reputation.SampleCount, Is.EqualTo(samples + 3));
            // Locked rates are the base. Actual checkout revenue is adjusted by satisfaction.
            Assert.That(sim.UnsettledRoomRevenue, Is.EqualTo(80 + 81));
            sim.SettleDay();
            Assert.That(sim.Bookings.Find(first).state, Is.EqualTo(ReservationState.Completed));
            Assert.That(sim.RoomIncomeToday, Is.GreaterThan(0));
            Assert.That(sim.NoShowsToday, Is.Zero);
            Assert.That(sim.ArrivalsTurnedAwayToday, Is.EqualTo(2));
        }

        [Test]
        public void NoCashAndNoRoom_AFailedPaymentKeepsTheOrderAvailableForFreeFallback()
        {
            var sim = Pending();
            int id = sim.PendingOverbookings[0].incidentId;
            sim.TrySpendCash(sim.Cash);
            Assert.That(sim.TryResolveOverbooking(id, OverbookingResolution.Compensate, out _), Is.False);
            Assert.That(sim.OverbookingCompensationToday, Is.Zero);
            Assert.That(sim.PendingOverbookings[0].incidentId, Is.EqualTo(id));
            Assert.That(FrontDeskRecovery.ResolveAtClose(sim), Is.EqualTo(3));
            Assert.That(sim.OverbookingsWalkedToday, Is.EqualTo(3));
            Assert.That(sim.OverbookingsCompensatedToday, Is.Zero);
            Assert.That(sim.Cash, Is.Zero);
        }

        [Test]
        public void SaveAndLoad_RestoresPendingOrdersAndOutcomesWithoutPayingTwice()
        {
            var sim = Pending(21 * 60 + 55);
            var incident = sim.PendingOverbookings[0];
            int cash = sim.Cash;
            Assert.That(sim.TryResolveOverbooking(incident.incidentId, OverbookingResolution.Compensate, out _), Is.True);
            var loaded = Reload(sim);
            Assert.That(loaded.PendingOverbookings.Count, Is.EqualTo(2));
            Assert.That(loaded.TryResolveOverbooking(incident.incidentId, OverbookingResolution.Compensate, out _), Is.False);
            Assert.That(loaded.Cash, Is.EqualTo(cash - incident.CompensationCost));
            loaded.RunToEndOfDay();
            loaded.Rooms.SetState(202, RoomSimState.Ready);
            Assert.That(FrontDeskRecovery.ResolveAtClose(loaded), Is.EqualTo(2));
            loaded.SettleDay();
            loaded.Clock.BeginNextDay();
            var morning = Reload(loaded);
            Assert.That(morning.OverbookingsToday, Is.EqualTo(3));
            Assert.That(morning.OverbookingsCompensatedToday, Is.EqualTo(1));
            Assert.That(morning.OverbookingsUpgradedToday, Is.EqualTo(1));
            Assert.That(morning.OverbookingsWalkedToday, Is.EqualTo(1));
            Assert.That(morning.OverbookingCompensationToday, Is.EqualTo(incident.CompensationCost));
            morning.BeginDay();
            Assert.That(morning.OverbookingCompensationToday, Is.Zero);
            Assert.That(morning.OverbookingsToday, Is.Zero);
        }
    }
}
