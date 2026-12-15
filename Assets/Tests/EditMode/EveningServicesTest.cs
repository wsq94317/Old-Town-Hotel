using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public sealed class EveningServicesTest
    {
        private static HotelSim Stay(int count, int minute, SimState state = null)
        {
            var rooms = new RoomDefinition[4];
            for (int i = 0; i < rooms.Length; i++)
                rooms[i] = new RoomDefinition(201+i, 1, 1, Room2DRoomCategory.Single,
                    RoomTier.Old, RoomSimState.Occupied);
            var sim = new HotelSim(new RoomLedger(rooms), new StaffRoster(), RoomRateTable.Default,
                DemandConfig.Default, 500, 32);
            if (state == null)
            {
                sim.Clock.JumpTo(3, minute);
                sim.FurnishInheritedRooms();
                state = new SimState();
                sim.CaptureTo(state);
                for (int n = 201; n < 201 + count; n++)
                    state.runtime.stays.Add(new RuntimeStayEntry
                    {
                        room = n, stay = new HotelSim.Stay
                        {
                            nightlyRate = 80, nightsLeft = 2, band = RoomTier.Old, delivered = .15f, priceRatio = 1
                        }
                    });
            }
            sim.RestoreFrom(state);
            return sim;
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(3)]
        public void OnlyBilledRoomsCountAndLoadingAfterSupperNeverPaysTwice(int count)
        {
            var sim = Stay(count, 1199);
            sim.RecordMiscIncome(31);
            Assert.That(sim.ServeSupper(), Is.Zero);
            sim.Clock.JumpTo(3, 1200);
            Assert.That(sim.ServeSupper(), Is.EqualTo(8 * count));
            Assert.That(sim.Evening.supperDay, Is.EqualTo(3));
            Assert.That(sim.Evening.supperGuests, Is.EqualTo(count));
            Assert.That(sim.Evening.supperKnown, Is.True);
            sim.Clock.JumpTo(3, 1212);
            var snap = new SimState();
            sim.CaptureTo(snap);
            var loaded = Stay(0, 0, snap);
            Assert.That(loaded.ServeSupper(), Is.Zero);
            Assert.That(loaded.MiscIncomeToday, Is.EqualTo(31 + count * 8));
            loaded.Clock.JumpTo(3, SimClock.DayEndMinute);
            Assert.That(loaded.ServeSupper(), Is.Zero);
            loaded.SettleDay();
            Assert.That(loaded.LastSettlement.NetProfit,
                Is.EqualTo(loaded.RoomIncomeToday - loaded.CommissionToday + 31 + count * 8));
            loaded.Clock.BeginNextDay();
            loaded.BeginDay();
            loaded.Clock.JumpTo(4, 1200);
            Assert.That(loaded.ServeSupper(), Is.EqualTo(count * 8));
            Assert.That(loaded.MiscIncomeToday, Is.EqualTo(count * 8));
        }

        [TestCase(1199, 24)]
        [TestCase(1200, 0)]
        [TestCase(1212, 0)]
        public void LegacyAggregateIncomeIsKeptAndServicesAlreadyPastAreNotReplayed(int minute, int added)
        {
            var sim = Stay(3, minute);
            sim.RecordMiscIncome(73);
            var state = new SimState();
            sim.CaptureTo(state);
            state.runtime.servicesVersion = 0;
            var loaded = Stay(0, 0, state);
            Assert.That(loaded.Evening.supperKnown, Is.False);
            Assert.That(loaded.MiscIncomeToday, Is.EqualTo(73));
            loaded.Clock.JumpTo(3, 1250);
            Assert.That(loaded.ServeSupper(), Is.EqualTo(added));
            Assert.That(loaded.MiscIncomeToday, Is.EqualTo(73 + added));
        }

        [TestCase(-300)]
        [TestCase(0)]
        [TestCase(599)]
        public void CasinoCannotChargeAgainAfterSceneTransition(int swing)
        {
            var sim = Stay(2, HotelSim.CasinoMinute - 1);
            sim.Amenities = HotelAmenities.Casino;
            Assert.That(sim.TryCloseCasino(swing, out _), Is.False);
            sim.Clock.JumpTo(3, HotelSim.CasinoMinute);
            Assert.That(sim.TryCloseCasino(swing, out int net), Is.True);
            Assert.That(net, Is.EqualTo(swing));
            var state = new SimState();
            sim.CaptureTo(state);
            var loaded = Stay(0, 0, state);
            loaded.Amenities = HotelAmenities.Casino;
            Assert.That(loaded.TryCloseCasino(swing, out _), Is.False);
            Assert.That(loaded.Cash, Is.EqualTo(500 + System.Math.Min(swing, 0)));
            Assert.That(loaded.MiscIncomeToday, Is.EqualTo(System.Math.Max(swing, 0)));
            Assert.That(loaded.Evening.casinoNet, Is.EqualTo(swing));
        }

        [Test]
        public void WaivedLossConsumesTheSessionAndDoesNotReduceCash()
        {
            var sim = Stay(1, 1300);
            Assert.That(sim.TryCloseCasino(115, out _), Is.False);
            sim.Amenities = HotelAmenities.Casino;
            sim.TrySpendCash(480);
            Assert.That(sim.TryCloseCasino(-300, out int net), Is.True);
            Assert.That(net, Is.Zero);
            Assert.That(sim.Cash, Is.EqualTo(20));
            Assert.That(sim.TryCloseCasino(115, out _), Is.False);
        }
    }
}
