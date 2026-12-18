using System;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 일정 하나의 한 번 발생. 반복 일정이면 날짜마다 하나씩, 반복이 없으면 일정 자체입니다.
    /// </summary>
    public readonly struct ScheduleOccurrence
    {
        #region Fields

        //== 원래 일정(반복이면 첫 번째 반복 시각을 가진 저장된 일정). 고칠 때는 이것을 고친다
        public readonly ScheduleEntry Entry;

        public readonly DateTime StartAt;

        public readonly DateTime EndAt;

        #endregion

        #region Initialization

        public ScheduleOccurrence(ScheduleEntry entry, DateTime startAt, DateTime endAt)
        {
            Entry = entry;
            StartAt = startAt;
            EndAt = endAt;
        }

        #endregion

        #region Public API

        /// <summary>이 발생의 시각을 가진 일정 복사본. 알람·말풍선처럼 읽기만 하는 곳에 넘깁니다.</summary>
        public ScheduleEntry ToEntry()
        {
            ScheduleEntry copy = Entry.Clone();
            copy.StartAt = StartAt;
            copy.EndAt = EndAt;
            return copy;
        }

        #endregion
    }
}
