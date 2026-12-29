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
    /// <para>
    /// 검색 칸에서 ↑·↓ 로 결과를 고르고 Enter 로 엽니다(고른 줄은 진하게). 글을 바꾸면 첫 결과가 골라집니다.
    /// </para>
    /// </remarks>
    public sealed class SearchTab
    {
        #region Constants

        private const string InputControlName = "SearchInput";

        private static readonly SearchKind[] KindOrder = { SearchKind.Schedule, SearchKind.Todo, SearchKind.Memo };

        private static readonly string[] KindKeys = { "search.kind.schedule", "search.kind.todo", "search.kind.memo" };

        //== 끝낸 할 일 줄의 체크 상자 크기(UI 크기 1배 기준)
        private const float CheckSize = 14f;

        #endregion

        #region Fields

        private readonly IScheduleRepository _schedules;
        private readonly ITodoRepository _todos;
        private readonly IMemoRepository _memos;
        private readonly IClock _clock;
        private readonly DeferredActions _deferred = new DeferredActions();
        private readonly List<SearchHit> _results = new List<SearchHit>();

        //== 결과 줄 글. 검색을 다시 돌릴 때마다 _resultsVersion 을 올려 캐시를 비운다
        private readonly RowTextCache _rowTexts = new RowTextCache();
        private int _resultsVersion;

        //== 보이는 순서(종류별 묶음)대로 늘어놓은 결과. ↑·↓·Enter 가 쓴다
        private readonly List<SearchHit> _ordered = new List<SearchHit>();
        private readonly UiEnterKey _enter = new UiEnterKey();
        private int _selected;

        //== 그리는 중인 결과의 보이는 순서(고른 줄 표시용)
        private int _drawIndex;

        private string _query = string.Empty;
        private string _appliedQuery;
        private bool _isDirty = true;
        private bool _isFocusRequested;
        private Vector2 _scroll;

        //== 끝낸 할 일 줄(왼쪽에 체크 상자 자리). 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _doneRowSource;
        private GUIStyle _doneRow;
        private GUIStyle _doneSelectedRow;

        //== 지우기(×) 정사각 단추. 안쪽 여백을 없애 × 가 가운데에 선다
        private GUIStyle _squareSource;
        private GUIStyle _square;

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
                if (_appliedQuery != _query)
                {
                    _selected = 0;
                }

                GlobalSearch.Run(_query, _schedules?.GetAll(), _todos?.GetAll(), _memos?.GetAll(), _clock.Now, _results);
                _appliedQuery = _query;
                _isDirty = false;
                _resultsVersion++;
                RebuildOrder();
            }

            //== 입력 줄도 결과 목록과 같은 너비(스크롤 막대 자리 뺌)로 그려 오른쪽 끝을 맞춘다
            float listWidth = UiControls.ListWidth(contentWidth, styles);
            DrawInput(styles, listWidth);
            GUILayout.Space(styles.Px(6f));

            _scroll = UiControls.BeginVerticalScroll(_scroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(listWidth));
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
                _drawIndex = 0;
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

        private void DrawInput(UiStyles styles, float listWidth)
        {
            float h = styles.Px(UiControls.FieldHeight);
            HandleKeys();
            GUILayout.BeginHorizontal(GUILayout.Width(listWidth));
            GUI.SetNextControlName(InputControlName);
            _query = GUILayout.TextField(_query ?? string.Empty, styles.TextField, GUILayout.ExpandWidth(true), GUILayout.Height(h));
            //== 글자를 치는 이벤트 안에서 × 가 생기면 Layout 때와 컨트롤 수가 달라지므로, Layout 때 반영한 검색어로 판단한다
            if (string.IsNullOrEmpty(_appliedQuery) == false && UiControls.LayoutButton("×", SquareButton(styles), GUILayout.Width(h), GUILayout.Height(h)))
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
            _rowTexts.Validate(_results.Count, _resultsVersion);
            for (int i = 0; i < _results.Count; i++)
            {
                SearchHit hit = _results[i];
                if (hit.Kind != kind)
                {
                    continue;
                }

                if (_rowTexts.TryGet(i, out string rowText) == false)
                {
                    rowText = FormatRow(hit);
                    _rowTexts.Set(i, rowText);
                }

                //== 끝낸 할 일은 왼쪽에 체크 상자 그림을 그리고 그만큼 글을 민다. ↑·↓ 로 고른 줄은 진하게
                bool isSelected = _drawIndex == _selected;
                _drawIndex++;
                GUIStyle rowStyle = hit.IsDone ? DoneRow(styles, isSelected) : (isSelected ? styles.SelectedRow : styles.Row);
                if (UiControls.LayoutButton(rowText, rowStyle, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.MinHeight(styles.Px(UiControls.FieldHeight))))
                {
                    _deferred.Add(() => Opened?.Invoke(hit));
                }

                if (hit.IsDone && Event.current.type == EventType.Repaint)
                {
                    //== 글 묶음은 줄 안에서 세로 가운데(MiddleLeft)에 서므로, 줄이 최소 높이로 늘어난 만큼 내려 첫 줄 글 높이에 맞춘다.
                    //== 가로는 다른 줄의 글 시작점(Row 안쪽 왼쪽 여백)에 둔다
                    Rect row = GUILayoutUtility.GetLastRect();
                    float box = Mathf.Round(styles.Px(CheckSize));
                    float textHeight = UiControls.TextHeight(rowStyle, rowText, row.width) - rowStyle.padding.vertical;
                    float textTop = row.y + rowStyle.padding.top + Mathf.Max(0f, (row.height - rowStyle.padding.vertical - textHeight) * 0.5f);
                    float top = textTop + Mathf.Max(0f, (rowStyle.lineHeight - box) * 0.5f);
                    GUI.DrawTexture(new Rect(Mathf.Round(row.x + styles.Row.padding.left), Mathf.Round(top), box, box), UiTextures.Checkbox(true), ScaleMode.StretchToFill, true);
                }
            }
        }

        private static string FormatRow(SearchHit hit)
        {
            //== 제목 한 줄 + (있으면) 찾은 곳 한 줄. 사용자 글 안의 줄바꿈은 빈칸으로 바꿔 줄 수를 지킨다
            string title = string.IsNullOrWhiteSpace(hit.Title) ? Texts.Get(hit.Kind == SearchKind.Memo ? "memo.untitled" : "schedule.untitled") : UiControls.OneLine(hit.Title);
            string date = hit.Date.HasValue ? Texts.FormatDate(hit.Date.Value, "format.month_day") + "  " : string.Empty;
            string line = date + title;
            return string.IsNullOrEmpty(hit.Snippet) ? line : line + "\n" + UiControls.OneLine(hit.Snippet);
        }

        private GUIStyle DoneRow(UiStyles styles, bool isSelected)
        {
            if (_doneRowSource != styles.Row)
            {
                _doneRowSource = styles.Row;
                RectOffset padding = new RectOffset(styles.Row.padding.left + styles.PxInt(CheckSize + 6f), styles.Row.padding.right, styles.Row.padding.top, styles.Row.padding.bottom);
                _doneRow = new GUIStyle(styles.Row) { padding = padding };
                _doneSelectedRow = new GUIStyle(styles.SelectedRow) { padding = new RectOffset(padding.left, padding.right, padding.top, padding.bottom) };
            }

            return isSelected ? _doneSelectedRow : _doneRow;
        }

        //== 검색 칸에 초점이 있을 때: ↑·↓ 로 고르고 Enter 로 연다
        private void HandleKeys()
        {
            if (_enter.TryConsume(InputControlName))
            {
                if (_selected >= 0 && _selected < _ordered.Count)
                {
                    SearchHit hit = _ordered[_selected];
                    _deferred.Add(() => Opened?.Invoke(hit));
                }

                return;
            }

            Event current = Event.current;
            if (current.type != EventType.KeyDown || GUI.GetNameOfFocusedControl() != InputControlName)
            {
                return;
            }

            int step = current.keyCode == KeyCode.DownArrow ? 1 : current.keyCode == KeyCode.UpArrow ? -1 : 0;
            if (step == 0 || _ordered.Count == 0)
            {
                return;
            }

            current.Use();
            _selected = Mathf.Clamp(_selected + step, 0, _ordered.Count - 1);
        }

        private void RebuildOrder()
        {
            _ordered.Clear();
            for (int k = 0; k < KindOrder.Length; k++)
            {
                for (int i = 0; i < _results.Count; i++)
                {
                    if (_results[i].Kind == KindOrder[k])
                    {
                        _ordered.Add(_results[i]);
                    }
                }
            }

            _selected = _ordered.Count == 0 ? 0 : Mathf.Clamp(_selected, 0, _ordered.Count - 1);
        }

        private GUIStyle SquareButton(UiStyles styles)
        {
            if (_squareSource != styles.SecondaryButton)
            {
                _squareSource = styles.SecondaryButton;
                _square = new GUIStyle(styles.SecondaryButton) { padding = new RectOffset() };
            }

            return _square;
        }

        private void MarkDirty()
        {
            _isDirty = true;
        }

        #endregion
    }
}
