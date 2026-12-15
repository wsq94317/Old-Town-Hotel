using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public sealed class InnWorksTest
    {
        private static HotelSim New(HotelScale size = HotelScale.LaneInn)
        {
            var rooms = new List<RoomDefinition>();
            for (int i = 0; i < HotelGrowth.RoomCount(size); ++i)
            {
                int n = HotelGrowth.RoomNumber(size, i);
                rooms.Add(new RoomDefinition(n, n / 100 - 1, n / 100 - 1, Room2DRoomCategory.Single,
                    RoomTier.Old, i < 6 ? RoomSimState.Ready : RoomSimState.Ruined));
            }
            var sim = new HotelSim(new RoomLedger(rooms), new StaffRoster(), RoomRateTable.Default,
                DemandConfig.Default, 2450, 20261215, scale: size);
            sim.FurnishInheritedRooms();
            sim.Materials.Add(6);
            return sim;
        }

        private static void Close(HotelSim hotel)
        {
            hotel.SettleDay();
            hotel.Clock.BeginNextDay();
        }

        private static void GuestAt(HotelSim sim, int room, int price, int nights, int channel)
        {
            sim.Rooms.SetState(room, RoomSimState.Occupied);
            var state = new SimState();
            sim.CaptureTo(state);
            state.runtime.stays.Add(new RuntimeStayEntry
            {
                room = room, stay = new HotelSim.Stay
                {
                    channelId = channel, nightsLeft = nights, nightlyRate = price, priceRatio = 1,
                    segment = GuestSegment.Business, band = sim.Rooms.At(room).tier,
                    delivered = sim.DeliveredQualityOf(room)
                }
            });
            sim.RestoreFrom(state);
        }

        [Test]
        public void ExactInvoiceIncludesOnlySuppliesBoughtAtCheckoutAndSurvivesReload()
        {
            var s = New();
            s.Materials.RestoreFromSave(3);
            var order = s.PlanRestoration(1, 2, ReclaimPlanKind.Refit);
            Assert.That(order.total, Is.EqualTo(1087));
            Assert.That(s.TryPlaceFloorOrder(order, true), Is.True);
            Assert.That(s.Cash, Is.EqualTo(2450 - 1087));
            Assert.That(s.Materials.Stock, Is.Zero);
            Assert.That(s.ProjectReceipts, Is.Empty);
            Close(s);
            var state = new SimState();
            s.CaptureTo(state);
            Assert.That(state.buildJobs.Single().invoice, Is.EqualTo(1087));
            var loaded = New();
            loaded.RestoreFrom(state);
            Close(loaded);
            Assert.That(loaded.ProjectReceipts.Count, Is.EqualTo(2));
            Assert.That(loaded.ProjectReceipts.Sum(x => x.workPaid), Is.EqualTo(1087));
            var first = loaded.ReceiptsFor(207);
            Assert.That(first.workPaid, Is.EqualTo(544));
            Assert.That(first.restored && first.paidKnown && !first.staffCleared, Is.True);
            Assert.That(first.finishedDay, Is.EqualTo(2));
            Assert.That(first.beforeRate, Is.EqualTo(80));
            Assert.That(first.listedRate, Is.EqualTo(130));
            Assert.That(first.Received, Is.Zero);
            Assert.That(first.firstDay, Is.Zero);
        }

        [Test]
        public void ShortageOrLackOfCashDoesNotBuyUnusableSupplies()
        {
            var s = New();
            s.Materials.RestoreFromSave(0);
            s.Warehouse.SetCapacity(1);
            var plan = s.PlanRestoration(1, 1, ReclaimPlanKind.Refit);
            Assert.That(s.TryPlaceFloorOrder(plan), Is.False);
            Assert.That(s.Cash, Is.EqualTo(2450));
            Assert.That(s.Materials.Stock, Is.Zero);
            s.Warehouse.SetCapacity(10);
            Assert.That(s.TrySpendCash(1800), Is.True);
            Assert.That(s.TryStartReclaim(ReclaimPlanKind.Refit, new[] {207}, out _, true, buyMissing: true), Is.False);
            Assert.That(s.Cash, Is.EqualTo(650));
            Assert.That(s.Materials.Stock, Is.Zero);
            Assert.That(s.Renovations.Active, Is.Empty);
        }

        [TestCase(HotelScale.Classic)]
        [TestCase(HotelScale.Townhouse)]
        [TestCase(HotelScale.Courtyard)]
        [TestCase(HotelScale.Grand)]
        [TestCase(HotelScale.LaneInn)]
        public void OpeningCareAndFirstSaleAreLocalToTheTenRoomInn(HotelScale scale)
        {
            var s = New(scale);
            Assert.That(s.FirstSalePriority(201), Is.False);
            Assert.That(s.FirstSalePriority(999), Is.False);
            Assert.That(s.TryStartJunkClearing(207,out _), Is.True);
            Assert.That(s.ApplyJunkClearingVisit(207,JunkClearingModel.WorkUnitsPerRoom), Is.True);
            Assert.That(s.FirstSalePriority(207), Is.False);
            bool inn = scale == HotelScale.LaneInn;
            float extra = inn ? HotelGrowth.InheritedCare : 0f;
            foreach (var item in s.Furniture.InRoom(207))
            {
                Assert.That(item.newness, Is.InRange(.05f+extra,.15f+extra));
                Assert.That(item.health, Is.InRange(.20f+extra,.50f+extra));
            }
            s.Rooms.SetState(207,RoomSimState.Ready);
            Assert.That(s.FirstSalePriority(207), Is.EqualTo(inn));
            Assert.That(s.Cash,Is.EqualTo(2450));
            if (!inn) return;
            Assert.That(s.InvitePostcardGuest(207,false), Is.True);
            Assert.That(s.FirstSalePriority(207),Is.False);
            Assert.That(s.WithdrawPostcardInvitation(),Is.True);
            var before = new SimState();
            s.CaptureTo(before);
            var loaded = New();
            loaded.RestoreFrom(before);
            Assert.That(loaded.FirstSalePriority(207),Is.True);
            GuestAt(loaded,207,80,1,BookingChannels.DirectId);
            Assert.That(loaded.FirstSalePriority(207),Is.False);
            Close(loaded);
            Assert.That(loaded.ReceiptsFor(207).FirstReceipt,Is.Positive);
            loaded.Rooms.SetState(207,RoomSimState.Ready);
            Assert.That(loaded.FirstSalePriority(207),Is.False);
            var after = new SimState();
            loaded.CaptureTo(after);
            s.RestoreFrom(after);
            Assert.That(s.FirstSalePriority(207),Is.False);
        }

        [Test]
        public void ClearingRecordsOneFreeHandoverAndRefittingReplacesItsStatement()
        {
            var s = New();
            Assert.That(s.TryStartJunkClearing(207, out _), Is.True);
            Assert.That(s.ApplyJunkClearingVisit(207, JunkClearingModel.WorkUnitsPerRoom), Is.True);
            Assert.That(s.ApplyJunkClearingVisit(207, JunkClearingModel.WorkUnitsPerRoom), Is.False);
            var free = s.ReceiptsFor(207);
            Assert.That(free.staffCleared && free.restored && free.paidKnown, Is.True);
            Assert.That(free.workPaid, Is.Zero);
            Assert.That(free.Covered, Is.False);
            GuestAt(s, 207, 80, 1, BookingChannels.DirectId);
            Close(s);
            Assert.That(s.ReceiptsFor(207).FirstReceipt, Is.EqualTo(s.RoomIncomeToday).And.Positive);
            Assert.That(s.TryStartRenovation(RenovationPlanKind.Standard, new[] {207}, out _, true), Is.True);
            Assert.That(s.ReceiptsFor(207).FirstReceipt, Is.Positive);
            Close(s);
            Assert.That(s.ProjectReceipts.Count, Is.EqualTo(1));
            var current = s.ReceiptsFor(207);
            Assert.That(current.restored || current.staffCleared, Is.False);
            Assert.That(current.workPaid, Is.EqualTo(460));
            Assert.That(current.nights, Is.Zero);
        }

        [Test]
        public void ActualNightlyCommissionIsSubtractedExactlyOnceAndApprovedRefundsReverseCoverage()
        {
            var s = New();
            Assert.That(s.TryStartRenovation(RenovationPlanKind.Standard, new[] {201}, out _, true), Is.True);
            Close(s);
            GuestAt(s, 201, 300, 2, BookingChannels.PlatformAId);
            Close(s);
            var first = s.ReceiptsFor(201);
            int net = s.RoomIncomeToday - s.CommissionToday;
            Assert.That(first.Received, Is.EqualTo(net));
            Assert.That(first.FirstReceipt, Is.EqualTo(net));
            Assert.That(first.firstFees, Is.EqualTo(s.CommissionToday).And.Positive);
            Assert.That(s.Safebox.Balance, Is.EqualTo(net));
            Assert.That(first.Covered, Is.False);
            var snapshot = new SimState();
            s.CaptureTo(snapshot);
            s.BeginDay();
            Close(s);
            var row = s.ReceiptsFor(201);
            Assert.That(snapshot.journey.receipts.Single().nights, Is.EqualTo(1));
            Assert.That(row.nights, Is.EqualTo(2));
            Assert.That(row.Received, Is.EqualTo(net + s.RoomIncomeToday - s.CommissionToday));
            Assert.That(row.coveredDay, Is.EqualTo(3));
            Assert.That(row.Left, Is.Zero);
            int refund = s.RoomIncomeToday;
            s.CaptureTo(snapshot);
            snapshot.runtime.refunds.Add(new HotelSim.RefundRequest
                { billedDay = 3, roomNumber = 201, amount = refund, requestId = 87 });
            s.RestoreFrom(snapshot);
            int previous = s.Cash;
            Assert.That(s.ApproveRefund(87), Is.True);
            Assert.That(s.ApproveRefund(87), Is.False);
            Assert.That(s.Cash, Is.EqualTo(previous - refund));
            var adjusted = s.ReceiptsFor(201);
            Assert.That(adjusted.Covered, Is.False);
            Assert.That(adjusted.coveredDay, Is.Zero);
            Assert.That(adjusted.FirstReceipt, Is.EqualTo(net));
            Assert.That(adjusted.LatestReceipt, Is.EqualTo(-adjusted.lastFees));
            Assert.That(adjusted.Received, Is.EqualTo(row.Received - refund));
        }

        [Test]
        public void LegacyConstructionOmitsCostUntilTheNextNewOrder()
        {
            var s = New();
            Assert.That(s.TryStartReclaim(ReclaimPlanKind.Refit, new[] {207}, out _), Is.True);
            var state = new SimState();
            s.CaptureTo(state);
            state.buildJobs[0].invoice = 0;
            state.journey.receipts = null;
            s.RestoreFrom(state);
            Close(s);
            Close(s);
            Assert.That(s.ReceiptsFor(207).paidKnown, Is.False);
            Assert.That(s.ReceiptsFor(207).Covered, Is.False);
        }

        private static void Until(HotelSim s, int minute)
        {
            s.Clock.FastForwardTo(minute);
            while (s.Clock.TryConsumeTick()) s.StepMinute();
        }

        [Test]
        public void WorkshopOpensAtThePromisedMinuteAndLeavesDailyContractsAlone()
        {
            var s = New();
            Assert.That(s.TryStartReclaim(ReclaimPlanKind.Refit,new[] {209},out _), Is.True);
            Assert.That(s.TryStartReclaim(ReclaimPlanKind.PatchUp,new[] {207},out _), Is.True);
            Assert.That(s.Renovations.JobFor(207).workshopDue,Is.EqualTo(570));
            Until(s,525);
            Assert.That(s.Renovations.JobFor(207).Progress, Is.EqualTo(.5f).Within(.001f));
            Assert.That(s.TryStartReclaim(ReclaimPlanKind.PatchUp,new[] {208},out _),Is.True);
            Assert.That(s.Renovations.JobFor(208).workshopDue,Is.EqualTo(660));
            var state = new SimState();
            s.CaptureTo(state);
            var loaded = New();
            loaded.RestoreFrom(state);
            Assert.That(loaded.Renovations.JobFor(207).Progress, Is.EqualTo(.5f).Within(.001f));
            Assert.That(loaded.Renovations.JobFor(208).Progress, Is.Zero);
            Until(loaded,569);
            Assert.That(loaded.Rooms.At(207).state,Is.EqualTo(RoomSimState.Ruined));
            Assert.That(loaded.ReceiptsFor(207),Is.Null);
            Until(loaded,570);
            Assert.That(loaded.Rooms.At(207).state,Is.EqualTo(RoomSimState.Ready));
            Assert.That(loaded.FirstSalePriority(207),Is.True);
            Assert.That(loaded.Rooms.At(208).state,Is.EqualTo(RoomSimState.Ruined));
            Assert.That(loaded.Calendar.CapacityOn(1,RoomTier.Old),Is.EqualTo(7));
            Assert.That(loaded.ReceiptsFor(207).workPaid,Is.EqualTo(150));
            Assert.That(loaded.ReceiptsFor(207).Received,Is.Zero);
            Assert.That(loaded.TryStartReclaim(ReclaimPlanKind.PatchUp,new[]{207},out _),Is.False);
            Until(loaded,660);
            Assert.That(loaded.Rooms.At(208).state,Is.EqualTo(RoomSimState.Ready));
            Assert.That(loaded.Renovations.DaysRemainingFor(209),Is.EqualTo(2));
            Assert.That(loaded.Cash, Is.EqualTo(2450-560-300));
            Assert.That(loaded.Materials.Stock,Is.EqualTo(1));
            Assert.That(loaded.Pipeline.RoomsCleanedToday,Is.Zero);
            Close(loaded);
            Assert.That(loaded.Renovations.DaysRemainingFor(209),Is.EqualTo(1));
            Assert.That(loaded.ProjectReceipts.Count,Is.EqualTo(2));
            Assert.That(loaded.Journey.State.restored,Is.EqualTo(new[] {207,208}));
            Assert.That(loaded.Journey.State.renovated, Is.Empty);
        }

        [Test]
        public void WorkshopBatchHandoverWaitsForTheLastKeyAndSplitsTheInvoice()
        {
            var s = New();
            var order = s.PlanRestoration(1,4,ReclaimPlanKind.PatchUp);
            Assert.That(order.workshopDue,Is.EqualTo(840));
            Assert.That(s.TryPlaceFloorOrder(order),Is.True);
            Until(s,839);
            Assert.That(s.ServiceableRooms,Is.EqualTo(6));
            Until(s,840);
            Assert.That(s.Rooms.SellableCount,Is.EqualTo(10));
            Assert.That(s.ProjectReceipts.Count,Is.EqualTo(4));
            Assert.That(s.ProjectReceipts.Sum(r=>r.workPaid),Is.EqualTo(order.total));
            Assert.That(s.Journey.State.renovated,Is.Empty);
            Assert.That(s.RoomIncomeToday,Is.Zero);
        }

        [Test]
        public void CrossingTheLastSameDayQuoteRequiresANewOrder()
        {
            var s = New();
            s.Clock.JumpTo(1,1229);
            var q = s.PlanRestoration(1,1,ReclaimPlanKind.PatchUp);
            Assert.That(q.workshopDue,Is.EqualTo(1319));
            Assert.That(HotelSim.OpensToday(q.workshopDue),Is.True);
            Until(s,1230);
            Assert.That(s.TryPlaceFloorOrder(q),Is.False);
            Assert.That(s.Cash, Is.EqualTo(2450));
            Assert.That(s.Materials.Stock, Is.EqualTo(6));
            q = s.PlanRestoration(1,1,ReclaimPlanKind.PatchUp);
            Assert.That(HotelSim.OpensToday(q.workshopDue),Is.False);
            Assert.That(s.TryPlaceFloorOrder(q),Is.True);
            Until(s,1320);
            Assert.That(s.Rooms.At(207).state,Is.EqualTo(RoomSimState.Ruined));
            Assert.That(s.ReceiptsFor(207),Is.Null);
            Close(s);
            Assert.That(s.Rooms.At(207).state,Is.EqualTo(RoomSimState.Ready));
            Assert.That(s.ReceiptsFor(207).Received,Is.Zero);
        }

        [Test]
        public void PreviousThreeDayOrdersAndLargerHotelsStillRequireHousekeeping()
        {
            var s = New();
            Assert.That(s.TryStartReclaim(ReclaimPlanKind.PatchUp,new[] {207},out _),Is.True);
            var state = new SimState();
            s.CaptureTo(state);
            var job = state.buildJobs.Single();
            job.workshopDue = 0;
            job.daysRemaining = job.totalDays = 3;
            s.RestoreFrom(state);
            s.RunToEndOfDay();
            Close(s);
            Assert.That(s.Renovations.DaysRemainingFor(207),Is.EqualTo(2));
            Close(s);
            Close(s);
            Assert.That(s.Rooms.At(207).state,Is.EqualTo(RoomSimState.Dirty));
            var big = New(HotelScale.Townhouse);
            var plan = big.PlanRestoration(1,1,ReclaimPlanKind.PatchUp);
            Assert.That(plan.workshopDue,Is.Zero);
            Assert.That(plan.days,Is.EqualTo(3));
        }

        private static HotelSim FourGuests(bool keeper)
        {
            var s = New();
            s.Staff.Register(new StaffMember(StaffRole.Reception,"Jin",50));
            if (keeper) s.Staff.Register(new StaffMember(StaffRole.Housekeeper,"June",45));
            s.Staff.Register(new StaffMember(StaffRole.Inspector,"Pat",55));
            s.Shifts.ApplyTo(s.Staff);
            for (int n = 201; n <= 205; n++) s.Rooms.SetState(n,RoomSimState.Blocked);
            var state = new SimState();
            s.CaptureTo(state);
            state.runtime.pending.AddRange(new[] {0,0,0,0});
            state.runtime.planned = 4;
            s.RestoreFrom(state);
            return s;
        }

        [TestCase(true, 2, 3)]
        [TestCase(false, 0, 1)]
        public void CompareTwoRoomsAgainstTheSameGuestsAndNoOrder(bool keeper, int ready, int sales)
        {
            var s = FourGuests(keeper);
            var numbers = new[] { 208,207 };
            var now = s.CurrentCoverage();
            Assert.That(s.TryCompareRestoration(numbers,out var view),Is.True);
            Assert.That(view.before,Is.EqualTo(now.forecast));
            Assert.That(view.before.CanServe,Is.EqualTo(1));
            Assert.That(view.staffReady,Is.EqualTo(ready));
            Assert.That(view.staff.CanServe,Is.EqualTo(sales));
            Assert.That(view.workshop.CanServe,Is.EqualTo(3));
            Assert.That(view.ExtraCheckIns,Is.EqualTo(3-sales));
            Assert.That(view.ExtraTonight > 0, Is.EqualTo(!keeper));
            Assert.That(s.Clearing.Count,Is.Zero);
            Assert.That(s.Rooms.SellableCount,Is.EqualTo(1));
            Assert.That(s.Renovations.RoomsUnderRenovation,Is.Zero);
            Assert.That(s.Cash,Is.EqualTo(2450));
            Assert.That(s.CurrentCoverage(),Is.EqualTo(now));
            foreach (int n in numbers) Assert.That(s.TryStartJunkClearing(n,out _),Is.True);
            Assert.That(s.CurrentCoverage().forecast,Is.EqualTo(view.staff));
        }

        [Test]
        public void NewClearingJoinsTheQueueAndCannotTakeCreditForExistingJobs()
        {
            var s = FourGuests(true);
            Assert.That(s.TryStartJunkClearing(210,out _),Is.True);
            s.ApplyJunkClearingVisit(210,75);
            s.Clock.JumpTo(1,14*60);
            Assert.That(s.TryCompareRestoration(new[] {207,208},out var view),Is.True);
            Assert.That(view.staffReady,Is.Zero);
            Assert.That(view.staff.CanServe, Is.EqualTo(view.before.CanServe));
            Assert.That(s.Clearing.WorkDoneOn(210),Is.EqualTo(75));
            Assert.That(s.TryCompareRestoration(new[] {207,207},out _),Is.False);
            Assert.That(s.TryCompareRestoration(new[] {210},out _),Is.False);
            Assert.That(s.TryCompareRestoration(new[] {206},out _),Is.False);
            Assert.That(s.TryCompareRestoration(new[] {999},out _),Is.False);
            Assert.That(s.TryCompareRestoration(null,out _),Is.False);
        }

        [Test]
        public void WorkshopAtClosingCannotRescueTonightsSales()
        {
            var s = FourGuests(true);
            s.Clock.JumpTo(1,20*60+30);
            Assert.That(s.TryCompareRestoration(new[] {207},out var view),Is.True);
            Assert.That(view.HasWorkshop, Is.True);
            Assert.That(view.workshopDue,Is.EqualTo(SimClock.DayEndMinute));
            Assert.That(view.workshop,Is.EqualTo(view.before));
            Assert.That(view.staff,Is.EqualTo(view.before));
            Assert.That(view.ExtraTonight,Is.Zero);
            Assert.That(view.ExtraNextClose,Is.Zero);
        }

        [Test]
        public void AWorkshopCanSupplyOnlyOneKeyToTheProjectionWithoutStaffOrAnExtraArrival()
        {
            var s = New();
            s.Staff.Register(new StaffMember(StaffRole.Reception,"Jin",50));
            s.Shifts.ApplyTo(s.Staff);
            for (int n = 201; n <= 206; n++) s.Rooms.SetState(n,RoomSimState.Dirty);
            var state = new SimState();
            s.CaptureTo(state);
            state.runtime.pending.AddRange(new[] {0,0,0,0});
            state.runtime.planned = 4;
            s.RestoreFrom(state);
            var baseCase = s.PreviewTonight();
            Assert.That(baseCase.CanServe,Is.Zero);
            Assert.That(s.PreviewWorkshop(5),Is.EqualTo(baseCase));
            var trial = s.PreviewWorkshop(1);
            Assert.That(trial.Ready,Is.Zero);
            Assert.That(trial.Remaining,Is.EqualTo(4));
            Assert.That(trial.CanServe,Is.EqualTo(1));
            Assert.That(trial.PossibleRates,Is.EqualTo(80));
            Assert.That(s.PreviewTonight(),Is.EqualTo(baseCase));
            Assert.That(s.Cash,Is.EqualTo(2450));
            Assert.That(s.TryStartReclaim(ReclaimPlanKind.PatchUp,new[] {207},out _), Is.True);
            Assert.That(s.PreviewTonight(),Is.EqualTo(trial));
            Assert.That(s.CurrentCoverage().forecast.CanServe,Is.EqualTo(1));
            Assert.That(s.Rooms.SellableCount,Is.Zero);
            Assert.That(s.RoomIncomeToday,Is.Zero);
            Until(s,570);
            Assert.That(s.PreviewTonight().CanServe,Is.EqualTo(1));
            Assert.That(s.Rooms.SellableCount,Is.EqualTo(1));
            Assert.That(s.ReceiptsFor(207).Received,Is.Zero);
        }

        [TestCase(ReclaimPlanKind.PatchUp, 150, 1, 1, RoomTier.Old, false)]
        [TestCase(ReclaimPlanKind.Refit, 560, 3, 2, RoomTier.Basic, true)]
        [TestCase(ReclaimPlanKind.FullFit, 1680, 5, 1, RoomTier.Better, true)]
        public void PaidRestorationReturnsThePromisedQualityAndChapterCredit(
            ReclaimPlanKind kind, int price, int units, int days, RoomTier band, bool refurnished)
        {
            var s = New();
            var order = s.PlanRestoration(1, 1, kind);
            Assert.That(order.total, Is.EqualTo(price));
            Assert.That(order.supplies, Is.EqualTo(units));
            Assert.That(order.days, Is.EqualTo(days));
            Assert.That(order.newRefits, Is.EqualTo(refurnished ? 1 : 0));
            Assert.That(s.HandoverBand(207, kind, default), Is.EqualTo(band));
            Assert.That(s.TryPlaceFloorOrder(order, true), Is.True);
            Assert.That(s.TryPlaceFloorOrder(order, true), Is.False);
            Assert.That(s.Materials.Stock, Is.EqualTo(6 - units));
            Assert.That(s.Cash, Is.EqualTo(2450 - price));
            for (int i = 0; i < days; i++)
            {
                Assert.That(s.Rooms.At(207).tier, Is.EqualTo(RoomTier.Old));
                Assert.That(s.Journey.State.restored, Is.Empty);
                Assert.That(s.Renovations.JobFor(207).totalDays, Is.EqualTo(days));
                s.SettleDay();
                s.Clock.BeginNextDay();
            }
            Assert.That(s.Rooms.At(207).tier, Is.EqualTo(band));
            Assert.That(s.Rooms.At(207).state, Is.EqualTo(
                kind == ReclaimPlanKind.PatchUp ? RoomSimState.Ready : RoomSimState.Dirty));
            Assert.That(s.Journey.State.restored, Is.EqualTo(new[] {207}));
            Assert.That(s.Journey.State.renovated.Contains(207), Is.EqualTo(refurnished));
            Assert.That(s.Calendar.CapacityOn(s.Clock.CurrentDay, band), Is.EqualTo(refurnished ? 1 : 7));
        }

        [TestCase(RenovationPlanKind.Economy, 210, 1, 2, RoomTier.Old)]
        [TestCase(RenovationPlanKind.Standard, 460, 2, 1, RoomTier.Basic)]
        [TestCase(RenovationPlanKind.Luxury, 1500, 5, 2, RoomTier.Better)]
        public void DeliveryPriceFollowsActualFurnishingsAndKeepsExistingBookings(
            RenovationPlanKind kind, int price, int units, int days, RoomTier band)
        {
            var s = New();
            s.Bookings.Add(BookingChannels.DirectId, 5, 2, RoomTier.Old, 73, GuestSegment.Budget, 1);
            var order = s.PlanRenovation(1, 1, kind);
            Assert.That(order.total, Is.EqualTo(price));
            Assert.That(order.supplies, Is.EqualTo(units));
            Assert.That(order.days, Is.EqualTo(days));
            Assert.That(s.HandoverBand(201, null, kind), Is.EqualTo(band));
            Assert.That(s.TryPlaceFloorOrder(order, true), Is.True);
            for (int i = 0; i < days; ++i) { s.SettleDay(); s.Clock.BeginNextDay(); }
            Assert.That(s.Rooms.At(201).tier, Is.EqualTo(band));
            Assert.That(s.Journey.State.renovated, Is.EqualTo(new[] {201}));
            var existing = s.Bookings.ArrivalsFor(5).Single();
            Assert.That(existing.lockedPrice, Is.EqualTo(73));
            Assert.That(existing.tier, Is.EqualTo(RoomTier.Old));
        }

        [Test]
        public void ManualChoiceOverridesJustOneRoomAndPersistsThroughExpansion()
        {
            var s = New();
            var plan = s.PlanRestoration(1, 2, ReclaimPlanKind.Refit);
            Assert.That(plan.total, Is.EqualTo(952));
            Assert.That(s.TryPlaceFloorOrder(plan, true), Is.True);
            Assert.That(s.Cash, Is.EqualTo(2450 - 952));
            s.SettleDay();
            s.Clock.BeginNextDay();
            s.SetPriceBand(207, RoomTier.Old);
            s.Safebox.RestoreFromSave(2, 125);
            Assert.That(s.TryPrepareExpansion(HotelScale.Townhouse, out var save), Is.True);
            Assert.That(save.buildJobs.Single().relist, Is.EqualTo(new[] {208}));
            var larger = New(HotelScale.Townhouse);
            larger.RestoreFrom(save);
            Assert.That(larger.Renovations.DaysRemainingFor(208), Is.EqualTo(1));
            larger.SettleDay();
            Assert.That(larger.Rooms.At(207).tier, Is.EqualTo(RoomTier.Old));
            Assert.That(larger.Rooms.At(208).tier, Is.EqualTo(RoomTier.Basic));
            Assert.That(larger.ServiceableRenovations, Is.EqualTo(2));
        }

        [Test]
        public void ClassicPricesAndMissingNewFieldsNeverRepriceAJob()
        {
            var old = New(HotelScale.Classic);
            Assert.That(old.QuoteRenovation(RenovationPlanKind.Standard, 1), Is.EqualTo(1300));
            Assert.That(old.QuoteReclaim(ReclaimPlanKind.Refit, 1), Is.EqualTo(1400));
            Assert.That(old.TryStartReclaim(ReclaimPlanKind.Refit, new[] {207}, out _), Is.True);
            var state = new SimState();
            old.CaptureTo(state);
            state.buildJobs.Single().relist = null;
            var s = New(HotelScale.Classic);
            s.RestoreFrom(state);
            Assert.That(s.Renovations.JobFor(207).relist, Is.Empty);
            Assert.That(s.Renovations.JobFor(207).totalDays, Is.EqualTo(4));
            for (int i = 0; i < 4; i++) { s.SettleDay(); s.Clock.BeginNextDay(); }
            Assert.That(s.Rooms.At(207).tier, Is.EqualTo(RoomTier.Old));
            Assert.That(s.Journey.State.renovated, Is.Empty);
            Assert.That(s.Journey.State.restored, Is.EqualTo(new[] {207}));
        }

        [Test]
        public void GuestsConsiderAnAvailableCheaperBandForTheWholeStayBeforeBooking()
        {
            var s = New();
            var intent = new BookingIntent(BookingChannels.DirectId, 2, 3, RoomTier.Better, GuestSegment.Vip);
            for (int d = 2; d <= 4; ++d)
            {
                s.Calendar.SetCapacity(d, RoomTier.Basic, 1);
                s.Calendar.SetCapacity(d, RoomTier.Old, 1);
            }
            Assert.That(s.TryQuoteAvailableBand(intent, out var first), Is.True);
            Assert.That(first, Is.EqualTo(RoomTier.Basic));
            s.Calendar.Reserve(3, 1, RoomTier.Basic);
            Assert.That(s.TryQuoteAvailableBand(intent, out var next), Is.True);
            Assert.That(next, Is.EqualTo(RoomTier.Old));
            s.Calendar.Reserve(4, 1, RoomTier.Old);
            Assert.That(s.TryQuoteAvailableBand(intent, out _), Is.False);
            s.Calendar.SetCapacity(4, RoomTier.Better, 1);
            Assert.That(s.TryQuoteAvailableBand(new BookingIntent(0, 4, 1, RoomTier.Old, GuestSegment.Budget), out _), Is.False);
            Assert.That(s.Bookings.All, Is.Empty);
            var old = New(HotelScale.Classic);
            old.RefreshCapacityForHorizon();
            Assert.That(old.TryQuoteAvailableBand(intent, out _), Is.False);
        }

        [Test]
        public void LargeOrdersKeepThePublishedDiscountAndCoverSalvage()
        {
            var s = New(HotelScale.Grand);
            const int n = 40;
            int fit = s.QuoteReclaim(ReclaimPlanKind.FullFit, n);
            int luxury = s.QuoteRenovation(RenovationPlanKind.Luxury, n);
            Assert.That(fit, Is.EqualTo(s.PlanRestoration(1, n, ReclaimPlanKind.FullFit).labor));
            s.Furniture.ReplaceRoomWithTopTier(201);
            int salvage = s.Furniture.InRoom(201).Sum(f =>
                FurnitureWearModel.SalvageValue(FurnitureCatalog.Get(f.kindId).cashCost, f.newness));
            Assert.That(fit, Is.GreaterThan(n * salvage));
            Assert.That(luxury, Is.GreaterThan(n * salvage));
        }
    }
}
