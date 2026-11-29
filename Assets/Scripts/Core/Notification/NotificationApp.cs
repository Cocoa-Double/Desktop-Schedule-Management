namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 알림을 보낸 앱 분류. 캐릭터 반응과 필터링 기준으로 쓴다.
    /// </summary>
    public enum NotificationApp
    {
        //== 미분류 (식별 실패 또는 미지정)
        Default = 0,
        Slack = 1,
        KakaoTalk = 2,
        //== 분류 대상이 아닌 그 외 앱
        Etc = 3,
    }
}
