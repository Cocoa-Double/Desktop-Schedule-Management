using System.Collections.Generic;
using DesktopSchedule.Core.Notification;

namespace DesktopSchedule.Tests.Notification
{
    //== 테스트용 소스. Fetch는 sinceId보다 큰 Id만 돌려준다
    internal sealed class FakeNotificationSource : INotificationSource
    {
        #region Fields

        private readonly List<NotificationItem> _pending = new List<NotificationItem>();

        #endregion

        #region Properties

        public bool IsAvailable { get; set; } = true;

        public long LastRequestedSinceId { get; private set; } = -1;

        #endregion

        #region Public API

        public void Push(NotificationItem item)
        {
            _pending.Add(item);
        }

        public int Fetch(long sinceId, List<NotificationItem> results)
        {
            LastRequestedSinceId = sinceId;

            int count = 0;
            for (int i = 0; i < _pending.Count; i++)
            {
                if (_pending[i].Id > sinceId)
                {
                    results.Add(_pending[i]);
                    count++;
                }
            }

            return count;
        }

        #endregion
    }
}
