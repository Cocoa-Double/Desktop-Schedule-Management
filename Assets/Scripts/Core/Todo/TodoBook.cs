using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Sync;

namespace DesktopSchedule.Core.Todo
{
    /// <summary>
    /// 메모리에 들고 있는 할 일 목록. Id 발급, 정렬, 끝낸 시각 기록을 맡는다. 저장은 파일 저장소가 감싸서 한다.
    /// </summary>
    /// <remarks>
    /// Upsert 는 복사본을 보관하므로 호출한 쪽이 넘긴 객체를 계속 고쳐도 목록은 바뀌지 않는다. 넘긴 객체에도 Id 와 시각을 적어 준다.
    /// </remarks>
    public sealed class TodoBook : ITodoRepository
    {
        #region Fields

        private readonly IClock _clock;
        private TodoSaveData _data;

        #endregion

        #region Events

        public event Action Changed;

        #endregion

        #region Properties

        public TodoSaveData SaveData
        {
            get { return _data; }
        }

        public int RemainingCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _data.Entries.Count; i++)
                {
                    if (_data.Entries[i].IsDone == false)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        #endregion

        #region Initialization

        public TodoBook(IClock clock, TodoSaveData data = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Load(data);
        }

        #endregion

        #region Public API

        /// <summary>저장된 내용으로 바꾼다. null 항목은 버리고 정렬하며 다음 Id 를 맞춘다. Changed 는 보내지 않는다.</summary>
        public void Load(TodoSaveData data)
        {
            _data = data ?? new TodoSaveData();
            if (_data.Entries == null)
            {
                _data.Entries = new List<TodoEntry>();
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
                TodoEntry entry = _data.Entries[i];
                maxId = Math.Max(maxId, entry.Id);

                //== 동기화 전에 만든 할 일에도 전역 ID 를 준다(다음 저장 때 기록됨)
                if (string.IsNullOrEmpty(entry.SyncId))
                {
                    entry.SyncId = SyncIds.NewItemId();
                }
            }

            _data.NextId = Math.Max(Math.Max(_data.NextId, 1), maxId + 1);
            _data.Entries.Sort(Compare);
        }

        public IReadOnlyList<TodoEntry> GetAll()
        {
            return _data.Entries;
        }

        public bool TryGet(long id, out TodoEntry entry)
        {
            int index = IndexOf(id);
            entry = index >= 0 ? _data.Entries[index] : null;
            return index >= 0;
        }

        public long Upsert(TodoEntry entry)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            long now = _clock.Now.Ticks;
            if (entry.Id <= 0)
            {
                entry.Id = _data.NextId;
            }

            _data.NextId = Math.Max(_data.NextId, entry.Id + 1);
            if (entry.CreatedTicks <= 0)
            {
                entry.CreatedTicks = now;
            }

            if (entry.IsDone && entry.DoneTicks <= 0)
            {
                entry.DoneTicks = now;
            }
            else if (entry.IsDone == false)
            {
                entry.DoneTicks = 0;
                entry.IsArchived = false;
            }

            entry.Text = entry.Text != null ? entry.Text.Trim() : string.Empty;
            entry.UpdatedTicks = now;

            int index = IndexOf(entry.Id);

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

            TodoEntry stored = entry.Clone();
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

            TodoEntry removed = _data.Entries[index];
            _data.Entries.RemoveAt(index);

            //== 다른 기기에서도 지워지도록 표시를 남긴다(마지막 수정보다 늦은 시각)
            SyncIds.AddTombstone(_data.Deleted, removed.SyncId, Math.Max(_clock.Now.Ticks, removed.UpdatedTicks));
            Changed?.Invoke();
            return true;
        }

        public int RemoveDone()
        {
            long now = _clock.Now.Ticks;
            for (int i = 0; i < _data.Entries.Count; i++)
            {
                TodoEntry entry = _data.Entries[i];
                if (entry.IsDone)
                {
                    SyncIds.AddTombstone(_data.Deleted, entry.SyncId, Math.Max(now, entry.UpdatedTicks));
                }
            }

            int removed = _data.Entries.RemoveAll(entry => entry.IsDone);
            if (removed > 0)
            {
                Changed?.Invoke();
            }

            return removed;
        }

        public int ArchiveDone()
        {
            long now = _clock.Now.Ticks;
            int archived = 0;
            for (int i = 0; i < _data.Entries.Count; i++)
            {
                TodoEntry entry = _data.Entries[i];
                if (entry.IsDone == false || entry.IsArchived)
                {
                    continue;
                }

                entry.IsArchived = true;
                entry.UpdatedTicks = now;
                archived++;
            }

            if (archived > 0)
            {
                Changed?.Invoke();
            }

            return archived;
        }

        /// <summary>
        /// 다른 기기와 합친 결과(SyncMerge)를 반영한다. 로컬 Id 는 지키고 수정 시각은 그대로 둔다.
        /// 바뀐 할 일 수를 돌려주고, 무엇이든 바뀌었으면 Changed 를 한 번 보낸다.
        /// </summary>
        public int ApplySync(IReadOnlyList<TodoEntry> merged, IReadOnlyList<SyncTombstone> deleted)
        {
            long nextId = _data.NextId;
            int changes = SyncApply.Apply(_data.Entries, merged, deleted, Access, ref nextId);
            _data.NextId = nextId;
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

        private static readonly SyncApply.Access<TodoEntry> Access = new SyncApply.Access<TodoEntry>
        {
            GetSyncId = e => e.SyncId,
            GetUpdatedTicks = e => e.UpdatedTicks,
            GetId = e => e.Id,
            SetId = (e, id) => e.Id = id,
            Clone = e => e.Clone()
        };

        private bool IsSyncIdTaken(string syncId, long id)
        {
            List<TodoEntry> entries = _data.Entries;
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
            for (int i = 0; i < _data.Entries.Count; i++)
            {
                if (_data.Entries[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        //== 안 끝낸 것 먼저(기한 빠른 순, 기한 없는 것은 뒤, 같으면 만든 순), 끝낸 것은 최근에 끝낸 순
        private static int Compare(TodoEntry a, TodoEntry b)
        {
            if (a.IsDone != b.IsDone)
            {
                return a.IsDone ? 1 : -1;
            }

            if (a.IsDone)
            {
                int byDone = b.DoneTicks.CompareTo(a.DoneTicks);
                return byDone != 0 ? byDone : a.Id.CompareTo(b.Id);
            }

            long aDue = a.DueTicks > 0 ? a.DueTicks : long.MaxValue;
            long bDue = b.DueTicks > 0 ? b.DueTicks : long.MaxValue;
            int byDue = aDue.CompareTo(bDue);
            if (byDue != 0)
            {
                return byDue;
            }

            int byCreated = a.CreatedTicks.CompareTo(b.CreatedTicks);
            return byCreated != 0 ? byCreated : a.Id.CompareTo(b.Id);
        }

        #endregion
    }
}
