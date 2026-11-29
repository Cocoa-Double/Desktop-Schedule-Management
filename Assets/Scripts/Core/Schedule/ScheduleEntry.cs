using System;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 일정 하나. 저장 직렬화를 위해 필드는 public으로 둔다.
    /// </summary>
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

        public DateTime AlarmAt
        {
            get { return StartAt.AddMinutes(-AlarmMinutesBefore); }
        }

        #endregion
    }
}
