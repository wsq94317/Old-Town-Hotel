using System.Collections.Generic;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class FrontDeskThroughputTest
    {
        private static HotelSim Build(int desks = 1, int rooms = 6, int speed = 50)
        {
            var defs = new List<RoomDefinition>();
            for (int i = 0; i < rooms; i++)
                defs.Add(new RoomDefinition(201 + i, 1, 1, Room2DRoomCategory.Single,
                    RoomTier.Old, RoomSimState.Ready));
            var staff = new StaffRoster();
            for (int i = 0; i < desks; i++)
                staff.Register(new StaffMember(StaffRole.Reception, "Desk " + i, 50,
                    new StaffAttributes(speed, 55, 55), 0, null));
            var sim = new HotelSim(new RoomLedger(defs), staff, RoomRateTable.Default,
                new DemandConfig(0, 0, 0, 0), 5000, 4532);
            sim.Shifts.SetTier(StaffRole.Reception, ShiftTier.Full);
            sim.Pipeline.ManagerOnFloor = true;
            return sim;
        }

        private static List<Reservation> Book(HotelSim sim, int count)
        {
            var tickets = new List<Reservation>();
            for (int i = 0; i < count; i++)
                tickets.Add(sim.Bookings.Add(BookingChannels.DirectId, 1, 1, RoomTier.Old, 80 + i,
                    i % 2 == 0 ? GuestSegment.Business : GuestSegment.Vip, 1));
            sim.BeginDay();
            Assert.That(sim.ArrivalsPlannedToday, Is.EqualTo(count));
            return tickets;
        }

        private static void Advance(HotelSim sim, int minutes)
        {
            sim.Clock.FastForwardTo(sim.Clock.CurrentMinute + minutes);
            while (sim.Clock.TryConsumeTick()) sim.StepMinute();
        }

        private static int WaitForQueue(HotelSim sim, int size)
        {
            while (sim.DeskQueueLength < size && !sim.Clock.DayEndReached) Advance(sim, 1);
            Assert.That(sim.DeskQueueLength, Is.EqualTo(size));
            return sim.Clock.CurrentMinute;
        }

        [Test]
        public void ActualElapsedTime_SurvivesAnUnstaffedDeskAndReload()
        {
            var sim = Build();
            Book(sim, 1);
            sim.FrontDeskCoverageAvailable = false;
            int joined = WaitForQueue(sim, 1);
            Assert.That(sim.PeakCheckInWaitToday, Is.Zero);
            Advance(sim, 90);
            Assert.That(sim.DeskOldestWaitMinutes, Is.EqualTo(90));
            Assert.That(sim.PeakCheckInWaitToday, Is.EqualTo(90));
            var state = new SimState();
            sim.CaptureTo(state);
            var restored = Build();
            restored.RestoreFrom(state);
            Assert.That(restored.DeskOldestWaitMinutes, Is.EqualTo(90));
            Advance(restored, 30);
            Assert.That(restored.TryGetActiveStay(201, out var stay), Is.True);
            Assert.That(stay.waitMinutes, Is.EqualTo(stay.checkInMinute - joined));
            Assert.That(restored.TotalCheckInWaitToday, Is.EqualTo(stay.waitMinutes));
            Assert.That(restored.PeakCheckInWaitToday, Is.EqualTo(stay.waitMinutes));
            Assert.That(restored.DeskOldestWaitMinutes, Is.Zero);

            state.runtime.deskJoinedMinutes = null;
            var legacy = Build();
            legacy.RestoreFrom(state);
            Assert.That(legacy.DeskQueueLength, Is.EqualTo(1));
            Assert.That(legacy.DeskOldestWaitMinutes, Is.Zero);
            legacy.RunToEndOfDay();
            Assert.That(legacy.ArrivalsCheckedInToday, Is.EqualTo(1));
        }

        [Test]
        public void CancellingTheHead_DiscardsItsWorkOnlyAndKeepsNextGuestsArrival()
        {
            var sim = Build();
            var tickets = Book(sim, 4);
            sim.FrontDeskCoverageAvailable = false;
            Assert.That(sim.Bookings.Cancel(tickets[3].id), Is.True);
            int second = WaitForQueue(sim, 2);
            sim.FrontDeskCoverageAvailable = true;
            Advance(sim, 4);
            Assert.That(sim.Bookings.Cancel(tickets[0].id), Is.True);
            Assert.That(sim.DeskQueueLength, Is.EqualTo(1));
            Assert.That(sim.DeskOldestWaitMinutes, Is.EqualTo(4));
            var state = new SimState();
            sim.CaptureTo(state);
            Assert.That(state.runtime.deskCredit, Is.Zero);
            sim.RunToEndOfDay();
            Assert.That(sim.TryGetActiveStay(tickets[1].assignedRoomNumber, out var stay), Is.True);
            Assert.That(stay.waitMinutes, Is.EqualTo(stay.checkInMinute - second));
            sim.SettleDay();
            Assert.That(sim.ArrivalsCheckedInToday, Is.EqualTo(2));
            Assert.That(sim.ArrivalsTurnedAwayToday, Is.Zero);
            Assert.That(sim.NoShowsToday, Is.Zero);
        }

        [Test]
        public void Overbooking_WaitsUntilRescueAndRespectsCancellation()
        {
            var sim = Build();
            for (int room = 201; room <= 206; room++) sim.Rooms.SetState(room, RoomSimState.Dirty);
            Book(sim, 2);
            int joined = WaitForQueue(sim, 1);
            Advance(sim, 40);
            var state = new SimState();
            sim.CaptureTo(state);
            var restored = Build();
            restored.RestoreFrom(state);
            Advance(restored, 25);
            var incident = restored.PendingOverbookings[0];
            Assert.That(restored.OverbookingWaitMinutes(incident), Is.EqualTo(restored.Clock.CurrentMinute - joined));
            restored.Rooms.SetState(201, RoomSimState.Ready);
            Assert.That(restored.TryResolveOverbooking(incident.incidentId, OverbookingResolution.Upgrade, out _), Is.True);
            Assert.That(restored.TotalCheckInWaitToday, Is.EqualTo(65));
            restored.RunToEndOfDay();
            var cancelled = restored.PendingOverbookings[0];
            Assert.That(restored.Bookings.Cancel(cancelled.reservationId), Is.True);
            Assert.That(restored.PendingOverbookings, Is.Empty);
            Assert.That(restored.TryResolveOverbooking(cancelled.incidentId, OverbookingResolution.Compensate, out _), Is.False);
        }

        [Test]
        public void OnlyWorkingReceptionistsActuallyAtPostsContribute_UpToThree()
        {
            var sim = Build(4);
            Book(sim, 1);
            Advance(sim, 10);
            var atPost = new HashSet<StaffMember>();
            sim.FrontDeskMembersAtPost = atPost;
            Assert.That(sim.CurrentCheckInsPerHour, Is.Zero);
            Assert.That(sim.DeskStandbyCount, Is.EqualTo(1));
            atPost.Add(sim.Staff.Entries[3].member);
            float first = sim.CurrentCheckInsPerHour;
            Assert.That(first, Is.Positive);
            foreach (var e in sim.Staff.Entries) atPost.Add(e.member);
            Assert.That(sim.CurrentCheckInsPerHour, Is.EqualTo(3 * first).Within(0.0001));
            Assert.That(sim.ActiveDeskPosts, Is.EqualTo(3));
            sim.Staff.SetState(sim.Staff.Entries[1].staffId, StaffOperationalState.Slacking);
            atPost.Remove(sim.Staff.Entries[0].member);
            Assert.That(sim.ActiveDeskPosts, Is.EqualTo(2));
            sim.Shifts.SetNightCount(StaffRole.Reception, 1);
            sim.Shifts.ApplyTo(sim.Staff, preserveCurrentWork: true);
            Assert.That(sim.ActiveDeskPosts, Is.EqualTo(1));
            Assert.That(sim.DeskStandbyCount, Is.Zero);
            Assert.That(sim.Shifts.NightCountOnDuty(sim.Staff, StaffRole.Reception), Is.EqualTo(1));
        }

        [Test]
        public void NightDesk_LoadsShiftAndServesQueuedReservationsUsingActualWaitOnce()
        {
            var sim = Build(4);
            sim.Shifts.SetNightCount(StaffRole.Reception, 1);
            var tickets = Book(sim, 6);
            sim.FrontDeskCoverageAvailable = false;
            int firstJoined = WaitForQueue(sim, 1);
            sim.RunToEndOfDay();
            var state = new SimState();
            sim.CaptureTo(state);
            var restored = Build(4);
            restored.RestoreFrom(state);
            Assert.That(restored.Shifts.NightCountOnDuty(restored.Staff, StaffRole.Reception), Is.EqualTo(1));
            Assert.That(restored.Shifts.NightCountOf(StaffRole.Reception), Is.EqualTo(1));
            restored.SettleDay();
            Assert.That(restored.NightCheckInsToday, Is.EqualTo(NightDeskModel.CapacityFor(1)));
            Assert.That(restored.NightLockedOutToday, Is.EqualTo(1));
            Assert.That(restored.NoShowsToday, Is.Zero);
            var first = restored.Bookings.Find(tickets[0].id);
            Assert.That(first.state, Is.EqualTo(ReservationState.CheckedIn));
            Assert.That(restored.TryGetActiveStay(first.assignedRoomNumber, out var stay), Is.True);
            Assert.That(stay.waitMinutes, Is.EqualTo(SimClock.DayEndMinute - firstJoined));
            Assert.That(restored.Bookings.Find(tickets[5].id).state, Is.EqualTo(ReservationState.TurnedAway));
            Assert.That(restored.Shifts.IsOnNightShift(restored.Staff.Entries[3].staffId), Is.True);
        }

        [Test]
        public void NightDesk_WhenNoRoomRemains_ClosesIncidentExactlyOnce()
        {
            var sim = Build(2, 1);
            sim.Shifts.SetNightCount(StaffRole.Reception, 1);
            var tickets = Book(sim, 2);
            sim.FrontDeskCoverageAvailable = false;
            sim.RunToEndOfDay();
            sim.SettleDay();
            Assert.That(sim.NightCheckInsToday, Is.EqualTo(1));
            Assert.That(tickets[1].state, Is.EqualTo(ReservationState.TurnedAway));
            Assert.That(sim.PendingOverbookings, Is.Empty);
            Assert.That(sim.OverbookingsWalkedToday, Is.EqualTo(1));
            Assert.That(sim.Breakdown.CountOf(ReputationCause.OverbookingWalked), Is.EqualTo(1));
            Assert.That(sim.ArrivalsTurnedAwayToday, Is.EqualTo(1));
            Assert.That(sim.NoShowsToday, Is.Zero);
        }

        [Test]
        public void ExtraNightStaff_CannotOpenMoreThanThreePosts()
        {
            var sim = Build(5, 20);
            sim.Shifts.SetNightCount(StaffRole.Reception, 4);
            Book(sim, 20);
            sim.FrontDeskCoverageAvailable = false;
            sim.RunToEndOfDay();
            sim.SettleDay();
            Assert.That(sim.NightCheckInsToday, Is.EqualTo(NightDeskModel.CapacityFor(3)));
            Assert.That(sim.NightLockedOutToday, Is.EqualTo(20 - sim.NightCheckInsToday));
            Assert.That(sim.NoShowsToday, Is.Zero);
        }

        [Test]
        public void HiringBoard_RemembersOriginalSlotsUntilNextDay()
        {
            var sim = Build();
            sim.BeginDay();
            sim.MarkCandidateHired(0);
            sim.MarkCandidateHired(3);
            sim.MarkCandidateHired(4);
            var state = new SimState();
            sim.CaptureTo(state);
            var restored = Build();
            restored.RestoreFrom(state);
            Assert.That(restored.WasCandidateHired(0), Is.True);
            Assert.That(restored.WasCandidateHired(3), Is.True);
            Assert.That(restored.WasCandidateHired(4), Is.True);
            Assert.That(restored.WasCandidateHired(1), Is.False);
            restored.RunToEndOfDay();
            restored.SettleDay();
            restored.Clock.BeginNextDay();
            Assert.That(restored.WasCandidateHired(0), Is.False);
            restored.MarkCandidateHired(2);
            restored.BeginDay();
            Assert.That(restored.WasCandidateHired(0), Is.False);
            Assert.That(restored.WasCandidateHired(3), Is.False);
            Assert.That(restored.WasCandidateHired(4), Is.False);
            Assert.That(restored.WasCandidateHired(2), Is.True);
        }

        [TestCase(50, 0f)]
        [TestCase(50, 1f)]
        [TestCase(30, 0f)]
        public void ThreeDeskPosts_HandleThirtyBusinessAndVipGuests(int speed, float fatigue)
        {
            var sim = Build(3, 100, speed);
            var guests = Book(sim, 30);
            foreach (var entry in sim.Staff.Entries) entry.fatigue = fatigue;
            sim.RunToEndOfDay();
            float average = sim.TotalCheckInWaitToday / (float)guests.Count;
            TestContext.WriteLine($"Speed {speed}, fatigue {fatigue}, mean {average:F2}, peak {sim.PeakCheckInWaitToday}");
            Assert.That(sim.ArrivalsCheckedInToday, Is.EqualTo(guests.Count));
            Assert.That(average, Is.LessThanOrEqualTo(DemandModel.WaitGraceMinutes));
        }
    }
}
