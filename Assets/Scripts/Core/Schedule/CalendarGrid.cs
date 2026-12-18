using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 달력 한 달 칸 계산. 칸 배열은 6주(42칸)로 잡고, 실제로 보일 주 수는 GetWeekCount 로 구한다.
    /// </summary>
    public static class CalendarGrid
    {
        #region Constants

        public const int Weeks = 6;
        public const int Days = Weeks * 7;

        #endregion

        #region Public API

        /// <summary>그 달 1일이 들어 있는 주의 첫날(주 시작 요일 기준).</summary>
        public static DateTime GetGridStart(DateTime month, DayOfWeek firstDayOfWeek)
        {
            DateTime first = new DateTime(month.Year, month.Month, 1);
            int offset = ((int)first.DayOfWeek - (int)firstDayOfWeek + 7) % 7;
            return first.AddDays(-offset);
        }

        /// <summary>그 달을 담는 데 필요한 주 수(4~6). 다음 달 날짜만 있는 주는 넣지 않는다.</summary>
        public static int GetWeekCount(DateTime month, DayOfWeek firstDayOfWeek)
        {
            DateTime start = GetGridStart(month, firstDayOfWeek);
            DateTime first = new DateTime(month.Year, month.Month, 1);
            int lastIndex = (int)(first.AddDays(DateTime.DaysInMonth(month.Year, month.Month) - 1) - start).TotalDays;
            return lastIndex / 7 + 1;
        }

        /// <summary>
        /// 칸마다 걸친 일정 수. 여러 날에 걸친 일정은 걸친 날마다 센다(끝 시각이 0시 정각이면 그날은 빼고).
        /// </summary>
        /// <param name="counts">길이 days 이상. 앞에서부터 덮어쓴다.</param>
        public static void CountByDay(IReadOnlyList<ScheduleOccurrence> occurrences, DateTime gridStart, int days, int[] counts)
        {
            if (counts == null || counts.Length < days)
            {
                throw new ArgumentException("counts 가 칸 수보다 짧다.", nameof(counts));
            }

            Array.Clear(counts, 0, days);
            DateTime gridEnd = gridStart.AddDays(days);
            for (int i = 0; i < occurrences.Count; i++)
            {
                DateTime first = occurrences[i].StartAt.Date;
                DateTime end = occurrences[i].EndAt;
                DateTime last = end > occurrences[i].StartAt ? end.AddTicks(-1).Date : first;
                if (first < gridStart)
                {
                    first = gridStart;
                }

                for (DateTime day = first; day <= last && day < gridEnd; day = day.AddDays(1))
                {
                    counts[(int)(day - gridStart).TotalDays]++;
                }
            }
        }

        #endregion
    }
}
