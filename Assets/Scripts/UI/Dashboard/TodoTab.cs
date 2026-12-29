using System;
using System.Collections.Generic;
using System.Globalization;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 할 일 탭. 위 칸에 쓰고 Enter(또는 추가)로 넣고, 네모를 눌러 끝낸다. [오늘] [전체] 로 볼 목록을 고른다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 여러 개 한 번에: 입력 칸은 여러 줄을 받는다(Shift+Enter·Alt+Enter 로 줄바꿈, 붙여 넣기 그대로. Enter 는 넣기). 넣을 때 TodoSplitter 규칙(줄바꿈·세미콜론·글머리표·번호, 세 조각 이상의 쉼표)으로 나누고,
    /// 조각마다 "내일", "금요일까지", "3시" 같은 말을 기한으로 읽는다(TodoInput). 둘 이상으로 나뉘면 입력 칸 아래에 어떻게 나뉘는지 미리 보여 준다.
    /// </para>
    /// <para>
    /// 오늘: 기한이 오늘이거나 지난 안 끝낸 할 일과 오늘 끝낸 할 일. 오늘 목록에서 넣으면 기한을 오늘로 둔다(글에 날짜가 있으면 그 날짜).
    /// 전체: 모든 할 일. 여기서 넣으면 기한 없이 넣는다. 기한 칸(▾)으로 직접 고르면 그 값이 우선이다.
    /// </para>
    /// <para>
    /// 시작: 따로 정하지 않으면 등록한 시각이다. 할 일을 눌러 고치기로 열면 '시작 날짜 정하기' 로 바꾸고 '등록 시각으로' 로 되돌린다.
    /// 정리: Organizer(앱의 AI 설정)가 있으면 '정리'(기본 정리, 무료·이 PC 안에서) 또는 'AI 정리' 단추가 보인다. 누르면 입력 칸의 글을 할 일 한 줄씩으로 다듬어 입력 칸에 다시 넣고,
    /// 사용자가 확인·수정한 뒤 Enter 로 넣는다(결과를 바로 저장하지 않음). 정리하는 동안 단추는 '정리 중…' 으로 바뀐다. AI 가 실패하면 기본 정리로 나눈 결과와 이유를 함께 보인다.
    /// </para>
    /// <para>
    /// 완료와 메모: 네모를 눌러 끝내면 그 줄 아래에 메모 칸이 열린다(비워 둬도 됨). 끝낸 할 일을 누르면 메모를 고친다.
    /// '일정으로' 를 누르면 그 글과 기한(없으면 오늘)으로 새 일정 입력을 연다(ScheduleRequested → DashboardView).
    /// </para>
    /// <para>
    /// 한글 등 IME 로 글자를 조합하는 중의 Enter 는 조합을 끝내는 키이므로 추가로 보지 않는다.
    /// </para>
    /// </remarks>
    public sealed class TodoTab
    {
        #region Constants

        private const string InputControlName = "TodoInput";
        private const string MemoControlName = "TodoMemo";
        private const int PreviewMaxItems = 4;

        //== 입력 칸 높이(4줄쯤)와 아래 단추 너비(UI 크기 1배 기준)
        private const float InputHeight = 84f;

        //== 이 줄 수 이상을 넣으면 '정리해서 나누기' 를 알려 준다
        private const int TidyPromptLines = 3;
        private const float ButtonWidth = 84f;

        #endregion

        #region Fields

        private readonly ITodoRepository _repository;
        private readonly IClock _clock;
        private readonly DeferredActions _deferred = new DeferredActions();

        private readonly List<TodoEntry> _entries = new List<TodoEntry>();
        private int _doneCount;
        private bool _isDirty = true;

        //== 목록 줄 글. 목록을 다시 읽을 때마다 _listVersion 을 올려 캐시를 비운다
        private readonly RowTextCache _rowTexts = new RowTextCache();
        private int _listVersion;
        private bool _isTodayView = true;
        private Vector2 _listScroll;
        private float _contentWidth;
        private Vector2 _pickerScroll;

        //== 입력 칸. 고치는 중이면 _editingId 가 0 이 아니다
        private string _text = string.Empty;
        private DateTime? _dueDate;
        private TimeSpan? _dueTime;
        private bool _isDuePicked;
        private DateTime? _startDate;
        private readonly DatePickerPanel _duePicker = new DatePickerPanel();
        private readonly DatePickerPanel _startPicker = new DatePickerPanel();

        //== 여러 개로 나뉠 때의 미리보기. 글이 바뀌는 이벤트와 컨트롤 수가 어긋나지 않게 Layout 에서만 다시 잰다
        private readonly List<string> _preview = new List<string>();
        private string _previewSource;

        //== 메모를 쓰는 할 일. 없으면 0
        private long _memoId;
        private string _memoText = string.Empty;
        private bool _isMemoFocusRequested;

        //== 입력 칸처럼 보이는 기한 단추와 여러 줄 입력 칸. 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _dueButtonSource;
        private GUIStyle _dueButton;
        private GUIStyle _inputSource;
        private GUIStyle _input;
        private long _editingId;
        private string _errorKey;
        private string _infoText;

        //== AI 를 아직 설정하지 않았을 때 'AI 정리' 를 누르면 펼치는 안내
        private bool _isAiGuideOpen;
        private bool _isFocusRequested;

        //== Enter 키 이벤트를 처리했고 같은 Enter 의 글자 이벤트('\n')를 삼킬 차례인지
        private bool _isEnterCharPending;

        //== 입력 칸 안내 글·아래 한 줄 글 모양. 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _placeholderSource;
        private GUIStyle _placeholder;
        private GUIStyle _lineSource;
        private GUIStyle _line;
        private GUIStyle _errorLine;
        private GUIStyle _singleLineSource;
        private GUIStyle _singleLine;

        //== 기한 색을 넣으려고 행 모양을 서식 허용으로 복사해 둔다. 원본이 바뀌면(배율, 언어) 다시 만든다
        private GUIStyle _richRowSource;
        private GUIStyle _richRow;
        private GUIStyle _richSelectedRow;
        private GUIStyle _memoLine;

        #endregion

        #region Properties

        /// <summary>'AI 정리' 에 쓸 정리기. null 이거나 준비가 안 됐으면 단추를 숨긴다.</summary>
        public ITodoOrganizer Organizer { get; set; }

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
                    //== 오늘 목록에 없는 할 일이면 전체로 바꿔 보이게 한다
                    if (IsInToday(entry, _clock.Now) == false)
                    {
                        SetTodayView(false);
                    }

                    BeginEdit(entry);
                }
            });
        }

        /// <param name="contentWidth">탭 안쪽 너비. 목록 줄을 이 너비에 맞춰 스크롤바에 가리지 않게 합니다.</param>
        public void Draw(UiStyles styles, float contentWidth)
        {
            _contentWidth = contentWidth;
            _deferred.RunOnLayout();
            if (Event.current.type == EventType.Layout)
            {
                if (_isDirty)
                {
                    Reload();
                }

                RefreshPreview();

                //== 설정에서 AI 를 넣었으면 안내는 접는다
                if (_isAiGuideOpen && Organizer != null && Organizer.IsReady)
                {
                    _isAiGuideOpen = false;
                }
            }

            _duePicker.Sync();
            _startPicker.Sync();
            DrawViewSwitch(styles);
            GUILayout.Space(styles.Px(4f));
            DrawInput(styles);
            GUILayout.Space(styles.Px(6f));

            //== 날짜 고르기는 달력과 시·분 칸까지 있어 길다. 펼친 동안은 목록 자리에서 스크롤로 보인다
            if (_duePicker.IsOpen)
            {
                DrawPicker(styles, _duePicker, OnDuePicked, OnDueCleared);
                return;
            }

            if (_startPicker.IsOpen)
            {
                DrawPicker(styles, _startPicker, OnStartPicked, OnStartCleared);
                return;
            }

            DrawList(styles);
            GUILayout.Space(styles.Px(6f));
            DrawFooter(styles);
        }

        #endregion

        #region Private Helpers - Draw

        private void DrawViewSwitch(UiStyles styles)
        {
            GUILayout.BeginHorizontal();
            if (UiControls.LayoutButton(Texts.Get("todo.view.today"), _isTodayView ? styles.SelectedChip : styles.Chip, GUILayout.ExpandWidth(false)) && _isTodayView == false)
            {
                _deferred.Add(() => SetTodayView(true));
            }

            if (UiControls.LayoutButton(Texts.Get("todo.view.all"), _isTodayView ? styles.Chip : styles.SelectedChip, GUILayout.ExpandWidth(false)) && _isTodayView)
            {
                _deferred.Add(() => SetTodayView(false));
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawInput(UiStyles styles)
        {
            HandleEnter();

            //== 입력 칸은 탭 너비를 꽉 채운 고정 크기. 글 길이에 따라 커지지 않고, 넘치면 칸 안에서 줄이 넘어간다
            GUIStyle inputStyle = InputStyle(styles);
            Rect inputRect = GUILayoutUtility.GetRect(GUIContent.none, inputStyle, GUILayout.ExpandWidth(true), GUILayout.Height(styles.Px(InputHeight)));
            GUI.SetNextControlName(InputControlName);
            _text = GUI.TextArea(inputRect, _text ?? string.Empty, inputStyle);
            DrawPlaceholder(styles, inputRect);
            GUILayout.Space(styles.Px(4f));

            //== [기한 ▾ (남은 너비)] [추가] [취소] [AI 정리]
            GUILayout.BeginHorizontal();
            if (UiControls.LayoutDropdownButton(FormatDueButton(), DueButton(styles), styles, GUILayout.ExpandWidth(true), GUILayout.MinWidth(styles.Px(120f)), GUILayout.Height(styles.Px(UiControls.FieldHeight))))
            {
                DateTime today = _clock.Now.Date;
                _startPicker.Close();
                _duePicker.Toggle(_dueDate ?? today, _dueTime, true, true);
            }

            //== 단추는 ButtonWidth 이상, 글이 길면(긴 언어) 글에 맞춰 넓힌다
            string addLabel = Texts.Get(_editingId != 0 ? "common.save" : "todo.add");
            if (UiControls.LayoutButton(addLabel, styles.Button, GUILayout.Width(UiControls.FitWidth(styles.Button, addLabel, styles.Px(ButtonWidth))), GUILayout.Height(styles.Px(UiControls.FieldHeight))))
            {
                _deferred.Add(Submit);
            }

            string cancelLabel = Texts.Get("common.cancel");
            if (_editingId != 0 && UiControls.LayoutButton(cancelLabel, styles.SecondaryButton, GUILayout.Width(UiControls.FitWidth(styles.SecondaryButton, cancelLabel, styles.Px(ButtonWidth))), GUILayout.Height(styles.Px(UiControls.FieldHeight))))
            {
                _deferred.Add(ClearInput);
            }

            //== 설정 전에도 단추는 보인다. 누르면 무엇을 하는지와 설정 여는 길을 알려 준다
            if (_editingId == 0 && Organizer != null)
            {
                bool isBusy = Organizer.IsBusy;
                bool wasEnabled = GUI.enabled;
                GUI.enabled = wasEnabled && isBusy == false;
                string organizeLabel = Texts.Get(isBusy ? "todo.ai.busy" : Organizer.UsesAi ? "todo.ai" : "todo.tidy");
                if (UiControls.LayoutButton(organizeLabel, styles.SecondaryButton, GUILayout.Width(UiControls.FitWidth(styles.SecondaryButton, organizeLabel, styles.Px(ButtonWidth))), GUILayout.Height(styles.Px(UiControls.FieldHeight))))
                {
                    _deferred.Add(RequestOrganize);
                }

                GUI.enabled = wasEnabled;
            }

            GUILayout.EndHorizontal();

            if (_isAiGuideOpen && _editingId == 0)
            {
                DrawAiGuide(styles);
            }

            if (_editingId != 0)
            {
                DrawStartRow(styles);
            }
            else if (_preview.Count > 1)
            {
                GUILayout.Label(FormatPreview(), LineStyle(styles, false));
                if (_preview.Count >= TidyPromptLines && Organizer != null && Organizer.IsReady && Organizer.IsBusy == false)
                {
                    DrawTidyPrompt(styles);
                }
            }

            if (_errorKey != null)
            {
                GUILayout.Label(Texts.Get(_errorKey), LineStyle(styles, true));
            }
            else if (_infoText != null)
            {
                GUILayout.Label(_infoText, LineStyle(styles, false));
            }

            if (_isFocusRequested && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl(InputControlName);
                _isFocusRequested = false;
            }
        }

        //== 정리를 아직 쓸 수 없을 때의 안내와 설정 열기
        //== 여러 줄을 붙여 넣었을 때 정리 기능을 알려 준다. 기본 정리는 무료·이 PC 안에서만 하고, AI 를 쓰지 않으면 AI 설정으로 가는 작은 단추를 둔다
        //== 한 줄에 안 들어가면(긴 언어·좁은 창) 단추가 다음 줄로 내려간다
        private void DrawTidyPrompt(UiStyles styles)
        {
            float h = styles.Px(UiControls.SmallRowHeight);
            UiFlowRow flow = UiFlowRow.Begin(_contentWidth);
            flow.Label(Texts.Get("todo.tidy_prompt"), styles.FormSmallLabel, h);
            string key = Organizer.UsesAi ? "todo.tidy_prompt.run_ai" : "todo.tidy_prompt.run";
            if (flow.Button(Texts.Get(key), styles.SmallButton, h))
            {
                _deferred.Add(RequestOrganize);
            }

            if (Organizer.UsesAi == false && flow.Button(Texts.Get("todo.tidy_prompt.ai_more"), styles.SmallButton, h))
            {
                _deferred.Add(() => Organizer?.OpenSetup());
            }

            flow.End();
        }

        private void DrawAiGuide(UiStyles styles)
        {
            GUILayout.BeginVertical(styles.SettingRow);
            GUILayout.Label(Texts.Get("todo.ai.guide"), styles.SmallLabel);
            GUILayout.BeginHorizontal();
            if (UiControls.LayoutButton(Texts.Get("todo.ai.setup"), styles.Button, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(28f))))
            {
                Organizer?.OpenSetup();
            }

            if (UiControls.LayoutButton(Texts.Get("picker.close"), styles.SecondaryButton, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(28f))))
            {
                _deferred.Add(() => _isAiGuideOpen = false);
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        //== 고치는 중일 때만: 시작(등록 시각 또는 정한 날짜)과 바꾸기
        private void DrawStartRow(UiStyles styles)
        {
            if (_repository.TryGet(_editingId, out TodoEntry stored) == false)
            {
                return;
            }

            string start = _startDate.HasValue
                ? Texts.Format("todo.start.custom", Texts.FormatDate(_startDate.Value, "format.month_day"))
                : Texts.Format("todo.start.created", FormatStamp(new DateTime(stored.CreatedTicks), _clock.Now));
            //== 글과 작은 단추를 같은 높이로 두어 한 줄에 서게 한다. 글은 입력 칸 글 시작점에 맞춘다. 한 줄에 안 들어가면 단추가 다음 줄로
            float smallHeight = styles.Px(UiControls.SmallRowHeight);
            UiFlowRow flow = UiFlowRow.Begin(_contentWidth);
            flow.Label(start, SingleLineStyle(styles), smallHeight);
            if (flow.Button(Texts.Get("todo.start.pick"), styles.SmallButton, smallHeight))
            {
                _duePicker.Close();
                _startPicker.Toggle(_startDate ?? _clock.Now.Date, null, false, true);
            }

            if (_startDate.HasValue && flow.Button(Texts.Get("todo.start.reset"), styles.SmallButton, smallHeight))
            {
                _deferred.Add(() => _startDate = null);
            }

            flow.End();
        }

        private void DrawPicker(UiStyles styles, DatePickerPanel picker, Action<DateTime, TimeSpan?> onPicked, Action onCleared)
        {
            _pickerScroll = UiControls.BeginVerticalScroll(_pickerScroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(UiControls.ListWidth(_contentWidth, styles)));
            DatePickerPanel.Result result = picker.Draw(styles, _clock.Now.Date);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            switch (result)
            {
                case DatePickerPanel.Result.Picked:
                {
                    DateTime date = picker.SelectedDate;
                    TimeSpan? time = picker.SelectedTime;
                    _deferred.Add(() => onPicked(date, time));
                    break;
                }

                case DatePickerPanel.Result.Cleared:
                    _deferred.Add(onCleared);
                    break;
            }
        }

        private void DrawList(UiStyles styles)
        {
            float listWidth = UiControls.ListWidth(_contentWidth, styles);
            _listScroll = UiControls.BeginVerticalScroll(_listScroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(listWidth));
            if (_entries.Count == 0)
            {
                GUILayout.Label(Texts.Get(_isTodayView ? "todo.empty_today" : "todo.empty"), styles.MutedLabel);
            }
            else if (_doneCount == _entries.Count)
            {
                GUILayout.Label(Texts.Get("todo.all_done"), styles.MutedLabel);
            }

            EnsureRichStyles(styles);
            float rowHeight = styles.Px(32f);
            DateTime now = _clock.Now;

            //== 줄 글은 목록·고른 항목이 그대로면 같은 초 안에서는 지난번 것을 쓴다
            _rowTexts.Validate(_entries.Count, _listVersion, _editingId, _memoId, now.Ticks / TimeSpan.TicksPerSecond);
            for (int i = 0; i < _entries.Count; i++)
            {
                TodoEntry entry = _entries[i];
                GUILayout.BeginHorizontal();

                if (UiControls.LayoutCheckbox(entry.IsDone, rowHeight, styles.Row))
                {
                    _deferred.Add(() => SetDone(entry, entry.IsDone == false));
                }

                bool isSelected = entry.Id == _editingId || entry.Id == _memoId;
                GUIStyle rowStyle = isSelected ? _richSelectedRow : _richRow;
                if (_rowTexts.TryGet(i, out string rowText) == false)
                {
                    rowText = FormatRow(entry, now, isSelected);
                    _rowTexts.Set(i, rowText);
                }

                if (UiControls.LayoutButton(rowText, rowStyle, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(rowHeight)))
                {
                    //== 끝낸 할 일은 메모를, 안 끝낸 할 일은 고치기를 연다
                    _deferred.Add(() =>
                    {
                        if (entry.IsDone)
                        {
                            OpenMemo(entry);
                        }
                        else
                        {
                            BeginEdit(entry);
                        }
                    });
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
                        if (_repository.Remove(entry.Id))
                        {
                            UiControls.Play(UiSound.Delete);
                        }

                        if (_editingId == entry.Id)
                        {
                            ClearInput();
                        }

                        if (_memoId == entry.Id)
                        {
                            CloseMemo();
                        }
                    });
                }

                GUILayout.EndHorizontal();

                if (entry.Id == _memoId)
                {
                    DrawMemoEditor(styles, rowHeight, listWidth);
                }
                else if (entry.HasMemo)
                {
                    //== 메모 미리보기는 여러 줄 칸: 너비를 직접 주어 높이를 글에 맞춘다(가로 묶음 안의 줄바꿈 글은 높이를 한 줄로 잘못 잴 때가 있음)
                    float indent = RowTextIndent(styles, rowHeight) - _memoLine.margin.left;
                    GUILayout.BeginHorizontal();
                    GUILayout.Space(indent);
                    UiControls.WrappedLabel("✎ " + entry.Memo, _memoLine, Mathf.Max(styles.Px(40f), listWidth - indent - _memoLine.margin.horizontal));
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
        }

        private void DrawMemoEditor(UiStyles styles, float indent, float listWidth)
        {
            //== 메모 칸 상자는 위 줄(할 일 단추) 상자와, 안내 글은 메모 칸 글과 같은 곳에서 시작한다
            float boxIndent = RowBoxIndent(styles, indent) - styles.TextField.margin.left;
            GUILayout.BeginHorizontal();
            GUILayout.Space(boxIndent);
            GUI.SetNextControlName(MemoControlName);
            _memoText = GUILayout.TextField(_memoText ?? string.Empty, styles.TextField, GUILayout.ExpandWidth(true), GUILayout.Height(styles.Px(28f)));
            if (UiControls.LayoutButton(Texts.Get("todo.memo.save"), styles.SmallButton, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(28f))))
            {
                _deferred.Add(SaveMemo);
            }

            if (UiControls.LayoutButton(Texts.Get("picker.close"), styles.SmallButton, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(28f))))
            {
                _deferred.Add(CloseMemo);
            }

            GUILayout.EndHorizontal();

            //== 글이 바뀌는 이벤트와 컨트롤 수가 어긋나지 않게 안내는 늘 보인다
            GUIStyle hintStyle = LineStyle(styles, false);
            GUILayout.BeginHorizontal();
            GUILayout.Space(boxIndent);
            UiControls.WrappedLabel(Texts.Get("todo.memo.hint"), hintStyle, Mathf.Max(styles.Px(40f), listWidth - boxIndent - hintStyle.margin.horizontal));
            GUILayout.EndHorizontal();

            if (_isMemoFocusRequested && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl(MemoControlName);
                _isMemoFocusRequested = false;
            }
        }

        private void DrawFooter(UiStyles styles)
        {
            GUILayout.BeginHorizontal();
            int remaining = _entries.Count - _doneCount;
            float smallHeight = styles.Px(UiControls.SmallRowHeight);
            GUILayout.Label(remaining > 0 ? Texts.Format("todo.remaining", remaining) : string.Empty, styles.FormSmallLabel, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(smallHeight));
            //== 끝낸 할 일은 지우지 않고 하루 탭으로 옮긴다(끝낸 날 달력·목록에 남아 한 일을 돌아볼 수 있음)
            if (_doneCount > 0 && UiControls.LayoutButton(Texts.Format("todo.archive_done", _doneCount), styles.SmallButton, GUILayout.ExpandWidth(false), GUILayout.Height(smallHeight)))
            {
                _deferred.Add(() =>
                {
                    if (_repository.ArchiveDone() > 0)
                    {
                        UiControls.Play(UiSound.Done);
                    }
                });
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
            _memoLine = new GUIStyle(styles.SmallLabel) { wordWrap = true, padding = new RectOffset() };
        }

        //== 입력 칸이 비어 있으면 칸 안에 흐린 안내 글(여러 개 넣는 법 · 정리). IME 조합 중에는 그리지 않는다
        private void DrawPlaceholder(UiStyles styles, Rect inputRect)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(_text) == false)
            {
                return;
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            if (string.IsNullOrEmpty(Input.compositionString) == false)
            {
                return;
            }
#endif

            bool isTidyReady = Organizer != null && Organizer.IsReady;
            string hintKey = isTidyReady == false ? "todo.input_hint" : Organizer.UsesAi ? "todo.input_hint_ai" : "todo.input_hint_tidy";
            GUI.Label(inputRect, Texts.Get(hintKey), PlaceholderStyle(styles));
        }

        private GUIStyle PlaceholderStyle(UiStyles styles)
        {
            InputStyle(styles);
            if (_placeholder == null || _placeholderSource != _input)
            {
                _placeholderSource = _input;
                _placeholder = new GUIStyle(_input);
                _placeholder.normal.background = null;
                _placeholder.normal.textColor = UiTheme.WithAlpha(UiTheme.InkMuted, 0.7f);
            }

            return _placeholder;
        }

        //== 입력 칸 아래 한 줄 글(미리 보기·알림·오류). 입력 칸 글 시작점에 맞춘다
        private GUIStyle LineStyle(UiStyles styles, bool isError)
        {
            if (_lineSource != styles.SmallLabel)
            {
                _lineSource = styles.SmallLabel;
                RectOffset field = styles.TextField.margin;
                _line = new GUIStyle(styles.SmallLabel)
                {
                    alignment = TextAnchor.MiddleLeft,
                    margin = new RectOffset(field.left, field.right, styles.PxInt(1f), styles.PxInt(1f)),
                    padding = new RectOffset(styles.TextField.padding.left, 0, 0, 0)
                };
                _errorLine = new GUIStyle(_line);
                _errorLine.normal.textColor = UiTheme.Error;
            }

            return isError ? _errorLine : _line;
        }

        //== LineStyle 과 같은 글이되 한 줄(잘라 냄). 작은 단추 옆에 같은 높이로 서는 글에 쓴다
        private GUIStyle SingleLineStyle(UiStyles styles)
        {
            LineStyle(styles, false);
            if (_singleLineSource != _line)
            {
                _singleLineSource = _line;
                _singleLine = new GUIStyle(_line) { wordWrap = false, clipping = TextClipping.Clip };
            }

            return _singleLine;
        }

        //== 목록 줄 상자가 시작하는 x(체크 상자 + 여백). 체크 상자와 줄 단추는 styles.Row 의 바깥 여백을 쓴다
        private static float RowBoxIndent(UiStyles styles, float checkboxSize)
        {
            RectOffset margin = styles.Row.margin;
            return margin.left + checkboxSize + Mathf.Max(margin.right, margin.left);
        }

        //== 목록 줄 글이 시작하는 x
        private static float RowTextIndent(UiStyles styles, float checkboxSize)
        {
            return RowBoxIndent(styles, checkboxSize) + styles.Row.padding.left;
        }

        private GUIStyle InputStyle(UiStyles styles)
        {
            if (_inputSource != styles.TextField)
            {
                _inputSource = styles.TextField;
                _input = new GUIStyle(styles.TextField) { wordWrap = true, alignment = TextAnchor.UpperLeft, clipping = TextClipping.Clip, stretchWidth = true };
            }

            return _input;
        }

        //== 선택된 줄은 진한 파란 바탕(SelectedRow)이라, 흰 바탕용 흐린 글자색을 그대로 쓰면 묻힌다. 바탕에 맞는 밝은 색으로 바꾼다
        private static string FormatRow(TodoEntry entry, DateTime now, bool isSelected)
        {
            string text = string.IsNullOrEmpty(entry.Text) ? "-" : entry.OneLineText;
            if (entry.IsDone)
            {
                string done = entry.DoneTicks > 0 ? "  · " + Texts.Format("todo.done_at", FormatStamp(new DateTime(entry.DoneTicks), now)) : string.Empty;
                return (isSelected ? "<color=#DCEBFA>" : "<color=#8AA3B8>") + EscapeRich(text) + done + "</color>";
            }

            string start = (isSelected ? "  <color=#CFE2F5>" : "  <color=#9AAFC2>") + FormatStart(entry, now) + "</color>";
            if (entry.Due.HasValue == false)
            {
                return EscapeRich(text) + start;
            }

            string due = Texts.Format("todo.due", FormatDue(entry.Due.Value, entry.DueTime));
            if (entry.IsOverdue(now.Date))
            {
                return EscapeRich(text) + (isSelected ? "  <color=#FFD3DC>" : "  <color=#E0607A>") + Texts.Get("todo.overdue") + " · " + due + "</color>" + start;
            }

            return EscapeRich(text) + (isSelected ? "  <color=#E3EFFA>" : "  <color=#6F8FB0>") + due + "</color>" + start;
        }

        //== 시작: 정한 날짜면 "12/23부터", 아니면 등록 시각("14:32 등록", 오늘이 아니면 날짜)
        private static string FormatStart(TodoEntry entry, DateTime now)
        {
            if (entry.HasCustomStart)
            {
                return Texts.Format("todo.start.from", Texts.FormatDate(entry.Start, "format.month_day"));
            }

            return entry.CreatedTicks > 0 ? Texts.Format("todo.start.created_short", FormatStamp(entry.Start, now)) : string.Empty;
        }

        //== 오늘이면 시각만, 아니면 날짜와 시각
        private static string FormatStamp(DateTime time, DateTime now)
        {
            string clock = time.ToString("HH:mm", CultureInfo.InvariantCulture);
            return time.Date == now.Date ? clock : Texts.FormatDate(time, "format.month_day") + " " + clock;
        }

        private static string FormatDue(DateTime date, TimeSpan? time)
        {
            string text = Texts.FormatDate(date, "format.month_day");
            return time.HasValue ? text + " " + date.Date.Add(time.Value).ToString("HH:mm", CultureInfo.InvariantCulture) : text;
        }

        private string FormatDueButton()
        {
            string text;
            if (_dueDate.HasValue)
            {
                text = Texts.Get("todo.field.due") + " " + FormatDue(_dueDate.Value, _dueTime);
            }
            else if (_isTodayView && _editingId == 0 && _isDuePicked == false)
            {
                text = Texts.Get("todo.field.due_today");
            }
            else
            {
                text = Texts.Get("todo.field.due_none");
            }

            return text;
        }

        private string FormatPreview()
        {
            int shown = Mathf.Min(PreviewMaxItems, _preview.Count);
            string items = string.Join(" · ", _preview.GetRange(0, shown));
            if (_preview.Count > shown)
            {
                items += " …";
            }

            return Texts.Format("todo.split_preview", _preview.Count, items);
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

        //== Enter 로 추가(메모 칸이면 메모 저장). Shift+Enter·Alt+Enter 는 입력 칸에 줄바꿈(새로 넣을 때는 줄마다 할 일 하나, 고칠 때는 그 할 일 안의 줄바꿈). IME 조합 중의 Enter 는 조합 확정이므로 넘긴다
        //== 한 번의 Enter 는 키 이벤트(Return)와 글자 이벤트('\n') 둘로 온다. 글자 이벤트까지 삼켜야 TextArea 가 줄바꿈을 넣지 않는다(저장 뒤 빈 줄이 남던 문제)
        private void HandleEnter()
        {
            Event current = Event.current;
            if (current.type != EventType.KeyDown)
            {
                return;
            }

            bool isEnterKey = current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter;
            bool isEnterChar = current.keyCode == KeyCode.None && (current.character == '\n' || current.character == '\r');
            if (isEnterKey == false && isEnterChar == false)
            {
                //== 다른 키가 오면 삼킬 글자 이벤트는 오지 않는 것으로 본다
                if (current.keyCode != KeyCode.None)
                {
                    _isEnterCharPending = false;
                }

                return;
            }

            string focused = GUI.GetNameOfFocusedControl();
            bool isInput = focused == InputControlName;
            bool isMemo = focused == MemoControlName;
            if (isInput == false && isMemo == false)
            {
                return;
            }

            //== 방금 처리한 Enter 의 글자 이벤트
            if (isEnterChar && _isEnterCharPending)
            {
                _isEnterCharPending = false;
                current.Use();
                return;
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            if (isEnterKey && string.IsNullOrEmpty(Input.compositionString) == false)
            {
                return;
            }
#endif

            _isEnterCharPending = isEnterKey;
            if (isInput && (current.shift || current.alt))
            {
                //== 줄바꿈은 입력 칸이 직접 넣게 둔다. 이 이벤트를 줄바꿈 글자 이벤트로 바꿔 넘기면 커서·스크롤이 입력 칸의 보통 타자와 똑같이 움직인다
                //== (직접 글을 끼워 넣으면 한 프레임 동안 커서 위치가 맞지 않아 글이 튀었다). 뒤따르는 진짜 글자 이벤트는 위에서 삼킨다
                current.keyCode = KeyCode.None;
                current.character = '\n';
                current.modifiers = EventModifiers.None;
                return;
            }

            current.Use();
            _deferred.Add(isMemo ? new Action(SaveMemo) : Submit);
        }

        //== 고친 글의 줄바꿈 정리: \r\n → \n, 줄 끝 공백과 앞뒤 빈 줄을 지우고, 빈 줄이 여럿 이어지면 하나만
        private static string NormalizeLines(string text)
        {
            string[] lines = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            System.Text.StringBuilder builder = new System.Text.StringBuilder(text?.Length ?? 0);
            bool isBlankPending = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd();
                if (line.Trim().Length == 0)
                {
                    isBlankPending = builder.Length > 0;
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append(isBlankPending ? "\n\n" : "\n");
                }

                builder.Append(line);
                isBlankPending = false;
            }

            return builder.ToString().Trim();
        }

        //== 오류 글을 보이고 오류 소리를 낸다. 지울 때는 _errorKey 에 바로 null 을 넣는다
        private void SetError(string errorKey)
        {
            _errorKey = errorKey;
            UiControls.Play(UiSound.Error);
        }

        private void Submit()
        {
            if (string.IsNullOrWhiteSpace(_text))
            {
                SetError("todo.error.empty");
                return;
            }

            if (_editingId != 0 && _repository.TryGet(_editingId, out TodoEntry stored))
            {
                TodoEntry entry = stored.Clone();
                //== 고칠 때는 한 할 일 안의 줄바꿈을 지킨다(새로 넣을 때만 줄마다 나눔)
                entry.Text = NormalizeLines(_text);
                entry.SetDue(_dueDate, _dueTime);
                entry.SetStartDate(_startDate);
                if (_repository.Upsert(entry) <= 0)
                {
                    SetError("todo.error.save");
                    return;
                }
            }
            else if (AddMany() == false)
            {
                SetError("todo.error.save");
                return;
            }

            //== 이어서 쓸 수 있게 칸을 비우고 초점은 남긴다
            ClearInput();
            _isFocusRequested = true;
        }

        //== 나눠서 넣는다. 기한 칸을 직접 골랐으면 모든 조각에 그 기한을, 아니면 조각 글의 날짜 또는 목록 기본값(오늘 목록이면 오늘)
        private bool AddMany()
        {
            DateTime now = _clock.Now;
            DateTime? defaultDue = _isTodayView ? now.Date : (DateTime?)null;
            List<TodoEntry> entries = TodoInput.Create(_text, now, defaultDue);
            bool isAllSaved = true;
            for (int i = 0; i < entries.Count; i++)
            {
                TodoEntry entry = entries[i];
                if (_isDuePicked)
                {
                    entry.SetDue(_dueDate, _dueTime);
                }

                isAllSaved &= _repository.Upsert(entry) > 0;
            }

            return isAllSaved && entries.Count > 0;
        }

        //== 기본 정리나 AI 로 다듬어 입력 칸에 다시 넣는다. 사용자가 확인한 뒤 Enter 로 넣는다
        private void RequestOrganize()
        {
            if (Organizer == null || Organizer.IsBusy)
            {
                return;
            }

            //== 정리를 꺼 두었거나 고른 AI 가 아직 준비되지 않았으면(설치·키) 안내를 펼친다
            if (Organizer.IsReady == false)
            {
                _isAiGuideOpen = true;
                return;
            }

            _isAiGuideOpen = false;

            if (string.IsNullOrWhiteSpace(_text))
            {
                SetError("todo.error.empty");
                return;
            }

            _errorKey = null;
            _infoText = null;
            Organizer.Organize(_text, (lines, errorKey) => _deferred.Add(() =>
            {
                //== 실패했는데 나눈 줄도 없으면 이유만 보인다
                if (errorKey != null && lines.Count == 0)
                {
                    SetError(errorKey);
                    return;
                }

                _text = string.Join("\n", lines);
                if (errorKey != null)
                {
                    //== AI 가 안 돼서 기본 정리로 나눈 경우
                    _infoText = Texts.Format("todo.ai.fallback", Texts.Get(errorKey));
                }
                else
                {
                    _infoText = Texts.Format(Organizer.UsesAi ? "todo.ai.done" : "todo.tidy.done", lines.Count);
                }

                _isFocusRequested = true;
            }));
        }

        private void SetDone(TodoEntry entry, bool isDone)
        {
            TodoEntry copy = entry.Clone();
            copy.IsDone = isDone;
            if (_repository.Upsert(copy) <= 0)
            {
                SetError("todo.error.save");
                return;
            }

            //== 끝내면 바로 메모를 남길 수 있게 연다. 되돌리면 닫는다
            if (isDone)
            {
                UiControls.Play(UiSound.Done);
                OpenMemo(copy);
            }
            else if (_memoId == entry.Id)
            {
                CloseMemo();
            }
        }

        private void OpenMemo(TodoEntry entry)
        {
            _memoId = entry.Id;
            _memoText = entry.Memo ?? string.Empty;
            _isMemoFocusRequested = true;
        }

        private void SaveMemo()
        {
            if (_memoId != 0 && _repository.TryGet(_memoId, out TodoEntry stored))
            {
                TodoEntry copy = stored.Clone();
                copy.Memo = string.IsNullOrWhiteSpace(_memoText) ? null : _memoText.Trim();
                if (_repository.Upsert(copy) <= 0)
                {
                    SetError("todo.error.save");
                    return;
                }
            }

            CloseMemo();
        }

        private void CloseMemo()
        {
            _memoId = 0;
            _memoText = string.Empty;
            GUIUtility.keyboardControl = 0;
        }

        private void BeginEdit(TodoEntry entry)
        {
            CloseMemo();
            _editingId = entry.Id;
            _text = entry.Text ?? string.Empty;
            _dueDate = entry.Due;
            _dueTime = entry.DueTime;
            _isDuePicked = true;
            _startDate = entry.HasCustomStart ? entry.Start.Date : (DateTime?)null;
            _duePicker.Close();
            _startPicker.Close();
            _errorKey = null;
            _isFocusRequested = true;
        }

        private void ClearInput()
        {
            _infoText = null;
            _editingId = 0;
            _text = string.Empty;
            _dueDate = null;
            _dueTime = null;
            _isDuePicked = false;
            _startDate = null;
            _duePicker.Close();
            _startPicker.Close();
            _errorKey = null;
        }

        private void OnDuePicked(DateTime date, TimeSpan? time)
        {
            _dueDate = date;
            _dueTime = time;
            _isDuePicked = true;
        }

        private void OnDueCleared()
        {
            _dueDate = null;
            _dueTime = null;
            _isDuePicked = true;
        }

        private void OnStartPicked(DateTime date, TimeSpan? time)
        {
            _startDate = date.Date;
        }

        private void OnStartCleared()
        {
            _startDate = null;
        }

        private void SetTodayView(bool isToday)
        {
            if (_isTodayView == isToday)
            {
                return;
            }

            _isTodayView = isToday;
            _listScroll = Vector2.zero;
            CloseMemo();
            _isDirty = true;
        }

        //== 글이 바뀌었을 때만 다시 나눈다(고치는 중에는 나누지 않음)
        private void RefreshPreview()
        {
            string source = _editingId != 0 ? string.Empty : _text ?? string.Empty;
            if (source == _previewSource)
            {
                return;
            }

            _previewSource = source;
            TodoSplitter.Split(source, _preview);
        }

        private void Reload()
        {
            _entries.Clear();
            _doneCount = 0;
            DateTime now = _clock.Now;
            IReadOnlyList<TodoEntry> all = _repository.GetAll();
            for (int i = 0; i < all.Count; i++)
            {
                TodoEntry entry = all[i];

                //== 하루 탭으로 옮긴 끝낸 할 일은 목록에 두지 않는다
                if (entry.IsArchived || _isTodayView && IsInToday(entry, now) == false)
                {
                    continue;
                }

                _entries.Add(entry);
                if (entry.IsDone)
                {
                    _doneCount++;
                }
            }

            _listVersion++;
            _isDirty = false;
        }

        //== 오늘 목록: 기한이 오늘이거나 지난 안 끝낸 할 일, 오늘 끝낸 할 일
        private static bool IsInToday(TodoEntry entry, DateTime now)
        {
            if (entry.IsDone)
            {
                return entry.DoneTicks > 0 && new DateTime(entry.DoneTicks).Date == now.Date;
            }

            return entry.Due.HasValue && entry.Due.Value <= now.Date;
        }

        private void MarkDirty()
        {
            _isDirty = true;
        }

        #endregion
    }
}
