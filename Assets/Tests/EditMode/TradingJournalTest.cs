using System.Linq;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class TradingJournalTest
    {
        private static HotelSim Inn()
        {
            var rooms = Enumerable.Range(201,10).Select(n=>new RoomDefinition(n,1,1,
                Room2DRoomCategory.Single,RoomTier.Old,RoomSimState.Ready)).ToArray();
            var staff = new StaffRoster();
            staff.Register(new StaffMember(StaffRole.Reception,"Sam",50));
            var hotel = new HotelSim(new RoomLedger(rooms),staff,RoomRateTable.Default,
                new DemandConfig(0,0,0,0),2000,17,scale:HotelScale.LaneInn);
            hotel.FurnishInheritedRooms();
            return hotel;
        }

        private static TradingDay Close(HotelSim s, int other = 0)
        {
            s.RecordMiscIncome(other);
            s.RunToEndOfDay();
            s.SettleDay(supplies:12,capitalisedInterest:7);
            s.Clock.BeginNextDay();
            return s.Journal.Latest;
        }

        [Test]
        public void AnActualSaleUsesTheLedgerAndKeepsTipsOutsideOperatingProfit()
        {
            var s=Inn();
            s.Bookings.Add(BookingChannels.PlatformAId,1,1,RoomTier.Old,123,GuestSegment.Budget,1);
            s.BeginDay();
            GuestKey Layout(int n,int q)=>new GuestKey(n,n-200,n%2==0,q);
            var offer=s.PreviewKeys(Layout);
            Assert.That(offer,Is.Not.Null);
            int room=offer.choices.First(k=>offer.Matches(k.room)).room;
            Assert.That(s.HandOverKey(offer.ticket,room,Layout,out int tip));
            Assert.That(tip,Is.Positive);
            var row=Close(s,25);
            var bill=s.LastRoomBills.Single();
            Assert.That(row.day,Is.EqualTo(1));
            Assert.That(row.nights,Is.EqualTo(1));
            Assert.That(row.property,Is.EqualTo(HotelScale.LaneInn));
            Assert.That(row.RoomSales,Is.EqualTo(bill.Net));
            Assert.That(row.fees,Is.EqualTo(bill.commission).And.Positive);
            Assert.That(row.wages,Is.EqualTo(50));
            Assert.That(row.tips,Is.EqualTo(tip));
            Assert.That(row.interest,Is.EqualTo(7));
            Assert.That(row.Expenses,Is.EqualTo(12));
            Assert.That(row.profit,Is.EqualTo(bill.Net+25-50-7-12));
            Assert.That(row.profit,Is.EqualTo(s.OperatingProfit(7)));
            s.PayWages();
            s.CollectSafebox();
            s.PayLoanInstallment(30);
            Assert.That(s.Journal.Latest,Is.EqualTo(row));
        }

        [Test]
        public void TheWeekRollsWhileTheFirstRecordAndItsHotelSurviveARealMove()
        {
            var s=Inn();
            for(int i=0; i<9; ++i)
            {
                s.BeginDay();
                var row=Close(s,i==0?2000:130+i*21);
                s.CollectSafebox();
                s.PayWages();
                Assert.That(row.record,Is.EqualTo(i==0));
            }
            Assert.That(s.Journal.firstDay,Is.EqualTo(1));
            Assert.That(s.Journal.entries.Select(x=>x.day),Is.EqualTo(Enumerable.Range(3,7)));
            Assert.That(s.Journal.Profit,Is.EqualTo(s.Journal.entries.Sum(x=>x.profit)));
            s.Safebox.RestoreFromSave(2,0);
            Assert.That(s.TryPrepareExpansion(HotelScale.Townhouse,out var moved));
            s.Journal.entries.Clear();
            var rooms = Enumerable.Range(0,20).Select(i=>HotelGrowth.RoomNumber(HotelScale.Townhouse,i))
                .Select(n=>new RoomDefinition(n,n/100-1,n/100-1,Room2DRoomCategory.Single,RoomTier.Old,RoomSimState.Ready));
            var next=new HotelSim(new RoomLedger(rooms.ToArray()),new StaffRoster(),RoomRateTable.Default,
                new DemandConfig(0,0,0,0),2000,18,scale:HotelScale.Townhouse);
            next.RestoreFrom(moved);
            Assert.That(next.Journal.best.day,Is.EqualTo(1));
            Assert.That(next.Journal.best.property,Is.EqualTo(HotelScale.LaneInn));
            Assert.That(next.Journal.entries.Count,Is.EqualTo(7));
            next.BeginDay();
            var latest=Close(next,5000);
            Assert.That(latest.record);
            Assert.That(next.Journal.best.property,Is.EqualTo(HotelScale.Townhouse));
            Assert.That(next.Journal.entries.Select(x=>x.day),Is.EqualTo(Enumerable.Range(4,7)));
            Assert.That(moved.journey.trading.Latest.day,Is.EqualTo(9));
        }

        [Test]
        public void MorningActionsAreReceiptedAgainstTheCloseAndSurviveReload()
        {
            var s=Inn();
            s.BeginDay();
            var row=Close(s,300);
            int box=s.Safebox.Balance;
            Assert.That(s.Journal.MorningFor(1).HasActivity,Is.False);
            Assert.That(s.CollectSafebox(),Is.EqualTo(box).And.Positive);
            Assert.That(s.CollectSafebox(),Is.Zero);
            Assert.That(s.PayWages().paid,Is.EqualTo(50));
            var data=new SimState();
            s.CaptureTo(data);
            var copy=Inn();
            copy.RestoreFrom(data);
            Assert.That(copy.PayWages().paid,Is.Zero);
            Assert.That(copy.PayLoanInstallment(56),Is.EqualTo(56));
            var r=copy.Journal.MorningFor(1);
            Assert.That(r.collected,Is.EqualTo(box));
            Assert.That(r.wagesPaid,Is.EqualTo(50));
            Assert.That(r.loanPaid,Is.EqualTo(56));
            Assert.That(r.fromSafe,Is.Zero);
            Assert.That(copy.Journal.Latest,Is.EqualTo(row));
            Assert.That(data.journey.trading.MorningFor(1).loanPaid,Is.Zero);
            copy.BeginDay();
            Assert.That(copy.PayLoanInstallment(17),Is.EqualTo(17));
            Assert.That(copy.Journal.MorningFor(1),Is.EqualTo(r));
            Close(copy,290);
            Assert.That(copy.Journal.MorningFor(2).HasActivity,Is.False);
            Assert.That(copy.Journal.MorningFor(1),Is.EqualTo(r));
        }

        [Test]
        public void MorningPaymentsCanUseTheSafeWithoutRecordingASecondCashCollection()
        {
            var s=Inn();
            s.BeginDay();
            Close(s,350);
            Assert.That(s.TrySpendCash(s.Cash-15));
            int safe=s.Safebox.Balance;
            Assert.That(s.PayWages().paid,Is.EqualTo(50));
            Assert.That(s.PayLoanInstallment(45),Is.EqualTo(45));
            Assert.That(s.Journal.MorningFor(1).fromSafe,Is.EqualTo(80));
            Assert.That(s.CollectSafebox(),Is.EqualTo(safe-80).And.Positive);
            var paid=s.Journal.MorningFor(1);
            Assert.That(paid.collected+paid.fromSafe,Is.EqualTo(safe));
            Assert.That(paid.wagesPaid+paid.loanPaid-paid.fromSafe,Is.EqualTo(15));
        }

        [Test]
        public void EarlierLogsRemainUnknownUntilTheNextRealClose()
        {
            var s=Inn();
            s.BeginDay();
            Close(s,340);
            var data=new SimState();
            s.CaptureTo(data);
            data.journey.trading.mornings=null;
            var copy=Inn();
            copy.RestoreFrom(data);
            copy.CollectSafebox();
            copy.PayWages();
            Assert.That(copy.Journal.MorningFor(1).Exists,Is.False);
            for(int i=0;i<9;i++)
            {
                copy.BeginDay();
                Close(copy,100);
                copy.PayWages();
            }
            Assert.That(copy.Journal.mornings.Count,Is.EqualTo(TradingJournal.Capacity));
            Assert.That(copy.Journal.mornings.Select(r=>r.day),Is.EqualTo(copy.Journal.entries.Select(r=>r.day)));
            Assert.That(copy.Journal.MorningFor(10).wagesPaid,Is.Positive);
        }

        [Test]
        public void AShortfallDoesNotSetARecordAndATieKeepsTheFirstDate()
        {
            var s=Inn();
            s.BeginDay();
            var loss=Close(s);
            Assert.That(loss.profit,Is.Negative);
            Assert.That(s.Journal.best.Exists,Is.False);
            s.PayWages();
            s.BeginDay();
            var a=Close(s,175);
            s.PayWages();
            s.BeginDay();
            var b=Close(s,175);
            Assert.That(a.profit,Is.EqualTo(b.profit));
            Assert.That(a.record);
            Assert.That(b.record,Is.False);
            Assert.That(s.Journal.best.day,Is.EqualTo(2));
        }

        [Test]
        public void OldSavesStartOnTheNextCloseAndNeverInventDates()
        {
            var s=Inn();
            s.BeginDay();
            Close(s,170);
            var data=new SimState();
            s.CaptureTo(data);
            data.journey.trading=null;
            var copy=Inn();
            copy.RestoreFrom(data);
            Assert.That(copy.Journal.entries,Is.Empty);
            Assert.That(copy.Journal.best.Exists,Is.False);
            copy.RecordDebtCleared();
            copy.BeginDay();
            copy.RecordDebtCleared();
            Close(copy,190);
            Assert.That(copy.Journal.debtClearedDay,Is.EqualTo(1));
            Assert.That(copy.Journal.firstDay,Is.EqualTo(2));
            Assert.That(copy.Journal.entries.Count,Is.EqualTo(1));
            Assert.That(copy.Journal.best.day,Is.EqualTo(2));
        }
    }
}
