using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class GroupBookingTest
    {
        private static HotelSim Hotel(HotelScale scale = HotelScale.Townhouse, int day = 1, int cleaners = 2, int desk = 2)
        {
            var rooms = new List<RoomDefinition>();
            for (int i = 0; i < HotelGrowth.RoomCount(scale); ++i)
            {
                int n = HotelGrowth.RoomNumber(scale,i);
                rooms.Add(new RoomDefinition(n,n/100-1,n/100-1,Room2DRoomCategory.Single,RoomTier.Old,RoomSimState.Ready));
            }
            var team = new StaffRoster();
            for (int i=0; i<cleaners; ++i) team.Register(new StaffMember(StaffRole.Housekeeper,"Rae"+i,40));
            for (int i=0; i<desk; ++i) team.Register(new StaffMember(StaffRole.Reception,"Tao"+i,45));
            team.Register(new StaffMember(StaffRole.Inspector,"Lee",50));
            var s = new HotelSim(new RoomLedger(rooms),team,RoomRateTable.Default,
                new DemandConfig(0,0,0,1),2000,54,scale:scale);
            s.Clock.JumpTo(day,SimClock.DayStartMinute);
            s.FurnishInheritedRooms();
            s.Pipeline.ManagerOnFloor = true;
            s.BeginDay();
            return s;
        }

        private static void Close(HotelSim s)
        {
            s.RunToEndOfDay();
            s.SettleDay();
            s.Clock.BeginNextDay();
        }

        private static void Open(HotelSim s)
        {
            s.CollectSafebox();
            s.PayWages();
            s.BeginDay();
        }

        [TestCase(HotelScale.Classic, 0)]
        [TestCase(HotelScale.LaneInn, 0)]
        [TestCase(HotelScale.Townhouse, 3)]
        [TestCase(HotelScale.Courtyard, 6)]
        [TestCase(HotelScale.Grand, 9)]
        public void OfferMatchesThePropertyAndDoesNotCreateBookingsByItself(HotelScale size, int maximum)
        {
            var s=Hotel(size);
            var offers=new List<GroupOffer>();
            for(int i=0; i<25; ++i) s.ReadGroupOffers(offers);
            var offer=s.QuoteGroup(RoomTier.Old);
            Assert.That(offer.rooms,Is.EqualTo(maximum));
            Assert.That(offers.Count, Is.EqualTo(maximum==0 ? 0 : 3));
            Assert.That(s.Bookings.Count,Is.Zero);
            Assert.That(s.Cash, Is.EqualTo(2000));
            Assert.That(s.GrossIncomeToday, Is.Zero);
            Assert.That(s.Calendar.DemandOn(2,RoomTier.Old),Is.Zero);
            if (maximum==0) Assert.That(s.TryAcceptGroup(offer),Is.False);
        }

        [Test]
        public void ChangesInPriceOrCapacityInvalidateAQuoteWithoutWritingAPartialOrder()
        {
            var s=Hotel();
            var q=s.QuoteGroup(RoomTier.Old);
            Assert.That(q.rate,Is.EqualTo(69));
            s.Pricing.SetOverride(2,PriceTemplate.Squeeze);
            Assert.That(s.TryAcceptGroup(q),Is.False);
            Assert.That(s.QuoteGroup(RoomTier.Old).rate,Is.EqualTo(q.rate));
            s.Pricing.SetOverride(2,PriceTemplate.Clearance);
            Assert.That(s.QuoteGroup(RoomTier.Old).rate,Is.LessThan(q.rate));
            s.Pricing.ClearOverride(2);
            for(int i=0;i<17;++i) s.Rooms.SetState(s.Rooms.Peek(i).number,RoomSimState.Blocked);
            Assert.That(s.TryAcceptGroup(q),Is.False);
            Assert.That(s.Bookings.Count,Is.Zero);
            Assert.That(s.Group.Exists,Is.False);
            Assert.That(s.QuoteGroup(RoomTier.Old).rooms,Is.EqualTo(2));
            s.Rooms.SetState(310,RoomSimState.Blocked);
            Assert.That(s.QuoteGroup(RoomTier.Old).Available,Is.False);
        }

        [Test]
        public void NoDeskOrCleanersAndTooManyPriorGuestsCanEachExhaustTomorrow()
        {
            Assert.That(Hotel(cleaners:0).QuoteGroup(RoomTier.Old).Available,Is.False);
            Assert.That(Hotel(desk:0).QuoteGroup(RoomTier.Old).Available,Is.False);
            var s=Hotel(cleaners:1);
            for(int i=0;i<6;++i) s.Bookings.Add(BookingChannels.DirectId,2,1,RoomTier.Old,100,GuestSegment.Business,1);
            s.Bookings.RebuildCalendarDemand(s.Calendar);
            Assert.That(s.TomorrowGroupCapacity().vacant, Is.GreaterThan(10));
            Assert.That(s.QuoteGroup(RoomTier.Old).Available,Is.False);
            s.Staff.StartShift(s.Staff.Register(new StaffMember(StaffRole.Housekeeper,"Bai",49)));
            Assert.That(s.QuoteGroup(RoomTier.Old).Available,Is.True);
            s.OverbookingAllowance=5;
            for(int i=0;i<12;++i) s.Bookings.Add(BookingChannels.DirectId,1,2,RoomTier.Old,100,GuestSegment.Business,1);
            s.Bookings.RebuildCalendarDemand(s.Calendar);
            Assert.That(s.QuoteGroup(RoomTier.Old).Available,Is.False);
        }

        [Test]
        public void RelabellingWithoutRealWorkCannotUnlockAnUpmarketGroup()
        {
            var s=Hotel();
            foreach (int n in new[]{202,203}) s.SetPriceBand(n,RoomTier.Basic);
            Assert.That(s.QuoteGroup(RoomTier.Basic).Available,Is.False);
            foreach (int n in new[]{202,203}) s.Furniture.FurnishWithNewRequired(n);
            var basic=s.QuoteGroup(RoomTier.Basic);
            Assert.That(basic.rooms,Is.EqualTo(2));
            Assert.That(basic.Total,Is.GreaterThan(s.QuoteGroup(RoomTier.Old).Total));
            s.Rooms.SetState(202,RoomSimState.Blocked);
            Assert.That(s.TryAcceptGroup(basic),Is.False);
        }

        [Test]
        public void DirectBookingsCarryTheirRateAndTheFinalBillAcrossExpansionAndReload()
        {
            var s=Hotel();
            var quote=s.QuoteGroup(RoomTier.Old);
            Assert.That(s.TryAcceptGroup(quote),Is.True);
            Assert.That(s.TryAcceptGroup(quote),Is.False);
            Assert.That(s.GroupUnderway,Is.True);
            Assert.That(s.Calendar.DemandOn(2,RoomTier.Old),Is.EqualTo(3));
            Assert.That(s.Bookings.Count, Is.EqualTo(3));
            Assert.That(s.Bookings.All.All(b=>b.arrivalDay==2 && b.nights==1
                && b.lockedPrice==69 && b.channelId==BookingChannels.DirectId && s.Group.Includes(b.id)));
            Assert.That(s.PropertySales.total, Is.Zero);
            Assert.That(s.GrossIncomeToday, Is.Zero);
            Assert.That(s.Cash, Is.EqualTo(2000));
            s.Pricing.SetOverride(2,PriceTemplate.Squeeze);
            s.Safebox.RestoreFromSave(3,0);
            s.Journey.State.sales.total = s.PropertySales.Goal;
            Assert.That(s.TryPrepareExpansion(HotelScale.Courtyard,out var saved),Is.True);
            var next=Hotel(HotelScale.Courtyard);
            next.RestoreFrom(saved);
            Assert.That(next.TryAcceptGroup(quote),Is.False);
            Assert.That(next.Calendar.DemandOn(2,RoomTier.Old), Is.EqualTo(3));
            Assert.That(next.Group.arrival, Is.EqualTo(2));
            Close(next);
            Assert.That(next.Group.paidRooms, Is.Zero);
            Assert.That(next.CanTakeGroup,Is.False);
            Open(next);
            Assert.That(next.ReservationArrivalsToday, Is.EqualTo(3));
            Assert.That(next.PreviewTonight().PossibleRates,Is.EqualTo(207));
            next.RunToEndOfDay();
            Assert.That(next.GroupInHouse, Is.EqualTo(3));
            foreach (var guest in next.ActiveStays())
            {
                Assert.That(next.TryGetActiveStay(guest.roomNumber,out var stay));
                Assert.That(stay.priceRatio,Is.EqualTo(69f/80f).Within(.001f));
                Assert.That(next.PreviewRoomBill(guest.roomNumber,out var bill));
                Assert.That(bill.groupArrival, Is.EqualTo(2));
                Assert.That(bill.commission, Is.Zero);
            }
            Assert.That(next.Group.receipts, Is.Zero);
            var list = new List<int>();
            var progress = next.ReadGroupProgress(list);
            Assert.That(list.Count, Is.EqualTo(3));
            Assert.That(progress.due, Is.Zero);
            Assert.That(progress.missed, Is.Zero);
            Assert.That(list, Does.Contain(progress.billRoom));
            next.SettleDay();
            Assert.That(next.Group.receipts, Is.EqualTo(progress.projected));
            next.Clock.BeginNextDay();
            Assert.That(next.Group.paidRooms, Is.EqualTo(3));
            Assert.That(next.Group.receipts, Is.EqualTo(next.RoomIncomeToday));
            Assert.That(next.Group.receipts, Is.EqualTo(next.PropertySales.total));
            Assert.That(next.Group.receipts, Is.EqualTo(next.LastRoomBills.Sum(b=>b.Net)));
            Assert.That(next.CanTakeGroup,Is.False);
            var again=new SimState();
            next.CaptureTo(again);
            var restored=Hotel(HotelScale.Courtyard);
            restored.RestoreFrom(again);
            Assert.That(restored.Group.receipts, Is.EqualTo(next.Group.receipts));
            Assert.That(restored.LastRoomBills.Count(b=>b.groupArrival==2), Is.EqualTo(3));
            Open(restored);
            Assert.That(restored.CanTakeGroup,Is.True);
            Assert.That(restored.TryAcceptGroup(quote),Is.False);
            int receipts=restored.Group.receipts;
            Close(restored);
            Assert.That(restored.Group.receipts, Is.EqualTo(receipts));
            Assert.That(restored.PropertySales.total, Is.EqualTo(receipts));
        }

        [Test]
        public void CancelledRoomDoesNotGetPaidOrUnlockAFavourableQuote()
        {
            var s=Hotel();
            s.TryAcceptGroup(s.QuoteGroup(RoomTier.Old));
            Close(s);
            Open(s);
            Assert.That(s.Bookings.Cancel(s.Group.firstTicket+1));
            var rooms = new List<int>{201};
            var progress = s.ReadGroupProgress(rooms);
            Assert.That(rooms,Is.Empty);
            Assert.That(progress.due,Is.EqualTo(2));
            Assert.That(progress.missed,Is.EqualTo(1));
            Assert.That(progress.projected,Is.Zero);
            Close(s);
            Assert.That(s.Group.paidRooms,Is.EqualTo(2));
            Assert.That(s.Group.receipts,Is.EqualTo(s.RoomIncomeToday));
            Assert.That(s.Group.Recommended,Is.False);
            Open(s);
            Assert.That(s.QuoteGroup(RoomTier.Old).referred,Is.False);
        }

        [Test]
        public void NightStaffCanReceiveAGroupButCannotTriggerAnEarlyPayoutOrAnotherContract()
        {
            var s=Hotel();
            s.TryAcceptGroup(s.QuoteGroup(RoomTier.Old));
            Close(s);
            s.Shifts.SetNightCount(StaffRole.Reception,1);
            Open(s);
            s.FrontDeskCoverageAvailable=false;
            Close(s);
            Assert.That(s.NightCheckInsToday,Is.EqualTo(3));
            Assert.That(s.GroupInHouse,Is.EqualTo(3));
            Assert.That(s.Group.receipts,Is.Zero);
            Assert.That(s.Group.paidRooms,Is.Zero);
            Open(s);
            Assert.That(s.GroupUnderway,Is.True);
            var progress = s.ReadGroupProgress(new List<int>());
            Assert.That(progress.missed, Is.Zero);
            Assert.That(progress.inHouseNet, Is.Positive);
            Assert.That(s.CanTakeGroup,Is.False);
            Close(s);
            Assert.That(s.Group.lastBillDay,Is.EqualTo(3));
            Assert.That(s.Group.paidRooms,Is.EqualTo(3));
            Assert.That(s.GroupInHouse,Is.Zero);
            Assert.That(s.Group.receipts,Is.EqualTo(s.RoomIncomeToday));
            Assert.That(s.Group.receipts,Is.Positive);
            Open(s);
            Assert.That(s.CanTakeGroup,Is.True);
        }

        [Test]
        public void ReferralRequiresAllRoomsPaidAtNinetyFivePercentAndTravelsWithTheNextQuote()
        {
            var s=Hotel(day:3);
            s.Journey.State.group=new GroupBooking{arrival=1,firstTicket=90,rooms=3,rate=100,paidRooms=3,receipts=284};
            var before=s.QuoteGroup(RoomTier.Old);
            Assert.That(before.referred,Is.False);
            s.Journey.State.group.receipts++;
            var better=s.QuoteGroup(RoomTier.Old);
            Assert.That(better.referred);
            Assert.That(better.rate,Is.EqualTo(73));
            Assert.That(before.ReferralGain,Is.Zero);
            Assert.That(better.standardRate,Is.EqualTo(before.rate));
            Assert.That(better.ReferralGain,Is.EqualTo(12));
            Assert.That(GroupBooking.TargetFor(237),Is.EqualTo(226));
            Assert.That(s.TryAcceptGroup(before),Is.False);
            Assert.That(s.TryAcceptGroup(better));
            Assert.That(s.Group.referred);
            Assert.That(s.Group.Recommended,Is.False);
            Assert.That(s.Group.receipts,Is.Zero);
            Assert.That(s.Group.rate,Is.EqualTo(73));
        }
    }
}
