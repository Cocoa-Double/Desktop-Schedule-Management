using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Sync
{
    /// <summary>
    /// 여러 기기의 항목을 전역 ID(SyncId)로 합칩니다. 같은 항목이면 마지막에 고친 쪽이 이기고, 지운 표시가 마지막 수정보다 늦으면 지웁니다.
    /// </summary>
    /// <remarks>
    /// <list type="number">
    /// <item>모든 기기의 항목을 SyncId 별로 모은다. SyncId 가 없는 항목은 건너뛴다(저장소가 Load 때 채운다).</item>
    /// <item>같은 항목이면 UpdatedTicks 가 큰 쪽, 같으면 기기 ID 가 사전순으로 뒤인 쪽이 이긴다. 어느 기기에서 합쳐도 결과가 같다.</item>
    /// <item>지운 표시는 SyncId 별로 가장 늦은 것만 남긴다. 그 시각이 이긴 항목의 UpdatedTicks 이상이면 항목을 지우고 표시를 남긴다.
    /// 지운 뒤에 다른 기기에서 고쳤으면(더 늦은 수정) 항목을 살리고 표시를 버린다.</item>
    /// <item>pruneBeforeTicks 보다 오래된 지운 표시는 정리한다. 그동안 한 번도 동기화하지 않은 기기의 옛 항목은 다시 살아날 수 있다.</item>
    /// </list>
    /// 결과 항목은 넘겨받은 객체 그대로(복사하지 않음)이고, 순서는 SyncId 순이다.
    /// </remarks>
    public static class SyncMerge
    {
        #region Constants

        /// <summary>지운 표시를 남겨 두는 기간.</summary>
        public static readonly TimeSpan TombstoneLifetime = TimeSpan.FromDays(90);

        #endregion

        #region Public API

        public static SyncMergeResult<T> Merge<T>(IReadOnlyList<SyncSet<T>> sets, Func<T, string> getSyncId, Func<T, long> getUpdatedTicks, long pruneBeforeTicks) where T : class
        {
            if (getSyncId == null)
            {
                throw new ArgumentNullException(nameof(getSyncId));
            }

            if (getUpdatedTicks == null)
            {
                throw new ArgumentNullException(nameof(getUpdatedTicks));
            }

            Dictionary<string, T> winners = new Dictionary<string, T>(StringComparer.Ordinal);
            Dictionary<string, string> winnerDevices = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, long> deletedAt = new Dictionary<string, long>(StringComparer.Ordinal);

            if (sets != null)
            {
                for (int s = 0; s < sets.Count; s++)
                {
                    SyncSet<T> set = sets[s];
                    if (set == null)
                    {
                        continue;
                    }

                    for (int i = 0; i < set.Items.Count; i++)
                    {
                        T item = set.Items[i];
                        string id = item != null ? getSyncId(item) : null;
                        if (string.IsNullOrEmpty(id))
                        {
                            continue;
                        }

                        if (winners.TryGetValue(id, out T current) == false || IsNewer(getUpdatedTicks(item), set.DeviceId, getUpdatedTicks(current), winnerDevices[id]))
                        {
                            winners[id] = item;
                            winnerDevices[id] = set.DeviceId;
                        }
                    }

                    for (int i = 0; i < set.Deleted.Count; i++)
                    {
                        SyncTombstone tombstone = set.Deleted[i];
                        if (tombstone == null || string.IsNullOrEmpty(tombstone.SyncId))
                        {
                            continue;
                        }

                        if (deletedAt.TryGetValue(tombstone.SyncId, out long ticks) == false || tombstone.DeletedTicks > ticks)
                        {
                            deletedAt[tombstone.SyncId] = tombstone.DeletedTicks;
                        }
                    }
                }
            }

            SyncMergeResult<T> result = new SyncMergeResult<T>();
            foreach (KeyValuePair<string, long> pair in deletedAt)
            {
                bool isOutlived = winners.TryGetValue(pair.Key, out T item) && getUpdatedTicks(item) > pair.Value;
                if (isOutlived)
                {
                    continue;
                }

                winners.Remove(pair.Key);
                if (pruneBeforeTicks <= 0 || pair.Value >= pruneBeforeTicks)
                {
                    result.Deleted.Add(new SyncTombstone(pair.Key, pair.Value));
                }
            }

            foreach (KeyValuePair<string, T> pair in winners)
            {
                result.Items.Add(pair.Value);
            }

            result.Items.Sort((a, b) => string.CompareOrdinal(getSyncId(a), getSyncId(b)));
            result.Deleted.Sort((a, b) => string.CompareOrdinal(a.SyncId, b.SyncId));
            return result;
        }

        #endregion

        #region Private Helpers

        private static bool IsNewer(long ticks, string device, long otherTicks, string otherDevice)
        {
            if (ticks != otherTicks)
            {
                return ticks > otherTicks;
            }

            return string.CompareOrdinal(device, otherDevice) > 0;
        }

        #endregion
    }

    /// <summary>SyncMerge 결과: 남은 항목과 남길 지운 표시.</summary>
    public sealed class SyncMergeResult<T>
    {
        public List<T> Items { get; } = new List<T>();

        public List<SyncTombstone> Deleted { get; } = new List<SyncTombstone>();
    }
}
