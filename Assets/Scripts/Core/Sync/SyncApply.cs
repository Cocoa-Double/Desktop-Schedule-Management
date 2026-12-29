using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Sync
{
    /// <summary>
    /// SyncMerge 로 합친 결과를 한 기기의 목록에 반영합니다. 로컬 long Id 는 SyncId 로 찾아 그대로 두고, 처음 보는 항목에는 새 Id 를 줍니다.
    /// </summary>
    /// <remarks>
    /// 수정 시각(UpdatedTicks)은 합친 결과 그대로 둔다. 여기서 시각을 올리면 기기마다 서로 고쳤다고 여겨 끝없이 주고받게 된다.
    /// 로컬 항목이 지운 표시보다 늦게 고쳐졌으면 지우지 않는다(합치기 전에 고친 것).
    /// </remarks>
    public static class SyncApply
    {
        #region Nested Types

        /// <summary>항목 종류별로 SyncApply 가 읽고 쓰는 칸.</summary>
        public sealed class Access<T>
        {
            public Func<T, string> GetSyncId;

            //== SyncEntries(Book 공통 처리)가 전역 ID 를 채울 때만 쓴다. Apply 는 쓰지 않는다
            public Action<T, string> SetSyncId;
            public Func<T, long> GetUpdatedTicks;
            public Func<T, long> GetId;
            public Action<T, long> SetId;
            public Func<T, T> Clone;

            //== (들어올 복사본, 지금 로컬 항목): 로컬에만 의미 있는 칸을 넘겨 지킨다. 없으면 null
            public Action<T, T> KeepLocal;
        }

        #endregion

        #region Public API

        /// <summary>
        /// entries 를 합친 결과에 맞춥니다. 바뀐 항목 수(추가·수정·삭제)를 돌려줍니다. removed 에는 지운 로컬 항목을 담습니다(구글 삭제 대기 등).
        /// </summary>
        public static int Apply<T>(List<T> entries, IReadOnlyList<T> merged, IReadOnlyList<SyncTombstone> deleted, Access<T> access, ref long nextId, List<T> removed = null) where T : class
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            if (access == null)
            {
                throw new ArgumentNullException(nameof(access));
            }

            Dictionary<string, int> indexBySyncId = BuildIndex(entries, access);
            int changes = 0;
            if (merged != null)
            {
                for (int i = 0; i < merged.Count; i++)
                {
                    T incoming = merged[i];
                    string syncId = incoming != null ? access.GetSyncId(incoming) : null;
                    if (string.IsNullOrEmpty(syncId))
                    {
                        continue;
                    }

                    if (indexBySyncId.TryGetValue(syncId, out int index))
                    {
                        T local = entries[index];
                        if (access.GetUpdatedTicks(local) == access.GetUpdatedTicks(incoming))
                        {
                            continue;
                        }

                        T copy = access.Clone(incoming);
                        access.SetId(copy, access.GetId(local));
                        access.KeepLocal?.Invoke(copy, local);
                        entries[index] = copy;
                        changes++;
                    }
                    else
                    {
                        T copy = access.Clone(incoming);
                        access.SetId(copy, nextId);
                        nextId++;
                        indexBySyncId[syncId] = entries.Count;
                        entries.Add(copy);
                        changes++;
                    }
                }
            }

            if (deleted != null && deleted.Count > 0)
            {
                Dictionary<string, long> deletedAt = new Dictionary<string, long>(StringComparer.Ordinal);
                for (int i = 0; i < deleted.Count; i++)
                {
                    if (deleted[i] != null && string.IsNullOrEmpty(deleted[i].SyncId) == false)
                    {
                        deletedAt[deleted[i].SyncId] = deleted[i].DeletedTicks;
                    }
                }

                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    T local = entries[i];
                    string syncId = access.GetSyncId(local);
                    if (string.IsNullOrEmpty(syncId) || deletedAt.TryGetValue(syncId, out long ticks) == false || access.GetUpdatedTicks(local) > ticks)
                    {
                        continue;
                    }

                    entries.RemoveAt(i);
                    removed?.Add(local);
                    changes++;
                }
            }

            return changes;
        }

        /// <summary>목록의 지운 표시를 합친 결과로 바꿉니다. 내용이 달라졌으면 true.</summary>
        public static bool ReplaceTombstones(List<SyncTombstone> target, IReadOnlyList<SyncTombstone> deleted)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            bool isSame = deleted != null && deleted.Count == target.Count;
            for (int i = 0; isSame && i < target.Count; i++)
            {
                isSame = target[i] != null && deleted[i] != null && target[i].SyncId == deleted[i].SyncId && target[i].DeletedTicks == deleted[i].DeletedTicks;
            }

            if (isSame)
            {
                return false;
            }

            target.Clear();
            if (deleted != null)
            {
                for (int i = 0; i < deleted.Count; i++)
                {
                    if (deleted[i] != null)
                    {
                        target.Add(deleted[i].Clone());
                    }
                }
            }

            return true;
        }

        #endregion

        #region Private Helpers

        private static Dictionary<string, int> BuildIndex<T>(List<T> entries, Access<T> access) where T : class
        {
            Dictionary<string, int> index = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < entries.Count; i++)
            {
                string syncId = entries[i] != null ? access.GetSyncId(entries[i]) : null;
                if (string.IsNullOrEmpty(syncId) == false && index.ContainsKey(syncId) == false)
                {
                    index.Add(syncId, i);
                }
            }

            return index;
        }

        #endregion
    }
}
