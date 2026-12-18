using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Search;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 찾기 탭. 한 칸에 쓰면 일정·할 일·메모를 함께 찾아 종류별로 보여 주고, 결과를 누르면 그 탭에서 연다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 찾는 규칙은 Core GlobalSearch. 글을 바꿀 때마다 바로 찾되, 저장소가 바뀌었거나 글이 바뀐 Layout 에서만 다시 찾는다.
    /// 결과를 열면 Opened 로 알리고, 실제로 탭을 옮겨 여는 일은 DashboardView 가 한다.
    /// </para>
    /// </remarks>
    public sealed class SearchTab
    {
        #region Constants

        private const string InputControlName = "SearchInput";

        private static readonly SearchKind[] KindOrder = { SearchKind.Schedule, SearchKind.Todo, SearchKind.Memo };

        private static readonly string[] KindKeys = { "search.kind.schedule", "search.kind.todo", "search.kind.memo" };

        #endregion

        #region Fields

        private readonly IScheduleRepository _schedules;
        private readonly ITodoRepository _todos;
        private readonly IMemoRepository _memos;
        private readonly IClock _clock;
        private readonly DeferredActions _deferred = new DeferredActions();
        private readonly List<SearchHit> _results = new List<SearchHit>();

        private string _query = string.Empty;
        private string _appliedQuery;
        private bool _isDirty = true;
        private bool _isFocusRequested;
        private Vector2 _scroll;

        #endregion

        #region Events

        /// <summary>결과 하나를 눌렀다.</summary>
        public event Action<SearchHit> Opened;

        #endregion

        #region Initialization

        public SearchTab(IScheduleRepository schedules, ITodoRepository todos, IMemoRepository memos, IClock clock)
        {
            _schedules = schedules;
            _todos = todos;
            _memos = memos;
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));

            if (_schedules != null)
            {
                _schedules.Changed += MarkDirty;
            }

            if (_todos != null)
            {
                _todos.Changed += MarkDirty;
            }

            if (_memos != null)
            {
                _memos.Changed += MarkDirty;
            }
        }

        #endregion

        #region Public API

        public void Dispose()
        {
            if (_schedules != null)
            {
                _schedules.Changed -= MarkDirty;
            }

            if (_todos != null)
            {
                _todos.Changed -= MarkDirty;
            }

            if (_memos != null)
            {
                _memos.Changed -= MarkDirty;
            }
        }

        /// <summary>검색 칸에 초점을 둔다(메뉴의 '찾기'). 쓰던 글은 남겨 두고 전체 선택은 하지 않는다.</summary>
        public void FocusInput()
        {
            _deferred.Add(() => _isFocusRequested = true);
        }

        /// <param name="contentWidth">탭 안쪽 너비. 결과 줄을 이 너비에 맞춰 스크롤바에 가리지 않게 합니다.</param>
        public void Draw(UiStyles styles, float contentWidth)
        {
            _deferred.RunOnLayout();
            if (Event.current.type == EventType.Layout && (_isDirty || _appliedQuery != _query))
            {
                GlobalSearch.Run(_query, _schedules?.GetAll(), _todos?.GetAll(), _memos?.GetAll(), _clock.Now, _results);
                _appliedQuery = _query;
                _isDirty = false;
            }

            DrawInput(styles);
            GUILayout.Space(styles.Px(6f));

            _scroll = UiControls.BeginVerticalScroll(_scroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(UiControls.ListWidth(contentWidth, styles)));
            if (string.IsNullOrWhiteSpace(_appliedQuery))
            {
                GUILayout.Label(Texts.Get("search.hint"), styles.MutedLabel);
            }
            else if (_results.Count == 0)
            {
                GUILayout.Label(Texts.Get("search.not_found"), styles.MutedLabel);
            }
            else
            {
                for (int i = 0; i < KindOrder.Length; i++)
                {
                    DrawGroup(styles, KindOrder[i], KindKeys[i]);
                }
            }

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
        }

        #endregion

        #region Private Helpers

        private void DrawInput(UiStyles styles)
        {
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName(InputControlName);
            _query = GUILayout.TextField(_query ?? string.Empty, styles.TextField, GUILayout.ExpandWidth(true), GUILayout.Height(styles.Px(30f)));
            if (string.IsNullOrEmpty(_query) == false && UiControls.LayoutButton("×", styles.SecondaryButton, GUILayout.Width(styles.Px(30f)), GUILayout.Height(styles.Px(30f))))
            {
                _deferred.Add(() =>
                {
                    _query = string.Empty;
                    _isFocusRequested = true;
                });
            }

            GUILayout.EndHorizontal();

            if (_isFocusRequested && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl(InputControlName);
                _isFocusRequested = false;
            }
        }

        private void DrawGroup(UiStyles styles, SearchKind kind, string headerKey)
        {
            int count = 0;
            for (int i = 0; i < _results.Count; i++)
            {
                if (_results[i].Kind == kind)
                {
                    count++;
                }
            }

            if (count == 0)
            {
                return;
            }

            GUILayout.Space(styles.Px(4f));
            GUILayout.Label(Texts.Format(headerKey, count), styles.SectionHeader);
            for (int i = 0; i < _results.Count; i++)
            {
                SearchHit hit = _results[i];
                if (hit.Kind != kind)
                {
                    continue;
                }

                if (UiControls.LayoutButton(FormatRow(hit), styles.Row, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.MinHeight(styles.Px(30f))))
                {
                    _deferred.Add(() => Opened?.Invoke(hit));
                }
            }
        }

        private static string FormatRow(SearchHit hit)
        {
            string title = string.IsNullOrWhiteSpace(hit.Title) ? Texts.Get(hit.Kind == SearchKind.Memo ? "memo.untitled" : "schedule.untitled") : hit.Title;
            if (hit.IsDone)
            {
                title = "☑ " + title;
            }

            string date = hit.Date.HasValue ? Texts.FormatDate(hit.Date.Value, "format.month_day") + "  " : string.Empty;
            string line = date + title;
            return string.IsNullOrEmpty(hit.Snippet) ? line : line + "\n" + hit.Snippet;
        }

        private void MarkDirty()
        {
            _isDirty = true;
        }

        #endregion
    }
}
