using System;
using System.Collections.Generic;
using System.Globalization;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Schedule;

namespace DesktopSchedule.Core.Quick
{
    /// <summary>
    /// 빠른 입력 한 줄을 일정이나 메모로 해석한다. 날짜나 시각이 하나라도 있으면 일정, 없으면 메모.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>날짜: 오늘, 내일, 모레, 12/24, 12-24, 12.24, 12월 24일, 12월24일, 월요일~일요일(이번 주, 지났으면 다음 주), 다음주 월요일. 숫자만 쓴 것(1224)은 날짜로 보지 않는다.</item>
    /// <item>시각: 3시, 3시 30분, 3시반, 15:00, 오후 3시, 오전 9시 30분. 오전·오후 없이 1~6시면 오후로 짐작한다(예: 3시 → 15:00).</item>
    /// <item>"에", "까지", "부터" 가 붙어도 읽는다(예: 내일까지, 3시에).</item>
    /// <item>#태그 는 일정이면 제목에서 빼고 Tags 에, 메모면 본문에 그대로 둔다.</item>
    /// <item>시각만 있으면 오늘, 그 시각이 지났으면 내일. 날짜만 있으면 종일 일정. 시간 일정은 1시간짜리로 만든다.</item>
    /// <item>반복: 매일, 평일, 매주, 매월(매달), 매년(해마다). 반복 낱말이 있으면 날짜·시각이 없어도 일정이다(오늘부터 종일). 매주는 요일을, 매월은 "25일" 을 함께 쓸 수 있다.</item>
    /// <item>"할일"(또는 "할 일", "todo")로 시작하면 나머지 글이 할 일이다.</item>
    /// </list>
    /// 날짜·시각은 처음 나온 것만 쓰고, 그 뒤의 것은 제목에 남긴다.
    /// </remarks>
    public static class QuickEntryParser
    {
        #region Static

        private static readonly string[] Particles = { "까지", "부터", "에" };

        private static readonly string[] WeekdayNames = { "월요일", "화요일", "수요일", "목요일", "금요일", "토요일", "일요일" };

        private static readonly string[] TodoPrefixes = { "할 일:", "할 일", "할일:", "할일", "todo:", "todo" };

        #endregion

        #region Public API

        public static QuickEntry Parse(string text, DateTime now)
        {
            QuickEntry entry = new QuickEntry();
            if (string.IsNullOrWhiteSpace(text))
            {
                entry.EntryKind = QuickEntry.Kind.None;
                return entry;
            }

            if (TryReadTodo(text.Trim(), out string todoText))
            {
                entry.EntryKind = QuickEntry.Kind.Todo;
                entry.TodoText = todoText;
                return entry;
            }

            string[] tokens = text.Trim().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            List<string> titleTokens = new List<string>(tokens.Length);
            DateTime? date = null;
            TimeSpan? time = null;
            bool isPmGuessed = false;
            ScheduleRepeat repeat = ScheduleRepeat.None;

            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i];
                if (token[0] == '#')
                {
                    entry.Tags.AddRange(MemoTags.ParseInput(token));
                    continue;
                }

                if (repeat == ScheduleRepeat.None && TryReadRepeat(token, out ScheduleRepeat readRepeat))
                {
                    repeat = readRepeat;
                    continue;
                }

                //== 매월 25일
                if (date == null && repeat == ScheduleRepeat.Monthly && TryReadMonthDay(token, now, out DateTime monthDay))
                {
                    date = monthDay;
                    continue;
                }

                if (date == null && TryReadDate(tokens, i, now, out DateTime readDate, out int dateTokens))
                {
                    date = readDate;
                    i += dateTokens - 1;
                    continue;
                }

                if (time == null && TryReadTime(tokens, i, out TimeSpan readTime, out int timeTokens, out bool guessed))
                {
                    time = readTime;
                    isPmGuessed = guessed;
                    i += timeTokens - 1;
                    continue;
                }

                titleTokens.Add(token);
            }

            if (date == null && time == null && repeat == ScheduleRepeat.None)
            {
                entry.EntryKind = QuickEntry.Kind.Memo;
                entry.MemoText = text.Trim();
                return entry;
            }

