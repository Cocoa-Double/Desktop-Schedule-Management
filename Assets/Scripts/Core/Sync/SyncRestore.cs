using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Sync
{
    /// <summary>
    /// 백업으로 되돌리기 전에 되돌릴 내용을 동기화에서 이기도록 고칩니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 백업의 항목은 수정 시각이 옛날이라 그대로 두면 다음 동기화 때 다른 기기에 남은 더 새 내용이 덮어써, 되돌린 것이 도로 바뀝니다.
    /// 그래서 되돌릴 항목의 수정 시각을 지금으로 올리고, 지금은 있지만 백업에 없는 항목에는 지운 표시를 남깁니다.
    /// </para>
    /// <para>
    /// 수정 시각은 원래 순서를 지키도록 지금에서 한 틱씩 앞당겨 매깁니다(메모 목록처럼 수정 시각 순으로 보이는 곳의 순서가 그대로 남음).
    /// 다른 기기 시계가 이 PC 보다 빠르면 그 기기에서 방금 고친 내용이 이길 수 있습니다.
    /// </para>
    /// </remarks>
    public static class SyncRestore
    {
        #region Public API

        /// <param name="current">지금 저장소에 있는 항목.</param>
        /// <param name="restored">되돌릴 항목. 수정 시각과 빈 전역 ID 를 고칩니다.</param>
        /// <param name="restoredDeleted">되돌릴 내용의 지운 표시 목록. 백업에 없던 항목의 표시를 더하고, 되돌릴 항목의 표시는 뺍니다.</param>
        /// <param name="nowTicks">지금 시각.</param>
        /// <returns>새로 남긴 지운 표시 수.</returns>
        public static int Prepare<T>(IReadOnlyList<T> current, List<T> restored, List<SyncTombstone> restoredDeleted, Func<T, string> getSyncId, Action<T, string> setSyncId, Func<T, long> getUpdatedTicks, Action<T, long> setUpdatedTicks, long nowTicks) where T : class
        {
            if (restored == null)
            {
                throw new ArgumentNullException(nameof(restored));
            }

            if (restoredDeleted == null)
            {
                throw new ArgumentNullException(nameof(restoredDeleted));
            }

            restored.RemoveAll(e => e == null);
            HashSet<string> kept = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < restored.Count; i++)
            {
                string syncId = getSyncId(restored[i]);
                if (string.IsNullOrEmpty(syncId) || kept.Contains(syncId))
                {
                    syncId = SyncIds.NewItemId();
                    setSyncId(restored[i], syncId);
                }

                kept.Add(syncId);
            }

            //== 원래 순서(수정 시각, 같으면 목록 순서)대로 지금 바로 앞의 틱을 하나씩 준다
            List<int> order = new List<int>(restored.Count);
            for (int i = 0; i < restored.Count; i++)
            {
                order.Add(i);
            }

            order.Sort((a, b) =>
            {
                int byTicks = getUpdatedTicks(restored[a]).CompareTo(getUpdatedTicks(restored[b]));
                return byTicks != 0 ? byTicks : a.CompareTo(b);
            });
            for (int rank = 0; rank < order.Count; rank++)
            {
                setUpdatedTicks(restored[order[rank]], nowTicks - (order.Count - 1 - rank));
            }

            restoredDeleted.RemoveAll(t => t == null || string.IsNullOrEmpty(t.SyncId) || kept.Contains(t.SyncId));

            int added = 0;
            if (current != null)
            {
                for (int i = 0; i < current.Count; i++)
                {
                    string syncId = current[i] != null ? getSyncId(current[i]) : null;
                    if (string.IsNullOrEmpty(syncId) || kept.Contains(syncId))
                    {
                        continue;
                    }

                    SyncIds.AddTombstone(restoredDeleted, syncId, nowTicks);
                    added++;
                }
            }

            return added;
        }

        #endregion
    }
}
