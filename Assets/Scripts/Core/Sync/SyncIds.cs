using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Sync
{
    /// <summary>
    /// 전역 항목 ID·기기 ID 만들기와 지운 표시 목록 다루기. 기기마다 겹칠 수 있는 long Id 대신 기기 사이에서는 이 ID 로 같은 항목을 찾는다.
    /// </summary>
    /// <remarks>
    /// ID 는 무작위 GUID(32자, 하이픈 없음)이고 기기·사용자 이름 같은 정보를 담지 않는다.
    /// </remarks>
    public static class SyncIds
    {
        #region Public API

        /// <summary>새 전역 항목 ID.</summary>
        public static string NewItemId()
        {
            return Guid.NewGuid().ToString("N");
        }

        /// <summary>새 기기 ID. 설치할 때 한 번 만들어 둔다.</summary>
        public static string NewDeviceId()
        {
            return Guid.NewGuid().ToString("N");
        }

        /// <summary>지운 표시를 더한다. 같은 항목이 이미 있으면 더 늦은 시각만 남긴다.</summary>
        public static void AddTombstone(List<SyncTombstone> tombstones, string syncId, long deletedTicks)
        {
            if (tombstones == null || string.IsNullOrEmpty(syncId))
            {
                return;
            }

            for (int i = 0; i < tombstones.Count; i++)
            {
                if (tombstones[i] != null && tombstones[i].SyncId == syncId)
                {
                    tombstones[i].DeletedTicks = Math.Max(tombstones[i].DeletedTicks, deletedTicks);
                    return;
                }
            }

            tombstones.Add(new SyncTombstone(syncId, deletedTicks));
        }

        /// <summary>null·빈 ID 표시를 버리고, pruneBeforeTicks 보다 오래된 표시를 정리한다(0 이면 정리하지 않음).</summary>
        public static void CleanTombstones(List<SyncTombstone> tombstones, long pruneBeforeTicks)
        {
            if (tombstones == null)
            {
                return;
            }

            tombstones.RemoveAll(t => t == null || string.IsNullOrEmpty(t.SyncId) || pruneBeforeTicks > 0 && t.DeletedTicks < pruneBeforeTicks);
        }

        #endregion
    }
}
