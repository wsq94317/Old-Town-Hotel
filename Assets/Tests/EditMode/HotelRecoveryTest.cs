using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    [TestFixture]
    public class HotelRecoveryTest
    {
        private static HotelSim ClosedHotel(int count = 8, int materials = 6)
        {
            var rooms = new List<RoomDefinition>();
            for (int i = count; i > 0; i--)
                rooms.Add(new RoomDefinition(200 + i, 1, 1, Room2DRoomCategory.Single,
                                             RoomTier.Old, RoomSimState.Blocked));
            var sim = new HotelSim(new RoomLedger(rooms), new StaffRoster(), RoomRateTable.Default,
                                   DemandConfig.Default, 0, 1234);
            sim.FurnishInheritedRooms();
            foreach (var item in sim.Furniture.All)
                if (FurnitureCatalog.Get(item.kindId).IsRequired) item.faultLineIndex = 0;
            sim.Materials.Add(materials);
            sim.Payroll.Accrue(401);
            sim.Credit.Restore(0, 5);
            return sim;
        }

        [TestCase(0, 0, 810, 7000)]
        [TestCase(6, 6, 540, 6690)]
        [TestCase(23, 18, 0, 6069)]
        public void PreviewIsReadOnly_ChargesMissingMaterialsAndRoundsBothInvoicesUp(
            int stock, int used, int materialsCost, int principal)
        {
            var sim = ClosedHotel(materials: stock);
            Assert.That(sim.TryQuoteRecovery(0, out var q), Is.True);
            Assert.That(q.rooms, Is.EqualTo(new[] { 201, 202, 203, 204, 205, 206 }));
            Assert.That(q.days, Is.EqualTo(3));
            Assert.That(q.materialsUsed, Is.EqualTo(used));
            Assert.That(q.materialsMissing, Is.EqualTo(18 - used));
            Assert.That(q.worksCost, Is.EqualTo(4875));
            Assert.That(q.materialsCost, Is.EqualTo(materialsCost));
            Assert.That(q.wages, Is.EqualTo(401));
            Assert.That(q.principal, Is.EqualTo(principal));
            Assert.That(q.surcharge, Is.EqualTo(principal - 4875 - materialsCost - 401));
            Assert.That(sim.Materials.Stock, Is.EqualTo(stock));
            Assert.That(sim.Payroll.Owed, Is.EqualTo(401));
            Assert.That(sim.Renovations.Active, Is.Empty);
            Assert.That(sim.Journey.State.recoverySigned, Is.False);

            Assert.That(sim.TrySignRecovery(0, q, out int added), Is.True);
            Assert.That(added, Is.EqualTo(principal));
            Assert.That(sim.Journey.State.recoverySigned, Is.True);
            Assert.That(sim.Journey.State.recoveryPrincipal, Is.EqualTo(principal));
            Assert.That(sim.Materials.Stock, Is.EqualTo(stock - used));
            Assert.That(sim.Payroll.Owed, Is.Zero);
            Assert.That(sim.WagesPaidLastTime, Is.EqualTo(401));
            Assert.That(sim.Cash + sim.Safebox.Balance + sim.Overflow.Balance, Is.Zero);
            Assert.That(sim.Credit.Score, Is.Zero);
            Assert.That(sim.Credit.MissedPayments, Is.EqualTo(5));
            Assert.That(sim.Credit.PaidToday, Is.False);
            Assert.That(sim.TrySignRecovery(0, q, out int duplicate), Is.False);
            Assert.That(duplicate, Is.Zero);
            Assert.That(sim.Renovations.Active.Count, Is.EqualTo(1));
        }

        [TestCase("cash")]
        [TestCase("safe")]
        [TestCase("overflow")]
        [TestCase("credit")]
        [TestCase("paid")]
        [TestCase("weekly")]
        [TestCase("ruins")]
        [TestCase("operating")]
        [TestCase("occupied")]
        [TestCase("clearing")]
        [TestCase("building")]
        [TestCase("repair")]
        [TestCase("overflowAmount")]
        public void ExistingOptionsOrInvalidAmountsPreventSigning(string condition)
        {
            var sim = ClosedHotel();
            Assert.That(sim.TryQuoteRecovery(0, out var q), Is.True);
            int credit = 0;
            switch (condition)
            {
                case "cash": sim.RecordCashCredit(1); break;
                case "safe": sim.Safebox.Deposit(1); break;
                case "overflow": sim.Overflow.Add(10); break;
                case "credit": credit = 1; break;
                case "paid": sim.Payroll.Pay(401, true); break;
                case "weekly": sim.Payroll.Restore(PayrollCycle.Weekly, 401, 1, 0); break;
                case "ruins": sim.Rooms.SetState(208, RoomSimState.Ruined); break;
                case "operating":
                    sim.Furniture.ReviveRoomHealth(208);
                    sim.Rooms.SetState(208, RoomSimState.Dirty);
                    break;
                case "occupied": sim.Rooms.SetState(208, RoomSimState.Occupied); break;
                case "clearing": sim.Clearing.Begin(208); break;
                case "building":
                    sim.Renovations.Enqueue(RenovationPlan.For(RenovationPlanKind.Standard), new[] { 208 });
                    break;
                case "repair": sim.Furniture.InRoom(208)[0].repairDaysRemaining = 1; break;
                case "overflowAmount": sim.Payroll.Restore(PayrollCycle.Daily, int.MaxValue, 1, 0); break;
            }
            Assert.That(sim.TryQuoteRecovery(credit, out var rejected), Is.False);
            Assert.That(rejected, Is.Null);
            AssertRejected(sim, q, credit);
        }

        private static void AssertRejected(HotelSim sim, RecoveryQuote q, int credit)
        {
            int cash = sim.Cash, wages = sim.Payroll.Owed, stock = sim.Materials.Stock;
            int works = sim.Renovations.RoomsUnderRenovation;
            Assert.That(sim.TrySignRecovery(credit, q, out int amount), Is.False);
            Assert.That(amount, Is.Zero);
            Assert.That(sim.Cash, Is.EqualTo(cash));
            Assert.That(sim.Payroll.Owed, Is.EqualTo(wages));
            Assert.That(sim.Materials.Stock, Is.EqualTo(stock));
            Assert.That(sim.Renovations.RoomsUnderRenovation, Is.EqualTo(works));
            Assert.That(sim.Journey.State.recoverySigned, Is.False);
            Assert.That(sim.Journey.State.recoveryPrincipal, Is.Zero);
        }

        [Test]
        public void ConfirmationRejectsChangedTermsOrDifferentRoomsEvenAtSamePrice()
        {
            var sim = ClosedHotel();
            AssertRejected(sim, null, 0);
            Assert.That(sim.TryQuoteRecovery(0, out var q), Is.True);
            sim.Materials.Add(1);
            AssertRejected(sim, q, 0);
            Assert.That(sim.TryQuoteRecovery(0, out q), Is.True);
            sim.Payroll.Accrue(1);
            AssertRejected(sim, q, 0);
            Assert.That(sim.TryQuoteRecovery(0, out q), Is.True);
            sim.Journey.RestoreRoom(201);
            Assert.That(sim.HasOpeningWarranty(201), Is.True);
            Assert.That(sim.TryQuoteRecovery(0, out var next), Is.True);
            Assert.That(next.principal, Is.EqualTo(q.principal));
            Assert.That(next.rooms, Has.None.EqualTo(201));
            AssertRejected(sim, q, 0);
            sim.Clock.BeginNextDay();
            AssertRejected(sim, next, 0);
        }

        [Test]
        public void NeverOffersFewerThanSixOrUnusableHandover()
        {
            Assert.That(ClosedHotel(5).TryQuoteRecovery(0, out _), Is.False);
            var sim = ClosedHotel(6);
            Assert.That(sim.TryQuoteRecovery(0, out _), Is.True);
            foreach (var item in new List<FurnitureInstance>(sim.Furniture.InRoom(201)))
                sim.Furniture.Remove(item.instanceId);
            Assert.That(sim.TryQuoteRecovery(0, out _), Is.False);
        }

        [Test]
        public void SaveRestoresStandardJobAndPartialBalance_RealSettlementFinishesAllSix()
        {
            var sim = ClosedHotel();
            Assert.That(sim.TryQuoteRecovery(0, out var q), Is.True);
            Assert.That(sim.TrySignRecovery(0, q, out int amount), Is.True);
            foreach (int room in q.rooms)
                Assert.That(sim.Rooms.At(room).flags & RoomFlags.Renovating, Is.EqualTo(RoomFlags.Renovating));
            sim.Journey.State.recoveryPrincipal -= 77;
            var saved = new SimState();
            sim.CaptureTo(saved);
            sim.Journey.State.recoveryPrincipal = 0;
            var restored = ClosedHotel();
            restored.RestoreFrom(saved);
            Assert.That(restored.Journey.State.recoverySigned, Is.True);
            Assert.That(restored.Journey.State.recoveryPrincipal, Is.EqualTo(amount - 77));
            Assert.That(restored.Payroll.Owed, Is.Zero);
            Assert.That(restored.Renovations.Active.Count, Is.EqualTo(1));
            var job = restored.Renovations.Active[0];
            Assert.That(job.planKind, Is.EqualTo(RenovationPlanKind.Standard));
            Assert.That(job.roomNumbers, Is.EqualTo(q.rooms));
            Assert.That(job.daysRemaining, Is.EqualTo(q.days));
            for (int i = 0; i < q.days; i++)
            {
                restored.BeginDay();
                restored.RunToEndOfDay();
                restored.SettleDay();
                restored.Clock.BeginNextDay();
            }
            Assert.That(restored.Renovations.Active, Is.Empty);
            foreach (int room in q.rooms)
            {
                Assert.That(restored.Rooms.At(room).state, Is.EqualTo(RoomSimState.Dirty));
                Assert.That(restored.Rooms.At(room).tier, Is.EqualTo(RoomTier.Old));
                Assert.That(restored.Furniture.RequiredFurnitureWorking(room), Is.True);
            }
            Assert.That(restored.Journey.State.renovated.Count, Is.EqualTo(6));
        }

        [Test]
        public void RepaidContractStillBlocksRepeat_ExistingJourneyDefaultsToUnsigned()
        {
            var sim = ClosedHotel();
            sim.Journey.Restore(new HotelJourneyState());
            Assert.That(sim.TryQuoteRecovery(0, out var q), Is.True);
            Assert.That(sim.TrySignRecovery(0, q, out _), Is.True);
            sim.Journey.State.recoveryPrincipal = 0;
            var secondCrisis = ClosedHotel();
            secondCrisis.Journey.Restore(sim.Journey.Capture());
            Assert.That(secondCrisis.Journey.State.recoverySigned, Is.True);
            Assert.That(secondCrisis.TryQuoteRecovery(0, out _), Is.False);
        }
    }
}
