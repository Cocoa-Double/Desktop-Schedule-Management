using System;

namespace DesktopSchedule.Core.Sync
{
    /// <summary>
    /// 지운 항목의 표시. 다른 기기가 아직 그 항목을 들고 있어도, 이 표시가 그 기기의 마지막 수정보다 늦으면 지운다.
    /// JsonUtility 로 직렬화하므로 필드는 public 으로 둔다.
    /// </summary>
    [Serializable]
    public sealed class SyncTombstone
    {
        #region Fields

        //== 지운 항목의 전역 ID(SyncId)
        public string SyncId;

        //== 지운 시각(로컬 시각 Ticks, 항목의 UpdatedTicks 와 같은 기준)
        public long DeletedTicks;

        #endregion

        #region Initialization

        public SyncTombstone()
        {
        }

        public SyncTombstone(string syncId, long deletedTicks)
        {
            SyncId = syncId;
            DeletedTicks = deletedTicks;
        }

        #endregion

        #region Public API

        public SyncTombstone Clone()
        {
            return (SyncTombstone)MemberwiseClone();
        }

        #endregion
    }
}
