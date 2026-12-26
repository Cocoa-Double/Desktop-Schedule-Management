using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Sync;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 메모리에 들고 있는 일정 목록. Id 발급, 시작 시각 순 정렬, 구간 조회, 수정 시각 기록을 맡는다.
    /// </summary>
    /// <remarks>
    /// 저장은 하지 않는다. 파일 저장소(JsonScheduleRepository)가 이 클래스를 감싸 Changed 때마다 SaveData 를 기록한다.
    /// Upsert 는 넘겨받은 일정의 복사본을 보관하므로, 호출한 쪽이 그 객체를 계속 고쳐도 목록은 바뀌지 않는다.
    /// 넘겨받은 객체에도 발급된 Id 와 수정 시각을 적어 준다.
    /// 구글에 올린 일정을 지우면 구글 일정 ID 를 PendingGoogleDeleteIds 에 남겨, 다음 연동 때 구글에서도 지우게 한다. 공유 캘린더도 같은 방식(PendingSharedDeleteIds).
    /// 일정마다 전역 ID(SyncId)를 두고, 지우면 지운 표시(Deleted)를 남긴다. 다른 기기와 합친 결과는 ApplySync 로 반영한다.
    /// </remarks>
    public sealed class ScheduleBook : IScheduleRepository
    {
        #region Fields

        private readonly IClock _clock;
        private ScheduleSaveData _data;

        #endregion

        #region Events

        public event Action Changed;

        #endregion

        #region Properties

        /// <summary>저장할 내용. 목록이 바뀌면 같은 객체의 내용이 바뀐다.</summary>
        public ScheduleSaveData SaveData
        {
            get { return _data; }
        }

        public IReadOnlyList<string> PendingGoogleDeleteIds
        {
            get { return _data.PendingGoogleDeleteIds; }
        }

        public IReadOnlyList<string> PendingSharedDeleteIds
        {
            get { return _data.PendingSharedDeleteIds; }
        }

        #endregion

        #region Initialization

        public ScheduleBook(IClock clock, ScheduleSaveData data = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Load(data);
        }

        #endregion

        #region Public API

        /// <summary>
        /// 저장된 내용으로 목록을 바꾼다. null 항목은 버리고, 정렬하고, 다음 Id 가 기존 Id 와 겹치지 않게 맞춘다. Changed 는 보내지 않는다.
        /// </summary>
        public void Load(ScheduleSaveData data)
        {
            _data = data ?? new ScheduleSaveData();
            if (_data.Entries == null)
            {
                _data.Entries = new List<ScheduleEntry>();
            }

            if (_data.PendingGoogleDeleteIds == null)
            {
                _data.PendingGoogleDeleteIds = new List<string>();
            }

            if (_data.PendingSharedDeleteIds == null)
            {
                _data.PendingSharedDeleteIds = new List<string>();
            }

            if (_data.Deleted == null)
            {
                _data.Deleted = new List<SyncTombstone>();
            }

            _data.Entries.RemoveAll(entry => entry == null);
            SyncIds.CleanTombstones(_data.Deleted, (_clock.Now - SyncMerge.TombstoneLifetime).Ticks);

            long maxId = 0;
            for (int i = 0; i < _data.Entries.Count; i++)
            {
                ScheduleEntry entry = _data.Entries[i];
                maxId = Math.Max(maxId, entry.Id);

                //== 동기화 전에 만든 일정에도 전역 ID 를 준다(다음 저장 때 기록됨)
                if (string.IsNullOrEmpty(entry.SyncId))
                {
                    entry.SyncId = SyncIds.NewItemId();
                }
            }

            _data.NextId = Math.Max(Math.Max(_data.NextId, 1), maxId + 1);
            _data.Entries.Sort(Compare);
        }

        public IReadOnlyList<ScheduleEntry> GetAll()
        {
            return _data.Entries;
        }

        public IReadOnlyList<ScheduleEntry> GetRange(DateTime from, DateTime to)
        {
            List<ScheduleEntry> result = new List<ScheduleEntry>();
            long fromTicks = from.Ticks;
            long toTicks = to.Ticks;
            List<ScheduleEntry> entries = _data.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                ScheduleEntry entry = entries[i];

                //== 시작 순이라 구간 끝 이후에 시작하는 일정부터는 볼 필요가 없다
                if (entry.StartTicks >= toTicks)
                {
                    break;
                }

                if (Overlaps(entry, fromTicks, toTicks))
                {
                    result.Add(entry);
                }
            }

            return result;
        }

        public bool TryGet(long id, out ScheduleEntry entry)
        {
            int index = IndexOf(id);
            entry = index >= 0 ? _data.Entries[index] : null;
            return index >= 0;
        }

        public long Upsert(ScheduleEntry entry)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            if (entry.Id <= 0)
            {
                entry.Id = _data.NextId;
            }

            _data.NextId = Math.Max(_data.NextId, entry.Id + 1);

            int index = IndexOf(entry.Id);
            long previousTicks = Math.Max(entry.UpdatedTicks, index >= 0 ? _data.Entries[index].UpdatedTicks : 0);

            //== 같은 틱에 두 번 고쳐도 수정 시각이 바뀌어야 구글에 올릴 대상으로 잡힌다
            entry.UpdatedTicks = Math.Max(_clock.Now.Ticks, previousTicks + 1);

            //== 전역 ID 는 한 번 정하면 바꾸지 않는다. 넘겨받은 복사본에 없으면 지금 것을, 처음이면 새로 만든다
            if (string.IsNullOrEmpty(entry.SyncId))
            {
                entry.SyncId = index >= 0 && string.IsNullOrEmpty(_data.Entries[index].SyncId) == false ? _data.Entries[index].SyncId : SyncIds.NewItemId();
            }

            //== 다른 항목을 복사해 만든 새 항목은 전역 ID 까지 복사돼 온다. 같은 ID 가 둘이면 합칠 때 하나로 뭉치므로 새로 준다
            if (IsSyncIdTaken(entry.SyncId, entry.Id))
            {
                entry.SyncId = SyncIds.NewItemId();
            }

            ScheduleEntry stored = entry.Clone();
            if (index >= 0)
            {
                _data.Entries[index] = stored;
            }
            else
            {
                _data.Entries.Add(stored);
            }

            _data.Entries.Sort(Compare);
            Changed?.Invoke();
            return entry.Id;
        }

        public bool Remove(long id)
        {
            int index = IndexOf(id);
            if (index < 0)
            {
                return false;
            }

            ScheduleEntry removed = _data.Entries[index];
            _data.Entries.RemoveAt(index);

            //== 다른 기기에서도 지워지도록 표시를 남긴다(마지막 수정보다 늦은 시각)
            SyncIds.AddTombstone(_data.Deleted, removed.SyncId, Math.Max(_clock.Now.Ticks, removed.UpdatedTicks));

            //== 구글·공유 캘린더에 올라가 있던 일정은 다음에 올릴 때 거기서도 지운다
            QueueCalendarDeletes(removed);
            Changed?.Invoke();
            return true;
        }

        public bool MarkGooglePushed(long id, string googleEventId, long pushedUpdatedTicks)
        {
            int index = IndexOf(id);
            if (index < 0 || string.IsNullOrEmpty(googleEventId))
            {
                return false;
            }

            ScheduleEntry entry = _data.Entries[index];
            entry.GoogleEventId = googleEventId;
            entry.GoogleSyncedTicks = pushedUpdatedTicks;
            Changed?.Invoke();
            return true;
        }

        public bool MarkGoogleDeleted(string googleEventId)
        {
            if (_data.PendingGoogleDeleteIds.Remove(googleEventId) == false)
            {
                return false;
            }

            Changed?.Invoke();
            return true;
        }

        public bool MarkSharedPushed(long id, string sharedEventId, long pushedUpdatedTicks)
        {
            int index = IndexOf(id);
            if (index < 0)
            {
                return false;
            }

            ScheduleEntry entry = _data.Entries[index];
            entry.SharedEventId = string.IsNullOrEmpty(sharedEventId) ? null : sharedEventId;
            entry.SharedSyncedTicks = entry.SharedEventId == null ? 0 : pushedUpdatedTicks;
            Changed?.Invoke();
            return true;
        }

        public bool MarkSharedDeleted(string sharedEventId)
        {
            if (_data.PendingSharedDeleteIds.Remove(sharedEventId) == false)
            {
                return false;
            }

            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// 다른 기기와 합친 결과(SyncMerge)를 반영한다. 로컬 Id·구글 연동 정보는 지키고 수정 시각은 그대로 둔다.
        /// 동기화로 지운 일정이 구글·공유 캘린더에 올라가 있었으면 삭제 대기에 넣는다. 바뀐 일정 수를 돌려주고, 무엇이든 바뀌었으면 Changed 를 한 번 보낸다.
        /// </summary>
        public int ApplySync(IReadOnlyList<ScheduleEntry> merged, IReadOnlyList<SyncTombstone> deleted)
        {
            List<ScheduleEntry> removed = new List<ScheduleEntry>();
            long nextId = _data.NextId;
            int changes = SyncApply.Apply(_data.Entries, merged, deleted, Access, ref nextId, removed);
            _data.NextId = nextId;
            for (int i = 0; i < removed.Count; i++)
            {
                QueueCalendarDeletes(removed[i]);
            }

            bool isTombstoneChanged = SyncApply.ReplaceTombstones(_data.Deleted, deleted);
            if (changes > 0 || isTombstoneChanged)
            {
                _data.Entries.Sort(Compare);
                Changed?.Invoke();
            }

            return changes;
        }

        #endregion

        #region Private Helpers

        //== 다른 기기 복사본에 구글·공유 캘린더 정보가 없으면(그 기기가 올린 적 없음) 이 기기의 것을 지킨다
        private static readonly SyncApply.Access<ScheduleEntry> Access = new SyncApply.Access<ScheduleEntry>
        {
            GetSyncId = e => e.SyncId,
            GetUpdatedTicks = e => e.UpdatedTicks,
            GetId = e => e.Id,
            SetId = (e, id) => e.Id = id,
            Clone = e => e.Clone(),
            KeepLocal = (incoming, local) =>
            {
                if (string.IsNullOrEmpty(incoming.GoogleEventId) && string.IsNullOrEmpty(local.GoogleEventId) == false)
                {
                    incoming.GoogleEventId = local.GoogleEventId;
                    incoming.GoogleSyncedTicks = local.GoogleSyncedTicks;
                }

                if (string.IsNullOrEmpty(incoming.SharedEventId) && string.IsNullOrEmpty(local.SharedEventId) == false)
                {
                    incoming.SharedEventId = local.SharedEventId;
                    incoming.SharedSyncedTicks = local.SharedSyncedTicks;
                }
            }
        };

        private void QueueCalendarDeletes(ScheduleEntry removed)
        {
            if (removed.HasGoogleEvent && _data.PendingGoogleDeleteIds.Contains(removed.GoogleEventId) == false)
            {
                _data.PendingGoogleDeleteIds.Add(removed.GoogleEventId);
            }

            if (removed.HasSharedEvent && _data.PendingSharedDeleteIds.Contains(removed.SharedEventId) == false)
            {
                _data.PendingSharedDeleteIds.Add(removed.SharedEventId);
            }
        }

        private bool IsSyncIdTaken(string syncId, long id)
        {
            List<ScheduleEntry> entries = _data.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Id != id && entries[i].SyncId == syncId)
                {
                    return true;
                }
            }

            return false;
        }

        private int IndexOf(long id)
        {
            List<ScheduleEntry> entries = _data.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        //== 끝이 시작보다 앞서거나 같으면 시작 시점 하나로 본다
        private static bool Overlaps(ScheduleEntry entry, long fromTicks, long toTicks)
        {
            long start = entry.StartTicks;
            long end = Math.Max(entry.EndTicks, start);
            if (end == start)
            {
                return start >= fromTicks && start < toTicks;
            }

            return start < toTicks && end > fromTicks;
        }

        private static int Compare(ScheduleEntry a, ScheduleEntry b)
        {
            int byStart = a.StartTicks.CompareTo(b.StartTicks);
            return byStart != 0 ? byStart : a.Id.CompareTo(b.Id);
        }

        #endregion
    }
}