            entry.EntryKind = QuickEntry.Kind.Schedule;
            entry.Title = titleTokens.Count > 0 ? string.Join(" ", titleTokens) : Texts.Get("schedule.untitled");
            entry.IsPmGuessed = isPmGuessed;
            entry.Repeat = repeat;

            if (time == null)
            {
                DateTime day = (date ?? now).Date;
                entry.IsAllDay = true;
                entry.StartAt = day;
                entry.EndAt = day.AddDays(1).AddMinutes(-1);
                return entry;
            }

            DateTime start = (date ?? now.Date) + time.Value;

            //== 날짜 없이 이미 지난 시각이면 내일로 본다
            if (date == null && start <= now)
            {
                start = start.AddDays(1);
            }

            entry.StartAt = start;
            entry.EndAt = start.AddHours(1);
            return entry;
        }

        /// <summary>미리보기·확인용 한 줄. 예: "일정 · 12/19(토) 15:00 회의 #업무", "메모 · 장보기 목록".</summary>
        public static string Describe(QuickEntry entry)
        {
            switch (entry.EntryKind)
            {
                case QuickEntry.Kind.Schedule:
                    return Texts.Format("quick.describe.schedule", DescribeWhen(entry));
                case QuickEntry.Kind.Memo:
                    return Texts.Format("quick.describe.memo", FirstLine(entry.MemoText));
                case QuickEntry.Kind.Todo:
                    return Texts.Format("quick.describe.todo", entry.TodoText);
                default:
                    return string.Empty;
            }
        }

        /// <summary>일정의 언제·무엇 부분. 예: "12/19(토) 15:00 회의 #업무  (오후로 봤어요)". 일정이 아니면 빈 문자열.</summary>
        public static string DescribeWhen(QuickEntry entry)
        {
            if (entry.EntryKind != QuickEntry.Kind.Schedule)
            {
                return string.Empty;
            }

            string day = Texts.FormatDate(entry.StartAt, "format.short_day");
            string when = entry.IsAllDay ? day + " " + Texts.Get("schedule.field.all_day") : day + " " + DateTimeInput.FormatTime(entry.StartAt);
            string tags = entry.Tags.Count > 0 ? " " + MemoTags.Format(entry.Tags) : string.Empty;
            string guess = entry.IsPmGuessed ? "  " + Texts.Get("quick.pm_guess") : string.Empty;
            string repeat = entry.Repeat != ScheduleRepeat.None ? GetRepeatLabel(entry.Repeat) + " " : string.Empty;
            return $"{repeat}{when} {entry.Title}{tags}{guess}";
        }

        /// <summary>반복 이름. 예: "매주".</summary>
        public static string GetRepeatLabel(ScheduleRepeat repeat)
        {
            switch (repeat)
            {
                case ScheduleRepeat.Daily:
                    return Texts.Get("schedule.repeat.daily");
                case ScheduleRepeat.Weekdays:
                    return Texts.Get("schedule.repeat.weekdays");
                case ScheduleRepeat.Weekly:
                    return Texts.Get("schedule.repeat.weekly");
                case ScheduleRepeat.Monthly:
                    return Texts.Get("schedule.repeat.monthly");
                case ScheduleRepeat.Yearly:
                    return Texts.Get("schedule.repeat.yearly");
                default:
                    return Texts.Get("schedule.repeat.none");
            }
        }

        #endregion

        #region Private Helpers - Repeat, Todo

        private static bool TryReadTodo(string text, out string todoText)
        {
            todoText = string.Empty;
            for (int i = 0; i < TodoPrefixes.Length; i++)
            {
                string prefix = TodoPrefixes[i];
                if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == false)
                {
                    continue;
                }

                //== "할일정리" 처럼 낱말 일부면 할 일이 아니다
                string rest = text.Substring(prefix.Length);
                if (prefix.EndsWith(":", StringComparison.Ordinal) == false && rest.Length > 0 && char.IsWhiteSpace(rest[0]) == false && rest[0] != ':')
                {
                    continue;
                }

                todoText = rest.TrimStart(':').Trim();
                return todoText.Length > 0;
            }

            return false;
        }

        private static bool TryReadRepeat(string token, out ScheduleRepeat repeat)
        {
            switch (token)
            {
                case "매일":
                    repeat = ScheduleRepeat.Daily;
                    return true;
                case "평일":
                case "평일마다":
                    repeat = ScheduleRepeat.Weekdays;
                    return true;
                case "매주":
                    repeat = ScheduleRepeat.Weekly;
                    return true;
                case "매월":
                case "매달":
                    repeat = ScheduleRepeat.Monthly;
                    return true;
                case "매년":
                case "해마다":
                    repeat = ScheduleRepeat.Yearly;
                    return true;
                default:
                    repeat = ScheduleRepeat.None;
                    return false;
            }
        }

        //== "25일" → 이번 달 25일, 이미 지났으면 다음 달
        private static bool TryReadMonthDay(string token, DateTime now, out DateTime date)
        {
            date = default;
            string core = StripParticle(token);
            if (core.EndsWith("일", StringComparison.Ordinal) == false || TryNumber(core, 1, out int day) == false || day < 1 || day > 31)
            {
                return false;
            }

            DateTime month = new DateTime(now.Year, now.Month, 1);
            for (int i = 0; i < 12; i++, month = month.AddMonths(1))
            {
                if (day <= DateTime.DaysInMonth(month.Year, month.Month))
                {
                    DateTime candidate = new DateTime(month.Year, month.Month, day);
                    if (candidate >= now.Date)
                    {
                        date = candidate;
                        return true;
                    }
                }
            }

            return false;
        }

        #endregion

        #region Private Helpers - Date

        private static bool TryReadDate(string[] tokens, int index, DateTime now, out DateTime date, out int used)
        {
            date = default;
            used = 1;
            string core = StripParticle(tokens[index]);

            //== 다음주 월요일
            if ((core == "다음주" || core == "다음") && index + 1 < tokens.Length)
            {
                string next = StripParticle(tokens[index + 1]);
                if (core == "다음" && next == "주" && index + 2 < tokens.Length)
                {
                    if (TryWeekday(StripParticle(tokens[index + 2]), out DayOfWeek weekday))
                    {
                        date = NextWeek(now.Date, weekday);
                        used = 3;
                        return true;
                    }

                    return false;
                }

                if (core == "다음주" && TryWeekday(next, out DayOfWeek nextWeekday))
                {
                    date = NextWeek(now.Date, nextWeekday);
                    used = 2;
                    return true;
                }

                return false;
            }

            if (TryWeekday(core, out DayOfWeek day))
            {
                date = ThisOrNextWeekday(now.Date, day);
                return true;
            }

            //== 12월 24일 (두 낱말)
            if (core.EndsWith("월", StringComparison.Ordinal) && index + 1 < tokens.Length && TryNumber(core, 1, out int month))
            {
                string dayToken = StripParticle(tokens[index + 1]);
                if (dayToken.EndsWith("일", StringComparison.Ordinal) && TryNumber(dayToken, 1, out int dayOfMonth) && TryMakeDate(now, month, dayOfMonth, out date))
                {
                    used = 2;
                    return true;
                }

                return false;
            }

            //== 12월24일 (한 낱말)
            int monthMark = core.IndexOf('월');
            if (monthMark > 0 && core.EndsWith("일", StringComparison.Ordinal)
                && TryNumber(core.Substring(0, monthMark + 1), 1, out int joinedMonth)
                && TryNumber(core.Substring(monthMark + 1), 1, out int joinedDay))
            {
                return TryMakeDate(now, joinedMonth, joinedDay, out date);
            }

            //== 오늘·내일·모레, 12/24 처럼 구분 기호가 있는 날짜. 숫자만 쓴 것은 날짜로 보지 않는다
            bool isWord = core == "오늘" || core == "내일" || core == "모레";
            bool hasSeparator = core.IndexOf('/') >= 0 || core.IndexOf('-') >= 0 || core.IndexOf('.') >= 0;
            if ((isWord || hasSeparator) && DateTimeInput.TryParseDate(core, now, out date))
            {
                return true;
            }

            return false;
        }

        private static bool TryWeekday(string token, out DayOfWeek day)
        {
            for (int i = 0; i < WeekdayNames.Length; i++)
            {
                if (token == WeekdayNames[i])
                {
                    //== WeekdayNames 는 월요일부터
                    day = (DayOfWeek)((i + 1) % 7);
                    return true;
                }
            }

            day = default;
            return false;
        }

        //== 월요일을 한 주의 시작으로 본다
        private static int MondayIndex(DayOfWeek day)
        {
            return ((int)day + 6) % 7;
        }

        private static DateTime ThisOrNextWeekday(DateTime today, DayOfWeek day)
        {
            int ahead = (MondayIndex(day) - MondayIndex(today.DayOfWeek) + 7) % 7;
            return today.AddDays(ahead);
        }

        private static DateTime NextWeek(DateTime today, DayOfWeek day)
        {
            DateTime thisMonday = today.AddDays(-MondayIndex(today.DayOfWeek));
            return thisMonday.AddDays(7 + MondayIndex(day));
        }

        //== 올해 날짜로 만들되, 이미 지났으면 내년으로
        private static bool TryMakeDate(DateTime now, int month, int day, out DateTime date)
        {
            date = default;
            if (month < 1 || month > 12 || day < 1)
            {
                return false;
            }

            int year = now.Year;
            if (day > DateTime.DaysInMonth(year, month))
            {
                return false;
            }

            date = new DateTime(year, month, day);
            if (date < now.Date)
            {
                if (day > DateTime.DaysInMonth(year + 1, month))
                {
                    return false;
                }

                date = new DateTime(year + 1, month, day);
            }

            return true;
        }

        #endregion

        #region Private Helpers - Time

        private static bool TryReadTime(string[] tokens, int index, out TimeSpan time, out int used, out bool isPmGuessed)
        {
            time = default;
            used = 1;
            isPmGuessed = false;

            string core = StripParticle(tokens[index]);
            string meridiem = null;
            if ((core == "오전" || core == "오후") && index + 1 < tokens.Length)
            {
                meridiem = core;
                used = 2;
                core = StripParticle(tokens[index + 1]);
            }

            //== 3시 30분 (두 낱말)
            if (core.EndsWith("시", StringComparison.Ordinal) && index + used < tokens.Length)
            {
                string minuteToken = StripParticle(tokens[index + used]);
                if (minuteToken.EndsWith("분", StringComparison.Ordinal) && TryNumber(minuteToken, 1, out _))
                {
                    core += minuteToken;
                    used++;
                }
            }

            //== 3시반 → 3시30분
            if (core.EndsWith("시반", StringComparison.Ordinal))
            {
                core = core.Substring(0, core.Length - 1) + "30분";
            }

            //== 시각으로 볼 낱말만. 숫자만 쓴 것은 시각으로 보지 않는다
            if (core.IndexOf(':') < 0 && core.IndexOf('시') < 0)
            {
                used = 1;
                return false;
            }

            if (DateTimeInput.TryParseTime(meridiem != null ? meridiem + core : core, out time) == false)
            {
                used = 1;
                return false;
            }

            //== 오전·오후 없이 1~6시는 오후로 짐작한다. 0 으로 시작하게 쓰면(03:00) 그대로 둔다
            if (meridiem == null && time.Hours >= 1 && time.Hours <= 6 && core[0] != '0')
            {
                time = time.Add(TimeSpan.FromHours(12));
                isPmGuessed = true;
            }

            return true;
        }

        #endregion

        #region Private Helpers - Text

        private static string StripParticle(string token)
        {
            for (int i = 0; i < Particles.Length; i++)
            {
                string particle = Particles[i];
                if (token.Length > particle.Length && token.EndsWith(particle, StringComparison.Ordinal))
                {
                    return token.Substring(0, token.Length - particle.Length);
                }
            }

            return token;
        }

        //== "12월" 처럼 끝 글자 몇 개를 뗀 숫자
        private static bool TryNumber(string token, int suffixLength, out int number)
        {
            number = 0;
            if (token.Length <= suffixLength)
            {
                return false;
            }

            return int.TryParse(token.Substring(0, token.Length - suffixLength), NumberStyles.None, CultureInfo.InvariantCulture, out number);
        }

        private static string FirstLine(string text)
        {
            int end = text.IndexOfAny(new[] { '\r', '\n' });
            return end >= 0 ? text.Substring(0, end) : text;
        }

        #endregion
    }
}
