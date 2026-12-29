using System;
using System.Collections.Generic;
using System.Globalization;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// '하루' 탭. 머리줄 [◀] 날짜 [▶] [오늘] [달력] 아래에 고른 날의 일정·할 일·한 일을 모아 보여 줍니다.
    /// [달력] 을 누르면 그 아래에 달력(그날 일정, 할 일, 끝낸 할 일)을 펼칩니다. 처음에는 접혀 있습니다.
    /// 고른 날이 오늘이면 다음 일정, 집중 타이머, 안 읽은 메시지도 함께 보입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 접혀 있으면 ◀ ▶ 는 하루씩, 펼치면 한 달씩 옮깁니다.
    /// 달력 칸에는 일정 막대, 빈 상자가 붙은 할 일(그날 기한), 체크된 상자가 붙은 한 일(그날 끝냄)이 쌓입니다. 칸이나 막대를 누르면 그날을 고르고 달력을 접습니다.
    /// 아래 목록의 줄을 누르면 그 탭에서 열도록 이벤트로 알리고, 탭 전환은 DashboardView 가 합니다.
    /// 체크 상자는 바로 끝냄/안 끝냄으로 저장합니다. 한 일을 다시 안 끝냄으로 바꾸면 할 일 탭으로 돌아갑니다.
    /// </para>
    /// <para>
    /// '한 일' 은 사용자가 직접 끝낸 할 일과 그 끝낸 시각뿐입니다. 입력·자리 비움·앱 사용 같은 자동 기록은 만들지 않습니다(ARCHITECTURE §0).
    /// </para>
    /// <para>
    /// IMGUI 컨트롤 수가 Layout 과 다음 이벤트에서 같도록, 보여 줄 목록은 Layout 때만 다시 모읍니다. 상태 변경은 DeferredActions 로 미룹니다.
    /// 오늘의 '할 일' 은 안 끝낸 할 일 가운데 기한이 오늘이거나 지난 것, 그리고 기한이 없는 것입니다(기한 빠른 순, 최대 MaxTodos 줄).
    /// 다른 날은 그날이 기한인 안 끝낸 할 일입니다.
    /// </para>
    /// </remarks>
    public sealed class TodayTab
    {
        #region Constants

        private const int MaxTodos = 8;
        private const float CheckSize = 24f;

        //== 달력 크기(UI 크기 1배 기준). 한 칸에 일정·할 일·한 일 세 줄이 들어가는 높이
        private const float CalendarDayNameHeight = 20f;
        private const float CalendarRowHeight = 86f;
        private const float HeaderHeight = 32f;

        #endregion

        #region Fields

        private readonly IScheduleRepository _schedules;
        private readonly ITodoRepository _todos;
        private readonly FocusTimer _focus;
        private readonly Func<int> _unreadCount;
        private readonly IClock _clock;
        private readonly DeferredActions _deferred = new DeferredActions();
        private readonly ScheduleMonthView _calendar;

        //== 고른 날과 달력에 보이는 달(그 달 1일). 오늘을 따라가는 중이면 자정이 지나면 다음 날로 넘어간다
        private DateTime _day;
        private DateTime _month;
        private bool _isFollowingToday = true;

        //== 달력을 펼쳤는지(처음에는 접힘)
        private bool _isCalendarOpen;

        private readonly List<ScheduleOccurrence> _occurrences = new List<ScheduleOccurrence>();
        private readonly List<ScheduleOccurrence> _upcomingBuffer = new List<ScheduleOccurrence>();
        private readonly List<TodoEntry> _dayTodos = new List<TodoEntry>();
        private readonly List<TodoEntry> _doneTodos = new List<TodoEntry>();
        private int _hiddenTodoCount;
        private bool _hasNext;
        private ScheduleOccurrence _next;
        private int _unread;
        private Vector2 _scroll;

        //== 목록을 다시 모을지: 저장소가 바뀌었거나, 고른 날이 바뀌었거나, 1초가 지났을 때만(Layout 마다 모으지 않음)
        private bool _isDirty = true;
        private DateTime _refreshedDay;
        private long _refreshedSecond = -1L;

        //== 줄 글(일정, 할 일, 한 일). 목록을 다시 모을 때마다 _refreshVersion 을 올려 비운다
        private readonly RowTextCache _scheduleTexts = new RowTextCache();
        private readonly RowTextCache _todoTexts = new RowTextCache();
        private readonly RowTextCache _doneTexts = new RowTextCache();
        private int _refreshVersion;

        //== 지난 일정 줄(흐리게), 다음 일정 카드, 머리줄 제목(날짜 또는 달), 달력 아래 고른 날 제목
        private GUIStyle _rowSource;
        private GUIStyle _pastRow;
        private GUIStyle _nextCard;
        private GUIStyle _monthTitle;
        private GUIStyle _dayTitle;

        #endregion

        #region Events

        /// <summary>일정 줄을 눌렀다(일정 Id, 그 발생의 날짜).</summary>
        public event Action<long, DateTime> ScheduleOpened;

        /// <summary>고른 날에 일정이 없을 때 '+ 일정 추가'(그날).</summary>
        public event Action<DateTime> NewScheduleRequested;

        /// <summary>할 일 줄(글)을 눌렀다.</summary>
        public event Action<long> TodoOpened;

        /// <summary>'할 일 모두 보기'.</summary>
        public event Action TodosOpened;

        public event Action FocusOpened;

        public event Action NotificationsOpened;

        #endregion

        #region Initialization

        public TodayTab(IScheduleRepository schedules, ITodoRepository todos, FocusTimer focus, Func<int> unreadCount, IClock clock)
        {
            _schedules = schedules;
            _todos = todos;
            _focus = focus;
            _unreadCount = unreadCount;
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));

            _day = _clock.Now.Date;
            _month = new DateTime(_day.Year, _day.Month, 1);
            if (_schedules != null)
            {
                _calendar = new ScheduleMonthView(_schedules, _todos, true);
                _schedules.Changed += _calendar.MarkDirty;
                if (_todos != null)
                {
                    _todos.Changed += _calendar.MarkDirty;
                }
            }

            if (_schedules != null)
            {
                _schedules.Changed += MarkDirty;
            }

            if (_todos != null)
            {
                _todos.Changed += MarkDirty;
            }
        }

        #endregion

        #region Public API

        public void Draw(UiStyles styles, float contentWidth)
        {
            _deferred.RunOnLayout();
            if (Event.current.type == EventType.Layout)
            {
                RefreshIfNeeded();
            }

            EnsureStyles(styles);
            float listWidth = UiControls.ListWidth(contentWidth, styles);
            _scroll = UiControls.BeginVerticalScroll(_scroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(listWidth));

            DrawHeader(styles);
            if (_isCalendarOpen)
            {
                DrawCalendar(styles);
                DrawDayTitle(styles);
            }

            bool isToday = _day == _clock.Now.Date;
            if (isToday)
            {
                DrawNext(styles, listWidth);
            }

            DrawSchedules(styles, listWidth);
            DrawTodos(styles, isToday, listWidth);
            DrawDone(styles, listWidth);
            if (isToday)
            {
                DrawFocus(styles);
                DrawMessages(styles);
            }

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
        }

        #endregion

        #region Private Helpers - Draw

        //== [◀] 12월 16일 (수) [▶] [오늘] [달력]. 펼치면 제목은 달, ◀ ▶ 는 한 달씩, [달력] 은 강조색(누르면 접힘).
        //== 일정 탭 머리줄과 같은 배치: [오늘] 은 이미 오늘이면 빼고, 그 자리만큼 제목 칸을 넓혀 ▶ 를 오른쪽으로 붙인다(빈 칸을 남기지 않음)
        private void DrawHeader(UiStyles styles)
        {
            float height = styles.Px(HeaderHeight);
            float arrow = styles.Px(40f);
            float gap = styles.Px(4f);
            DateTime today = _clock.Now.Date;
            bool isOpen = _isCalendarOpen;
            bool isTodayShown = isOpen ? _month.Year == today.Year && _month.Month == today.Month && _day == today : _day == today;
            string todayLabel = Texts.Get("common.today");
            string calendarLabel = Texts.Get("schedule.view.month");
            float todayWidth = isTodayShown ? 0f : ButtonWidth(styles, todayLabel);
            float calendarWidth = ButtonWidth(styles, calendarLabel);
            Rect line = GUILayoutUtility.GetRect(0f, height, GUILayout.ExpandWidth(true));

            float right = line.xMax;
            Rect calendarRect = new Rect(right - calendarWidth, line.y, calendarWidth, height);
            right = calendarRect.x - gap;
            Rect todayRect = new Rect(right - todayWidth, line.y, todayWidth, height);
            right = todayWidth > 0f ? todayRect.x - gap : right;
            Rect nextRect = new Rect(right - arrow, line.y, arrow, height);
            Rect prevRect = new Rect(line.x, line.y, arrow, height);
            Rect titleRect = new Rect(prevRect.xMax, line.y, nextRect.x - prevRect.xMax, height);

            if (UiControls.Button(prevRect, "◀", styles.SecondaryButton))
            {
                _deferred.Add(() => Move(-1));
            }

            string title = isOpen ? Texts.FormatDate(_month, "format.month_title") : Texts.FormatDate(_day, "format.day_title");
            GUI.Label(titleRect, title, _monthTitle);

            if (UiControls.Button(nextRect, "▶", styles.SecondaryButton))
            {
                _deferred.Add(() => Move(1));
            }

            if (isTodayShown == false && UiControls.Button(todayRect, todayLabel, styles.SecondaryButton))
            {
                _deferred.Add(() => SelectDay(_clock.Now.Date));
            }

            if (UiControls.Button(calendarRect, calendarLabel, isOpen ? styles.Button : styles.SecondaryButton))
            {
                _deferred.Add(() =>
                {
                    _isCalendarOpen = _isCalendarOpen == false;
                    _month = new DateTime(_day.Year, _day.Month, 1);
                });
            }

            GUILayout.Space(styles.Px(6f));
        }

        //== 접혀 있으면 하루씩, 펼쳤으면 한 달씩
        private void Move(int step)
        {
            if (_isCalendarOpen)
            {
                _month = _month.AddMonths(step);
                return;
            }

            SelectDay(_day.AddDays(step));
        }

        private static float ButtonWidth(UiStyles styles, string text)
        {
            return UiControls.FitWidth(styles.SecondaryButton, text, styles.Px(52f), styles.Px(12f));
        }

        //== 달력: 높이를 정해 두고 그 안을 주 줄 수로 나눈다. 칸·막대를 누르면 그날을 고른다
        private void DrawCalendar(UiStyles styles)
        {
            if (_calendar == null)
            {
                return;
            }

            DateTimeFormatInfo format = (Texts.Culture ?? CultureInfo.InvariantCulture).DateTimeFormat;
            int weeks = CalendarGrid.GetWeekCount(_month, format.FirstDayOfWeek);
            float height = styles.Px(CalendarDayNameHeight) + styles.Px(CalendarRowHeight) * weeks;
            GUILayout.BeginVertical(GUILayout.Height(height));
            _calendar.Draw(styles, _month, _day, _clock.Now.Date, PickDay, (entry, day) => PickDay(day), PickTodo);
            GUILayout.EndVertical();
            GUILayout.Space(styles.Px(10f));
        }

        //== 12월 24일 (목) · 오늘
        private void DrawDayTitle(UiStyles styles)
        {
            string title = Texts.FormatDate(_day, "format.day_title");
            if (_day == _clock.Now.Date)
            {
                title += " · " + Texts.Get("common.today");
            }

            GUILayout.Label(title, _dayTitle, GUILayout.Height(styles.Px(HeaderHeight)));
            GUILayout.Space(styles.Px(2f));
        }

        //== 다음 일정 카드: "다음 15:00 팀 회의 · 42분 뒤". 제목이 길면 여러 줄로 늘어난다(높이는 글에 맞춤)
        private void DrawNext(UiStyles styles, float width)
        {
            if (_hasNext == false)
            {
                return;
            }

            ScheduleOccurrence next = _next;
            string title = ScheduleText.TitleOf(next.Entry);
            string text = Texts.Format("today.next", DateTimeInput.FormatTime(next.StartAt) + " " + title, DurationText.FormatRemaining(next.StartAt - _clock.Now));
            if (UiControls.WrappedButton(text, _nextCard, width - _nextCard.margin.horizontal, styles.Px(40f)))
            {
                _deferred.Add(() => ScheduleOpened?.Invoke(next.Entry.Id, next.StartAt));
            }

            GUILayout.Space(styles.Px(8f));
        }

        private void DrawSchedules(UiStyles styles, float width)
        {
            GUILayout.Label(Texts.Get("day.section.schedule"), styles.SectionHeader);
            if (_occurrences.Count == 0)
            {
                //== [이 날 일정이 없어요.] [+ 일정 추가]. 좁은 창·긴 언어에서 한 줄에 안 들어가면 단추가 다음 줄로 내려간다
                UiFlowRow flow = UiFlowRow.Begin(width);
                flow.Label(Texts.Get("day.schedule.empty"), styles.MutedLabel, styles.Px(UiControls.FieldHeight));
                if (flow.Button(Texts.Get("today.schedule.add"), styles.SmallButton, styles.Px(UiControls.SmallRowHeight)))
                {
                    DateTime day = _day;
                    _deferred.Add(() => NewScheduleRequested?.Invoke(day));
                }

                flow.End();
                GUILayout.Space(styles.Px(8f));
                return;
            }

            DateTime now = _clock.Now;
            _scheduleTexts.Validate(_occurrences.Count, _refreshVersion);
            for (int i = 0; i < _occurrences.Count; i++)
            {
                ScheduleOccurrence occurrence = _occurrences[i];
                ScheduleEntry entry = occurrence.Entry;
                bool isPast = entry.IsAllDay ? occurrence.StartAt.Date < now.Date : occurrence.EndAt <= now;
                if (_scheduleTexts.TryGet(i, out string row) == false)
                {
                    string when = ScheduleText.FormatWhen(DayAgenda.TimeLabelOf(occurrence, _day), occurrence);
                    string title = UiControls.OneLine(ScheduleText.TitleOf(entry));
                    row = when + "   " + title;
                    _scheduleTexts.Set(i, row);
                }

                if (UiControls.LayoutButton(row, isPast ? _pastRow : styles.Row, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(styles.Px(UiControls.FieldHeight))))
                {
                    long id = entry.Id;
                    DateTime day = occurrence.StartAt;
                    _deferred.Add(() => ScheduleOpened?.Invoke(id, day));
                }
            }

            GUILayout.Space(styles.Px(8f));
        }

        private void DrawTodos(UiStyles styles, bool isToday, float width)
        {
            if (_todos == null)
            {
                return;
            }

            GUILayout.Label(Texts.Get("day.section.todo"), styles.SectionHeader);
            if (_dayTodos.Count == 0)
            {
                DrawEmptyLine(styles, Texts.Get("day.todo.empty"), width);
                GUILayout.Space(styles.Px(8f));
                return;
            }

            _todoTexts.Validate(_dayTodos.Count, _refreshVersion);
            for (int i = 0; i < _dayTodos.Count; i++)
            {
                DrawTodoRow(styles, _dayTodos[i], false, _todoTexts, i);
            }

            if (isToday && _hiddenTodoCount > 0 && UiControls.LayoutButton(Texts.Format("today.todo.more", _hiddenTodoCount), styles.SmallButton, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(UiControls.SmallRowHeight))))
            {
                _deferred.Add(() => TodosOpened?.Invoke());
            }

            GUILayout.Space(styles.Px(8f));
        }

        //== 한 일: 그날 끝낸 할 일(끝낸 시각 순). 앞으로의 날은 비어 있으므로 그리지 않는다
        private void DrawDone(UiStyles styles, float width)
        {
            if (_todos == null || _day > _clock.Now.Date)
            {
                return;
            }

            GUILayout.Label(Texts.Get("day.section.done"), styles.SectionHeader);
            if (_doneTodos.Count == 0)
            {
                DrawEmptyLine(styles, Texts.Get("day.done.empty"), width);
                GUILayout.Space(styles.Px(8f));
                return;
            }

            _doneTexts.Validate(_doneTodos.Count, _refreshVersion);
            for (int i = 0; i < _doneTodos.Count; i++)
            {
                DrawTodoRow(styles, _doneTodos[i], true, _doneTexts, i);
            }

            GUILayout.Space(styles.Px(8f));
        }

        //== 빈 목록 안내(한 줄 높이). 좁은 창·긴 언어에서 두 줄이 되면 높이가 글에 맞춰 늘어난다
        private static void DrawEmptyLine(UiStyles styles, string text, float width)
        {
            UiControls.WrappedLabel(text, styles.MutedLabel, width - styles.MutedLabel.margin.horizontal, styles.Px(UiControls.FieldHeight));
        }

        //== [□/☑] 시각  내용. 안 끝낸 할 일은 기한 시각, 한 일은 끝낸 시각을 앞에 쓴다
        private void DrawTodoRow(UiStyles styles, TodoEntry todo, bool isDoneList, RowTextCache texts, int index)
        {
            GUILayout.BeginHorizontal();
            if (UiControls.LayoutCheckbox(todo.IsDone, styles.Px(CheckSize), styles.Row))
            {
                long id = todo.Id;
                _deferred.Add(() => ToggleDone(id));
            }

            if (texts.TryGet(index, out string text) == false)
            {
                text = FormatTodoRow(todo, isDoneList);
                texts.Set(index, text);
            }

            if (UiControls.LayoutButton(text, todo.IsDone ? _pastRow : styles.Row, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(styles.Px(UiControls.FieldHeight))))
            {
                long id = todo.Id;
                _deferred.Add(() => TodoOpened?.Invoke(id));
            }

            GUILayout.EndHorizontal();
        }

        //== 집중 카드: [집중 25분 ··· 시작] 또는 [집중 · 12:34 남음 ··· 일시정지][열기]
        private void DrawFocus(UiStyles styles)
        {
            if (_focus == null)
            {
                return;
            }

            float h = styles.Px(UiControls.FieldHeight);
            GUILayout.BeginHorizontal(styles.SettingRow);
            string label;
            if (_focus.IsRunning)
            {
                string state = _focus.IsPaused ? Texts.Get("focus.paused") : Texts.Format("menu.focus_remaining", FocusText.FormatRemaining(_focus.Remaining));
                label = FocusText.GetPhaseLabel(_focus.Phase) + " · " + state;
            }
            else
            {
                FocusPhase next = _focus.NextPhase;
                label = Texts.Format("menu.focus_start", FocusText.GetPhaseLabel(next), (int)_focus.Settings.GetDuration(next).TotalMinutes);
            }

            //== 상태 글은 한 줄 칸(단추와 같은 높이). 좁으면 칸 안에서 자른다
            GUILayout.Label(label, styles.FormLabel, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(h));
            if (_focus.IsRunning)
            {
                if (UiControls.LayoutButton(Texts.Get(_focus.IsPaused ? "focus.resume" : "focus.pause"), styles.SecondaryButton, GUILayout.ExpandWidth(false), GUILayout.Height(h)))
                {
                    _deferred.Add(_focus.TogglePause);
                }
            }
            else if (UiControls.LayoutButton(Texts.Get("today.focus.start"), styles.Button, GUILayout.ExpandWidth(false), GUILayout.Height(h)))
            {
                _deferred.Add(_focus.StartNext);
            }

            if (UiControls.LayoutButton(Texts.Get("today.focus.open"), styles.SecondaryButton, GUILayout.ExpandWidth(false), GUILayout.Height(h)))
            {
                _deferred.Add(() => FocusOpened?.Invoke());
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(styles.Px(8f));
        }

        private void DrawMessages(UiStyles styles)
        {
            if (_unreadCount == null || _unread <= 0)
            {
                return;
            }

            if (UiControls.LayoutButton(Texts.Format("today.messages", _unread), styles.Row, GUILayout.ExpandWidth(true), GUILayout.Height(styles.Px(UiControls.FieldHeight))))
            {
                _deferred.Add(() => NotificationsOpened?.Invoke());
            }
        }

        #endregion

        #region Private Helpers - Data

        //== 달력 칸·일정 막대를 눌렀다: 그날을 고르고 달력을 접어 그날 내용을 보인다
        private void PickDay(DateTime day)
        {
            _deferred.Add(() =>
            {
                SelectDay(day);
                _isCalendarOpen = false;
            });
        }

        //== 할 일 막대를 눌렀다: 끝냈으면 끝낸 날, 아니면 기한 날
        private void PickTodo(long id)
        {
            if (_todos == null || _todos.TryGet(id, out TodoEntry todo) == false)
            {
                return;
            }

            DateTime day = todo.IsDone && todo.DoneTicks > 0 ? new DateTime(todo.DoneTicks).Date : todo.Due ?? _day;
            PickDay(day);
        }

        private void SelectDay(DateTime day)
        {
            _day = day.Date;
            _month = new DateTime(_day.Year, _day.Month, 1);
            _isFollowingToday = _day == _clock.Now.Date;
            _scroll = Vector2.zero;
        }

        //== Layout 때만 부른다. 다음 이벤트까지 목록이 바뀌지 않아 컨트롤 수가 맞는다
        //== 무거운 모으기(반복 일정 펼치기, 할 일 훑기)는 필요할 때만 한다. 읽지 않은 수는 값싼 콜백이라 매번 읽는다
        private void RefreshIfNeeded()
        {
            long second = _clock.Now.Ticks / TimeSpan.TicksPerSecond;
            if (_isDirty || second != _refreshedSecond || _day != _refreshedDay)
            {
                Refresh();
                _isDirty = false;
                _refreshedSecond = second;
                _refreshedDay = _day;
                return;
            }

            _unread = _unreadCount != null ? _unreadCount() : 0;
        }

        private void MarkDirty()
        {
            _isDirty = true;
        }

        private void Refresh()
        {
            DateTime now = _clock.Now;
            DateTime today = now.Date;

            //== 오늘을 보고 있었으면 자정이 지나도 오늘을 따라간다
            if (_isFollowingToday && _day != today)
            {
                bool wasShowingDayMonth = _month.Year == _day.Year && _month.Month == _day.Month;
                _day = today;
                if (wasShowingDayMonth)
                {
                    _month = new DateTime(today.Year, today.Month, 1);
                }
            }

            _occurrences.Clear();
            _hasNext = false;
            if (_schedules != null)
            {
                ScheduleRecurrence.Collect(_schedules.GetAll(), _day, _day.AddDays(1), _occurrences);
                DateTime sortDay = _day;
                _occurrences.Sort((a, b) => DayAgenda.Compare(a, b, sortDay));
                if (_day == today)
                {
                    _hasNext = UpcomingSchedule.TryFindNext(_schedules.GetAll(), now, TimeSpan.FromHours(24), _upcomingBuffer, out _next);
                }
            }

            _dayTodos.Clear();
            _doneTodos.Clear();
            _hiddenTodoCount = 0;
            if (_todos != null)
            {
                bool isToday = _day == today;
                IReadOnlyList<TodoEntry> all = _todos.GetAll();
                for (int i = 0; i < all.Count; i++)
                {
                    TodoEntry todo = all[i];
                    if (todo.IsDone)
                    {
                        if (todo.DoneTicks > 0 && new DateTime(todo.DoneTicks).Date == _day)
                        {
                            _doneTodos.Add(todo);
                        }

                        continue;
                    }

                    //== 오늘: 기한이 오늘이거나 지났거나 없는 것. 다른 날: 그날이 기한인 것
                    bool isOnDay = isToday ? todo.Due.HasValue == false || todo.Due.Value <= today : todo.Due.HasValue && todo.Due.Value == _day;
                    if (isOnDay == false)
                    {
                        continue;
                    }

                    if (_dayTodos.Count < MaxTodos || isToday == false)
                    {
                        _dayTodos.Add(todo);
                    }
                    else
                    {
                        _hiddenTodoCount++;
                    }
                }

                //== 한 일은 끝낸 시각 순(저장소는 최근에 끝낸 순)
                _doneTodos.Sort((a, b) => a.DoneTicks.CompareTo(b.DoneTicks));
            }

            _unread = _unreadCount != null ? _unreadCount() : 0;
            _refreshVersion++;
        }

        private static string FormatTodoRow(TodoEntry todo, bool isDoneList)
        {
            string text = todo.OneLineText;
            if (isDoneList && todo.DoneTicks > 0)
            {
                return DateTimeInput.FormatTime(new DateTime(todo.DoneTicks)) + "  " + text;
            }

            if (isDoneList == false && todo.DueTime.HasValue)
            {
                return DateTimeInput.FormatTime(new DateTime(todo.DueTicks)) + "  " + text;
            }

            return text;
        }

        private void ToggleDone(long id)
        {
            if (_todos == null || _todos.TryGet(id, out TodoEntry todo) == false)
            {
                return;
            }

            TodoEntry copy = todo.Clone();
            copy.IsDone = todo.IsDone == false;
            if (_todos.Upsert(copy) > 0 && copy.IsDone)
            {
                UiControls.Play(UiSound.Done);
            }
        }

        private void EnsureStyles(UiStyles styles)
        {
            if (_rowSource == styles.Row)
            {
                return;
            }

            _rowSource = styles.Row;
            _pastRow = new GUIStyle(styles.Row);
            _pastRow.normal.textColor = UiTheme.InkMuted;
            _pastRow.hover.textColor = UiTheme.InkMuted;
            _nextCard = new GUIStyle(styles.SelectedRow) { fontStyle = FontStyle.Bold, wordWrap = true };
            _monthTitle = new GUIStyle(styles.Title) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip };
            _dayTitle = new GUIStyle(styles.SectionHeader) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
        }

        #endregion
    }
}
