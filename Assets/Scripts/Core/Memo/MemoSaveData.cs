using System;
using System.Collections.Generic;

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

        #endregion
    }
}
