using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Schedule;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Schedule
{
    public class MonthEventLayoutTests
    {
        //== 2026-11-29(일) 부터 6주. 12/1 은 화요일(칸 2)
        private static readonly DateTime GridStart = new DateTime(2026, 11, 29);

        private readonly List<MonthBar> _bars = new List<MonthBar>();
        private readonly int[] _more = new int[CalendarGrid.Days];

        private static MonthItem Day(int month, int day, int hour = 9, int order = 0)
        {
            DateTime date = new DateTime(2026, month, day);
            return new MonthItem(date, date, false, TimeSpan.FromHours(hour), order);
        }

        private static MonthItem Span(int fromDay, int toDay)
        {
            return new MonthItem(new DateTime(2026, 12, fromDay), new DateTime(2026, 12, toDay), true, TimeSpan.Zero, 0);
        }

        [Test]
        public void SingleDay_OneBar()
        {
            MonthEventLayout.Layout(new[] { Day(12, 5) }, GridStart, 5, 3, _bars, _more);
            Assert.AreEqual(1, _bars.Count);
            Assert.AreEqual(0, _bars[0].Week);
            Assert.AreEqual(6, _bars[0].Column);
            Assert.AreEqual(1, _bars[0].Span);
            Assert.AreEqual(0, _bars[0].Lane);
        }

        [Test]
        public void MultiDay_AcrossWeeks_SplitIntoTwoBars()
        {
            //== 12/24(목) ~ 12/28(월): 넷째 주 목~토, 다섯째 주 일~월
            MonthEventLayout.Layout(new[] { Span(24, 28) }, GridStart, 5, 3, _bars, _more);
            Assert.AreEqual(2, _bars.Count);
            Assert.AreEqual(3, _bars[0].Week);
            Assert.AreEqual(4, _bars[0].Column);
            Assert.AreEqual(3, _bars[0].Span);
            Assert.IsFalse(_bars[0].IsCutBefore);
            Assert.IsTrue(_bars[0].IsCutAfter);
            Assert.AreEqual(4, _bars[1].Week);
            Assert.AreEqual(0, _bars[1].Column);
            Assert.AreEqual(2, _bars[1].Span);
            Assert.IsTrue(_bars[1].IsCutBefore);
        }

        [Test]
        public void MultiDay_TakesTopLane_TimedBelow()
        {
            //== 같은 날 시작: 여러 날 → 종일 → 시각 순
            MonthItem[] items = { Day(12, 24, 15), Span(24, 25), new MonthItem(new DateTime(2026, 12, 24), new DateTime(2026, 12, 24), true, TimeSpan.Zero, 0) };
            MonthEventLayout.Layout(items, GridStart, 5, 4, _bars, _more);
            Assert.AreEqual(0, LaneOf(1));
            Assert.AreEqual(1, LaneOf(2));
            Assert.AreEqual(2, LaneOf(0));
        }

        [Test]
        public void Overflow_LastLaneBecomesMore()
        {
            MonthItem[] items = { Day(12, 3, 9), Day(12, 3, 10), Day(12, 3, 11), Day(12, 3, 12) };
            MonthEventLayout.Layout(items, GridStart, 5, 3, _bars, _more);

            //== 2줄 보이고 3째 줄은 '+2'
            Assert.AreEqual(2, _bars.Count);
            Assert.AreEqual(2, _more[4]);
        }

        [Test]
        public void Overflow_LastLaneSpan_SplitAroundMoreDay()
        {
            //== 12/1~12/3 막대가 셋째 줄(마지막 보이는 줄)에 놓이고 12/2 만 넘침
            MonthItem[] items = { Day(12, 1, 8), Day(12, 2, 8), Day(12, 2, 9), Day(12, 3, 8), Span(1, 3), Day(12, 2, 10) };
            MonthEventLayout.Layout(items, GridStart, 5, 3, _bars, _more);
            int spanBars = 0;
            for (int i = 0; i < _bars.Count; i++)
            {
                if (_bars[i].Item == 4)
                {
                    spanBars++;
                    Assert.AreNotEqual(3, _bars[i].Column);
                }
            }

            Assert.AreEqual(0, LaneOf(4));
            Assert.AreEqual(1, spanBars);
            Assert.AreEqual(2, _more[3]);
        }

        [Test]
        public void Occurrence_EndingAtMidnight_IsOneDay()
        {
            ScheduleEntry entry = new ScheduleEntry { IsAllDay = true };
            ScheduleOccurrence occurrence = new ScheduleOccurrence(entry, new DateTime(2026, 12, 25), new DateTime(2026, 12, 26));
            MonthItem item = MonthItem.FromOccurrence(occurrence, 0);
            Assert.AreEqual(new DateTime(2026, 12, 25), item.LastDay);
            Assert.IsFalse(item.IsMultiDay);
        }

        private int LaneOf(int item)
        {
            for (int i = 0; i < _bars.Count; i++)
            {
                if (_bars[i].Item == item)
                {
                    return _bars[i].Lane;
                }
            }

            return -1;
        }
    }
}
