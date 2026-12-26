using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 앞으로 울릴 알람을 시각 순으로 펼칩니다. 모바일이 OS 로컬 알림을 미리 예약할 때 씁니다(앱이 꺼져 있어도 울리게).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 데스크톱 AlarmPlanner 는 앱이 떠 있는 동안 다음 알람 하나씩만 기다리지만, 모바일은 OS 에 여러 개를 한꺼번에 맡겨야 하므로 반복 일정도 구간 안의 발생마다 펼칩니다.
    /// 알람 시각 = 발생 시작 - AlarmMinutesBefore. [from, to) 안의 것만, 이른 순으로 max 개까지 담습니다(iOS 는 앱당 예약 64개 한도).
    /// </para>
    /// <para>알람이 꺼진 일정(AlarmMinutesBefore &lt; 0)은 뺍니다. 할 일 알람은 TodoAlarms.Collect 로 만든 일정을 함께 넘깁니다.</para>
    /// </remarks>
    public static class AlarmSchedule
    {
        #region Public API

        /// <summary>results 를 비우고 [from, to) 의 알람을 이른 순으로 max 개까지 채웁니다. 채운 수.</summary>
        public static int Collect(IReadOnlyList<ScheduleEntry> entries, DateTime from, DateTime to, int max, List<AlarmInstance> results)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();
            if (entries == null || to <= from || max <= 0)
            {
                return 0;
            }

            List<ScheduleOccurrence> occurrences = new List<ScheduleOccurrence>();
            for (int i = 0; i < entries.Count; i++)
            {
                ScheduleEntry entry = entries[i];
                if (entry == null || entry.HasAlarm == false)
                {
                    continue;
                }

                //== 알람이 [from, to) 에 드는 발생은 시작이 [from + 앞당김, to + 앞당김) 에 든다
                TimeSpan lead = TimeSpan.FromMinutes(entry.AlarmMinutesBefore);
                occurrences.Clear();
                ScheduleRecurrence.Expand(entry, from + lead, to + lead, occurrences);
                for (int j = 0; j < occurrences.Count; j++)
                {
                    DateTime alarmAt = occurrences[j].StartAt - lead;
                    if (alarmAt >= from && alarmAt < to)
                    {
                        results.Add(new AlarmInstance(entry, occurrences[j].StartAt, alarmAt));
                    }
                }
            }

            results.Sort((a, b) =>
            {
                int byTime = a.AlarmAt.CompareTo(b.AlarmAt);
                return byTime != 0 ? byTime : a.Entry.Id.CompareTo(b.Entry.Id);
            });
            if (results.Count > max)
            {
                results.RemoveRange(max, results.Count - max);
            }

            return results.Count;
        }

        #endregion
    }

    /// <summary>울릴 알람 하나: 어느 일정의 어느 발생이 언제 울리는지.</summary>
    public readonly struct AlarmInstance
    {
        public AlarmInstance(ScheduleEntry entry, DateTime startAt, DateTime alarmAt)
        {
            Entry = entry;
            StartAt = startAt;
            AlarmAt = alarmAt;
        }

        public ScheduleEntry Entry { get; }

        /// <summary>그 발생의 시작 시각.</summary>
        public DateTime StartAt { get; }

        public DateTime AlarmAt { get; }
    }
}
