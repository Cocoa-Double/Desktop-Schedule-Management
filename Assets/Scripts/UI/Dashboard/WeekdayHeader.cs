using System;
using System.Globalization;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 달력 위 요일 이름 줄. 현재 언어의 한 주 시작 요일부터 7개 요일과 짧은 이름을 들고 있습니다.
    /// </summary>
    /// <remarks>
    /// 그리기 전에 Refresh 를 부릅니다. 언어(Texts.Version)가 바뀌었을 때만 다시 만듭니다.
    /// 작은 달력(DatePickerPanel)과 월 달력(ScheduleMonthView)이 같이 씁니다.
    /// </remarks>
    public sealed class WeekdayHeader
    {
        #region Static Fields

        //== 날짜 숫자 글(1~31). 칸마다 매번 ToString 하지 않게 한 번만 만든다
        private static readonly string[] DayNumbers = CreateDayNumbers();

        #endregion

        #region Fields

        private readonly string[] _names = new string[7];
        private readonly DayOfWeek[] _days = new DayOfWeek[7];
        private int _version = -1;
        private DayOfWeek _firstDayOfWeek = DayOfWeek.Sunday;

        #endregion

        #region Properties

        /// <summary>한 주의 첫 요일(첫 열).</summary>
        public DayOfWeek FirstDayOfWeek
        {
            get { return _firstDayOfWeek; }
        }

        #endregion

        #region Public API

        /// <summary>언어가 바뀌었으면 요일 이름을 다시 만듭니다. 다시 만들었으면 true.</summary>
        public bool Refresh()
        {
            if (_version == Texts.Version)
            {
                return false;
            }

            DateTimeFormatInfo format = (Texts.Culture ?? CultureInfo.InvariantCulture).DateTimeFormat;
            _firstDayOfWeek = format.FirstDayOfWeek;
            for (int i = 0; i < 7; i++)
            {
                _days[i] = (DayOfWeek)(((int)_firstDayOfWeek + i) % 7);
                _names[i] = format.AbbreviatedDayNames[(int)_days[i]];
            }

            _version = Texts.Version;
            return true;
        }

        /// <summary>column 번째 열(0~6)의 요일.</summary>
        public DayOfWeek DayAt(int column)
        {
            return _days[column];
        }

        /// <summary>column 번째 열(0~6)의 짧은 요일 이름.</summary>
        public string NameAt(int column)
        {
            return _names[column];
        }

        /// <summary>달력 칸의 날짜 숫자 글(InvariantCulture). day 는 1~31.</summary>
        public static string DayNumber(int day)
        {
            return day >= 1 && day < DayNumbers.Length ? DayNumbers[day] : day.ToString(CultureInfo.InvariantCulture);
        }

        #endregion

        #region Private Helpers

        private static string[] CreateDayNumbers()
        {
            string[] numbers = new string[32];
            for (int i = 1; i < numbers.Length; i++)
            {
                numbers[i] = i.ToString(CultureInfo.InvariantCulture);
            }

            return numbers;
        }

        #endregion
    }
}
