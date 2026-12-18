using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Todo;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Todo
{
    public class TodoCalendarTests
    {
        private static readonly DateTime GridStart = new DateTime(2026, 11, 29);

        private static TodoEntry Todo(long id, DateTime? due, bool isDone = false)
        {
            TodoEntry entry = new TodoEntry { Id = id, Text = "t" + id, IsDone = isDone };
            entry.Due = due;
            return entry;
        }

        [Test]
        public void CountDue_OnlyUndoneWithDueInRange()
        {
            int[] counts = new int[42];
            TodoEntry[] todos =
            {
                Todo(1, new DateTime(2026, 12, 1)),
                Todo(2, new DateTime(2026, 12, 1)),
                Todo(3, new DateTime(2026, 12, 1), true),
                Todo(4, null),
                Todo(5, new DateTime(2026, 11, 1)),
                Todo(6, new DateTime(2027, 1, 9))
            };

            TodoCalendar.CountDue(todos, GridStart, 42, counts);

            Assert.AreEqual(2, counts[2]);
            Assert.AreEqual(1, counts[41]);
            int total = 0;
            foreach (int count in counts)
            {
                total += count;
            }

            Assert.AreEqual(3, total);
        }

        [Test]
        public void CollectDue_SameDayUndone()
        {
            List<TodoEntry> results = new List<TodoEntry>();
            TodoCalendar.CollectDue(new[] { Todo(1, new DateTime(2026, 12, 18)), Todo(2, new DateTime(2026, 12, 18), true), Todo(3, new DateTime(2026, 12, 19)) }, new DateTime(2026, 12, 18, 15, 0, 0), results);

            Assert.AreEqual(1, results.Count);
            Assert.AreEqual(1L, results[0].Id);
        }
    }
}
