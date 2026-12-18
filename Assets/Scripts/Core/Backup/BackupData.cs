using System;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;

namespace DesktopSchedule.Core.Backup
{
    /// <summary>
    /// 백업 파일 한 개의 내용. 일정·할 일·메모를 한 파일에 담는다. JsonUtility 로 직렬화하므로 필드는 public 으로 둔다.
    /// </summary>
    /// <remarks>
    /// 형식을 바꾸면 CurrentVersion 을 올린다. 더 새 버전의 파일은 되돌리지 않는다(읽지 못한 필드를 잃지 않게).
    /// </remarks>
    [Serializable]
    public sealed class BackupData
    {
        #region Constants

        public const int CurrentVersion = 1;

        #endregion

        #region Fields

        public int Version = CurrentVersion;

        //== 만든 시각(PC 시각)
        public long CreatedTicks;

        public ScheduleSaveData Schedules = new ScheduleSaveData();

        public TodoSaveData Todos = new TodoSaveData();

        public MemoSaveData Memos = new MemoSaveData();

        #endregion

        #region Properties

        /// <summary>되돌릴 수 있는 파일인지. 버전이 맞고 목록이 비어 있지 않은지(null 이 아닌지)만 본다.</summary>
        public bool IsRestorable
        {
            get { return Version >= 1 && Version <= CurrentVersion && Schedules != null && Todos != null && Memos != null; }
        }

        #endregion
    }
}
