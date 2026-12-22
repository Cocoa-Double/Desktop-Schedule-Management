using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Todo
{
    public class TodoAlarmsTests
    {
        private static TodoEntry Make(long id, string text, DateTime? date, TimeSpan? time, bool isDone = false)
        {
            TodoEntry entry = new TodoEntry { Id = id, Text = text, IsDone = isDone };
            entry.SetDue(date, time);
            return entry;
        }

        [Test]
        public void Collect_OnlyUndoneWithTime()
        {
            DateTime day = new DateTime(2026, 12, 24);
            List<TodoEntry> todos = new List<TodoEntry>
            {
                Make(1, "보고서", day, new TimeSpan(15, 0, 0)),
                Make(2, "날짜만", day, null),
                Make(3, "기한 없음", null, null),
                Make(4, "끝냄", day, new TimeSpan(9, 0, 0), true),
            };

            List<ScheduleEntry> alarms = new List<ScheduleEntry>();
            Assert.AreEqual(1, TodoAlarms.Collect(todos, alarms));
            ScheduleEntry alarm = alarms[0];
            Assert.AreEqual(-1, alarm.Id);
            Assert.AreEqual("보고서", alarm.Title);
            Assert.AreEqual(day.AddHours(15), alarm.StartAt);
            Assert.AreEqual(day.AddHours(15), alarm.AlarmAt);
            Assert.IsTrue(TodoAlarms.IsTodoAlarm(alarm));
            Assert.AreEqual(1, TodoAlarms.GetTodoId(alarm));
        }

        [Test]
        public void Collect_MultiLineText_OneLineTitle()
        {
            List<ScheduleEntry> alarms = new List<ScheduleEntry>();
            TodoAlarms.Collect(new List<TodoEntry> { Make(7, "첫 줄\n둘째 줄", new DateTime(2027, 1, 2), new TimeSpan(8, 30, 0)) }, alarms);
            Assert.AreEqual("첫 줄 · 둘째 줄", alarms[0].Title);
        }

        [Test]
        public void Planner_RingsTodoAtDueTime_WithoutClashingScheduleId()
        {
            ManualClock clock = new ManualClock(new DateTime(2026, 12, 24, 14, 59, 0));
            AlarmPlanner planner = new AlarmPlanner(clock);

            ScheduleEntry schedule = new ScheduleEntry { Id = 1, Title = "회의", StartAt = new DateTime(2026, 12, 24, 15, 10, 0), EndAt = new DateTime(2026, 12, 24, 16, 0, 0), AlarmMinutesBefore = 10 };
            List<ScheduleEntry> entries = new List<ScheduleEntry> { schedule };
            TodoAlarms.Collect(new List<TodoEntry> { Make(1, "보고서", new DateTime(2026, 12, 24), new TimeSpan(15, 0, 0)) }, entries);

            Assert.AreEqual(2, planner.Rebuild(entries));
            clock.Now = new DateTime(2026, 12, 24, 15, 0, 0);
            List<ScheduleEntry> due = new List<ScheduleEntry>();
            Assert.AreEqual(2, planner.CollectDue(due));
            Assert.IsTrue(TodoAlarms.IsTodoAlarm(due[0]) || TodoAlarms.IsTodoAlarm(due[1]));
        }

        private sealed class ManualClock : IClock
        {
            public ManualClock(DateTime now)
            {
                Now = now;
            }

            public DateTime Now { get; set; }
        }
    }
}
