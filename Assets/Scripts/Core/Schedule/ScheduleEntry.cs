using System;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 일정 하나. 저장 직렬화를 위해 필드는 public으로 둔다.
    /// </summary>
    /// <remarks>
    /// 저장소에서 받은 일정을 고쳤으면 반드시 IScheduleRepository.Upsert 로 다시 넣는다. 그래야 저장되고 수정 시각이 갱신된다.
    /// 구글 캘린더에는 사용자가 연동 메뉴를 눌렀을 때만 올린다. 올린 적 없거나 올린 뒤 고친 일정이 대상이다(NeedsGooglePush).
    /// 공유(IsShared)를 켠 일정은 앱 전용 '공유 캘린더'에 따로 올린다(NeedsSharedPush). 공유를 끄면 공유 캘린더에서 지운다(NeedsSharedRemove).
    /// 구글·공유 캘린더 일정 ID 는 그 기기에서 올린 기록이라 동기화로 다른 기기 값이 들어와도 이 기기 것을 지킨다(ScheduleBook.ApplySync).
    /// 반복 일정은 StartTicks·EndTicks 가 첫 번째 반복이고, 날짜마다의 시각은 ScheduleRecurrence 가 펼친다. 고치면 모든 반복이 함께 바뀐다.
    /// 시작과 끝은 다른 날이어도 된다(여러 날 일정). 종일 일정의 끝은 마지막 날 23:59 다.
    /// 음력(IsLunar)이면 날짜는 양력으로 저장하고, 매월·매년 반복만 음력 날짜를 따른다(LunarCalendar). 반복이 없으면 화면에 음력 날짜를 함께 보일 뿐이다.
    /// </remarks>
    [Serializable]
    public sealed class ScheduleEntry
    {
        #region Fields

        public long Id;

        //== 기기 사이에서 같은 항목을 찾는 전역 ID(SyncIds.NewItemId). 한 번 정하면 바뀌지 않고, 비어 있으면 저장소가 채운다
        public string SyncId;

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

        //== 일정 색(ScheduleColors 의 Id). 비어 있으면 기본색
        public string Color;

        //== 남은 날(D-3, D-Day, D+2)을 목록·달력에 보일지
        public bool IsDDay;

        //== 장소와 링크. 비어 있으면 없음
        public string Location;

        public string Link;

        //== 음력 일정인지. 매월·매년 반복이 음력 날짜를 따른다
        public bool IsLunar;

        //== 구글 캘린더 일정 ID. 비어 있으면 아직 올리지 않음
        public string GoogleEventId;

        //== 구글에 올린 내용이 어느 수정 시각(UpdatedTicks) 기준인지. UpdatedTicks 와 같으면 최신 상태로 올라가 있음
        public long GoogleSyncedTicks;

        //== 공유 캘린더에 올릴지. 사용자가 고르고 다른 기기와 동기화된다
        public bool IsShared;

        //== 공유 캘린더 일정 ID. 비어 있으면 올라가 있지 않음
        public string SharedEventId;

        //== 공유 캘린더에 올린 내용이 어느 수정 시각 기준인지
        public long SharedSyncedTicks;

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

        /// <summary>음력 날짜를 따라 반복하는지(음력 매월·매년).</summary>
        public bool IsLunarRepeating
        {
            get { return IsLunar && (Repeat == ScheduleRepeat.Monthly || Repeat == ScheduleRepeat.Yearly); }
        }

        /// <summary>시작과 끝이 다른 날인지(여러 날 일정).</summary>
        public bool IsMultiDay
        {
            get { return EndAt.Date > StartAt.Date; }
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

        /// <summary>공유 캘린더에 올라가 있는지.</summary>
        public bool HasSharedEvent
        {
            get { return string.IsNullOrEmpty(SharedEventId) == false; }
        }

        /// <summary>공유 캘린더에 올려야 하는지. 공유를 켰고 올린 적 없거나 올린 뒤에 고쳤으면 true.</summary>
        public bool NeedsSharedPush
        {
            get { return IsShared && (HasSharedEvent == false || SharedSyncedTicks != UpdatedTicks); }
        }

        /// <summary>공유를 껐는데 공유 캘린더에 남아 있어 지워야 하는지.</summary>
        public bool NeedsSharedRemove
        {
            get { return IsShared == false && HasSharedEvent; }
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
