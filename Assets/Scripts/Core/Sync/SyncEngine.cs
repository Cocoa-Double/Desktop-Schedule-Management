using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;

namespace DesktopSchedule.Core.Sync
{
    /// <summary>
    /// 이 기기의 동기화 파일과 다른 기기 파일들을 일정·할 일·메모별로 합칩니다(SyncMerge). 저장소에는 결과를 ApplySync 로 반영합니다.
    /// </summary>
    /// <remarks>
    /// 읽을 수 없는 파일(더 새 버전, 기기 ID 없음)과 이 기기와 같은 ID 의 파일은 건너뜁니다. 같은 ID 파일은 폴더를 통째로 복사한 PC 에서 생길 수 있습니다.
    /// 지운 표시는 TombstoneLifetime(90일)보다 오래되면 결과에서 뺍니다.
    /// </remarks>
    public static class SyncEngine
    {
        #region Public API

        /// <summary>지운 표시를 정리할 기준 시각(지금에서 90일 전).</summary>
        public static long PruneBefore(DateTime now)
        {
            return (now - SyncMerge.TombstoneLifetime).Ticks;
        }

        /// <param name="local">이 기기 내용(SyncDocument.Create).</param>
        /// <param name="others">다른 기기 파일들. null 이 섞여도 됩니다.</param>
        /// <param name="pruneBeforeTicks">이보다 오래된 지운 표시는 버립니다. 0 이면 버리지 않습니다.</param>
        /// <param name="skipped">건너뛴 파일 수(읽을 수 없거나 이 기기와 같은 ID).</param>
        public static SyncOutcome Merge(SyncDocument local, IReadOnlyList<SyncDocument> others, long pruneBeforeTicks, out int skipped)
        {
            if (local == null)
            {
                throw new ArgumentNullException(nameof(local));
            }

            skipped = 0;
            List<SyncSet<ScheduleEntry>> schedules = new List<SyncSet<ScheduleEntry>>();
            List<SyncSet<TodoEntry>> todos = new List<SyncSet<TodoEntry>>();
            List<SyncSet<MemoEntry>> memos = new List<SyncSet<MemoEntry>>();
            Add(local, schedules, todos, memos);

            if (others != null)
            {
                for (int i = 0; i < others.Count; i++)
                {
                    SyncDocument other = others[i];
                    if (other == null)
                    {
                        continue;
                    }

                    if (other.IsSupported == false || string.Equals(other.DeviceId, local.DeviceId, StringComparison.Ordinal))
                    {
                        skipped++;
                        continue;
                    }

                    other.Normalize();
                    Add(other, schedules, todos, memos);
                }
            }

            SyncOutcome outcome = new SyncOutcome(
                SyncMerge.Merge(schedules, e => e.SyncId, e => e.UpdatedTicks, pruneBeforeTicks),
                SyncMerge.Merge(todos, e => e.SyncId, e => e.UpdatedTicks, pruneBeforeTicks),
                SyncMerge.Merge(memos, e => e.SyncId, e => e.UpdatedTicks, pruneBeforeTicks));
            return outcome;
        }

        #endregion

        #region Private Helpers

        private static void Add(SyncDocument document, List<SyncSet<ScheduleEntry>> schedules, List<SyncSet<TodoEntry>> todos, List<SyncSet<MemoEntry>> memos)
        {
            schedules.Add(new SyncSet<ScheduleEntry>(document.DeviceId, document.Schedules, document.DeletedSchedules));
            todos.Add(new SyncSet<TodoEntry>(document.DeviceId, document.Todos, document.DeletedTodos));
            memos.Add(new SyncSet<MemoEntry>(document.DeviceId, document.Memos, document.DeletedMemos));
        }

        #endregion
    }

    /// <summary>세 종류를 합친 결과. 저장소마다 ApplySync(Items, Deleted) 로 넘깁니다.</summary>
    public sealed class SyncOutcome
    {
        public SyncOutcome(SyncMergeResult<ScheduleEntry> schedules, SyncMergeResult<TodoEntry> todos, SyncMergeResult<MemoEntry> memos)
        {
            Schedules = schedules;
            Todos = todos;
            Memos = memos;
        }

        public SyncMergeResult<ScheduleEntry> Schedules { get; }

        public SyncMergeResult<TodoEntry> Todos { get; }

        public SyncMergeResult<MemoEntry> Memos { get; }
    }
}
