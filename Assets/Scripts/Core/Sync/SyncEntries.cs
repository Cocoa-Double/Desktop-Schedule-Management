using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Sync
{
    /// <summary>
    /// 일정·할 일·메모 Book 이 함께 쓰는 목록 처리. Id 발급, 전역 ID(SyncId) 채우기, 지운 표시 남기기, 동기화 결과 반영을 한 곳에서 한다.
    /// </summary>
    /// <remarks>
    /// 칸 읽기·쓰기는 SyncApply.Access(SetSyncId 포함)로 받는다. 정렬과 Changed 알림은 Book 이 직접 한다.
    /// </remarks>
    public static class SyncEntries
    {
        #region Public API

        /// <summary>
        /// 저장된 목록을 쓸 수 있게 정리한다. null 항목과 오래된 지운 표시를 버리고, 전역 ID 가 없는 항목에 새로 주고, 다음 Id 를 기존 Id 뒤로 맞춘다.
        /// </summary>
        /// <param name="entries">항목 목록. null 이면 새로 만든다.</param>
        /// <param name="tombstones">지운 표시 목록. null 이면 새로 만든다.</param>
        /// <param name="nextId">다음에 줄 Id.</param>
        /// <param name="now">지금 시각. 이보다 SyncMerge.TombstoneLifetime 앞선 지운 표시를 정리한다.</param>
        public static void Prepare<T>(ref List<T> entries, ref List<SyncTombstone> tombstones, ref long nextId, DateTime now, SyncApply.Access<T> access) where T : class
        {
            if (entries == null)
            {
                entries = new List<T>();
            }

            if (tombstones == null)
            {
                tombstones = new List<SyncTombstone>();
            }

            entries.RemoveAll(entry => entry == null);
            SyncIds.CleanTombstones(tombstones, (now - SyncMerge.TombstoneLifetime).Ticks);

            long maxId = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                T entry = entries[i];
                maxId = Math.Max(maxId, access.GetId(entry));

                //== 동기화 전에 만든 항목에도 전역 ID 를 준다(다음 저장 때 기록됨)
                if (string.IsNullOrEmpty(access.GetSyncId(entry)))
                {
                    access.SetSyncId(entry, SyncIds.NewItemId());
                }
            }

            nextId = Math.Max(Math.Max(nextId, 1), maxId + 1);
        }

        /// <summary>Id 가 같은 항목의 위치. 없으면 -1.</summary>
        public static int IndexOf<T>(List<T> entries, long id, SyncApply.Access<T> access) where T : class
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (access.GetId(entries[i]) == id)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>새 항목(Id 0 이하)이면 다음 Id 를 주고, 다음 Id 가 이 Id 와 겹치지 않게 올린다. 정한 Id 를 돌려준다.</summary>
        public static long ClaimId(long id, ref long nextId)
        {
            if (id <= 0)
            {
                id = nextId;
            }

            nextId = Math.Max(nextId, id + 1);
            return id;
        }

        /// <summary>
        /// Upsert 의 마지막 단계. 넘겨받은 항목에 전역 ID 를 채우고 복사본을 index 자리(음수면 끝)에 넣는다. 넘겨받은 객체에도 전역 ID 가 적힌다.
        /// </summary>
        /// <param name="index">IndexOf 로 찾은 지금 항목 위치. 없으면 음수.</param>
        public static void Store<T>(List<T> entries, T entry, int index, SyncApply.Access<T> access) where T : class
        {
            //== 전역 ID 는 한 번 정하면 바꾸지 않는다. 넘겨받은 복사본에 없으면 지금 것을, 처음이면 새로 만든다
            if (string.IsNullOrEmpty(access.GetSyncId(entry)))
            {
                string currentSyncId = index >= 0 ? access.GetSyncId(entries[index]) : null;
                access.SetSyncId(entry, string.IsNullOrEmpty(currentSyncId) == false ? currentSyncId : SyncIds.NewItemId());
            }

            //== 다른 항목을 복사해 만든 새 항목은 전역 ID 까지 복사돼 온다. 같은 ID 가 둘이면 합칠 때 하나로 뭉치므로 새로 준다
            if (IsSyncIdTaken(entries, access.GetSyncId(entry), access.GetId(entry), access))
            {
                access.SetSyncId(entry, SyncIds.NewItemId());
            }

            T stored = access.Clone(entry);
            if (index >= 0)
            {
                entries[index] = stored;
            }
            else
            {
                entries.Add(stored);
            }
        }

        /// <summary>
        /// index 자리 항목을 빼고, 다른 기기에서도 지워지도록 지운 표시를 남긴다(지금과 마지막 수정 가운데 늦은 시각). 뺀 항목을 돌려준다.
        /// </summary>
        public static T RemoveAt<T>(List<T> entries, List<SyncTombstone> tombstones, int index, long nowTicks, SyncApply.Access<T> access) where T : class
        {
            T removed = entries[index];
            entries.RemoveAt(index);
            AddTombstone(tombstones, removed, nowTicks, access);
            return removed;
        }

        /// <summary>항목의 지운 표시를 남긴다(지금과 마지막 수정 가운데 늦은 시각). 목록에서 빼는 일은 부른 쪽이 한다.</summary>
        public static void AddTombstone<T>(List<SyncTombstone> tombstones, T removed, long nowTicks, SyncApply.Access<T> access) where T : class
        {
            SyncIds.AddTombstone(tombstones, access.GetSyncId(removed), Math.Max(nowTicks, access.GetUpdatedTicks(removed)));
        }

        /// <summary>
        /// 다른 기기와 합친 결과를 목록과 지운 표시에 반영한다(SyncApply.Apply + ReplaceTombstones). 바뀐 항목 수를 돌려준다.
        /// </summary>
        /// <param name="isChanged">항목이나 지운 표시가 하나라도 바뀌었는지. true 면 Book 이 다시 정렬하고 Changed 를 보낸다.</param>
        /// <param name="removed">동기화로 지운 로컬 항목을 담을 목록(필요 없으면 null).</param>
        public static int ApplySync<T>(List<T> entries, List<SyncTombstone> tombstones, IReadOnlyList<T> merged, IReadOnlyList<SyncTombstone> deleted, SyncApply.Access<T> access, ref long nextId, out bool isChanged, List<T> removed = null) where T : class
        {
            int changes = SyncApply.Apply(entries, merged, deleted, access, ref nextId, removed);
            bool isTombstoneChanged = SyncApply.ReplaceTombstones(tombstones, deleted);
            isChanged = changes > 0 || isTombstoneChanged;
            return changes;
        }

        #endregion

        #region Private Helpers

        private static bool IsSyncIdTaken<T>(List<T> entries, string syncId, long id, SyncApply.Access<T> access) where T : class
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (access.GetId(entries[i]) != id && access.GetSyncId(entries[i]) == syncId)
                {
                    return true;
                }
            }

            return false;
        }

        #endregion
    }
}
