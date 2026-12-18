using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 할 일 탭. 날짜 없는 체크 목록. 위 칸에 쓰고 Enter(또는 추가)로 넣고, 네모를 눌러 끝낸다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 기한 칸은 비워도 된다(일정 탭의 날짜 칸과 같은 규칙: 내일, 12/24, 금요일 등). 기한이 지난 할 일은 빨간 글로 표시한다.
    /// 글을 누르면 위 칸으로 가져와 고친다. 끝낸 할 일은 아래로 내려가고 '끝낸 n개 지우기' 로 한 번에 지운다.
    /// '일정으로' 를 누르면 그 글과 기한(없으면 오늘)으로 새 일정 입력을 연다(ScheduleRequested → DashboardView). 할 일은 그대로 둔다.
    /// </para>
    /// <para>
    /// 한글 등 IME 로 글자를 조합하는 중의 Enter 는 조합을 끝내는 키이므로 추가로 보지 않는다.
    /// </para>
    /// </remarks>
    public sealed class TodoTab
    {
        #region Constants

        private const string InputControlName = "TodoInput";

        #endregion

        #region Fields

        private readonly ITodoRepository _repository;
        private readonly IClock _clock;
        private readonly DeferredActions _deferred = new DeferredActions();

        private readonly List<TodoEntry> _entries = new List<TodoEntry>();
        private int _doneCount;
        private bool _isDirty = true;
        private Vector2 _listScroll;
        private float _contentWidth;
        private Vector2 _pickerScroll;

        //== 입력 칸. 고치는 중이면 _editingId 가 0 이 아니다
        private string _text = string.Empty;
        private DateTime? _dueDate;
        private TimeSpan? _dueTime;
        private readonly DatePickerPanel _duePicker = new DatePickerPanel();

        //== 입력 칸처럼 보이는 기한 단추. 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _dueButtonSource;
        private GUIStyle _dueButton;
        private long _editingId;
        private string _errorKey;
        private bool _isFocusRequested;

        //== 기한 색을 넣으려고 행 모양을 서식 허용으로 복사해 둔다. 원본이 바뀌면(배율, 언어) 다시 만든다
        private GUIStyle _richRowSource;
        private GUIStyle _richRow;
        private GUIStyle _richSelectedRow;

        #endregion

        #region Events

        /// <summary>'일정으로' 를 눌렀다. 새 일정 입력을 열도록 DashboardView 가 받습니다.</summary>
        public event Action<TodoEntry> ScheduleRequested;

        #endregion

        #region Initialization

        public TodoTab(ITodoRepository repository, IClock clock)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _repository.Changed += MarkDirty;
        }

        #endregion

        #region Public API

        public void Dispose()
        {
            _repository.Changed -= MarkDirty;
        }

        /// <summary>입력 칸에 바로 쓸 수 있게 한다(메뉴의 '할 일 보기').</summary>
        public void FocusInput()
        {
            _deferred.Add(() =>
            {
                ClearInput();
                _isFocusRequested = true;
            });
        }

        /// <summary>할 일 하나를 위 칸으로 가져와 고치기로 엽니다(찾기 결과).</summary>
        public void EditById(long id)
        {
            _deferred.Add(() =>
            {
                if (_repository.TryGet(id, out TodoEntry entry))
                {
                    BeginEdit(entry);
                }
            });
        }

        /// <param name="contentWidth">탭 안쪽 너비. 목록 줄을 이 너비에 맞춰 스크롤바에 가리지 않게 합니다.</param>
        public void Draw(UiStyles styles, float contentWidth)
        {
            _contentWidth = contentWidth;
            _deferred.RunOnLayout();
            if (_isDirty && Event.current.type == EventType.Layout)
            {
                Reload();
            }

            _duePicker.Sync();
            DrawInput(styles);
            GUILayout.Space(styles.Px(6f));

            //== 기한 고르기는 달력과 시·분 칸까지 있어 길다. 펼친 동안은 목록 자리에서 스크롤로 보인다
            if (_duePicker.IsOpen)
            {
                DrawDuePicker(styles);
                return;
            }

            DrawList(styles);
            GUILayout.Space(styles.Px(6f));
            DrawFooter(styles);
        }

        #endregion

        #region Private Helpers - Draw

        private void DrawInput(UiStyles styles)
        {
            HandleEnter();

            GUILayout.BeginHorizontal();
            GUI.SetNextControlName(InputControlName);
            _text = GUILayout.TextField(_text ?? string.Empty, styles.TextField, GUILayout.ExpandWidth(true), GUILayout.Height(styles.Px(30f)));
            //== 기한: 눌러서 달력과 시각을 고른다
            if (UiControls.LayoutButton(FormatDueButton(), DueButton(styles), GUILayout.Width(styles.Px(150f)), GUILayout.Height(styles.Px(30f))))
            {
                DateTime today = _clock.Now.Date;
                _duePicker.Toggle(_dueDate ?? today, _dueTime, true, true);
            }

            string addLabel = Texts.Get(_editingId != 0 ? "common.save" : "todo.add");
            if (UiControls.LayoutButton(addLabel, styles.Button, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(30f))))
            {
                _deferred.Add(Submit);
            }

            if (_editingId != 0 && UiControls.LayoutButton(Texts.Get("common.cancel"), styles.SecondaryButton, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(30f))))
            {
                _deferred.Add(ClearInput);
            }

            GUILayout.EndHorizontal();

            if (_errorKey != null)
            {
                GUILayout.Label(Texts.Get(_errorKey), styles.ErrorLabel);
            }

            if (_isFocusRequested && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl(InputControlName);
                _isFocusRequested = false;
            }
        }

        private void DrawDuePicker(UiStyles styles)
        {
            _pickerScroll = UiControls.BeginVerticalScroll(_pickerScroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(UiControls.ListWidth(_contentWidth, styles)));
            DatePickerPanel.Result result = _duePicker.Draw(styles, _clock.Now.Date);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            switch (result)
            {
                case DatePickerPanel.Result.Picked:
                {
                    DateTime date = _duePicker.SelectedDate;
                    TimeSpan? time = _duePicker.SelectedTime;
                    _deferred.Add(() =>
                    {
                        _dueDate = date;
                        _dueTime = time;
                    });
                    break;
                }

                case DatePickerPanel.Result.Cleared:
                    _deferred.Add(() =>
                    {
                        _dueDate = null;
                        _dueTime = null;
                    });
                    break;
            }
        }

        private void DrawList(UiStyles styles)
        {
            _listScroll = UiControls.BeginVerticalScroll(_listScroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(UiControls.ListWidth(_contentWidth, styles)));
            if (_entries.Count == 0)
            {
                GUILayout.Label(Texts.Get("todo.empty"), styles.MutedLabel);
            }
            else if (_doneCount == _entries.Count)
            {
                GUILayout.Label(Texts.Get("todo.all_done"), styles.MutedLabel);
            }

            EnsureRichStyles(styles);
            float rowHeight = styles.Px(32f);
            DateTime today = _clock.Now.Date;
            for (int i = 0; i < _entries.Count; i++)
            {
                TodoEntry entry = _entries[i];
                GUILayout.BeginHorizontal();

                if (UiControls.LayoutButton(entry.IsDone ? "☑" : "☐", styles.SecondaryButton, GUILayout.Width(rowHeight), GUILayout.Height(rowHeight)))
                {
                    _deferred.Add(() => SetDone(entry, entry.IsDone == false));
                }

                GUIStyle rowStyle = entry.Id == _editingId ? _richSelectedRow : _richRow;
                if (UiControls.LayoutButton(FormatRow(entry, today), rowStyle, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(rowHeight)))
                {
                    _deferred.Add(() => BeginEdit(entry));
                }

                if (entry.IsDone == false && UiControls.LayoutButton(Texts.Get("todo.to_schedule"), styles.SecondaryButton, GUILayout.ExpandWidth(false), GUILayout.Height(rowHeight)))
                {
                    TodoEntry captured = entry;
                    _deferred.Add(() => ScheduleRequested?.Invoke(captured));
                }

                if (UiControls.LayoutButton("×", styles.SecondaryButton, GUILayout.Width(rowHeight), GUILayout.Height(rowHeight)))
                {
                    _deferred.Add(() =>
                    {
                        _repository.Remove(entry.Id);
                        if (_editingId == entry.Id)
                        {
                            ClearInput();
                        }
                    });
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
        }

        private void DrawFooter(UiStyles styles)
        {
            GUILayout.BeginHorizontal();
            int remaining = _entries.Count - _doneCount;
            GUILayout.Label(remaining > 0 ? Texts.Format("todo.remaining", remaining) : string.Empty, styles.SmallLabel, GUILayout.ExpandWidth(true));
            if (_doneCount > 0 && UiControls.LayoutButton(Texts.Format("todo.clear_done", _doneCount), styles.SmallButton, GUILayout.ExpandWidth(false)))
            {
                _deferred.Add(() => _repository.RemoveDone());
            }

            GUILayout.EndHorizontal();
        }

        private void EnsureRichStyles(UiStyles styles)
        {
            if (_richRowSource == styles.Row)
            {
                return;
            }

            _richRowSource = styles.Row;
            _richRow = new GUIStyle(styles.Row) { richText = true, alignment = TextAnchor.MiddleLeft };
            _richSelectedRow = new GUIStyle(styles.SelectedRow) { richText = true, alignment = TextAnchor.MiddleLeft };
        }

        private static string FormatRow(TodoEntry entry, DateTime today)
        {
            string text = string.IsNullOrEmpty(entry.Text) ? "-" : entry.Text;
            if (entry.IsDone)
            {
                return "<color=#8AA3B8>" + EscapeRich(text) + "</color>";
            }

            if (entry.Due.HasValue == false)
            {
                return EscapeRich(text);
            }

            string due = Texts.Format("todo.due", FormatDue(entry.Due.Value, entry.DueTime));
            if (entry.IsOverdue(today))
            {
                return EscapeRich(text) + "  <color=#E0607A>" + Texts.Get("todo.overdue") + " · " + due + "</color>";
            }

            return EscapeRich(text) + "  <color=#6F8FB0>" + due + "</color>";
        }

        private static string FormatDue(DateTime date, TimeSpan? time)
        {
            string text = Texts.FormatDate(date, "format.month_day");
            return time.HasValue ? text + " " + date.Date.Add(time.Value).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) : text;
        }

        private string FormatDueButton()
        {
            string text = _dueDate.HasValue ? Texts.Get("todo.field.due") + " " + FormatDue(_dueDate.Value, _dueTime) : Texts.Get("todo.field.due_none");
            return text + "  ▾";
        }

        private GUIStyle DueButton(UiStyles styles)
        {
            if (_dueButtonSource != styles.TextField)
            {
                _dueButtonSource = styles.TextField;
                _dueButton = new GUIStyle(styles.TextField) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
                _dueButton.hover = _dueButton.normal;
                _dueButton.active = _dueButton.focused;
            }

            return _dueButton;
        }

        //== 사용자가 쓴 '<' 가 서식으로 읽히지 않게
        private static string EscapeRich(string text)
        {
            return text.Replace("<", "<\u200B");
        }

        #endregion

        #region Private Helpers - Edit

        //== Enter 로 추가. IME 조합 중의 Enter 는 조합 확정이므로 넘긴다
        private void HandleEnter()
        {
            Event current = Event.current;
            if (current.type != EventType.KeyDown || (current.keyCode != KeyCode.Return && current.keyCode != KeyCode.KeypadEnter))
            {
                return;
            }

            if (GUI.GetNameOfFocusedControl() != InputControlName)
            {
                return;
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            if (string.IsNullOrEmpty(Input.compositionString) == false)
            {
                return;
            }
#endif

            current.Use();
            _deferred.Add(Submit);
        }

        private void Submit()
        {
            if (string.IsNullOrWhiteSpace(_text))
            {
                _errorKey = "todo.error.empty";
                return;
            }

            TodoEntry entry;
            if (_editingId == 0 || _repository.TryGet(_editingId, out TodoEntry stored) == false)
            {
                entry = new TodoEntry();
            }
            else
            {
                entry = stored.Clone();
            }

            entry.Text = _text.Trim();
            entry.SetDue(_dueDate, _dueTime);
            if (_repository.Upsert(entry) <= 0)
            {
                _errorKey = "todo.error.save";
                return;
            }

            //== 이어서 쓸 수 있게 칸을 비우고 초점은 남긴다
            ClearInput();
            _isFocusRequested = true;
        }

        private void SetDone(TodoEntry entry, bool isDone)
        {
            TodoEntry copy = entry.Clone();
            copy.IsDone = isDone;
            if (_repository.Upsert(copy) <= 0)
            {
                _errorKey = "todo.error.save";
            }
        }

        private void BeginEdit(TodoEntry entry)
        {
            _editingId = entry.Id;
            _text = entry.Text ?? string.Empty;
            _dueDate = entry.Due;
            _dueTime = entry.DueTime;
            _duePicker.Close();
            _errorKey = null;
            _isFocusRequested = true;
        }

        private void ClearInput()
        {
            _editingId = 0;
            _text = string.Empty;
            _dueDate = null;
            _dueTime = null;
            _duePicker.Close();
            _errorKey = null;
        }

        private void Reload()
        {
            _entries.Clear();
            _doneCount = 0;
            IReadOnlyList<TodoEntry> all = _repository.GetAll();
            for (int i = 0; i < all.Count; i++)
            {
                _entries.Add(all[i]);
                if (all[i].IsDone)
                {
                    _doneCount++;
                }
            }

            _isDirty = false;
        }

        private void MarkDirty()
        {
            _isDirty = true;
        }

        #endregion
    }
}
