using System;

namespace DesktopSchedule.Core.Focus
{
    /// <summary>
    /// 집중 타이머 설정. 저장 직렬화를 위해 필드는 public 으로 둔다.
    /// </summary>
    [Serializable]
    public sealed class FocusSettings
    {
        #region Constants

        public const int MinMinutes = 1;
        public const int MaxMinutes = 180;

        #endregion

        #region Fields

        public int FocusMinutes = 25;

        public int ShortBreakMinutes = 5;

        public int LongBreakMinutes = 15;

        //== 집중을 이만큼 마칠 때마다 긴 휴식. 0 이하면 긴 휴식 없음
        public int LongBreakEvery = 4;

        //== 집중이 끝나면 휴식을 바로 시작할지. 끄면 휴식 시작을 누를 때까지 기다린다
        public bool AutoStartBreak = true;

        //== 휴식이 끝나면 다음 집중을 바로 시작할지. 끄면 집중 시작을 누를 때까지 기다린다
        public bool AutoStartFocus;

        #endregion

        #region Public API

        /// <summary>범위를 벗어난 값을 고친다(1~180분). 저장 파일을 손으로 고쳤을 때를 대비한다.</summary>
        public void Clamp()
        {
            FocusMinutes = ClampMinutes(FocusMinutes);
            ShortBreakMinutes = ClampMinutes(ShortBreakMinutes);
            LongBreakMinutes = ClampMinutes(LongBreakMinutes);
            LongBreakEvery = Math.Max(0, LongBreakEvery);
        }

        public FocusSettings Clone()
        {
            return (FocusSettings)MemberwiseClone();
        }

        public TimeSpan GetDuration(FocusPhase phase)
        {
            switch (phase)
            {
                case FocusPhase.Focus:
                    return TimeSpan.FromMinutes(FocusMinutes);
                case FocusPhase.ShortBreak:
                    return TimeSpan.FromMinutes(ShortBreakMinutes);
                case FocusPhase.LongBreak:
                    return TimeSpan.FromMinutes(LongBreakMinutes);
                default:
                    return TimeSpan.Zero;
            }
        }

        #endregion

        #region Private Helpers

        private static int ClampMinutes(int minutes)
        {
            return Math.Min(MaxMinutes, Math.Max(MinMinutes, minutes));
        }

        #endregion
    }
}
