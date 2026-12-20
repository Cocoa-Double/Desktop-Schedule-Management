using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Work
{
    /// <summary>지금이 업무 시간의 어디쯤인지.</summary>
    public enum WorkPeriod
    {
        //== 업무 모드를 쓰지 않음
        Disabled = 0,

        //== 업무 시간
        Work = 1,

        //== 업무 시간 안의 휴식 시간대(점심 등)
        Break = 2,

        //== 업무 시간 밖(퇴근 후, 쉬는 날)
        OffDuty = 3
    }

    /// <summary>
    /// 하루 안의 시간대(분 단위, 0~1439). 끝이 시작보다 이르면 자정을 넘는 시간대로 본다(예: 22:00~06:00).
    /// </summary>
    public readonly struct TimeWindow
    {
        #region Fields

        public readonly int StartMinutes;
        public readonly int EndMinutes;

        #endregion

        #region Initialization

        public TimeWindow(int startMinutes, int endMinutes)
        {
            StartMinutes = WorkHours.ClampMinutes(startMinutes);
            EndMinutes = WorkHours.ClampMinutes(endMinutes);
        }

        #endregion

        #region Properties

        /// <summary>시작과 끝이 같으면 비어 있는 시간대.</summary>
        public bool IsEmpty
        {
            get { return StartMinutes == EndMinutes; }
        }

        public bool IsOvernight
        {
            get { return EndMinutes < StartMinutes; }
        }

        #endregion

        #region Public API

        /// <summary>하루 안의 분(0~1439)이 시간대 안인지. 시작은 포함, 끝은 뺀다.</summary>
        public bool Contains(int minuteOfDay)
        {
            if (IsEmpty)
            {
                return false;
            }

            return IsOvernight ? minuteOfDay >= StartMinutes || minuteOfDay < EndMinutes : minuteOfDay >= StartMinutes && minuteOfDay < EndMinutes;
        }

        #endregion
    }

    /// <summary>
    /// 업무 모드의 출근·퇴근 시각, 일하는 요일, 휴식 시간대로 지금이 업무 시간인지 가립니다.
    /// </summary>
    /// <remarks>
    /// 설정값만 보고 계산할 뿐, 실제 출퇴근이나 자리에 있었는지는 감지하지도 기록하지도 않는다(ARCHITECTURE §0).
    /// 퇴근이 출근보다 이르면(야간 근무) 자정 넘어 이어지는 근무로 보고, 요일은 출근한 날로 따진다.
    /// 휴식 시간대는 업무 시간 안일 때만 휴식이다.
    /// </remarks>
    public sealed class WorkHours
    {
        #region Constants

        public const int MinutesPerDay = 24 * 60;

        //== 요일 비트(DayOfWeek 순서, 일요일이 0번 비트)
        public const int Weekdays = 0b0111110;
        public const int MondayToSaturday = 0b1111110;
        public const int EveryDay = 0b1111111;

        #endregion

        #region Fields

        private readonly List<TimeWindow> _breaks = new List<TimeWindow>();

        #endregion

        #region Initialization

        public WorkHours(bool isEnabled, int startMinutes, int endMinutes, int dayMask = Weekdays, IEnumerable<TimeWindow> breaks = null)
        {
            IsEnabled = isEnabled;
            Shift = new TimeWindow(startMinutes, endMinutes);
            DayMask = dayMask & EveryDay;
            if (breaks != null)
            {
                foreach (TimeWindow window in breaks)
                {
                    if (window.IsEmpty == false)
                    {
                        _breaks.Add(window);
                    }
                }
            }
        }

        #endregion

        #region Properties

        public bool IsEnabled { get; }

        /// <summary>출근~퇴근.</summary>
        public TimeWindow Shift { get; }

        /// <summary>일하는 요일 비트.</summary>
        public int DayMask { get; }

        public IReadOnlyList<TimeWindow> Breaks
        {
            get { return _breaks; }
        }

        #endregion

        #region Public API

        public static int ClampMinutes(int minutes)
        {
            minutes %= MinutesPerDay;
            return minutes < 0 ? minutes + MinutesPerDay : minutes;
        }

        public bool IsWorkDay(DayOfWeek day)
        {
            return (DayMask & (1 << (int)day)) != 0;
        }

        /// <summary>now 가 업무 시간(휴식 포함)인지.</summary>
        public bool IsOnShift(DateTime now)
        {
            if (IsEnabled == false || Shift.IsEmpty)
            {
                return false;
            }

            int minute = now.Hour * 60 + now.Minute;
            if (Shift.Contains(minute) == false)
            {
                return false;
            }

            //== 야간 근무의 자정 뒤 부분은 전날 출근한 것으로 본다
            bool isAfterMidnight = Shift.IsOvernight && minute < Shift.EndMinutes;
            DayOfWeek startDay = isAfterMidnight ? now.AddDays(-1).DayOfWeek : now.DayOfWeek;
            return IsWorkDay(startDay);
        }

        public WorkPeriod GetPeriod(DateTime now)
        {
            if (IsEnabled == false)
            {
                return WorkPeriod.Disabled;
            }

            if (IsOnShift(now) == false)
            {
                return WorkPeriod.OffDuty;
            }

            int minute = now.Hour * 60 + now.Minute;
            for (int i = 0; i < _breaks.Count; i++)
            {
                if (_breaks[i].Contains(minute))
                {
                    return WorkPeriod.Break;
                }
            }

            return WorkPeriod.Work;
        }

        /// <summary>쉬는 상태로 볼 시간인지(휴식 시간대 또는 업무 시간 밖). 업무 모드를 안 쓰면 false.</summary>
        public static bool IsRestPeriod(WorkPeriod period)
        {
            return period == WorkPeriod.Break || period == WorkPeriod.OffDuty;
        }

        /// <summary>"HH:mm".</summary>
        public static string Format(int minutes)
        {
            minutes = ClampMinutes(minutes);
            return $"{minutes / 60:00}:{minutes % 60:00}";
        }

        #endregion
    }
}
