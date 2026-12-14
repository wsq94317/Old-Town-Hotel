using System.Collections.Generic;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    [TestFixture]
    public class HotelChaptersTest
    {
        private static HotelSim NewHotel(int roomCount, int improvements, int streak = 3)
        {
            var rooms = new List<RoomDefinition>();
            for (int i = 1; i <= roomCount; i++)
                rooms.Add(new RoomDefinition(200 + i, 1, 1, Room2DRoomCategory.Single,
                    RoomTier.Old, RoomSimState.Ready));
            var s = new HotelSim(new RoomLedger(rooms), new StaffRoster(), RoomRateTable.Default,
                DemandConfig.Default, 2400, 76);
            s.Journey.CheckIn();
            s.Journey.Collect(50);
            s.Journey.RestoreRoom(201);
            for (int i = 1; i <= improvements; i++) s.Journey.RenovateRoom(200 + i);
            s.Journey.State.longestStreak = streak;
            return s;
        }

        [TestCase(12, 1, 2)]
        [TestCase(11, 3, 1)]
        [TestCase(8, 4, 2)]
        [TestCase(13, 12, 3)]
        [TestCase(48, 1, 4)]
        [TestCase(42, 40, 5)]
        [TestCase(80, 1, 5)]
        public void ClaimBothBusinessRoutesOncePerLevel(int rooms, int upgraded, int target)
        {
            var s = NewHotel(rooms, upgraded);
            Assert.That(s.CanClaimChapter, Is.False);
            s.SettleDay();
            int cash = s.Cash;
            int balance = s.Safebox.Balance;
            for (int level = 1; level < target; ++level)
            {
                Assert.That(s.ClaimChapterUpgrade(level), Is.True);
                Assert.That(s.ClaimChapterUpgrade(level), Is.False);
            }
            Assert.That(s.Safebox.Level, Is.EqualTo(target));
            Assert.That(s.CanClaimChapter, Is.False);
            Assert.That(s.Cash, Is.EqualTo(cash));
            Assert.That(s.Safebox.Balance, Is.EqualTo(balance));
        }

        [Test]
        public void FourthDaySuggestionsShowTheSameTargetsAsClosingAndOnlyCountFinishedWork()
        {
            var s = NewHotel(12, 1);
            Assert.That(HotelSim.ChapterCount, Is.EqualTo(SafeboxLevels.MaxLevel - 1));
            for (int level = 1; level <= HotelSim.ChapterCount; level++)
            {
                s.Safebox.RestoreFromSave(level, 0);
                Assert.That(s.NextWingSize, Is.EqualTo(HotelSim.WingTarget(level)));
                Assert.That(s.NextWorkshopSize, Is.EqualTo(HotelSim.WorkshopTarget(level)));
                Assert.That(s.NextSafeCapacity, Is.EqualTo(SafeboxLevels.CapacityFor(level + 1)));
            }
            s.Safebox.RestoreFromSave(1, 0);
            s.Rooms.SetState(212, RoomSimState.Ruined);
            Assert.That(s.TryStartJunkClearing(212, out _), Is.True);
            Assert.That(s.MeetsCurrentTargets, Is.False);
            s.ApplyJunkClearingVisit(212, JunkClearingModel.WorkUnitsPerRoom);
            Assert.That(s.Rooms.At(212).state, Is.EqualTo(RoomSimState.Dirty));
            Assert.That(s.MeetsCurrentTargets, Is.True);
            Assert.That(s.CanClaimChapter, Is.False);
            s.Rooms.SetState(208, RoomSimState.Blocked);
            s.SettleDay();
            Assert.That(s.CanClaimChapter, Is.False);
        }

        private static HotelSim BrokenAtClose(int rooms, int improved, params int[] faults)
        {
            var s = NewHotel(rooms, improved);
            s.Materials.RestoreFromSave(3);
            foreach (int n in faults)
            {
                s.Furniture.FurnishDerelictRoom(n, .64f, .87f);
                s.Furniture.InRoom(n)[0].faultLineIndex = 0;
            }
            s.SettleDay();
            s.Clock.BeginNextDay();
            return s;
        }

        [TestCase(12,1,212)]
        [TestCase(9,4,204)]
        public void OneLostRoomHasAnExpiringInspectionWithOneRealCost(int rooms, int refits, int n)
        {
            var s = BrokenAtClose(rooms,refits,n);
            var missed = s.Inspection;
            Assert.That(missed.MissedOvernight);
            Assert.That(missed.openBefore,Is.EqualTo(rooms));
            Assert.That(missed.openAfter,Is.EqualTo(rooms-1));
            Assert.That(missed.recheckRoom,Is.EqualTo(n));
            Assert.That(!s.CanClaimChapter);
            var state = new SimState();
            s.CaptureTo(state);
            var loaded = NewHotel(rooms,refits);
            loaded.RestoreFrom(state);
            Assert.That(loaded.CanRecheck);
            Assert.That(!loaded.TryRecheck(missed,false));
            var q = loaded.Inspection;
            int cash = loaded.Cash, balance = loaded.Safebox.Balance;
            float age = loaded.Furniture.InRoom(n)[0].newness;
            Assert.That(!loaded.TryRecheck(q,true));
            Assert.That(loaded.TryRecheck(q,false));
            Assert.That(loaded.Rooms.At(n).state,Is.EqualTo(RoomSimState.Dirty));
            Assert.That(loaded.ServiceableRooms,Is.EqualTo(rooms));
            Assert.That(loaded.ServiceableRenovations,Is.EqualTo(refits));
            Assert.That(loaded.Furniture.InRoom(n)[0].newness,Is.EqualTo(age));
            Assert.That(q.rechecked && q.Passed);
            Assert.That(!state.journey.inspection.rechecked);
            Assert.That(!loaded.TryRecheck(q,false));
            Assert.That(loaded.Materials.Stock,Is.EqualTo(1));
            Assert.That(loaded.Cash,Is.EqualTo(cash));
            Assert.That(loaded.Safebox.Balance,Is.EqualTo(balance));
            loaded.CaptureTo(state);
            s.RestoreFrom(state);
            Assert.That(!s.CanRecheck);
            Assert.That(s.ClaimChapterUpgrade(1));
            Assert.That(!s.ClaimChapterUpgrade(1));
            Assert.That(s.Inspection.rechecked);
        }

        [Test]
        public void RecheckDoesNotRepairWrecksOrSpendAfterOpeningOrWhenShort()
        {
            var s = BrokenAtClose(12,1,211);
            var item = s.Furniture.InRoom(211)[0];
            item.wrecked=true;
            Assert.That(!s.CanRecheck);
            item.wrecked=false;
            item.repairDaysRemaining=1;
            Assert.That(!s.CanRecheck);
            item.repairDaysRemaining=0;
            s.Materials.RestoreFromSave(1);
            Assert.That(!s.TryRecheck(s.Inspection,false));
            Assert.That(s.Materials.Stock, Is.EqualTo(1));
            Assert.That(item.IsFaulted);
            s.Materials.Add(3);
            Assert.That(s.CanRecheck);
            s.BeginDay();
            Assert.That(!s.TryRecheck(s.Inspection,false));
            Assert.That(!s.CanClaimChapter);
            Assert.That(s.Materials.Stock, Is.EqualTo(4));
        }

        [Test]
        public void OnlyOfferAReviewWhichCanTurnTheVerdict()
        {
            var several = BrokenAtClose(12,1,210,211);
            Assert.That(several.Inspection.lostCount,Is.EqualTo(2));
            Assert.That(!several.CanRecheck);
            var notYet = BrokenAtClose(11,2,208);
            Assert.That(!notYet.Inspection.MissedOvernight && !notYet.CanRecheck);
            var passed = BrokenAtClose(12,4,208);
            Assert.That(passed.CanClaimChapter && !passed.CanRecheck);
            var warranty = BrokenAtClose(12,1,201);
            Assert.That(!warranty.TryRecheck(warranty.Inspection,false));
            Assert.That(warranty.TryRecheck(warranty.Inspection,true));
            Assert.That(warranty.Materials.Stock,Is.EqualTo(3));
            Assert.That(warranty.Journey.State.warrantyRoom,Is.EqualTo(201));
            warranty.Journey.Restore(new HotelJourneyState { inspection=null });
            Assert.That(!warranty.CanRecheck);
        }

        [Test]
        public void ClosingInspectionWaitsForAProfitableStreak()
        {
            var s = NewHotel(50, 5, 2);
            s.SettleDay();
            Assert.That(s.CanClaimChapter, Is.False);
        }

        [Test]
        public void MissingAndBrokenRoomsDoNotCountButBankedAwardSurvivesDamageAndSave()
        {
            var s = NewHotel(12, 4);
            s.Rooms.SetState(201, RoomSimState.Blocked);
            Assert.That(s.ServiceableRooms, Is.EqualTo(11));
            Assert.That(s.ServiceableRenovations, Is.EqualTo(3));
            s.Rooms.SetState(201, RoomSimState.Ready);
            s.SettleDay();
            s.Rooms.SetState(201, RoomSimState.Blocked);
            var state = new SimState();
            s.CaptureTo(state);
            var loaded = NewHotel(12, 4);
            loaded.RestoreFrom(state);
            Assert.That(loaded.ClaimChapterUpgrade(1), Is.True);
            loaded.CaptureTo(state);
            s.RestoreFrom(state);
            Assert.That(s.ClaimChapterUpgrade(1), Is.False);
            Assert.That(s.Safebox.Capacity, Is.EqualTo(1200));
        }

        [Test]
        public void ClosedRoomsCanOnlyBackOneLimitedBridgeAcrossSplitDrawsAndSaves()
        {
            var s = NewHotel(8, 1);
            s.Credit.Restore(100, 0);
            var large = s.CreditOffer(242000, 0);
            Assert.That(large.ordinary, Is.Zero);
            Assert.That(large.Total, Is.EqualTo(10000));
            Assert.That(s.RecordCreditDraw(large, 10001), Is.False);
            Assert.That(s.RecordCreditDraw(large, 6500), Is.True);
            var state = new SimState();
            s.CaptureTo(state);
            var after = NewHotel(8, 1);
            after.RestoreFrom(state);
            var residual = after.CreditOffer(235500, 0);
            Assert.That(residual.Total, Is.EqualTo(3500));
            Assert.That(after.RecordCreditDraw(residual, 3500), Is.True);
            Assert.That(after.CreditOffer(232000, 0).Total, Is.Zero);
            after.RecordPrincipalPayment(250);
            Assert.That(after.CreditOffer(232250, 0).Total, Is.EqualTo(250));
        }

        [Test]
        public void NeverExceedCollateralOrCountTheSameRepaymentTwice()
        {
            var s = NewHotel(8, 1);
            s.Credit.Restore(100, 0);
            var offer = s.CreditOffer(3100, 2900);
            Assert.That(offer.Total, Is.EqualTo(3100));
            Assert.That(s.RecordCreditDraw(offer, 3000), Is.True);
            Assert.That(s.Journey.State.workingCapitalDrawn, Is.EqualTo(100));
            s.Journey.State.recoveryPrincipal = 50;
            Assert.That(s.CreditOffer(3100, 2900).Total, Is.Zero);
            s.RecordPrincipalPayment(25);
            Assert.That(s.Journey.State.workingCapitalDrawn, Is.EqualTo(100));
            s.RecordPrincipalPayment(35);
            Assert.That(s.Journey.State.workingCapitalDrawn, Is.EqualTo(90));
            s.Credit.Restore(0, 5);
            Assert.That(s.CreditOffer(50000, 50000).Total, Is.Zero);
        }

        [Test]
        public void ActualPaymentsReleaseCreditWithoutRestoringTheOneTimeContract()
        {
            var s = NewHotel(8, 1);
            s.Journey.State.recoverySigned = true;
            s.Journey.State.recoveryPrincipal = 121;
            s.OffsetRecoveryPrincipal(-1);
            s.OffsetRecoveryPrincipal(120);
            Assert.That(s.RecoveryCreditLocked, Is.True);
            s.OffsetRecoveryPrincipal(100);
            Assert.That(s.RecoveryCreditLocked, Is.False);
            Assert.That(s.Journey.State.recoverySigned, Is.True);
        }
    }
}
