using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class TonightForecastTest
    {
        private static HotelSim Build(int minute = 480)
        {
            var rooms = new RoomDefinition[5];
            for (int i = 0; i < rooms.Length; ++i)
                rooms[i] = new RoomDefinition(201 + i,1,1,Room2DRoomCategory.Single,
                    RoomTier.Old, i == 0 ? RoomSimState.Occupied : RoomSimState.Ready);
            var staff = new StaffRoster();
            staff.Register(new StaffMember(StaffRole.Reception,"Jin",50));
            var sim = new HotelSim(new RoomLedger(rooms), staff, RoomRateTable.Default, DemandConfig.Default, 1000, 5);
            sim.FurnishInheritedRooms();
            sim.Clock.JumpTo(1, minute);
            sim.Shifts.ApplyTo(staff);
            return sim;
        }

        private static void Restore(HotelSim sim, bool putGuestInRoom, params int[] tickets)
        {
            var snapshot = new SimState();
            sim.CaptureTo(snapshot);
            if (putGuestInRoom)
                snapshot.runtime.stays.Add(new RuntimeStayEntry { room = 201, stay = new HotelSim.Stay
                {
                    nightlyRate = 170, channelId = BookingChannels.PlatformBId, band = RoomTier.Old,
                    segment = GuestSegment.Business, delivered = .65f, priceRatio = .86f, nightsLeft = 3
                } });
            snapshot.runtime.desk.AddRange(tickets);
            snapshot.runtime.planned = tickets.Length;
            snapshot.runtime.released = tickets.Length;
            sim.RestoreFrom(snapshot);
        }

        private static int Book(HotelSim sim, int channel, int rate, int days = 1)
            => sim.Bookings.Add(channel, 1, days, RoomTier.Old, rate, GuestSegment.Business, 1).id;

        [Test]
        public void EmptiesAndDisplayOnlyOccupantsNeverCreateSales()
        {
            var sim = Build();
            var f = sim.PreviewTonight();
            Assert.That(f.Ready, Is.EqualTo(4));
            Assert.That(f.InHouse, Is.Zero);
            Assert.That(f.ProjectedSales, Is.Zero);
            Assert.That(f.TotalFees, Is.Zero);
        }

        [Test]
        public void QuotesOnlyAsManyGuestsAsReadyRoomsAtEachReservationsOwnRate()
        {
            var sim = Build();
            int first = Book(sim, BookingChannels.PlatformAId, 100, 3);
            int second = Book(sim, BookingChannels.DirectId, 150);
            int third = Book(sim, BookingChannels.PlatformBId, 125);
            sim.Rooms.SetState(204, RoomSimState.Dirty);
            sim.Rooms.SetState(205, RoomSimState.Blocked);
            Restore(sim, false, first, second, third);
            var f = sim.PreviewTonight();
            Assert.That(f.Ready, Is.EqualTo(2));
            Assert.That(f.Remaining, Is.EqualTo(3));
            Assert.That(f.CanServe, Is.EqualTo(2));
            Assert.That(f.ShortOfRooms, Is.EqualTo(1));
            Assert.That(f.PossibleRates, Is.EqualTo(250));
            Assert.That(f.PossibleFees, Is.EqualTo(18));
            Assert.That(f.NextBill.locked, Is.EqualTo(100));
            Assert.That(f.NextBill.paid, Is.LessThan(100));
            Assert.That(f.TotalFees, Is.EqualTo(f.NextBill.commission));
            Assert.That(f.PossibleSupper, Is.EqualTo(16));
            Assert.That(f.ContractNet, Is.EqualTo(248));
            Assert.That(f.AdditionalNet, Is.EqualTo(250 + f.ArrivalAdjustment + 16 - f.TotalFees));
            Assert.That(sim.DeskQueueLength, Is.EqualTo(3));
            Assert.That(sim.Bookings.Cancel(second), Is.True);
            f = sim.PreviewTonight();
            Assert.That(f.Remaining, Is.EqualTo(2));
            Assert.That(f.PossibleRates, Is.EqualTo(225));
            Assert.That(f.PossibleFees, Is.EqualTo(33));
            Assert.That(f.TotalFees, Is.LessThan(f.PossibleFees));
            Assert.That(f.ShortOfRooms, Is.Zero);
        }

        [TestCase(BookingChannels.DirectId)]
        [TestCase(BookingChannels.PlatformAId)]
        public void AGuestNotYetServedDoesNotGetTodaysRoomBillWhenTimeRunsOut(int channel)
        {
            var sim = Build(SimClock.DayEndMinute - 1);
            int next = Book(sim, channel, 250);
            Restore(sim, false, next);
            var f = sim.PreviewTonight();
            Assert.That(f.TooLate, Is.EqualTo(1));
            Assert.That(f.ProjectedSales, Is.Zero);
            Assert.That(f.TotalFees, Is.Zero);
            sim.Clock.JumpTo(1,SimClock.DayEndMinute);
            Assert.That(sim.PreviewTonight().CanServe, Is.Zero);
        }

        [Test]
        public void TonightAgreesWithCheckoutBeforeAndAfterSupperEvenForAMultipleNightStay()
        {
            var sim = Build(1199);
            Restore(sim,true);
            sim.RecordMiscIncome(41);
            var f = sim.PreviewTonight();
            for (int i = 0; i < 100; i++) sim.PreviewTonight();
            Assert.That(sim.Breakdown.CountOf(ReputationCause.PriceExpectation), Is.Zero);
            Assert.That(f.Contract, Is.EqualTo(170));
            Assert.That(f.SupperOnOpenStays, Is.EqualTo(8));
            Assert.That(f.ProjectedSales, Is.EqualTo(170 + f.GuestAdjustment + 41 + 8));
            sim.Clock.JumpTo(1,1200);
            sim.ServeSupper();
            Assert.That(sim.PreviewTonight().ProjectedSales, Is.EqualTo(f.ProjectedSales));
            Assert.That(sim.PreviewTonight().SupperOnOpenStays, Is.Zero);
            sim.Clock.JumpTo(1,SimClock.DayEndMinute);
            sim.SettleDay();
            Assert.That(sim.ActiveStayCount, Is.EqualTo(1));
            Assert.That(sim.GrossIncomeToday, Is.EqualTo(f.ProjectedSales));
            Assert.That(sim.CommissionToday, Is.EqualTo(f.TotalFees));
            Assert.That(sim.Breakdown.CountOf(ReputationCause.PriceExpectation), Is.EqualTo(1));
            var closed = sim.PreviewTonight();
            Assert.That(closed.Closed, Is.True);
            Assert.That(closed.ProjectedSales, Is.EqualTo(f.ProjectedSales));
            Assert.That(closed.TotalFees, Is.EqualTo(f.TotalFees));
            sim.Clock.BeginNextDay();
            Assert.That(sim.PreviewTonight().ProjectedSales, Is.EqualTo(f.ProjectedSales));
            sim.BeginDay();
            Assert.That(sim.PreviewTonight().Contract, Is.EqualTo(170));
            Assert.That(sim.PreviewTonight().PostedMisc, Is.Zero);
        }

        [TestCase(false, false, 481, 0)]
        [TestCase(true, false, 481, 1)]
        [TestCase(true, false, 650, 0)]
        [TestCase(true, true, 481, 0)]
        public void OnlyConfirmedDeparturesCanSupplyAKeyAfterService(bool departure, bool booked, int until, int served)
        {
            var sim = Build();
            for (int n = 202; n <= 205; n++) sim.Rooms.SetState(n, RoomSimState.Dirty);
            int guest = Book(sim, BookingChannels.DirectId, 120);
            Restore(sim, booked, guest);
            var forecast = sim.PreviewTonight(new[] { new RoomOpening(201, 481, until, departure) });
            Assert.That(forecast.Ready, Is.Zero);
            Assert.That(forecast.InHouse, Is.EqualTo(booked ? 1 : 0));
            Assert.That(forecast.CanServe, Is.EqualTo(served));
            Assert.That(forecast.RelyOnTurnover, Is.EqualTo(served));
            Assert.That(forecast.PossibleRates, Is.EqualTo(120 * served));
            Assert.That(sim.Rooms.At(201).state, Is.EqualTo(RoomSimState.Occupied));
            Assert.That(sim.DeskQueueLength, Is.EqualTo(1));
        }

        [TestCase(481, 1)]
        [TestCase(570, 0)]
        [TestCase(int.MaxValue, 0)]
        public void SceneUsesTheLaterInspectionTimeAndDoesNotPromiseAnUnstaffedJob(int readyBy, int count)
        {
            var sim = Build();
            for (int n = 202; n <= 205; n++)
                sim.Rooms.SetState(n, RoomSimState.Dirty);
            int first = Book(sim, BookingChannels.DirectId, 115);
            int second = Book(sim, BookingChannels.DirectId, 145);
            Restore(sim, false, first, second);
            var f = sim.PreviewTonight(new[] { new RoomOpening(203, 481, readyBy) });
            Assert.That(f.Ready, Is.Zero);
            Assert.That(f.CanServe, Is.EqualTo(count));
            Assert.That(f.ShortOfRooms, Is.EqualTo(2 - count));
            Assert.That(f.RelyOnTurnover, Is.EqualTo(count));
            Assert.That(f.PossibleRates, Is.EqualTo(count * 115));
            Assert.That(sim.Rooms.At(203).state, Is.EqualTo(RoomSimState.Dirty));
        }

        [Test]
        public void MorningBudgetUsesTheScheduledHousekeeperButAnEmptyDispatchQueueStillWins()
        {
            var sim = Build();
            for (int n = 202; n <= 205; n++)
                sim.Rooms.SetState(n, RoomSimState.Dirty);
            sim.Staff.Register(new StaffMember(StaffRole.Housekeeper,"Bo",45));
            sim.Staff.Register(new StaffMember(StaffRole.Inspector,"May",55));
            sim.Shifts.ApplyTo(sim.Staff);
            int id = Book(sim, BookingChannels.DirectId, 150);
            var snapshot = new SimState();
            sim.CaptureTo(snapshot);
            snapshot.runtime.pending.Add(id);
            snapshot.runtime.planned = 1;
            sim.RestoreFrom(snapshot);
            var f = sim.PreviewTonight();
            Assert.That(f.CanServe, Is.EqualTo(1));
            Assert.That(f.Ready, Is.Zero);
            Assert.That(f.RelyOnTurnover, Is.EqualTo(1));
            Assert.That(sim.PreviewTonight(new RoomOpening[0]).CanServe, Is.Zero);
            sim.Clock.JumpTo(1, PhaseScheduler.CheckInPeakStart);
            Assert.That(sim.PreviewTonight().CanServe, Is.Zero);
        }

        [Test]
        public void ReadingTheEstimateNeverRollsGuestsOrAltersTheLedger()
        {
            HotelSim Shift()
            {
                var sim = Build(600);
                Restore(sim, true, 0, 0, Book(sim, BookingChannels.DirectId, 99));
                return sim;
            }
            var control = Shift();
            var trial = Shift();
            foreach (var sim in new[] {control, trial})
            {
                sim.Clock.FastForwardTo(SimClock.DayEndMinute);
                while (sim.Clock.TryConsumeTick())
                {
                    if (sim == trial) sim.PreviewTonight();
                    sim.StepMinute();
                    if (sim.Clock.CurrentMinute == HotelSim.SupperMinute) sim.ServeSupper();
                }
                sim.SettleDay();
            }
            Assert.That(trial.ArrivalsCheckedInToday, Is.EqualTo(control.ArrivalsCheckedInToday));
            Assert.That(trial.GrossIncomeToday, Is.EqualTo(control.GrossIncomeToday));
            Assert.That(trial.CommissionToday, Is.EqualTo(control.CommissionToday));
            Assert.That(trial.FlawedStaysToday, Is.EqualTo(control.FlawedStaysToday));
            Assert.That(trial.Breakdown.PositiveTotal, Is.EqualTo(control.Breakdown.PositiveTotal));
            Assert.That(trial.Breakdown.NegativeTotal, Is.EqualTo(control.Breakdown.NegativeTotal));
            Assert.That(trial.Safebox.Balance, Is.EqualTo(control.Safebox.Balance));
        }
    }
}
