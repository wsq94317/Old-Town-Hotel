using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class WelcomeWeekTest
    {
        private static HotelSim Inn(int seed = 20260720, HotelScale scale = HotelScale.LaneInn)
        {
            var rooms = new List<RoomDefinition>();
            for (int i = 0; i < 10; ++i)
                rooms.Add(new RoomDefinition(201+i, 1, 1, Room2DRoomCategory.Single,
                    RoomTier.Old, i >= 6 ? RoomSimState.Ruined : RoomSimState.Ready));
            var sim = new HotelSim(new RoomLedger(rooms), new StaffRoster(), RoomRateTable.Default,
                DemandConfig.Default, 2450, seed, scale: scale);
            sim.FurnishInheritedRooms();
            return sim;
        }

        [Test]
        public void OrdinaryWeekNeverSchedulesThreePremiumEnquiriesEvenOnTheWeekend()
        {
            bool hadVip = false, lateCluster = false;
            for (int i = 0; i < 150; ++i)
            {
                var sim = Inn(20261215+i);
                sim.BeginDay();
                for (int d = 1; d <= 14; ++d)
                {
                    int vip = sim.Bookings.ArrivalsFor(d).Count(b => b.segment == GuestSegment.Vip);
                    if (d <= 7)
                    {
                        Assert.That(vip, Is.LessThanOrEqualTo(1));
                        hadVip |= vip > 0;
                    }
                    else lateCluster |= vip > 1;
                }
            }
            Assert.That(hadVip && lateCluster, Is.True);
        }

        [Test]
        public void FixedOpeningSeedKeepsPricesChannelsNightsAndFirstDayGuests()
        {
            var inn = Inn();
            inn.BeginDay();
            var larger = Inn(scale: HotelScale.Townhouse);
            larger.BeginDay();
            Assert.That(inn.Bookings.All.Select(b => (b.id,b.arrivalDay,b.nights,b.channelId,b.lockedPrice,b.tier)),
                Is.EqualTo(larger.Bookings.All.Select(b => (b.id,b.arrivalDay,b.nights,b.channelId,b.lockedPrice,b.tier))));
            Assert.That(inn.Bookings.ArrivalsFor(1).Select(b => b.segment),
                Is.EqualTo(larger.Bookings.ArrivalsFor(1).Select(b => b.segment)));
            Assert.That(inn.Bookings.ArrivalsFor(2).Select(b => b.segment),
                Is.EquivalentTo(new[] { GuestSegment.Vip, GuestSegment.Business, GuestSegment.Budget }));
            Assert.That(larger.Bookings.ArrivalsFor(2).Count(b => b.segment == GuestSegment.Vip), Is.EqualTo(3));
        }

        [Test]
        public void HighRateStrategyAndExistingBookingsStayIntact()
        {
            bool cluster = false;
            for (int i = 0; i < 48; ++i)
            {
                var sim = Inn(20261215+i);
                sim.Pricing.DefaultTemplate = PriceTemplate.Squeeze;
                sim.BeginDay();
                cluster |= Enumerable.Range(1,7).Any(d =>
                    sim.Bookings.ArrivalsFor(d).Count(b => b.segment == GuestSegment.Vip) > 1);
            }
            Assert.That(cluster, Is.True);
            var old = Inn();
            old.BeginDay();
            foreach (var r in old.Bookings.ArrivalsFor(2)) r.segment = GuestSegment.Vip;
            var save = new SimState();
            old.CaptureTo(save);
            var load = Inn();
            load.RestoreFrom(save);
            Assert.That(load.Bookings.ArrivalsFor(2).Count(b => b.segment == GuestSegment.Vip), Is.EqualTo(3));
        }

        [TestCase(HotelScale.LaneInn, 10)]
        [TestCase(HotelScale.Townhouse, 5)]
        [TestCase(HotelScale.Courtyard, 5)]
        [TestCase(HotelScale.Grand, 5)]
        [TestCase(HotelScale.Classic, 5)]
        public void StaffedDeskHasAnExplicitGracePeriod(HotelScale size, int grace)
        {
            var sim = Inn(scale: size);
            Assert.That(sim.DeskGraceMinutes, Is.EqualTo(grace));
            Assert.That(DemandModel.WaitSatisfactionPenalty(GuestSegment.Business, grace, sim.DeskGraceMinutes), Is.Zero);
            Assert.That(DemandModel.WaitSatisfactionPenalty(GuestSegment.Business, grace+10, sim.DeskGraceMinutes),
                Is.EqualTo(.20f).Within(.0001f));
        }

        [Test]
        public void AFirstNightBillRetainsActualWaitAndHistoricalAllowance()
        {
            var sim = Inn();
            foreach (var n in new[] { 201, 202 }) sim.Rooms.SetState(n,RoomSimState.Occupied);
            var save = new SimState();
            sim.CaptureTo(save);
            foreach (var n in new[] { 201, 202 })
                save.runtime.stays.Add(new RuntimeStayEntry { room = n, stay = new HotelSim.Stay {
                    waitMinutes = n == 201 ? 10 : 20, nightsLeft = 1, band = RoomTier.Old,
                    segment = GuestSegment.Business, priceRatio = 1f, delivered = .075f, nightlyRate = 80
                } });
            sim.RestoreFrom(save);
            Assert.That(sim.PreviewRoomBill(201, out var prompt), Is.True);
            Assert.That(sim.PreviewRoomBill(202, out var late), Is.True);
            Assert.That(prompt.waitMinutes, Is.EqualTo(10));
            Assert.That(prompt.IncludedMinutes, Is.EqualTo(10));
            Assert.That(late.main, Is.EqualTo(ReputationCause.QueueWait));
            sim.Clock.JumpTo(1,SimClock.DayEndMinute);
            sim.SettleDay();
            Assert.That(sim.LastRoomBills, Is.EquivalentTo(new[] { prompt, late }));
            Assert.That(sim.Breakdown.TotalOf(ReputationCause.QueueWait), Is.EqualTo(-.2f).Within(.0001f));
            var first = new RoomNightBill { waitMinutes = 9 };
            Assert.That(first.IncludedMinutes, Is.EqualTo(5));
        }
    }
}
