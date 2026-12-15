using System.Linq;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class RoomNightBillTest
    {
        private static HotelSim Base()
        {
            var def = Enumerable.Range(201, 5).Select(n => new RoomDefinition(n,1,1,Room2DRoomCategory.Single,
                    RoomTier.Old, RoomSimState.Occupied)).ToArray();
            var sim = new HotelSim(new RoomLedger(def), new StaffRoster(), RoomRateTable.Default,
                DemandConfig.Default,700,28);
            sim.FurnishInheritedRooms();
            return sim;
        }

        private static HotelSim Shift()
        {
            var sim = Base();
            var save = new SimState();
            sim.CaptureTo(save);
            void Add(int room, GuestSegment segment, int wait, int channel, float condition, bool flaw = false)
            {
                save.runtime.stays.Add(new RuntimeStayEntry { room = room, stay = new HotelSim.Stay {
                    waitMinutes = wait, channelId = channel, segment = segment, delivered = condition,
                    band = RoomTier.Old, priceRatio = 1f, nightlyRate = 80, flawedRoom = flaw, nightsLeft = 1
                } });
            }
            Add(201, GuestSegment.Vip,9,BookingChannels.PlatformAId,.075f);
            Add(202, GuestSegment.Business,74,BookingChannels.PlatformBId,.075f);
            Add(203, GuestSegment.Budget,0,BookingChannels.DirectId,.7f);
            Add(204, GuestSegment.Budget,0,BookingChannels.PlatformCId,.05f,true);
            sim.RestoreFrom(save);
            return sim;
        }

        private static void Close(HotelSim sim)
        {
            sim.Clock.JumpTo(sim.Clock.CurrentDay, SimClock.DayEndMinute);
            sim.SettleDay();
            sim.Clock.BeginNextDay();
        }

        [Test]
        public void RatingFocusExplainsDoubleWeightAndTheSettlementIsStableAfterReload()
        {
            var s=Shift();
            var data=new SimState();
            s.CaptureTo(data);
            data.runtime.stays.RemoveAll(x=>x.room>203);
            foreach (var item in data.runtime.stays)
            {
                item.stay.waitMinutes=0;
                if (item.room==202) item.stay.priceRatio=1.1f;
            }
            s.RestoreFrom(data);
            Close(s);
            Assert.That(s.ReviewForNight(1,out var b,out int nights,out int votes),Is.True);
            Assert.That(nights,Is.EqualTo(3));
            Assert.That(votes,Is.EqualTo(4));
            Assert.That(b.room,Is.EqualTo(201));
            Assert.That(b.ReviewWeight,Is.EqualTo(2));
            Assert.That(b.QualityExpected,Is.EqualTo(.70f).Within(.001f));
            Assert.That(s.Reputation.SampleCount,Is.EqualTo(votes));
            Assert.That(s.Journal.Latest.ratingAtClose,Is.EqualTo(s.Reputation.Stars).Within(.001f));
            var save=new SimState();
            s.CaptureTo(save);
            var copy=Base();
            copy.RestoreFrom(save);
            Assert.That(copy.ReviewForNight(1,out var focus,out int n,out int count),Is.True);
            Assert.That(focus,Is.EqualTo(b));
            Assert.That(n,Is.EqualTo(nights));
            Assert.That(count,Is.EqualTo(votes));
            Assert.That(copy.Journal.Latest.ratingAtClose,Is.EqualTo(s.Journal.Latest.ratingAtClose));
            Assert.That(copy.ReviewForNight(2,out _,out _,out _),Is.False);
        }

        [Test]
        public void AGoodNightShowsTheHappiestStayAndARealQueuePenaltyCanOutweighAVip()
        {
            var s=Shift();
            Close(s);
            Assert.That(s.ReviewForNight(1,out var poor,out _,out _));
            Assert.That(poor.room,Is.EqualTo(202));
            var data=new SimState();
            s.CaptureTo(data);
            data.runtime.roomBills.RemoveAll(x=>x.satisfaction<1);
            var copy=Base();
            copy.RestoreFrom(data);
            Assert.That(copy.ReviewForNight(1,out var delighted,out _,out _));
            Assert.That(delighted.room,Is.EqualTo(203));
            Assert.That(delighted.satisfaction,Is.GreaterThan(1));
        }

        [Test]
        public void PreviewAndFinalBillsUseTheSameMoneyAndMainCause()
        {
            var sim = Shift();
            Assert.That(sim.PreviewRoomBill(205, out _), Is.False);
            Assert.That(sim.LastRoomBills, Is.Empty);
            var before = new RoomNightBill[4];
            for (int i = 0; i < before.Length; ++i)
                Assert.That(sim.PreviewRoomBill(201 + i, out before[i]), Is.True);
            Assert.That(before[0].main, Is.EqualTo(ReputationCause.SegmentStandards));
            Assert.That(before[1].main, Is.EqualTo(ReputationCause.QueueWait));
            Assert.That(before[1].paid, Is.EqualTo(40));
            Assert.That(before[2].main, Is.EqualTo(ReputationCause.BandVsDelivered));
            Assert.That(before[2].Adjustment, Is.Positive);
            Assert.That(before[2].commission, Is.Zero);
            Assert.That(before[3].main, Is.EqualTo(ReputationCause.FlawedRoom));
            Assert.That(sim.Breakdown.CountOf(ReputationCause.QueueWait), Is.Zero);
            Close(sim);
            Assert.That(sim.LastRoomBills, Is.EquivalentTo(before));
            Assert.That(sim.LastRoomBills.Sum(b => b.paid), Is.EqualTo(sim.RoomIncomeToday));
            Assert.That(sim.LastRoomBills.Sum(b => b.commission), Is.EqualTo(sim.CommissionToday));
            Assert.That(sim.LastRoomBills.Sum(b => b.Net), Is.EqualTo(sim.LastSettlement.NetProfit));
            Assert.That(sim.Breakdown.CountOf(ReputationCause.QueueWait), Is.EqualTo(4));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CheckInDelayAppliesOnlyToTheFirstBillEvenAfterALegacyReload(bool legacy)
        {
            var sim = Base();
            var r = sim.Bookings.Add(BookingChannels.PlatformAId,1,3,RoomTier.Old,80,GuestSegment.Vip,1);
            sim.Bookings.CheckIn(r.id,201);
            var data = new SimState();
            sim.CaptureTo(data);
            data.runtime.stays.Add(new RuntimeStayEntry { room=201, stay=new HotelSim.Stay
            {
                reservationId=r.id, nightsLeft=3, waitMinutes=74, segment=r.segment, delivered=.075f,
                nightlyRate=80, channelId=r.channelId, priceRatio=1f, band=r.tier
            } });
            sim.RestoreFrom(data);
            Close(sim);
            var first = sim.LastRoomBills.Single();
            Assert.That(first.waitMinutes, Is.EqualTo(74));
            Assert.That(first.night, Is.EqualTo(1));
            Assert.That(first.paid, Is.EqualTo(40));
            var checkpoint = new SimState();
            sim.CaptureTo(checkpoint);
            if (legacy)
            {
                var row = checkpoint.runtime.stays.Single();
                var stay = row.stay;
                stay.nightsBilled = 0;
                checkpoint.runtime.stays[0] = new RuntimeStayEntry { room=row.room, stay=stay };
            }

            var next = Base();
            next.RestoreFrom(checkpoint);
            next.BeginDay();
            Assert.That(next.TryGetActiveStay(201, out var guest), Is.True);
            Assert.That(guest.waitMinutes, Is.EqualTo(74));
            Assert.That(guest.nightsBilled, Is.EqualTo(1));
            Assert.That(next.PreviewRoomBill(201, out var projected), Is.True);
            Assert.That(projected.night, Is.EqualTo(2));
            Assert.That(projected.waitMinutes, Is.Zero);
            Assert.That(projected.paid, Is.GreaterThan(first.paid));
            Assert.That(projected.main, Is.EqualTo(ReputationCause.SegmentStandards));
            Close(next);
            Assert.That(next.LastRoomBills.Single(), Is.EqualTo(projected));
            Assert.That(next.Breakdown.TotalOf(ReputationCause.QueueWait), Is.Zero);
            next.BeginDay();
            Close(next);
            var last = next.LastRoomBills.Single();
            Assert.That(last.night, Is.EqualTo(3));
            Assert.That(last.waitMinutes, Is.Zero);
            Assert.That(last.paid, Is.EqualTo(projected.paid));
            Assert.That(next.HasActiveStay(201), Is.False);
        }

        [Test]
        public void FirstInvoiceStillCountsTheWaitAfterAMidnightArrival()
        {
            var sim = Base();
            var r = sim.Bookings.Add(BookingChannels.PlatformAId,1,2,RoomTier.Old,80,GuestSegment.Business,1);
            sim.Bookings.CheckIn(r.id,201);
            sim.Clock.JumpTo(2,SimClock.DayStartMinute);
            var state = new SimState();
            sim.CaptureTo(state);
            state.runtime.stays.Add(new RuntimeStayEntry { room=201, stay=new HotelSim.Stay
            {
                reservationId=r.id, nightsLeft=2, segment=r.segment, waitMinutes=50, band=r.tier, delivered=.1f,
                priceRatio=1f, nightlyRate=80, checkInMinute=SimClock.DayEndMinute, channelId=r.channelId
            } });
            sim.RestoreFrom(state);
            Assert.That(sim.PreviewRoomBill(201, out var bill), Is.True);
            Assert.That(bill.waitMinutes, Is.EqualTo(50));
            Assert.That(bill.night, Is.EqualTo(1));
            Assert.That(bill.main, Is.EqualTo(ReputationCause.QueueWait));
        }

        [Test]
        public void RoomBillsSurviveSavingAsCopiesAndExpireOnlyAtTheNextClose()
        {
            var sim = Shift();
            Close(sim);
            var save = new SimState();
            sim.CaptureTo(save);
            var loaded = Base();
            loaded.RestoreFrom(save);
            save.runtime.roomBills.Clear();
            Assert.That(loaded.LastRoomBills, Is.EquivalentTo(sim.LastRoomBills));
            loaded.BeginDay();
            Assert.That(loaded.LastRoomBills.Count, Is.EqualTo(4));
            Close(loaded);
            Assert.That(loaded.LastRoomBills, Is.Empty);
            Assert.That(sim.LastRoomBills.Count, Is.EqualTo(4));
        }

        [Test]
        public void IncompleteOrLegacyInvoicesNeverInventHistoricalDetails()
        {
            var sim = Shift();
            Close(sim);
            var state = new SimState();
            sim.CaptureTo(state);
            var loaded = Base();
            state.runtime.roomBills.Add(state.runtime.roomBills[0]);
            loaded.RestoreFrom(state);
            Assert.That(loaded.LastRoomBills, Is.Empty);
            Assert.That(loaded.RoomIncomeToday, Is.EqualTo(sim.RoomIncomeToday));
            state.runtime.roomBills = null;
            loaded.RestoreFrom(state);
            Assert.That(loaded.LastRoomBills, Is.Empty);
            Assert.That(loaded.CommissionToday, Is.EqualTo(sim.CommissionToday));
        }
    }
}
