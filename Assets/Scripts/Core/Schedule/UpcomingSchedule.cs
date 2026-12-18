using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 곧 시작할 일정 찾기(일정 임박 연출용). 종일 일정은 시작 시각이 없으므로 빼고, 반복 일정은 발생으로 펼쳐 본다.
    /// </summary>
    public static class UpcomingSchedule
    {
        #region Public API

        /// <summary>now 이후 lead 안에 시작하는 가장 이른 시간 일정. 같은 시각이면 Id 가 작은 것.</summary>
        public static bool TryFindNext(IReadOnlyList<ScheduleEntry> entries, DateTime now, TimeSpan lead, List<ScheduleOccurrence> buffer, out ScheduleOccurrence next)
        {
            next = default;
            if (entries == null || lead <= TimeSpan.Zero)
            {
                return false;
            }

            List<ScheduleOccurrence> occurrences = buffer ?? new List<ScheduleOccurrence>();
            ScheduleRecurrence.Collect(entries, now, now + lead, occurrences);
            bool hasFound = false;
            for (int i = 0; i < occurrences.Count; i++)
            {
                ScheduleOccurrence occurrence = occurrences[i];
                if (occurrence.Entry.IsAllDay || occurrence.StartAt <= now || occurrence.StartAt > now + lead)
                {
                    continue;
                }

                //== Collect 는 시작 순이므로 처음 찾은 것이 가장 이르다
                next = occurrence;
                hasFound = true;
                break;
            }

            return hasFound;
        }

        #endregion
    }
}
