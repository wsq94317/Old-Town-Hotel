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
            Assert.That(stay.greetingVariant,Is.EqualTo(offer.GreetingVariant).And.InRange(1,2));
            Assert.That(stay.nightsLeft, Is.EqualTo(offer.nights));
            return tip;
        }

        private static RoomDesignPlan Arrange(HotelSim sim, GuestSegment segment, int room = 207)
        {
            var wish = SignatureRequest.For(segment);
            var plan = new RoomDesignPlan { roomNumber = room, wallStyle = 1, floorStyle = 1 };
            plan.pieces.Add(new RoomDesignPiece { kindId = wish.first, localId = 1 });
            plan.pieces.Add(new RoomDesignPiece { kindId = wish.second, localId = 2 });
            sim.RoomDesigns.Set(plan);
            sim.Bookings.Find(sim.PreviewKeys(Layout).ticket).segment = segment;
            sim.Postcard.firstDay = 1;
            return plan;
        }

        [TestCase(GuestSegment.Budget, 8)]
        [TestCase(GuestSegment.Business, 24)]
        [TestCase(GuestSegment.Party, 16)]
        [TestCase(GuestSegment.Vip, 36)]
        public void DecorRequestCombinesOnceWithOtherTipsAndKeepsTheRoomBill(GuestSegment segment, int bonus)
        {
            var s = Hotel();
            int cash = s.Cash;
            var plan = Arrange(s, segment);
            Assert.That(s.TryStyleRequest(out _), Is.False);
            Assert.That(s.PreviewKeys(Layout).StyleBonus, Is.Zero);
            s.Journey.State.firstSignatureStay = 204;
            s.Journey.State.keepsakeRooms.Add(210);
            Assert.That(s.TryStyleRequest(out var wish), Is.True);
            Assert.That(wish.bonus, Is.EqualTo(bonus));
            var offer = s.PreviewKeys(Layout);
            Assert.That(offer.request, Is.EqualTo(KeyRequest.Style));
            Assert.That(offer.tip, Is.EqualTo(s.MatchingTip(0) + bonus));
            Assert.That(offer.Matches(plan.roomNumber), Is.True);
            Assert.That(s.Cash, Is.EqualTo(cash));
            Assert.That(s.HandOverKey(offer.ticket, 207, Layout, out int paid), Is.True);
            Assert.That(paid, Is.EqualTo(offer.tip));
            Assert.That(s.HandOverKey(offer.ticket, 207, Layout, out _), Is.False);
            Assert.That(s.PersonalDesk.tips, Is.EqualTo(paid));
            Assert.That(s.Cash, Is.EqualTo(cash + paid));
            Assert.That(s.UnsettledRoomRevenue, Is.EqualTo(offer.rate));
            Assert.That(s.TryStyleRequest(out _), Is.False, "Occupied rooms cannot earn the bonus twice.");
            var save = new SimState();
            s.CaptureTo(save);
            var loaded = Hotel();
            loaded.RestoreFrom(save);
            Assert.That(loaded.PersonalDesk.tips, Is.EqualTo(paid));
            Assert.That(loaded.Cash, Is.EqualTo(cash + paid));
        }

        [Test]
        public void NoDecorRequestForDuplicatePropLowScoreClosedOrIneligibleRooms()
        {
            var s = Hotel();
            var design = Arrange(s, GuestSegment.Budget);
            s.Journey.State.firstSignatureStay = 204;
            design.floorStyle = 0;
            s.RoomDesigns.Set(design);
            Assert.That(s.TryStyleRequest(out _), Is.False);
            design.floorStyle = 1;
            design.pieces[1].kindId = RoomDecorCatalog.Fern;
            design.pieces.Add(new RoomDesignPiece { kindId = RoomDecorCatalog.Bookcase, localId = 3 });
            s.RoomDesigns.Set(design);
            Assert.That(s.RoomDesignScore(207), Is.GreaterThanOrEqualTo(8));
            Assert.That(s.PreviewKeys(Layout).StyleBonus, Is.Zero);
            Arrange(s, GuestSegment.Vip);
            var offer = s.PreviewKeys(Layout);
            Assert.That(offer.StyleBonus, Is.EqualTo(36));
            s.Rooms.SetState(207, RoomSimState.Blocked);
            Assert.That(s.HandOverKey(offer.ticket, 207, Layout, out _), Is.False);
            Assert.That(s.PreviewKeys(Layout).StyleBonus, Is.Zero);
            s.Rooms.SetState(207, RoomSimState.Ready);
            s.Rooms.At(207).tier = RoomTier.Better;
            Assert.That(s.TryStyleRequest(out _), Is.False);
            Assert.That(s.PreviewKeys(Layout).StyleBonus, Is.Zero);
        }

        [Test]
        public void WrongKeyGivesNoStyleBonusAndEndsTheStreak()
        {
            var s = Hotel();
            Arrange(s, GuestSegment.Business);
            s.Journey.State.firstSignatureStay = 204;
            s.PersonalDesk.day = s.Clock.CurrentDay;
            s.PersonalDesk.streak = 1;
            var offer = s.PreviewKeys(Layout);
            Assert.That(offer.tip, Is.EqualTo(s.MatchingTip(1) + 24));
            int wrong = offer.choices.Find(key => key.room != 207).room;
            int cash = s.Cash;
            Assert.That(s.HandOverKey(offer.ticket, wrong, Layout, out int paid), Is.True);
            Assert.That(paid, Is.Zero);
            Assert.That(s.PersonalDesk.streak, Is.Zero);
            Assert.That(s.Cash, Is.EqualTo(cash));
        }

        [Test]
        public void ArrivalPlanDoesNotMoveLaterGuestsAfterEarlyKeysOrCancellations()
        {
            var early = Hotel();
            var cancelled = Hotel();
            int day = early.Clock.CurrentDay, minute = early.Clock.CurrentMinute;
            var full = early.ReadArrivalPlan();
            Assert.That(full.Remaining, Is.EqualTo(4));
            Assert.That(full.dueByPeak, Is.EqualTo(1));
            Assert.That(full.waiting, Is.Zero);
            Assert.That(early.ReadArrivalPlan().nextMinute, Is.EqualTo(full.nextMinute));
            Assert.That(early.Clock.CurrentMinute, Is.EqualTo(minute));
            Assert.That(early.Clock.CurrentDay, Is.EqualTo(day));
            Welcome(early);
            Assert.That(cancelled.Bookings.Cancel(cancelled.PreviewKeys(Layout).ticket), Is.True);
            var after = early.ReadArrivalPlan();
            var without = cancelled.ReadArrivalPlan();
            Assert.That(after.Remaining, Is.EqualTo(3));
            Assert.That(without.Remaining, Is.EqualTo(3));
            Assert.That(after.nextMinute, Is.EqualTo(without.nextMinute));
            Assert.That(after.nextMinute, Is.GreaterThan(PhaseScheduler.CheckInPeakStart));
            Assert.That(without.dueByPeak, Is.Zero);
            Tick(early, after.nextMinute - 1);
            Assert.That(early.ReadArrivalPlan().waiting, Is.Zero);
            Assert.That(early.ArrivalsCheckedInToday, Is.EqualTo(1));
            Tick(early, after.nextMinute);
            Assert.That(early.ReadArrivalPlan().upcoming, Is.EqualTo(2));
        }

        [Test]
        public void DisplayBonusOnlyCreditsMatchingKeysAndDoesNotDoubleBookCash()
        {
            var sim = Hotel();
            int initial = sim.Cash;
            sim.Journey.State.keepsakeRooms.Add(209);
            Assert.That(sim.PreviewKeys(Layout).tip, Is.EqualTo(13));
            Assert.That(Welcome(sim, false), Is.Zero);
            Assert.That(Welcome(sim), Is.EqualTo(13));
            Assert.That(Welcome(sim), Is.EqualTo(21));
            Assert.That(sim.PersonalDesk.tips, Is.EqualTo(34));
            Assert.That(sim.Cash, Is.EqualTo(initial + 34));
            Assert.That(sim.UnsettledRoomRevenue, Is.EqualTo(372));
            Assert.That(sim.GrossIncomeToday, Is.Zero);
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
