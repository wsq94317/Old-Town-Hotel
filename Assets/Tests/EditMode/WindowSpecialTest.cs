using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class WindowSpecialTest
    {
        private static HotelSim Build()
        {
            var rooms = Enumerable.Range(201,10).Select(n => new RoomDefinition(n,1,1,
                Room2DRoomCategory.Single,RoomTier.Old,n <= 206 ? RoomSimState.Ready : RoomSimState.Ruined)).ToArray();
            var crew = new StaffRoster();
            crew.Register(new StaffMember(StaffRole.Reception, "Jin", 50));
            crew.Register(new StaffMember(StaffRole.Inspector, "Pat", 55));
            var sim = new HotelSim(new RoomLedger(rooms),crew,RoomRateTable.Default,
                DemandConfig.Default,5000,20260720,scale:HotelScale.LaneInn);
            sim.FurnishInheritedRooms();
            sim.Materials.Add(10);
            return sim;
        }

        private static HotelSim Shift(int guests = 1, bool clean = true)
        {
            var sim = Build();
            Assert.That(sim.TryStartReclaim(ReclaimPlanKind.FullFit,new[] {207},out _,true), Is.True);
            sim.Clock.JumpTo(1,SimClock.DayEndMinute);
            sim.SettleDay();
            sim.Clock.BeginNextDay();
            sim.BeginDay();
            if (clean) sim.Rooms.SetState(207,RoomSimState.Ready);
            Assert.That(sim.Rooms.At(207).tier, Is.EqualTo(RoomTier.Better));
            var save = new SimState();
            sim.CaptureTo(save);
            var c = save.runtime;
            c.pending.Clear();
            c.planned = c.released = c.walkInArrivals = guests;
            c.reservationArrivals = 0;
            c.desk.AddRange(Enumerable.Repeat(0,guests));
            sim.RestoreFrom(save);
            return sim;
        }

        private static WindowSpecial Post(HotelSim sim)
        {
            Assert.That(sim.QuoteSpecial(207, out var card), Is.True);
            Assert.That(sim.TryPostSpecial(card), Is.True);
            Assert.That(sim.TryPostSpecial(card), Is.False);
            return card;
        }

        private static HotelSim Reload(HotelSim sim)
        {
            var state = new SimState();
            sim.CaptureTo(state);
            var next = Build();
            next.RestoreFrom(state);
            return next;
        }

        private static void Advance(HotelSim sim, int minutes = 45)
        {
            sim.Clock.FastForwardTo(sim.Clock.CurrentMinute + minutes);
            while (sim.Clock.TryConsumeTick()) sim.StepMinute();
        }

        [Test]
        public void PreviewKeepsOneSuiteInStockAndLeavesTheRealGuestsUntouched()
        {
            var sim = Shift(4);
            var control = Shift(4);
            int first = sim.PreviewTonight().WalkInChange;
            Assert.That(first, Is.GreaterThan(0), "some walk-ins will want the new room");
            for (int i = 0; i < 80; i++)
            {
                var quote = sim.PreviewTonight();
                Assert.That(quote.WalkIns, Is.EqualTo(4));
                Assert.That(quote.WalkInChange, Is.EqualTo(first));
                Assert.That(quote.PossibleRates, Is.EqualTo(4 * 80));
                Assert.That(quote.AdditionalSales - quote.PossibleSupper,
                    Is.LessThanOrEqualTo((220 + 3 * 80) * ReputationLedger.MaxSatisfaction + 2));
                Assert.That(quote.TotalFees, Is.Zero);
                Assert.That(quote.NextBill.room, Is.Zero);
            }
            Assert.That(sim.DeskQueueLength, Is.EqualTo(4));
            Assert.That(sim.ActiveStayCount, Is.Zero);
            Advance(sim, 90);
            Advance(control, 90);
            Assert.That(sim.ActiveStayCount, Is.EqualTo(4));
            foreach (int n in Enumerable.Range(201, 7))
            {
                Assert.That(sim.TryGetActiveStay(n, out var a), Is.EqualTo(control.TryGetActiveStay(n, out var b)));
                Assert.That(a.segment, Is.EqualTo(b.segment));
                Assert.That(a.nightlyRate, Is.EqualTo(b.nightlyRate));
                Assert.That(a.waitMinutes, Is.EqualTo(b.waitMinutes));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void PreviewPicksTheSameKeyAsTheDeskBeforeSellingTheRemainingRooms(bool advertise)
        {
            var sim = Shift();
            var booking = sim.Bookings.Add(BookingChannels.DirectId,2,1,RoomTier.Old,80,GuestSegment.Vip,1);
            var save = new SimState();
            sim.CaptureTo(save);
            save.runtime.planned = save.runtime.released = 2;
            save.runtime.reservationArrivals = 1;
            save.runtime.desk.Insert(0,booking.id);
            sim.RestoreFrom(save);
            if (advertise) Post(sim);
            var forecast = sim.PreviewTonight();
            Assert.That(forecast.NextBill.locked, Is.EqualTo(80));
            Assert.That(forecast.SpecialRoom, Is.EqualTo(advertise ? 207 : 0));
            Advance(sim);
            Assert.That(sim.TryGetActiveStay(forecast.NextBill.room, out var served), Is.True);
            Assert.That(served.reservationId, Is.EqualTo(booking.id));
            Assert.That(sim.Special.sold, Is.EqualTo(advertise));
            Assert.That(sim.ArrivalsCheckedInToday, Is.EqualTo(2));
        }

        [Test]
        public void DiscountUsesOneExistingWalkInAndOnlyPaysAtClose()
        {
            var sim = Shift(2);
            int planned = sim.ArrivalsPlannedToday;
            int cash = sim.Cash;
            int safe = sim.Safebox.Balance;
            int bookings = sim.Bookings.Count;
            var card = Post(sim);
            Assert.That(card.listed, Is.EqualTo(220));
            Assert.That(card.price, Is.EqualTo(187));
            Assert.That(sim.ReadSpecialStatus(), Is.EqualTo(SpecialStatus.OnBoard));
            Assert.That(sim.NextWalkInMinute(), Is.EqualTo(480));
            Assert.That(sim.RemainingWalkIns, Is.EqualTo(2));
            var view = sim.PreviewTonight();
            Assert.That(view.SpecialRoom, Is.EqualTo(207));
            Assert.That(view.SpecialPrice, Is.EqualTo(187));
            Assert.That(view.PossibleRates, Is.EqualTo(187 + 80));
            Assert.That(sim.Bookings.Count, Is.EqualTo(bookings));
            Assert.That(sim.ArrivalsPlannedToday, Is.EqualTo(planned));
            Assert.That(sim.Cash, Is.EqualTo(cash));
            Assert.That(sim.Safebox.Balance, Is.EqualTo(safe));

            var loaded = Reload(sim);
            Assert.That(loaded.Special, Is.EqualTo(card));
            Advance(loaded);
            Assert.That(loaded.ReadSpecialStatus(), Is.EqualTo(SpecialStatus.Sold));
            Assert.That(loaded.ArrivalsCheckedInToday, Is.EqualTo(2));
            Assert.That(loaded.Bookings.Count, Is.EqualTo(bookings));
            Assert.That(loaded.PreviewRoomBill(207, out var bill), Is.True);
            Assert.That(bill.specialListPrice, Is.EqualTo(220));
            Assert.That(bill.locked, Is.EqualTo(187));
            Assert.That(bill.commission, Is.Zero);
            Assert.That(loaded.RoomIncomeToday, Is.Zero);
            Assert.That(loaded.Safebox.Balance, Is.EqualTo(safe));
            Assert.That(loaded.WithdrawSpecial(card), Is.False);
            var checkout = Reload(loaded);
            Assert.That(checkout.ReadSpecialStatus(), Is.EqualTo(SpecialStatus.Sold));
            Assert.That(checkout.TryPostSpecial(card), Is.False);
            checkout.Clock.JumpTo(2,SimClock.DayEndMinute);
            checkout.SettleDay();
            Assert.That(checkout.LastRoomBills.Single(b => b.room == 207), Is.EqualTo(bill));
            Assert.That(checkout.LastRoomBills.Count(b => b.specialListPrice != 0), Is.EqualTo(1));
            Assert.That(checkout.LastRoomBills.Sum(b => b.paid), Is.EqualTo(checkout.RoomIncomeToday));
            checkout.Clock.BeginNextDay();
            var morning = Reload(checkout);
            Assert.That(morning.ReadSpecialStatus(), Is.EqualTo(SpecialStatus.Sold));
            morning.BeginDay();
            Assert.That(morning.ReadSpecialStatus(), Is.EqualTo(SpecialStatus.None));
        }

        [TestCase(RoomTier.Old, 80)]
        [TestCase(RoomTier.Basic, 120)]
        [TestCase(RoomTier.Better, 187)]
        public void EachListingShowsTheFinalQuoteAndEconomyStopsAfterOneSale(RoomTier tier, int price)
        {
            var sim = Shift();
            sim.SetPriceBand(207,tier);
            var card = Post(sim);
            Assert.That(card.price, Is.EqualTo(price));
            Advance(sim);
            Assert.That(sim.TryGetActiveStay(207, out var guest), Is.True);
            Assert.That(guest.nightlyRate, Is.EqualTo(price));
            sim.Clock.JumpTo(2,SimClock.DayEndMinute);
            sim.SettleDay();
            Assert.That(sim.ReceiptsFor(207).nights, Is.EqualTo(1));
            sim.Clock.BeginNextDay();
            sim.BeginDay();
            sim.Rooms.SetState(207, RoomSimState.Ready);
            Assert.That(sim.RemainingWalkIns, Is.GreaterThan(0));
            Assert.That(sim.QuoteSpecial(207, out _), Is.EqualTo(tier != RoomTier.Old));
        }

        [Test]
        public void OvernightDeskDoesNotSellAnExpiredWindowPrice()
        {
            var sim = Shift();
            sim.Staff.Register(new StaffMember(StaffRole.Reception, "Night", 50));
            sim.Shifts.SetNightCount(StaffRole.Reception,1);
            sim.Shifts.ApplyTo(sim.Staff);
            Post(sim);
            sim.Clock.JumpTo(2,SimClock.DayEndMinute);
            sim.SettleDay();
            Assert.That(sim.NightCheckInsToday, Is.EqualTo(1));
            Assert.That(sim.ReadSpecialStatus(), Is.EqualTo(SpecialStatus.Closed));
            Assert.That(sim.RoomIncomeToday, Is.Zero);
            for (int n = 201; n <= 207; ++n)
                if (sim.TryGetActiveStay(n,out var guest)) Assert.That(guest.specialListPrice, Is.Zero);
        }

        [Test]
        public void NoGuestsOrAnUnqualifiedRoomCannotCreateFreeDemand()
        {
            var noOne = Shift(0);
            Assert.That(noOne.NextWalkInMinute(), Is.EqualTo(-1));
            Assert.That(noOne.QuoteSpecial(207, out _), Is.False);
            var sim = Shift();
            Assert.That(sim.QuoteSpecial(201, out _), Is.False);
            sim.SetPriceBand(201, RoomTier.Better);
            Assert.That(sim.QuoteSpecial(201, out _), Is.False);
            var list = new List<WindowSpecial>();
            sim.ReadSpecials(list);
            Assert.That(list.Select(c => c.room), Is.EquivalentTo(new[] {207}));
            var q = list[0];
            q.price = 1;
            Assert.That(sim.TryPostSpecial(q), Is.False);
            sim.Pricing.SetOverride(2,PriceTemplate.Squeeze);
            Assert.That(sim.TryPostSpecial(list[0]), Is.False);
        }

        [Test]
        public void ReadyTimeDeterminesWhetherTheWindowPriceCanEnterTheForecast()
        {
            var sim = Shift(clean:false);
            Post(sim);
            Assert.That(sim.ReadSpecialStatus(), Is.EqualTo(SpecialStatus.Turnover));
            var early = sim.PreviewTonight(new[] { new RoomOpening(207,481,482) });
            var late = sim.PreviewTonight(new[] { new RoomOpening(207,481,540) });
            Assert.That(early.SpecialRoom, Is.EqualTo(207));
            Assert.That(late.SpecialRoom, Is.Zero);
            Assert.That(late.PossibleRates, Is.EqualTo(80));
            Advance(sim);
            Assert.That(sim.HasActiveStay(207), Is.False);
            Assert.That(sim.ReadSpecialStatus(), Is.EqualTo(SpecialStatus.NoWalkIns));
            Assert.That(sim.ArrivalsCheckedInToday, Is.EqualTo(1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AnAdvertisedUpgradeCanWaitOnlyWhenTheBookedBandIsReady(bool alternate)
        {
            var sim = Shift();
            if (!alternate)
                for (int i = 201; i <= 206; ++i) sim.Rooms.SetState(i,RoomSimState.Dirty);
            var booking = sim.Bookings.Add(BookingChannels.PlatformBId,2,1,RoomTier.Old,80,GuestSegment.Vip,1);
            var save = new SimState();
            sim.CaptureTo(save);
            save.runtime.planned = save.runtime.released = 2;
            save.runtime.reservationArrivals = 1;
            save.runtime.desk.Insert(0,booking.id);
            sim.RestoreFrom(save);
            Post(sim);
            Advance(sim);
            Assert.That(sim.TryGetActiveStay(207,out var stay), Is.True);
            Assert.That(stay.reservationId, Is.EqualTo(alternate ? 0 : booking.id));
            Assert.That(stay.nightlyRate, Is.EqualTo(alternate ? 187 : 80));
            Assert.That(sim.Special.sold, Is.EqualTo(alternate));
            Assert.That(sim.ArrivalsCheckedInToday, Is.EqualTo(alternate ? 2 : 1));
            Assert.That(sim.PendingOverbookings.Count, Is.Zero);
        }

        [Test]
        public void AnExistingBookingTakesPriorityAndPaysItsOwnRate()
        {
            var sim = Shift();
            var booking = sim.Bookings.Add(BookingChannels.PlatformBId,2,1,RoomTier.Better,170,GuestSegment.Business,1);
            var save = new SimState();
            sim.CaptureTo(save);
            save.runtime.planned = save.runtime.released = 2;
            save.runtime.reservationArrivals = 1;
            save.runtime.desk.Insert(0,booking.id);
            sim.RestoreFrom(save);
            Post(sim);
            var forecast = sim.PreviewTonight();
            Assert.That(forecast.SpecialRoom, Is.Zero);
            Assert.That(forecast.PossibleRates, Is.EqualTo(170+80));
            Advance(sim);
            Assert.That(sim.TryGetActiveStay(207,out var stay), Is.True);
            Assert.That(stay.reservationId, Is.EqualTo(booking.id));
            Assert.That(stay.nightlyRate, Is.EqualTo(170));
            Assert.That(stay.specialListPrice, Is.Zero);
            Assert.That(sim.Special.sold, Is.False);
        }

        [Test]
        public void WithdrawalAndQuoteChangesNeverDisturbTheOriginalQueue()
        {
            var sim = Shift();
            var preview = sim.PreviewTonight();
            var card = Post(sim);
            Assert.That(sim.WithdrawSpecial(card), Is.True);
            Assert.That(sim.WithdrawSpecial(card), Is.False);
            Assert.That(sim.PreviewTonight(), Is.EqualTo(preview));
            Post(sim);
            sim.SetPriceBand(207,RoomTier.Basic);
            Assert.That(sim.ReadSpecialStatus(), Is.EqualTo(SpecialStatus.Unavailable));
            Assert.That(sim.PreviewTonight().SpecialRoom, Is.Zero);
            Advance(sim);
            Assert.That(sim.Special.sold, Is.False);
            Assert.That(sim.ArrivalsCheckedInToday, Is.EqualTo(1));
        }

        [Test]
        public void OnlyTheListedRateCanSurviveADamagedOrExpiredCard()
        {
            var sim = Shift();
            Post(sim);
            var save = new SimState();
            sim.CaptureTo(save);
            save.runtime.special.price = 4000;
            sim.RestoreFrom(save);
            Assert.That(sim.ReadSpecialStatus(), Is.EqualTo(SpecialStatus.None));
            Assert.That(sim.RemainingWalkIns, Is.EqualTo(1));
            Post(sim);
            sim.Clock.JumpTo(2,SimClock.DayEndMinute);
            Assert.That(sim.ReadSpecialStatus(), Is.EqualTo(SpecialStatus.Closed));
            Assert.That(sim.PreviewTonight().SpecialRoom, Is.Zero);
        }
    }
}
