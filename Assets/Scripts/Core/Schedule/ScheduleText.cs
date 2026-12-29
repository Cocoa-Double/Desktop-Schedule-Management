using System;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 일정 화면에 보일 글. 데스크톱 일정 탭·하루 탭과 모바일 편집·하루 화면이 같은 글을 쓰도록 한곳에 둡니다.
    /// </summary>
    public static class ScheduleText
    {
        #region Public Methods

        /// <summary>일정 제목. 비었으면 '제목 없음'.</summary>
        public static string TitleOf(ScheduleEntry entry)
        {
            return TitleOr(entry.Title);
        }

        /// <summary>제목 글이 비었으면 '제목 없음', 아니면 그대로.</summary>
        public static string TitleOr(string title)
        {
            return string.IsNullOrEmpty(title) ? Texts.Get("schedule.untitled") : title;
        }

        /// <summary>남은 날: 오늘이면 'D-Day', 앞이면 'D-3', 지났으면 'D+2'. 날짜 부분만 비교한다.</summary>
        public static string FormatDDay(DateTime date, DateTime today)
        {
            int days = (date.Date - today.Date).Days;
            return days == 0 ? "D-Day" : days > 0 ? "D-" + days : "D+" + (-days);
        }

        /// <summary>
        /// 하루 목록의 시각 글: '15:00', 종일·여러 날 일정은 '종일', '~ 12:00', '20:00 ~'(DayAgenda.TimeLabelOf).
        /// </summary>
        public static string FormatWhen(DayTimeLabel label, ScheduleOccurrence occurrence)
        {
            switch (label)
            {
                case DayTimeLabel.AllDay:
                    return Texts.Get("schedule.field.all_day");
                case DayTimeLabel.Until:
                    return "~ " + DateTimeInput.FormatTime(occurrence.EndAt);
                case DayTimeLabel.From:
                    return DateTimeInput.FormatTime(occurrence.StartAt) + " ~";
                default:
                    return DateTimeInput.FormatTime(occurrence.StartAt);
            }
        }

        /// <summary>'12월 28일 (월) 08:50에 울려요 · 11시간 38분 뒤'. 이미 지난 때면 지났다는 글.</summary>
        public static string FormatAlarmMoment(DateTime alarmAt, DateTime now)
        {
            string day = Texts.FormatDate(alarmAt, "format.day_title");
            string time = DateTimeInput.FormatTime(alarmAt);
            return alarmAt > now
                ? Texts.Format("schedule.alarm_at", day, time, DurationText.FormatRemaining(alarmAt - now, true))
                : Texts.Format("schedule.alarm_at_past", day, time);
        }

        /// <summary>
        /// 열 수 있는 주소(http·https·mailto). 'www.' 처럼 앞이 빠졌으면 https:// 를 붙인다. 주소가 아니면 null.
        /// </summary>
        public static string ToOpenableUrl(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            string url = text.Trim();
            if (url.IndexOf(' ') >= 0)
            {
                return null;
            }

            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }

            return url.IndexOf('.') > 0 && url.IndexOf("://", StringComparison.Ordinal) < 0 ? "https://" + url : null;
        }

        #endregion
    }
}
