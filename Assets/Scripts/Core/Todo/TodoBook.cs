using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;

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

            _data.Entries.RemoveAll(entry => entry == null);
            long maxId = 0;
            for (int i = 0; i < _data.Entries.Count; i++)
            {
                maxId = Math.Max(maxId, _data.Entries[i].Id);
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

            TodoEntry stored = entry.Clone();
            int index = IndexOf(entry.Id);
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

            _data.Entries.RemoveAt(index);
            Changed?.Invoke();
            return true;
        }

        public int RemoveDone()
        {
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

        #endregion

        #region Private Helpers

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
