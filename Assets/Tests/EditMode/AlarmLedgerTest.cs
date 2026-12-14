using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class AlarmLedgerTest
    {
        private HotelSim Build()
        {
            var rooms = new[] { new RoomDefinition(201,1,1,Room2DRoomCategory.Single,RoomTier.Old,RoomSimState.Ready) };
            var s = new HotelSim(new RoomLedger(rooms),new StaffRoster(),RoomRateTable.Default,
                new DemandConfig(0,0,0,0),2000,77);
            s.BeginDay();
            s.Rooms.SetState(201,RoomSimState.Occupied);
            return s;
        }

        [TestCase(true,.3,AlarmOutcome.GuestPaid,0)]
        [TestCase(true,.29,AlarmOutcome.CardDeclined,240)]
        [TestCase(false,.8,AlarmOutcome.Insured,80)]
        public void ClosingChargesOnlyTheHotelPortionAndNeverInventsSales(bool challenge,double draw,
            AlarmOutcome outcome,int cost)
        {
            var s = Build();
            Assert.That(!s.TryOpenAlarm(202,draw));
            s.Rooms.SetState(201,RoomSimState.Ready);
            Assert.That(!s.TryOpenAlarm(201,draw));
            s.Rooms.SetState(201,RoomSimState.Occupied);
            Assert.That(s.TryOpenAlarm(201,draw));
            var first = s.Alarm;
            var state = s.Journey.Capture();
            s.Journey.Restore(state);
            Assert.That(s.AlarmPending);
            Assert.That(!s.DecideAlarm(first,challenge));
            Assert.That(!s.TryOpenAlarm(201,.4));
            Assert.That(s.DecideAlarm(s.Alarm,challenge));
            Assert.That(s.Alarm.outcome,Is.EqualTo(outcome));
            Assert.That(s.Alarm.Insurer+s.Alarm.Recovered+s.AlarmChargeToday,Is.EqualTo(1615));
            Assert.That(s.AlarmChargeToday,Is.EqualTo(cost));
            Assert.That(!s.DecideAlarm(s.Alarm,!challenge));
            Assert.That(!s.TryOpenAlarm(201,.3));
            Assert.That(s.Cash,Is.EqualTo(2000));
            s.RecordMiscIncome(350);
            var receipt = s.SettleDay();
            Assert.That(receipt.NetProfit,Is.EqualTo(350-cost));
            Assert.That(s.Cash,Is.EqualTo(2000));
            Assert.That(s.GrossIncomeToday,Is.EqualTo(350));
            s.Clock.BeginNextDay();
            Assert.That(s.AlarmChargeToday,Is.Zero);
            Assert.That(!s.AlarmPending);
        }

        [Test]
        public void DeadlineAndUnattendedCloseApplyOnePolicyShareEvenWithoutSales()
        {
            var s = Build();
            Assert.That(s.TryOpenAlarm(201,.8));
            Assert.That(!s.RouteLateAlarm());
            s.Clock.JumpTo(1,s.Alarm.deadline);
            Assert.That(!s.DecideAlarm(s.Alarm,true));
            Assert.That(s.RouteLateAlarm());
            Assert.That(!s.RouteLateAlarm());
            s.SettleDay();
            Assert.That(s.Cash,Is.EqualTo(1920));
            var other=Build();
            Assert.That(other.TryOpenAlarm(201,.8));
            other.SettleDay();
            Assert.That(other.Cash,Is.EqualTo(s.Cash));
            Assert.That(other.Alarm.outcome,Is.EqualTo(AlarmOutcome.FrontDesk));
            other.Journey.Restore(new HotelJourneyState { alarm=null });
            Assert.That(other.AlarmPending,Is.False);
        }
    }
}
