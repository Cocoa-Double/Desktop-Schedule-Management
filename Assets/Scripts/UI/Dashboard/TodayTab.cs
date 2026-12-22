using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// '오늘' 홈 탭. 다음 일정, 오늘 일정, 오늘 할 일(체크), 집중 타이머, 안 읽은 메시지를 한 화면에 모아 보여 줍니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 여기서는 보고·끝내고·여는 일만 합니다. 줄을 누르면 그 탭에서 열도록 이벤트로 알리고, 탭 전환은 DashboardView 가 합니다.
    /// 할 일 체크 상자는 바로 끝냄으로 저장합니다(되돌리려면 다시 누름).
    /// </para>
    /// <para>
    /// IMGUI 컨트롤 수가 Layout 과 다음 이벤트에서 같도록, 보여 줄 목록은 Layout 때만 다시 모읍니다. 상태 변경은 DeferredActions 로 미룹니다.
    /// '오늘 할 일' 은 안 끝낸 할 일 가운데 기한이 오늘이거나 지난 것, 그리고 기한이 없는 것입니다(기한 빠른 순, 최대 MaxTodos 줄).
    /// </para>
    /// </remarks>
    public sealed class TodayTab
    {
        #region Constants

        private const int MaxTodos = 8;
        private const float CheckSize = 24f;

        #endregion

        #region Fields

        private readonly IScheduleRepository _schedules;
        private readonly ITodoRepository _todos;
        private readonly FocusTimer _focus;
        private readonly Func<int> _unreadCount;
        private readonly IClock _clock;
        private readonly DeferredActions _deferred = new DeferredActions();

        private readonly List<ScheduleOccurrence> _occurrences = new List<ScheduleOccurrence>();
        private readonly List<ScheduleOccurrence> _upcomingBuffer = new List<ScheduleOccurrence>();
        private readonly List<TodoEntry> _todayTodos = new List<TodoEntry>();
        private int _hiddenTodoCount;
        private bool _hasNext;
        private ScheduleOccurrence _next;
        private int _unread;
        private Vector2 _scroll;

        //== 지난 일정 줄(흐리게), 다음 일정 카드
        private GUIStyle _rowSource;
        private GUIStyle _pastRow;
        private GUIStyle _nextCard;

        #endregion

        #region Events

        /// <summary>일정 줄을 눌렀다(일정 Id, 그 발생의 날짜).</summary>
        public event Action<long, DateTime> ScheduleOpened;

        /// <summary>오늘 일정이 없을 때 '+ 일정 추가'.</summary>
        public event Action NewScheduleRequested;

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
        }

        #endregion

        #region Public API

        public void Draw(UiStyles styles, float contentWidth)
        {
            _deferred.RunOnLayout();
            if (Event.current.type == EventType.Layout)
            {
                Refresh();
            }

            EnsureStyles(styles);
            float listWidth = UiControls.ListWidth(contentWidth, styles);
            _scroll = UiControls.BeginVerticalScroll(_scroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(listWidth));

            DrawNext(styles);
            DrawSchedules(styles);
            DrawTodos(styles);
            DrawFocus(styles);
            DrawMessages(styles);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
        }

        #endregion

        #region Private Helpers - Draw

        //== 다음 일정 카드: "다음 15:00 팀 회의 · 42분 뒤"
        private void DrawNext(UiStyles styles)
        {
            if (_hasNext == false)
            {
                return;
            }

            ScheduleOccurrence next = _next;
            string title = string.IsNullOrEmpty(next.Entry.Title) ? Texts.Get("schedule.untitled") : next.Entry.Title;
            string text = Texts.Format("today.next", DateTimeInput.FormatTime(next.StartAt) + " " + title, FormatRemaining(next.StartAt - _clock.Now));
            if (UiControls.LayoutButton(text, _nextCard, GUILayout.ExpandWidth(true), GUILayout.MinHeight(styles.Px(40f))))
            {
                _deferred.Add(() => ScheduleOpened?.Invoke(next.Entry.Id, next.StartAt));
            }

            GUILayout.Space(styles.Px(8f));
        }

        private void DrawSchedules(UiStyles styles)
        {
            GUILayout.Label(Texts.Get("today.section.schedule"), styles.SectionHeader);
            if (_occurrences.Count == 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(Texts.Get("today.schedule.empty"), styles.MutedLabel, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(UiControls.FieldHeight)));
                if (UiControls.LayoutButton(Texts.Get("today.schedule.add"), styles.SmallButton, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(UiControls.SmallRowHeight))))
                {
                    _deferred.Add(() => NewScheduleRequested?.Invoke());
                }

                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Space(styles.Px(8f));
                return;
            }

            DateTime now = _clock.Now;
            for (int i = 0; i < _occurrences.Count; i++)
            {
                ScheduleOccurrence occurrence = _occurrences[i];
                ScheduleEntry entry = occurrence.Entry;
                bool isPast = entry.IsAllDay == false && occurrence.EndAt <= now;
                string when = entry.IsAllDay ? Texts.Get("schedule.field.all_day") : DateTimeInput.FormatTime(occurrence.StartAt);
                string title = string.IsNullOrEmpty(entry.Title) ? Texts.Get("schedule.untitled") : entry.Title;
                if (UiControls.LayoutButton(when + "   " + title, isPast ? _pastRow : styles.Row, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(styles.Px(UiControls.FieldHeight))))
                {
                    long id = entry.Id;
                    DateTime day = occurrence.StartAt;
                    _deferred.Add(() => ScheduleOpened?.Invoke(id, day));
                }
            }

            GUILayout.Space(styles.Px(8f));
        }

        private void DrawTodos(UiStyles styles)
        {
            if (_todos == null)
            {
                return;
            }

            GUILayout.Label(Texts.Get("today.section.todo"), styles.SectionHeader);
            if (_todayTodos.Count == 0)
            {
                GUILayout.Label(Texts.Get("today.todo.empty"), styles.MutedLabel, GUILayout.Height(styles.Px(UiControls.FieldHeight)));
                GUILayout.Space(styles.Px(8f));
                return;
            }

            float rowHeight = styles.Px(UiControls.FieldHeight);
            for (int i = 0; i < _todayTodos.Count; i++)
            {
                TodoEntry todo = _todayTodos[i];
                GUILayout.BeginHorizontal();
                if (UiControls.LayoutCheckbox(todo.IsDone, styles.Px(CheckSize), styles.Row))
                {
                    long id = todo.Id;
                    _deferred.Add(() => ToggleDone(id));
                }

                string text = todo.OneLineText;
                if (todo.DueTime.HasValue)
                {
                    text = DateTimeInput.FormatTime(new DateTime(todo.DueTicks)) + "  " + text;
                }

                if (UiControls.LayoutButton(text, todo.IsDone ? _pastRow : styles.Row, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(rowHeight)))
                {
                    long id = todo.Id;
                    _deferred.Add(() => TodoOpened?.Invoke(id));
                }

                GUILayout.EndHorizontal();
            }

            if (_hiddenTodoCount > 0 && UiControls.LayoutButton(Texts.Format("today.todo.more", _hiddenTodoCount), styles.SmallButton, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(UiControls.SmallRowHeight))))
            {
                _deferred.Add(() => TodosOpened?.Invoke());
            }

            GUILayout.Space(styles.Px(8f));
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

            GUILayout.Label(label, styles.Label, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(h));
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

        //== Layout 때만 부른다. 다음 이벤트까지 목록이 바뀌지 않아 컨트롤 수가 맞는다
        private void Refresh()
        {
            DateTime now = _clock.Now;
            DateTime today = now.Date;

            _occurrences.Clear();
            _hasNext = false;
            if (_schedules != null)
            {
                ScheduleRecurrence.Collect(_schedules.GetAll(), today, today.AddDays(1), _occurrences);
                _hasNext = UpcomingSchedule.TryFindNext(_schedules.GetAll(), now, TimeSpan.FromHours(24), _upcomingBuffer, out _next);
            }

            _todayTodos.Clear();
            _hiddenTodoCount = 0;
            if (_todos != null)
            {
                IReadOnlyList<TodoEntry> all = _todos.GetAll();
                for (int i = 0; i < all.Count; i++)
                {
                    TodoEntry todo = all[i];
                    bool isToday = todo.IsDone == false && (todo.Due.HasValue == false || todo.Due.Value <= today);
                    bool isDoneToday = todo.IsDone && todo.DoneTicks > 0 && new DateTime(todo.DoneTicks).Date == today && todo.Due.HasValue && todo.Due.Value <= today;
                    if (isToday == false && isDoneToday == false)
                    {
                        continue;
                    }

                    if (_todayTodos.Count < MaxTodos)
                    {
                        _todayTodos.Add(todo);
                    }
                    else if (isToday)
                    {
                        _hiddenTodoCount++;
                    }
                }
            }

            _unread = _unreadCount != null ? _unreadCount() : 0;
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

        private static string FormatRemaining(TimeSpan span)
        {
            int minutes = Mathf.Max(1, (int)Math.Ceiling(span.TotalMinutes));
            if (minutes < 60)
            {
                return Texts.Format("duration.minutes", minutes);
            }

            int hours = minutes / 60;
            int rest = minutes % 60;
            return rest == 0 ? Texts.Format("duration.hours", hours) : Texts.Format("duration.hours_minutes", hours, rest);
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
        }

        #endregion
    }
}
