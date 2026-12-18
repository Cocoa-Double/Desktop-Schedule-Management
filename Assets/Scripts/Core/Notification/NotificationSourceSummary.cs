namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 알림 진단용: Windows 에 알림 앱으로 등록된 앱 하나와, 지금 알림 센터에 남아 있는 그 앱의 토스트 수.
    /// </summary>
    /// <remarks>보여 주기만 하고 저장하지 않는다(사용 기록을 남기지 않는 원칙).</remarks>
    public readonly struct NotificationSourceSummary
    {
        public NotificationSourceSummary(string appId, NotificationApp app, int toastCount)
        {
            AppId = appId;
            App = app;
            ToastCount = toastCount;
        }

        /// <summary>앱 식별자(AUMID).</summary>
        public string AppId { get; }

        public NotificationApp App { get; }

        public int ToastCount { get; }
    }
}
