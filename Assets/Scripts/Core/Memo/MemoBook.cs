using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Sync;

namespace DesktopSchedule.Core.Memo
{
    /// <summary>
    /// 메모리에 들고 있는 메모 목록. Id 발급, 태그 정리, 정렬, 검색, 태그 집계를 맡는다.
    /// </summary>
    /// <remarks>
    /// 저장은 하지 않는다. 파일 저장소(JsonMemoRepository)가 감싸 Changed 때마다 SaveData 를 기록한다.
    /// Upsert 는 넘겨받은 메모의 복사본을 보관하고, 넘겨받은 객체에도 Id·태그·시각을 적어 준다.
    /// </remarks>
    public sealed class MemoBook : IMemoRepository
    {
        #region Fields

        private readonly IClock _clock;
        private MemoSaveData _data;

        #endregion

        #region Events

        public event Action Changed;

        #endregion

        #region Properties

        /// <summary>저장할 내용. 목록이 바뀌면 같은 객체의 내용이 바뀐다.</summary>
        public MemoSaveData SaveData
        {
            get { return _data; }
        }

        #endregion

        #region Initialization

        public MemoBook(IClock clock, MemoSaveData data = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Load(data);
        }

        #endregion

        #region Public API

        /// <summary>저장된 내용으로 목록을 바꾼다. null 항목을 버리고 태그를 정리·정렬하고 다음 Id 를 맞춘다. Changed 는 보내지 않는다.</summary>
        public void Load(MemoSaveData data)
        {
            _data = data ?? new MemoSaveData();
            if (_data.Entries == null)
            {
                _data.Entries = new List<MemoEntry>();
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
                MemoEntry entry = _data.Entries[i];
                entry.Tags = MemoTags.Merge(entry.Tags, null);
                maxId = Math.Max(maxId, entry.Id);

                //== 동기화 전에 만든 메모에도 전역 ID 를 준다(다음 저장 때 기록됨)
                if (string.IsNullOrEmpty(entry.SyncId))
                {
                    entry.SyncId = SyncIds.NewItemId();
                }
            }

            _data.NextId = Math.Max(Math.Max(_data.NextId, 1), maxId + 1);
            _data.Entries.Sort(Compare);
        }

        public IReadOnlyList<MemoEntry> GetAll()
        {
            return _data.Entries;
        }

        public bool TryGet(long id, out MemoEntry entry)
        {
            int index = IndexOf(id);
            entry = index >= 0 ? _data.Entries[index] : null;
            return index >= 0;
        }

        public IReadOnlyList<MemoEntry> Search(string queryText)
        {
            MemoQuery query = MemoQuery.Parse(queryText);
            List<MemoEntry> result = new List<MemoEntry>();
            List<MemoEntry> entries = _data.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                if (query.Matches(entries[i]))
                {
                    result.Add(entries[i]);
                }
            }

            return result;
        }

        public IReadOnlyList<KeyValuePair<string, int>> GetTagCounts()
        {
            //== 대소문자만 다른 태그는 하나로 센다. 표기는 처음 나온 것
            Dictionary<string, int> indexByKey = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            List<KeyValuePair<string, int>> result = new List<KeyValuePair<string, int>>();
            List<MemoEntry> entries = _data.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                List<string> tags = entries[i].AllTags;
                for (int t = 0; t < tags.Count; t++)
                {
                    if (indexByKey.TryGetValue(tags[t], out int index))
                    {
                        result[index] = new KeyValuePair<string, int>(result[index].Key, result[index].Value + 1);
                    }
                    else
                    {
                        indexByKey.Add(tags[t], result.Count);
                        result.Add(new KeyValuePair<string, int>(tags[t], 1));
                    }
                }
            }

            result.Sort((a, b) =>
            {
                int byCount = b.Value.CompareTo(a.Value);
                return byCount != 0 ? byCount : string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
            });
            return result;
        }

        public long Upsert(MemoEntry entry)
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
            long nowTicks = _clock.Now.Ticks;
            long previousTicks = Math.Max(entry.UpdatedTicks, index >= 0 ? _data.Entries[index].UpdatedTicks : 0);
            entry.UpdatedTicks = Math.Max(nowTicks, previousTicks + 1);
            if (entry.CreatedTicks <= 0)
            {
                entry.CreatedTicks = index >= 0 && _data.Entries[index].CreatedTicks > 0 ? _data.Entries[index].CreatedTicks : nowTicks;
            }

            entry.Tags = MemoTags.Merge(entry.Tags, null);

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

            MemoEntry stored = entry.Clone();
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

            MemoEntry removed = _data.Entries[index];
            _data.Entries.RemoveAt(index);

            //== 다른 기기에서도 지워지도록 표시를 남긴다(마지막 수정보다 늦은 시각)
            SyncIds.AddTombstone(_data.Deleted, removed.SyncId, Math.Max(_clock.Now.Ticks, removed.UpdatedTicks));
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// 다른 기기와 합친 결과(SyncMerge)를 반영한다. 로컬 Id 는 지키고 수정 시각은 그대로 둔다.
        /// 바뀐 메모 수를 돌려주고, 무엇이든 바뀌었으면 Changed 를 한 번 보낸다.
        /// </summary>
        public int ApplySync(IReadOnlyList<MemoEntry> merged, IReadOnlyList<SyncTombstone> deleted)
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

        private static readonly SyncApply.Access<MemoEntry> Access = new SyncApply.Access<MemoEntry>
        {
            GetSyncId = e => e.SyncId,
            GetUpdatedTicks = e => e.UpdatedTicks,
            GetId = e => e.Id,
            SetId = (e, id) => e.Id = id,
            Clone = e =>
            {
                MemoEntry copy = e.Clone();
                copy.Tags = MemoTags.Merge(copy.Tags, null);
                return copy;
            }
        };

        private bool IsSyncIdTaken(string syncId, long id)
        {
            List<MemoEntry> entries = _data.Entries;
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
            List<MemoEntry> entries = _data.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        //== 고정 먼저, 그다음 최근 수정 순, 같으면 Id 큰 순
        private static int Compare(MemoEntry a, MemoEntry b)
        {
            if (a.IsPinned != b.IsPinned)
            {
                return a.IsPinned ? -1 : 1;
            }

            int byUpdated = b.UpdatedTicks.CompareTo(a.UpdatedTicks);
            return byUpdated != 0 ? byUpdated : b.Id.CompareTo(a.Id);
        }

        #endregion
    }
}
