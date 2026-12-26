using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Sync
{
    /// <summary>
    /// 기기 하나가 가진 항목과 지운 표시. SyncMerge 에 넘기는 단위입니다.
    /// </summary>
    public sealed class SyncSet<T>
    {
        #region Properties

        public string DeviceId { get; }

        public IReadOnlyList<T> Items { get; }

        public IReadOnlyList<SyncTombstone> Deleted { get; }

        #endregion

        #region Initialization

        public SyncSet(string deviceId, IReadOnlyList<T> items, IReadOnlyList<SyncTombstone> deleted)
        {
            DeviceId = deviceId ?? string.Empty;
            Items = items ?? Array.Empty<T>();
            Deleted = deleted ?? Array.Empty<SyncTombstone>();
        }

        #endregion
    }
}
