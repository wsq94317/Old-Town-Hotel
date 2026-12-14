using System.Collections.Generic;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class FloorOrderTest
    {
        private static HotelSim Hotel(int cash = 3000)
        {
            var defs = new List<RoomDefinition>();
            for (int level = 1; level <= 2; ++level)
            for (int n = 1; n <= 50; ++n)
                defs.Add(new RoomDefinition((level+1)*100+n,level,level,Room2DRoomCategory.Single,RoomTier.Old,
                    level > 1 || n > 9 ? RoomSimState.Ruined : n == 2 || n == 5 ? RoomSimState.Blocked : RoomSimState.Ready));
            var sim = new HotelSim(new RoomLedger(defs),new StaffRoster(),RoomRateTable.Default,DemandConfig.Default,cash,147);
            sim.Journey.CheckIn();
            sim.Journey.Collect(80);
            sim.Journey.RestoreRoom(209);
            sim.Journey.State.firstSignatureStay = 201;
            sim.Journey.State.longestStreak = 3;
            return sim;
        }

        [Test]
        public void FiveMoreRoomsAreTwentyTripsWithoutCountingUnfinishedWorkAsOpen()
        {
            var sim = Hotel();
            Assert.That(sim.ExpansionGap,Is.EqualTo(5));
            var q = sim.PlanRestoration(1,sim.ExpansionGap);
            CollectionAssert.AreEqual(new[]{210,211,212,213,214},q.numbers);
            Assert.That(q.visits,Is.EqualTo(20));
            Assert.That(sim.Clearing.Count,Is.Zero);
            Assert.That(sim.TryPlaceFloorOrder(q),Is.True);
            Assert.That(sim.TryPlaceFloorOrder(q),Is.False);
            Assert.That(sim.ExpansionGap,Is.Zero);
            Assert.That(sim.Cash,Is.EqualTo(3000));
            Assert.That(sim.PendingOpenings,Is.EqualTo(5));
            Assert.That(sim.ServiceableRooms,Is.EqualTo(7));
            Assert.That(sim.MeetsCurrentTargets,Is.False);
            foreach (int n in q.numbers)
                Assert.That(sim.ApplyJunkClearingVisit(n,JunkClearingModel.WorkUnitsPerRoom),Is.True);
            Assert.That(sim.PendingOpenings,Is.Zero);
            Assert.That(sim.MeetsCurrentTargets,Is.True);
            Assert.That(sim.Rooms.SellableCount,Is.EqualTo(7));
        }

        [Test]
        public void ProjectsOnBothFloorsReduceGapOnceFaultsCloseNoExtraInventory()
        {
            var sim = Hotel(30000);
            Assert.That(sim.TryPlaceFloorOrder(sim.PlanRestoration(2,2,ReclaimPlanKind.Refit)),Is.True);
            var repair = sim.PlanRenovation(1,2,RenovationPlanKind.Economy);
            CollectionAssert.AreEqual(new[]{202,205},repair.numbers);
            Assert.That(repair.operating,Is.Zero);
            Assert.That(repair.newRefits,Is.EqualTo(2));
            Assert.That(sim.TryPlaceFloorOrder(repair),Is.True);
            Assert.That(sim.ExpansionGap,Is.EqualTo(1));
            Assert.That(sim.TryPlaceFloorOrder(sim.PlanRenovation(1,1,RenovationPlanKind.Standard)),Is.True);
            Assert.That(sim.ServiceableRooms,Is.EqualTo(6));
            Assert.That(sim.ExpansionGap,Is.EqualTo(1));
        }

        [Test]
        public void ReplacingOneRoomNeverSpendsOrSilentlyMovesOrderOntoAnotherRoom()
        {
            var sim = Hotel();
            var free = sim.PlanRestoration(1,5);
            var paid = sim.PlanRestoration(1,5,ReclaimPlanKind.PatchUp);
            Assert.That(sim.TryStartJunkClearing(211,out _),Is.True);
            Assert.That(sim.TryPlaceFloorOrder(paid),Is.False);
            Assert.That(sim.TryPlaceFloorOrder(free),Is.False);
            Assert.That(sim.Cash,Is.EqualTo(3000));
            Assert.That(sim.Materials.Stock,Is.Zero);
            Assert.That(sim.PendingOpenings,Is.EqualTo(1));
        }

        [Test]
        public void PriceIncludesOnlyMissingSuppliesAndDiscount()
        {
            var sim = Hotel();
            sim.Materials.Add(8);
            var q = sim.PlanRestoration(1,5,ReclaimPlanKind.PatchUp);
            Assert.That(q.buy, Is.EqualTo(2));
            Assert.That(q.labor+q.discount,Is.EqualTo(3000));
            Assert.That(q.total,Is.EqualTo(q.labor+90));
            Assert.That(sim.TryPlaceFloorOrder(q),Is.True);
            Assert.That(sim.TryPlaceFloorOrder(q),Is.False);
            Assert.That(sim.Cash,Is.EqualTo(3000-q.total));
            Assert.That(sim.Materials.Stock,Is.Zero);
            Assert.That(sim.Renovations.Active[0].daysRemaining,Is.EqualTo(q.days));
        }

        [TestCase(200,40)]
        [TestCase(3000,8)]
        public void CannotPartPayWhenCashOrStorageIsShort(int funds, int limit)
        {
            var sim = Hotel(funds);
            sim.Materials.Add(8);
            sim.Warehouse.SetCapacity(limit);
            Assert.That(sim.TryPlaceFloorOrder(sim.PlanRestoration(1,5,ReclaimPlanKind.PatchUp)),Is.False);
            Assert.That(sim.Cash,Is.EqualTo(funds));
            Assert.That(sim.Materials.Stock,Is.EqualTo(8));
            Assert.That(sim.PendingOpenings,Is.Zero);
        }

        [Test]
        public void OnlyFaultsAndActiveCleaningAreRespected()
        {
            var sim = Hotel(100000);
            sim.Rooms.SetState(201,RoomSimState.Occupied);
            sim.Rooms.SetState(203,RoomSimState.Cleaning);
            sim.Rooms.SetState(206,RoomSimState.Dirty);
            var faults = sim.PlanRenovation(1,50,RenovationPlanKind.Economy,true);
            CollectionAssert.AreEqual(new[]{202,205},faults.numbers);
            var q = sim.PlanRenovation(1,3,RenovationPlanKind.Economy);
            CollectionAssert.AreEqual(new[]{202,205,206},q.numbers);
            Assert.That(q.ready,Is.Zero);
            Assert.That(q.operating,Is.EqualTo(1));
            sim.Rooms.SetState(206,RoomSimState.Ready);
            Assert.That(sim.TryPlaceFloorOrder(q),Is.False);
            Assert.That(sim.Cash,Is.EqualTo(100000));
            Assert.That(sim.PlanRestoration(2,99).numbers.Count,Is.EqualTo(50));
        }
    }
}
