using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class DesignCommissionReceiptTest
    {
        private const int Signature = 1, Garden = 2;

        private static HotelSim Hotel()
        {
            var rooms = new RoomLedger(new[] {
                new RoomDefinition(201, 1, 1, Room2DRoomCategory.Single, RoomTier.Old, RoomSimState.Ready),
                new RoomDefinition(202, 1, 1, Room2DRoomCategory.Single, RoomTier.Old, RoomSimState.Blocked)
            });
            var staff = new StaffRoster();
            staff.Register(new StaffMember(StaffRole.Reception, "Desk", 50));
            var sim = new HotelSim(rooms, staff, RoomRateTable.Default, new DemandConfig(0, 0, 0, 0), 5000, 77);
            sim.Pipeline.ServiceEnabled = false; // Hold the inspection until the test releases it.
            sim.FurnishInheritedRooms();
            return sim;
        }

        private static void InstallGarden(HotelSim sim, int room = 201)
        {
            var draft = sim.CreateRoomDesignDraft(room);
            draft.plan.wallStyle = 1;
            draft.plan.floorStyle = 1;
            Assert.That(sim.TryAddRoomDecoration(draft, RoomDecorCatalog.Fern, out _, out _), Is.True);
            Assert.That(sim.TryAddRoomDecoration(draft, RoomDecorCatalog.BotanicalArt, out _, out _), Is.True);
            Assert.That(sim.TryApplyRoomDesign(draft, out string why), Is.True, why);
        }

        private static void RefitAsPlainRoom(HotelSim sim)
        {
            var draft = sim.CreateRoomDesignDraft(201);
            draft.plan.wallStyle = draft.plan.floorStyle = 0;
            draft.plan.pieces.RemoveAll(piece => piece.IsDecoration);
            Assert.That(sim.TryApplyRoomDesign(draft, out string why), Is.True, why);
        }

        private static void AdmitGuest(HotelSim sim)
        {
            sim.Bookings.Add(BookingChannels.DirectId, 1, 1, RoomTier.Old, 80, GuestSegment.Budget, 1);
            sim.BeginDay();
            sim.RunToEndOfDay();
        }

        private static SimState Save(HotelSim sim)
        {
            var snapshot = new SimState();
            sim.CaptureTo(snapshot);
            return snapshot;
        }

        private static HotelSim Load(SimState state)
        {
            var loaded = Hotel();
            loaded.RestoreFrom(state);
            return loaded;
        }

        [Test]
        public void UninspectedOrUnusableRoomsDoNotEarnReceipts()
        {
            var sim = Hotel();
            InstallGarden(sim);
            int cash = sim.Cash;
            foreach (var state in new[] { RoomSimState.Dirty, RoomSimState.Cleaning, RoomSimState.AwaitingInspection,
                RoomSimState.Blocked, RoomSimState.Occupied })
            {
                sim.Rooms.SetState(201, state);
                Assert.That(sim.TryClaimDesignCommission(Garden, out _), Is.False);
            }
            var bed = sim.Furniture.InRoom(201)[0];
            bed.faultLineIndex = 0;
            sim.Rooms.SetState(201, RoomSimState.Ready);
            Assert.That(sim.ClaimableDesignCommissionCount, Is.Zero);
            Assert.That(sim.Cash, Is.EqualTo(cash));
            bed.faultLineIndex = -1;
            Assert.That(sim.ClaimableDesignCommissionCount, Is.EqualTo(2));
        }

        [Test]
        public void TheFirstGardenPaysBackOnlyWhenBothCommissionsAreCollected()
        {
            var sim=Hotel();
            int cash=sim.Cash;
            InstallGarden(sim);
            sim.Rooms.SetState(201,RoomSimState.Ready);
            Assert.That(sim.ClaimableDesignCommissionReward,Is.EqualTo(330));
            Assert.That(sim.TryDesignBalance(201,out var spent,out var paid),Is.True);
            Assert.That(spent,Is.EqualTo(315));
            Assert.That(paid,Is.Zero);
            Assert.That(sim.TryClaimDesignCommission(Signature,out _),Is.True);
            Assert.That(sim.PaidDesignRewards(201),Is.EqualTo(150));
            var loaded=Load(Save(sim));
            Assert.That(loaded.TryClaimDesignCommission(Garden,out _),Is.True);
            Assert.That(loaded.TryClaimDesignCommission(Signature,out _),Is.False);
            Assert.That(loaded.TryDesignBalance(201,out spent,out paid),Is.True);
            Assert.That(paid,Is.EqualTo(330));
            Assert.That(paid-spent,Is.EqualTo(15));
            Assert.That(loaded.Cash-cash,Is.EqualTo(paid-spent));
            Assert.That(loaded.PaidDesignRewards(202),Is.Zero);
        }

        [Test]
        public void DesignCostsBelongToTheInstalledRoomAndAccountForTradeIns()
        {
            var sim=Hotel();
            int cash=sim.Cash;
            InstallGarden(sim);
            var source=sim.CreateRoomDesignDraft(201);
            sim.RoomDesigns.SaveBlueprint(0,"Garden",source.plan);
            var plan=sim.RoomDesigns.Blueprints[0].plan;
            Assert.That(plan.designSpendKnown,Is.False);
            Assert.That(plan.designSpend,Is.Zero);
            RefitAsPlainRoom(sim);
            Assert.That(sim.TryDesignBalance(201,out var spend,out _),Is.True);
            Assert.That(spend,Is.LessThan(315));
            Assert.That(spend,Is.EqualTo(cash-sim.Cash));
            var revision=sim.CreateRoomDesignDraft(201);
            sim.ApplyDesignBlueprint(revision,plan);
            revision.plan.designSpend=-10000;
            revision.plan.designSpendKnown=false;
            Assert.That(sim.TryApplyRoomDesign(revision,out var why),Is.True,why);
            var saved=Load(Save(sim));
            Assert.That(saved.TryDesignBalance(201,out var updated,out _),Is.True);
            Assert.That(updated,Is.EqualTo(cash-sim.Cash));
            Assert.That(saved.TryDesignBalance(202,out _,out _),Is.False);
        }

        [Test]
        public void APreLedgerDesignCanReportItsRewardsWithoutInventingAnOriginalCost()
        {
            var sim=Hotel();
            InstallGarden(sim);
            sim.Rooms.SetState(201,RoomSimState.Ready);
            Assert.That(sim.TryClaimDesignCommission(Garden,out _),Is.True);
            var save=Save(sim);
            var legacy=save.roomDesigns.Find(r=>r.roomNumber==201);
            legacy.designSpendKnown=false;
            legacy.designSpend=0;
            var old=Load(save);
            Assert.That(old.TryDesignBalance(201,out _,out int paid),Is.False);
            Assert.That(paid,Is.EqualTo(180));
            RefitAsPlainRoom(old);
            Assert.That(old.TryDesignBalance(201,out _,out paid),Is.False);
            Assert.That(paid,Is.EqualTo(180));
        }

        [Test]
        public void StaffHandoverLocksTheRewardBeforeAnyoneLooksAtTheRoom()
        {
            var sim = Hotel();
            sim.Staff.Register(new StaffMember(StaffRole.Housekeeper, "Housekeeping", 45));
            sim.Staff.Register(new StaffMember(StaffRole.Inspector, "Inspector", 55));
            sim.Pipeline.ServiceEnabled = true;
            InstallGarden(sim);
            sim.BeginDay();
            sim.RunToEndOfDay();
            Assert.That(sim.Rooms.At(201).state, Is.EqualTo(RoomSimState.Ready));
            sim.Rooms.SetState(201, RoomSimState.Blocked);
            Assert.That(sim.ClaimableDesignCommissionReward, Is.EqualTo(330));
        }

        [Test]
        public void BusinessBriefNeedsAWorkingDeskAtHandoverEvenWhenItAppearsInThePlan()
        {
            var sim = Hotel();
            var draft = sim.CreateRoomDesignDraft(201);
            Assert.That(sim.TryAddDesignFurniture(draft, FurnitureCatalog.WorkDesk, 0, out string why), Is.True, why);
            Assert.That(sim.TryAddRoomDecoration(draft, RoomDecorCatalog.Bookcase, out _, out why), Is.True, why);
            Assert.That(sim.TryAddRoomDecoration(draft, RoomDecorCatalog.Lamp, out _, out why), Is.True, why);
            Assert.That(sim.TryApplyRoomDesign(draft, out why), Is.True, why);
            var desk = sim.RoomDesigns.For(201).pieces.Find(p => p.kindId == FurnitureCatalog.WorkDesk);
            sim.Furniture.MoveToRoom(desk.instanceId, 0);
            sim.Rooms.SetState(201, RoomSimState.Ready);
            Assert.That(sim.EligibleDesignRoom(3), Is.Zero);
            sim.Furniture.MoveToRoom(desk.instanceId, 201);
            Assert.That(sim.EligibleDesignRoom(3), Is.EqualTo(201));
        }

        [Test]
        public void OccupancyBeforeOpeningTheCataloguePreservesBothRewards_OnceEachAcrossSaves()
        {
            var sim = Hotel();
            InstallGarden(sim);
            sim.Rooms.SetState(201, RoomSimState.Ready);
            AdmitGuest(sim);
            Assert.That(sim.HasActiveStay(201), Is.True);
            Assert.That(sim.EligibleDesignRoom(Garden), Is.EqualTo(201));
            Assert.That(sim.ClaimableDesignCommissionReward, Is.EqualTo(330));
            int before = sim.Cash;
            var loaded = Load(Save(sim));
            Assert.That(loaded.TryClaimDesignCommission(Garden, out string receipt), Is.True);
            Assert.That(receipt, Does.Contain("201"));
            Assert.That(loaded.ClaimableDesignCommissionReward, Is.EqualTo(150));
            Assert.That(loaded.Cash, Is.EqualTo(before + 180));
            loaded = Load(Save(loaded));
            Assert.That(loaded.EligibleDesignRoom(Garden), Is.EqualTo(201));
            Assert.That(loaded.TryClaimDesignCommission(Garden, out _), Is.False);
            Assert.That(loaded.TryClaimDesignCommission(Signature, out _), Is.True);
            Assert.That(loaded.Cash, Is.EqualTo(before + 330));
            Assert.That(loaded.ClaimableDesignCommissionCount, Is.Zero);
        }

        [Test]
        public void FrontDeskRecoveryBetweenTicksRecordsHandoverBeforeOccupyingRoom()
        {
            var sim = Hotel();
            InstallGarden(sim);
            AdmitGuest(sim);
            Assert.That(sim.PendingOverbookings.Count, Is.EqualTo(1));
            Assert.That(sim.ClaimableDesignCommissionReward, Is.Zero);
            sim.Rooms.SetState(201, RoomSimState.Ready);
            int incident = sim.PendingOverbookings[0].incidentId;
            Assert.That(sim.TryResolveOverbooking(incident, OverbookingResolution.Upgrade, out _), Is.True);
            Assert.That(sim.HasActiveStay(201), Is.True);
            Assert.That(sim.ClaimableDesignCommissionReward, Is.EqualTo(330));
        }

        [Test]
        public void RedesignBeforeInspectionDiscardsTheUnfinishedBrief()
        {
            var sim = Hotel();
            InstallGarden(sim);
            var loaded = Load(Save(sim));
            RefitAsPlainRoom(loaded);
            loaded.Rooms.SetState(201, RoomSimState.Ready);
            Assert.That(loaded.ClaimableDesignCommissionCount, Is.Zero);
            Assert.That(loaded.TryClaimDesignCommission(Garden, out _), Is.False);
        }

        [Test]
        public void FirstVerifiedRoomSurvivesImmediateRedesignAnotherMatchingRoomAndReload()
        {
            var sim = Hotel();
            InstallGarden(sim);
            sim.Rooms.SetState(201, RoomSimState.Ready);
            RefitAsPlainRoom(sim); // no intervening tick or catalogue query
            sim.Rooms.SetState(202, RoomSimState.Ready);
            InstallGarden(sim, 202);
            sim.Rooms.SetState(202, RoomSimState.Ready);
            var loaded = Load(Save(sim));
            Assert.That(loaded.EligibleDesignRoom(Garden), Is.EqualTo(201));
            Assert.That(loaded.TryClaimDesignCommission(Garden, out _), Is.True);
            Assert.That(loaded.TryClaimDesignCommission(Garden, out _), Is.False);
            Assert.That(loaded.ClaimableDesignCommissionCount, Is.EqualTo(1));
        }

        [Test]
        public void LegacySaveOnlyMigratesRealStaysAndDoesNotReimburseClaimedWork()
        {
            var sim = Hotel();
            InstallGarden(sim);
            sim.Rooms.SetState(201, RoomSimState.Occupied);
            var placeholder = Save(sim);
            placeholder.designCommissionReceipts = null;
            Assert.That(Load(placeholder).ClaimableDesignCommissionCount, Is.Zero);

            sim.Rooms.SetState(201, RoomSimState.Ready);
            AdmitGuest(sim);
            Assert.That(sim.TryClaimDesignCommission(Signature, out _), Is.True);
            var old = Save(sim);
            old.designCommissionReceipts = null;
            var migrated = Load(old);
            Assert.That(migrated.TryClaimDesignCommission(Signature, out _), Is.False);
            Assert.That(migrated.EligibleDesignRoom(Garden), Is.EqualTo(201));
            Assert.That(migrated.ClaimableDesignCommissionReward, Is.EqualTo(180));
        }

        [Test]
        public void ReloadWhileAwaitingInspectionDoesNotUnlockEarlyOrForgetTheRoom()
        {
            var sim = Hotel();
            InstallGarden(sim);
            sim.Rooms.SetState(201, RoomSimState.AwaitingInspection);
            var loaded = Load(Save(sim));
            Assert.That(loaded.ClaimableDesignCommissionReward, Is.Zero);
            loaded.Rooms.SetState(201, RoomSimState.Ready);
            var ready = Save(loaded);
            loaded.Rooms.SetState(201, RoomSimState.Blocked);
            Assert.That(loaded.EligibleDesignRoom(Garden), Is.EqualTo(201));
            Assert.That(Load(ready).ClaimableDesignCommissionReward, Is.EqualTo(330));
        }
    }
}
