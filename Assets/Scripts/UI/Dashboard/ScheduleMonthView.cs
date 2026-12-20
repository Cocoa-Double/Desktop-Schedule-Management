using System;
using System.Collections.Generic;
using System.Globalization;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 일정 탭의 월간 달력. 그 달이 걸친 주(4~6주) 칸에 날짜와 그날 일정 수(●), 기한인 안 끝낸 할 일 수(☐)를 보여 주고, 칸을 누르면 그 날을 알린다.
    /// </summary>
    /// <remarks>
    /// 주 시작 요일과 요일 이름은 현재 언어의 문화권(Texts.Culture)을 따른다.
    /// 일정 수는 저장소가 바뀌거나 달이 바뀔 때 Layout 에서만 다시 센다.
    /// </remarks>
    public sealed class ScheduleMonthView
    {
        #region Constants

        //== 칸 아래 표시(일정 점, 할 일 상자) 크기(UI 크기 1배 기준)
        private const float MarkIconSize = 10f;

        #endregion

        #region Fields

        private readonly IScheduleRepository _repository;
        private readonly List<ScheduleOccurrence> _occurrences = new List<ScheduleOccurrence>();
        private readonly int[] _counts = new int[CalendarGrid.Days];
        private readonly ITodoRepository _todos;
        private readonly int[] _todoCounts = new int[CalendarGrid.Days];
        private readonly string[] _dayNames = new string[7];

        private DateTime _loadedGridStart;
        private bool _isDirty = true;
        private int _dayNamesVersion = -1;
        private DayOfWeek _firstDayOfWeek = DayOfWeek.Sunday;

        //== 칸 모양. 원본이 바뀌면(배율, 언어) 다시 만든다
        private GUIStyle _source;
        private GUIStyle _cell;
        private GUIStyle _cellSelected;
        private GUIStyle _cellToday;
        private GUIStyle _cellOther;
        private GUIStyle _dayName;
        private GUIStyle _markText;

        #endregion

        #region Initialization

        /// <param name="todos">기한 있는 할 일 수도 칸에 보입니다. null 이면 일정만. 바뀜 알림은 ScheduleTab 이 MarkDirty 로 전합니다.</param>
        public ScheduleMonthView(IScheduleRepository repository, ITodoRepository todos = null)
        {
            _todos = todos;
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        }

        #endregion

        #region Public API

        public void MarkDirty()
        {
            _isDirty = true;
        }

        /// <param name="month">보여 줄 달(그 달의 아무 날).</param>
        /// <param name="selected">고른 날(강조).</param>
        /// <param name="today">오늘(테두리 강조).</param>
        /// <param name="onPick">칸을 눌렀을 때. 다음 Layout 에 적용하도록 호출한 쪽이 미룬다.</param>
        public void Draw(UiStyles styles, DateTime month, DateTime selected, DateTime today, Action<DateTime> onPick)
        {
            EnsureStyles(styles);
            RefreshDayNames();

            DateTime gridStart = CalendarGrid.GetGridStart(month, _firstDayOfWeek);
            if (Event.current.type == EventType.Layout && (_isDirty || gridStart != _loadedGridStart))
            {
                ScheduleRecurrence.Collect(_repository.GetAll(), gridStart, gridStart.AddDays(CalendarGrid.Days), _occurrences);
                CalendarGrid.CountByDay(_occurrences, gridStart, CalendarGrid.Days, _counts);
                TodoCalendar.CountDue(_todos?.GetAll(), gridStart, CalendarGrid.Days, _todoCounts);
                _loadedGridStart = gridStart;
                _isDirty = false;
            }

            //== 칸 너비는 줄 너비를 7 로 똑같이 나눈다(글자 길이에 따라 열이 어긋나지 않게)
            float nameHeight = styles.Px(22f);
            Rect names = GUILayoutUtility.GetRect(0f, nameHeight, GUILayout.ExpandWidth(true));
            float width = names.width / 7f;
            for (int i = 0; i < 7; i++)
            {
                GUI.Label(new Rect(names.x + width * i, names.y, width, nameHeight), _dayNames[i], _dayName);
            }

            //== 그 달이 걸친 주만 보인다. 앞뒤 달 날짜는 회색으로 자리만 채우고 누를 수 없다
            int weeks = CalendarGrid.GetWeekCount(month, _firstDayOfWeek);
            float cellHeight = styles.Px(50f);
            for (int week = 0; week < weeks; week++)
            {
                Rect line = GUILayoutUtility.GetRect(0f, cellHeight, GUILayout.ExpandWidth(true));
                for (int column = 0; column < 7; column++)
                {
                    int index = week * 7 + column;
                    DateTime day = _loadedGridStart.AddDays(index);
                    Rect cell = new Rect(line.x + width * column + 1f, line.y + 1f, width - 2f, cellHeight - 2f);
                    if (day.Month != month.Month)
                    {
                        GUI.Label(cell, day.Day.ToString(CultureInfo.InvariantCulture), _cellOther);
                        continue;
                    }

                    GUIStyle style = day == selected.Date ? _cellSelected : day == today.Date ? _cellToday : _cell;
                    if (UiControls.Button(cell, day.Day.ToString(CultureInfo.InvariantCulture), style))
                    {
                        onPick?.Invoke(day);
                    }

                    DrawMarks(styles, cell, _counts[index], _todoCounts[index]);
                }
            }
        }

        #endregion

        #region Private Helpers

        //== 칸 아래쪽에 [● 일정 수] [☐ 할 일 수] 를 그림으로. 글꼴 기호는 작은 크기에서 뭉개져 직접 그린다
        private void DrawMarks(UiStyles styles, Rect cell, int scheduleCount, int todoCount)
        {
            if (Event.current.type != EventType.Repaint || (scheduleCount == 0 && todoCount == 0))
            {
                return;
            }

            float icon = Mathf.Round(styles.Px(MarkIconSize));
            float gap = styles.Px(2f);
            float spacing = styles.Px(5f);
            string scheduleText = scheduleCount.ToString(CultureInfo.InvariantCulture);
            string todoText = todoCount.ToString(CultureInfo.InvariantCulture);
            float scheduleWidth = scheduleCount > 0 ? icon + gap + _markText.CalcSize(new GUIContent(scheduleText)).x : 0f;
            float todoWidth = todoCount > 0 ? icon + gap + _markText.CalcSize(new GUIContent(todoText)).x : 0f;
            float total = scheduleWidth + todoWidth + (scheduleWidth > 0f && todoWidth > 0f ? spacing : 0f);

            float lineHeight = Mathf.Max(icon, _markText.lineHeight);
            float y = cell.yMax - styles.Px(5f) - lineHeight;
            float x = Mathf.Round(cell.center.x - total * 0.5f);
            float iconY = Mathf.Round(y + (lineHeight - icon) * 0.5f);
            if (scheduleCount > 0)
            {
                float dot = Mathf.Round(icon * 0.7f);
                UiControls.DrawRounded(new Rect(x + (icon - dot) * 0.5f, iconY + (icon - dot) * 0.5f, dot, dot), UiTheme.Accent, dot * 0.5f);
                GUI.Label(new Rect(x + icon + gap, y, scheduleWidth - icon - gap + 1f, lineHeight), scheduleText, _markText);
                x += scheduleWidth + spacing;
            }

            if (todoCount > 0)
            {
                GUI.DrawTexture(new Rect(x, iconY, icon, icon), UiTextures.Checkbox(false), ScaleMode.StretchToFill, true);
                GUI.Label(new Rect(x + icon + gap, y, todoWidth - icon - gap + 1f, lineHeight), todoText, _markText);
            }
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
            _isDirty = true;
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
            _cellOther.normal.background = null;
            _cellOther.hover.background = null;
            _cellOther.active.background = null;
            SetTextColor(_cellOther, UiTheme.WithAlpha(UiTheme.InkMuted, 0.45f));
            _dayName = new GUIStyle(styles.SmallLabel) { alignment = TextAnchor.MiddleCenter, wordWrap = false, margin = new RectOffset(), padding = new RectOffset() };
            _markText = new GUIStyle(styles.SmallLabel) { alignment = TextAnchor.MiddleLeft, wordWrap = false, margin = new RectOffset(), padding = new RectOffset(), clipping = TextClipping.Overflow };
        }

        private static GUIStyle Cell(GUIStyle source)
        {
            return new GUIStyle(source)
            {
                alignment = TextAnchor.UpperCenter,
                wordWrap = false,
                margin = new RectOffset(),
                padding = new RectOffset(2, 2, 4, 2)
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
