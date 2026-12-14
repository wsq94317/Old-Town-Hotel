using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class RotaPreviewTest
    {
        [TestCase(1, ShiftTier.Normal, 0)]
        [TestCase(1, ShiftTier.Lean, 0)]
        [TestCase(7, ShiftTier.Full, 1)]
        [TestCase(6, ShiftTier.Skeleton, 2)]
        public void HiringPreviewMatchesShiftPlacementWithoutChangingWork(int day, ShiftTier tier, int nights)
        {
            var staff = new StaffRoster();
            var plan = new ShiftPlan();
            plan.SetTier(StaffRole.Reception,tier);
            plan.SetNightCount(StaffRole.Reception,nights);
            int first = staff.Register(new StaffMember(StaffRole.Reception,"One",50));
            staff.Register(new StaffMember(StaffRole.Housekeeper,"Two",45));
            plan.ApplyTo(staff);
            staff.SetState(first,StaffOperationalState.Working);
            var extra = new StaffMember(StaffRole.Reception,"Three",69);
            int cost = plan.DailyWageCost(staff,day);
            var q = plan.Preview(staff,day,extra.Role,hire:extra);
            Assert.That(staff.Count,Is.EqualTo(2));
            Assert.That(plan.DailyWageCost(staff,day),Is.EqualTo(cost));
            Assert.That(staff.StateOf(first),Is.EqualTo(StaffOperationalState.Working));
            int id = staff.Register(extra);
            plan.ApplyTo(staff,preserveCurrentWork:true);
            Assert.That(q.wages,Is.EqualTo(plan.DailyWageCost(staff,day)));
            Assert.That(q.day,Is.EqualTo(staff.OnDutyCountOfRole(extra.Role)));
            Assert.That(staff.TryGet(id,out var added));
            Assert.That(q.startsToday,Is.EqualTo(added.IsOnDuty));
            Assert.That(q.startsTonight,Is.EqualTo(plan.IsOnNightShift(id)));
            var dismiss = plan.Preview(staff,day,extra.Role,dismiss:extra);
            Assert.That(dismiss.wages,Is.EqualTo(cost));
        }
    }
}
