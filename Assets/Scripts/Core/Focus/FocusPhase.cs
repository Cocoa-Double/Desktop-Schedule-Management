namespace DesktopSchedule.Core.Focus
{
    /// <summary>
    /// 집중 타이머의 단계.
    /// </summary>
    public enum FocusPhase
    {
        //== 타이머가 돌지 않음. 다음에 시작할 단계는 FocusTimer.NextPhase
        Idle = 0,

        //== 집중
        Focus = 1,

        //== 짧은 휴식
        ShortBreak = 2,

        //== 긴 휴식
        LongBreak = 3
    }
}
