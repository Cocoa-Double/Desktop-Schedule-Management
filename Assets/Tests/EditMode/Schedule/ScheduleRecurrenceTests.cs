using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Schedule;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Schedule
{
    public class ScheduleRecurrenceTests
    {
        #region Private Helpers

        private static ScheduleEntry Create(DateTime start, ScheduleRepeat repeat, int hours = 1)
        {
            ScheduleEntry entry = new ScheduleEntry();
            entry.Id = 1;
            entry.StartAt = start;
            entry.EndAt = start.AddHours(hours);
            entry.Repeat = repeat;
            return entry;
        }

        private static List<DateTime> Starts(ScheduleEntry entry, DateTime from, DateTime to)
        {
            List<ScheduleOccurrence> results = new List<ScheduleOccurrence>();
            ScheduleRecurrence.Expand(entry, from, to, results);
            return results.ConvertAll(occurrence => occurrence.StartAt);
        }

        #endregion

        #region Expand

        [Test]
        public void NoRepeat_OnlyWhenOverlapping()
        {
            ScheduleEntry entry = Create(new DateTime(2026, 12, 18, 9, 0, 0), ScheduleRepeat.None);
            Assert.AreEqual(1, Starts(entry, new DateTime(2026, 12, 18), new DateTime(2026, 12, 19)).Count);
            Assert.AreEqual(0, Starts(entry, new DateTime(2026, 12, 19), new DateTime(2026, 12, 20)).Count);
        }

        [Test]
        public void Daily_EveryDayFromFirst()
        {
            ScheduleEntry entry = Create(new DateTime(2026, 12, 18, 9, 0, 0), ScheduleRepeat.Daily);
            List<DateTime> starts = Starts(entry, new DateTime(2026, 12, 17), new DateTime(2026, 12, 21));
            CollectionAssert.AreEqual(new[]
            {
                new DateTime(2026, 12, 18, 9, 0, 0), new DateTime(2026, 12, 19, 9, 0, 0), new DateTime(2026, 12, 20, 9, 0, 0)
            }, starts);
        }

        [Test]
        public void Weekdays_SkipsWeekend()
        {
            //== 2026-12-18 금요일
            ScheduleEntry entry = Create(new DateTime(2026, 12, 18, 9, 0, 0), ScheduleRepeat.Weekdays);
            List<DateTime> starts = Starts(entry, new DateTime(2026, 12, 18), new DateTime(2026, 12, 23));
            CollectionAssert.AreEqual(new[]
            {
                new DateTime(2026, 12, 18, 9, 0, 0), new DateTime(2026, 12, 21, 9, 0, 0), new DateTime(2026, 12, 22, 9, 0, 0)
            }, starts);
        }

        [Test]
        public void Weekly_SameWeekday()
        {
            ScheduleEntry entry = Create(new DateTime(2026, 12, 18, 9, 0, 0), ScheduleRepeat.Weekly);
            CollectionAssert.AreEqual(new[] { new DateTime(2027, 1, 1, 9, 0, 0) }, Starts(entry, new DateTime(2026, 12, 30), new DateTime(2027, 1, 5)));
        }

        [Test]
        public void Monthly_SkipsMonthsWithoutDay()
        {
            ScheduleEntry entry = Create(new DateTime(2027, 1, 31, 9, 0, 0), ScheduleRepeat.Monthly);
            CollectionAssert.AreEqual(new[] { new DateTime(2027, 1, 31, 9, 0, 0), new DateTime(2027, 3, 31, 9, 0, 0) }, Starts(entry, new DateTime(2027, 1, 1), new DateTime(2027, 4, 1)));
        }

        [Test]
        public void Yearly_LeapDayOnlyInLeapYears()
        {
            ScheduleEntry entry = Create(new DateTime(2028, 2, 29, 0, 0, 0), ScheduleRepeat.Yearly);
            CollectionAssert.AreEqual(new[] { new DateTime(2028, 2, 29), new DateTime(2032, 2, 29) }, Starts(entry, new DateTime(2028, 1, 1), new DateTime(2033, 1, 1)));
        }

        [Test]
        public void Until_IncludesLastDay()
        {
            ScheduleEntry entry = Create(new DateTime(2026, 12, 18, 9, 0, 0), ScheduleRepeat.Daily);
            entry.RepeatUntil = new DateTime(2026, 12, 19);
            Assert.AreEqual(2, Starts(entry, new DateTime(2026, 12, 1), new DateTime(2027, 1, 1)).Count);
        }

        [Test]
        public void Expand_IncludesOccurrenceStartedBeforeRange()
        {
            //== 매일 23시부터 2시간 → 다음 날 0~1시와 겹친다
            ScheduleEntry entry = Create(new DateTime(2026, 12, 18, 23, 0, 0), ScheduleRepeat.Daily, 2);
            CollectionAssert.AreEqual(new[] { new DateTime(2026, 12, 18, 23, 0, 0), new DateTime(2026, 12, 19, 23, 0, 0) }, Starts(entry, new DateTime(2026, 12, 19), new DateTime(2026, 12, 20)));
        }

        [Test]
        public void Collect_SortsByStart()
        {
            ScheduleEntry daily = Create(new DateTime(2026, 12, 1, 15, 0, 0), ScheduleRepeat.Daily);
            ScheduleEntry once = Create(new DateTime(2026, 12, 18, 9, 0, 0), ScheduleRepeat.None);
            once.Id = 2;
            List<ScheduleOccurrence> results = new List<ScheduleOccurrence>();

            ScheduleRecurrence.Collect(new[] { daily, once }, new DateTime(2026, 12, 18), new DateTime(2026, 12, 19), results);

            Assert.AreEqual(2, results.Count);
            Assert.AreSame(once, results[0].Entry);
            Assert.AreEqual(new DateTime(2026, 12, 18, 15, 0, 0), results[1].StartAt);
        }

        #endregion
    }
}
