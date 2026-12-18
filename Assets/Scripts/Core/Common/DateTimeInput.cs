using System;
using System.Globalization;

namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 사람이 입력 칸에 친 날짜·시각을 너그럽게 해석한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>날짜: 2026-12-18, 2026.12.18, 2026/12/18, 12-18, 12/18, 12.18, 1218, "오늘", "내일", "모레". 연도를 빼면 기준일의 연도.</item>
    /// <item>시각: 9, 09, 9:30, 09:30, 930, 0930, 21시, 9시30분, 오후 3시, 오전 9:30. 24:00 은 받지 않는다.</item>
    /// </list>
    /// </remarks>
    public static class DateTimeInput
    {
        #region Static

        private static readonly string[] DateFormats =
        {
            "yyyy-M-d", "yyyy.M.d", "yyyy/M/d", "yyyyMMdd"
        };

        private static readonly string[] MonthDayFormats =
        {
            "M-d", "M/d", "M.d", "MMdd"
        };

        #endregion

        #region Public API

        public static bool TryParseDate(string text, DateTime today, out DateTime date)
        {
            date = default;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            string trimmed = text.Trim().TrimEnd('.');
            switch (trimmed)
            {
                case "오늘":
                    date = today.Date;
                    return true;
                case "내일":
                    date = today.Date.AddDays(1);
                    return true;
                case "모레":
                    date = today.Date.AddDays(2);
                    return true;
            }

            if (DateTime.TryParseExact(trimmed, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            {
                date = date.Date;
                return true;
            }

            if (DateTime.TryParseExact(trimmed, MonthDayFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime monthDay))
            {
                //== 2월 29일처럼 기준 연도에 없는 날짜는 받지 않는다
                if (monthDay.Day > DateTime.DaysInMonth(today.Year, monthDay.Month))
                {
                    return false;
                }

                date = new DateTime(today.Year, monthDay.Month, monthDay.Day);
                return true;
            }

            return false;
        }

        public static bool TryParseTime(string text, out TimeSpan time)
        {
            time = default;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            string s = text.Trim().Replace(" ", string.Empty);
            bool isPm = false;
            bool hasMeridiem = false;
            if (s.StartsWith("오후", StringComparison.Ordinal))
            {
                isPm = true;
                hasMeridiem = true;
                s = s.Substring(2);
            }
            else if (s.StartsWith("오전", StringComparison.Ordinal))
            {
                hasMeridiem = true;
                s = s.Substring(2);
            }

            int hour;
            int minute = 0;

            if (s.EndsWith("분", StringComparison.Ordinal) && s.Contains("시"))
            {
                //== 9시30분
                int hourEnd = s.IndexOf('시');
                if (int.TryParse(s.Substring(0, hourEnd), NumberStyles.None, CultureInfo.InvariantCulture, out hour) == false
                    || int.TryParse(s.Substring(hourEnd + 1, s.Length - hourEnd - 2), NumberStyles.None, CultureInfo.InvariantCulture, out minute) == false)
                {
                    return false;
                }
            }
            else if (s.EndsWith("시", StringComparison.Ordinal))
            {
                if (int.TryParse(s.Substring(0, s.Length - 1), NumberStyles.None, CultureInfo.InvariantCulture, out hour) == false)
                {
                    return false;
                }
            }
            else if (s.Contains(":"))
            {
                string[] parts = s.Split(':');
                if (parts.Length != 2
                    || int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out hour) == false
                    || parts[1].Length != 2
                    || int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out minute) == false)
                {
                    return false;
                }
            }
            else
            {
                //== 9, 09 → 시. 930, 0930 → 시분
                if (s.Length == 0 || s.Length > 4 || int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int number) == false)
                {
                    return false;
                }

                if (s.Length <= 2)
                {
                    hour = number;
                }
                else
                {
                    hour = number / 100;
                    minute = number % 100;
                }
            }

            if (hasMeridiem)
            {
                if (hour < 1 || hour > 12)
                {
                    return false;
                }

                //== 오전 12시는 0시, 오후 12시는 12시
                hour %= 12;
                if (isPm)
                {
                    hour += 12;
                }
            }

            if (hour < 0 || hour > 23 || minute < 0 || minute > 59)
            {
                return false;
            }

            time = new TimeSpan(hour, minute, 0);
            return true;
        }

        /// <summary>입력 칸에 넣을 날짜. 예: 2026-12-18</summary>
        public static string FormatDate(DateTime date)
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        /// <summary>입력 칸에 넣을 시각. 예: 09:30</summary>
        public static string FormatTime(DateTime time)
        {
            return time.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        /// <summary>화면 제목용 날짜. 예: 12월 18일 (금)</summary>
        public static string FormatDayTitle(DateTime date)
        {
            return $"{date.Month}월 {date.Day}일 ({GetKoreanDayOfWeek(date.DayOfWeek)})";
        }

        public static string GetKoreanDayOfWeek(DayOfWeek day)
        {
            switch (day)
            {
                case DayOfWeek.Sunday:
                    return "일";
                case DayOfWeek.Monday:
                    return "월";
                case DayOfWeek.Tuesday:
                    return "화";
                case DayOfWeek.Wednesday:
                    return "수";
                case DayOfWeek.Thursday:
                    return "목";
                case DayOfWeek.Friday:
                    return "금";
                default:
                    return "토";
            }
        }

        #endregion
    }
}
