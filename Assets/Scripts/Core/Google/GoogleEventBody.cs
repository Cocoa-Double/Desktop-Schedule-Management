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
    /// 반복: recurrence 에 RRULE 하나(매일, 평일 = 주간 BYDAY=MO~FR, 매주, 매월, 매년, 끝 날짜는 UNTIL).
    /// 반복하는 시간 일정은 구글이 start·end 에 timeZone(IANA 이름, 예: Asia/Seoul)을 요구하므로 넘겨받은 이름을 넣는다. 없으면 UTC.
    /// 음력 반복은 RRULE 로 적을 수 없어, 앞으로의 날짜를 RDATE 목록(LunarDateCount 개)으로 넣는다. 더 먼 날짜는 다시 올릴 때 이어진다.
    /// </para>
    /// <para>
    /// 장소는 location, 색은 colorId(ScheduleColors), 링크는 구글에 따로 둘 칸이 없어 설명(메모) 끝에 한 줄로 붙인다. D-Day 는 이 앱에서만 보인다.
    /// </para>
    /// <para>
    /// 공유 캘린더용(isShared)은 남에게 보이므로 메모를 빼고 링크만 설명에 넣으며, 알람도 넣지 않는다(알림은 받는 사람이 정함).
    /// </para>
    /// </remarks>
    public static class GoogleEventBody
    {
        #region Constants

        //== 음력 반복을 RDATE 로 올릴 때 넣을 날짜 수(첫 발생 포함)
        public const int LunarDateCount = 30;

        #endregion

        #region Public API

        /// <param name="timeZone">반복하는 시간 일정의 시간대(IANA). 구글 캘린더의 시간대를 넘깁니다. 비우면 UTC.</param>
        /// <param name="isShared">공유 캘린더용이면 메모와 알람을 뺍니다.</param>
        public static string Build(ScheduleEntry entry, string timeZone = null, bool isShared = false)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            StringBuilder builder = new StringBuilder(256);
            builder.Append('{');

            AppendString(builder, "summary", string.IsNullOrEmpty(entry.Title) ? Texts.Get("schedule.untitled") : entry.Title);
            builder.Append(',');

            string description = isShared ? BuildSharedDescription(entry) : BuildDescription(entry);
            if (string.IsNullOrEmpty(description) == false)
            {
                AppendString(builder, "description", description);
                builder.Append(',');
            }

            if (string.IsNullOrWhiteSpace(entry.Location) == false)
            {
                AppendString(builder, "location", entry.Location.Trim());
                builder.Append(',');
            }

            //== 기본색이면 넣지 않는다. 수정은 PUT(통째로 바꿈)이라 빼면 캘린더 기본색으로 돌아간다
            string colorId = ScheduleColors.Get(entry.Color).GoogleColorId;
            if (colorId != null)
            {
                AppendString(builder, "colorId", colorId);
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
                string zone = entry.IsRepeating ? (string.IsNullOrEmpty(timeZone) ? "UTC" : timeZone) : null;
                AppendDateTime(builder, "start", start, zone);
                builder.Append(',');
                AppendDateTime(builder, "end", end, zone);
            }

            string rule = entry.IsLunarRepeating ? BuildLunarDates(entry, timeZone) : BuildRecurrenceRule(entry);
            if (rule != null)
            {
                builder.Append(",\"recurrence\":[\"");
                AppendEscaped(builder, rule);
                builder.Append("\"]");
            }

            builder.Append(",\"reminders\":{\"useDefault\":false");
            if (entry.HasAlarm && isShared == false)
            {
                builder.Append(",\"overrides\":[{\"method\":\"popup\",\"minutes\":");
                builder.Append(entry.AlarmMinutesBefore.ToString(CultureInfo.InvariantCulture));
                builder.Append("}]");
            }

            builder.Append("}}");
            return builder.ToString();
        }

        /// <summary>메모와 링크를 합친 설명. 둘 다 없으면 null.</summary>
        public static string BuildDescription(ScheduleEntry entry)
        {
            string memo = string.IsNullOrWhiteSpace(entry.Memo) ? null : entry.Memo;
            string link = string.IsNullOrWhiteSpace(entry.Link) ? null : entry.Link.Trim();
            if (link == null)
            {
                return memo;
            }

            return memo == null ? link : memo.TrimEnd() + "\n\n" + link;
        }

        /// <summary>공유 캘린더용 설명: 링크만. 없으면 null.</summary>
        public static string BuildSharedDescription(ScheduleEntry entry)
        {
            return string.IsNullOrWhiteSpace(entry.Link) ? null : entry.Link.Trim();
        }

        /// <summary>
        /// 음력 반복의 날짜 목록(RDATE 한 줄). 첫 발생(DTSTART)은 빼고 그 뒤 날짜만 넣는다. 날짜가 없으면 null.
        /// 종일: RDATE;VALUE=DATE:20270915,20281003  /  시간: RDATE;TZID=Asia/Seoul:20270915T090000,…(시간대가 없으면 UTC …Z)
        /// </summary>
        public static string BuildLunarDates(ScheduleEntry entry, string timeZone)
        {
            System.Collections.Generic.List<DateTime> starts = ScheduleRecurrence.ListStarts(entry, LunarDateCount);
            if (starts.Count <= 1)
            {
                return null;
            }

            bool hasZone = string.IsNullOrEmpty(timeZone) == false;
            StringBuilder builder = new StringBuilder(32 + starts.Count * 18);
            builder.Append(entry.IsAllDay ? "RDATE;VALUE=DATE:" : hasZone ? "RDATE;TZID=" + timeZone + ":" : "RDATE:");
            for (int i = 1; i < starts.Count; i++)
            {
                if (i > 1)
                {
                    builder.Append(',');
                }

                DateTime start = starts[i];
                if (entry.IsAllDay)
                {
                    builder.Append(start.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
                }
                else if (hasZone)
                {
                    builder.Append(start.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture));
                }
                else
                {
                    builder.Append(DateTime.SpecifyKind(start, DateTimeKind.Local).ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture));
                }
            }

            return builder.ToString();
        }

        /// <summary>반복 규칙(RRULE 한 줄). 반복이 없으면 null. 예: RRULE:FREQ=WEEKLY;BYDAY=MO,TU,WE,TH,FR;UNTIL=20270131T145959Z</summary>
        public static string BuildRecurrenceRule(ScheduleEntry entry)
        {
            string frequency;
            switch (entry.Repeat)
            {
                case ScheduleRepeat.Daily:
                    frequency = "FREQ=DAILY";
                    break;
                case ScheduleRepeat.Weekdays:
                    frequency = "FREQ=WEEKLY;BYDAY=MO,TU,WE,TH,FR";
                    break;
                case ScheduleRepeat.Weekly:
                    frequency = "FREQ=WEEKLY";
                    break;
                case ScheduleRepeat.Monthly:
                    frequency = "FREQ=MONTHLY";
                    break;
                case ScheduleRepeat.Yearly:
                    frequency = "FREQ=YEARLY";
                    break;
                default:
                    return null;
            }

            DateTime? until = entry.RepeatUntil;
            if (until.HasValue == false)
            {
                return "RRULE:" + frequency;
            }

            //== 종일은 날짜만, 시간 일정은 그날 끝(PC 시각)을 UTC 로
            string untilText = entry.IsAllDay
                ? until.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture)
                : DateTime.SpecifyKind(until.Value.Date.AddDays(1).AddSeconds(-1), DateTimeKind.Local).ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
            return "RRULE:" + frequency + ";UNTIL=" + untilText;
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

        private static void AppendDateTime(StringBuilder builder, string name, DateTime time, string timeZone)
        {
            builder.Append('"').Append(name).Append("\":{\"dateTime\":\"");
            builder.Append(FormatDateTime(time));
            builder.Append('"');
            if (string.IsNullOrEmpty(timeZone) == false)
            {
                builder.Append(",\"timeZone\":\"");
                AppendEscaped(builder, timeZone);
                builder.Append('"');
            }

            builder.Append('}');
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
