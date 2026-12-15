using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public sealed class HotelGrowthTest
    {
        private static HotelSim Hotel(HotelScale size, int opened = 6)
        {
            var defs = new List<RoomDefinition>();
            for (int i = 0; i < HotelGrowth.RoomCount(size); i++)
            {
                int n = HotelGrowth.RoomNumber(size, i);
                defs.Add(new RoomDefinition(n, n / 100 - 1, n / 100 - 1, Room2DRoomCategory.Single,
                    RoomTier.Old, i < opened ? RoomSimState.Ready : RoomSimState.Ruined));
            }
            return new HotelSim(new RoomLedger(defs), new StaffRoster(), RoomRateTable.Default,
                DemandConfig.Default, 1925, 93, scale: size);
        }

        [TestCase(HotelScale.LaneInn, 10, 2, 210)]
        [TestCase(HotelScale.Townhouse, 20, 3, 310)]
        [TestCase(HotelScale.Courtyard, 40, 5, 320)]
        [TestCase(HotelScale.Grand, 100, 7, 350)]
        [TestCase(HotelScale.Classic, 100, 7, 350)]
        public void EveryKeyHasOnePhysicalRoom(HotelScale scale, int count, int floors, int last)
        {
            Assert.That(HotelGrowth.Floors(scale), Is.EqualTo(floors));
            Assert.That(HotelGrowth.RoomCount(scale), Is.EqualTo(count));
            Assert.That(HotelGrowth.RoomNumber(scale, count - 1), Is.EqualTo(last));
            Assert.That(HotelGrowth.RoomNumber(scale, count), Is.Zero);
            Assert.That(HotelGrowth.RoomNumber(scale, -1), Is.Zero);
            var numbers = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                int n = HotelGrowth.RoomNumber(scale, i);
                Assert.That(HotelGrowth.Contains(scale, n), Is.True);
                Assert.That(numbers.Add(n), Is.True);
                Assert.That(HotelGrowth.Contains(HotelScale.Grand, n), Is.True);
            }
            Assert.That(HotelGrowth.Contains(scale, 200), Is.False);
            Assert.That(HotelGrowth.Contains(scale, 401), Is.False);
        }

        [TestCase(6, 1, false)]
        [TestCase(7, 1, false)]
        [TestCase(8, 1, true)]
        [TestCase(6, 2, true)]
        [TestCase(10, 10, true)]
        public void FirstInspectionRewardsOperatingOrRefittingWithoutSkippingTownhouse(int active, int renovated, bool passed)
        {
            var sim = Hotel(HotelScale.LaneInn, active);
            sim.Journey.CheckIn();
            sim.Journey.Collect(40);
            sim.Journey.RestoreRoom(201);
            sim.Journey.State.longestStreak = 3;
            for (int i = 0; i < renovated; i++) sim.Journey.RenovateRoom(201 + i);
            Assert.That(sim.MeetsCurrentTargets, Is.EqualTo(passed));
            Assert.That(sim.TryPrepareExpansion(HotelScale.Townhouse, out _), Is.False);
            sim.SettleDay();
            Assert.That(sim.CanClaimChapter, Is.EqualTo(passed));
            Assert.That(sim.CanExpandHotel, Is.False);
            Assert.That(sim.ClaimChapterUpgrade(1), Is.EqualTo(passed));
            Assert.That(sim.CanExpandHotel, Is.EqualTo(passed));
            Assert.That(sim.CanClaimChapter, Is.False);
            Assert.That(sim.ClaimChapterUpgrade(2), Is.False);
            Assert.That(sim.TryPrepareExpansion(HotelScale.Courtyard, out _), Is.False);
        }

        [Test]
        public void EachExtensionOnlyAddsNewNumberedRoomsAndFurnishesItsPromisedKeysOnce()
        {
            var sim = Hotel(HotelScale.LaneInn);
            sim.FurnishInheritedRooms();
            sim.Materials.Add(6);
            sim.Journey.CheckIn();
            sim.Journey.Collect(80);
            sim.Journey.RestoreRoom(206);
            sim.Journey.RenovateRoom(205);
            sim.Furniture.InRoom(204)[0].health = .42f;
            Assert.That(sim.TryStartJunkClearing(209, out _), Is.True);
            sim.ApplyJunkClearingVisit(209, JunkClearingModel.WorkUnitsPerVisit);
            foreach (var next in new[] { HotelScale.Townhouse, HotelScale.Courtyard, HotelScale.Grand })
            {
                int open = sim.ServiceableRooms;
                int count = sim.Furniture.Count;
                int stock = sim.Materials.Stock;
                int cash = sim.Cash;
                int level = (int)next;
                sim.Safebox.RestoreFromSave(level, 222);
                sim.Journey.State.sales.total = sim.PropertySales.Goal;
                Assert.That(sim.CanExpandHotel, Is.True);
                Assert.That(sim.TryPrepareExpansion(next, out var snapshot), Is.True);
                // Previewing twice or cancelling never touches the live hotel.
                Assert.That(sim.TryPrepareExpansion(next, out var other), Is.True);
                Assert.That(other.nextFurnitureId, Is.EqualTo(snapshot.nextFurnitureId));
                Assert.That(sim.Furniture.Count, Is.EqualTo(count));
                Assert.That(sim.ServiceableRooms, Is.EqualTo(open));
                Assert.That(HotelGrowth.FromSave(snapshot), Is.EqualTo(next));
                var larger = Hotel(next);
                larger.RestoreFrom(snapshot);
                Assert.That(larger.Scale, Is.EqualTo(next));
                Assert.That(larger.Safebox.Balance, Is.EqualTo(222));
                Assert.That(larger.Safebox.Level, Is.EqualTo(level));
                Assert.That(larger.ServiceableRooms, Is.EqualTo(open + HotelGrowth.FurnishedOnArrival(next)));
                Assert.That(larger.Materials.Stock, Is.EqualTo(stock));
                Assert.That(larger.Cash, Is.EqualTo(cash));
                Assert.That(larger.Journey.State.renovated, Does.Contain(205));
                Assert.That(larger.Journey.State.collected, Is.EqualTo(80));
                Assert.That(larger.Clearing.WorkDoneOn(209), Is.EqualTo(JunkClearingModel.WorkUnitsPerVisit));
                Assert.That(larger.Furniture.InRoom(204)[0].health, Is.EqualTo(.42f));
                Assert.That(larger.Furniture.Count, Is.EqualTo(count + HotelGrowth.FurnishedOnArrival(next) * 2));
                Assert.That(larger.Furniture.All.Select(x => x.instanceId).Distinct().Count(), Is.EqualTo(larger.Furniture.Count));
                int previousId = larger.Furniture.All.Max(x => x.instanceId);
                var item = larger.Furniture.Place(205, FurnitureCatalog.ProperBed);
                Assert.That(item.instanceId, Is.GreaterThan(previousId));
                foreach (var room in snapshot.roomStates.Where(r => (RoomSimState)r.state == RoomSimState.Ready))
                    Assert.That(larger.Furniture.InRoom(room.room).Count, Is.GreaterThanOrEqualTo(2));
                Assert.That(larger.CanExpandHotel, Is.False);
                Assert.That(larger.TryPrepareExpansion(next, out _), Is.False);
                sim = larger;
            }
            Assert.That(sim.Rooms.Count, Is.EqualTo(100));
            Assert.That(sim.NextHotel, Is.EqualTo(HotelScale.Grand));
        }

        private static HotelSim Trading(HotelScale scale, int newRoom, int left = 0)
        {
            var s = Hotel(scale,HotelGrowth.RoomCount(scale));
            s.FurnishInheritedRooms();
            s.Safebox.RestoreFromSave((int)scale,0);
            s.Journey.State.earnedSafeLevel = (int)scale+1;
            if (left > 0) s.Journey.State.sales.total = s.PropertySales.Goal-left;
            var save = new SimState();
            foreach (int n in new[] {201,newRoom}) s.Rooms.SetState(n,RoomSimState.Occupied);
            s.CaptureTo(save);
            foreach (int n in new[] {201,newRoom})
                save.runtime.stays.Add(new RuntimeStayEntry { room=n, stay=new HotelSim.Stay {
                    waitMinutes=19,channelId=BookingChannels.PlatformAId,segment=GuestSegment.Business,
                    priceRatio=1f,delivered=.5f,band=RoomTier.Old,nightlyRate=80,nightsLeft=2,checkInMinute=630
                }});
            s.RestoreFrom(save);
            return s;
        }

        private static void Close(HotelSim sim)
        {
            sim.Clock.JumpTo(sim.Clock.CurrentDay,SimClock.DayEndMinute);
            sim.ServeSupper();
            sim.SettleDay();
            sim.Clock.BeginNextDay();
        }

        [TestCase(HotelScale.Townhouse,301,2400)]
        [TestCase(HotelScale.Courtyard,211,8000)]
        public void SafeCanBeClaimedWhileSalesCountOnlyPaidRoomBills(HotelScale scale,int n,int goal)
        {
            var s=Trading(scale,n);
            Assert.That(s.PropertySales.Goal,Is.EqualTo(goal));
            Assert.That(s.ClaimChapterUpgrade((int)scale),Is.True);
            Assert.That(s.AwaitingRoomSales,Is.True);
            Assert.That(s.MeetsCurrentTargets,Is.False);
            Assert.That(s.ExpansionGap,Is.Zero);
            Assert.That(s.TryPrepareExpansion(s.NextHotel,out _),Is.False);
            s.RecordMiscIncome(goal);
            s.RecordCashCredit(goal);
            s.PreviewTonight();
            Assert.That(s.PropertySales.total,Is.Zero);
            Close(s);
            int roomNet=s.LastRoomBills.Sum(r=>r.Net);
            Assert.That(roomNet,Is.Positive.And.LessThan(s.RoomIncomeToday));
            Assert.That(s.PropertySales.total,Is.EqualTo(roomNet));
            Assert.That(s.PropertySales.newWing,Is.EqualTo(s.LastRoomBills.Single(r=>r.room==n).Net));
            Assert.That(s.PropertySales.lastNights,Is.EqualTo(2));
            s.CollectSafebox();
            s.RecoverOverflow();
            var save=new SimState();
            s.CaptureTo(save);
            var reload=Hotel(scale);
            reload.RestoreFrom(save);
            Assert.That(reload.PropertySales,Is.EqualTo(s.PropertySales));
            Assert.That(reload.CanExpandHotel,Is.False);
            reload.BeginDay();
            Close(reload);
            Assert.That(reload.PropertySales.nights,Is.EqualTo(4));
            Assert.That(reload.PropertySales.total,Is.EqualTo(roomNet+reload.LastRoomBills.Sum(r=>r.Net)));
            Assert.That(reload.PropertySales.lastDay,Is.EqualTo(2));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SalesAndSpaceCanFinishInEitherOrderThenResetOnlyInNextProperty(bool claimEarly)
        {
            var s=Trading(HotelScale.Townhouse,301,1);
            if(claimEarly)Assert.That(s.ClaimChapterUpgrade(2),Is.True);
            Assert.That(s.CanExpandHotel,Is.False);
            Close(s);
            Assert.That(s.PropertySales.reachedDay,Is.EqualTo(1));
            Assert.That(s.CanExpandHotel,Is.EqualTo(claimEarly));
            if(!claimEarly)Assert.That(s.ClaimChapterUpgrade(2),Is.True);
            int amount=s.PropertySales.total;
            Assert.That(s.TryPrepareExpansion(HotelScale.Courtyard,out var prepared),Is.True);
            Assert.That(s.PropertySales.total,Is.EqualTo(amount));
            var moved=Hotel(HotelScale.Courtyard);
            moved.RestoreFrom(prepared);
            Assert.That(moved.PropertySales.total,Is.Zero);
            Assert.That(moved.PropertySales.lastDay,Is.Zero);
            Assert.That(moved.PropertySales.Goal,Is.EqualTo(8000));
            Assert.That(moved.LastRoomBills.Count,Is.EqualTo(2));
            Assert.That(moved.CanExpandHotel,Is.False);
        }

        [Test]
        public void OldHotelsKeepTheirContractAndOnlyNewDestinationsStartCounting()
        {
            var state=new SimState();
            var old=Trading(HotelScale.Townhouse,301);
            old.CaptureTo(state);
            state.journey.sales=default;
            old.RestoreFrom(state);
            Assert.That(old.PropertySales.Goal,Is.Zero);
            Assert.That(old.ClaimChapterUpgrade(2),Is.True);
            Assert.That(old.TryPrepareExpansion(HotelScale.Courtyard,out var expanded),Is.True);
            Assert.That(expanded.journey.sales.Goal,Is.EqualTo(8000));
        }

        [Test]
        public void LegacyCorruptAndUnknownSizesNeverDiscardRooms()
        {
            var checkpoint = new SimState();
            Assert.That(HotelGrowth.FromSave(checkpoint), Is.EqualTo(HotelScale.Classic));
            Hotel(HotelScale.LaneInn).CaptureTo(checkpoint);
            Assert.That(HotelGrowth.FromSave(checkpoint), Is.EqualTo(HotelScale.LaneInn));
            checkpoint.roomStates[9].room = 201;
            Assert.That(HotelGrowth.FromSave(checkpoint), Is.EqualTo(HotelScale.Classic));
            checkpoint.roomStates[9].room = 350;
            Assert.That(HotelGrowth.FromSave(checkpoint), Is.EqualTo(HotelScale.Classic));
            checkpoint.hotelScale = (HotelScale)999;
            Assert.That(HotelGrowth.FromSave(checkpoint), Is.EqualTo(HotelScale.Classic));
            var old = Hotel(HotelScale.Classic);
            old.Safebox.RestoreFromSave(4, 0);
            Assert.That(old.CanExpandHotel, Is.False);
            Assert.That(old.NextWingSize, Is.EqualTo(80));
        }

        [Test]
        public void NewInnStartsUsedButUsableAndClassicStockIsUnchanged()
        {
            var inn = Hotel(HotelScale.LaneInn);
            var old = Hotel(HotelScale.Classic);
            inn.FurnishInheritedRooms();
            old.FurnishInheritedRooms();
            Assert.That(inn.Furniture.All.All(x => x.newness >= .35f && x.newness < .46f), Is.True);
            Assert.That(inn.Furniture.All.All(x => x.health >= .5f && x.health < .81f), Is.True);
            Assert.That(old.Furniture.All.All(x => x.newness <= .15f), Is.True);
            Assert.That(inn.Furniture.InRoom(209), Is.Empty);
        }
    }
}
