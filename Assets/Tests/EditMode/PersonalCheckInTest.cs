using System.Collections.Generic;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class PersonalCheckInTest
    {
        private static HotelSim Hotel(int bookings = 4, int nights = 1)
        {
            var rooms = new List<RoomDefinition>();
            for (int n = 204; n <= 208; n++)
                rooms.Add(new RoomDefinition(n, 1, 1, Room2DRoomCategory.Single, RoomTier.Old, RoomSimState.Ready));
            var staff = new StaffRoster();
            staff.Register(new StaffMember(StaffRole.Reception, "Desk", 50));
            staff.Register(new StaffMember(StaffRole.Inspector, "Inspector", 50));
            var sim = new HotelSim(new RoomLedger(rooms), staff, RoomRateTable.Default,
                new DemandConfig(0,0,0,0), 2000, 77);
            sim.Pipeline.ServiceEnabled = false;
            sim.FurnishInheritedRooms();
            for (int i = 0; i < bookings; i++)
                sim.Bookings.Add(BookingChannels.DirectId, 1, nights, RoomTier.Old, 123 + i, GuestSegment.Business, 1);
            sim.BeginDay();
            return sim;
        }

        private static GuestKey Layout(int n, int q) => new GuestKey(n, n - 200, n % 2 == 0, q);

        private static void Tick(HotelSim s, int minute)
        {
            s.Clock.FastForwardTo(minute);
            while (s.Clock.TryConsumeTick()) s.StepMinute();
        }

        private static int Welcome(HotelSim s, bool perfect = true)
        {
            var offer = s.PreviewKeys(Layout);
            Assert.That(offer, Is.Not.Null);
            var number = offer.choices.Find(key => offer.Matches(key.room) == perfect).room;
            Assert.That(s.HandOverKey(offer.ticket, number, Layout, out int tip), Is.True);
            Assert.That(s.HandOverKey(offer.ticket, number, Layout, out _), Is.False);
            Assert.That(s.TryGetActiveStay(number, out var stay), Is.True);
            Assert.That(stay.nightlyRate, Is.EqualTo(offer.rate));
            Assert.That(stay.reservationId, Is.EqualTo(offer.ticket));
            Assert.That(stay.nightsLeft, Is.EqualTo(offer.nights));
            return tip;
        }

        [Test]
        public void SavedStreakUsesRealBookingsAndSettlesOnlyOnce()
        {
            var s = Hotel();
            int initial = s.Cash, materials = s.Materials.Stock;
            Assert.That(Welcome(s), Is.EqualTo(12));
            Assert.That(Welcome(s), Is.EqualTo(20));
            var save = new SimState();
            s.CaptureTo(save);
            var resumed = Hotel(0);
            resumed.RestoreFrom(save);
            Assert.That(resumed.UnsettledRoomRevenue, Is.EqualTo(247));
            Assert.That(Welcome(resumed), Is.EqualTo(36));
            Assert.That(resumed.PersonalDesk.perfectDays, Is.EqualTo(1));
            Assert.That(resumed.Materials.Stock, Is.EqualTo(materials + 1));
            Assert.That(resumed.Cash, Is.EqualTo(initial + 68));
            Assert.That(resumed.GrossIncomeToday, Is.Zero);
            Assert.That(resumed.PreviewKeys(Layout), Is.Null);
            Assert.That(resumed.Postcard.firstRoom, Is.EqualTo(204));
            Tick(resumed, SimClock.DayEndMinute);
            Assert.That(resumed.ArrivalsPlannedToday, Is.EqualTo(4));
            Assert.That(resumed.ArrivalsCheckedInToday, Is.EqualTo(4));
            Assert.That(resumed.ActiveStayCount, Is.EqualTo(4));
            Assert.That(resumed.DeskQueueLength, Is.Zero);
            resumed.SettleDay();
            Assert.That(resumed.PersonalDesk.paid, Is.Positive.And.LessThan(resumed.RoomIncomeToday));
            Assert.That(resumed.CommissionToday, Is.Zero);
            Assert.That(resumed.MiscIncomeToday, Is.Zero);
            Assert.That(resumed.PersonalDesk.bookings.Count, Is.EqualTo(3));
            Assert.That(s.PersonalDesk.bookings.Count, Is.EqualTo(2));
        }

        [Test]
        public void RejectionIsAtomicAndPassingTheDeskIsFree()
        {
            var s = Hotel();
            var offer = s.PreviewKeys(Layout);
            Assert.That(s.PreviewKeys(Layout).ticket, Is.EqualTo(offer.ticket));
            Assert.That(s.HandOverKey(offer.ticket + 1, 204, Layout, out _), Is.False);
            var n = offer.choices[0].room;
            s.Rooms.SetState(n, RoomSimState.Blocked);
            Assert.That(s.HandOverKey(offer.ticket, n, Layout, out _), Is.False);
            Assert.That(s.ArrivalsCheckedInToday, Is.Zero);
            Assert.That(s.Cash, Is.EqualTo(2000));
            s.Rooms.SetState(n, RoomSimState.Ready);
            Tick(s, SimClock.DayEndMinute);
            Assert.That(s.ArrivalsCheckedInToday, Is.EqualTo(4));
            Assert.That(s.PersonalDesk.served, Is.Zero);
        }

        [Test]
        public void WrongKeyKeepsTheReservationButBreaksTheStreak()
        {
            var s = Hotel(3);
            Assert.That(Welcome(s), Is.EqualTo(12));
            Assert.That(Welcome(s, false), Is.Zero);
            Assert.That(Welcome(s), Is.EqualTo(12));
            Assert.That(s.PersonalDesk.matches, Is.EqualTo(2));
            Assert.That(s.PersonalDesk.streak, Is.EqualTo(1));
            Assert.That(s.PersonalDesk.bonusMaterials, Is.Zero);
            Assert.That(s.ActiveStayCount, Is.EqualTo(3));
            Assert.That(s.UnsettledRoomRevenue, Is.EqualTo(372));
        }

        [Test]
        public void ManagerStartsAtQueueHeadAndRetainsRealWait()
        {
            var s = Hotel();
            int first = s.PreviewKeys(Layout).ticket;
            s.FrontDeskCoverageAvailable = false;
            Tick(s, 1100);
            Assert.That(s.DeskQueueLength, Is.GreaterThan(0));
            var offer = s.PreviewKeys(Layout);
            Assert.That(offer.queued, Is.True);
            Assert.That(offer.ticket, Is.EqualTo(first));
            int waiting = s.DeskQueueLength;
            int wait = s.DeskOldestWaitMinutes;
            Assert.That(wait, Is.Positive);
            Welcome(s);
            Assert.That(s.TotalCheckInWaitToday, Is.EqualTo(wait));
            Assert.That(s.DeskQueueLength, Is.EqualTo(waiting - 1));
        }

        [Test]
        public void FirstNightBonusDoesNotFollowMultiNightGuestIntoTomorrow()
        {
            var s = Hotel(1,2);
            Welcome(s);
            Tick(s, SimClock.DayEndMinute);
            s.SettleDay();
            int firstPaid = s.PersonalDesk.paid;
            Assert.That(s.ActiveStayCount, Is.EqualTo(1));
            s.Clock.BeginNextDay();
            s.BeginDay();
            Tick(s, SimClock.DayEndMinute);
            s.SettleDay();
            Assert.That(firstPaid, Is.Positive);
            Assert.That(s.PersonalDesk.paid, Is.EqualTo(firstPaid));
            Assert.That(s.ActiveStayCount, Is.Zero);
        }
    }
}
