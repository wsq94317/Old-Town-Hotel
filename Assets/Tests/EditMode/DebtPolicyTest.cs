using NUnit.Framework;

// 债务服务策略：还款按昨日净利分成、固定额作上限。
// 断言的是"不会把玩家泵到 0"这条性质本身，不是任何一档具体数字——
// profitShare / cap 都是会调的旋钮。
namespace OldTownHotel.Tests.EditMode
{
    [TestFixture]
    public class DebtPolicyTest
    {
        private const int Cap = 150;

        private static HotelSim Close(int sales=301, int cash=1000, HotelScale scale=HotelScale.LaneInn)
        {
            var rooms = new System.Collections.Generic.List<RoomDefinition>();
            for (int i=0; i<HotelGrowth.RoomCount(scale); ++i)
            {
                int n=HotelGrowth.RoomNumber(scale,i);
                rooms.Add(new RoomDefinition(n,n/100-1,n/100-1,Room2DRoomCategory.Single,RoomTier.Old,RoomSimState.Ruined));
            }
            var staff = new StaffRoster();
            staff.StartShift(staff.Register(new StaffMember(StaffRole.Reception,"Ada",150)));
            var sim = new HotelSim(new RoomLedger(rooms),staff,RoomRateTable.Default,DemandConfig.Default,
                cash,42,scale:scale);
            sim.RecordMiscIncome(sales);
            sim.Clock.JumpTo(1,SimClock.DayEndMinute);
            sim.SettleDay(capitalisedInterest:9);
            sim.Clock.BeginNextDay();
            Assert.That(sim.WagesAccruedToday, Is.EqualTo(150));
            return sim;
        }

        [Test]
        public void BothManagersRepayFromTheProfitShownOnTheLedger()
        {
            var sim=Close();
            Assert.That(sim.OperatingProfit(9),Is.EqualTo(142));
            Assert.That(sim.SuggestedInstallment(18009,9),Is.EqualTo(50));
            Assert.That(sim.SuggestedInstallment(18009,9,true),Is.EqualTo(50));
            sim.PayWages();
            sim.CollectSafebox();
            Assert.That(sim.SuggestedInstallment(18009,9),Is.EqualTo(50));
            Assert.That(sim.SuggestedInstallment(39,9),Is.EqualTo(39));
            Assert.That(sim.SuggestedInstallment(0,9),Is.Zero);
        }

        [Test]
        public void MorningAndDelegatedManagerRespectARecordedInstallmentAcrossSave()
        {
            var sim=Close();
            Assert.That(sim.PayLoanInstallment(50),Is.EqualTo(50));
            var save=new SimState();
            sim.CaptureTo(save);
            var copy=Close();
            copy.RestoreFrom(save);
            Assert.That(copy.SuggestedInstallment(17959,9),Is.Zero);
            Assert.That(copy.SuggestedInstallment(17959,9,true),Is.Zero);
            copy.BeginDay(true);
            Assert.That(copy.Credit.PaidToday,Is.False);
            Assert.That(copy.SuggestedInstallment(17959,9),Is.Zero);
        }

        [Test]
        public void ReserveUnpaidWagesAndOnlySpendOverflowAfterRecovery()
        {
            var sim=Close(301,0);
            sim.Payroll.Restore(PayrollCycle.Weekly,280,3,0);
            sim.Overflow.RestoreFromSave(120);
            Assert.That(sim.SuggestedInstallment(18009,9),Is.EqualTo(21));
            Assert.That(sim.SuggestedInstallment(18009,9,afterRecovery:true),Is.EqualTo(50));
            sim.PayWages();
            Assert.That(sim.SuggestedInstallment(18009,9),Is.EqualTo(21));
            sim.RecoverOverflow();
            Assert.That(sim.SuggestedInstallment(18009,9),Is.EqualTo(50));
        }

        [Test]
        public void LossPaysTokenOnlyWhenThereIsMoneyAfterWagesAndBigNightsCap()
        {
            Assert.That(Close(80,0).SuggestedInstallment(18009,9),Is.Zero);
            Assert.That(Close(80).SuggestedInstallment(18009,9),Is.EqualTo(10));
            Assert.That(Close(5000).SuggestedInstallment(18009,9),Is.EqualTo(150));
        }

        [Test]
        public void ClassicKeepsItsExistingMorningAndDelegationTerms()
        {
            var sim=Close(scale:HotelScale.Classic);
            Assert.That(sim.SuggestedInstallment(18009,9),Is.EqualTo(105));
            Assert.That(sim.SuggestedInstallment(18009,9,true),Is.EqualTo(53));
        }

        [TestCase(HotelScale.Classic,150)]
        [TestCase(HotelScale.LaneInn,150)]
        [TestCase(HotelScale.Townhouse,300)]
        [TestCase(HotelScale.Courtyard,600)]
        [TestCase(HotelScale.Grand,1500)]
        public void ExtraPrincipalIsBoundedByTheHotelAndCanBePreviewedWithoutCharging(HotelScale size,int cap)
        {
            var sim=Close(6000,10000,size);
            Assert.That(sim.GrowthInstallmentLimit,Is.EqualTo(cap));
            Assert.That(sim.SuggestedInstallment(18009,9,previewSmall:true),Is.EqualTo(150));
            Assert.That(sim.SuggestedInstallment(18009,9),Is.EqualTo(cap));
            Assert.That(sim.SuggestedInstallment(18009,9,true),Is.EqualTo(cap));
            Assert.That(sim.SuggestedInstallment(121,9),Is.EqualTo(121));
            Assert.That(sim.Cash,Is.EqualTo(10000));
            Assert.That(sim.SetSmallInstallments(true),Is.EqualTo(cap>150));
            Assert.That(sim.SetSmallInstallments(true),Is.False);
            Assert.That(sim.SuggestedInstallment(18009,9),Is.EqualTo(150));
            Assert.That(sim.SuggestedInstallment(18009,9,previewSmall:false),Is.EqualTo(cap));
        }

