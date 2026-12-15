using System.Collections.Generic;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class MorningRepairTest
    {
        private static HotelSim Morning(int cash = 1000)
        {
            var rooms = new List<RoomDefinition>();
            for (int i = 0; i < 10; ++i) rooms.Add(new RoomDefinition(201+i,1,1,
                Room2DRoomCategory.Single,RoomTier.Old,RoomSimState.Ready));
            var sim = new HotelSim(new RoomLedger(rooms), new StaffRoster(), RoomRateTable.Default,
                DemandConfig.Default,cash,42,scale:HotelScale.LaneInn);
            sim.FurnishInheritedRooms();
            sim.Clock.JumpTo(1, SimClock.DayEndMinute);
            sim.SettleDay();
            sim.Clock.BeginNextDay();
            for (int n = 201; n <= 210; ++n)
            {
                sim.Rooms.SetState(n, RoomSimState.Ready);
                sim.Furniture.ReviveRoomHealth(n);
            }
            return sim;
        }

        private static FurnitureInstance Fail(HotelSim sim,int number,int index = 0)
        {
            var item = sim.Furniture.InRoom(number)[index];
            item.faultLineIndex = 0;
            sim.Rooms.SetState(number,RoomSimState.Blocked);
            return item;
        }

        [TestCase(MorningRepairKind.Repair,false,false)]
        [TestCase(MorningRepairKind.NewBed,true,false)]
        [TestCase(MorningRepairKind.NewBath,false,true)]
        [TestCase(MorningRepairKind.ReplaceBoth,true,true)]
        public void TwoBrokenFixturesOnlyChargeForTheRequestedWork(MorningRepairKind plan,bool replaceBed,bool replaceBath)
        {
            var sim = Morning();
            var bed = Fail(sim,202);
            var bath = Fail(sim,202,1);
            bed.repairCredit = 120;
            Assert.That(sim.QuoteMorningRepair(202,out var q));
            Assert.That(q.sleep.swap.Value.repairCredit, Is.EqualTo(120));
            Assert.That(q.TryOrder(plan,out int total,out int wait));
            Assert.That(total,Is.EqualTo((replaceBed ? q.sleep.swap.Value.Due : 120)
                + (replaceBath ? q.wash.swap.Value.Due : 150)));
            Assert.That(wait,Is.EqualTo(replaceBed && replaceBath ? 0 : 1));
            Assert.That(sim.ConfirmMorningRepair(q,plan));
            Assert.That(sim.ConfirmMorningRepair(q,plan),Is.False);
            Assert.That(sim.Cash,Is.EqualTo(1000-total));
            Assert.That(bed.IsUnderRepair,Is.EqualTo(!replaceBed));
            Assert.That(bath.IsUnderRepair,Is.EqualTo(!replaceBath));
            Assert.That(bed.repairCredit,Is.EqualTo(replaceBed ? 0 : 120));
            Assert.That(bath.repairCredit,Is.EqualTo(replaceBath ? 0 : 150));
            Assert.That(sim.Rooms.At(202).state,Is.EqualTo(wait == 0 ? RoomSimState.Dirty : RoomSimState.Blocked));
        }

        [Test]
        public void OnePendingRepairCannotBeReplacedOrChargedTwice()
        {
            var sim = Morning();
            var bed = Fail(sim,202);
            Assert.That(sim.QuoteMorningRepair(202,out var first));
            Assert.That(sim.ConfirmMorningRepair(first,MorningRepairKind.Repair));
            var bath = Fail(sim,202,1);
            bath.wrecked = true;
            Assert.That(sim.QuoteMorningRepair(202,out var both));
            Assert.That(both.TryOrder(MorningRepairKind.Repair,out _,out _),Is.False);
            Assert.That(both.TryOrder(MorningRepairKind.ReplaceBoth,out _,out _),Is.False);
            Assert.That(both.TryOrder(MorningRepairKind.NewBed,out _,out _),Is.False);
            Assert.That(both.TryOrder(MorningRepairKind.NewBath,out int due,out int wait));
            Assert.That(due,Is.EqualTo(both.wash.swap.Value.price));
            Assert.That(wait,Is.EqualTo(1));
            Assert.That(sim.ConfirmMorningRepair(both,MorningRepairKind.NewBath));
            Assert.That(sim.Cash,Is.EqualTo(880-due));
            Assert.That(bed.IsUnderRepair && bath.IsUsable);
            Assert.That(sim.Rooms.At(202).state,Is.EqualTo(RoomSimState.Blocked));
        }

        [TestCase(300)]
        [TestCase(1000)]
        public void StaleOrUnaffordablePairCannotConsumeTheFirstFixture(int funds)
        {
            var sim = Morning(funds);
            var bed = Fail(sim,202);
            var bath = Fail(sim,202,1);
            Assert.That(sim.QuoteMorningRepair(202,out var quote));
            if (funds == 1000) bath.repairCredit = 150;
            Assert.That(sim.ConfirmMorningRepair(quote,MorningRepairKind.ReplaceBoth),Is.False);
            Assert.That(sim.Cash,Is.EqualTo(funds));
            Assert.That(bed.IsFaulted && bath.IsFaulted);
            Assert.That(bed.IsUnderRepair || bath.IsUnderRepair,Is.False);
        }

        [Test]
        public void TheMorningBundleIssuesTwoSeparateNonTransferableReceipts()
        {
            var s = Morning();
            var bed = Fail(s,202);
            var bath = Fail(s,202,1);
            Assert.That(s.QuoteMorningRepair(202,out var job));
            Assert.That(s.ConfirmMorningRepair(job,MorningRepairKind.Repair));
            Assert.That(s.ConfirmMorningRepair(job,MorningRepairKind.Repair),Is.False);
            Assert.That(s.Cash,Is.EqualTo(730));
            Assert.That(bed.repairCredit,Is.EqualTo(120));
            Assert.That(bath.repairCredit,Is.EqualTo(150));
            s.Furniture.TickRepairs();
            bed.faultLineIndex=0;
            Assert.That(s.QuoteMorningRepair(202,out job));
            var price=job.exchange.Value;
            Assert.That(price.repairCredit,Is.EqualTo(120));
            Assert.That(s.ConfirmMorningRepair(job,MorningRepairKind.Replace));
            Assert.That(s.Cash,Is.EqualTo(730-price.Due));
            Assert.That(bed.repairCredit,Is.Zero);
            Assert.That(bath.repairCredit,Is.EqualTo(150));
        }

        [Test]
        public void RepairsChargeOnceAndFinishInParallelBeforeReturningToHousekeeping()
        {
            var sim = Morning();
            var bed = Fail(sim,202);
            var bath = Fail(sim,202,1);
            Assert.That(sim.QuoteMorningRepair(202,out var q), Is.True);
            Assert.That(q.Count, Is.EqualTo(2));
            Assert.That(q.days, Is.EqualTo(1));
            Assert.That(q.cost, Is.EqualTo(270));
            Assert.That(q.exchange.HasValue, Is.False);
            Assert.That(sim.ConfirmMorningRepair(q,MorningRepairKind.Replace), Is.False);
            Assert.That(sim.ConfirmMorningRepair(q,MorningRepairKind.Repair), Is.True);
            Assert.That(sim.ConfirmMorningRepair(q,MorningRepairKind.Repair), Is.False);
            Assert.That(bed.IsUnderRepair && bath.IsUnderRepair, Is.True);
            Assert.That(sim.Cash,Is.EqualTo(730));
            var state = new SimState();
            sim.CaptureTo(state);
            var load = Morning();
            load.RestoreFrom(state);
            Assert.That(load.QuoteMorningRepair(202,out var paid), Is.True);
            Assert.That(paid.canRepair,Is.False);
            Assert.That(load.ConfirmMorningRepair(paid,MorningRepairKind.Repair),Is.False);
            load.BeginDay();
            load.Clock.JumpTo(2, SimClock.DayEndMinute);
            load.SettleDay();
            Assert.That(load.Furniture.RequiredFurnitureWorking(202),Is.True);
            Assert.That(load.Furniture.InRoom(202)[0].patchedUp,Is.True);
            Assert.That(load.Rooms.At(202).state,Is.EqualTo(RoomSimState.Dirty));
        }

        [Test]
        public void ChangedFaultsOrInsufficientCashDoNotStartPartialWork()
        {
            var sim = Morning(180);
            var item = Fail(sim,201);
            Assert.That(sim.QuoteMorningRepair(201,out var one), Is.True);
            var bath = Fail(sim,201,1);
            Assert.That(sim.ConfirmMorningRepair(one,MorningRepairKind.Repair), Is.False);
            Assert.That(sim.QuoteMorningRepair(201,out var both), Is.True);
            Assert.That(sim.ConfirmMorningRepair(both,MorningRepairKind.Repair), Is.False);
            Assert.That(sim.Cash, Is.EqualTo(180));
            Assert.That(item.IsUnderRepair || bath.IsUnderRepair, Is.False);
            sim.BeginDay();
            Assert.That(sim.QuoteMorningRepair(201,out _), Is.False);
        }

        [Test]
        public void WarrantyComesFirstAndCannotTakeCash()
        {
            var sim = Morning();
            Fail(sim,201);
            Fail(sim,207);
            sim.Journey.State.restored.Add(207);
            var all = new List<MorningRepair>();
            sim.ReadMorningRepairs(all);
            Assert.That(all.Count, Is.EqualTo(2));
            var q = all[0];
            Assert.That(q.room, Is.EqualTo(207));
            Assert.That(q.warranty,Is.True);
            Assert.That(sim.ConfirmMorningRepair(q,MorningRepairKind.Repair), Is.False);
            Assert.That(sim.ConfirmMorningRepair(q,MorningRepairKind.Warranty), Is.True);
            Assert.That(sim.ConfirmMorningRepair(q,MorningRepairKind.Warranty), Is.False);
            Assert.That(sim.Cash, Is.EqualTo(1000));
            Assert.That(sim.Rooms.At(207).state, Is.EqualTo(RoomSimState.Dirty));
        }

        [Test]
        public void ReplacementChargesAfterSalvageAndImmediatelyReleasesTheRoom()
        {
            var sim = Morning();
            var bed = Fail(sim,202);
            Assert.That(sim.QuoteMorningRepair(202,out var q),Is.True);
            Assert.That(q.exchange.HasValue,Is.True);
            Assert.That(sim.ConfirmMorningRepair(q,MorningRepairKind.Replace),Is.True);
            Assert.That(sim.Cash,Is.EqualTo(1000-q.exchange.Value.Due));
            Assert.That(sim.Rooms.At(202).state, Is.EqualTo(RoomSimState.Dirty));
            Assert.That(bed.newness,Is.EqualTo(1f));
            Assert.That(bed.IsFaulted,Is.False);
            Assert.That(sim.ConfirmMorningRepair(q,MorningRepairKind.Replace), Is.False);
        }

        [Test]
        public void SavingPreservesTheDifferenceBetweenPatchedWreckedAndTemporaryFixes()
        {
            var sim = Morning();
            var bed = Fail(sim,201);
            bed.wrecked = bed.patchedUp = true;
            var other = Fail(sim,202);
            Assert.That(sim.TryTapeFurniture(other.instanceId, out _), Is.True);
            var state = new SimState();
            sim.CaptureTo(state);
            var loaded = Morning();
            loaded.RestoreFrom(state);
            Assert.That(loaded.QuoteMorningRepair(201,out var q), Is.True);
            Assert.That(q.requiresReplacement, Is.True);
            Assert.That(q.exchange.Value.credit, Is.Zero);
            Assert.That(loaded.ConfirmMorningRepair(q,MorningRepairKind.Repair),Is.False);
            Assert.That(loaded.Furniture.InRoom(202)[0].taped, Is.True);
            Assert.That(loaded.Furniture.InRoom(202)[0].patchedUp, Is.True);
            Assert.That(loaded.Furniture.InRoom(201)[0].wrecked, Is.True);
        }
    }
}
