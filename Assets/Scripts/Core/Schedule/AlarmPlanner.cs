using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 일정 목록에서 울려야 할 알람을 계산한다. 타이머는 갖지 않고, 호출 측이 다음 알람까지의 지연을 받아 예약한 뒤 CollectDue를 부른다.
    /// </summary>
    /// <remarks>
    /// 일정이 추가·수정·삭제되면 Rebuild를 다시 호출해야 한다. 이미 울린 알람은 (일정 Id, 알람 시각) 기준으로 기억하므로,
    /// 일정 시각을 바꾸면 새 시각에 다시 울린다. 앱이 꺼져 있는 동안 지나간 알람은 MissedGrace 이내면 울리고 그보다 오래되면 건너뛴다.
    /// 반복 일정은 다음 발생 하나만 기다리고, 울리면 그다음 발생을 바로 이어 기다린다. AlarmTriggered 에는 그 발생의 시각을 가진 일정 복사본이 온다.
    /// Snooze 로 울린 알람을 N분 뒤에 한 번 더 울릴 수 있다. 다시 울림은 메모리에만 두고(앱을 끄면 사라짐), 일정이 지워지거나 알람이 꺼지면 버린다.
    /// </remarks>
    public sealed class AlarmPlanner
    {
        #region Nested Types

        private readonly struct PendingAlarm
        {
            //== 알릴 일정. 반복 일정이면 그 발생의 시각을 가진 복사본
            public readonly ScheduleEntry Entry;

            //== Rebuild 시점의 알람 시각 스냅샷 (Entry가 이후 수정돼도 기준이 흔들리지 않게)
            public readonly long AlarmTicks;

            //== 저장된 원래 일정. 반복이면 울린 뒤 다음 발생을 찾는 데 쓴다
            public readonly ScheduleEntry Source;

            //== 다시 울림(Snooze). 울려도 처리 기록을 남기지 않고 다음 발생도 잇지 않는다
            public readonly bool IsSnooze;

            public PendingAlarm(ScheduleEntry entry, long alarmTicks, ScheduleEntry source, bool isSnooze = false)
            {
                Entry = entry;
                AlarmTicks = alarmTicks;
                Source = source;
                IsSnooze = isSnooze;
            }
        }

        #endregion

        #region Static

        public static readonly TimeSpan DefaultMissedGrace = TimeSpan.FromMinutes(10);

        #endregion

        #region Fields

        private readonly IClock _clock;

        private readonly TimeSpan _missedGrace;

        //== 알람 시각 오름차순 (같으면 Id 오름차순)
        private readonly List<PendingAlarm> _pending = new List<PendingAlarm>();

        //== 이미 울렸거나 건너뛴 알람 시각
        private readonly Dictionary<long, long> _handledTicksById = new Dictionary<long, long>();

        private readonly HashSet<long> _aliveIds = new HashSet<long>();

        private readonly List<long> _staleIds = new List<long>();

        //== 기다리는 다시 울림. Rebuild 때 _pending 에 다시 넣는다
        private readonly List<PendingAlarm> _snoozes = new List<PendingAlarm>();

        #endregion

        #region Events

        //== CollectDue에서 알람이 울렸을 때
        public event Action<ScheduleEntry> AlarmTriggered;

        #endregion

        #region Properties

        public int PendingCount
        {
            get { return _pending.Count; }
        }

        public TimeSpan MissedGrace
        {
            get { return _missedGrace; }
        }

        #endregion

        #region Initialization

        public AlarmPlanner(IClock clock, TimeSpan? missedGrace = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _missedGrace = missedGrace ?? DefaultMissedGrace;

            if (_missedGrace < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(missedGrace), "missedGrace는 0 이상이어야 한다.");
            }
        }

        #endregion

        #region Public API

        /// <summary>
        /// 일정 목록으로 대기 알람을 다시 계산한다. 반환값은 대기 중인 알람 수.
        /// </summary>
        public int Rebuild(IReadOnlyList<ScheduleEntry> entries)
        {
            _pending.Clear();
            _aliveIds.Clear();

            long skipBeforeTicks = (_clock.Now - _missedGrace).Ticks;

            if (entries != null)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    ScheduleEntry entry = entries[i];
                    if (entry == null || entry.HasAlarm == false)
                    {
                        continue;
                    }

                    _aliveIds.Add(entry.Id);
                    if (entry.IsRepeating)
                    {
                        AddNextRepeating(entry, skipBeforeTicks);
                        continue;
                    }

                    long alarmTicks = entry.AlarmAt.Ticks;

                    if (IsHandled(entry.Id, alarmTicks))
                    {
                        continue;
                    }

                    //== 유예 시간보다 오래 지난 알람은 울리지 않고 처리된 것으로 기록
                    if (alarmTicks < skipBeforeTicks)
                    {
                        _handledTicksById[entry.Id] = alarmTicks;
                        continue;
                    }

                    _pending.Add(new PendingAlarm(entry, alarmTicks, entry));
                }
            }

            //== 다시 울림: 일정이 남아 있고 알람이 켜져 있을 때만
            for (int i = _snoozes.Count - 1; i >= 0; i--)
            {
                if (_aliveIds.Contains(_snoozes[i].Entry.Id) == false || _snoozes[i].AlarmTicks < skipBeforeTicks)
                {
                    _snoozes.RemoveAt(i);
                    continue;
                }

                _pending.Add(_snoozes[i]);
            }

            _pending.Sort(Compare);
            RemoveStaleHandled();
            return _pending.Count;
        }

        /// <summary>
        /// 현재 시각까지 도래한 알람을 시각 순서대로 results에 추가하고 AlarmTriggered를 발행한다.
        /// </summary>
        public int CollectDue(List<ScheduleEntry> results)
        {
            long nowTicks = _clock.Now.Ticks;
            int count = 0;

            while (_pending.Count > 0 && _pending[0].AlarmTicks <= nowTicks)
            {
                PendingAlarm alarm = _pending[0];
                _pending.RemoveAt(0);
                if (alarm.IsSnooze)
                {
                    RemoveSnooze(alarm);
                    results?.Add(alarm.Entry);
                    count++;
                    AlarmTriggered?.Invoke(alarm.Entry);
                    continue;
                }

                _handledTicksById[alarm.Entry.Id] = alarm.AlarmTicks;

                results?.Add(alarm.Entry);
                count++;
                AlarmTriggered?.Invoke(alarm.Entry);

                //== 반복이면 다음 발생을 이어 기다린다. 오래 지난 발생(절전 등)은 건너뛴다
                if (alarm.Source.IsRepeating)
                {
                    long minTicks = Math.Max(alarm.AlarmTicks + 1, (_clock.Now - _missedGrace).Ticks);
                    if (TryGetNextAlarm(alarm.Source, minTicks, out long nextTicks, out ScheduleEntry next))
                    {
                        InsertSorted(new PendingAlarm(next, nextTicks, alarm.Source));
                    }
                }
            }

            return count;
        }

        /// <summary>
        /// 울린 알람을 minutes 분 뒤에 한 번 더 울린다. entry 는 AlarmTriggered 로 받은 일정(반복이면 그 발생의 복사본)을 넘긴다.
        /// </summary>
        /// <returns>다시 울릴 시각.</returns>
        public DateTime Snooze(ScheduleEntry entry, int minutes)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            DateTime at = _clock.Now.AddMinutes(Math.Max(1, minutes));
            PendingAlarm alarm = new PendingAlarm(entry, at.Ticks, entry, true);

            //== 같은 일정의 다시 울림은 하나만 둔다
            for (int i = _snoozes.Count - 1; i >= 0; i--)
            {
                if (_snoozes[i].Entry.Id == entry.Id)
                {
                    _pending.Remove(_snoozes[i]);
                    _snoozes.RemoveAt(i);
                }
            }

            _snoozes.Add(alarm);
            InsertSorted(alarm);
            return at;
        }

        public bool TryGetNextAlarmAt(out DateTime alarmAt)
        {
            if (_pending.Count == 0)
            {
                alarmAt = default(DateTime);
                return false;
            }

            alarmAt = new DateTime(_pending[0].AlarmTicks);
            return true;
        }

        /// <summary>
        /// 다음 알람까지 남은 시간. 이미 도래했으면 0.
        /// </summary>
        public bool TryGetDelayToNext(out TimeSpan delay)
        {
            if (TryGetNextAlarmAt(out DateTime alarmAt) == false)
            {
                delay = default(TimeSpan);
                return false;
            }

            delay = alarmAt - _clock.Now;
            if (delay < TimeSpan.Zero)
            {
                delay = TimeSpan.Zero;
            }

            return true;
        }

        #endregion

        #region Private Helpers

        //== 반복 일정의 다음 알람 하나. 마지막으로 울린 발생은 다시 넣지 않는다
        private void AddNextRepeating(ScheduleEntry entry, long minTicks)
        {
            if (TryGetNextAlarm(entry, minTicks, out long alarmTicks, out ScheduleEntry occurrence) == false)
            {
                return;
            }

            if (IsHandled(entry.Id, alarmTicks) && TryGetNextAlarm(entry, alarmTicks + 1, out alarmTicks, out occurrence) == false)
            {
                return;
            }

            _pending.Add(new PendingAlarm(occurrence, alarmTicks, entry));
        }

        //== 알람 시각이 minTicks 이후인 첫 발생
        private static bool TryGetNextAlarm(ScheduleEntry entry, long minAlarmTicks, out long alarmTicks, out ScheduleEntry occurrence)
        {
            alarmTicks = 0;
            occurrence = null;
            DateTime minStart = new DateTime(minAlarmTicks).AddMinutes(entry.AlarmMinutesBefore);
            if (ScheduleRecurrence.TryGetNextStart(entry, minStart, out DateTime start) == false)
            {
                return false;
            }

            occurrence = new ScheduleOccurrence(entry, start, start + (entry.EndAt - entry.StartAt)).ToEntry();
            alarmTicks = occurrence.AlarmAt.Ticks;
            return true;
        }

        private void InsertSorted(PendingAlarm alarm)
        {
            int index = 0;
            while (index < _pending.Count && Compare(_pending[index], alarm) <= 0)
            {
                index++;
            }

            _pending.Insert(index, alarm);
        }

        private void RemoveSnooze(PendingAlarm alarm)
        {
            for (int i = 0; i < _snoozes.Count; i++)
            {
                if (_snoozes[i].Entry.Id == alarm.Entry.Id && _snoozes[i].AlarmTicks == alarm.AlarmTicks)
                {
                    _snoozes.RemoveAt(i);
                    return;
                }
            }
        }

        private bool IsHandled(long id, long alarmTicks)
        {
            return _handledTicksById.TryGetValue(id, out long handledTicks) && handledTicks == alarmTicks;
        }

        private static int Compare(PendingAlarm a, PendingAlarm b)
        {
            int result = a.AlarmTicks.CompareTo(b.AlarmTicks);
            return result != 0 ? result : a.Entry.Id.CompareTo(b.Entry.Id);
        }

        //== 삭제되었거나 알람이 꺼진 일정의 기록 정리
        private void RemoveStaleHandled()
        {
            _staleIds.Clear();
            foreach (long id in _handledTicksById.Keys)
            {
                if (_aliveIds.Contains(id) == false)
                {
                    _staleIds.Add(id);
                }
            }

            for (int i = 0; i < _staleIds.Count; i++)
            {
                _handledTicksById.Remove(_staleIds[i]);
            }
        }

        #endregion
    }
}
