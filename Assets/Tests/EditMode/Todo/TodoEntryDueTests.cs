using System;
using DesktopSchedule.Core.Todo;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Todo
{
    public class TodoEntryDueTests
    {
        [Test]
        public void SetDue_WithTime_KeepsDateAndTime()
        {
            TodoEntry entry = new TodoEntry();
            entry.SetDue(new DateTime(2026, 12, 20, 23, 59, 0), new TimeSpan(14, 30, 0));

            Assert.AreEqual(new DateTime(2026, 12, 20), entry.Due);
            Assert.AreEqual(new TimeSpan(14, 30, 0), entry.DueTime);
            Assert.IsTrue(entry.HasDueTime);
        }

        [Test]
        public void SetDue_DateOnly_HasNoTime()
        {
            TodoEntry entry = new TodoEntry();
            entry.SetDue(new DateTime(2026, 12, 20, 9, 0, 0), null);

            Assert.AreEqual(new DateTime(2026, 12, 20), entry.Due);
            Assert.IsNull(entry.DueTime);
            Assert.AreEqual(new DateTime(2026, 12, 20).Ticks, entry.DueTicks);
        }

        [Test]
        public void SetDue_Null_ClearsAll()
        {
            TodoEntry entry = new TodoEntry();
            entry.SetDue(new DateTime(2026, 12, 20), new TimeSpan(9, 0, 0));
            entry.SetDue(null, new TimeSpan(9, 0, 0));

            Assert.IsNull(entry.Due);
            Assert.IsNull(entry.DueTime);
            Assert.IsFalse(entry.HasDueTime);
        }

        [Test]
        public void DueSetter_ClearsTime()
        {
            TodoEntry entry = new TodoEntry();
            entry.SetDue(new DateTime(2026, 12, 20), new TimeSpan(9, 0, 0));
            entry.Due = new DateTime(2026, 12, 21);

            Assert.IsNull(entry.DueTime);
        }

        [Test]
        public void IsOverdue_ByDate_EvenWithTime()
        {
            TodoEntry entry = new TodoEntry();
            entry.SetDue(new DateTime(2026, 12, 20), new TimeSpan(9, 0, 0));

            Assert.IsFalse(entry.IsOverdue(new DateTime(2026, 12, 20, 18, 0, 0)));
            Assert.IsTrue(entry.IsOverdue(new DateTime(2026, 12, 21)));
        }

        [Test]
        public void SortTicks_TimeOrdersWithinSameDay()
        {
            TodoEntry morning = new TodoEntry();
            morning.SetDue(new DateTime(2026, 12, 20), new TimeSpan(9, 0, 0));
            TodoEntry evening = new TodoEntry();
            evening.SetDue(new DateTime(2026, 12, 20), new TimeSpan(18, 0, 0));

            Assert.Less(morning.DueTicks, evening.DueTicks);
        }
    }
}
