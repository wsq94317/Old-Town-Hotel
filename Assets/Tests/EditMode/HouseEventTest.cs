using System.Collections.Generic;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class HouseEventTest
    {
        private static HotelSim Hotel(int count = 0)
        {
            var rooms = new List<RoomDefinition>();
            for (int n = 204; n <= 208; n++)
                rooms.Add(new RoomDefinition(n, 1, 1, Room2DRoomCategory.Single, RoomTier.Old, RoomSimState.Ready));
            var staff = new StaffRoster();
            staff.Register(new StaffMember(StaffRole.Reception, "Desk", 50));
            var s = new HotelSim(new RoomLedger(rooms), staff, RoomRateTable.Default,
                new DemandConfig(0,0,0,0), 2000, 77);
            s.Pipeline.ServiceEnabled = false;
            s.FurnishInheritedRooms();
            for (int i = 0; i < count; i++)
                s.Bookings.Add(BookingChannels.DirectId, 1, 1, RoomTier.Old, 99, GuestSegment.Business, 1);
            s.BeginDay();
            return s;
        }

        private static void Advance(HotelSim s, int minute)
        {
            s.Clock.FastForwardTo(minute);
            while (s.Clock.TryConsumeTick()) s.StepMinute();
        }

        private static void Greet(HotelSim s)
        {
            GuestKey Position(int n, int q) => new GuestKey(n, n - 200, n % 2 == 0, q);
            var choice = s.PreviewKeys(Position);
            int n = choice.choices.Find(k => choice.Matches(k.room)).room;
            Assert.That(s.HandOverKey(choice.ticket, n, Position, out _), Is.True);
        }

        [Test]
        public void VenueFeeAndTicketsSettleOnceWithNoExtraBookingOrCommission()
        {
            var s = Hotel();
            var tea = s.QuoteEvent(HouseVenue.GardenTea, false);
            Assert.That(tea.BreakEven, Is.EqualTo(2));
            Assert.That(tea.Margin, Is.EqualTo(20));
            Assert.That(s.TryOpenEvent(tea), Is.True);
            Assert.That(s.TryOpenEvent(tea), Is.False);
            Assert.That(s.TryOpenEvent(s.QuoteEvent(HouseVenue.Piano, true)), Is.False);
            Assert.That(s.Cash, Is.EqualTo(2000));
            Assert.That(s.GrossIncomeToday, Is.EqualTo(42));
            Assert.That(s.MiscIncomeToday, Is.EqualTo(42));
            Assert.That(s.EventFeeToday, Is.EqualTo(22));
            Assert.That(s.RoomIncomeToday, Is.Zero);
            Assert.That(s.ArrivalsCheckedInToday, Is.Zero);
            Assert.That(s.ActiveStayCount, Is.Zero);
            Advance(s, SimClock.DayEndMinute);
            var result = s.SettleDay();
            Assert.That(s.CommissionToday, Is.Zero);
            Assert.That(result.netToSafebox, Is.EqualTo(tea.Margin));
            Assert.That(s.HouseEvent.lifetimeTickets, Is.EqualTo(3));
            s.Clock.BeginNextDay();
            s.BeginDay();
            Assert.That(s.PopularVenue, Is.EqualTo(HouseVenue.Piano));
            Assert.That(s.CanHostEvent, Is.True);
            Assert.That(s.EventSalesToday, Is.Zero);
            Assert.That(s.EventFeeToday, Is.Zero);
            Assert.That(s.TryOpenEvent(tea), Is.False);
        }

        [Test]
        public void ActiveEventGrowsFromRealReferralsButHonoursSeatsAndRestoresExactly()
        {
            var s = Hotel(3);
            Assert.That(s.TryOpenEvent(s.QuoteEvent(HouseVenue.GardenTea, false)), Is.True);
            Greet(s);
            Assert.That(s.HouseEvent.soldOutCount, Is.EqualTo(1));
            Assert.That(s.EventSalesToday, Is.EqualTo(56));
            s.Journey.RestoreRoom(209);
            Assert.That(s.EventCapacity, Is.EqualTo(5));
            var state = new SimState();
            s.CaptureTo(state);
            var resumed = Hotel();
            resumed.RestoreFrom(state);
            Assert.That(resumed.CanHostEvent, Is.False);
            Assert.That(resumed.HouseEvent.seats, Is.EqualTo(4));
            Greet(resumed);
            Assert.That(resumed.EventSalesToday, Is.EqualTo(56));
            Assert.That(resumed.MiscIncomeToday, Is.EqualTo(56));
            Assert.That(resumed.HouseEvent.soldOutCount, Is.EqualTo(1));
            Assert.That(resumed.HouseEvent.lifetimeTickets, Is.EqualTo(4));
            Advance(resumed, SimClock.DayStartMinute + HotelSim.EventMinutes);
            Assert.That(resumed.EventIsLive, Is.False);
            Assert.That(resumed.CanHostEvent, Is.False);
            Assert.That(resumed.HouseEvent.tickets, Is.EqualTo(4));
        }

        [Test]
        public void PriceAudienceAndEndTimeMatterAndInvalidChoicesAreFree()
        {
            var s = Hotel(2);
            var premium = s.QuoteEvent(HouseVenue.GardenTea,true);
            Assert.That(premium.tickets, Is.EqualTo(1));
            Assert.That(s.TryOpenEvent(default), Is.False);
            Assert.That(s.TryOpenEvent(s.QuoteEvent(HouseVenue.Piano,true)), Is.False);
            Assert.That(s.GrossIncomeToday, Is.Zero);
            Greet(s);
            Assert.That(s.TryOpenEvent(premium), Is.False);
            var improved = s.QuoteEvent(HouseVenue.GardenTea, true);
            Assert.That(improved.tickets, Is.EqualTo(2));
            Assert.That(s.TryOpenEvent(improved), Is.True);
            Advance(s, SimClock.DayStartMinute + 60);
            Greet(s);
            Assert.That(s.HouseEvent.tickets, Is.EqualTo(2));
            Assert.That(s.MiscIncomeToday, Is.EqualTo(46));
            var late = Hotel();
            Advance(late, SimClock.DayEndMinute - 59);
            Assert.That(late.TryOpenEvent(late.QuoteEvent(HouseVenue.Piano,false)), Is.False);
        }

        [Test]
        public void BetterCapacityAndRegularsRequireDistinctReopeningsAndBothVenues()
        {
            var s = Hotel();
            Assert.That(s.EventCapacity, Is.EqualTo(4));
            int[] target = {1,4,8,16};
            for (int i = 0; i < target.Length; i++)
            {
                Assert.That(s.NextSeatTarget, Is.EqualTo(target[i]));
                for (int n = 0; n < target[i]; n++) s.Journey.RestoreRoom(209 + n);
                Assert.That(s.EventCapacity, Is.EqualTo(5 + i));
            }
            Assert.That(s.NextSeatTarget, Is.Zero);
            s.HouseEvent.lifetimeTickets = 12;
            s.HouseEvent.venuesPlayed = 1;
            Assert.That(s.HouseEvent.HasRegulars, Is.False);
            var before = s.QuoteEvent(HouseVenue.Piano, false);
            Assert.That(s.TryOpenEvent(before), Is.True);
            Assert.That(s.HouseEvent.HasRegulars, Is.True);
            Advance(s, 560);
            Assert.That(s.HouseEvent.tickets, Is.EqualTo(before.tickets));
            var save = s.Journey.Capture();
            s.HouseEvent.lifetimeTickets++;
            Assert.That(save.houseEvent.lifetimeTickets, Is.EqualTo(13));
        }

        [Test]
        public void LossMustBeCoveredAndAnOldSaveHasNoPhantomShow()
        {
            var s = Hotel();
            s.Journey.Restore(new HotelJourneyState { houseEvent = null });
            Assert.That(s.HouseEvent.tickets, Is.Zero);
            var q = s.QuoteEvent(HouseVenue.Piano, false);
            Assert.That(q.Margin, Is.EqualTo(-22));
            s.TrySpendCash(s.Cash);
            Assert.That(s.TryOpenEvent(q), Is.False);
            Assert.That(s.HasEventToday, Is.False);
        }
    }
}
