using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Schedule;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Schedule
{
    public class UpcomingScheduleTests
    {
        #region Private Helpers

        private static readonly DateTime Now = new DateTime(2026, 12, 18, 9, 0, 0);

        private static ScheduleEntry Create(long id, DateTime start, bool isAllDay = false, ScheduleRepeat repeat = ScheduleRepeat.None)
        {
            ScheduleEntry entry = new ScheduleEntry();
            entry.Id = id;
            entry.StartAt = start;
            entry.EndAt = start.AddHours(1);
            entry.IsAllDay = isAllDay;
            entry.Repeat = repeat;
            return entry;
        }

        private static bool Find(TimeSpan lead, out ScheduleOccurrence next, params ScheduleEntry[] entries)
        {
            return UpcomingSchedule.TryFindNext(entries, Now, lead, new List<ScheduleOccurrence>(), out next);
        }

        #endregion

        #region Tests

        [Test]
        public void FindsEarliestWithinLead()
        {
            Assert.IsTrue(Find(TimeSpan.FromMinutes(10), out ScheduleOccurrence next, Create(1, Now.AddMinutes(8)), Create(2, Now.AddMinutes(5)), Create(3, Now.AddMinutes(30))));
            Assert.AreEqual(2L, next.Entry.Id);
        }

        [Test]
        public void IgnoresAllDayStartedAndFar()
        {
            Assert.IsFalse(Find(TimeSpan.FromMinutes(10), out _, Create(1, Now.Date, true), Create(2, Now.AddMinutes(-1)), Create(3, Now.AddMinutes(11))));
        }

        [Test]
        public void RepeatingUsesOccurrence()
        {
            Assert.IsTrue(Find(TimeSpan.FromMinutes(10), out ScheduleOccurrence next, Create(1, Now.AddDays(-7).AddMinutes(5), repeat: ScheduleRepeat.Daily)));
            Assert.AreEqual(Now.AddMinutes(5), next.StartAt);
        }

        [Test]
        public void ZeroLeadIsOff()
        {
            Assert.IsFalse(Find(TimeSpan.Zero, out _, Create(1, Now.AddMinutes(1))));
        }

        #endregion
    }
}
