using System;
using System.Globalization;
using System.Text;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;

namespace DesktopSchedule.Core.Google
{
    /// <summary>
    /// 로컬 일정을 Google Calendar API 의 이벤트 JSON 으로 바꾼다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// JsonUtility 는 빈 필드도 "" 로 써서 start 에 date 와 dateTime 이 함께 들어가므로, 필요한 필드만 직접 쓴다.
    /// </para>
    /// <para>
    /// 시간 일정: start·end 의 dateTime 에 PC 시간대 오프셋을 붙인다(예: 2026-12-18T09:00:00+09:00). 끝이 시작보다 앞서면 시작과 같게 맞춘다.
    /// 종일 일정: date 만 쓰고, 구글은 끝 날짜를 포함하지 않으므로 끝 날짜 다음 날을 넣는다. 끝이 다음 날 0시로 저장돼 있으면 그 날짜를 그대로 쓴다.
    /// 알람: 있으면 시작 N분 전 팝업 하나, 없으면 구글 기본 알림을 끈다(로컬 알람과 같게).
    /// </para>
    /// </remarks>
    public static class GoogleEventBody
    {
        #region Public API

        public static string Build(ScheduleEntry entry)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            StringBuilder builder = new StringBuilder(256);
            builder.Append('{');

            AppendString(builder, "summary", string.IsNullOrEmpty(entry.Title) ? Texts.Get("schedule.untitled") : entry.Title);
            builder.Append(',');

            if (string.IsNullOrEmpty(entry.Memo) == false)
            {
                AppendString(builder, "description", entry.Memo);
                builder.Append(',');
            }

            if (entry.IsAllDay)
            {
                GetAllDayRange(entry, out DateTime startDate, out DateTime endDate);
                AppendDate(builder, "start", startDate);
                builder.Append(',');
                AppendDate(builder, "end", endDate);
            }
            else
            {
                DateTime start = entry.StartAt;
                DateTime end = entry.EndAt < start ? start : entry.EndAt;
                AppendDateTime(builder, "start", start);
                builder.Append(',');
                AppendDateTime(builder, "end", end);
            }

            builder.Append(",\"reminders\":{\"useDefault\":false");
            if (entry.HasAlarm)
            {
                builder.Append(",\"overrides\":[{\"method\":\"popup\",\"minutes\":");
                builder.Append(entry.AlarmMinutesBefore.ToString(CultureInfo.InvariantCulture));
                builder.Append("}]");
            }

            builder.Append("}}");
            return builder.ToString();
        }

        /// <summary>종일 일정의 구글 날짜 범위. endDate 는 포함하지 않는 끝(다음 날).</summary>
        public static void GetAllDayRange(ScheduleEntry entry, out DateTime startDate, out DateTime endDate)
        {
            startDate = entry.StartAt.Date;
            DateTime end = entry.EndAt;

            //== 끝이 다음 날 0시로 저장된 경우는 이미 포함하지 않는 끝이다
            bool isExclusiveMidnight = end.TimeOfDay == TimeSpan.Zero && end.Date > startDate;
            endDate = isExclusiveMidnight ? end.Date : end.Date.AddDays(1);

            if (endDate <= startDate)
            {
                endDate = startDate.AddDays(1);
            }
        }

        /// <summary>PC 시간대 오프셋을 붙인 RFC3339 시각. 예: 2026-12-18T09:00:00+09:00</summary>
        public static string FormatDateTime(DateTime localTime)
        {
            DateTime local = DateTime.SpecifyKind(localTime, DateTimeKind.Local);
            return new DateTimeOffset(local).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
        }

        #endregion

        #region Private Helpers

        private static void AppendDate(StringBuilder builder, string name, DateTime date)
        {
            builder.Append('"').Append(name).Append("\":{\"date\":\"");
            builder.Append(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            builder.Append("\"}");
        }

        private static void AppendDateTime(StringBuilder builder, string name, DateTime time)
        {
            builder.Append('"').Append(name).Append("\":{\"dateTime\":\"");
            builder.Append(FormatDateTime(time));
            builder.Append("\"}");
        }

        private static void AppendString(StringBuilder builder, string name, string value)
        {
            builder.Append('"').Append(name).Append("\":\"");
            AppendEscaped(builder, value);
            builder.Append('"');
        }

        //== JSON 문자열 이스케이프. 따옴표, 역슬래시, 제어 문자만 바꾸고 한글 등은 그대로 둔다
        private static void AppendEscaped(StringBuilder builder, string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"':
                        builder.Append("\\\"");
                        break;
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    case '\r':
                        builder.Append("\\r");
                        break;
                    case '\t':
                        builder.Append("\\t");
                        break;
                    default:
                        if (c < 0x20)
                        {
                            builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(c);
                        }

                        break;
                }
            }
        }

        #endregion
    }
}
