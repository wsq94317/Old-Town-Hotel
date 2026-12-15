using System.Linq;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class RoomInvestmentTest
    {
        private static HotelSim Inn()
        {
            var rooms = Enumerable.Range(201,10).Select(n => new RoomDefinition(n,1,1,
                Room2DRoomCategory.Single,RoomTier.Old,n <= 206 ? RoomSimState.Ready : RoomSimState.Ruined)).ToArray();
            var sim = new HotelSim(new RoomLedger(rooms),new StaffRoster(),RoomRateTable.Default,
                DemandConfig.Default,2450,20260720,scale: HotelScale.LaneInn);
            sim.FurnishInheritedRooms();
            sim.Materials.Add(6);
            sim.RefreshCapacityForHorizon();
            return sim;
        }

        [Test]
        public void SameRateFullUpgradeAndRepairHaveDifferentBreakevenPoints()
        {
            var sim = Inn();
            var restore = sim.ReviewRoomWork(207, RoomTier.Old, 1);
            Assert.That(restore.upliftOnly, Is.False);
            Assert.That(restore.AverageRate, Is.EqualTo(83));
            Assert.That(restore.NetPerSale, Is.EqualTo(69));
            Assert.That(restore.SalesToCover(1680), Is.EqualTo(25));
            var up = sim.ReviewRoomWork(207,RoomTier.Better,1);
            Assert.That(up.start, Is.EqualTo(2));
            Assert.That(up.LastDay, Is.EqualTo(8));
            Assert.That(up.AverageRate, Is.EqualTo(229));
            Assert.That(up.NetPerSale, Is.EqualTo(188));
            Assert.That(up.SalesToCover(1680), Is.EqualTo(9));
            var basic = sim.ReviewRoomWork(201,RoomTier.Basic,1);
            Assert.That(basic.GainPerSale, Is.EqualTo(43));
            Assert.That(basic.SalesToCover(460), Is.EqualTo(11));
            var retained = sim.ReviewRoomWork(201,RoomTier.Old,2);
            Assert.That(retained.GainPerSale, Is.Zero);
            Assert.That(retained.SalesToCover(210), Is.Null);
            Assert.That(retained.SalesToCover(0), Is.Zero);
            sim.Rooms.SetState(201,RoomSimState.Blocked);
            Assert.That(sim.ReviewRoomWork(201,RoomTier.Old,2).SalesToCover(210), Is.EqualTo(4));
        }

        [Test]
        public void ConfirmedRoomNightsStaySeparateFromThePriceScenario()
        {
            var sim = Inn();
            sim.Calendar.Reserve(1,1,RoomTier.Old);
            sim.Calendar.Reserve(2,2,RoomTier.Old);
            sim.Calendar.Reserve(3,3,RoomTier.Basic);
            sim.Calendar.Reserve(9,2,RoomTier.Old);
            sim.Calendar.Reserve(12,1,RoomTier.Basic);
            var basic = sim.ReviewInvestment(RoomTier.Basic,2);
            Assert.That(basic.start, Is.EqualTo(3));
            Assert.That(basic.LastDay, Is.EqualTo(9));
            Assert.That(basic.capacity, Is.EqualTo(42));
            Assert.That(basic.booked, Is.EqualTo(5));
            Assert.That(basic.sameBand, Is.EqualTo(3));
            Assert.That(basic.sameCapacity, Is.Zero);
            var better = sim.ReviewInvestment(RoomTier.Better,2);
            Assert.That(better.sameBand, Is.Zero);
            Assert.That(better.SalesToCover(1680), Is.EqualTo(9));
        }

        [Test]
        public void PaymentQuoteIgnoresRemainingArrivalsButRespectsFutureOverrides()
        {
            var sim = Inn();
            sim.BeginDay();
            int cash = sim.Cash;
            var before = sim.ReviewInvestment(RoomTier.Old);
            int held = sim.Bookings.All.Sum(b => b.lockedPrice);
            sim.Clock.JumpTo(1,SimClock.DayEndMinute-1);
            sim.Pricing.SetOverride(1,PriceTemplate.Squeeze);
            Assert.That(sim.ReviewInvestment(RoomTier.Old), Is.EqualTo(before));
            sim.Pricing.SetOverride(4,PriceTemplate.Clearance);
            var revised = sim.ReviewInvestment(RoomTier.Old);
            Assert.That(revised.AverageRate, Is.LessThan(before.AverageRate));
            Assert.That(revised.sameBand, Is.EqualTo(before.sameBand));
            Assert.That(sim.Bookings.All.Sum(b => b.lockedPrice), Is.EqualTo(held));
            Assert.That(sim.Cash, Is.EqualTo(cash));
            Assert.That(sim.Renovations.RoomsUnderRenovation, Is.Zero);
        }

        [Test]
        public void MixedFloorCountsTheReopeningAndOnlyTheUpliftOnOperatingRooms()
        {
            var sim = Inn();
            sim.Rooms.SetState(201, RoomSimState.Blocked);
            var order = sim.PlanRenovation(1,2,RenovationPlanKind.Standard);
            Assert.That(order.numbers, Is.EquivalentTo(new[] { 201,202 }));
            var keep = sim.ReviewFloorWork(order,false,out int oldGain);
            Assert.That(oldGain, Is.EqualTo(69));
            var raise = sim.ReviewFloorWork(order,true,out int newGain);
            Assert.That(newGain, Is.GreaterThan(oldGain));
            Assert.That(raise.Value, Is.LessThan(keep.Value));
            sim.Rooms.SetState(202, RoomSimState.Occupied);
            Assert.That(sim.ReviewFloorWork(order,true,out int stale), Is.Null);
            Assert.That(stale, Is.Zero);
            Assert.That(sim.Cash, Is.EqualTo(2450));
        }

        [Test]
        public void NeverDividesByZeroOrRoundsAFreeNightUpToOne()
        {
            var sim = Inn();
            sim.CommissionRate = 1f;
            var room = sim.ReviewInvestment(RoomTier.Basic);
            Assert.That(room.NetPerSale, Is.Zero);
            Assert.That(room.SalesToCover(1), Is.Null);
            Assert.That(room.SalesToCover(0), Is.Zero);
        }
    }
}
