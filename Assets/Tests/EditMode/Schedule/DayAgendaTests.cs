using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Schedule
{
    public class DayAgendaTests
    {
        #region Private Helpers

        private static readonly DateTime Today = new DateTime(2026, 12, 26);

        private static TodoEntry Todo(string text, DateTime? due = null, DateTime? doneAt = null)
        {
            TodoEntry entry = new TodoEntry { Text = text, Due = due };
            if (doneAt.HasValue)
            {
                entry.IsDone = true;
                entry.DoneTicks = doneAt.Value.Ticks;
            }

            return entry;
        }

        #endregion

        #region Tests

        [Test]
        public void Today_IncludesOverdueAndUndated_ExcludesFuture()
        {
            List<TodoEntry> todos = new List<TodoEntry>
            {
                Todo("기한 없음"),
                Todo("지난 것", Today.AddDays(-2)),
                Todo("오늘", Today),
                Todo("내일", Today.AddDays(1))
            };
            DayAgenda agenda = new DayAgenda();

            agenda.Build(null, todos, Today, Today);

            Assert.IsTrue(agenda.IsToday);
            Assert.AreEqual(3, agenda.Todos.Count);
            Assert.AreEqual("기한 없음", agenda.Todos[0].Text);
        }

        [Test]
        public void OtherDay_IncludesOnlyDueThatDay()
        {
            List<TodoEntry> todos = new List<TodoEntry> { Todo("기한 없음"), Todo("내일", Today.AddDays(1)), Todo("모레", Today.AddDays(2)) };
            DayAgenda agenda = new DayAgenda();

            agenda.Build(null, todos, Today.AddDays(1), Today);

            Assert.IsFalse(agenda.IsToday);
            Assert.AreEqual(1, agenda.Todos.Count);
            Assert.AreEqual("내일", agenda.Todos[0].Text);
        }

        [Test]
        public void Done_IsThatDaySortedByDoneTime()
        {
            List<TodoEntry> todos = new List<TodoEntry>
            {
                Todo("늦게", null, Today.AddHours(15)),
                Todo("어제", null, Today.AddDays(-1).AddHours(9)),
                Todo("일찍", null, Today.AddHours(9))
            };
            DayAgenda agenda = new DayAgenda();

            agenda.Build(null, todos, Today, Today);

            Assert.AreEqual(0, agenda.Todos.Count);
            Assert.AreEqual(2, agenda.Done.Count);
            Assert.AreEqual("일찍", agenda.Done[0].Text);
            Assert.AreEqual("늦게", agenda.Done[1].Text);
        }

        [Test]
        public void MaxTodos_LimitsTodayAndCountsHidden()
        {
            List<TodoEntry> todos = new List<TodoEntry> { Todo("1"), Todo("2"), Todo("3") };
            DayAgenda agenda = new DayAgenda();

            agenda.Build(null, todos, Today, Today, 2);

            Assert.AreEqual(2, agenda.Todos.Count);
            Assert.AreEqual(1, agenda.HiddenTodoCount);
        }

        [Test]
        public void Schedules_AreThatDaysOccurrences()
        {
            List<ScheduleEntry> schedules = new List<ScheduleEntry>
            {
                new ScheduleEntry { Title = "오늘 회의", StartAt = Today.AddHours(10), EndAt = Today.AddHours(11) },
                new ScheduleEntry { Title = "내일", StartAt = Today.AddDays(1).AddHours(10), EndAt = Today.AddDays(1).AddHours(11) }
            };
            DayAgenda agenda = new DayAgenda();

            agenda.Build(schedules, null, Today, Today);

            Assert.AreEqual(1, agenda.Schedules.Count);
            Assert.AreEqual("오늘 회의", agenda.Schedules[0].Entry.Title);
        }

        [Test]
        public void Schedules_AllDayFirstThenByStart()
        {
            List<ScheduleEntry> schedules = new List<ScheduleEntry>
            {
                new ScheduleEntry { Title = "오후", StartAt = Today.AddHours(15), EndAt = Today.AddHours(16) },
                new ScheduleEntry { Title = "오전", StartAt = Today.AddHours(10), EndAt = Today.AddHours(11) },
                new ScheduleEntry { Title = "종일", StartAt = Today, EndAt = Today, IsAllDay = true }
            };
            DayAgenda agenda = new DayAgenda();

            agenda.Build(schedules, null, Today, Today);

            Assert.AreEqual(3, agenda.Schedules.Count);
            Assert.AreEqual("종일", agenda.Schedules[0].Entry.Title);
            Assert.AreEqual("오전", agenda.Schedules[1].Entry.Title);
            Assert.AreEqual("오후", agenda.Schedules[2].Entry.Title);
        }

        [Test]
        public void MultiDay_ComesFirstWithFittingLabel()
        {
            List<ScheduleEntry> schedules = new List<ScheduleEntry>
            {
                new ScheduleEntry { Title = "오전", StartAt = Today.AddHours(10), EndAt = Today.AddHours(11) },
                new ScheduleEntry { Title = "어제부터", StartAt = Today.AddDays(-1).AddHours(13), EndAt = Today.AddHours(12) },
                new ScheduleEntry { Title = "내일까지", StartAt = Today.AddHours(20), EndAt = Today.AddDays(1).AddHours(2) },
                new ScheduleEntry { Title = "여행", StartAt = Today.AddDays(-1), EndAt = Today.AddDays(2) }
            };
            DayAgenda agenda = new DayAgenda();

            agenda.Build(schedules, null, Today, Today);

            Assert.AreEqual(4, agenda.Schedules.Count);
            Assert.AreEqual("여행", agenda.Schedules[0].Entry.Title);
            Assert.AreEqual("어제부터", agenda.Schedules[1].Entry.Title);
            Assert.AreEqual("오전", agenda.Schedules[2].Entry.Title);
            Assert.AreEqual(DayTimeLabel.AllDay, agenda.TimeLabelOf(agenda.Schedules[0]));
            Assert.AreEqual(DayTimeLabel.Until, agenda.TimeLabelOf(agenda.Schedules[1]));
            Assert.AreEqual(DayTimeLabel.Start, agenda.TimeLabelOf(agenda.Schedules[2]));
            Assert.AreEqual(DayTimeLabel.From, agenda.TimeLabelOf(agenda.Schedules[3]));
        }

        #endregion
    }
}
