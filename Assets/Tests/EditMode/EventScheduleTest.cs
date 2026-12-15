using System;
using NUnit.Framework;

// M4 事件排程：1-2 个不重复、时窗内定时、按时间排序、种子确定。
namespace OldTownHotel.Tests.EditMode
{
    [TestFixture]
    public class EventScheduleTest
    {
        [Test]
        public void ServiceCallsRespectTradingHoursAndResumeAtTheOriginalMinute()
        {
            bool Small(EventAnchor a) => a == EventAnchor.FrontDesk || a == EventAnchor.Lounge ||
                a == EventAnchor.RandomOccupiedRoom;
            for (int day = 1; day <= 420; day++)
            {
                var call = ServiceCall.Plan(day,4242,Small);
                Assert.That(Small(call.Definition().Anchor));
                Assert.That(ServiceCall.Plan(day,4242,Small),Is.EqualTo(call));
                Assert.That(call.InWindow(day,call.minute));
                Assert.That(call.InWindow(day,call.minute-1), Is.False);
                Assert.That(call.InWindow(day+1,call.minute), Is.False);
                Assert.That(call.InWindow(day,call.Deadline-1));
                Assert.That(call.InWindow(day,call.Deadline), Is.False);
                call.closed = true;
                Assert.That(call.InWindow(day,call.minute), Is.False);
                var any = ServiceCall.Plan(day,4242,a=>true);
                Assert.That(any.minute,Is.InRange(SimClock.DayStartMinute,SimClock.DayEndMinute-30));
                Assert.That(any.Deadline,Is.InRange(any.minute+30,SimClock.DayEndMinute));
            }
            Assert.That(ServiceCall.Plan(1,42,a=>false).closed);
        }

        [Test]
        public void Schedules_OneOrTwo_DistinctEvents()
        {
            // 降频决定（2026-07-28 试玩）：事件是调剂不是第二份全职工作
            for (int seed = 0; seed < 30; seed++)
            {
                var list = EventScheduleLogic.ScheduleForDay(EventCatalog.All, new Random(seed));
                Assert.That(list.Count, Is.InRange(1, 2), "seed " + seed);
                var ids = new System.Collections.Generic.HashSet<string>();
                foreach (var s in list) Assert.IsTrue(ids.Add(s.Def.Id), "duplicate in seed " + seed);
            }
        }

        [Test]
        public void TriggerHours_WithinWindow_AndSorted()
        {
            for (int seed = 0; seed < 30; seed++)
            {
                var list = EventScheduleLogic.ScheduleForDay(EventCatalog.All, new Random(seed));
                float prev = float.MinValue;
                foreach (var s in list)
                {
                    Assert.GreaterOrEqual(s.TriggerHour, s.Def.MinHour);
                    Assert.LessOrEqual(s.TriggerHour, s.Def.MaxHour);
                    Assert.GreaterOrEqual(s.TriggerHour, prev);
                    prev = s.TriggerHour;
                }
            }
        }

        [Test]
        public void SameSeed_SameSchedule()
        {
            var a = EventScheduleLogic.ScheduleForDay(EventCatalog.All, new Random(42));
            var b = EventScheduleLogic.ScheduleForDay(EventCatalog.All, new Random(42));
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Def.Id, b[i].Def.Id);
                Assert.AreEqual(a[i].TriggerHour, b[i].TriggerHour, 0.0001f);
            }
        }

        [Test]
        public void Catalog_HasEvents_EachWithTwoOptions()
        {
            Assert.GreaterOrEqual(EventCatalog.All.Count, 6);
            foreach (var e in EventCatalog.All) Assert.AreEqual(2, e.Options.Length, e.Id);
        }
    }
}
