namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 일정 반복 규칙. 저장 파일에 숫자로 남으므로 값은 바꾸지 않는다.
    /// </summary>
    public enum ScheduleRepeat
    {
        //== 한 번
        None = 0,

        //== 매일
        Daily = 1,

        //== 월~금
        Weekdays = 2,

        //== 매주 같은 요일
        Weekly = 3,

        //== 매월 같은 날. 그 날이 없는 달(31일 등)은 건너뛴다
        Monthly = 4,

        //== 매년 같은 날. 2월 29일은 윤년에만
        Yearly = 5
    }
}
