using System;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 플랫폼 알림 하나를 내부 모델로 옮긴 것. 수집 방식(WinRT 리스너, wpndatabase 등)과 무관하다.
    /// </summary>
    public sealed class NotificationItem
    {
        #region Properties

        //== 수집 소스 안에서 단조 증가하는 ID (중복 제거와 증분 수집 기준)
        public long Id { get; }

        //== 원본 앱 식별자 (AUMID 등)
        public string SourceAppId { get; }

        public NotificationApp App { get; }

        public string Title { get; }

        public string Body { get; }

        public DateTime ArrivedAt { get; }

        public bool IsRead { get; private set; }

        #endregion

        #region Initialization

        public NotificationItem(long id, string sourceAppId, NotificationApp app, string title, string body, DateTime arrivedAt)
        {
            Id = id;
            SourceAppId = sourceAppId ?? string.Empty;
            App = app;
            Title = title ?? string.Empty;
            Body = body ?? string.Empty;
            ArrivedAt = arrivedAt;
        }

        #endregion

        #region Public API

        public void MarkRead()
        {
            IsRead = true;
        }

        #endregion
    }
}
