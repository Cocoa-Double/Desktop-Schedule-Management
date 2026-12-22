using System;
using System.Globalization;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 음력 날짜(한국 음력). 양력 ↔ 음력 바꾸기와 음력 반복 일정의 다음 날짜 찾기.
    /// </summary>
    /// <remarks>
    /// <para>
    /// .NET 의 KoreanLunisolarCalendar 를 쓴다. 다루는 범위는 양력 918년 ~ 2051년 2월 10일이고, 벗어나면 바꾸지 못한다(false).
    /// KoreanLunisolarCalendar 는 윤달이 있는 해의 달을 1~13 번째 달로 센다. 이 클래스는 사람이 읽는 '몇 월(윤달인지)' 로 바꿔 다룬다.
    /// </para>
    /// <list type="bullet">
    /// <item>그 달에 없는 날(작은달의 30일)은 그 달 마지막 날로 맞춘다.</item>
    /// <item>윤달 날짜의 매년 반복은 그해에 같은 윤달이 있으면 윤달, 없으면 평달에 둔다(흔히 쓰는 방식).</item>
    /// <item>매월 반복은 윤달도 한 달로 센다.</item>
    /// </list>
    /// </remarks>
    public static class LunarCalendar
    {
        #region Constants

        //== 반복을 찾을 때 볼 음력 해·달 수 상한. 잘못된 데이터로 끝없이 돌지 않게 한다
        private const int MaxYearsToSearch = 200;

        #endregion

        #region Static

        private static readonly KoreanLunisolarCalendar Calendar = new KoreanLunisolarCalendar();

        #endregion

        #region Public API

        /// <summary>바꿀 수 있는 양력 날짜인지.</summary>
        public static bool IsSupported(DateTime solar)
        {
            return solar >= Calendar.MinSupportedDateTime && solar <= Calendar.MaxSupportedDateTime;
        }

        /// <summary>양력 날짜의 음력 날짜. 범위를 벗어나면 false.</summary>
        public static bool TryToLunar(DateTime solar, out LunarDate lunar)
        {
            lunar = default;
            if (IsSupported(solar) == false)
            {
                return false;
            }

            int year = Calendar.GetYear(solar);
            int index = Calendar.GetMonth(solar);
            int day = Calendar.GetDayOfMonth(solar);
            int leap = Calendar.GetLeapMonth(year);
            bool isLeap = leap > 0 && index == leap;
            int month = leap > 0 && index >= leap ? index - 1 : index;
            lunar = new LunarDate(year, month, day, isLeap);
            return true;
        }

        /// <summary>
        /// 음력 날짜의 양력 날짜(0시). 그해에 그 윤달이 없으면 평달로, 그 달에 없는 날이면 마지막 날로 맞춘다. 범위를 벗어나면 false.
        /// </summary>
        public static bool TryToSolar(int year, int month, int day, bool isLeapMonth, out DateTime solar)
        {
            solar = default;
            if (month < 1 || month > 12 || day < 1)
            {
                return false;
            }

            try
            {
                if (year < Calendar.MinSupportedDateTime.Year || year > Calendar.GetYear(Calendar.MaxSupportedDateTime))
                {
                    return false;
                }

                int index = ToMonthIndex(year, month, isLeapMonth);
                int days = Calendar.GetDaysInMonth(year, index);
                solar = Calendar.ToDateTime(year, index, Math.Min(day, days), 0, 0, 0, 0);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        /// <summary>
        /// 음력 반복(매월·매년)에서 first 다음, min 이후(같은 시각 포함)의 첫 발생 시작. 시각은 first 의 시각을 따른다. 없으면(범위 밖) false.
        /// </summary>
        public static bool TryGetNextStart(DateTime first, bool isMonthly, DateTime min, out DateTime start)
        {
            start = default;
            if (TryToLunar(first.Date, out LunarDate origin) == false)
            {
                return false;
            }

            if (min < first)
            {
                min = first;
            }

            //== min 이 범위를 벗어나면 더 찾을 곳이 없다. 범위 안이면 min 의 음력 해 바로 앞해부터 본다
            int fromYear = origin.Year;
            if (TryToLunar(min.Date, out LunarDate minLunar))
            {
                fromYear = Math.Max(origin.Year, minLunar.Year - 1);
            }
            else if (min > first)
            {
                return false;
            }

            return isMonthly
                ? NextMonthly(first, origin, fromYear, min, out start)
                : NextYearly(first, origin, fromYear, min, out start);
        }

        #endregion

        #region Private Helpers

        //== 사람이 읽는 달(윤달인지) → KoreanLunisolarCalendar 의 달 번호. 그 윤달이 없는 해면 평달
        private static int ToMonthIndex(int year, int month, bool isLeapMonth)
        {
            int leap = Calendar.GetLeapMonth(year);
            if (leap == 0)
            {
                return month;
            }

            //== leap 번째 달이 (leap - 1)월의 윤달이다
            if (isLeapMonth && leap == month + 1)
            {
                return leap;
            }

            return month < leap ? month : month + 1;
        }

        private static bool NextYearly(DateTime first, LunarDate origin, int fromYear, DateTime min, out DateTime start)
        {
            for (int year = fromYear; year < fromYear + MaxYearsToSearch; year++)
            {
                if (TryToSolar(year, origin.Month, origin.Day, origin.IsLeapMonth, out DateTime day) == false)
                {
                    //== 범위 끝을 넘었다
                    break;
                }

                start = day + first.TimeOfDay;
                if (start >= min && start >= first)
                {
                    return true;
                }
            }

            start = default;
            return false;
        }

        //== 음력 달을 하나씩(윤달 포함) 넘기며 같은 날(없으면 그 달 마지막 날)
        private static bool NextMonthly(DateTime first, LunarDate origin, int fromYear, DateTime min, out DateTime start)
        {
            int lastYear = Math.Min(fromYear + MaxYearsToSearch, Calendar.GetYear(Calendar.MaxSupportedDateTime));
            for (int year = fromYear; year <= lastYear; year++)
            {
                int months = Calendar.GetMonthsInYear(year);
                for (int index = 1; index <= months; index++)
                {
                    DateTime day;
                    try
                    {
                        int days = Calendar.GetDaysInMonth(year, index);
                        day = Calendar.ToDateTime(year, index, Math.Min(origin.Day, days), 0, 0, 0, 0);
                    }
                    catch (ArgumentException)
                    {
                        start = default;
                        return false;
                    }

                    start = day + first.TimeOfDay;
                    if (start >= min && start >= first)
                    {
                        return true;
                    }
                }
            }

            start = default;
            return false;
        }

        #endregion
    }

    /// <summary>음력 날짜 하나. Month 는 1~12, 윤달이면 IsLeapMonth.</summary>
    public readonly struct LunarDate
    {
        public readonly int Year;
        public readonly int Month;
        public readonly int Day;
        public readonly bool IsLeapMonth;

        public LunarDate(int year, int month, int day, bool isLeapMonth)
        {
            Year = year;
            Month = month;
            Day = day;
            IsLeapMonth = isLeapMonth;
        }
    }
}
