using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class ShiftCapacityTest
    {
        private static HotelSim Hotel(int minute = 480, int dirty = 12, int due = 0, int desks = 1,
                                      bool waiting = false, int day = 1)
        {
            var rooms = new RoomDefinition[16];
            for (int i = 0; i < rooms.Length; ++i)
                rooms[i] = new RoomDefinition(201 + i, 1, 1, Room2DRoomCategory.Single, RoomTier.Old,
                    i < dirty ? RoomSimState.Dirty : RoomSimState.Ready);
            var staff = new StaffRoster();
            staff.Register(new StaffMember(StaffRole.Housekeeper, "Ron", 45));
            for (int i = 0; i < desks; ++i)
                staff.Register(new StaffMember(StaffRole.Reception, "Jo" + i, 50));
            var s = new HotelSim(new RoomLedger(rooms), staff, RoomRateTable.Default, DemandConfig.Default, 2000, 5);
            s.Clock.JumpTo(day,minute);
            s.FurnishInheritedRooms();
            s.Shifts.ApplyTo(staff);
            var save = new SimState();
            for (int i = 0; i < due; ++i)
                s.Bookings.Add(BookingChannels.PlatformAId, day, 1, RoomTier.Old, 100, GuestSegment.Business, day);
            s.CaptureTo(save);
            for (int i = 0; i < due; ++i)
                (waiting ? save.runtime.desk : save.runtime.pending).Add(i + 1);
            save.runtime.planned = due;
            save.runtime.released = waiting ? due : 0;
            s.RestoreFrom(save);
            s.Pipeline.ServiceEnabled = false; // the scene owns actual jobs
            return s;
        }

        private static StaffMember Hire() => new StaffMember(StaffRole.Housekeeper,"Lee",40);

        [Test]
        public void TrialUsesTheSameBookingsAndCommissionWithoutInterruptingService()
        {
            var s = Hotel(dirty:16, due:14);
            var e = s.Staff.Entries[0];
            s.Staff.SetState(e.staffId, StaffOperationalState.Working);
            e.fatigue = .8f;
            var before = s.CurrentCoverage();
            Assert.That(before.forecast.Remaining, Is.EqualTo(14));
            Assert.That(before.turned, Is.InRange(4,8));
            Assert.That(s.PreviewCoverage(StaffRole.Housekeeper).cleaningRate, Is.EqualTo(before.cleaningRate));
            var trial = s.PreviewCoverage(StaffRole.Housekeeper,hire:Hire());
            Assert.That(trial.turned, Is.EqualTo(16));
            Assert.That(trial.forecast.CanServe, Is.GreaterThan(before.forecast.CanServe));
            Assert.That(trial.RoomSales, Is.EqualTo(82 * trial.forecast.CanServe));
            Assert.That(trial.AfterWagesChange(before), Is.EqualTo(82*(trial.forecast.CanServe - before.forecast.CanServe) - 40));
            for (int i = 0; i < 30; ++i) s.PreviewCoverage(StaffRole.Housekeeper,hire:Hire());
            Assert.That(s.Staff.Count, Is.EqualTo(2));
            Assert.That(s.Staff.Entries[0], Is.SameAs(e));
            Assert.That(e.IsProductive, Is.True);
            Assert.That(e.fatigue, Is.EqualTo(.8f));
            Assert.That(s.Rooms.DirtyBacklog, Is.EqualTo(16));
            Assert.That(s.Pipeline.TicksRun, Is.Zero);
            Assert.That(s.Pipeline.ServiceEnabled, Is.False);
            Assert.That(s.Cash, Is.EqualTo(2000));
            Assert.That(s.CurrentCoverage().forecast.Remaining, Is.EqualTo(14));
            Assert.That(s.Staff.Register(Hire()), Is.EqualTo(3));
        }

        [TestCase(0)]
        [TestCase(3)]
        public void SpareRoomsDoNotGenerateExtraDemand(int orders)
        {
            var s = Hotel(due:orders);
            var before = s.CurrentCoverage();
            var trial = s.PreviewCoverage(StaffRole.Housekeeper,hire:Hire());
            Assert.That(trial.turned, Is.GreaterThan(before.turned));
            Assert.That(trial.RoomSales, Is.EqualTo(before.RoomSales));
            Assert.That(trial.AfterWagesChange(before), Is.EqualTo(-40));
            var off = s.PreviewCoverage(StaffRole.Housekeeper, ShiftTier.Skeleton, hire:Hire());
            Assert.That(off.cleaners, Is.EqualTo(1));
            Assert.That(off.turned, Is.EqualTo(before.turned));
            Assert.That(off.AfterWagesChange(before), Is.Zero);
        }

        [TestCase(1)]
        [TestCase(6)]
        [TestCase(14)]
        public void FirstWeekCountsTheFeeOnceAndPricesTheActualSevenNights(int day)
        {
            var s = Hotel(day:day, due:3);
            s.Safebox.Deposit(50);
            s.Payroll.Accrue(1900);
            var quote = s.ReviewHire(Hire(),80);
            Assert.That(quote.extraPay,Is.EqualTo(5*40 + 2*52));
            Assert.That(quote.cost,Is.EqualTo(384));
            Assert.That(quote.reserve,Is.EqualTo(2000-80+50-1900 -
                (PricingPolicy.IsWeekend(day) ? 58+65+52 : 45+50+40)));
            Assert.That(quote.Nights,Is.EqualTo(6));
            Assert.That(quote.example.start,Is.EqualTo(day));
            Assert.That(quote.example.NetPerSale,Is.EqualTo(69));
            for (int d=day;d<day+7;d++) s.Pricing.SetOverride(d,PriceTemplate.Clearance);
            var discount = s.ReviewHire(Hire(),80);
            Assert.That(discount.Nights,Is.GreaterThan(quote.Nights));
            Assert.That(discount.cost,Is.EqualTo(quote.cost));
            s.CommissionRate = 1f;
            Assert.That(s.ReviewHire(Hire(),80).Nights,Is.Null);
            Assert.That(s.CurrentCoverage().forecast.Remaining,Is.EqualTo(3));
            Assert.That(s.Staff.Count,Is.EqualTo(2));
            Assert.That(s.Payroll.Owed,Is.EqualTo(1900));
            Assert.That(s.Safebox.Balance,Is.EqualTo(50));
            Assert.That(s.Cash,Is.EqualTo(2000));
        }

        [Test]
        public void AFullShiftIncludesExistingStaffWhoWouldOtherwiseBeOff()
        {
            var s = Hotel();
            s.Staff.Register(new StaffMember(StaffRole.Housekeeper,"Joy",36));
            s.Shifts.SetTier(StaffRole.Housekeeper,ShiftTier.Skeleton);
            s.Shifts.ApplyTo(s.Staff);
            var idle = s.ReviewHire(Hire(),80);
            Assert.That(idle.cost,Is.EqualTo(80));
            Assert.That(idle.extraPay,Is.Zero);
            var full = s.ReviewHire(Hire(),80,ShiftTier.Full);
            Assert.That(full.extraPay,Is.EqualTo(5*(36+40)+2*(47+52)));
            Assert.That(full.reserve,Is.EqualTo(idle.reserve - 36 - 40));
            Assert.That(s.Shifts.TierOf(StaffRole.Housekeeper),Is.EqualTo(ShiftTier.Skeleton));
            Assert.That(s.Staff.OnDutyCountOfRole(StaffRole.Housekeeper),Is.EqualTo(1));
        }

        [Test]
        public void OneNightPostKeepsADayDeskAndCountsBothPremiums()
        {
            var s = Hotel(day:7);
            s.Shifts.SetNightCount(StaffRole.Reception,1);
            s.Shifts.ApplyTo(s.Staff);
            var hire = new StaffMember(StaffRole.Reception,"Dani",50);
            var quote = s.ReviewHire(hire,100);
            Assert.That(quote.extraPay,Is.EqualTo(5*75+2*90));
            Assert.That(quote.cost,Is.EqualTo(655));
            Assert.That(quote.Nights,Is.EqualTo(10));
            Assert.That(s.Shifts.NightStaffOnDuty,Is.Zero);
        }

        [Test]
        public void DismissalCannotSilentlyUseTheLiveRoster()
        {
            var s = Hotel(dirty:16,due:10);
            s.Pipeline.ServiceEnabled = true;
            Assert.That(s.CurrentCoverage().RoomSales, Is.Positive);
            var trial = s.PreviewCoverage(StaffRole.Housekeeper, dismiss:s.Staff.Entries[0].member);
            Assert.That(trial.turned, Is.Zero);
            Assert.That(trial.RoomSales, Is.Zero);
            Assert.That(trial.forecast.ShortOfRooms, Is.GreaterThan(0));
            Assert.That(s.CurrentCoverage().cleaners, Is.EqualTo(1));
        }

        [Test]
        public void EveningReceptionUsesActualNightLimitAndPremiumWithNoSupperOrDuplicateTickets()
        {
            var s = Hotel(SimClock.DayEndMinute - 1,0,9,2,true,6);
            var before = s.CurrentCoverage();
            var trial = s.PreviewCoverage(StaffRole.Reception,nights:4);
            Assert.That(before.forecast.CanServe, Is.Zero);
            Assert.That(trial.posts, Is.EqualTo(1));
            Assert.That(trial.nightSlots, Is.EqualTo(5));
            Assert.That(trial.forecast.ViaNight, Is.EqualTo(5));
            Assert.That(trial.forecast.TooLate, Is.EqualTo(4));
            Assert.That(trial.RoomSales, Is.EqualTo(410));
            Assert.That(trial.TodayRoomSales, Is.Zero);
            Assert.That(trial.forecast.NextCloseNet, Is.EqualTo(410));
            Assert.That(trial.forecast.ProjectedSales, Is.Zero);
            Assert.That(trial.forecast.PossibleSupper, Is.Zero);
            Assert.That(trial.wages, Is.EqualTo(s.Shifts.Preview(s.Staff,6,StaffRole.Reception,nights:4).wages));
            Assert.That(trial.wages - before.wages, Is.EqualTo(25));
            Assert.That(s.Shifts.NightStaffOnDuty, Is.Zero);
            Assert.That(s.DeskQueueLength, Is.EqualTo(9));
            Assert.That(s.PreviewTonight().CanServe, Is.Zero);
        }

        [Test]
        public void NightShiftReceiptsStayOutOfTodaysRevenueAcrossReloadAndAreBilledOnce()
        {
            var s = Hotel(SimClock.DayEndMinute - 1, 0, 6, 2, true);
            s.Shifts.SetNightCount(StaffRole.Reception,1);
            s.Shifts.ApplyTo(s.Staff);
            var quote = s.CurrentCoverage();
            s.Clock.JumpTo(1,SimClock.DayEndMinute);
            s.SettleDay();
            s.Clock.BeginNextDay();
            Assert.That(s.NightCheckInsToday, Is.EqualTo(5));
            Assert.That(s.NightDeskBookedNet, Is.EqualTo(quote.forecast.NextCloseNet));
            Assert.That(s.LastRoomBills, Is.Empty);
            Assert.That(s.RoomIncomeToday, Is.Zero);
            var saved = new SimState();
            s.CaptureTo(saved);
            var copy = Hotel(desks:2);
            copy.RestoreFrom(saved);
            Assert.That(copy.NightDeskBookedNet, Is.EqualTo(410));
            Assert.That(copy.RoomIncomeToday, Is.Zero);
            copy.BeginDay();
            Assert.That(copy.NightDeskBookedNet, Is.Zero);
            Assert.That(copy.PreviewTonight().Contract, Is.EqualTo(500));
            copy.Clock.JumpTo(2,SimClock.DayEndMinute);
            copy.SettleDay();
            Assert.That(copy.LastRoomBills.Count, Is.EqualTo(5));
            Assert.That(copy.RoomIncomeToday, Is.Positive);
            Assert.That(copy.ActiveStayCount, Is.Zero);
        }

        [Test]
        public void NightDeskDoesNotAddRoomsAndExtraClerksCannotAddCounters()
        {
            var s = Hotel(SimClock.DayEndMinute - 1,14,11,7,true);
            var trial = s.PreviewCoverage(StaffRole.Reception,ShiftTier.Full,nights:4);
            Assert.That(trial.posts, Is.EqualTo(ServiceCapacityModel.MaxDeskPosts));
            Assert.That(trial.nightSlots, Is.EqualTo(NightDeskModel.CapacityFor(ServiceCapacityModel.MaxDeskPosts)));
            Assert.That(trial.forecast.ViaNight, Is.EqualTo(2));
            Assert.That(trial.forecast.ShortOfRooms, Is.EqualTo(9));
            Assert.That(trial.turned, Is.Zero);
        }

        [Test]
        public void ClearingFirstConsumesTheSameQuarterHoursAsTheDelegatedCrew()
        {
            var s = Hotel(14 * 60 + 30, 12);
            s.Rooms.SetState(216,RoomSimState.Ruined);
            Assert.That(s.TryStartJunkClearing(216,out _), Is.True);
            Assert.That(s.CurrentCoverage().turned, Is.GreaterThan(0));
            s.ClearRuinsFirst = true;
            Assert.That(s.CurrentCoverage().turned, Is.Zero);
            Assert.That(s.PreviewCoverage(StaffRole.Housekeeper,hire:Hire()).turned, Is.GreaterThan(0));
            Assert.That(s.Clearing.WorkDoneOn(216), Is.Zero);
            s.ApplyJunkClearingVisit(216,75);
            Assert.That(s.CurrentCoverage().turned, Is.GreaterThan(0));
            s.Clock.JumpTo(1,PhaseScheduler.CheckInPeakStart);
            Assert.That(s.PreviewCoverage(StaffRole.Housekeeper,hire:Hire()).turned, Is.Zero);
        }

        [TestCase(0, 2)]
        [TestCase(495, 3)]
        // By 15:59 the idle crew has banked the one-room credit allowed
        // by SimPipeline. At 16:00 housekeeping is closed even with credit.
        [TestCase(959, 3)]
        [TestCase(960, 2)]
        public void CheckoutAndHaulingOnlyHelpIfTheRoomWillBeCleaned(int departure, int canServe)
        {
            var s = Hotel(dirty:0, due:4);
            s.Rooms.SetState(201,RoomSimState.Occupied);
            s.Rooms.SetState(203,RoomSimState.Ruined);
            for (int n = 204; n <= 216; ++n) s.Rooms.SetState(n,RoomSimState.Blocked);
            Assert.That(s.TryStartJunkClearing(203,out _), Is.True);
            s.ScheduledDepartureMinute = n => n == 201 ? departure : 0;
            var plan = s.CurrentCoverage();
            Assert.That(plan.forecast.Ready, Is.EqualTo(1));
            Assert.That(plan.forecast.CanServe, Is.EqualTo(canServe));
            Assert.That(plan.forecast.RelyOnTurnover, Is.EqualTo(canServe - 1));
            Assert.That(plan.clearing, Is.EqualTo(1));
            Assert.That(plan.cleared, Is.EqualTo(1));
            Assert.That(plan.clearedReady, Is.EqualTo(1));
            Assert.That(s.PreviewCoverage(StaffRole.Housekeeper).forecast, Is.EqualTo(plan.forecast));
            Assert.That(s.Rooms.At(201).state, Is.EqualTo(RoomSimState.Occupied));
            Assert.That(s.Rooms.At(203).state, Is.EqualTo(RoomSimState.Ruined));
            Assert.That(s.Clearing.WorkDoneOn(203), Is.Zero);
            Assert.That(s.Pipeline.TicksRun, Is.Zero);
        }

        [Test]
        public void OrderComparisonReusesTheRosterAndNeverChangesPriorities()
        {
            var s = Hotel(dirty:10, due:14);
            for (int n = 213; n <= 216; ++n)
            {
                s.Rooms.SetState(n,RoomSimState.Ruined);
                Assert.That(s.TryStartJunkClearing(n,out _), Is.True);
            }
            var before = s.CurrentCoverage();
            var trial = s.PreviewServiceOrder(true);
            Assert.That(s.ClearRuinsFirst, Is.False);
            Assert.That(trial.wages, Is.EqualTo(before.wages));
            Assert.That(trial.cleared, Is.GreaterThan(before.cleared));
            Assert.That(trial.turned, Is.LessThan(before.turned));
            Assert.That(trial.forecast.CanServe, Is.LessThan(before.forecast.CanServe));
            Assert.That(s.PreviewServiceOrder(false), Is.EqualTo(before));
            s.ClearRuinsFirst = true;
            Assert.That(s.CurrentCoverage(), Is.EqualTo(trial));
            Assert.That(s.Clearing.RemainingVisits, Is.EqualTo(16));
            Assert.That(s.Rooms.DirtyBacklog, Is.EqualTo(10));
        }

        [Test]
        public void LastQuarterCanFinishHaulingWithoutTimeForCleaning()
        {
            var s = Hotel(15*60+44,0,2);
            s.Rooms.SetState(216,RoomSimState.Ruined);
            Assert.That(s.TryStartJunkClearing(216,out _), Is.True);
            s.ApplyJunkClearingVisit(216,75);
            var plan = s.CurrentCoverage();
            Assert.That(plan.workload, Is.EqualTo(1));
            Assert.That(plan.cleared, Is.EqualTo(1));
            Assert.That(plan.clearedReady, Is.Zero);
            Assert.That(plan.turned, Is.Zero);
            Assert.That(s.Clearing.WorkDoneOn(216),Is.EqualTo(75));
            s.Clock.JumpTo(1,15*60+45);
            Assert.That(s.CurrentCoverage().cleared,Is.Zero);
        }

        [Test]
        public void TwoKeepersRecoverSpareTimeButNoCrewCannotClear()
        {
            var s = Hotel(dirty:12, due:6);
            for (int n = 213; n <= 215; ++n)
            {
                s.Rooms.SetState(n,RoomSimState.Ruined);
                Assert.That(s.TryStartJunkClearing(n,out _), Is.True);
            }
            var solo = s.CurrentCoverage();
            Assert.That(solo.clearing,Is.EqualTo(3));
            Assert.That(solo.cleared,Is.Zero);
            var extra = s.PreviewCoverage(StaffRole.Housekeeper, ShiftTier.Full, hire:Hire());
            Assert.That(extra.cleared, Is.Positive);
            Assert.That(extra.clearedReady, Is.Positive);
            Assert.That(extra.turned, Is.EqualTo(12 + extra.clearedReady));
            var none = s.PreviewCoverage(StaffRole.Housekeeper, dismiss:s.Staff.Entries[0].member);
            Assert.That(none.cleared,Is.Zero);
            Assert.That(none.turned,Is.Zero);
            s.ClearRuinsFirst = true;
            var priority = s.CurrentCoverage();
            Assert.That(priority.cleared,Is.EqualTo(3));
            Assert.That(priority.turned,Is.LessThan(solo.turned));
            Assert.That(s.Clearing.Count, Is.EqualTo(3));
            Assert.That(s.Rooms.DirtyBacklog, Is.EqualTo(12));
        }

        [Test]
        public void InspectionBacklogAndSettledBillsRespectTheirBoundaries()
        {
            var s = Hotel(dirty:0, due:3);
            s.Rooms.SetState(201,RoomSimState.AwaitingInspection);
            Assert.That(s.CurrentCoverage().workload, Is.EqualTo(1));
            Assert.That(s.CurrentCoverage().turned, Is.Zero);
            var inspector = new StaffMember(StaffRole.Inspector,"Al",60);
            Assert.That(s.PreviewCoverage(StaffRole.Inspector,hire:inspector).turned, Is.EqualTo(1));
            s.Clock.JumpTo(1,SimClock.DayEndMinute);
            s.SettleDay();
            s.Clock.BeginNextDay();
            var quote = s.PreviewCoverage(StaffRole.Inspector,hire:inspector);
            Assert.That(quote.forecast.Closed, Is.True);
            Assert.That(quote.RoomSales, Is.Zero);
            Assert.That(quote.turned, Is.Zero);
        }
    }
}
