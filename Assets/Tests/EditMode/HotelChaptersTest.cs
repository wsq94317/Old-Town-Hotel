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
