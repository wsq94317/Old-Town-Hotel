using System.Linq;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class GuestBookTest
    {
        private static HotelSim Build()
        {
            var rooms = Enumerable.Range(201,10).Select(n => new RoomDefinition(n,1,1,
                Room2DRoomCategory.Single,RoomTier.Old,n <= 206 ? RoomSimState.Ready : RoomSimState.Ruined));
            var team = new StaffRoster();
            team.Register(new StaffMember(StaffRole.Reception,"Min",50));
            team.Register(new StaffMember(StaffRole.Inspector,"Tao",55));
            var s = new HotelSim(new RoomLedger(rooms.ToArray()),team,RoomRateTable.Default,
                DemandConfig.Default,2450,20260720,scale:HotelScale.LaneInn);
            s.FurnishInheritedRooms();
            s.Shifts.ApplyTo(team);
            return s;
        }

        private static RoomNightBill Note(int n = 205, float sat = 1.06f, bool referred = false) =>
            new RoomNightBill { day=1, room=n, satisfaction=sat, segment=GuestSegment.Budget,
                paid=85, locked=80, delivered=.075f, fromReview=referred };

        private static HotelSim Open(params RoomNightBill[] notes)
        {
            var s = Build();
            var save = new SimState();
            s.CaptureTo(save);
            save.runtime.roomBills.AddRange(notes);
            s.RestoreFrom(save);
            s.Clock.JumpTo(2,480);
            return s;
        }

        private static HotelSim Again(HotelSim s)
        {
            var data = new SimState();
            s.CaptureTo(data);
            var fresh = Build();
            fresh.Clock.JumpTo(s.Clock.CurrentDay,s.Clock.CurrentMinute);
            fresh.RestoreFrom(data);
            return fresh;
        }

        private static void Tick(HotelSim s, int minute)
        {
            s.Clock.JumpTo(s.Clock.CurrentDay,minute);
            s.StepMinute();
        }

        [Test]
        public void OnlyOneRealGlowingReviewAndOnlyTheNextMorning()
        {
            var s = Open(Note(206),Note(),Note(202,1.02f),Note(201,1.2f,true));
            Assert.That(s.TryReadPraise(1,out var best));
            Assert.That(best.room, Is.EqualTo(205));
            Assert.That(s.TryPostPraise(1,206), Is.False);
            Assert.That(s.TryPostPraise(0,205), Is.False);
            Assert.That(s.TryPostPraise(1,205));
            Assert.That(s.TryPostPraise(1,205),Is.False);
            Assert.That(s.Bookings.Count,Is.Zero);
            Assert.That(s.Cash, Is.EqualTo(2450));
            Assert.That(s.Recommendations.WaitingOn(2));
            Assert.That(s.Recommendations.WaitingOn(4));
            Assert.That(s.Recommendations.WaitingOn(5),Is.False);
            var t = Open(Note(201,1.029f),Note(202,1.16f,true));
            Assert.That(t.TryReadPraise(1,out _),Is.False);
            t = Open(Note());
            t.Clock.JumpTo(2,HotelSim.FriendArrivalMinute);
            Assert.That(t.TryPostPraise(1,205),Is.False);
        }

        [Test]
        public void OneDirectStayPaidAtCloseAcrossTwoReloads()
        {
            var s = Open(Note());
            Assert.That(s.TryPostPraise(1,205));
            Tick(s,1259);
            Assert.That(s.ActiveStayCount,Is.Zero);
            s = Again(s);
            Assert.That(s.Recommendations.WaitingOn(2));
            Tick(s,1260);
            Assert.That(s.TryGetActiveStay(205,out var stay));
            Assert.That(stay.nightlyRate,Is.EqualTo(s.Pricing.PriceFor(2,RoomTier.Old)));
            Assert.That(stay.channelId,Is.EqualTo(BookingChannels.DirectId));
            Assert.That(s.ArrivalsPlannedToday,Is.EqualTo(1));
            Assert.That(s.ArrivalsCheckedInToday,Is.EqualTo(1));
            Assert.That(s.ReadArrivalPlan().Remaining,Is.Zero);
            Assert.That(s.PreviewRoomBill(205,out var expected));
            Assert.That(expected.fromReview);
            Assert.That(s.Recommendations.receipts,Is.Zero);
            Assert.That(s.Safebox.Balance, Is.Zero);
            s = Again(s);
            Tick(s,1270);
            Assert.That(s.ActiveStayCount,Is.EqualTo(1));
            Assert.That(s.Bookings.Count,Is.EqualTo(1));
            s.RunToEndOfDay();
            s.SettleDay();
            Assert.That(s.LastRoomBills.Single().fromReview);
            Assert.That(s.RoomIncomeToday,Is.EqualTo(expected.Net));
            Assert.That(s.Recommendations.receipts,Is.EqualTo(expected.Net));
            Assert.That(s.Recommendations.nights,Is.EqualTo(1));
            Assert.That(s.Recommendations.WaitingOn(3),Is.False);
            Assert.That(s.Rooms.At(205).state,Is.EqualTo(RoomSimState.Dirty));
        }

        [Test]
        public void TheFriendsAlwaysWaitForOutstandingGuestsAndNeedAvailableStaffAndKeys()
        {
            var s = Open(Note());
            Assert.That(s.TryPostPraise(1,205));
            var save = new SimState();
            s.CaptureTo(save);
            save.runtime.desk.Add(0);
            save.runtime.released = save.runtime.planned = save.runtime.walkInArrivals = 1;
            s.RestoreFrom(save);
            Tick(s,1260);
            Assert.That(s.DeskQueueLength,Is.EqualTo(1));
            Assert.That(s.ActiveStayCount,Is.Zero);
            s.FrontDeskCoverageAvailable = false;
            Tick(s,1275);
            Assert.That(s.ActiveStayCount,Is.Zero);
            s.FrontDeskCoverageAvailable = true;
            s.RunToEndOfDay();
            Assert.That(s.Recommendations.ticket,Is.GreaterThan(0));
            Assert.That(s.ArrivalsCheckedInToday,Is.EqualTo(2));
            Assert.That(s.ArrivalsTurnedAwayToday,Is.Zero);
        }

        [Test]
        public void NoOfferDisplacesAHomecomingGuestOrBooksAnUnservicedRoom()
        {
            var s = Open(Note());
            Assert.That(s.TryPostPraise(1,205));
            for (int n=201; n<=206; n++) if(n!=205) s.Rooms.SetState(n,RoomSimState.Dirty);
            s.Postcard.targetRoom=205;
            s.Postcard.invited=true;
            Assert.That(s.RecommendationRoom(),Is.Zero);
            s.Rooms.SetState(201,RoomSimState.Ready);
            Assert.That(s.RecommendationRoom(),Is.EqualTo(201));
            s.FrontDeskCoverageAvailable=false;
            Tick(s,1260);
            Assert.That(s.ActiveStayCount,Is.Zero);
            s.Clock.JumpTo(5,1265);
            s.FrontDeskCoverageAvailable=true;
            s.StepMinute();
            Assert.That(s.ActiveStayCount,Is.Zero);
            Assert.That(s.Bookings.Count,Is.Zero);
        }

        [Test]
        public void FlexibleGuestsPayForThePlainRoomTheyReceive()
        {
            var old=Note();
            old.bandRecorded=true;
            old.band=RoomTier.Better;
            old.delivered=.85f;
            old.segment=GuestSegment.Vip;
            var s=Open(old);
            Assert.That(s.TryPostPraise(1,205));
            Tick(s,1260);
            Assert.That(s.Recommendations.arrivalDay,Is.Zero);
            s.Clock.JumpTo(3,1260);
            s.StepMinute();
            Assert.That(s.Recommendations.arrivalDay,Is.EqualTo(3));
            Assert.That(s.TryGetActiveStay(s.Recommendations.room,out var stay));
            Assert.That(stay.band,Is.EqualTo(RoomTier.Old));
            Assert.That(stay.nightlyRate,Is.EqualTo(s.Pricing.PriceFor(3,RoomTier.Old)));
            Assert.That(stay.segment,Is.EqualTo(GuestSegment.Budget));
        }
    }
}
