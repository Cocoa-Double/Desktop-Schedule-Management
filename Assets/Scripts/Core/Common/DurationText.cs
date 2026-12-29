using System;

namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 남은 시간·간격을 '5분', '2시간 10분', '3일' 같은 글로 만듭니다. 데스크톱과 모바일 화면이 같은 글을 쓰도록 한곳에 둡니다.
    /// </summary>
    /// <remarks>
    /// 글은 UI.csv 의 duration.minutes / duration.hours / duration.hours_minutes / duration.days 키를 씁니다.
    /// </remarks>
    public static class DurationText
    {
        #region Public Methods

        /// <summary>
        /// 남은 시간. 1시간 안이면 'n분', 넘으면 'n시간 (m분)'. isUsingDays 이면 하루가 넘을 때 'n일'(내림).
        /// 1분보다 짧아도 '1분'으로 올려 말한다.
        /// </summary>
        public static string FormatRemaining(TimeSpan span, bool isUsingDays = false)
        {
            int minutes = Math.Max(1, (int)Math.Ceiling(span.TotalMinutes));
            if (isUsingDays && minutes >= 24 * 60)
            {
                return Texts.Format("duration.days", (int)Math.Floor(span.TotalDays));
            }

            return FormatHoursMinutes(minutes);
        }

        /// <summary>
        /// 알람을 얼마나 먼저 울릴지 같은 간격. 하루가 넘으면 반올림한 날 수, 딱 떨어지는 시간이면 'n시간', 아니면 'n분'.
        /// </summary>
        public static string FormatLead(int minutes)
        {
            if (minutes >= 24 * 60)
            {
                return Texts.Format("duration.days", (int)Math.Round(minutes / (24.0 * 60.0)));
            }

            if (minutes >= 60 && minutes % 60 == 0)
            {
                return Texts.Format("duration.hours", minutes / 60);
            }

            return Texts.Format("duration.minutes", minutes);
        }

        /// <summary>'n분', 60분 이상이면 'n시간' 또는 'n시간 m분'.</summary>
        public static string FormatHoursMinutes(int minutes)
        {
            if (minutes < 60)
            {
                return Texts.Format("duration.minutes", minutes);
            }

            int hours = minutes / 60;
            int rest = minutes % 60;
            return rest == 0 ? Texts.Format("duration.hours", hours) : Texts.Format("duration.hours_minutes", hours, rest);
        }

        #endregion
    }
}