        [Test]
        public void OnlySurplusAfterWagesAndReserveCanIncreaseTheInstallment()
        {
            var sim=Close(6000,5800,HotelScale.Grand);
            int free=sim.Cash+sim.Safebox.Balance-sim.Payroll.Owed;
            int due=sim.SuggestedInstallment(18009,9);
            Assert.That(due,Is.EqualTo(free-6000).And.GreaterThan(150));
            Assert.That(sim.SuggestedInstallment(18009,9,afterRecovery:true),Is.EqualTo(1500));
            sim.PayWages();
            sim.CollectSafebox();
            Assert.That(sim.SuggestedInstallment(18009,9,true),Is.EqualTo(due));
            sim.PayLoanInstallment(due);
            Assert.That(sim.Cash,Is.EqualTo(6000));
            Assert.That(sim.SuggestedInstallment(18009,9),Is.Zero);
            Assert.That(Close(6000,2400,HotelScale.Grand).SuggestedInstallment(18009,9),Is.EqualTo(150));
            Assert.That(Close(301,15000,HotelScale.Grand).SuggestedInstallment(18009,9),Is.EqualTo(50));
        }

        [Test]
        public void GrowthCannotRaiseLastNightsBillAndThePlayersChoiceSurvivesSave()
        {
            var s=Close(6000,14000,HotelScale.Townhouse);
            s.SetSmallInstallments(true);
            s.Safebox.RestoreFromSave(3,s.Safebox.Balance);
            s.Journey.State.sales.total=s.PropertySales.Goal;
            Assert.That(s.TryPrepareExpansion(HotelScale.Courtyard, out var save),Is.True);
            s.SetSmallInstallments(false);
            var next=Close(6000,14000,HotelScale.Courtyard);
            next.RestoreFrom(save);
            Assert.That(next.KeepSmallInstallments);
            Assert.That(next.GrowthInstallmentLimit,Is.EqualTo(300));
            Assert.That(next.SuggestedInstallment(18009,9),Is.EqualTo(150));
            next.SetSmallInstallments(false);
            Assert.That(next.SuggestedInstallment(18009,9),Is.EqualTo(300));
            next.Journey.State.settledProperty=HotelScale.Classic;
            Assert.That(next.SuggestedInstallment(18009,9),Is.EqualTo(150));
            next.BeginDay(true);
            Assert.That(next.GrowthInstallmentLimit,Is.EqualTo(600));
        }

        [Test]
        public void NoDebt_NoRepayment()
        {
            Assert.That(DebtPolicy.ScheduledRepaymentFor(0, yesterdayNetProfit: 500, cashOnHand: 900, cap: Cap),
                        Is.EqualTo(0));
        }

        [Test]
        public void EarnMore_RepayMore_UpToTheCap()
        {
            int lean = DebtPolicy.ScheduledRepaymentFor(50000, yesterdayNetProfit: 100, cashOnHand: 300, cap: Cap);
            int fat = DebtPolicy.ScheduledRepaymentFor(50000, yesterdayNetProfit: 300, cashOnHand: 900, cap: Cap);

            Assert.That(fat, Is.GreaterThan(lean), "赚得多就该还得多");
            Assert.That(DebtPolicy.ScheduledRepaymentFor(50000, 100000, 100000, Cap),
                        Is.EqualTo(Cap), "单日上限封顶");
        }

        // 这条是这个类存在的理由。固定 $150/天配上"收入不够就从 Cash 垫付"
        // 等于一台抽水泵：玩家从保险箱收多少当天就被抽走多少，现金永远钉在 $0，
        // 攒不出任何一笔投资的首付（100 天实测卡死在 14 间房、债务还反涨）。
        [Test]
        public void LosingDay_LeavesEnoughToEverAccumulate()
        {
            // 亏损日：只象征性还一点，绝不按上限硬扣
            int onALoss = DebtPolicy.ScheduledRepaymentFor(183000, yesterdayNetProfit: 0, cashOnHand: 2000, cap: Cap);

            Assert.That(onALoss, Is.GreaterThan(0), "债务曲线要始终在动，不能完全停手");
            Assert.That(onALoss, Is.LessThan(Cap), "亏损日不该按上限硬扣——那就是把玩家泵到 0 的那台泵");

            // 连续亏损日也攒得下钱：还款额远小于手上的现金
            Assert.That(onALoss * 10, Is.LessThan(2000),
                        "十个亏损日的还款加起来仍远小于本金，玩家攒得出首付");
        }

        [Test]
        public void BrokeAndLosing_PaysNothing()
        {
            Assert.That(DebtPolicy.ScheduledRepaymentFor(183000, yesterdayNetProfit: 0, cashOnHand: 0, cap: Cap),
                        Is.EqualTo(0), "身无分文时不该凭空扣钱（欠薪链只该源于真实亏损）");
        }

        [Test]
        public void NeverOverpaysTheRemainingBalance()
        {
            Assert.That(DebtPolicy.ScheduledRepaymentFor(40, yesterdayNetProfit: 5000, cashOnHand: 9000, cap: Cap),
                        Is.EqualTo(40), "最后一笔只还剩下的那点");
        }
    }
}
