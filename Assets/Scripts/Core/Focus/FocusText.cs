using System;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Core.Focus
{
    /// <summary>
    /// 집중 타이머를 화면·메뉴에 보일 때 쓰는 글. 단계 이름은 현재 언어(Texts)로 돌려준다.
    /// </summary>
    public static class FocusText
    {
        #region Public API

        /// <summary>단계 이름. 예: "집중", "짧은 휴식".</summary>
        public static string GetPhaseLabel(FocusPhase phase)
        {
            switch (phase)
            {
                case FocusPhase.Focus:
                    return Texts.Get("focus.phase.focus");
                case FocusPhase.ShortBreak:
                    return Texts.Get("focus.phase.short_break");
                case FocusPhase.LongBreak:
                    return Texts.Get("focus.phase.long_break");
                default:
                    return Texts.Get("focus.phase.idle");
            }
        }

        /// <summary>남은 시간. 예: "24:59", 1시간 이상이면 "1:02:03". 59.4초는 "01:00" 처럼 올려 보인다.</summary>
        public static string FormatRemaining(TimeSpan remaining)
        {
            long totalSeconds = Math.Max(0L, (long)Math.Ceiling(remaining.TotalSeconds));
            long hours = totalSeconds / 3600;
            long minutes = totalSeconds / 60 % 60;
            long seconds = totalSeconds % 60;
            return hours > 0 ? $"{hours}:{minutes:00}:{seconds:00}" : $"{minutes:00}:{seconds:00}";
        }

        #endregion
    }
}
