using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;

namespace DesktopSchedule.Core.Sync
{
    /// <summary>
    /// 기기 하나의 동기화 파일(device-&lt;기기 ID&gt;.json) 내용. 그 기기가 가진 일정·할 일·메모 전체와 지운 표시를 담습니다.
    /// JsonUtility 로 직렬화하므로 필드는 public 으로 둔다.
    /// </summary>
    /// <remarks>
    /// 기기마다 자기 파일만 쓰고 다른 기기 파일은 읽기만 하므로 파일 쓰기가 부딪히지 않는다.
    /// 사용자가 쓴 것과 지운 표시만 담고, 앱 사용 기록·기기 이름은 넣지 않는다(ARCHITECTURE §0).
    /// 더 새 Version 은 읽지 않는다(IsSupported).
    /// </remarks>
    [Serializable]
    public sealed class SyncDocument
    {
        #region Constants

        public const int CurrentVersion = 1;

        #endregion

        #region Fields

        public int Version = CurrentVersion;

        public string DeviceId;

        //== 이 파일을 쓴 시각(로컬 시각 Ticks)
        public long WrittenTicks;

        public List<ScheduleEntry> Schedules = new List<ScheduleEntry>();

        public List<TodoEntry> Todos = new List<TodoEntry>();

        public List<MemoEntry> Memos = new List<MemoEntry>();

        public List<SyncTombstone> DeletedSchedules = new List<SyncTombstone>();

        public List<SyncTombstone> DeletedTodos = new List<SyncTombstone>();

        public List<SyncTombstone> DeletedMemos = new List<SyncTombstone>();

        #endregion

        #region Properties

        public bool IsSupported
        {
            get { return Version >= 1 && Version <= CurrentVersion && string.IsNullOrEmpty(DeviceId) == false; }
        }

        #endregion

        #region Public API

        /// <summary>저장 내용을 깊게 복사해 이 기기의 동기화 파일 내용을 만듭니다.</summary>
        public static SyncDocument Create(string deviceId, DateTime now, ScheduleSaveData schedules, TodoSaveData todos, MemoSaveData memos)
        {
            SyncDocument document = new SyncDocument { DeviceId = deviceId, WrittenTicks = now.Ticks };
            if (schedules != null)
            {
                CopyEntries(schedules.Entries, document.Schedules, e => e.Clone());
                CopyTombstones(schedules.Deleted, document.DeletedSchedules);
            }

            if (todos != null)
            {
                CopyEntries(todos.Entries, document.Todos, e => e.Clone());
                CopyTombstones(todos.Deleted, document.DeletedTodos);
            }

            if (memos != null)
            {
                CopyEntries(memos.Entries, document.Memos, e => e.Clone());
                CopyTombstones(memos.Deleted, document.DeletedMemos);
            }

            return document;
        }

        /// <summary>JsonUtility 가 비운 목록을 채웁니다(읽은 뒤 한 번).</summary>
        public void Normalize()
        {
            Schedules = Schedules ?? new List<ScheduleEntry>();
            Todos = Todos ?? new List<TodoEntry>();
            Memos = Memos ?? new List<MemoEntry>();
            DeletedSchedules = DeletedSchedules ?? new List<SyncTombstone>();
            DeletedTodos = DeletedTodos ?? new List<SyncTombstone>();
            DeletedMemos = DeletedMemos ?? new List<SyncTombstone>();
            Schedules.RemoveAll(e => e == null);
            Todos.RemoveAll(e => e == null);
            Memos.RemoveAll(e => e == null);
        }

        #endregion

        #region Private Helpers

        private static void CopyEntries<T>(List<T> source, List<T> target, Func<T, T> clone) where T : class
        {
            if (source == null)
            {
                return;
            }

            for (int i = 0; i < source.Count; i++)
            {
                if (source[i] != null)
                {
                    target.Add(clone(source[i]));
                }
            }
        }

        private static void CopyTombstones(List<SyncTombstone> source, List<SyncTombstone> target)
        {
            if (source == null)
            {
                return;
            }

            for (int i = 0; i < source.Count; i++)
            {
                if (source[i] != null)
                {
                    target.Add(source[i].Clone());
                }
            }
        }

        #endregion
    }
}
