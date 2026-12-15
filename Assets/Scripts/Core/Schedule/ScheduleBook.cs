using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 메모리에 들고 있는 일정 목록. Id 발급, 시작 시각 순 정렬, 구간 조회, 수정 시각 기록을 맡는다.
    /// </summary>
    /// <remarks>
    /// 저장은 하지 않는다. 파일 저장소(JsonScheduleRepository)가 이 클래스를 감싸 Changed 때마다 SaveData 를 기록한다.
    /// Upsert 는 넘겨받은 일정의 복사본을 보관하므로, 호출한 쪽이 그 객체를 계속 고쳐도 목록은 바뀌지 않는다.
    /// 넘겨받은 객체에도 발급된 Id 와 수정 시각을 적어 준다.
    /// 구글에 올린 일정을 지우면 구글 일정 ID 를 PendingGoogleDeleteIds 에 남겨, 다음 연동 때 구글에서도 지우게 한다.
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

        /// <summary>다음 구글 연동 때 구글에서 지울 일정 ID. 구글에 올린 뒤 로컬에서 지운 일정이 쌓인다.</summary>
        public IReadOnlyList<string> PendingGoogleDeleteIds
        {
            get { return _data.PendingGoogleDeleteIds; }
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

            _data.Entries.RemoveAll(entry => entry == null);

            long maxId = 0;
            for (int i = 0; i < _data.Entries.Count; i++)
            {
                maxId = Math.Max(maxId, _data.Entries[i].Id);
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

            //== 구글에 올라가 있던 일정은 다음 연동 때 구글에서도 지운다
            if (removed.HasGoogleEvent && _data.PendingGoogleDeleteIds.Contains(removed.GoogleEventId) == false)
            {
                _data.PendingGoogleDeleteIds.Add(removed.GoogleEventId);
            }

            Changed?.Invoke();
            return true;
        }

        public bool MarkGooglePushed(long id, string googleEventId)
        {
            int index = IndexOf(id);
            if (index < 0 || string.IsNullOrEmpty(googleEventId))
            {
                return false;
            }

            ScheduleEntry entry = _data.Entries[index];
            entry.GoogleEventId = googleEventId;
            entry.GoogleSyncedTicks = entry.UpdatedTicks;
            Changed?.Invoke();
            return true;
        }

        /// <summary>구글에서 지웠다고 기록한다(이미 구글에 없던 경우 포함). 지울 목록에서 뺀다.</summary>
        public bool MarkGoogleDeleted(string googleEventId)
        {
            if (_data.PendingGoogleDeleteIds.Remove(googleEventId) == false)
            {
                return false;
            }

            Changed?.Invoke();
            return true;
        }

        #endregion

        #region Private Helpers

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
