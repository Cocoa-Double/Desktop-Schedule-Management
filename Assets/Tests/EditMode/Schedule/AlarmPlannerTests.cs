using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Tests.Common;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Schedule
{
    public class AlarmPlannerTests
    {
        #region Constants

        private static readonly DateTime BaseTime = new DateTime(2026, 11, 30, 9, 0, 0);

        #endregion

        #region Private Helpers

        //== 시작 시각 = BaseTime + startMinute, 알람 = 시작 alarmBefore분 전
        private static ScheduleEntry Create(long id, int startMinute, int alarmBefore = 0)
        {
            ScheduleEntry entry = new ScheduleEntry();
            entry.Id = id;
            entry.Title = "schedule" + id;
            entry.StartAt = BaseTime.AddMinutes(startMinute);
            entry.EndAt = entry.StartAt.AddHours(1);
            entry.AlarmMinutesBefore = alarmBefore;
            return entry;
        }

        #endregion

        #region Rebuild

        [Test]
        public void Rebuild_IgnoresEntriesWithoutAlarm()
        {
            FakeClock clock = new FakeClock(BaseTime);
            AlarmPlanner planner = new AlarmPlanner(clock);
            ScheduleEntry noAlarm = Create(1, 30, -1);

            Assert.AreEqual(1, planner.Rebuild(new[] { noAlarm, Create(2, 30) }));
        }

        [Test]
        public void TryGetNextAlarmAt_ReturnsEarliest()
        {
            FakeClock clock = new FakeClock(BaseTime);
            AlarmPlanner planner = new AlarmPlanner(clock);

            //== 1: 60분 시작 - 10분 = 50분, 2: 40분 시작 - 0분 = 40분
            planner.Rebuild(new[] { Create(1, 60, 10), Create(2, 40) });

            Assert.IsTrue(planner.TryGetNextAlarmAt(out DateTime alarmAt));
            Assert.AreEqual(BaseTime.AddMinutes(40), alarmAt);
        }

        [Test]
        public void TryGetDelayToNext_EmptyReturnsFalse_PastClampedToZero()
        {
            FakeClock clock = new FakeClock(BaseTime);
            AlarmPlanner planner = new AlarmPlanner(clock);

            Assert.IsFalse(planner.TryGetDelayToNext(out _));

            planner.Rebuild(new[] { Create(1, 30) });
            Assert.IsTrue(planner.TryGetDelayToNext(out TimeSpan delay));
            Assert.AreEqual(TimeSpan.FromMinutes(30), delay);

            clock.Advance(TimeSpan.FromMinutes(31));
            Assert.IsTrue(planner.TryGetDelayToNext(out delay));
            Assert.AreEqual(TimeSpan.Zero, delay);
        }

        #endregion

        #region CollectDue

        [Test]
        public void CollectDue_OnlyDueAlarms_InTimeOrder()
        {
            FakeClock clock = new FakeClock(BaseTime);
            AlarmPlanner planner = new AlarmPlanner(clock);
            planner.Rebuild(new[] { Create(1, 20), Create(2, 10), Create(3, 60) });

            clock.Advance(TimeSpan.FromMinutes(30));
            List<ScheduleEntry> results = new List<ScheduleEntry>();

            Assert.AreEqual(2, planner.CollectDue(results));
            Assert.AreEqual(2, results[0].Id);
            Assert.AreEqual(1, results[1].Id);
            Assert.AreEqual(1, planner.PendingCount);
        }

        [Test]
        public void CollectDue_ExactTime_Triggers()
        {
            FakeClock clock = new FakeClock(BaseTime);
            AlarmPlanner planner = new AlarmPlanner(clock);
            planner.Rebuild(new[] { Create(1, 10) });

            clock.Advance(TimeSpan.FromMinutes(10));

            Assert.AreEqual(1, planner.CollectDue(null));
        }

        [Test]
        public void CollectDue_RaisesAlarmTriggered()
        {
            FakeClock clock = new FakeClock(BaseTime);
            AlarmPlanner planner = new AlarmPlanner(clock);
            List<long> triggeredIds = new List<long>();
            planner.AlarmTriggered += entry => triggeredIds.Add(entry.Id);
            planner.Rebuild(new[] { Create(1, 5) });

            clock.Advance(TimeSpan.FromMinutes(5));
            planner.CollectDue(null);

            CollectionAssert.AreEqual(new long[] { 1 }, triggeredIds);
        }

        #endregion

        #region Handled

        [Test]
        public void Rebuild_AfterTriggered_DoesNotTriggerAgain()
        {
            FakeClock clock = new FakeClock(BaseTime);
            AlarmPlanner planner = new AlarmPlanner(clock);
            ScheduleEntry entry = Create(1, 5);
            planner.Rebuild(new[] { entry });

            clock.Advance(TimeSpan.FromMinutes(5));
            planner.CollectDue(null);

            Assert.AreEqual(0, planner.Rebuild(new[] { entry }));
        }

        [Test]
        public void Rebuild_TimeChangedAfterTriggered_TriggersAgain()
        {
            FakeClock clock = new FakeClock(BaseTime);
            AlarmPlanner planner = new AlarmPlanner(clock);
            ScheduleEntry entry = Create(1, 5);
            planner.Rebuild(new[] { entry });

            clock.Advance(TimeSpan.FromMinutes(5));
            planner.CollectDue(null);

            entry.StartAt = entry.StartAt.AddMinutes(30);

            Assert.AreEqual(1, planner.Rebuild(new[] { entry }));
        }

        [Test]
        public void Rebuild_RemovedThenReAdded_TriggersAgain()
        {
            FakeClock clock = new FakeClock(BaseTime);
            AlarmPlanner planner = new AlarmPlanner(clock);
            ScheduleEntry entry = Create(1, 5);
            planner.Rebuild(new[] { entry });

            clock.Advance(TimeSpan.FromMinutes(5));
            planner.CollectDue(null);

            //== 삭제되면 기록도 정리되므로, 같은 Id로 다시 들어오면 유예 시간 안이라 다시 대기
            planner.Rebuild(Array.Empty<ScheduleEntry>());

            Assert.AreEqual(1, planner.Rebuild(new[] { entry }));
        }

        #endregion

        #region Missed

        [Test]
        public void Rebuild_MissedWithinGrace_TriggersImmediately()
        {
            FakeClock clock = new FakeClock(BaseTime.AddMinutes(15));
            AlarmPlanner planner = new AlarmPlanner(clock, TimeSpan.FromMinutes(10));

            //== 알람 시각 10분 → 현재 15분, 5분 지남
            planner.Rebuild(new[] { Create(1, 10) });

            Assert.AreEqual(1, planner.CollectDue(null));
        }

        [Test]
        public void Rebuild_MissedBeyondGrace_Skipped()
        {
            FakeClock clock = new FakeClock(BaseTime.AddMinutes(30));
            AlarmPlanner planner = new AlarmPlanner(clock, TimeSpan.FromMinutes(10));

            //== 알람 시각 10분 → 현재 30분, 20분 지남
            Assert.AreEqual(0, planner.Rebuild(new[] { Create(1, 10) }));
            Assert.AreEqual(0, planner.CollectDue(null));
        }

        [Test]
        public void Constructor_NegativeGrace_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new AlarmPlanner(new FakeClock(BaseTime), TimeSpan.FromMinutes(-1)));
        }

        #endregion
    }
}
