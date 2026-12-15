using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class GuestVisitTest
    {
        private static HotelSim Build()
        {
            var rooms = Enumerable.Range(201,10).Select(n => new RoomDefinition(n,1,1,
                Room2DRoomCategory.Single,RoomTier.Old,RoomSimState.Occupied)).ToArray();
            var sim = new HotelSim(new RoomLedger(rooms),new StaffRoster(),RoomRateTable.Default,
                DemandConfig.Default,700,28,scale:HotelScale.LaneInn);
            sim.FurnishInheritedRooms();
            return sim;
        }

        private static HotelSim Open()
        {
            var s=Build();
            var data=new SimState();
            s.CaptureTo(data);
            void Add(int room,GuestSegment segment,int wait,int channel,float quality,bool flaw=false)
            {
                data.runtime.stays.Add(new RuntimeStayEntry {room=room,stay=new HotelSim.Stay {
                    waitMinutes=wait,channelId=channel,segment=segment,delivered=quality,priceRatio=1f,
                    band=RoomTier.Old,nightlyRate=80,flawedRoom=flaw,nightsLeft=2,checkInMinute=550
                }});
            }
            Add(201,GuestSegment.Vip,9,BookingChannels.PlatformAId,.075f);
            Add(202,GuestSegment.Business,74,BookingChannels.PlatformBId,.075f);
            Add(203,GuestSegment.Budget,0,BookingChannels.DirectId,.7f);
            Add(204,GuestSegment.Budget,0,BookingChannels.PlatformCId,.05f,true);
            Add(205,GuestSegment.Business,10,BookingChannels.DirectId,.075f);
            s.RestoreFrom(data);
            Assert.That(s.DeskGraceMinutes,Is.EqualTo(10));
            s.Clock.JumpTo(1,900);
            return s;
        }

        private static HotelSim Reload(HotelSim sim)
        {
            var save = new SimState();
            sim.CaptureTo(save);
            var copy=Build();
            copy.RestoreFrom(save);
            return copy;
        }

        private static void Close(HotelSim s)
        {
            s.Clock.JumpTo(s.Clock.CurrentDay,SimClock.DayEndMinute);
            s.SettleDay();
            s.Clock.BeginNextDay();
        }

        [Test]
        public void AResponseIsNotCashAndOnlyThreeActualRoomBillsCanChange()
        {
            var calm=Open();
            var loud=Open();
            var call=new ServiceCall { day=1, minute=880, id="guest_fight", received=true };
            var a=calm.PreviewService(call,0);
            var b=loud.PreviewService(call,1);
            Assert.That(a.Count, Is.EqualTo(3));
            Assert.That(a.estimate,Is.GreaterThan(0));
            Assert.That(b.estimate,Is.LessThan(0));
            Assert.That(b.amount,Is.EqualTo(15));
            Assert.That(calm.LastService.day,Is.Zero);
            int cash=loud.Cash;
            int misc=loud.MiscIncomeToday;
            Assert.That(calm.TrySettleService(call,a));
            Assert.That(loud.TrySettleService(call,b));
            Assert.That(loud.Cash,Is.EqualTo(cash));
            loud=Reload(loud);
            Assert.That(loud.TrySettleService(call,b),Is.False);
            Assert.That(loud.MiscIncomeToday, Is.EqualTo(misc+15));
            Close(calm);
            Close(loud);
            Assert.That(calm.LastRoomBills.Sum(t=>t.serviceNet),Is.EqualTo(a.estimate));
            Assert.That(loud.LastRoomBills.Sum(t=>t.serviceNet),Is.EqualTo(b.estimate));
            Assert.That(calm.LastRoomBills.Where(t=>t.serviceScore!=0).Select(t=>t.room),
                Is.EquivalentTo(new[]{201,202,203}));
            Assert.That(calm.LastRoomBills.Sum(t=>t.Net)-loud.LastRoomBills.Sum(t=>t.Net),
                Is.EqualTo(a.estimate-b.estimate));
            Assert.That(calm.Reputation.Stars,Is.GreaterThan(loud.Reputation.Stars));
            loud.BeginDay();
            Assert.That(loud.PreviewRoomBill(201,out var tomorrow));
            Assert.That(tomorrow.serviceScore,Is.Zero);
        }

        [Test]
        public void BedroomIncidentRespectsGuestIdentityFeesAndALaterVisit()
        {
            var s=Open();
            var call=new ServiceCall { day=1, minute=880, id="bed_incident", received=true,room=201 };
            Assert.That(s.PreviewRoomBill(201,out var before));
            Assert.That(s.PreviewVisit(201,out var outdated));
            var cost=s.PreviewService(call,0);
            Assert.That(cost.Count,Is.EqualTo(1));
            Assert.That(cost.first,Is.EqualTo(201));
            call.room=204;
            Assert.That(s.TrySettleService(call,cost),Is.False);
            call.room=201;
            Assert.That(s.TrySettleService(call,cost));
            Assert.That(s.TryVisitGuest(outdated,outdated.wish,out _),Is.False);
            Assert.That(s.PreviewVisit(201,out var latest));
            Assert.That(s.TryVisitGuest(latest,latest.wish,out var after));
            Assert.That(after.Net,Is.EqualTo(before.Net+cost.estimate+after.Recovered));
            s=Reload(s);
            Close(s);
            var bill=s.LastRoomBills.Single(t=>t.room==201);
            Assert.That(bill.Net,Is.EqualTo(after.Net));
            Assert.That(bill.serviceNet,Is.EqualTo(cost.estimate));
            Assert.That(s.LastRoomBills.Count(t=>t.serviceScore!=0),Is.EqualTo(1));
        }

        [Test]
        public void InspectionDoesNotChargeTwiceAndAnOldChoiceOrExpiredCallDoesNothing()
        {
            var s=Open();
            var call=new ServiceCall { day=1,minute=880,id="health_inspector",received=true };
            var paid=s.PreviewService(call,0);
            var clean=s.PreviewService(call,1);
            Assert.That(clean.estimate,Is.Positive);
            s.Rooms.SetState(208,RoomSimState.Dirty);
            Assert.That(s.TrySettleService(call,clean),Is.False);
            Assert.That(s.PreviewService(call,1).estimate,Is.Negative);
            int cash=s.Cash;
            Assert.That(s.TrySettleService(call,paid));
            Assert.That(s.Cash,Is.EqualTo(cash-60));
            Assert.That(s.TrySettleService(call,paid),Is.False);
            s=Open();
            s.TrySpendCash(s.Cash-59);
            Assert.That(s.TrySettleService(call,paid),Is.False);
            Assert.That(s.LastService.day,Is.Zero);
            s.Clock.JumpTo(1,call.Deadline);
            Assert.That(s.TrySettleService(call,clean),Is.False);
            Assert.That(s.Cash,Is.EqualTo(59));
        }

        [Test]
        public void FollowUpMatchesGuestsActualStayAndOrdersByPossibleNetGain()
        {
            var sim=Open();
            Assert.That(sim.PreviewVisit(203,out _),Is.False);
            Assert.That(sim.PreviewVisit(206,out _),Is.False);
            var offers = new List<VisitOffer>();
            sim.ReadVisits(offers);
            Assert.That(offers.Count,Is.EqualTo(4));
            Assert.That(offers.Select(o=>o.bestNet-o.before.Net),Is.Ordered.Descending);
            Assert.That(offers.Single(o=>o.before.room==201).wish,Is.EqualTo(GuestComfort.Linen));
            Assert.That(offers.Single(o=>o.before.room==202).wish,Is.EqualTo(GuestComfort.Tea));
            Assert.That(offers.Single(o=>o.before.room==204).wish,Is.EqualTo(GuestComfort.Towels));
            Assert.That(offers.Single(o=>o.before.room==205).wish,Is.EqualTo(GuestComfort.Desk));
            Assert.That(sim.TodaysVisit.day,Is.Zero);
            Assert.That(sim.Breakdown.CountOf(ReputationCause.GuestVisit),Is.Zero);
        }

        [TestCase(201,true)]
        [TestCase(201,false)]
        [TestCase(202,true)]
        [TestCase(204,true)]
        [TestCase(205,true)]
        public void QuoteAndRecoveryUseOnlyTheExistingBillAndChannel(int number,bool match)
        {
            var sim=Open();
            int cash=sim.Cash,safe=sim.Safebox.Balance;
            var forecast=sim.PreviewTonight();
            Assert.That(sim.PreviewVisit(number,out var offer),Is.True);
            Assert.That(offer.bestNet,Is.GreaterThan(offer.otherNet));
            var pick=match?offer.wish:GuestComfort.Tea;
            Assert.That(sim.TryVisitGuest(offer,pick,out var result),Is.True);
            Assert.That(result.visit.Matched,Is.EqualTo(match));
            Assert.That(result.HasVisitComparison);
            Assert.That(result.satisfactionBeforeVisit,Is.EqualTo(offer.before.satisfaction));
            Assert.That(result.satisfaction,Is.GreaterThan(result.satisfactionBeforeVisit));
            var old = result;
            old.satisfactionBeforeVisit=0;
            Assert.That(old.HasVisitComparison,Is.False);
            Assert.That(result.Net,Is.EqualTo(match?offer.bestNet:offer.otherNet));
            Assert.That(result.Recovered,Is.EqualTo(result.Net-offer.before.Net));
            Assert.That(result.Recovered,Is.Positive);
            Assert.That(result.paid,Is.LessThanOrEqualTo(result.locked));
            Assert.That(sim.Cash,Is.EqualTo(cash));
            Assert.That(sim.Safebox.Balance,Is.EqualTo(safe));
            Assert.That(sim.RoomIncomeToday,Is.Zero);
            var improved=sim.PreviewTonight();
            Assert.That(improved.CurrentSales-improved.CurrentFees,
                Is.EqualTo(forecast.CurrentSales-forecast.CurrentFees+result.Recovered));
            Assert.That(sim.TryVisitGuest(offer,pick,out _),Is.False);
            Assert.That(sim.PreviewVisit(number==201?202:201,out _),Is.False);
            var loaded=Reload(sim);
            Assert.That(loaded.CanVisit,Is.False);
            Assert.That(loaded.PreviewRoomBill(number,out var other),Is.True);
            Assert.That(other,Is.EqualTo(result));
            Assert.That(loaded.Breakdown.CountOf(ReputationCause.GuestVisit),Is.Zero);
            Close(loaded);
            Assert.That(loaded.LastRoomBills.Single(b=>b.room==number),Is.EqualTo(result));
            Assert.That(loaded.LastRoomBills.Count(b=>b.visit.day>0),Is.EqualTo(1));
            Assert.That(loaded.Breakdown.CountOf(ReputationCause.GuestVisit),Is.EqualTo(1));
            Assert.That(loaded.LastRoomBills.Sum(b=>b.Net),Is.EqualTo(loaded.RoomIncomeToday-loaded.CommissionToday));
            var morning=Reload(loaded);
            Assert.That(morning.CanVisit,Is.False);
            Assert.That(morning.LastRoomBills.Single(b=>b.room==number),Is.EqualTo(result));
            morning.BeginDay();
            Assert.That(morning.CanVisit,Is.True);
            Assert.That(morning.PreviewVisit(number,out _),Is.False);
            Assert.That(morning.PreviewVisit(number==201?205:201,out _),Is.True);
            Assert.That(morning.PreviewRoomBill(number,out var tomorrow),Is.True);
            Assert.That(tomorrow.Recovered,Is.Zero);
            Assert.That(tomorrow.visit.day,Is.Zero);
        }

        [Test]
        public void GuestIdentityTimeOrPriceChangesInvalidateTheOffer()
        {
            var s=Open();
            Assert.That(s.PreviewVisit(201,out var old),Is.True);
            Assert.That(s.TryVisitGuest(old,(GuestComfort)12,out _),Is.False);
            Assert.That(s.TryVisitGuest(old,GuestComfort.None,out _),Is.False);
            Assert.That(s.TryVisitGuest(default,GuestComfort.Tea,out _),Is.False);
            var data=new SimState();
            s.CaptureTo(data);
            var entry=data.runtime.stays.First(e=>e.room==201);
            var changed=entry.stay;
            changed.checkInMinute++;
            int index=data.runtime.stays.FindIndex(e=>e.room==201);
            data.runtime.stays[index]=new RuntimeStayEntry {room=201,stay=changed};
            s.RestoreFrom(data);
            Assert.That(s.TryVisitGuest(old,GuestComfort.Linen,out _),Is.False);
            Assert.That(s.PreviewVisit(201,out var current),Is.True);
            changed.nightlyRate+=10;
            data.runtime.stays[index]=new RuntimeStayEntry {room=201,stay=changed};
            s.RestoreFrom(data);
            Assert.That(s.TryVisitGuest(current,GuestComfort.Linen,out _),Is.False);
            Assert.That(s.PreviewVisit(201,out var last),Is.True);
            s.Clock.JumpTo(1,SimClock.DayEndMinute);
            Assert.That(s.TryVisitGuest(last,GuestComfort.Linen,out _),Is.False);
            Assert.That(s.TodaysVisit.day,Is.Zero);
        }

        [Test]
        public void MalformedSavedVisitsNeverCreateBonusMoney()
        {
            var s=Open();
            var before=s.PreviewTonight();
            var data=new SimState();
            s.CaptureTo(data);
            var fake=data.runtime.stays[0].stay;
            fake.visit=new GuestVisit {room=201,day=1,asked=(GuestComfort)100,given=(GuestComfort)100};
            data.runtime.stays[0]=new RuntimeStayEntry{room=201,stay=fake};
            s.RestoreFrom(data);
            Assert.That(s.CanVisit,Is.True);
            Assert.That(s.PreviewTonight(),Is.EqualTo(before));
            Assert.That(s.PreviewVisit(201,out _),Is.True);
        }
    }
}
