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

        //== false 면 CollectActiveIds 가 확인할 수 없다고 답한다
        public bool CanCollectActive { get; set; } = true;

        public long LastRequestedSinceId { get; private set; } = -1;

        #endregion

        #region Public API

        public void Push(NotificationItem item)
        {
            _pending.Add(item);
        }

        //== 알림 센터에서 지워진 것처럼 만든다
        public void Dismiss(long id)
        {
            _pending.RemoveAll(item => item.Id == id);
        }

        public bool CollectActiveIds(long fromId, ICollection<long> results)
        {
            if (CanCollectActive == false)
            {
                return false;
            }

            for (int i = 0; i < _pending.Count; i++)
            {
                if (_pending[i].Id >= fromId)
                {
                    results.Add(_pending[i].Id);
                }
            }

            return true;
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
