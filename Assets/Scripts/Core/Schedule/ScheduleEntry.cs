using System;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 일정 하나. 저장 직렬화를 위해 필드는 public으로 둔다.
    /// </summary>
    /// <remarks>
    /// 저장소에서 받은 일정을 고쳤으면 반드시 IScheduleRepository.Upsert 로 다시 넣는다. 그래야 저장되고 수정 시각이 갱신된다.
    /// 구글 캘린더에는 사용자가 연동 메뉴를 눌렀을 때만 올린다. 올린 적 없거나 올린 뒤 고친 일정이 대상이다(NeedsGooglePush).
    /// 반복 일정은 StartTicks·EndTicks 가 첫 번째 반복이고, 날짜마다의 시각은 ScheduleRecurrence 가 펼친다. 고치면 모든 반복이 함께 바뀐다.
    /// </remarks>
    [Serializable]
    public sealed class ScheduleEntry
    {
        #region Fields

        public long Id;

        public string Title;

        public string Memo;

        //== DateTime은 JsonUtility 직렬화가 안 되므로 Ticks로 보관
        public long StartTicks;

        public long EndTicks;

        public bool IsAllDay;

        //== 시작 몇 분 전에 알람을 울릴지. 음수면 알람 없음
        public int AlarmMinutesBefore = -1;

        //== 반복 규칙. None 이면 한 번
        //== 알람 소리. 빈 글은 설정의 기본 소리, "none" 은 소리 없음, 그 밖에는 소리 Id(IAlarmSounds)
        public string AlarmSound;

        public ScheduleRepeat Repeat;

        //== 반복 마지막 날(그날 포함, 0시). 0 이면 끝없이
        public long RepeatUntilTicks;

        //== 마지막으로 Upsert 된 시각. 저장소가 채운다
        public long UpdatedTicks;

        //== 구글 캘린더 일정 ID. 비어 있으면 아직 올리지 않음
        public string GoogleEventId;

        //== 구글에 올린 내용이 어느 수정 시각(UpdatedTicks) 기준인지. UpdatedTicks 와 같으면 최신 상태로 올라가 있음
        public long GoogleSyncedTicks;

        #endregion

        #region Properties

        public DateTime StartAt
        {
            get { return new DateTime(StartTicks); }
            set { StartTicks = value.Ticks; }
        }

        public DateTime EndAt
        {
            get { return new DateTime(EndTicks); }
            set { EndTicks = value.Ticks; }
        }

        public bool HasAlarm
        {
            get { return AlarmMinutesBefore >= 0; }
        }

        /// <summary>AlarmSound 가 '소리 없음' 인지.</summary>
        public bool IsAlarmSilent
        {
            get { return AlarmSound == AlarmSounds.None; }
        }

        public bool IsRepeating
        {
            get { return Repeat != ScheduleRepeat.None; }
        }

        /// <summary>반복 마지막 날. 없으면 null.</summary>
        public DateTime? RepeatUntil
        {
            get { return RepeatUntilTicks > 0 ? new DateTime(RepeatUntilTicks) : (DateTime?)null; }
            set { RepeatUntilTicks = value.HasValue ? value.Value.Date.Ticks : 0; }
        }

        public DateTime AlarmAt
        {
            get { return StartAt.AddMinutes(-AlarmMinutesBefore); }
        }

        /// <summary>구글 캘린더에 올린 적이 있는지.</summary>
        public bool HasGoogleEvent
        {
            get { return string.IsNullOrEmpty(GoogleEventId) == false; }
        }

        /// <summary>구글 연동 때 올려야 하는지. 올린 적 없거나, 올린 뒤에 고쳤으면 true.</summary>
        public bool NeedsGooglePush
        {
            get { return HasGoogleEvent == false || GoogleSyncedTicks != UpdatedTicks; }
        }

        #endregion

        #region Public API

        /// <summary>필드를 모두 복사한 새 일정. 편집 화면에서 원본을 건드리지 않고 고칠 때 쓴다.</summary>
        public ScheduleEntry Clone()
        {
            return (ScheduleEntry)MemberwiseClone();
        }

        #endregion
    }
}
