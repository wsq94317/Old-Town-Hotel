using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    [TestFixture]
    public class RenovationPreviewTest
    {
        private static HotelSim Hotel()
        {
            var rooms = new RoomLedger(new[]
            {
                new RoomDefinition(201, 1, 1, Room2DRoomCategory.Single, RoomTier.Old, RoomSimState.Ready),
                new RoomDefinition(209, 1, 1, Room2DRoomCategory.Single, RoomTier.Old, RoomSimState.Ruined),
                new RoomDefinition(210, 1, 1, Room2DRoomCategory.Single, RoomTier.Old, RoomSimState.Ruined)
            });
            var sim = new HotelSim(rooms, new StaffRoster(), RoomRateTable.Default, DemandConfig.Default, 10000, 1234);
            sim.FurnishInheritedRooms();
            sim.Materials.Add(20);
            return sim;
        }

        private static void FinishJob(HotelSim sim, int room)
        {
            int days = sim.Renovations.DaysRemainingFor(room);
            Assert.That(days, Is.Positive);
            for (int i = 0; i < days; i++)
            {
                sim.BeginDay();
                sim.RunToEndOfDay();
                sim.SettleDay();
                sim.Clock.BeginNextDay();
            }
            Assert.That(sim.Renovations.IsRenovating(room), Is.False);
        }

        [TestCase(RenovationPlanKind.Economy, 5, RoomTier.Old)]
        [TestCase(RenovationPlanKind.Standard, 15, RoomTier.Basic)]
        [TestCase(RenovationPlanKind.Luxury, 43, RoomTier.Better)]
        public void InheritedRoom_QuoteMatchesActualHandover_WithoutAutomaticRepricing(
            RenovationPlanKind plan, int decor, RoomTier recommendation)
        {
            var sim = Hotel();
            var preview = sim.PreviewRenovation(201, plan);
            Assert.That(preview.qualityBefore, Is.EqualTo(sim.DeliveredQualityOf(201)));
            Assert.That(preview.qualityAfter, Is.EqualTo(decor / 43f).Within(1e-6f));
            Assert.That(preview.retainedBand, Is.EqualTo(RoomTier.Old));
            Assert.That(preview.recommendedBand, Is.EqualTo(recommendation));
            Assert.That(preview.CanRaiseBand, Is.EqualTo(recommendation != RoomTier.Old));
            Assert.That(preview.MeetsRetainedBand, Is.True);

            Assert.That(sim.TryStartRenovation(plan, new[] { 201 }, out string reason), Is.True, reason);
            FinishJob(sim, 201);
            Assert.That(sim.DeliveredQualityOf(201), Is.EqualTo(preview.qualityAfter));
            Assert.That(sim.Rooms.At(201).tier, Is.EqualTo(preview.retainedBand));
            Assert.That(sim.Rooms.At(201).state, Is.EqualTo(RoomSimState.Dirty));
        }

        [Test]
        public void ExistingPromiseMayBeTooHigh_DesignBonusCounts_BrokenItemsAreRenewed()
        {
            var sim = Hotel();
            sim.SetPriceBand(201, RoomTier.Better);
            var plan = sim.CreateRoomDesignDraft(201).plan;
            plan.wallStyle = 1;
            sim.RoomDesigns.Set(plan);
            var bed = sim.Furniture.InRoom(201)[0];
            bed.faultLineIndex = 0;
            bed.wrecked = bed.patchedUp = true;

            var preview = sim.PreviewRenovation(201, RenovationPlanKind.Standard);
            Assert.That(preview.MeetsRetainedBand, Is.False);
            Assert.That(preview.CanRaiseBand, Is.False);
            Assert.That(preview.recommendedBand, Is.EqualTo(RoomTier.Basic));
            Assert.That(preview.qualityAfter, Is.EqualTo(15f / 43f + 0.008f).Within(1e-6f));
            Assert.That(sim.RenovatableRooms(RenovationPlanKind.Standard, 1), Does.Contain(201));
            Assert.That(sim.TryStartRenovation(RenovationPlanKind.Standard, new[] { 201 }, out _), Is.True);
            FinishJob(sim, 201);
            Assert.That(sim.DeliveredQualityOf(201), Is.EqualTo(preview.qualityAfter));
            Assert.That(sim.Rooms.At(201).tier, Is.EqualTo(RoomTier.Better));
            Assert.That(bed.IsUsable, Is.True);
            Assert.That(bed.wrecked || bed.patchedUp, Is.False);
        }

        [TestCase(RenovationPlanKind.Standard)]
        [TestCase(RenovationPlanKind.Luxury)]
        public void RevisedPreviewHonoursManualSelectionsAndOptionalSlotLimit(RenovationPlanKind plan)
        {
            var sim = Hotel();
            Assert.That(sim.TryStartRenovation(plan, new[] { 201 }, out _), Is.True);
            var bed = sim.Furniture.InRoom(201)[0];
            Assert.That(sim.TrySetFurnitureVisual(bed.instanceId, 2, out _), Is.True);
            Assert.That(sim.TryBuyFurniture(201, FurnitureCatalog.Rug, out _), Is.True);
            var preview = sim.PreviewRenovation(201, plan);
            Assert.That(preview.qualityAfter, Is.LessThan(1f));
            FinishJob(sim, 201);
            Assert.That(sim.DeliveredQualityOf(201), Is.EqualTo(preview.qualityAfter));
            Assert.That(sim.Furniture.InRoom(201).Count, Is.EqualTo(plan == RenovationPlanKind.Luxury ? 6 : 3));
            Assert.That(sim.Furniture.InRoom(201)[0], Is.SameAs(bed));
            Assert.That(bed.kindId, Is.EqualTo(FurnitureCatalog.SaggingBed));
            Assert.That(bed.visualVariantId, Is.EqualTo(2));
            Assert.That(bed.selectedForRenovation, Is.False);
        }

        [Test]
        public void MissingBathroomCannotPromiseAHigherBandEvenWithExpensiveFurniture()
        {
            var sim = Hotel();
            sim.Furniture.Remove(sim.Furniture.InRoom(201)[1].instanceId);
            sim.Furniture.Place(201, FurnitureCatalog.Sofa);
            sim.Furniture.Place(201, FurnitureCatalog.BigFlatTv);
            sim.Furniture.Place(201, FurnitureCatalog.WallArt);
            var preview = sim.PreviewRenovation(201, RenovationPlanKind.Standard);
            Assert.That(preview.qualityAfter, Is.GreaterThan(DemandModel.ExpectedQualityOf(RoomTier.Basic)));
            Assert.That(preview.hasEssentials || preview.CanRaiseBand || preview.MeetsRetainedBand, Is.False);
            Assert.That(sim.PreviewRenovation(201, RenovationPlanKind.Luxury).hasEssentials, Is.True);
        }

        [Test]
        public void RepeatedQuotesConsumeNeitherStateNorRandomNumbers()
        {
            var sim = Hotel();
            var control = Hotel();
            for (int i = 0; i < 30; i++) sim.PreviewRenovation(201, (RenovationPlanKind)(i % 3));
            Assert.That(sim.Furniture.NextIdSeed, Is.EqualTo(control.Furniture.NextIdSeed));
            Assert.That(sim.Furniture.Count, Is.EqualTo(control.Furniture.Count));
            Assert.That(sim.DeliveredQualityOf(201), Is.EqualTo(control.DeliveredQualityOf(201)));
            Assert.That(sim.Cash, Is.EqualTo(control.Cash));
            Assert.That(sim.Materials.Stock, Is.EqualTo(control.Materials.Stock));
            Assert.That(sim.Renovations.Active, Is.Empty);
            // 下一次清废交付会用两次随机数决定家具状态。
            foreach (var hotel in new[] { sim, control })
            {
                Assert.That(hotel.TryStartJunkClearing(209, out _), Is.True);
                Assert.That(hotel.ApplyJunkClearingVisit(209, JunkClearingModel.WorkUnitsPerRoom), Is.True);
            }
            Assert.That(sim.Furniture.AverageNewness(209), Is.EqualTo(control.Furniture.AverageNewness(209)));
            Assert.That(sim.Furniture.AverageHealth(209), Is.EqualTo(control.Furniture.AverageHealth(209)));
        }

        [TestCase(0)]
        [TestCase(25)]
        public void ClearingBlocksPaidWorkWithoutSpending_UntilExplicitlyCancelled(int progress)
        {
            var sim = Hotel();
            Assert.That(sim.TryStartJunkClearing(209, out _), Is.True);
            sim.ApplyJunkClearingVisit(209, progress);
            Assert.That(sim.CanReclaimRoom(209), Is.False);
            Assert.That(sim.ReclaimableRooms(1), Is.EqualTo(new[] { 210 }));
            Assert.That(sim.TryStartReclaim(ReclaimPlanKind.Refit, new[] { 209 }, out string reason), Is.False);
            Assert.That(reason, Is.Not.Empty);
            Assert.That(sim.Cash, Is.EqualTo(10000));
            Assert.That(sim.Materials.Stock, Is.EqualTo(20));
            Assert.That(sim.Clearing.WorkDoneOn(209), Is.EqualTo(progress));
            Assert.That(sim.CancelJunkClearing(209), Is.True);
            Assert.That(sim.CanReclaimRoom(209), Is.True);
            Assert.That(sim.TryStartReclaim(ReclaimPlanKind.Refit, new[] { 209 }, out _), Is.True);
            Assert.That(sim.TryStartJunkClearing(209, out _), Is.False);
            Assert.That(sim.ApplyJunkClearingVisit(209, JunkClearingModel.WorkUnitsPerRoom), Is.False);
            Assert.That(sim.Rooms.At(209).state, Is.EqualTo(RoomSimState.Ruined));
        }

        [Test]
        public void BatchChargesOnlyForEligibleRooms_LegacyConflictKeepsPaidJobAndOtherProgress()
        {
            var sim = Hotel();
            sim.TryStartJunkClearing(209, out _);
            sim.ApplyJunkClearingVisit(209, 25);
            Assert.That(sim.TryStartReclaim(ReclaimPlanKind.Refit, new[] { 209, 210, 210 }, out _), Is.True);
            Assert.That(sim.Cash, Is.EqualTo(10000 - sim.QuoteReclaim(ReclaimPlanKind.Refit, 1)));
            Assert.That(sim.Materials.Stock, Is.EqualTo(20 - ReclaimPlan.For(ReclaimPlanKind.Refit).materialsPerRoom));
            Assert.That(sim.Renovations.Active[0].roomNumbers, Is.EqualTo(new[] { 210 }));

            var save = new SimState();
            sim.CaptureTo(save);
            save.junkClearing.Add(new JunkClearEntry { room = 210, workDone = 75 });
            var restored = Hotel();
            restored.RestoreFrom(save);
            Assert.That(restored.Cash, Is.EqualTo(sim.Cash));
            Assert.That(restored.Renovations.IsReclaiming(210), Is.True);
            Assert.That(restored.Clearing.IsClearing(210), Is.False);
            Assert.That(restored.Clearing.WorkDoneOn(209), Is.EqualTo(25));
            Assert.That(restored.ApplyJunkClearingVisit(210, 25), Is.False);
            FinishJob(restored, 210);
            Assert.That(restored.Rooms.At(210).state, Is.EqualTo(RoomSimState.Dirty));
            Assert.That(restored.Furniture.RequiredFurnitureWorking(210), Is.True);
        }
    }
}
