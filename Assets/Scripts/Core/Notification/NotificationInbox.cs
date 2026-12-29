using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 수집된 알림을 보관하는 받은 편지함. 중복 제거, 최신순 정렬, 앱별 안 읽은 수 집계, 용량 제한을 담당한다.
    /// </summary>
    /// <remarks>
    /// 이벤트는 C# event로만 발행한다. EventBus 연결은 App 레이어가 맡는다.
    /// </remarks>
    public sealed class NotificationInbox
    {
        #region Constants

        public const int DefaultCapacity = 200;

        #endregion

        #region Fields

        //== 최신순 (ArrivedAt 내림차순, 같으면 Id 내림차순)
        private readonly List<NotificationItem> _items = new List<NotificationItem>();

        private readonly Dictionary<long, NotificationItem> _itemById = new Dictionary<long, NotificationItem>();

        private readonly List<NotificationItem> _fetchBuffer = new List<NotificationItem>();

        private readonly HashSet<long> _activeBuffer = new HashSet<long>();

        //== 지난 실행에서 읽은 알림(Id → 도착 시각 Ticks). 같은 알림이 다시 들어오면 읽음으로 넣는다
        private readonly Dictionary<long, long> _restoredRead = new Dictionary<long, long>();

        private readonly int _capacity;

        private long _lastId;

        #endregion

        #region Events

        //== 새 알림이 들어왔을 때 (중복은 발행하지 않음)
        public event Action<NotificationItem> NotificationAdded;

        //== 알림이 읽음 처리됐을 때
        public event Action<NotificationItem> NotificationRead;

        //== 용량 초과로 알림이 밀려났을 때
        public event Action<NotificationItem> NotificationRemoved;

        #endregion

        #region Properties

        public int Count
        {
            get { return _items.Count; }
        }

        public int Capacity
        {
            get { return _capacity; }
        }

        //== 지금까지 받은 가장 큰 Id. INotificationSource.Fetch의 sinceId로 쓴다
        public long LastId
        {
            get { return _lastId; }
        }

        public IReadOnlyList<NotificationItem> Items
        {
            get { return _items; }
        }

        #endregion

        #region Initialization

        public NotificationInbox(int capacity = DefaultCapacity)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "capacity는 1 이상이어야 한다.");
            }

            _capacity = capacity;
        }

        #endregion

        #region Public API - Ingest

        /// <summary>
        /// 소스에서 LastId 이후 알림을 가져와 추가하고, 실제로 추가된 개수를 반환한다.
        /// </summary>
        public int Pull(INotificationSource source)
        {
            if (source == null || source.IsAvailable == false)
            {
                return 0;
            }

            _fetchBuffer.Clear();
            source.Fetch(_lastId, _fetchBuffer);

            int added = AddRange(_fetchBuffer);
            _fetchBuffer.Clear();
            return added;
        }

        /// <summary>
        /// 알림을 추가한다. 이미 있는 Id면 무시하고 false를 반환한다.
        /// </summary>
        public bool Add(NotificationItem item)
        {
            if (item == null || _itemById.ContainsKey(item.Id))
            {
                return false;
            }

            //== 지난 실행에서 읽은 알림이면 읽음으로 넣는다(Id 가 다시 쓰였을 수 있어 도착 시각까지 맞아야 함)
            if (item.IsRead == false && _restoredRead.TryGetValue(item.Id, out long arrivedTicks) && arrivedTicks == item.ArrivedAt.Ticks)
            {
                item.MarkRead();
            }

            _itemById.Add(item.Id, item);
            _items.Insert(FindInsertIndex(item), item);

            if (item.Id > _lastId)
            {
                _lastId = item.Id;
            }

            NotificationAdded?.Invoke(item);
            TrimToCapacity();
            return true;
        }

        public int AddRange(IReadOnlyList<NotificationItem> items)
        {
            if (items == null)
            {
                return 0;
            }

            int added = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (Add(items[i]))
                {
                    added++;
                }
            }

            return added;
        }

        /// <summary>
        /// 플랫폼에서 사라진(알림 센터에서 지웠거나 앱이 읽음 처리한) 알림을 읽음으로 바꾸고, 바꾼 개수를 반환한다.
        /// 안 읽은 알림이 없거나 소스가 확인할 수 없으면 아무것도 하지 않는다.
        /// Id 가 음수인 알림(메신저 창 신호로 만든 것, WindowSignalTracker)은 소스에 없으므로 건드리지 않는다.
        /// </summary>
        public int SyncRead(INotificationSource source)
        {
            if (source == null || source.IsAvailable == false)
            {
                return 0;
            }

            long minUnreadId = long.MaxValue;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].IsRead == false && _items[i].Id >= 0 && _items[i].Id < minUnreadId)
                {
                    minUnreadId = _items[i].Id;
                }
            }

            if (minUnreadId == long.MaxValue)
            {
                return 0;
            }

            _activeBuffer.Clear();
            if (source.CollectActiveIds(minUnreadId, _activeBuffer) == false)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                NotificationItem item = _items[i];
                if (item.IsRead || item.Id < 0 || _activeBuffer.Contains(item.Id))
                {
                    continue;
                }

                item.MarkRead();
                NotificationRead?.Invoke(item);
                count++;
            }

            _activeBuffer.Clear();
            return count;
        }

        #endregion

        #region Public API - Persist

        /// <summary>지난 실행의 읽음 표시를 넣는다. 그 뒤 들어오는 같은 알림은 읽음으로 추가된다. 이미 받은 알림에도 바로 적용한다.</summary>
        public void RestoreRead(NotificationReadState state)
        {
            _restoredRead.Clear();
            if (state?.Ids == null || state.ArrivedTicks == null)
            {
                return;
            }

            int count = Math.Min(state.Ids.Count, state.ArrivedTicks.Count);
            for (int i = 0; i < count; i++)
            {
                _restoredRead[state.Ids[i]] = state.ArrivedTicks[i];
            }

            for (int i = 0; i < _items.Count; i++)
            {
                NotificationItem item = _items[i];
                if (item.IsRead == false && _restoredRead.TryGetValue(item.Id, out long ticks) && ticks == item.ArrivedAt.Ticks)
                {
                    item.MarkRead();
                }
            }
        }

        /// <summary>지금 편지함의 읽은 알림을 저장용으로 담는다.</summary>
        public NotificationReadState CaptureRead()
        {
            NotificationReadState state = new NotificationReadState();
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].IsRead)
                {
                    state.Ids.Add(_items[i].Id);
                    state.ArrivedTicks.Add(_items[i].ArrivedAt.Ticks);
                }
            }

            return state;
        }

        #endregion

        #region Public API - Read

        public bool TryGet(long id, out NotificationItem item)
        {
            return _itemById.TryGetValue(id, out item);
        }

        public int GetUnreadCount()
        {
            int count = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].IsRead == false)
                {
                    count++;
                }
            }

            return count;
        }

        public int GetUnreadCount(NotificationApp app)
        {
            int count = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].App == app && _items[i].IsRead == false)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// 해당 앱의 알림을 최신순으로 results에 채운다. unreadOnly면 안 읽은 것만.
        /// </summary>
        public int GetItems(NotificationApp app, List<NotificationItem> results, bool unreadOnly = false)
        {
            int count = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                NotificationItem item = _items[i];
                if (item.App != app || (unreadOnly && item.IsRead))
                {
                    continue;
                }

                results.Add(item);
                count++;
            }

            return count;
        }

        #endregion

        #region Public API - Mark

        public bool MarkRead(long id)
        {
            if (_itemById.TryGetValue(id, out NotificationItem item) == false || item.IsRead)
            {
                return false;
            }

            item.MarkRead();
            NotificationRead?.Invoke(item);
            return true;
        }

        public int MarkAllRead(NotificationApp app)
        {
            int count = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                NotificationItem item = _items[i];
                if (item.App != app || item.IsRead)
                {
                    continue;
                }

                item.MarkRead();
                NotificationRead?.Invoke(item);
                count++;
            }

            return count;
        }

        public int MarkAllRead()
        {
            int count = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                NotificationItem item = _items[i];
                if (item.IsRead)
                {
                    continue;
                }

                item.MarkRead();
                NotificationRead?.Invoke(item);
                count++;
            }

            return count;
        }

        //== 보관 목록만 비운다. LastId는 유지해서 같은 알림을 다시 가져오지 않게 한다
        public void Clear()
        {
            _items.Clear();
            _itemById.Clear();
        }

        #endregion

        #region Private Helpers

        private int FindInsertIndex(NotificationItem item)
        {
            //== 대부분 최신 알림이 들어오므로 앞에서부터 찾는다
            for (int i = 0; i < _items.Count; i++)
            {
                if (IsNewer(item, _items[i]))
                {
                    return i;
                }
            }

            return _items.Count;
        }

        private static bool IsNewer(NotificationItem a, NotificationItem b)
        {
            if (a.ArrivedAt != b.ArrivedAt)
            {
                return a.ArrivedAt > b.ArrivedAt;
            }

            return a.Id > b.Id;
        }

        //== 용량 초과 시 읽은 알림 중 가장 오래된 것부터, 없으면 전체에서 가장 오래된 것부터 밀어낸다
        private void TrimToCapacity()
        {
            while (_items.Count > _capacity)
            {
                int removeIndex = _items.Count - 1;
                for (int i = _items.Count - 1; i >= 0; i--)
                {
                    if (_items[i].IsRead)
                    {
                        removeIndex = i;
                        break;
                    }
                }

                NotificationItem removed = _items[removeIndex];
                _items.RemoveAt(removeIndex);
                _itemById.Remove(removed.Id);
                NotificationRemoved?.Invoke(removed);
            }
        }

        #endregion
    }
}
