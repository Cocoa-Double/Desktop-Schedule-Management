using System;
using System.Globalization;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 날짜 칸 아래에 펼치는 작은 달력. 시간 고르기를 켜면 시·분 조절과 확인 단추가 붙는다.
    /// </summary>
    /// <remarks>
    /// 창 위에 따로 띄우는 대신 칸 바로 아래에 끼워 넣는다. IMGUI 는 겹친 창의 입력 순서가 까다로워서,
    /// 같은 레이아웃 흐름 안에 그리는 편이 스크롤·클릭 통과 판정과도 잘 맞는다.
    /// 열기·닫기와 줄 수가 바뀌는 조작은 DeferredActions 로 다음 Layout 에 반영한다.
    /// </remarks>
    public sealed class DatePickerPanel
    {
        #region Nested Types

        public enum Result
        {
            None,

            //== 날짜(와 시간)를 골랐다. SelectedDate, SelectedTime 을 읽는다
            Picked,

            //== 날짜를 비웠다(기한 없음)
            Cleared
        }

        #endregion

        #region Constants

        private const int MinuteStep = 5;

        #endregion

        #region Fields

        private readonly DeferredActions _deferred = new DeferredActions();
        private readonly string[] _dayNames = new string[7];
        private int _dayNamesVersion = -1;
        private DayOfWeek _firstDayOfWeek = DayOfWeek.Sunday;

        private bool _isOpen;
        private bool _allowTime;
        private bool _allowClear;
        private DateTime _month;
        private DateTime _selected;
        private bool _hasTime;
        private int _hour = 9;
        private int _minute;

        //== 칸 모양. 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _source;
        private GUIStyle _cell;
        private GUIStyle _cellSelected;
        private GUIStyle _cellToday;
        private GUIStyle _cellOther;
        private GUIStyle _dayName;
        private GUIStyle _box;
        private GUIStyle _centeredSource;
        private GUIStyle _centeredStrong;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _isOpen; }
        }

        public DateTime SelectedDate
        {
            get { return _selected.Date; }
        }

        /// <summary>시간을 골랐으면 그 시각, 아니면 null.</summary>
        public TimeSpan? SelectedTime
        {
            get { return _allowTime && _hasTime ? new TimeSpan(_hour, _minute, 0) : (TimeSpan?)null; }
        }

        #endregion

        #region Public API

        /// <summary>다음 Layout 에 연다.</summary>
        /// <param name="selected">처음 고른 날. 칸이 비었으면 오늘을 넘긴다.</param>
        /// <param name="time">처음 시각. null 이면 시간 고르기 꺼짐.</param>
        /// <param name="allowTime">시간 고르기 줄을 보일지. 끄면 날짜를 누르는 즉시 Picked.</param>
        /// <param name="allowClear">'날짜 비우기' 단추를 보일지.</param>
        public void Open(DateTime selected, TimeSpan? time, bool allowTime, bool allowClear)
        {
            _deferred.Add(() =>
            {
                _isOpen = true;
                _allowTime = allowTime;
                _allowClear = allowClear;
                _selected = selected.Date;
                _month = new DateTime(selected.Year, selected.Month, 1);
                _hasTime = time.HasValue;
                if (time.HasValue)
                {
                    _hour = Mathf.Clamp(time.Value.Hours, 0, 23);
                    _minute = Mathf.Clamp(time.Value.Minutes, 0, 59);
                }
            });
        }

        /// <summary>열려 있으면 닫고, 닫혀 있으면 연다.</summary>
        public void Toggle(DateTime selected, TimeSpan? time, bool allowTime, bool allowClear)
        {
            if (_isOpen)
            {
                Close();
                return;
            }

            Open(selected, time, allowTime, allowClear);
        }

        public void Close()
        {
            _deferred.Add(() => _isOpen = false);
        }

        /// <summary>펼쳐져 있으면 달력을 그린다. 고르면 닫히고 결과를 돌려준다.</summary>
        public Result Draw(UiStyles styles, DateTime today)
        {
            _deferred.RunOnLayout();
            if (_isOpen == false)
            {
                return Result.None;
            }

            EnsureStyles(styles);
            RefreshDayNames();

            Result result = Result.None;
            GUILayout.BeginVertical(_box);

            //== ◀ 2026년 12월 ▶  [오늘]
            GUILayout.BeginHorizontal();
            if (UiControls.LayoutButton("◀", styles.SecondaryButton, GUILayout.ExpandWidth(false)))
            {
                _deferred.Add(() => _month = _month.AddMonths(-1));
            }

            GUILayout.Label(FormatMonth(_month), CenteredStrong(styles), GUILayout.ExpandWidth(true));
            if (UiControls.LayoutButton("▶", styles.SecondaryButton, GUILayout.ExpandWidth(false)))
            {
                _deferred.Add(() => _month = _month.AddMonths(1));
            }

            if (UiControls.LayoutButton(Texts.Get("common.today"), styles.SecondaryButton, GUILayout.ExpandWidth(false)))
            {
                DateTime target = today.Date;
                _deferred.Add(() =>
                {
                    _month = new DateTime(target.Year, target.Month, 1);
                    _selected = target;
                });
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(styles.Px(4f));

            GUILayout.BeginHorizontal();
            for (int i = 0; i < 7; i++)
            {
                GUILayout.Label(_dayNames[i], _dayName, GUILayout.ExpandWidth(true));
            }

            GUILayout.EndHorizontal();

            DateTime gridStart = CalendarGrid.GetGridStart(_month, _firstDayOfWeek);
            float cellHeight = styles.Px(28f);
            for (int week = 0; week < CalendarGrid.Weeks; week++)
            {
                GUILayout.BeginHorizontal();
                for (int column = 0; column < 7; column++)
                {
                    DateTime day = gridStart.AddDays(week * 7 + column);
                    GUIStyle style = day == _selected ? _cellSelected : day == today.Date ? _cellToday : day.Month == _month.Month ? _cell : _cellOther;
                    if (UiControls.LayoutButton(day.Day.ToString(CultureInfo.InvariantCulture), style, GUILayout.ExpandWidth(true), GUILayout.Height(cellHeight)))
                    {
                        if (_allowTime)
                        {
                            DateTime picked = day;
                            _deferred.Add(() =>
                            {
                                _selected = picked;
                                _month = new DateTime(picked.Year, picked.Month, 1);
                            });
                        }
                        else
                        {
                            //== 날짜만 고르는 칸은 누르는 즉시 끝
                            _selected = day;
                            result = Result.Picked;
                            Close();
                        }
                    }
                }

                GUILayout.EndHorizontal();
            }

            if (_allowTime)
            {
                GUILayout.Space(styles.Px(6f));
                result = DrawTimeAndButtons(styles, result);
            }
            else if (_allowClear)
            {
                GUILayout.Space(styles.Px(6f));
                if (UiControls.LayoutButton(Texts.Get("picker.clear"), styles.SecondaryButton))
                {
                    result = Result.Cleared;
                    Close();
                }
            }

            GUILayout.EndVertical();
            return result;
        }

        #endregion

        #region Private Helpers

        private Result DrawTimeAndButtons(UiStyles styles, Result result)
        {
            //== [시간 지정 스위치]  ◀ 09 ▶ : ◀ 30 ▶
            GUILayout.BeginHorizontal();
            bool hasTime = UiControls.LayoutSwitch(Texts.Get("picker.time"), _hasTime, styles);
            if (hasTime != _hasTime)
            {
                _deferred.Add(() => _hasTime = hasTime);
            }

            GUILayout.FlexibleSpace();
            if (_hasTime)
            {
                if (UiControls.LayoutButton("◀", styles.SecondaryButton, GUILayout.ExpandWidth(false)))
                {
                    _hour = (_hour + 23) % 24;
                }

                GUILayout.Label(_hour.ToString("00", CultureInfo.InvariantCulture), CenteredStrong(styles), GUILayout.Width(styles.Px(30f)));
                if (UiControls.LayoutButton("▶", styles.SecondaryButton, GUILayout.ExpandWidth(false)))
                {
                    _hour = (_hour + 1) % 24;
                }

                GUILayout.Label(":", CenteredStrong(styles), GUILayout.ExpandWidth(false));
                if (UiControls.LayoutButton("◀", styles.SecondaryButton, GUILayout.ExpandWidth(false)))
                {
                    _minute = (_minute - MinuteStep + 60) % 60 / MinuteStep * MinuteStep;
                }

                GUILayout.Label(_minute.ToString("00", CultureInfo.InvariantCulture), CenteredStrong(styles), GUILayout.Width(styles.Px(30f)));
                if (UiControls.LayoutButton("▶", styles.SecondaryButton, GUILayout.ExpandWidth(false)))
                {
                    _minute = (_minute / MinuteStep * MinuteStep + MinuteStep) % 60;
                }
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(styles.Px(6f));

            //== [확인] [비우기] [닫기]
            GUILayout.BeginHorizontal();
            if (UiControls.LayoutButton(Texts.Get("picker.ok"), styles.Button, GUILayout.Height(styles.Px(30f))))
            {
                result = Result.Picked;
                Close();
            }

            if (_allowClear && UiControls.LayoutButton(Texts.Get("picker.clear"), styles.SecondaryButton, GUILayout.Height(styles.Px(30f))))
            {
                result = Result.Cleared;
                Close();
            }

            if (UiControls.LayoutButton(Texts.Get("common.cancel"), styles.SecondaryButton, GUILayout.Height(styles.Px(30f))))
            {
                Close();
            }

            GUILayout.EndHorizontal();
            return result;
        }

        private static string FormatMonth(DateTime month)
        {
            CultureInfo culture = Texts.Culture ?? CultureInfo.InvariantCulture;
            return month.ToString(culture.DateTimeFormat.YearMonthPattern, culture);
        }

        private GUIStyle CenteredStrong(UiStyles styles)
        {
            if (_centeredSource != styles.StrongLabel)
            {
                _centeredSource = styles.StrongLabel;
                _centeredStrong = new GUIStyle(styles.StrongLabel) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            }

            return _centeredStrong;
        }

        private void RefreshDayNames()
        {
            if (_dayNamesVersion == Texts.Version)
            {
                return;
            }

            DateTimeFormatInfo format = (Texts.Culture ?? CultureInfo.InvariantCulture).DateTimeFormat;
            _firstDayOfWeek = format.FirstDayOfWeek;
            for (int i = 0; i < 7; i++)
            {
                _dayNames[i] = format.AbbreviatedDayNames[((int)_firstDayOfWeek + i) % 7];
            }

            _dayNamesVersion = Texts.Version;
        }

        private void EnsureStyles(UiStyles styles)
        {
            if (_source == styles.Row)
            {
                return;
            }

            _source = styles.Row;
            _cell = Cell(styles.Row);
            _cellSelected = Cell(styles.SelectedRow);
            _cellToday = Cell(styles.Row);
            _cellToday.fontStyle = FontStyle.Bold;
            SetTextColor(_cellToday, UiTheme.Accent);
            _cellOther = Cell(styles.Row);
            SetTextColor(_cellOther, UiTheme.InkMuted);
            _dayName = new GUIStyle(styles.SmallLabel) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            _box = new GUIStyle(styles.SettingRow)
            {
                padding = new RectOffset(styles.PxInt(8f), styles.PxInt(8f), styles.PxInt(8f), styles.PxInt(8f)),
                margin = new RectOffset(0, 0, styles.PxInt(4f), styles.PxInt(6f))
            };
        }

        private static GUIStyle Cell(GUIStyle source)
        {
            return new GUIStyle(source)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                margin = new RectOffset(1, 1, 1, 1),
                padding = new RectOffset(2, 2, 2, 2)
            };
        }

        private static void SetTextColor(GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
        }

        #endregion
    }
}
