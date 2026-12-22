using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 반복 일정을 날짜마다의 발생으로 펼칩니다. 반복이 없는 일정은 일정 자체가 발생 하나입니다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>매일·매주: 첫 발생에서 1일·7일씩.</item>
    /// <item>평일: 첫 발생 날부터 월~금마다(첫 발생이 주말이면 그날은 빠짐).</item>
    /// <item>매월·매년: 같은 날. 그 날이 없는 달·해(31일, 2월 29일)는 건너뛴다(구글 캘린더 RRULE 과 같음).</item>
    /// <item>음력 일정(IsLunar)의 매월·매년: 음력으로 같은 날(LunarCalendar). 작은달의 30일은 그 달 마지막 날, 음력 범위(2050년쯤) 밖은 없음.</item>
    /// <item>RepeatUntil 이 있으면 그 날까지 시작하는 발생만.</item>
    /// </list>
    /// 발생의 길이는 첫 발생(EndAt - StartAt)과 같습니다.
    /// </remarks>
    public static class ScheduleRecurrence
    {
        #region Constants

        //== 한 일정이 한 구간에서 낼 수 있는 발생 수 상한. 잘못된 데이터로 끝없이 돌지 않게 한다
        private const int MaxOccurrencesPerCall = 1000;

        #endregion

        #region Public API

        /// <summary>[from, to) 와 겹치는 발생을 results 에 더하고 더한 수를 돌려줍니다.</summary>
        public static int Expand(ScheduleEntry entry, DateTime from, DateTime to, List<ScheduleOccurrence> results)
        {
            if (entry == null || to <= from)
            {
                return 0;
            }

            TimeSpan duration = GetDuration(entry);
            if (entry.IsRepeating == false)
            {
                if (Overlaps(entry.StartAt, duration, from, to) == false)
                {
                    return 0;
                }

                results.Add(new ScheduleOccurrence(entry, entry.StartAt, entry.StartAt + duration));
                return 1;
            }

            int count = 0;
            DateTime searchFrom = from - duration;
            while (count < MaxOccurrencesPerCall && TryGetNextStart(entry, searchFrom, out DateTime start) && start < to)
            {
                if (Overlaps(start, duration, from, to))
                {
                    results.Add(new ScheduleOccurrence(entry, start, start + duration));
                    count++;
                }

                searchFrom = start.AddTicks(1);
            }

            return count;
        }

        /// <summary>여러 일정의 발생을 모아 시작 시각 순(같으면 Id 순)으로 results 에 채웁니다. results 는 먼저 비웁니다.</summary>
        public static void Collect(IReadOnlyList<ScheduleEntry> entries, DateTime from, DateTime to, List<ScheduleOccurrence> results)
        {
            results.Clear();
            if (entries == null)
            {
                return;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                Expand(entries[i], from, to, results);
            }

            results.Sort(Compare);
        }

        /// <summary>min 이후(같은 시각 포함)에 시작하는 첫 발생의 시작 시각. 없으면 false.</summary>
        public static bool TryGetNextStart(ScheduleEntry entry, DateTime min, out DateTime start)
        {
            start = default;
            if (entry == null)
            {
                return false;
            }

            DateTime first = entry.StartAt;
            if (entry.IsRepeating == false)
            {
                start = first;
                return first >= min;
            }

            if (min < first)
            {
                min = first;
            }

            bool found;
            switch (entry.Repeat)
            {
                case ScheduleRepeat.Daily:
                    found = NextByDays(first, min, 1, out start);
                    break;
                case ScheduleRepeat.Weekly:
                    found = NextByDays(first, min, 7, out start);
                    break;
                case ScheduleRepeat.Weekdays:
                    found = NextWeekday(first, min, out start);
                    break;
                case ScheduleRepeat.Monthly:
                    found = entry.IsLunar ? LunarCalendar.TryGetNextStart(first, true, min, out start) : NextByMonths(first, min, 1, out start);
                    break;
                case ScheduleRepeat.Yearly:
                    found = entry.IsLunar ? LunarCalendar.TryGetNextStart(first, false, min, out start) : NextByMonths(first, min, 12, out start);
                    break;
                default:
                    found = false;
                    break;
            }

            if (found == false)
            {
                return false;
            }

            DateTime? until = entry.RepeatUntil;
            return until.HasValue == false || start.Date <= until.Value.Date;
        }

        /// <summary>
        /// 첫 발생부터 시작 시각을 차례로 최대 count 개(RepeatUntil 까지). 규칙(RRULE)으로 적을 수 없는 음력 반복을 구글·.ics 에 날짜 목록(RDATE)으로 넘길 때 쓴다.
        /// </summary>
        public static List<DateTime> ListStarts(ScheduleEntry entry, int count)
        {
            List<DateTime> starts = new List<DateTime>();
            if (entry == null || count <= 0)
            {
                return starts;
            }

            DateTime min = entry.StartAt;
            while (starts.Count < count && TryGetNextStart(entry, min, out DateTime start))
            {
                starts.Add(start);
                if (entry.IsRepeating == false)
                {
                    break;
                }

                min = start.AddTicks(1);
            }

            return starts;
        }

        #endregion

        #region Private Helpers

        private static TimeSpan GetDuration(ScheduleEntry entry)
        {
            TimeSpan duration = entry.EndAt - entry.StartAt;
            return duration > TimeSpan.Zero ? duration : TimeSpan.Zero;
        }

        //== 길이가 0 이면 시작 시점 하나로 본다(ScheduleBook 과 같은 규칙)
        private static bool Overlaps(DateTime start, TimeSpan duration, DateTime from, DateTime to)
        {
            if (duration == TimeSpan.Zero)
            {
                return start >= from && start < to;
            }

            return start < to && start + duration > from;
        }

        private static bool NextByDays(DateTime first, DateTime min, int stepDays, out DateTime start)
        {
            long stepTicks = TimeSpan.TicksPerDay * stepDays;
            long steps = (min - first).Ticks / stepTicks;
            start = first.AddTicks(steps * stepTicks);
            while (start < min)
            {
                start = start.AddTicks(stepTicks);
            }

            return true;
        }

        private static bool NextWeekday(DateTime first, DateTime min, out DateTime start)
        {
            start = min.Date + first.TimeOfDay;
            if (start < min)
            {
                start = start.AddDays(1);
            }

            for (int i = 0; i < 7; i++)
            {
                if (start.DayOfWeek != DayOfWeek.Saturday && start.DayOfWeek != DayOfWeek.Sunday)
                {
                    return true;
                }

                start = start.AddDays(1);
            }

            return false;
        }

        //== 첫 발생에서 stepMonths 개월씩. 그 날이 없는 달은 건너뛴다
        private static bool NextByMonths(DateTime first, DateTime min, int stepMonths, out DateTime start)
        {
            int monthsBetween = (min.Year - first.Year) * 12 + (min.Month - first.Month);
            int step = Math.Max(0, monthsBetween / stepMonths - 1);

            //== 날이 없는 달이 이어져도(2월 29일 → 최대 8년) 넉넉히 찾는다
            for (int i = 0; i < 120; i++, step++)
            {
                DateTime month = new DateTime(first.Year, first.Month, 1).AddMonths(step * stepMonths);
                if (first.Day > DateTime.DaysInMonth(month.Year, month.Month))
                {
                    continue;
                }

                start = new DateTime(month.Year, month.Month, first.Day) + first.TimeOfDay;
                if (start >= min)
                {
                    return true;
                }
            }

            start = default;
            return false;
        }

        private static int Compare(ScheduleOccurrence a, ScheduleOccurrence b)
        {
            int byStart = a.StartAt.CompareTo(b.StartAt);
            return byStart != 0 ? byStart : a.Entry.Id.CompareTo(b.Entry.Id);
        }

        #endregion
    }
}
