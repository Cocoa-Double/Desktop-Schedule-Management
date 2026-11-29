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
    /// </remarks>
    public sealed class AlarmPlanner
    {
        #region Nested Types

        private readonly struct PendingAlarm
        {
            public readonly ScheduleEntry Entry;

            //== Rebuild 시점의 알람 시각 스냅샷 (Entry가 이후 수정돼도 기준이 흔들리지 않게)
            public readonly long AlarmTicks;

            public PendingAlarm(ScheduleEntry entry, long alarmTicks)
            {
                Entry = entry;
                AlarmTicks = alarmTicks;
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

                    _pending.Add(new PendingAlarm(entry, alarmTicks));
                }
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
                _handledTicksById[alarm.Entry.Id] = alarm.AlarmTicks;

                results?.Add(alarm.Entry);
                count++;
                AlarmTriggered?.Invoke(alarm.Entry);
            }

            return count;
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
