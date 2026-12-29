namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 알림을 보낸 앱 분류. 캐릭터 반응과 필터링 기준으로 쓴다.
    /// </summary>
    /// <remarks>저장된 값과 맞도록 숫자는 바꾸지 않는다. 새 앱은 뒤에 붙인다.</remarks>
    public enum NotificationApp
    {
        //== 미분류 (식별 실패 또는 미지정)
        Default = 0,
        Slack = 1,
        KakaoTalk = 2,
        //== 분류 대상이 아닌 그 외 앱
        Etc = 3,
        Telegram = 4,
        Line = 5,
        Discord = 6,
        Teams = 7,
        WhatsApp = 8,
        KakaoWork = 9,
        NaverWorks = 10,
        Jandi = 11,
        //== Claude 데스크톱 앱(작업 끝남 등). 메신저는 아니지만 따로 묶어 켜고 끈다
        Claude = 12,
    }
}
