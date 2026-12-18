using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Todo
{
    /// <summary>
    /// 할 일 저장 파일 한 개의 내용. JsonUtility 로 직렬화하므로 필드는 public 으로 둔다.
    /// </summary>
    [Serializable]
    public sealed class TodoSaveData
    {
        #region Fields

        public long NextId = 1;

        public List<TodoEntry> Entries = new List<TodoEntry>();

        #endregion
    }
}
