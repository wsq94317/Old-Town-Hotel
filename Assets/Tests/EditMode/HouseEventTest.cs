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

        private ServiceCall Letter(HotelSim s) => new ServiceCall { id="influencer", received=true,
            day=s.Clock.CurrentDay, minute=s.Clock.CurrentMinute };

        private static void NewDay(HotelSim s)
        {
            Advance(s,SimClock.DayEndMinute);
            s.SettleDay();
            s.Clock.BeginNextDay();
            s.BeginDay();
        }

        [Test]
        public void WriterNeverCreatesBookingsOrSellsPastCapacity()
        {
            var s=Hotel();
            var offer=s.QuoteEvent(HouseVenue.GardenTea,false);
            var call=Letter(s);
            Assert.That(s.TryHostWriter(call));
            Assert.That(s.TryHostWriter(call),Is.False);
            Assert.That(s.Cash,Is.EqualTo(1950));
            Assert.That(s.MiscIncomeToday,Is.Zero);
            Assert.That(s.ActiveStayCount,Is.Zero);
            Assert.That(s.TryOpenEvent(offer),Is.False);
            var full=s.QuoteEvent(HouseVenue.GardenTea,false);
            Assert.That(full.readers,Is.EqualTo(1));
            Assert.That(full.Margin-offer.Margin,Is.EqualTo(14));
            var premium=s.QuoteEvent(HouseVenue.GardenTea,true);
            Assert.That(premium.readers,Is.EqualTo(3));
            Assert.That(premium.tickets,Is.EqualTo(4));
            Assert.That(premium.Margin,Is.EqualTo(70));
            Assert.That(s.TryOpenEvent(premium));
            Assert.That(s.PendingFeature,Is.Zero);
            Assert.That(s.TryHostWriter(call),Is.False);
            Assert.That(s.MiscIncomeToday,Is.EqualTo(92));
            Assert.That(s.EventFeeToday,Is.EqualTo(22));
            NewDay(s);
            Assert.That(s.Safebox.Balance,Is.EqualTo(70));
            var repeat=s.QuoteEvent(HouseVenue.Piano,false);
            Assert.That(repeat.readers,Is.Zero);
            Assert.That(s.TryOpenEvent(repeat));
            Assert.That(s.PendingFeature,Is.Zero);
        }

        [Test]
        public void CompareFirstThenKeepTodaysAudienceAndInviteReadersTomorrow()
        {
            var s=Hotel(1);
            // Existing customer on a normal stay leaves no room for extra
            // standard tea sales. The premium tea price still has empty seats.
            Advance(s,900);
            var baseCase=s.BestProgram(false);
            var withAds=s.BestProgram(true);
            Assert.That(s.PendingFeature,Is.Zero);
            Assert.That(s.TryOpenEvent(withAds),Is.False);
            Assert.That(s.CanReserveReaders,Is.False);
            Assert.That(s.TryHostWriter(Letter(s)));
            Assert.That(s.CanReserveReaders);
            var held=s.QuoteEvent(baseCase.venue,baseCase.premium,true);
            Assert.That(held.Margin,Is.EqualTo(baseCase.Margin));
            Assert.That(held.readers,Is.Zero);
            Assert.That(s.PendingFeature,Is.EqualTo(1));
            Assert.That(s.TryOpenEvent(held));
            Assert.That(s.PendingFeature,Is.EqualTo(1));
            Assert.That(s.HouseEvent.usedFeatureDay,Is.Zero);
            Assert.That(s.TryHostWriter(Letter(s)),Is.False);
            NewDay(s);
            var state=new SimState();
            s.CaptureTo(state);
            var loaded=Hotel();
            loaded.RestoreFrom(state);
            Assert.That(loaded.CanReserveReaders,Is.False);
            var quote=loaded.QuoteEvent(HouseVenue.Piano,true,true);
            Assert.That(quote.reserveReaders,Is.False);
            Assert.That(quote.featureDay,Is.EqualTo(1));
            Assert.That(quote.readers,Is.EqualTo(3));
            Assert.That(loaded.TryOpenEvent(quote));
            Assert.That(loaded.EventSalesToday,Is.EqualTo(144));
            Assert.That(loaded.PendingFeature,Is.Zero);
        }

        [Test]
        public void ExistingShowDoesNotTakeAnAdRetroactivelyAndUnusedReadersExpire()
        {
            var s=Hotel();
            Assert.That(s.TryOpenEvent(s.QuoteEvent(HouseVenue.GardenTea,false)));
            Assert.That(s.TryHostWriter(Letter(s)));
            Assert.That(s.HouseEvent.readers,Is.Zero);
            Assert.That(s.EventSalesToday,Is.EqualTo(42));
            NewDay(s);
            var state=new SimState();
            s.CaptureTo(state);
            var loaded=Hotel();
            loaded.RestoreFrom(state);
            var q=loaded.QuoteEvent(HouseVenue.Piano,true);
            Assert.That(q.readers,Is.EqualTo(3));
            Assert.That(q.tickets,Is.EqualTo(4));
            Assert.That(loaded.TryHostWriter(Letter(loaded)),Is.False);
            Assert.That(loaded.TryOpenEvent(q));
            Assert.That(loaded.HouseEvent.usedFeatureDay,Is.EqualTo(1));
            Assert.That(loaded.EventSalesToday,Is.EqualTo(144));
            Assert.That(loaded.PendingFeature,Is.Zero);
            Assert.That(loaded.TryHostWriter(Letter(loaded)));
            Assert.That(loaded.PendingFeature,Is.EqualTo(2));
            Assert.That(loaded.HouseEvent.usedFeatureDay,Is.EqualTo(1));
            NewDay(s);
            Assert.That(s.PendingFeature,Is.Zero);
            Assert.That(s.QuoteEvent(HouseVenue.Piano,true).readers,Is.Zero);
        }

        [Test]
        public void FullRoomRefusesOutdatedAdTermsAndNoSecondRewardAfterReload()
        {
            var s=Hotel(2);
            Greet(s);
            var old=s.QuoteEvent(HouseVenue.GardenTea,false);
            Assert.That(old.tickets,Is.EqualTo(4));
            Assert.That(s.TryHostWriter(Letter(s)));
            Assert.That(s.TryOpenEvent(old),Is.False);
            var q=s.QuoteEvent(HouseVenue.GardenTea,false);
            Assert.That(q.readers,Is.Zero);
            Assert.That(s.TryOpenEvent(q));
            Assert.That(s.PendingFeature,Is.Zero);
            var state=new SimState();
            s.CaptureTo(state);
            var loaded=Hotel();
            loaded.RestoreFrom(state);
            Assert.That(loaded.PendingFeature,Is.Zero);
            Assert.That(loaded.TryHostWriter(Letter(loaded)),Is.False);
            Assert.That(loaded.EventSalesToday,Is.EqualTo(56));
            Assert.That(loaded.HouseEvent.readers,Is.Zero);
        }

        [Test]
        public void AdsRequireAFundedLiveWriterAndSellRemainingSeatsDuringTheShow()
        {
            var s=Hotel(2);
            var letter=Letter(s);
            letter.received=false;
            Assert.That(s.TryHostWriter(letter),Is.False);
            letter=Letter(s);
            Advance(s,letter.Deadline);
            Assert.That(s.TryHostWriter(letter),Is.False);
            s.Journey.RestoreRoom(209);
            Assert.That(s.TryHostWriter(Letter(s)));
            var q=s.QuoteEvent(HouseVenue.GardenTea,true);
            Assert.That(s.TryOpenEvent(q));
            Assert.That(s.HouseEvent.readers,Is.EqualTo(3));
            Greet(s);
            Greet(s);
            Assert.That(s.HouseEvent.tickets,Is.EqualTo(5));
            Assert.That(s.EventSalesToday,Is.EqualTo(115));
            Assert.That(s.HouseEvent.soldOutCount,Is.EqualTo(1));
            s=Hotel();
            s.TrySpendCash(s.Cash-49);
            Assert.That(s.TryHostWriter(Letter(s)),Is.False);
            Assert.That(s.Cash,Is.EqualTo(49));
            Assert.That(s.PendingFeature,Is.Zero);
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
        public void LastReferralEarnsTheRegularButThatTicketWaitsUntilNextShow()
        {
            var s = Hotel(1);
            s.HouseEvent.venuesPlayed = 2;
            s.HouseEvent.lifetimeTickets = 8;
            var first = s.QuoteEvent(HouseVenue.GardenTea,false);
            Assert.That(s.HouseEvent.WillEarnRegulars(first),Is.False);
            Assert.That(s.TryOpenEvent(first), Is.True);
            Assert.That(s.HouseEvent.HasRegulars,Is.False);
            Greet(s);
            Assert.That(s.HouseEvent.EarnedThisShow,Is.True);
            Assert.That(s.HouseEvent.regularTicket,Is.False);
            Assert.That(s.HouseEvent.lifetimeTickets,Is.EqualTo(12));
            Assert.That(s.EventSalesToday,Is.EqualTo(56));
            NewDay(s);
            var quiet = s.QuoteEvent(HouseVenue.GardenTea,true);
            Assert.That(quiet.locals,Is.EqualTo(1));
            Assert.That(quiet.regularTicket,Is.True);
            Assert.That(s.TryOpenEvent(quiet),Is.True);
            var saved = new SimState();
            s.CaptureTo(saved);
            var reopened = Hotel();
            reopened.RestoreFrom(saved);
            Assert.That(reopened.HouseEvent.regularTicket,Is.True);
            Assert.That(reopened.HouseEvent.EarnedThisShow,Is.False);
            Assert.That(reopened.HouseEvent.regularsEarnedDay, Is.EqualTo(1));
            Assert.That(reopened.EventSalesToday,Is.EqualTo(quiet.Gross));
        }

        [Test]
        public void RestoredRegularCanFillAnyTicketButCannotOverbookOrRewriteAnOldReceipt()
        {
            var s = Hotel(1);
            s.HouseEvent.venuesPlayed = 2;
            s.HouseEvent.lifetimeTickets = 9;
            Assert.That(s.HouseEvent.WillEarnRegulars(s.QuoteEvent(HouseVenue.GardenTea,false)),Is.True);
            Assert.That(s.HouseEvent.WillEarnRegulars(s.QuoteEvent(HouseVenue.Piano,false)),Is.False);
            Assert.That(s.HouseEvent.regularsEarnedDay, Is.Zero);
            Greet(s);
            var before = s.QuoteEvent(HouseVenue.GardenTea,false);
            s.HouseEvent.lifetimeTickets = 12;
            s.HouseEvent.venuesPlayed = 3;
            Assert.That(s.TryOpenEvent(before),Is.False);
            Assert.That(s.QuoteEvent(HouseVenue.Piano,true).tickets,Is.EqualTo(1));
            Assert.That(s.QuoteEvent(HouseVenue.Piano,false).tickets,Is.EqualTo(2));
            var full = s.QuoteEvent(HouseVenue.GardenTea,false);
            Assert.That(full.locals,Is.EqualTo(4));
            Assert.That(full.tickets,Is.EqualTo(4));
            Assert.That(s.TryOpenEvent(full),Is.True);
            Assert.That(s.EventSalesToday,Is.EqualTo(56));
            Assert.That(s.HouseEvent.regularsEarnedDay,Is.Zero);
            Assert.That(s.HouseEvent.EarnedThisShow,Is.False);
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
