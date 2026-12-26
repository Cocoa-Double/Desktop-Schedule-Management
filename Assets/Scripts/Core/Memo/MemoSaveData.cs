using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Sync;

namespace DesktopSchedule.Core.Memo
{
    /// <summary>
    /// 메모 저장 파일 한 개의 내용. JsonUtility 로 직렬화하므로 필드는 public 으로 둔다.
    /// </summary>
    [Serializable]
    public sealed class MemoSaveData
    {
        #region Fields

        //== 다음에 발급할 메모 Id
        public long NextId = 1;

        //== 고정 먼저, 최근 수정 순
        public List<MemoEntry> Entries = new List<MemoEntry>();

        //== 지운 항목의 표시(전역 ID, 지운 시각). 다른 기기와 합칠 때 그쪽에서도 지우게 한다. 90일 지나면 정리
        public List<SyncTombstone> Deleted = new List<SyncTombstone>();

        #endregion
    }
}
