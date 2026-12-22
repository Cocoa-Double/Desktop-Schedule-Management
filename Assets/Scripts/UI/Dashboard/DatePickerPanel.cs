using System;
using System.Globalization;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 날짜 칸 아래에 펼치는 작은 달력. 시간 고르기를 켜면 시·분 칸(TimeGrid)과 확인 단추가 붙는다.
    /// </summary>
    /// <remarks>
    /// 창 위에 따로 띄우는 대신 칸 바로 아래에 끼워 넣는다. IMGUI 는 겹친 창의 입력 순서가 까다로워서,
    /// 같은 레이아웃 흐름 안에 그리는 편이 스크롤·클릭 통과 판정과도 잘 맞는다.
    /// 칸은 줄 너비를 7 로 똑같이 나눠 숫자 열이 맞게 그린다. 보이는 주는 그 달이 걸친 주만(4~6주),
    /// 앞뒤 달 날짜는 회색으로 보이기만 하고 누를 수 없다.
    /// 열기·닫기와 줄 수가 바뀌는 조작(달 넘기기, 시간 스위치)은 DeferredActions 로 다음 Layout 에 반영한다.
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
        private GUIStyle _cellSunday;
        private GUIStyle _cellSaturday;

        private static readonly Color SundayColor = new Color(0.85f, 0.29f, 0.27f);
        private static readonly Color SaturdayColor = new Color(0.17f, 0.46f, 0.80f);
        private GUIStyle _box;
        private GUIStyle _monthTitle;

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

        /// <summary>
        /// 미뤄 둔 열기·닫기를 반영합니다(Layout 에서만). IsOpen 으로 화면 구성을 정하기 전에 부릅니다. Draw 도 처음에 부릅니다.
        /// </summary>
        public void Sync()
        {
            _deferred.RunOnLayout();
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
            DrawMonthHeader(styles, today);
            GUILayout.Space(styles.Px(4f));
            result = DrawDays(styles, today, result);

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

        #region Private Helpers - Draw

        //== [◀] 2026년 12월 [▶] [오늘] — 단추 자리는 고정, 가운데 제목만 남은 너비를 쓴다
        private void DrawMonthHeader(UiStyles styles, DateTime today)
        {
            float height = styles.Px(28f);
            float arrow = styles.Px(32f);
            float todayWidth = Mathf.Max(styles.Px(56f), styles.SecondaryButton.CalcSize(new GUIContent(Texts.Get("common.today"))).x + styles.Px(8f));
            Rect line = GUILayoutUtility.GetRect(0f, height, GUILayout.ExpandWidth(true));

            if (UiControls.Button(new Rect(line.x, line.y, arrow, height), "◀", styles.SecondaryButton))
            {
                _deferred.Add(() => _month = _month.AddMonths(-1));
            }

            float titleRight = line.xMax - todayWidth - arrow - styles.Px(4f);
            GUI.Label(new Rect(line.x + arrow, line.y, titleRight - line.x - arrow, height), FormatMonth(_month), _monthTitle);
            if (UiControls.Button(new Rect(titleRight, line.y, arrow, height), "▶", styles.SecondaryButton))
            {
                _deferred.Add(() => _month = _month.AddMonths(1));
            }

            if (UiControls.Button(new Rect(line.xMax - todayWidth, line.y, todayWidth, height), Texts.Get("common.today"), styles.SecondaryButton))
            {
                DateTime target = today.Date;
                _deferred.Add(() =>
                {
                    _month = new DateTime(target.Year, target.Month, 1);
                    _selected = target;
                });
            }
        }

        private Result DrawDays(UiStyles styles, DateTime today, Result result)
        {
            float nameHeight = styles.Px(20f);
            Rect names = GUILayoutUtility.GetRect(0f, nameHeight, GUILayout.ExpandWidth(true));
            float width = names.width / 7f;
            for (int i = 0; i < 7; i++)
            {
                DayOfWeek dayOfWeek = (DayOfWeek)(((int)_firstDayOfWeek + i) % 7);
                _dayName.normal.textColor = dayOfWeek == DayOfWeek.Sunday ? SundayColor : dayOfWeek == DayOfWeek.Saturday ? SaturdayColor : UiTheme.InkMuted;
                GUI.Label(new Rect(names.x + width * i, names.y, width, nameHeight), _dayNames[i], _dayName);
            }

            DateTime gridStart = CalendarGrid.GetGridStart(_month, _firstDayOfWeek);
            int weeks = CalendarGrid.GetWeekCount(_month, _firstDayOfWeek);
            float cellHeight = styles.Px(28f);
            for (int week = 0; week < weeks; week++)
            {
                Rect line = GUILayoutUtility.GetRect(0f, cellHeight, GUILayout.ExpandWidth(true));
                for (int column = 0; column < 7; column++)
                {
                    DateTime day = gridStart.AddDays(week * 7 + column);
                    Rect cell = new Rect(line.x + width * column + 1f, line.y + 1f, width - 2f, cellHeight - 2f);
                    string label = day.Day.ToString(CultureInfo.InvariantCulture);

                    //== 앞뒤 달 날짜는 자리만 채운다(회색, 누를 수 없음)
                    if (day.Month != _month.Month)
                    {
                        GUI.Label(cell, label, _cellOther);
                        continue;
                    }

                    GUIStyle style = day == _selected ? _cellSelected
                        : day == today.Date ? _cellToday
                        : day.DayOfWeek == DayOfWeek.Sunday ? _cellSunday
                        : day.DayOfWeek == DayOfWeek.Saturday ? _cellSaturday
                        : _cell;
                    if (UiControls.Button(cell, label, style) == false)
                    {
                        continue;
                    }

                    if (_allowTime)
                    {
                        DateTime picked = day;
                        _deferred.Add(() => _selected = picked);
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

            return result;
        }

        private Result DrawTimeAndButtons(UiStyles styles, Result result)
        {
            //== [시간 지정 스위치]   14:30
            GUILayout.BeginHorizontal();
            bool hasTime = UiControls.LayoutSwitch(Texts.Get("picker.time"), _hasTime, styles);
            if (hasTime != _hasTime)
            {
                _deferred.Add(() => _hasTime = hasTime);
            }

            GUILayout.FlexibleSpace();
            if (_hasTime)
            {
                GUILayout.Label(TimeGrid.Format(_hour, _minute), _monthTitle, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(26f)));
            }

            GUILayout.EndHorizontal();
            if (_hasTime)
            {
                TimeGrid.Draw(styles, ref _hour, ref _minute, out _);
            }

            GUILayout.Space(styles.Px(6f));

            //== [확인] [날짜 비우기] [취소]
            GUILayout.BeginHorizontal();
            if (UiControls.LayoutButton(Texts.Get("picker.ok"), styles.Button, GUILayout.Height(styles.Px(UiControls.FieldHeight))))
            {
                result = Result.Picked;
                Close();
            }

            if (_allowClear && UiControls.LayoutButton(Texts.Get("picker.clear"), styles.SecondaryButton, GUILayout.Height(styles.Px(UiControls.FieldHeight))))
            {
                result = Result.Cleared;
                Close();
            }

            if (UiControls.LayoutButton(Texts.Get("common.cancel"), styles.SecondaryButton, GUILayout.Height(styles.Px(UiControls.FieldHeight))))
            {
                Close();
            }

            GUILayout.EndHorizontal();
            return result;
        }

        #endregion

        #region Private Helpers - Styles

        private static string FormatMonth(DateTime month)
        {
            return Texts.FormatDate(month, "format.month_title");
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

            //== 흰 상자 위에 날짜는 바탕 없이 숫자만(마우스를 올리면 옅게), 고른 날만 칠한다. 일요일 빨강·토요일 파랑(월간 달력과 같게)
            _source = styles.Row;
            _cell = Cell(styles.Row);
            _cell.normal.background = null;
            _cellSunday = new GUIStyle(_cell);
            SetTextColor(_cellSunday, SundayColor);
            _cellSaturday = new GUIStyle(_cell);
            SetTextColor(_cellSaturday, SaturdayColor);
            _cellSelected = Cell(styles.SelectedRow);
            _cellToday = Cell(styles.Row);
            _cellToday.fontStyle = FontStyle.Bold;
            _cellToday.normal.background = null;
            SetTextColor(_cellToday, UiTheme.Accent);
            _cellOther = Cell(styles.Row);
            _cellOther.normal.background = null;
            _cellOther.hover.background = null;
            _cellOther.active.background = null;
            SetTextColor(_cellOther, UiTheme.WithAlpha(UiTheme.InkMuted, 0.45f));
            _dayName = new GUIStyle(styles.SmallLabel) { alignment = TextAnchor.MiddleCenter, wordWrap = false, margin = new RectOffset(), padding = new RectOffset() };
            _monthTitle = new GUIStyle(styles.StrongLabel) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            _box = new GUIStyle(styles.PickerPanel)
            {
                padding = new RectOffset(styles.PxInt(8f), styles.PxInt(8f), styles.PxInt(8f), styles.PxInt(8f)),
                margin = new RectOffset(styles.TextField.margin.left, styles.TextField.margin.right, styles.PxInt(4f), styles.PxInt(6f))
            };
        }

        private static GUIStyle Cell(GUIStyle source)
        {
            return new GUIStyle(source)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                margin = new RectOffset(),
                padding = new RectOffset()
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
