using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class InnPostcardTest
    {
        private static HotelSim NewHotel()
        {
            var ledger = new RoomLedger(new[] {
                new RoomDefinition(208,1,1,Room2DRoomCategory.Single,RoomTier.Old,RoomSimState.Ready),
                new RoomDefinition(209,1,1,Room2DRoomCategory.Single,RoomTier.Old,RoomSimState.Ruined)
            });
            var staff = new StaffRoster();
            staff.Register(new StaffMember(StaffRole.Reception,"Front desk",50));
            staff.Register(new StaffMember(StaffRole.Inspector,"Inspector",55));
            var s = new HotelSim(ledger,staff,RoomRateTable.Default,new DemandConfig(0,0,0,0),4000,77);
            s.FurnishInheritedRooms();
            s.Pipeline.ServiceEnabled = false;
            return s;
        }

        private static HotelSim Begin(bool signature, int nights = 1)
        {
            var s = NewHotel();
            s.Bookings.Add(BookingChannels.DirectId,1,nights,RoomTier.Old,123,GuestSegment.Business,1);
            s.BeginDay();
            Assert.That(s.InvitePostcardGuest(208,signature), Is.False);
            Assert.That(s.InvitePostcardGuest(209,signature), Is.True);
            Tick(s,SimClock.DayEndMinute);
            Assert.That(s.Postcard.firstRoom, Is.EqualTo(208));
            Assert.That(s.Postcard.firstRate, Is.EqualTo(123));
            Assert.That(s.TryStartJunkClearing(209, out _), Is.True);
            s.ApplyJunkClearingVisit(209,100);
            s.SettleDay();
            s.CollectSafebox();
            s.Clock.BeginNextDay();
            s.BeginDay();
            s.Rooms.SetState(209,RoomSimState.Ready);
            return s;
        }

        private static void Tick(HotelSim s, int minute)
        {
            s.Clock.FastForwardTo(minute);
            while (s.Clock.TryConsumeTick()) s.StepMinute();
        }

        private static HotelSim Reload(HotelSim s)
        {
            var state = new SimState();
            s.CaptureTo(state);
            var copy = NewHotel();
            copy.RestoreFrom(state);
            return copy;
        }

        [Test]
        public void ReturnUsesActualRoomAndDirectRateAndDoesNotPayUntilSettlement()
        {
            var s = Begin(false);
            Assert.That(s.Postcard.firstPaid, Is.Positive);
            Assert.That(s.Postcard.scoredFirstNights, Is.EqualTo(1));
            Assert.That(s.Postcard.firstPaid, Is.EqualTo(SimMath.RoundToInt(s.Postcard.firstRate * s.Postcard.firstSatisfactionTotal)));
            Tick(s,599);
            Assert.That(s.Postcard.visitDay, Is.Zero);
            Tick(s,610);
            Assert.That(s.Postcard.visitDay, Is.EqualTo(2));
            Assert.That(s.Postcard.visitTicket, Is.Not.EqualTo(s.Postcard.firstTicket));
            Assert.That(s.TryGetActiveStay(209,out var stay), Is.True);
            Assert.That(stay.channelId, Is.EqualTo(BookingChannels.DirectId));
            Assert.That(stay.segment, Is.EqualTo(GuestSegment.Business));
            Assert.That(stay.nightlyRate, Is.EqualTo(s.Pricing.PriceFor(2,RoomTier.Old)));
            Assert.That(s.WithdrawPostcardInvitation(), Is.False);
            Assert.That(s.CollectPostcardGrant(), Is.Zero);
            Assert.That(s.CommissionToday, Is.Zero);
            s = Reload(s);
            Tick(s,SimClock.DayEndMinute);
            Assert.That(s.ArrivalsCheckedInToday, Is.EqualTo(1));
            s.SettleDay();
            Assert.That(s.RoomIncomeToday, Is.Positive);
            Assert.That(s.Postcard.returnPaid, Is.EqualTo(s.RoomIncomeToday));
            Assert.That(s.CommissionToday, Is.Zero);
            s = Reload(s);
            int before = s.Cash;
            Assert.That(s.CollectPostcardGrant(), Is.EqualTo(60));
            Assert.That(s.Cash, Is.EqualTo(before + 60));
            var loaded = Reload(s);
            Assert.That(loaded.Postcard.grantDay, Is.EqualTo(s.Clock.CurrentDay));
            Assert.That(loaded.Postcard.cashBeforeGrant, Is.EqualTo(before));
            Assert.That(loaded.CollectPostcardGrant(), Is.Zero);
            Assert.That(loaded.Postcard.cashBeforeGrant, Is.EqualTo(before));
            Assert.That(s.InvitePostcardGuest(209,true), Is.False);
        }

        [Test]
        public void SignatureGuestWaitsForDesignAndValidRoom()
        {
            var s = Begin(true);
            Tick(s,620);
            Assert.That(s.PostcardProgress(), Is.EqualTo(PostcardStatus.NeedsDesign));
            var draft = s.CreateRoomDesignDraft(209);
            draft.plan.wallStyle = 1;
            draft.plan.floorStyle = 1;
            Assert.That(s.TryAddRoomDecoration(draft,RoomDecorCatalog.Fern,out _,out _), Is.True);
            Assert.That(s.TryAddRoomDecoration(draft,RoomDecorCatalog.BotanicalArt,out _,out _), Is.True);
            Assert.That(s.TryApplyRoomDesign(draft,out var reason), Is.True,reason);
            Assert.That(s.SignatureInProgress(), Is.EqualTo(209));
            Tick(s,660);
            Assert.That(s.PostcardProgress(), Is.EqualTo(PostcardStatus.NeedsService));
            s.Rooms.SetState(209,RoomSimState.Ready);
            s.FrontDeskCoverageAvailable = false;
            Tick(s,670);
            Assert.That(s.PostcardProgress(), Is.EqualTo(PostcardStatus.DeskBusy));
            s.FrontDeskCoverageAvailable = true;
            Tick(s,SimClock.DayEndMinute);
            s.SettleDay();
            Assert.That(s.Postcard.returnScore, Is.GreaterThanOrEqualTo(8));
            var archived = s.Journey.Capture();
            Assert.That(archived.firstSignatureStay, Is.EqualTo(209));
            Assert.That(archived.firstSignatureDay, Is.EqualTo(2));
            Assert.That(archived.firstSignatureScore, Is.EqualTo(s.Postcard.returnScore));
            Assert.That(archived.firstSignaturePaid, Is.EqualTo(s.Postcard.returnPaid));
            Assert.That(archived.firstSignatureRate, Is.EqualTo(s.Postcard.returnRate));
            Assert.That(s.Journey.State.renovated, Is.Empty);
            Assert.That(s.Journey.Stage, Is.GreaterThanOrEqualTo(4));
            Assert.That(s.CollectPostcardGrant(), Is.EqualTo(180));
            Assert.That(s.ClaimableDesignCommissionReward, Is.EqualTo(330));
        }

        [Test]
        public void NoSecondVisitDuringAnExistingStayOrAfterWithdrawal()
        {
            var s = Begin(false,2);
            Tick(s,800);
            Assert.That(s.Postcard.visitDay, Is.Zero);
            Assert.That(s.Postcard.departedOn, Is.Zero);
            s.WithdrawPostcardInvitation();
            Tick(s,SimClock.DayEndMinute);
            s.SettleDay();
            s.Clock.BeginNextDay();
            s.BeginDay();
            Tick(s,800);
            Assert.That(s.Postcard.departedOn, Is.EqualTo(2));
            Assert.That(s.Postcard.visitDay, Is.Zero);
            Assert.That(s.CollectPostcardGrant(), Is.Zero);
        }

        [Test]
        public void PriorBookingsAreProtectedAndInvitationSurvivesSave()
        {
            var s = Begin(false);
            s.Bookings.Add(BookingChannels.DirectId,2,1,RoomTier.Old,90,GuestSegment.Budget,2);
            s = Reload(s);
            s.Rooms.SetState(208,RoomSimState.Dirty);
            Tick(s,620);
            Assert.That(s.PostcardProgress(), Is.EqualTo(PostcardStatus.OtherBookings));
            Assert.That(s.Postcard.visitDay, Is.Zero);
            s.Rooms.SetState(208,RoomSimState.Ready);
            Tick(s,635);
            Assert.That(s.Postcard.visitDay, Is.EqualTo(2));
        }

        [Test]
        public void FirstRestorationWarrantyRepairsOnceWithoutResettingWear()
        {
            var s = Begin(false);
            var item = s.Furniture.InRoom(209)[0];
            int money = s.Cash;
            float wear = item.newness;
            item.faultLineIndex = 0;
            s.Rooms.SetState(209,RoomSimState.Blocked);
            Assert.That(s.HasOpeningWarranty(208),Is.False);
            Assert.That(s.UseOpeningWarranty(209),Is.True);
            Assert.That(item.IsFaulted, Is.False);
            Assert.That(item.newness, Is.EqualTo(wear));
            Assert.That(s.Cash, Is.EqualTo(money));
            Assert.That(s.Rooms.At(209).state, Is.Not.EqualTo(RoomSimState.Blocked));
            s = Reload(s);
            s.Rooms.SetState(209,RoomSimState.Blocked);
            s.Furniture.InRoom(209)[0].faultLineIndex = 0;
            Assert.That(s.UseOpeningWarranty(209),Is.False);
        }

        [Test]
        public void LoadingEarlierJourneyDoesNotShareLivePostcard()
        {
            var j = new HotelJourney();
            j.Restore(new HotelJourneyState { postcard = null, checkIns = 4 });
            Assert.That(j.State.postcard, Is.Not.Null);
            j.State.postcard.targetRoom = 209;
            var frozen = j.Capture();
            j.State.postcard.targetRoom = 208;
            Assert.That(frozen.postcard.targetRoom, Is.EqualTo(209));
        }
    }
}
