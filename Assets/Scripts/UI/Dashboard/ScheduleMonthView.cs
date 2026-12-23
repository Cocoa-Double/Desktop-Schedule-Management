using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 일정 탭의 월간 달력. 휴대폰 달력처럼 날짜 칸 안에 일정 이름을 막대로 쌓아, 어떤 일정이 어느 날에 있는지 한눈에 보이게 합니다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>여러 날 일정은 주 줄을 가로지르는 한 막대, 종일 일정은 진한 막대, 시각 있는 일정은 옅은 막대, 기한인 안 끝낸 할 일은 네모 상자가 붙은 회색 막대입니다.</item>
    /// <item>일정 막대는 그 일정의 색(ScheduleColors, 기본은 파랑)으로 칠합니다. 밝은 색(바나나)의 진한 막대는 글을 진하게 씁니다. D-Day 일정은 이름 앞에 D-3 같은 남은 날을 붙입니다.</item>
    /// <item>칸에 다 들어가지 않으면 마지막 줄에 '+n' 을 씁니다(배치 규칙은 MonthEventLayout). 창을 키우면 칸이 커져 더 많이 보입니다.</item>
    /// <item>일요일 빨강, 토요일 파랑, 오늘은 파란 동그라미, 고른 날은 칸 바탕을 칠합니다. 앞뒤 달 날짜와 일정은 흐리게 보입니다.</item>
    /// <item>막대를 누르면 그 일정(할 일)을 열고, 칸의 빈 곳을 누르면 그날 목록을 엽니다.</item>
    /// <item>하루 탭처럼 끝낸 할 일도 보이게 만들면(includeDoneTodos), 끝낸 할 일은 끝낸 날에 체크된 상자가 붙은 흐린 막대로 놓입니다(안 끝낸 할 일 아래).</item>
    /// <item>막대에 커서를 잠시 올리면 제목, 날짜·시간, 반복, 알람, 장소, 링크, 메모를 툴팁으로 보입니다(할 일은 기한과 메모).</item>
    /// </list>
    /// 주 시작 요일과 요일 이름은 현재 언어의 문화권(Texts.Culture)을 따릅니다.
    /// 일정은 저장소가 바뀌거나 달이 바뀔 때 Layout 에서만 다시 읽고, 막대 배치는 칸 크기가 바뀔 때 Repaint 에서 다시 정합니다(마우스 이벤트는 같은 배치를 씀).
    /// </remarks>
    public sealed class ScheduleMonthView
    {
        #region Constants

        //== UI 크기 1배 기준 크기
        private const float DayNameHeight = 20f;
        private const float DayNumberHeight = 20f;
        //== 칩 글자(12px)가 위아래로 잘리지 않는 높이
        private const float LaneHeight = 19f;
        private const float LaneGap = 2f;
        private const float MinRowHeight = 44f;

        //== 할 일은 같은 날 일정 아래에
        private const int TodoOrder = 1;
        private const int DoneTodoOrder = 2;

        //== 툴팁 메모는 이만큼까지만(넘으면 … 로 줄임)
        private const int TooltipMemoChars = 240;
        private const int TooltipMemoLines = 6;

        private static readonly Color SundayColor = new Color(0.85f, 0.29f, 0.27f);
        private static readonly Color SaturdayColor = new Color(0.17f, 0.46f, 0.80f);

        #endregion

        #region Fields

        private readonly IScheduleRepository _repository;
        private readonly ITodoRepository _todos;

        //== 끝낸 할 일도 끝낸 날에 보일지(하루 탭)
        private readonly bool _isDoneTodoVisible;
        private readonly string[] _dayNames = new string[7];
        private readonly DayOfWeek[] _dayOfWeeks = new DayOfWeek[7];

        //== 달력에 놓을 항목과, 같은 번호의 원본(일정 발생 또는 할 일)
        private readonly List<ScheduleOccurrence> _occurrences = new List<ScheduleOccurrence>();
        private readonly List<MonthItem> _items = new List<MonthItem>();
        private readonly List<ItemSource> _sources = new List<ItemSource>();
        private readonly List<MonthBar> _bars = new List<MonthBar>();

        //== 항목 번호별 툴팁 글. 처음 올렸을 때 만들고, 다시 읽거나 언어가 바뀌면 비운다
        private readonly List<string> _tooltips = new List<string>();
        private int _tooltipsVersion = -1;
        private readonly StringBuilder _tooltipBuilder = new StringBuilder();
        private readonly int[] _more = new int[CalendarGrid.Days];

        private DateTime _loadedGridStart;
        private int _loadedWeeks;
        private int _laidOutLanes;
        private bool _isDirty = true;
        private bool _isLayoutDirty = true;
        private int _dayNamesVersion = -1;
        private DayOfWeek _firstDayOfWeek = DayOfWeek.Sunday;

        //== D-Day 를 셀 오늘(Draw 마다 받음)
        private DateTime _today;

        //== 글 모양. 원본이 바뀌면(배율, 언어) 다시 만든다
        private GUIStyle _source;
        private GUIStyle _dayName;
        private GUIStyle _dayNumber;
        private GUIStyle _chipText;
        private GUIStyle _chipTextOnAccent;
        private GUIStyle _chipTextMuted;
        private GUIStyle _moreText;

        #endregion

        #region Initialization

        /// <param name="todos">기한 있는 할 일도 칸에 보입니다. null 이면 일정만. 바뀜 알림은 쓰는 쪽이 MarkDirty 로 전합니다.</param>
        /// <param name="includeDoneTodos">끝낸 할 일도 끝낸 날에 보입니다(하루 탭).</param>
        public ScheduleMonthView(IScheduleRepository repository, ITodoRepository todos = null, bool includeDoneTodos = false)
        {
            _todos = todos;
            _isDoneTodoVisible = includeDoneTodos;
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        }

        #endregion

        #region Public API

        public void MarkDirty()
        {
            _isDirty = true;
        }

        /// <param name="month">보여 줄 달(그 달의 아무 날).</param>
        /// <param name="selected">고른 날(칸 바탕 강조).</param>
        /// <param name="today">오늘(파란 동그라미).</param>
        /// <param name="onPickDay">칸의 빈 곳을 눌렀을 때. 다음 Layout 에 적용하도록 호출한 쪽이 미룹니다.</param>
        /// <param name="onPickEntry">일정 막대를 눌렀을 때(일정, 그 막대가 있는 날).</param>
        /// <param name="onPickTodo">할 일 막대를 눌렀을 때(할 일 Id).</param>
        public void Draw(UiStyles styles, DateTime month, DateTime selected, DateTime today, Action<DateTime> onPickDay, Action<ScheduleEntry, DateTime> onPickEntry, Action<long> onPickTodo)
        {
            EnsureStyles(styles);
            RefreshDayNames();
            _today = today.Date;

            DateTime gridStart = CalendarGrid.GetGridStart(month, _firstDayOfWeek);
            int weeks = CalendarGrid.GetWeekCount(month, _firstDayOfWeek);
            if (Event.current.type == EventType.Layout && (_isDirty || gridStart != _loadedGridStart || weeks != _loadedWeeks))
            {
                Load(gridStart, weeks);
            }

            DrawDayNames(styles);

            //== 남은 높이를 주 줄 수로 나눈다(창을 키우면 칸이 커져 막대가 더 보임)
            //== Layout 때의 rect 는 자리 잡기용이라 크기 계산·배치는 Repaint 에서만 한다(마우스 이벤트는 마지막 Repaint 의 배치를 씀)
            Rect grid = GUILayoutUtility.GetRect(0f, styles.Px(MinRowHeight) * weeks, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            float columnWidth = grid.width / 7f;
            float rowHeight = grid.height / Mathf.Max(1, _loadedWeeks);
            int lanes = Mathf.Max(1, Mathf.FloorToInt((rowHeight - styles.Px(DayNumberHeight) - styles.Px(LaneGap)) / (styles.Px(LaneHeight) + styles.Px(LaneGap))));
            if (Event.current.type == EventType.Repaint && (_isLayoutDirty || lanes != _laidOutLanes))
            {
                MonthEventLayout.Layout(_items, _loadedGridStart, _loadedWeeks, lanes, _bars, _more);
                _laidOutLanes = lanes;
                _isLayoutDirty = false;
            }

            DrawCells(styles, grid, columnWidth, rowHeight, month, selected, today);
            DrawBars(styles, grid, columnWidth, rowHeight, month, onPickEntry, onPickTodo);
            DrawCellButtons(grid, columnWidth, rowHeight, onPickDay);
        }

        #endregion

        #region Private Helpers - Load

        private void Load(DateTime gridStart, int weeks)
        {
            DateTime gridEnd = gridStart.AddDays(weeks * 7);
            _items.Clear();
            _sources.Clear();

            ScheduleRecurrence.Collect(_repository.GetAll(), gridStart, gridEnd, _occurrences);
            for (int i = 0; i < _occurrences.Count; i++)
            {
                _items.Add(MonthItem.FromOccurrence(_occurrences[i], 0));
                _sources.Add(new ItemSource(_occurrences[i], null));
            }

            IReadOnlyList<TodoEntry> todos = _todos?.GetAll();
            if (todos != null)
            {
                for (int i = 0; i < todos.Count; i++)
                {
                    TodoEntry todo = todos[i];

                    //== 끝낸 할 일: 끝낸 날에(하루 탭에서만)
                    if (todo != null && todo.IsDone)
                    {
                        if (_isDoneTodoVisible && todo.DoneTicks > 0)
                        {
                            DateTime doneAt = new DateTime(todo.DoneTicks);
                            if (doneAt.Date >= gridStart && doneAt.Date < gridEnd)
                            {
                                _items.Add(new MonthItem(doneAt.Date, doneAt.Date, false, doneAt.TimeOfDay, DoneTodoOrder));
                                _sources.Add(new ItemSource(default, todo));
                            }
                        }

                        continue;
                    }

                    if (todo == null || todo.Due.HasValue == false || todo.Due.Value.Date < gridStart || todo.Due.Value.Date >= gridEnd)
                    {
                        continue;
                    }

                    DateTime day = todo.Due.Value.Date;
                    _items.Add(new MonthItem(day, day, false, todo.DueTime ?? TimeSpan.FromDays(1), TodoOrder));
                    _sources.Add(new ItemSource(default, todo));
                }
            }

            //== 이전 배치는 번호가 맞지 않으므로 다음 Repaint 에서 다시 정할 때까지 비운다
            _bars.Clear();
            _tooltips.Clear();
            Array.Clear(_more, 0, _more.Length);
            _loadedGridStart = gridStart;
            _loadedWeeks = weeks;
            _isDirty = false;
            _isLayoutDirty = true;
        }

        #endregion

        #region Private Helpers - Draw

        private void DrawDayNames(UiStyles styles)
        {
            float height = styles.Px(DayNameHeight);
            Rect names = GUILayoutUtility.GetRect(0f, height, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            float width = names.width / 7f;
            for (int i = 0; i < 7; i++)
            {
                _dayName.normal.textColor = DayColor(_dayOfWeeks[i], UiTheme.InkMuted);
                GUI.Label(new Rect(names.x + width * i, names.y, width, height), _dayNames[i], _dayName);
            }

            UiControls.DrawLine(new Rect(names.x, names.yMax - 1f, names.width, 1f), UiTheme.RowBorder);
        }

        //== 칸 바탕(고른 날), 주 사이 선, 날짜 숫자(오늘은 동그라미), '+n'
        private void DrawCells(UiStyles styles, Rect grid, float columnWidth, float rowHeight, DateTime month, DateTime selected, DateTime today)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            float numberHeight = styles.Px(DayNumberHeight);
            float laneHeight = styles.Px(LaneHeight);
            float laneGap = styles.Px(LaneGap);
            Vector2 mouse = Event.current.mousePosition;
            for (int week = 0; week < _loadedWeeks; week++)
            {
                float y = grid.y + rowHeight * week;
                if (week > 0)
                {
                    UiControls.DrawLine(new Rect(grid.x, y, grid.width, 1f), UiTheme.WithAlpha(UiTheme.RowBorder, 0.7f));
                }

                for (int column = 0; column < 7; column++)
                {
                    int index = week * 7 + column;
                    DateTime day = _loadedGridStart.AddDays(index);
                    Rect cell = new Rect(grid.x + columnWidth * column, y, columnWidth, rowHeight);
                    bool isInMonth = day.Month == month.Month && day.Year == month.Year;

                    if (day == selected.Date)
                    {
                        UiControls.DrawRounded(Inset(cell, 1f), UiTheme.WithAlpha(UiTheme.Accent, 0.12f), styles.Px(6f));
                    }
                    else if (GUI.enabled && cell.Contains(mouse))
                    {
                        UiControls.DrawRounded(Inset(cell, 1f), UiTheme.WithAlpha(UiTheme.RowHover, 0.6f), styles.Px(6f));
                    }

                    string number = day.Day.ToString(CultureInfo.InvariantCulture);
                    Rect numberRect = new Rect(cell.x, cell.y + styles.Px(1f), cell.width, numberHeight);
                    if (day == today.Date)
                    {
                        float circle = numberHeight - styles.Px(1f);
                        Rect dot = new Rect(Mathf.Round(numberRect.center.x - circle * 0.5f), numberRect.y, circle, circle);
                        UiControls.DrawRounded(dot, UiTheme.Accent, circle * 0.5f);
                        _dayNumber.normal.textColor = UiTheme.InkOnAccent;
                        _dayNumber.fontStyle = FontStyle.Bold;
                        GUI.Label(dot, number, _dayNumber);
                        _dayNumber.fontStyle = FontStyle.Normal;
                    }
                    else
                    {
                        Color color = DayColor(day.DayOfWeek, UiTheme.Ink);
                        _dayNumber.normal.textColor = isInMonth ? color : UiTheme.WithAlpha(color, 0.4f);
                        GUI.Label(numberRect, number, _dayNumber);
                    }

                    int more = _more[index];
                    if (more > 0)
                    {
                        Rect moreRect = new Rect(cell.x + styles.Px(2f), cell.y + numberHeight + laneGap + (laneHeight + laneGap) * (_laidOutLanes - 1), cell.width - styles.Px(4f), laneHeight);
                        _moreText.normal.textColor = UiTheme.WithAlpha(UiTheme.InkMuted, isInMonth ? 1f : 0.5f);
                        GUI.Label(moreRect, "+" + more.ToString(CultureInfo.InvariantCulture), _moreText);
                        UiTooltip.Register(moreRect, Texts.Format("tooltip.more", more));
                    }
                }
            }
        }

        //== 일정·할 일 막대. 막대는 칸보다 먼저 눌리도록 칸 단추보다 앞서 그린다
        private void DrawBars(UiStyles styles, Rect grid, float columnWidth, float rowHeight, DateTime month, Action<ScheduleEntry, DateTime> onPickEntry, Action<long> onPickTodo)
        {
            float numberHeight = styles.Px(DayNumberHeight);
            float laneHeight = styles.Px(LaneHeight);
            float laneGap = styles.Px(LaneGap);
            float side = styles.Px(2f);
            float radius = styles.Px(4f);
            bool isRepaint = Event.current.type == EventType.Repaint;
            for (int i = 0; i < _bars.Count; i++)
            {
                MonthBar bar = _bars[i];
                if (bar.Item >= _sources.Count || bar.Week >= _loadedWeeks)
                {
                    continue;
                }

                ItemSource source = _sources[bar.Item];
                MonthItem item = _items[bar.Item];
                DateTime firstDay = _loadedGridStart.AddDays(bar.Week * 7 + bar.Column);
                float x = grid.x + columnWidth * bar.Column + (bar.IsCutBefore ? 0f : side);
                float xMax = grid.x + columnWidth * (bar.Column + bar.Span) - (bar.IsCutAfter ? 0f : side);
                Rect rect = new Rect(x, grid.y + rowHeight * bar.Week + numberHeight + laneGap + (laneHeight + laneGap) * bar.Lane, xMax - x, laneHeight);

                if (isRepaint)
                {
                    bool isInMonth = firstDay.Month == month.Month || _loadedGridStart.AddDays(bar.Week * 7 + bar.Column + bar.Span - 1).Month == month.Month;
                    DrawChip(styles, rect, source, item, bar, radius, isInMonth ? 1f : 0.45f);
                    UiTooltip.Register(rect, GetTooltip(bar.Item));
                }

                if (UiControls.Button(rect, string.Empty, GUIStyle.none))
                {
                    if (source.Todo != null)
                    {
                        onPickTodo?.Invoke(source.Todo.Id);
                    }
                    else
                    {
                        onPickEntry?.Invoke(source.Occurrence.Entry, source.Occurrence.StartAt.Date);
                    }
                }
            }
        }

        //== 항목의 툴팁 글(한 번 만들어 둔다)
        private string GetTooltip(int index)
        {
            if (_tooltipsVersion != Texts.Version)
            {
                _tooltips.Clear();
                _tooltipsVersion = Texts.Version;
            }

            while (_tooltips.Count < _sources.Count)
            {
                _tooltips.Add(null);
            }

            if (index < 0 || index >= _tooltips.Count)
            {
                return null;
            }

            if (_tooltips[index] == null)
            {
                _tooltips[index] = BuildTooltip(_sources[index]);
            }

            return _tooltips[index];
        }

        //== 일정: 제목(D-Day) / 날짜·시간 / ↻ 반복 / 알람 / 장소 / 링크 / 메모. 할 일: 내용 / 기한 / 메모
        private string BuildTooltip(ItemSource source)
        {
            StringBuilder builder = _tooltipBuilder;
            builder.Clear();
            if (source.Todo != null)
            {
                TodoEntry todo = source.Todo;
                builder.Append(string.IsNullOrWhiteSpace(todo.Text) ? Texts.Get("schedule.untitled") : todo.Text.Trim());
                if (todo.Due.HasValue)
                {
                    string due = Texts.FormatDate(todo.Due.Value, "format.day_title");
                    if (todo.DueTime.HasValue)
                    {
                        due += " " + DateTimeInput.FormatTime(todo.Due.Value.Date + todo.DueTime.Value);
                    }

                    builder.Append('\n').Append(Texts.Format("todo.due", due));
                }

                if (todo.IsDone && todo.DoneTicks > 0)
                {
                    DateTime doneAt = new DateTime(todo.DoneTicks);
                    builder.Append('\n').Append(Texts.Format("todo.done_at", Texts.FormatDate(doneAt, "format.day_title") + " " + DateTimeInput.FormatTime(doneAt)));
                }

                AppendMemo(builder, todo.Memo);
                return builder.ToString();
            }

            ScheduleOccurrence occurrence = source.Occurrence;
            ScheduleEntry entry = occurrence.Entry;
            if (entry == null)
            {
                return null;
            }

            builder.Append(string.IsNullOrWhiteSpace(entry.Title) ? Texts.Get("schedule.untitled") : entry.Title.Trim());
            if (entry.IsDDay)
            {
                builder.Append("  ").Append(FormatDDay(occurrence.StartAt, _today));
            }

            builder.Append('\n').Append(FormatTooltipTime(occurrence));
            if (entry.IsRepeating)
            {
                string repeat = ScheduleTab.FormatRepeatLabel(entry.Repeat);
                if (string.IsNullOrEmpty(repeat) == false)
                {
                    builder.Append('\n').Append("↻ ").Append(repeat);
                }
            }

            if (entry.HasAlarm)
            {
                builder.Append('\n').Append(Texts.Get("schedule.field.alarm")).Append(": ").Append(ScheduleTab.FormatAlarmLabel(entry.AlarmMinutesBefore));
            }

            AppendField(builder, "schedule.field.location", entry.Location);
            AppendField(builder, "schedule.field.link", entry.Link);
            AppendMemo(builder, entry.Memo);
            return builder.ToString();
        }

        //== 12월 23일 (수) 10:00 – 11:00 / 12월 24일 (목) · 종일 / 12월 31일 (목) – 1월 3일 (일) / 12월 23일 (수) 22:00 – 12월 24일 (목) 02:00
        private static string FormatTooltipTime(ScheduleOccurrence occurrence)
        {
            ScheduleEntry entry = occurrence.Entry;
            DateTime start = occurrence.StartAt;
            DateTime end = occurrence.EndAt < start ? start : occurrence.EndAt;

            //== 종일 일정의 끝이 다음 날 0시로 저장돼 있으면(가져온 일정) 그 전날까지다
            DateTime lastDay = entry.IsAllDay && end.TimeOfDay == TimeSpan.Zero && end > start ? end.AddMinutes(-1) : end;
            string startDay = Texts.FormatDate(start, "format.day_title");
            if (entry.IsAllDay)
            {
                return lastDay.Date > start.Date
                    ? startDay + " – " + Texts.FormatDate(lastDay, "format.day_title")
                    : startDay + " · " + Texts.Get("schedule.field.all_day");
            }

            if (end.Date > start.Date)
            {
                return startDay + " " + DateTimeInput.FormatTime(start) + " – " + Texts.FormatDate(end, "format.day_title") + " " + DateTimeInput.FormatTime(end);
            }

            return startDay + " " + DateTimeInput.FormatTime(start) + " – " + DateTimeInput.FormatTime(end);
        }

        //== 남은 날: 오늘이면 D-Day, 앞이면 D-3, 지났으면 D+2
        private static string FormatDDay(DateTime date, DateTime today)
        {
            int days = (date.Date - today.Date).Days;
            return days == 0 ? "D-Day" : days > 0 ? "D-" + days : "D+" + (-days);
        }

        //== '장소: 회의실 A' 처럼 이름과 값. 값이 비면 쓰지 않는다
        private static void AppendField(StringBuilder builder, string labelKey, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            builder.Append('\n').Append(Texts.Get(labelKey)).Append(": ").Append(value.Trim());
        }

        //== 메모는 한 줄 띄우고 앞부분만(줄 수·글자 수를 넘으면 … 로 줄임)
        private static void AppendMemo(StringBuilder builder, string memo)
        {
            if (string.IsNullOrWhiteSpace(memo))
            {
                return;
            }

            string text = memo.Trim().Replace("\r\n", "\n").Replace('\r', '\n');
            bool isCut = false;
            int lines = 0;
            int cut = -1;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n' && ++lines >= TooltipMemoLines)
                {
                    cut = i;
                    break;
                }
            }

            if (cut >= 0)
            {
                text = text.Substring(0, cut);
                isCut = true;
            }

            if (text.Length > TooltipMemoChars)
            {
                text = text.Substring(0, TooltipMemoChars);
                isCut = true;
            }

            builder.Append("\n\n").Append(Texts.Get("schedule.field.memo")).Append(": ").Append(text.TrimEnd());
            if (isCut)
            {
                builder.Append('…');
            }
        }

        private void DrawChip(UiStyles styles, Rect rect, ItemSource source, MonthItem item, MonthBar bar, float radius, float alpha)
        {
            bool isHover = GUI.enabled && rect.Contains(Event.current.mousePosition);
            Vector4 corners = new Vector4(bar.IsCutBefore ? 0f : radius, bar.IsCutAfter ? 0f : radius, bar.IsCutAfter ? 0f : radius, bar.IsCutBefore ? 0f : radius);
            GUIStyle text;
            Color fill;
            float textLeft = styles.Px(3f);
            if (source.Todo != null)
            {
                //== 끝낸 할 일은 더 옅게, 글도 흐리게
                bool isDone = source.Todo.IsDone;
                fill = UiTheme.WithAlpha(UiTheme.InkMuted, isDone ? (isHover ? 0.16f : 0.08f) : (isHover ? 0.26f : 0.16f));
                text = isDone ? _chipTextMuted : _chipText;
            }
            else if (item.IsAllDay || item.IsMultiDay)
            {
                ScheduleColors.Swatch swatch = ScheduleColors.Get(source.Occurrence.Entry?.Color);
                Color tint = ScheduleTab.ToColor(swatch);
                fill = isHover ? Color.Lerp(tint, Color.white, 0.12f) : tint;
                text = swatch.IsLight ? _chipText : _chipTextOnAccent;
            }
            else
            {
                Color tint = ScheduleTab.ToColor(ScheduleColors.Get(source.Occurrence.Entry?.Color));
                fill = UiTheme.WithAlpha(tint, isHover ? 0.32f : 0.2f);
                text = _chipText;
            }

            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, UiTheme.WithAlpha(fill, fill.a * alpha), Vector4.zero, corners);

            if (source.Todo != null)
            {
                float icon = Mathf.Round(rect.height - styles.Px(5f));
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(new Rect(rect.x + textLeft, Mathf.Round(rect.y + (rect.height - icon) * 0.5f), icon, icon), UiTextures.Checkbox(source.Todo.IsDone), ScaleMode.StretchToFill, true);
                GUI.color = Color.white;
                textLeft += icon + styles.Px(2f);
            }

            //== 앞 주에서 이어지는 토막은 이름을 다시 쓰지 않는다(휴대폰 달력처럼 줄 첫 칸이면 씀)
            if (bar.IsCutBefore && bar.Column > 0)
            {
                return;
            }

            Color color = text.normal.textColor;
            text.normal.textColor = UiTheme.WithAlpha(color, alpha);
            GUI.Label(new Rect(rect.x + textLeft, rect.y, rect.width - textLeft - styles.Px(2f), rect.height), Title(source), text);
            text.normal.textColor = color;
        }

        //== 칸의 빈 곳을 누르면 그날. 막대 단추가 먼저 그려져 막대 위의 누름은 막대가 받는다
        private void DrawCellButtons(Rect grid, float columnWidth, float rowHeight, Action<DateTime> onPickDay)
        {
            for (int week = 0; week < _loadedWeeks; week++)
            {
                for (int column = 0; column < 7; column++)
                {
                    Rect cell = new Rect(grid.x + columnWidth * column, grid.y + rowHeight * week, columnWidth, rowHeight);
                    if (UiControls.Button(cell, string.Empty, GUIStyle.none))
                    {
                        onPickDay?.Invoke(_loadedGridStart.AddDays(week * 7 + column));
                    }
                }
            }
        }

        private string Title(ItemSource source)
        {
            string title = source.Todo != null ? source.Todo.OneLineText : source.Occurrence.Entry?.Title;
            title = string.IsNullOrWhiteSpace(title) ? Texts.Get("schedule.untitled") : title.Trim();
            ScheduleEntry entry = source.Todo == null ? source.Occurrence.Entry : null;
            if (entry != null && entry.IsDDay)
            {
                int days = (source.Occurrence.StartAt.Date - _today).Days;
                title = (days == 0 ? "D-Day" : days > 0 ? "D-" + days : "D+" + (-days)) + " " + title;
            }

            return title;
        }

        private static Color DayColor(DayOfWeek day, Color normal)
        {
            return day == DayOfWeek.Sunday ? SundayColor : day == DayOfWeek.Saturday ? SaturdayColor : normal;
        }

        private static Rect Inset(Rect rect, float amount)
        {
            return new Rect(rect.x + amount, rect.y + amount, rect.width - amount * 2f, rect.height - amount * 2f);
        }

        #endregion

        #region Private Helpers - Styles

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
                _dayOfWeeks[i] = (DayOfWeek)(((int)_firstDayOfWeek + i) % 7);
                _dayNames[i] = format.AbbreviatedDayNames[(int)_dayOfWeeks[i]];
            }

            _dayNamesVersion = Texts.Version;
            _isDirty = true;
        }

        private void EnsureStyles(UiStyles styles)
        {
            if (_source == styles.SmallLabel)
            {
                return;
            }

            _source = styles.SmallLabel;
            int chipFont = Mathf.Max(styles.PxInt(UiStyles.MinFontSize), styles.SmallLabel.fontSize - 1);
            _dayName = Plain(styles.SmallLabel, TextAnchor.MiddleCenter);
            _dayNumber = Plain(styles.SmallLabel, TextAnchor.MiddleCenter);
            _chipText = Plain(styles.SmallLabel, TextAnchor.MiddleLeft);
            _chipText.fontSize = chipFont;
            _chipText.normal.textColor = UiTheme.Ink;
            _chipTextOnAccent = new GUIStyle(_chipText);
            _chipTextOnAccent.normal.textColor = UiTheme.InkOnAccent;
            _chipTextMuted = new GUIStyle(_chipText);
            _chipTextMuted.normal.textColor = UiTheme.InkMuted;
            _moreText = Plain(styles.SmallLabel, TextAnchor.MiddleLeft);
            _moreText.fontSize = chipFont;
            _moreText.fontStyle = FontStyle.Bold;
        }

        private static GUIStyle Plain(GUIStyle source, TextAnchor alignment)
        {
            return new GUIStyle(source)
            {
                alignment = alignment,
                wordWrap = false,
                clipping = TextClipping.Clip,
                margin = new RectOffset(),
                padding = new RectOffset(),
                richText = false
            };
        }

        #endregion

        #region Nested Types

        //== 막대의 원본. 할 일이면 Todo, 아니면 일정 발생
        private readonly struct ItemSource
        {
            public ItemSource(ScheduleOccurrence occurrence, TodoEntry todo)
            {
                Occurrence = occurrence;
                Todo = todo;
            }

            public ScheduleOccurrence Occurrence { get; }

            public TodoEntry Todo { get; }
        }

        #endregion
    }
}
