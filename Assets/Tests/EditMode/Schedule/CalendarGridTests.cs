using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Schedule;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Schedule
{
    public class CalendarGridTests
    {
        #region Private Helpers

        private static ScheduleOccurrence Occurrence(DateTime start, DateTime end)
        {
            ScheduleEntry entry = new ScheduleEntry();
            entry.StartAt = start;
            entry.EndAt = end;
            return new ScheduleOccurrence(entry, start, end);
        }

        #endregion

        #region Tests

        [Test]
        public void GridStart_SundayFirst()
        {
            //== 2026-12-01 은 화요일
            Assert.AreEqual(new DateTime(2026, 11, 29), CalendarGrid.GetGridStart(new DateTime(2026, 12, 18), DayOfWeek.Sunday));
        }

        [Test]
        public void GridStart_MondayFirst()
        {
            Assert.AreEqual(new DateTime(2026, 11, 30), CalendarGrid.GetGridStart(new DateTime(2026, 12, 18), DayOfWeek.Monday));
        }

        [Test]
        public void GridStart_FirstIsWeekStart_NoOffset()
        {
            //== 2026-11-01 은 일요일
            Assert.AreEqual(new DateTime(2026, 11, 1), CalendarGrid.GetGridStart(new DateTime(2026, 11, 20), DayOfWeek.Sunday));
        }

        [Test]
        public void CountByDay_SpansDays_EndAtMidnightExcluded()
        {
            DateTime gridStart = new DateTime(2026, 11, 29);
            int[] counts = new int[CalendarGrid.Days];
            List<ScheduleOccurrence> occurrences = new List<ScheduleOccurrence>
            {
                Occurrence(new DateTime(2026, 12, 1, 9, 0, 0), new DateTime(2026, 12, 1, 10, 0, 0)),
                Occurrence(new DateTime(2026, 12, 1, 22, 0, 0), new DateTime(2026, 12, 3, 0, 0, 0)),
                Occurrence(new DateTime(2026, 11, 20), new DateTime(2026, 11, 30, 12, 0, 0))
            };

            CalendarGrid.CountByDay(occurrences, gridStart, CalendarGrid.Days, counts);

            Assert.AreEqual(1, counts[0]);
            Assert.AreEqual(1, counts[1]);
            Assert.AreEqual(2, counts[2]);
            Assert.AreEqual(1, counts[3]);
            Assert.AreEqual(0, counts[4]);
        }

        #endregion

        [Test]
        public void WeekCount_OnlyWeeksWithThisMonth()
        {
            //== 2026-12: 11/29(일) 시작, 12/31(목) 이 다섯째 주 → 5주. 1/3 부터의 주는 넣지 않는다
            Assert.AreEqual(5, CalendarGrid.GetWeekCount(new DateTime(2026, 12, 1), DayOfWeek.Sunday));

            //== 2026-08: 8/1 이 토요일, 8/31 이 월요일 → 6주
            Assert.AreEqual(6, CalendarGrid.GetWeekCount(new DateTime(2026, 8, 10), DayOfWeek.Sunday));

            //== 2026-02: 2/1 이 일요일, 28일 → 딱 4주
            Assert.AreEqual(4, CalendarGrid.GetWeekCount(new DateTime(2026, 2, 1), DayOfWeek.Sunday));
        }
    }
}
