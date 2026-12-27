using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Google;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// iCalendar(.ics, RFC 5545) 일정 파일 쓰기·읽기. 다른 캘린더 앱(구글·아웃룩·애플)과 일정을 주고받는다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 쓰기: 일정마다 VEVENT 하나. 시간 일정은 UTC(…Z), 종일 일정은 날짜(VALUE=DATE, 끝은 다음 날). 반복은 RRULE(구글 연동과 같은 규칙),
    /// 알람은 VALARM(TRIGGER:-PT{n}M). UID 는 "desktop-schedule-{전역 ID}@local"(전역 ID 가 없으면 Id)로 같은 일정을 다시 내보내도 같고,
    /// 다른 사람이 보낸 파일과도 겹치지 않는다. 그래서 받은 사람이 고친 파일을 다시 가져오면 캘린더 앱이 같은 일정으로 고친다.
    /// 남에게 보내는 파일(forSharing)은 메모·알람·이 앱만 아는 값(D-Day)을 뺀다(공유 캘린더와 같은 기준).
    /// 장소는 LOCATION, 링크는 URL, 색은 COLOR(RFC 7986, CSS 색 이름). 음력 반복은 RRULE 로 적을 수 없어 앞으로의 날짜를 RDATE 로 쓴다.
    /// 이 앱만 아는 값은 X-DESKTOP-SCHEDULE-LUNAR(음력), X-DESKTOP-SCHEDULE-REPEAT(음력 반복 MONTHLY·YEARLY), X-DESKTOP-SCHEDULE-DDAY 로 남긴다(다른 앱은 무시).
    /// </para>
    /// <para>
    /// 읽기: VEVENT 의 SUMMARY·DESCRIPTION·LOCATION·URL·COLOR·DTSTART·DTEND(또는 DURATION)·RRULE·VALARM 과 위의 X- 값을 읽는다(RDATE 는 읽지 않음). 시각은 …Z 는 UTC, TZID 가 붙거나 붙지 않은 시각은 PC 시각으로 본다
    /// (시간대 변환은 하지 않는다). 이 앱에 없는 반복(INTERVAL 2 이상, 주 여러 요일 등)은 첫 발생만 가져오고 Unsupported 로 센다.
    /// 취소된 일정(STATUS:CANCELLED)과 반복의 예외(RECURRENCE-ID)는 건너뛴다. 읽은 일정의 Id 는 0 이다(저장할 때 발급).
    /// 이 앱이 쓴 UID(desktop-schedule-{전역 ID}@local)면 SyncId 를 되살려, 가져올 때 같은 일정을 고치게 한다(MergeInto).
    /// </para>
    /// </remarks>
    public static class IcsCalendar
    {
        #region Nested Types

        public sealed class ImportResult
        {
            public readonly List<ScheduleEntry> Entries = new List<ScheduleEntry>();

            //== 반복 규칙을 이 앱이 못 나타내 첫 발생만 가져온 일정 수
            public int Unsupported;

            //== 읽지 못해 건너뛴 VEVENT 수(시작 시각 없음 등)
            public int Skipped;
        }

        #endregion

        #region Constants

        private const string UtcFormat = "yyyyMMdd'T'HHmmss'Z'";
        private const string LocalFormat = "yyyyMMdd'T'HHmmss";
        private const string DateFormat = "yyyyMMdd";
        private const int FoldLength = 75;

        #endregion

        #region Public API - Export

        /// <param name="forSharing">남에게 보낼 파일이면 메모·알람·D-Day 를 뺍니다.</param>
        public static string Export(IReadOnlyList<ScheduleEntry> entries, DateTime now, bool forSharing = false)
        {
            StringBuilder builder = new StringBuilder();
            AppendLine(builder, "BEGIN:VCALENDAR");
            AppendLine(builder, "VERSION:2.0");
            AppendLine(builder, "PRODID:-//" + AppIdentity.Name + "//KO");
            AppendLine(builder, "CALSCALE:GREGORIAN");

            string stamp = ToUtc(now).ToString(UtcFormat, CultureInfo.InvariantCulture);
            for (int i = 0; entries != null && i < entries.Count; i++)
            {
                ScheduleEntry entry = entries[i];
                if (entry != null)
                {
                    AppendEvent(builder, entry, stamp, forSharing);
                }
            }

            AppendLine(builder, "END:VCALENDAR");
            return builder.ToString();
        }

        /// <summary>글 값 이스케이프(\ ; , 줄바꿈).</summary>
        public static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            return text.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r\n", "\\n").Replace("\n", "\\n").Replace("\r", "\\n");
        }

        #endregion

        #region Public API - Import

        public static ImportResult Import(string text)
        {
            ImportResult result = new ImportResult();
            List<string> lines = Unfold(text);
            List<KeyValuePair<string, string>> eventProps = null;
            int alarmDepth = 0;
            string alarmTrigger = null;
            List<string> triggers = null;

            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                if (line.Length == 0)
                {
                    continue;
                }

                SplitLine(line, out string name, out string parameters, out string value);
                if (name == "BEGIN" && value.Equals("VEVENT", StringComparison.OrdinalIgnoreCase))
                {
                    eventProps = new List<KeyValuePair<string, string>>();
                    triggers = new List<string>();
                    continue;
                }

                if (eventProps == null)
                {
                    continue;
                }

                if (name == "BEGIN" && value.Equals("VALARM", StringComparison.OrdinalIgnoreCase))
                {
                    alarmDepth++;
                    alarmTrigger = null;
                    continue;
                }

                if (name == "END" && value.Equals("VALARM", StringComparison.OrdinalIgnoreCase))
                {
                    alarmDepth = Math.Max(0, alarmDepth - 1);
                    if (alarmTrigger != null)
                    {
                        triggers.Add(alarmTrigger);
                    }

                    continue;
                }

                if (alarmDepth > 0)
                {
                    if (name == "TRIGGER" && parameters.IndexOf("RELATED=END", StringComparison.OrdinalIgnoreCase) < 0 && parameters.IndexOf("VALUE=DATE-TIME", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        alarmTrigger = value;
                    }

                    continue;
                }

                if (name == "END" && value.Equals("VEVENT", StringComparison.OrdinalIgnoreCase))
                {
                    ReadEvent(eventProps, triggers, result);
                    eventProps = null;
                    continue;
                }

                eventProps.Add(new KeyValuePair<string, string>(name + parameters, value));
            }

            return result;
        }

        /// <summary>
        /// 가져온 일정(incoming)으로 이미 있는 같은 일정(existing, 같은 SyncId)을 고친 복사본을 만듭니다. 바뀐 게 없으면 false.
        /// 남에게 보낸 파일은 메모·알람·D-Day 가 빠져 있으므로, 받은 쪽에 없으면 지금 값을 지킵니다. 공유·구글 연동 정보도 지킵니다.
        /// </summary>
        public static bool MergeInto(ScheduleEntry existing, ScheduleEntry incoming, out ScheduleEntry merged)
        {
            merged = existing.Clone();
            merged.Title = incoming.Title;
            merged.IsAllDay = incoming.IsAllDay;
            merged.StartTicks = incoming.StartTicks;
            merged.EndTicks = incoming.EndTicks;
            merged.Location = incoming.Location;
            merged.Link = incoming.Link;
            merged.Color = incoming.Color;
            merged.Repeat = incoming.Repeat;
            merged.RepeatUntilTicks = incoming.RepeatUntilTicks;
            merged.IsLunar = incoming.IsLunar;
            if (incoming.Memo != null)
            {
                merged.Memo = incoming.Memo;
            }

            if (incoming.HasAlarm)
            {
                merged.AlarmMinutesBefore = incoming.AlarmMinutesBefore;
            }

            if (incoming.IsDDay)
            {
                merged.IsDDay = true;
            }

            return merged.Title != existing.Title
                || merged.IsAllDay != existing.IsAllDay
                || merged.StartTicks != existing.StartTicks
                || merged.EndTicks != existing.EndTicks
                || merged.Location != existing.Location
                || merged.Link != existing.Link
                || merged.Color != existing.Color
                || merged.Repeat != existing.Repeat
                || merged.RepeatUntilTicks != existing.RepeatUntilTicks
                || merged.IsLunar != existing.IsLunar
                || merged.Memo != existing.Memo
                || merged.AlarmMinutesBefore != existing.AlarmMinutesBefore
                || merged.IsDDay != existing.IsDDay;
        }

        /// <summary>이 앱이 쓴 UID 면 전역 ID, 아니면 null. 옛 형식(숫자 Id)은 기기마다 겹치므로 쓰지 않습니다.</summary>
        public static string SyncIdFromUid(string uid)
        {
            const string prefix = "desktop-schedule-";
            const string suffix = "@local";
            if (string.IsNullOrEmpty(uid))
            {
                return null;
            }

            uid = uid.Trim();
            if (uid.StartsWith(prefix, StringComparison.Ordinal) == false || uid.EndsWith(suffix, StringComparison.Ordinal) == false || uid.Length <= prefix.Length + suffix.Length)
            {
                return null;
            }

            string id = uid.Substring(prefix.Length, uid.Length - prefix.Length - suffix.Length);
            for (int i = 0; i < id.Length; i++)
            {
                if (char.IsDigit(id[i]) == false)
                {
                    return id;
                }
            }

            return null;
        }

        /// <summary>글 값 이스케이프 풀기.</summary>
        public static string Unescape(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c != '\\' || i == text.Length - 1)
                {
                    builder.Append(c);
                    continue;
                }

                char next = text[++i];
                builder.Append(next == 'n' || next == 'N' ? '\n' : next);
            }

            return builder.ToString();
        }

        #endregion

        #region Private Helpers - Export

        private static void AppendEvent(StringBuilder builder, ScheduleEntry entry, string stamp, bool forSharing)
        {
            AppendLine(builder, "BEGIN:VEVENT");
            string uid = string.IsNullOrEmpty(entry.SyncId) ? entry.Id.ToString(CultureInfo.InvariantCulture) : entry.SyncId;
            AppendLine(builder, "UID:desktop-schedule-" + uid + "@local");
            AppendLine(builder, "DTSTAMP:" + stamp);
            if (entry.IsAllDay)
            {
                DateTime startDay = entry.StartAt.Date;
                DateTime endDay = entry.EndAt.Date < startDay ? startDay : entry.EndAt.Date;
                AppendLine(builder, "DTSTART;VALUE=DATE:" + startDay.ToString(DateFormat, CultureInfo.InvariantCulture));
                AppendLine(builder, "DTEND;VALUE=DATE:" + endDay.AddDays(1).ToString(DateFormat, CultureInfo.InvariantCulture));
            }
            else
            {
                DateTime end = entry.EndAt < entry.StartAt ? entry.StartAt : entry.EndAt;
                AppendLine(builder, "DTSTART:" + ToUtc(entry.StartAt).ToString(UtcFormat, CultureInfo.InvariantCulture));
                AppendLine(builder, "DTEND:" + ToUtc(end).ToString(UtcFormat, CultureInfo.InvariantCulture));
            }

            AppendLine(builder, "SUMMARY:" + Escape(entry.Title));
            if (string.IsNullOrEmpty(entry.Memo) == false && forSharing == false)
            {
                AppendLine(builder, "DESCRIPTION:" + Escape(entry.Memo));
            }

            if (string.IsNullOrWhiteSpace(entry.Location) == false)
            {
                AppendLine(builder, "LOCATION:" + Escape(entry.Location.Trim()));
            }

            if (string.IsNullOrWhiteSpace(entry.Link) == false)
            {
                //== URL 은 글이 아니라 주소 값이라 이스케이프하지 않는다(줄바꿈만 뺀다)
                AppendLine(builder, "URL:" + entry.Link.Trim().Replace("\r", string.Empty).Replace("\n", string.Empty));
            }

            string css = ScheduleColors.Get(entry.Color).CssName;
            if (css != null)
            {
                AppendLine(builder, "COLOR:" + css);
            }

            if (entry.IsLunar)
            {
                AppendLine(builder, "X-DESKTOP-SCHEDULE-LUNAR:TRUE");
            }

            if (entry.IsDDay && forSharing == false)
            {
                AppendLine(builder, "X-DESKTOP-SCHEDULE-DDAY:TRUE");
            }

            string rule;
            if (entry.IsLunarRepeating)
            {
                AppendLine(builder, "X-DESKTOP-SCHEDULE-REPEAT:" + (entry.Repeat == ScheduleRepeat.Monthly ? "MONTHLY" : "YEARLY"));
                rule = GoogleEventBody.BuildLunarDates(entry, null);
            }
            else
            {
                rule = GoogleEventBody.BuildRecurrenceRule(entry);
            }

            if (rule != null)
            {
                AppendLine(builder, rule);
            }

            if (entry.HasAlarm && forSharing == false)
            {
                AppendLine(builder, "BEGIN:VALARM");
                AppendLine(builder, "ACTION:DISPLAY");
                AppendLine(builder, "DESCRIPTION:" + Escape(entry.Title));
                AppendLine(builder, "TRIGGER:-PT" + entry.AlarmMinutesBefore.ToString(CultureInfo.InvariantCulture) + "M");
                AppendLine(builder, "END:VALARM");
            }

            AppendLine(builder, "END:VEVENT");
        }

        //== 75 옥텟을 넘으면 접는다(이어지는 줄은 공백 하나로 시작). UTF-8 글자 중간에서 자르지 않는다
        private static void AppendLine(StringBuilder builder, string line)
        {
            int bytes = 0;
            int start = 0;
            for (int i = 0; i < line.Length; i++)
            {
                int size = Encoding.UTF8.GetByteCount(line[i].ToString());
                if (char.IsHighSurrogate(line[i]) && i + 1 < line.Length)
                {
                    size = 4;
                }

                int limit = start == 0 ? FoldLength : FoldLength - 1;
                if (bytes + size > limit)
                {
                    builder.Append(line, start, i - start).Append("\r\n ");
                    start = i;
                    bytes = 0;
                }

                bytes += size;
                if (char.IsHighSurrogate(line[i]) && i + 1 < line.Length)
                {
                    i++;
                }
            }

            builder.Append(line, start, line.Length - start).Append("\r\n");
        }

        private static DateTime ToUtc(DateTime local)
        {
            return local.Kind == DateTimeKind.Utc ? local : DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();
        }

        #endregion

        #region Private Helpers - Import

        private static List<string> Unfold(string text)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return lines;
            }

            string[] raw = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < raw.Length; i++)
            {
                string line = raw[i];
                if (line.Length > 0 && (line[0] == ' ' || line[0] == '\t') && lines.Count > 0)
                {
                    lines[lines.Count - 1] += line.Substring(1);
                }
                else
                {
                    lines.Add(line);
                }
            }

            return lines;
        }

        //== "DTSTART;TZID=Asia/Seoul:20261218T090000" → 이름 DTSTART, 매개변수 ";TZID=Asia/Seoul", 값 20261218T090000
        private static void SplitLine(string line, out string name, out string parameters, out string value)
        {
            int colon = -1;
            bool isQuoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '"')
                {
                    isQuoted = isQuoted == false;
                }
                else if (line[i] == ':' && isQuoted == false)
                {
                    colon = i;
                    break;
                }
            }

            string head = colon >= 0 ? line.Substring(0, colon) : line;
            value = colon >= 0 ? line.Substring(colon + 1) : string.Empty;
            int semicolon = head.IndexOf(';');
            name = (semicolon >= 0 ? head.Substring(0, semicolon) : head).Trim().ToUpperInvariant();
            parameters = semicolon >= 0 ? head.Substring(semicolon).ToUpperInvariant() : string.Empty;
        }

        private static void ReadEvent(List<KeyValuePair<string, string>> props, List<string> triggers, ImportResult result)
        {
            string summary = null;
            string description = null;
            string startText = null;
            string startParams = null;
            string endText = null;
            string endParams = null;
            string duration = null;
            string rule = null;
            string location = null;
            string link = null;
            string color = null;
            bool isLunar = false;
            bool isDDay = false;
            string lunarRepeat = null;
            string uid = null;

            for (int i = 0; i < props.Count; i++)
            {
                string key = props[i].Key;
                int semicolon = key.IndexOf(';');
                string name = semicolon >= 0 ? key.Substring(0, semicolon) : key;
                string parameters = semicolon >= 0 ? key.Substring(semicolon) : string.Empty;
                string value = props[i].Value;
                switch (name)
                {
                    case "UID":
                        uid = value;
                        break;
                    case "SUMMARY":
                        summary = Unescape(value);
                        break;
                    case "DESCRIPTION":
                        description = Unescape(value);
                        break;
                    case "DTSTART":
                        startText = value;
                        startParams = parameters;
                        break;
                    case "DTEND":
                        endText = value;
                        endParams = parameters;
                        break;
                    case "DURATION":
                        duration = value;
                        break;
                    case "RRULE":
                        rule = value;
                        break;
                    case "LOCATION":
                        location = Unescape(value);
                        break;
                    case "URL":
                        link = value;
                        break;
                    case "COLOR":
                        color = value;
                        break;
                    case "X-DESKTOP-SCHEDULE-LUNAR":
                        isLunar = IsTrue(value);
                        break;
                    case "X-DESKTOP-SCHEDULE-DDAY":
                        isDDay = IsTrue(value);
                        break;
                    case "X-DESKTOP-SCHEDULE-REPEAT":
                        lunarRepeat = value.Trim().ToUpperInvariant();
                        break;
                    case "RECURRENCE-ID":
                        return;
                    case "STATUS":
                        if (value.Trim().Equals("CANCELLED", StringComparison.OrdinalIgnoreCase))
                        {
                            return;
                        }

                        break;
                }
            }

            if (TryParseTime(startText, startParams, out DateTime start, out bool isAllDay) == false)
            {
                result.Skipped++;
                return;
            }

            DateTime end;
            if (TryParseTime(endText, endParams, out DateTime parsedEnd, out _))
            {
                end = parsedEnd;
            }
            else if (TryParseDuration(duration, out TimeSpan span))
            {
                end = start + span;
            }
            else
            {
                end = isAllDay ? start.AddDays(1) : start;
            }

            ScheduleEntry entry = new ScheduleEntry();
            entry.Title = string.IsNullOrWhiteSpace(summary) ? string.Empty : summary.Trim();
            entry.Memo = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            entry.IsAllDay = isAllDay;
            entry.StartAt = start;

            //== 종일 일정의 끝(DTEND)은 다음 날 0시라 이 앱의 '그날 23:59' 로 바꾼다
            entry.EndAt = isAllDay ? (end > start ? end.AddMinutes(-1) : start.AddDays(1).AddMinutes(-1)) : (end < start ? start : end);

            entry.Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
            entry.Link = string.IsNullOrWhiteSpace(link) ? null : link.Trim();
            entry.Color = ScheduleColors.FromCssName(color);
            entry.IsLunar = isLunar;
            entry.IsDDay = isDDay;
            entry.SyncId = SyncIdFromUid(uid);

            if (isLunar && (lunarRepeat == "MONTHLY" || lunarRepeat == "YEARLY"))
            {
                //== 이 앱이 내보낸 음력 반복. 날짜 목록(RDATE) 대신 음력 규칙으로 되살린다
                entry.Repeat = lunarRepeat == "MONTHLY" ? ScheduleRepeat.Monthly : ScheduleRepeat.Yearly;
            }
            else if (rule != null && TryReadRule(rule, entry) == false)
            {
                result.Unsupported++;
            }

            for (int i = 0; i < triggers.Count; i++)
            {
                if (TryParseDuration(triggers[i], out TimeSpan offset) && offset <= TimeSpan.Zero)
                {
                    entry.AlarmMinutesBefore = (int)Math.Round(-offset.TotalMinutes);
                    break;
                }
            }

            result.Entries.Add(entry);
        }

        private static bool IsTrue(string value)
        {
            return value != null && value.Trim().Equals("TRUE", StringComparison.OrdinalIgnoreCase);
        }

        //== 20261218 / 20261218T090000 / 20261218T000000Z. VALUE=DATE 이거나 날짜만 있으면 종일
        private static bool TryParseTime(string text, string parameters, out DateTime time, out bool isAllDay)
        {
            time = default;
            isAllDay = false;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            text = text.Trim();
            if (text.Length == 8 || (parameters != null && parameters.Contains("VALUE=DATE") && parameters.Contains("VALUE=DATE-TIME") == false))
            {
                isAllDay = true;
                return DateTime.TryParseExact(text.Substring(0, Math.Min(8, text.Length)), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
            }

            if (text.EndsWith("Z", StringComparison.OrdinalIgnoreCase))
            {
                if (DateTime.TryParseExact(text.Substring(0, text.Length - 1), LocalFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime utc) == false)
                {
                    return false;
                }

                time = DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
                time = DateTime.SpecifyKind(time, DateTimeKind.Unspecified);
                return true;
            }

            return DateTime.TryParseExact(text, LocalFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
        }

        //== PT10M, -PT15M, -PT1H, -P1D, P1DT2H 같은 기간
        private static bool TryParseDuration(string text, out TimeSpan span)
        {
            span = TimeSpan.Zero;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            text = text.Trim().ToUpperInvariant();
            int sign = 1;
            int index = 0;
            if (text[0] == '-' || text[0] == '+')
            {
                sign = text[0] == '-' ? -1 : 1;
                index = 1;
            }

            if (index >= text.Length || text[index] != 'P')
            {
                return false;
            }

            index++;
            double total = 0;
            bool isTime = false;
            int number = 0;
            bool hasNumber = false;
            for (; index < text.Length; index++)
            {
                char c = text[index];
                if (c == 'T')
                {
                    isTime = true;
                    continue;
                }

                if (char.IsDigit(c))
                {
                    number = number * 10 + (c - '0');
                    hasNumber = true;
                    continue;
                }

                if (hasNumber == false)
                {
                    return false;
                }

                switch (c)
                {
                    case 'W':
                        total += number * 7 * 1440;
                        break;
                    case 'D':
                        total += number * 1440;
                        break;
                    case 'H':
                        total += number * 60;
                        break;
                    case 'M':
                        total += isTime ? number : number * 30 * 1440;
                        break;
                    case 'S':
                        total += number / 60.0;
                        break;
                    default:
                        return false;
                }

                number = 0;
                hasNumber = false;
            }

            span = TimeSpan.FromMinutes(sign * total);
            return true;
        }

        //== 이 앱이 나타낼 수 있으면 entry 에 넣고 true
        private static bool TryReadRule(string rule, ScheduleEntry entry)
        {
            Dictionary<string, string> parts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] pieces = rule.Split(';');
            for (int i = 0; i < pieces.Length; i++)
            {
                int eq = pieces[i].IndexOf('=');
                if (eq > 0)
                {
                    parts[pieces[i].Substring(0, eq).Trim()] = pieces[i].Substring(eq + 1).Trim().ToUpperInvariant();
                }
            }

            if (parts.TryGetValue("INTERVAL", out string interval) && interval != "1")
            {
                return false;
            }

            //== 시작 날과 같은 BYMONTHDAY·BYMONTH 는 뜻이 같아 받아들인다
            string startDay = entry.StartAt.Day.ToString(CultureInfo.InvariantCulture);
            string startMonth = entry.StartAt.Month.ToString(CultureInfo.InvariantCulture);
            if (parts.ContainsKey("COUNT") || parts.ContainsKey("BYSETPOS")
                || (parts.TryGetValue("BYMONTHDAY", out string monthDay) && monthDay != startDay)
                || (parts.TryGetValue("BYMONTH", out string month) && month != startMonth))
            {
                return false;
            }

            parts.TryGetValue("FREQ", out string frequency);
            parts.TryGetValue("BYDAY", out string byDay);
            ScheduleRepeat repeat;
            switch (frequency)
            {
                case "DAILY":
                    repeat = string.IsNullOrEmpty(byDay) ? ScheduleRepeat.Daily : IsWeekdays(byDay) ? ScheduleRepeat.Weekdays : ScheduleRepeat.None;
                    break;
                case "WEEKLY":
                    if (string.IsNullOrEmpty(byDay) || IsSingleDay(byDay, entry.StartAt.DayOfWeek))
                    {
                        repeat = ScheduleRepeat.Weekly;
                    }
                    else
                    {
                        repeat = IsWeekdays(byDay) ? ScheduleRepeat.Weekdays : ScheduleRepeat.None;
                    }

                    break;
                case "MONTHLY":
                    repeat = string.IsNullOrEmpty(byDay) ? ScheduleRepeat.Monthly : ScheduleRepeat.None;
                    break;
                case "YEARLY":
                    repeat = string.IsNullOrEmpty(byDay) ? ScheduleRepeat.Yearly : ScheduleRepeat.None;
                    break;
                default:
                    repeat = ScheduleRepeat.None;
                    break;
            }

            if (repeat == ScheduleRepeat.None)
            {
                return false;
            }

            entry.Repeat = repeat;
            if (parts.TryGetValue("UNTIL", out string until) && TryParseTime(until, null, out DateTime untilTime, out _))
            {
                entry.RepeatUntil = untilTime.Date;
            }

            return true;
        }

        private static bool IsWeekdays(string byDay)
        {
            HashSet<string> days = new HashSet<string>(byDay.Split(','));
            return days.Count == 5 && days.Contains("MO") && days.Contains("TU") && days.Contains("WE") && days.Contains("TH") && days.Contains("FR");
        }

        private static bool IsSingleDay(string byDay, DayOfWeek day)
        {
            string[] codes = { "SU", "MO", "TU", "WE", "TH", "FR", "SA" };
            return byDay == codes[(int)day];
        }

        #endregion
    }
}
