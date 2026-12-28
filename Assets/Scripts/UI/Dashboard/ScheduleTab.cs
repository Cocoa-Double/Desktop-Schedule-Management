using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 일정 탭. 처음에는 월간 달력(칸 안에 일정 이름 막대)을 보이고, 날을 누르면 그날 목록, 막대를 누르면 그 일정 고치기로 갑니다.
    /// </summary>
    /// <remarks>
    /// 머리줄: 달력이면 [◀] 2026년 12월 [▶] [오늘], 하루 목록이면 [◀] 12월 24일 (목) [▶] [오늘] [달력]. '오늘' 단추는 이미 오늘(이번 달)을 보고 있으면 숨깁니다.
    /// 일정을 고치는 동안에는 머리줄을 숨깁니다(날짜는 편집 칸에서 고름). 저장·취소하면 보던 화면(달력·하루)으로 돌아갑니다.
    /// 날짜·시각 칸은 너그럽게 받습니다(예: 내일, 12/24, 9, 930, 오후 3시). 규칙은 DateTimeInput 참고.
    /// 목록은 저장소가 바뀌거나 날짜를 옮길 때만 다시 읽습니다. 반복 일정은 그날의 발생으로 펼쳐 보여 주고 ↻ 를 붙입니다.
    /// 반복 일정을 고치거나 지우면 반복 전체에 적용됩니다(날짜 칸은 반복이 시작하는 날).
    /// 편집 칸: 제목 → 종일 · 시작(날짜·시각) · 끝(날짜·시각, 다른 날 가능) · 음력 → 색 · 알람 → 쓰는 것만 반복 · D-Day · 장소 · 링크 줄 → '+' 칩 → 메모.
    /// 하루 목록 줄에는 색 점, 여러 날 일정의 날짜 범위, 음력 표시, D-Day, 장소를 함께 씁니다.
    /// 화면 구성을 바꾸는 동작(편집 열기·닫기, 종일 전환, 삭제 확인)은 DeferredActions 로 미뤄 다음 Layout 에 적용합니다.
    /// 한 이벤트 안에서 컨트롤 수가 바뀌면 IMGUI 가 레이아웃 오류를 내기 때문입니다.
    /// </remarks>
    public sealed class ScheduleTab
    {
        #region Static

        //== 알람 선택지(분). -1 은 없음, 1440 은 하루 전, 10080 은 1주일 전
        private static readonly int[] AlarmMinutes = { -1, 0, 5, 10, 30, 60, 1440, 10080 };

        private const int MinutesPerDay = 24 * 60;
        private const int MinutesPerWeek = 7 * MinutesPerDay;

        private static readonly ScheduleRepeat[] Repeats =
        {
            ScheduleRepeat.None, ScheduleRepeat.Daily, ScheduleRepeat.Weekdays, ScheduleRepeat.Weekly, ScheduleRepeat.Monthly, ScheduleRepeat.Yearly
        };

        private static readonly string[] RepeatKeys =
        {
            "schedule.repeat.none", "schedule.repeat.daily", "schedule.repeat.weekdays", "schedule.repeat.weekly", "schedule.repeat.monthly", "schedule.repeat.yearly"
        };

        #endregion

        #region Fields

        private readonly IScheduleRepository _repository;
        private readonly IClock _clock;
        private readonly DeferredActions _deferred = new DeferredActions();

        private DateTime _day;
        private readonly List<ScheduleOccurrence> _occurrences = new List<ScheduleOccurrence>();

        //== 그날이 기한인 안 끝낸 할 일. 할 일 저장소가 없으면 늘 비어 있다
        private readonly ITodoRepository _todos;
        private readonly List<TodoEntry> _dueTodos = new List<TodoEntry>();
        private bool _isDirty = true;
        private Vector2 _listScroll;
        private float _contentWidth;
        private long _confirmDeleteId;

        //== 월간 달력으로 보는 중인지(기본). 달력에서 날을 누르면 그날 목록으로 간다
        private bool _isMonthView = true;
        private readonly ScheduleMonthView _monthView;

        //== 편집 칸. 편집 중이 아니면 _isEditing 이 false
        private bool _isEditing;
        private ScheduleEntry _editing;
        private string _title = string.Empty;
        private string _date = string.Empty;
        private string _endDate = string.Empty;
        private string _start = string.Empty;
        private string _end = string.Empty;
        private bool _isAllDay;
        private int _alarmIndex;
        private string _alarmSound = AlarmSounds.Default;

        //== 알람 소리 목록·미리 듣기. 없으면 소리 줄을 숨긴다
        private readonly IAlarmSounds _alarmSounds;
        private int _repeatIndex;
        private string _repeatUntil = string.Empty;
        private string _memo = string.Empty;
        private bool _isLunar;
        private string _color = string.Empty;
        private bool _isDDay;
        private bool _isShared;
        private string _location = string.Empty;
        private string _link = string.Empty;

        //== 반복·장소·링크 줄을 보일지(값이 있거나 '+' 칩으로 열었을 때). D-Day 는 _isDDay 가 곧 줄
        private bool _showRepeat;
        private bool _showLocation;
        private bool _showLink;
        private bool _isColorOpen;
        private readonly List<string> _chipKeys = new List<string>();
        private string _errorKey;

        //== 그날 할 일을 끝냈다고 저장하지 못한 날. 그 날을 보는 동안만 오류 글을 보인다
        private DateTime? _dueTodoErrorDay;

        //== 편집 칸은 길어서 스크롤하고, 저장·취소는 아래에 고정한다
        private Vector2 _editorScroll;
        private readonly DatePickerPanel _datePicker = new DatePickerPanel();
        private readonly DatePickerPanel _endDatePicker = new DatePickerPanel();
        private readonly DatePickerPanel _untilPicker = new DatePickerPanel();
        private readonly TimePickerPanel _startPicker = new TimePickerPanel();
        private readonly TimePickerPanel _endPicker = new TimePickerPanel();
        private readonly ChoicePickerPanel _alarmPicker = new ChoicePickerPanel();
        private readonly ChoicePickerPanel _repeatPicker = new ChoicePickerPanel();

        //== 임시 저장. _editStart 는 편집을 연 때의 내용(떠날 때 바뀌었는지 견줌), _draft 는 떠날 때 저장한 쓰던 내용
        private Draft _editStart;
        private Draft _draft;

        //== 편집 칸 스크롤의 보이는 높이(메모 칸을 아래까지 늘릴 때)
        private float _editorViewHeight;

        //== 편집 양식 글 모양(줄 높이는 UiControls.FieldHeight). 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _formSource;
        private GUIStyle _formLabel;
        private GUIStyle _formHint;
        private GUIStyle _formButton;
        private GUIStyle _formHeader;
        private GUIStyle _formPrimary;
        private GUIStyle _formValue;

        //== 제목 칸(크게)과 비었을 때 흐린 안내 글. 원본이 바뀌면(배율) 다시 만든다
        private const string TitleControl = "ScheduleTitle";

        //== 제목 칸 Enter = 저장(앱 공통 규칙)
        private readonly UiEnterKey _titleEnter = new UiEnterKey();
        private GUIStyle _titleField;
        private GUIStyle _titleHint;

        //== 색 고르기 단추(글 앞에 동그라미 자리). 동그라미 크기가 바뀌면 다시 만든다
        private GUIStyle _colorButton;
        private float _colorButtonDot;

        //== 하루 목록 줄(색 점·흐린 글을 리치 텍스트로). 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _richRowSource;
        private GUIStyle _richRow;

        //== 가운데 맞춘 굵은 글(알람 소리 이름)과 임시 저장 안내 글. 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _centeredSource;
        private GUIStyle _centeredStrong;
        private GUIStyle _draftLabel;

        //== 지우기 단추 모양. 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _dangerSource;
        private GUIStyle _dangerButton;
        private GUIStyle _dangerSecondary;

        //== 입력 칸처럼 보이는 단추(왼쪽 정렬). 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _pickerSource;
        private GUIStyle _pickerButton;

        //== 머리줄 제목. 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _headerSource;
        private GUIStyle _headerTitle;

        //== 알람 선택지 글. 언어가 바뀌면 다시 만든다
        private string[] _alarmLabels = new string[AlarmMinutes.Length];
        private int _alarmLabelsVersion = -1;

        //== 지금 드롭다운의 알람 선택지(분). 가져온 일정처럼 목록에 없는 값(예: 15분 전)이면 그 값을 끼워 넣어 그대로 지킨다
        private readonly List<int> _alarmChoices = new List<int>(AlarmMinutes);
        private readonly string[] _repeatLabels = new string[Repeats.Length];
        private int _repeatLabelsVersion = -1;

        #endregion

        #region Events

        /// <summary>하루 목록의 할 일을 눌렀다(Id). 할 일 탭에서 열도록 DashboardView 가 받습니다.</summary>
        public event Action<long> TodoOpened;

        /// <summary>편집 중인 일정의 [보내기]. 저장된 일정을 남에게 보낼 .ics 로 만들도록 App 이 받습니다.</summary>
        public event Action<ScheduleEntry> SendRequested;

        #endregion

        #region Initialization

        /// <param name="alarmSounds">알람 소리 고르기·미리 듣기. null 이면 소리 줄을 숨깁니다.</param>
        /// <param name="todos">기한 있는 할 일을 달력·하루 목록에 함께 보입니다. null 이면 일정만.</param>
        public ScheduleTab(IScheduleRepository repository, IClock clock, IAlarmSounds alarmSounds = null, ITodoRepository todos = null)
        {
            _alarmSounds = alarmSounds;
            _todos = todos;
            if (_todos != null)
            {
                _todos.Changed += MarkDirty;
            }

            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _day = _clock.Now.Date;
            _monthView = new ScheduleMonthView(repository, todos);
            _repository.Changed += MarkDirty;
        }

        #endregion

        #region Public API

        public void Dispose()
        {
            _repository.Changed -= MarkDirty;
            if (_todos != null)
            {
                _todos.Changed -= MarkDirty;
            }
        }

        /// <summary>제목과 날을 채운 새 일정 입력을 엽니다(할 일을 일정으로). 저장 전까지는 아무것도 만들지 않습니다.</summary>
        /// <param name="time">할 일 기한에 시각이 있으면 그 시각부터 한 시간. null 이면 하루 종일.</param>
        public void BeginNewFrom(string title, DateTime day, TimeSpan? time = null)
        {
            _deferred.Add(() =>
            {
                _day = day.Date;
                _isDirty = true;
                BeginEdit(null);
                _title = title ?? string.Empty;
                _isAllDay = time.HasValue == false;
                if (time.HasValue)
                {
                    DateTime start = day.Date.Add(time.Value);
                    _start = DateTimeInput.FormatTime(start);
                    _end = DateTimeInput.FormatTime(start.AddHours(1));
                    _endDate = DateTimeInput.FormatDate(start.AddHours(1));
                }

                _editStart = Snapshot();
            });
        }

        /// <param name="contentWidth">탭 안쪽 너비. 목록 줄을 이 너비에 맞춰 스크롤바에 가리지 않게 합니다.</param>
        public void Draw(UiStyles styles, float contentWidth)
        {
            _contentWidth = contentWidth;
            _deferred.RunOnLayout();

            //== 목록 개수가 Layout 과 그리기 사이에 바뀌면 IMGUI 가 오류를 내므로 Layout 때만 다시 읽는다
            if (_isDirty && Event.current.type == EventType.Layout)
            {
                ScheduleRecurrence.Collect(_repository.GetAll(), _day, _day.AddDays(1), _occurrences);
                TodoCalendar.CollectDue(_todos?.GetAll(), _day, _dueTodos);
                _isDirty = false;
            }

            if (_isEditing)
            {
                DrawEditor(styles);
                return;
            }

            DrawDayHeader(styles);
            GUILayout.Space(6f);
            DrawDraftBanner(styles);

            if (_isMonthView)
            {
                _monthView.Draw(styles, _day, _day, _clock.Now.Date, PickDay, PickEntry, PickTodo);
            }
            else
            {
                DrawList(styles);
            }

            GUILayout.Space(6f);
            if (UiControls.LayoutButton(Texts.Get("schedule.new_button"), styles.Button, GUILayout.Height(styles.Px(36f))))
            {
                _deferred.Add(() => BeginEdit(null));
            }
        }

        /// <summary>일정 하나를 그 날 목록에서 고치기로 엽니다(찾기 결과). 없는 일정이면 그 날 목록만 엽니다.</summary>
        /// <param name="day">보일 날(반복이면 그 발생의 날).</param>
        public void ShowEntry(long id, DateTime day)
        {
            _deferred.Add(() =>
            {
                _day = day.Date;
                _isDirty = true;
                _isMonthView = false;
                _confirmDeleteId = 0;
                if (_repository.TryGet(id, out ScheduleEntry entry))
                {
                    BeginEdit(entry);
                }
                else
                {
                    _isEditing = false;
                }
            });
        }

        /// <summary>
        /// 일정 페이지를 떠날 때(다른 탭, 일정 탭 다시 누름, 창 닫기) 부릅니다. 쓰던 일정이 있으면 바뀐 내용을 임시 저장하고 보던 화면(달력·하루)으로 돌아갑니다.
        /// 임시 저장한 일정은 목록 위 안내 줄의 [이어 쓰기] 로 그대로 다시 엽니다. 앱을 끄면 사라집니다(디스크에 남기지 않음).
        /// </summary>
        public void LeaveEditor()
        {
            _deferred.Add(() =>
            {
                if (_isEditing == false)
                {
                    return;
                }

                Draft current = Snapshot();
                if (current.IsSameAs(_editStart) == false)
                {
                    _draft = current;
                }

                CloseEditor();
            });
        }

        /// <summary>그날의 새 일정 입력을 바로 엽니다(하루 탭의 '+ 일정 추가').</summary>
        public void BeginNewOn(DateTime day)
        {
            _deferred.Add(() =>
            {
                _day = day.Date;
                _isDirty = true;
                BeginEdit(null);
            });
        }

        /// <summary>새 일정 입력을 바로 엽니다(메뉴의 '일정 추가').</summary>
        public void BeginNew()
        {
            _deferred.Add(() =>
            {
                _day = _clock.Now.Date;
                _isDirty = true;
                BeginEdit(null);
            });
        }

        #endregion

        #region Private Helpers - Draw

        //== 달력: [◀] 2026년 12월 [▶] [오늘]  /  하루: [◀] 12월 24일 (목) [▶] [오늘] [달력]
        //== '오늘' 단추는 이미 오늘(이번 달)이면 빼고, 그 자리만큼 제목 칸을 넓힌다(빈 칸을 남기지 않음)
        private void DrawDayHeader(UiStyles styles)
        {
            float height = styles.Px(32f);
            float arrow = styles.Px(40f);
            float gap = styles.Px(4f);
            DateTime today = _clock.Now.Date;
            bool isToday = _isMonthView ? _day.Year == today.Year && _day.Month == today.Month : _day == today;
            float todayWidth = isToday ? 0f : ButtonWidth(styles, Texts.Get("common.today"));
            float backWidth = _isMonthView ? 0f : ButtonWidth(styles, Texts.Get("schedule.view.month"));
            Rect line = GUILayoutUtility.GetRect(0f, height, GUILayout.ExpandWidth(true));

            float x = line.x;
            if (UiControls.Button(new Rect(x, line.y, arrow, height), "◀", styles.SecondaryButton))
            {
                MoveDay(-1);
            }

            float right = line.xMax;
            Rect backRect = new Rect(right - backWidth, line.y, backWidth, height);
            right = backWidth > 0f ? backRect.x - gap : right;
            Rect todayRect = new Rect(right - todayWidth, line.y, todayWidth, height);
            right = todayWidth > 0f ? todayRect.x - gap : right;
            Rect nextRect = new Rect(right - arrow, line.y, arrow, height);
            Rect titleRect = new Rect(x + arrow, line.y, nextRect.x - x - arrow, height);

            string title = _isMonthView ? Texts.FormatDate(_day, "format.month_title") : Texts.FormatDate(_day, "format.day_title");
            GUI.Label(titleRect, title, HeaderTitle(styles));

            if (UiControls.Button(nextRect, "▶", styles.SecondaryButton))
            {
                MoveDay(1);
            }

            if (isToday == false && UiControls.Button(todayRect, Texts.Get("common.today"), styles.SecondaryButton))
            {
                _deferred.Add(() =>
                {
                    _day = _clock.Now.Date;
                    _isDirty = true;
                    _confirmDeleteId = 0;
                });
            }

            if (_isMonthView == false && UiControls.Button(backRect, Texts.Get("schedule.view.month"), styles.SecondaryButton))
            {
                _deferred.Add(() =>
                {
                    _isMonthView = true;
                    _confirmDeleteId = 0;
                    _isDirty = true;
                });
            }
        }

        private static float ButtonWidth(UiStyles styles, string text)
        {
            return Mathf.Max(styles.Px(52f), styles.SecondaryButton.CalcSize(new GUIContent(text)).x + styles.Px(12f));
        }

        private GUIStyle HeaderTitle(UiStyles styles)
        {
            EnsureHeaderStyles(styles);
            return _headerTitle;
        }

        private void EnsureHeaderStyles(UiStyles styles)
        {
            if (_headerSource == styles.Title)
            {
                return;
            }

            _headerSource = styles.Title;
            _headerTitle = new GUIStyle(styles.Title) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip };
        }

        private void DrawList(UiStyles styles)
        {
            _listScroll = UiControls.BeginVerticalScroll(_listScroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(UiControls.ListWidth(_contentWidth, styles)));
            if (_occurrences.Count == 0 && _dueTodos.Count == 0)
            {
                //== 빈 날에는 다음 할 일(이 날 일정 넣기)을 바로 둔다
                GUILayout.Label(Texts.Get("schedule.empty_day"), styles.MutedLabel);
                if (UiControls.LayoutButton(Texts.Get("schedule.empty_day.add"), styles.SecondaryButton, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(UiControls.FieldHeight))))
                {
                    _deferred.Add(() =>
                    {
                        _isDirty = true;
                        BeginEdit(null);
                    });
                }
            }

            float rowHeight = styles.Px(34f);
            for (int i = 0; i < _occurrences.Count; i++)
            {
                ScheduleOccurrence occurrence = _occurrences[i];
                ScheduleEntry entry = occurrence.Entry;
                GUILayout.BeginHorizontal();
                if (UiControls.LayoutButton(FormatRow(occurrence, _clock.Now), RichRow(styles), GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(rowHeight)))
                {
                    _deferred.Add(() => BeginEdit(entry));
                }

                if (entry.IsRepeating)
                {
                    UiTooltip.Register(GUILayoutUtility.GetLastRect(), Texts.Get("tooltip.repeat"));
                }

                if (_confirmDeleteId == entry.Id)
                {
                    string deleteLabel = Texts.Get(entry.IsRepeating ? "schedule.delete_series" : "common.delete");
                    if (UiControls.LayoutButton(deleteLabel, styles.Button, GUILayout.Height(rowHeight)))
                    {
                        _deferred.Add(() =>
                        {
                            RemoveEntry(entry.Id);
                            _confirmDeleteId = 0;
                        });
                    }

                    if (UiControls.LayoutButton(Texts.Get("common.cancel"), styles.SecondaryButton, GUILayout.Height(rowHeight)))
                    {
                        _deferred.Add(() => _confirmDeleteId = 0);
                    }
                }
                else if (UiControls.LayoutButton("×", styles.SecondaryButton, GUILayout.Width(rowHeight), GUILayout.Height(rowHeight)))
                {
                    _deferred.Add(() => _confirmDeleteId = entry.Id);
                }

                GUILayout.EndHorizontal();
            }

            DrawDueTodos(styles, rowHeight);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
        }

        //== 그날이 기한인 할 일. 네모로 끝내고, 글을 누르면 할 일 탭에서 연다
        private void DrawDueTodos(UiStyles styles, float rowHeight)
        {
            if (_dueTodos.Count == 0)
            {
                return;
            }

            GUILayout.Space(styles.Px(6f));
            GUILayout.Label(Texts.Format("schedule.due_todos", _dueTodos.Count), styles.SectionHeader);
            if (_dueTodoErrorDay == _day.Date)
            {
                GUILayout.Label(Texts.Get("todo.error.save"), styles.ErrorLabel);
            }

            for (int i = 0; i < _dueTodos.Count; i++)
            {
                TodoEntry todo = _dueTodos[i];
                GUILayout.BeginHorizontal();
                if (UiControls.LayoutCheckbox(false, rowHeight, styles.Row))
                {
                    _deferred.Add(() =>
                    {
                        TodoEntry copy = todo.Clone();
                        copy.IsDone = true;
                        if (_todos.Upsert(copy) <= 0)
                        {
                            _dueTodoErrorDay = _day.Date;
                            UiControls.Play(UiSound.Error);
                            return;
                        }

                        _dueTodoErrorDay = null;
                        UiControls.Play(UiSound.Done);
                    });
                }

                if (UiControls.LayoutButton(todo.OneLineText, styles.Row, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(rowHeight)))
                {
                    long id = todo.Id;
                    _deferred.Add(() => TodoOpened?.Invoke(id));
                }

                GUILayout.EndHorizontal();
            }
        }

        //== 편집 칸은 [이름 열 | 입력 열] 양식이다(제목만 이름 없이 넓게). 모든 줄을 같은 높이(UiControls.FieldHeight)·같은 바깥 여백으로 그려 이름 글과 칸 글이 한 줄에 서고,
        //== 칸 아래 안내 글은 입력 열의 글 시작점에 맞춘다. 묶음(날짜·꾸밈·더하기) 사이에는 옅은 선을 긋는다.
        //== 반복·D-Day·장소·링크는 쓸 때만 줄이 생긴다. 안 쓰는 것은 아래 '+ 반복 / + D-Day …' 칩으로 더하고, 줄 끝 × 로 뺀다
        private void DrawEditor(UiStyles styles)
        {
            EnsureFormStyles(styles);
            float h = styles.Px(UiControls.FieldHeight);
            float formWidth = UiControls.ListWidth(_contentWidth, styles);
            float labelWidth = LabelWidth(styles);
            DateTime today = _clock.Now.Date;

            //== [새 일정 / 일정 수정] ··· [×] — × 는 저장하지 않고 닫기(취소)
            GUILayout.BeginHorizontal(GUILayout.Width(formWidth));
            GUILayout.Label(Texts.Get(_editing == null ? "schedule.edit.new" : "schedule.edit.existing"), _formHeader, GUILayout.Height(h));
            GUILayout.FlexibleSpace();
            if (UiControls.LayoutButton("×", _formButton, GUILayout.Width(h), GUILayout.Height(h)))
            {
                _deferred.Add(CloseEditor);
            }

            GUILayout.EndHorizontal();

            //== 내용이 짧으면 메모 칸이 저장 단추 바로 위까지 늘어나도록 안쪽 높이를 보이는 높이 이상으로 둔다
            _editorScroll = UiControls.BeginVerticalScroll(_editorScroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(formWidth), GUILayout.MinHeight(Mathf.Max(0f, _editorViewHeight - styles.Px(4f))));

            //== 제목: 이름 없이 넓고 큰 글. 비어 있으면 칸 안에 '제목' 을 흐리게
            float titleHeight = styles.Px(38f);
            if (_titleEnter.TryConsume(TitleControl))
            {
                _deferred.Add(Save);
            }

            GUI.SetNextControlName(TitleControl);
            _title = GUILayout.TextField(_title ?? string.Empty, TitleField(styles), GUILayout.ExpandWidth(true), GUILayout.Height(titleHeight));
            if (string.IsNullOrEmpty(_title) && Event.current.type == EventType.Repaint && GUI.GetNameOfFocusedControl() != TitleControl)
            {
                Rect titleRect = GUILayoutUtility.GetLastRect();
                GUI.Label(new Rect(titleRect.x + _titleField.padding.left, titleRect.y, titleRect.width - _titleField.padding.horizontal, titleRect.height), Texts.Get("schedule.field.title"), _titleHint);
            }

            DrawSeparator(styles);

            //== 종일: 스위치를 입력 열 시작에
            bool isAllDay = SwitchRow(styles, Texts.Get("schedule.field.all_day"), _isAllDay, labelWidth, h);
            if (isAllDay != _isAllDay)
            {
                _deferred.Add(() =>
                {
                    _isAllDay = isAllDay;
                    _startPicker.Close();
                    _endPicker.Close();
                });
            }

            //== 시작·끝: [날짜] [시각]. 날짜는 달력, 시각은 시·분 칸으로 고른다(입력하지 않음). 끝은 다른 날이어도 된다
            bool hasStartDate = DateTimeInput.TryParseDate(_date, _clock.Now, out DateTime startDate);
            bool hasEndDate = DateTimeInput.TryParseDate(_endDate, _clock.Now, out DateTime endDate);
            DrawDateTimeRow(styles, Texts.Get("schedule.field.start"), labelWidth, h, _date, hasStartDate, hasStartDate ? startDate : _day, _start, _datePicker, _startPicker, 9);
            if (_datePicker.Draw(styles, today) == DatePickerPanel.Result.Picked)
            {
                SetStartDate(_datePicker.SelectedDate);
            }

            if (_isAllDay == false && _startPicker.Draw(styles))
            {
                SetStart(_startPicker.Selected);
            }

            if (_isLunar && hasStartDate)
            {
                FieldHint(FormatLunar(startDate), labelWidth);
            }

            DrawDateTimeRow(styles, Texts.Get("schedule.field.end"), labelWidth, h, _endDate, hasEndDate, hasEndDate ? endDate : hasStartDate ? startDate : _day, _end, _endDatePicker, _endPicker, 10);
            if (_endDatePicker.Draw(styles, today) == DatePickerPanel.Result.Picked)
            {
                _endDate = DateTimeInput.FormatDate(_endDatePicker.SelectedDate);
            }

            if (_isAllDay == false && _endPicker.Draw(styles))
            {
                _end = TimeGrid.Format(_endPicker.Selected.Hours, _endPicker.Selected.Minutes);
            }

            //== 음력: 켜면 시작 날의 음력 날짜를 보이고, 매월·매년 반복이 음력을 따른다
            bool isLunar = SwitchRow(styles, Texts.Get("schedule.field.lunar"), _isLunar, labelWidth, h);
            if (isLunar != _isLunar)
            {
                _deferred.Add(() => _isLunar = isLunar);
            }

            //== 공유: 켜면 공유 캘린더에 올라간다(메모·알람은 빠짐)
            bool isShared = SwitchRow(styles, Texts.Get("schedule.field.shared"), _isShared, labelWidth, h);
            if (isShared != _isShared)
            {
                _deferred.Add(() => _isShared = isShared);
            }

            if (_isShared)
            {
                FieldHint(Texts.Get("schedule.shared_hint"), labelWidth);
            }

            DrawSeparator(styles);

            //== 색: [● 색 이름 ▾] 를 누르면 아래에 색 동그라미를 펼친다
            GUILayout.BeginHorizontal();
            FieldLabel(Texts.Get("schedule.field.color"), labelWidth, h);
            ScheduleColors.Swatch swatch = ScheduleColors.Get(_color);
            float dot = Mathf.Round(h * 0.45f);
            if (UiControls.LayoutDropdownButton(ColorName(swatch), ColorButton(styles, dot), styles, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(h)))
            {
                //== 펼침이 바뀌면 줄 수가 바뀌므로 다음 Layout 에 적용한다
                bool isOpen = _isColorOpen;
                CloseOtherPickers(null);
                _deferred.Add(() => _isColorOpen = isOpen == false);
            }

            //== 글 앞에 비워 둔 자리에 색 동그라미
            if (Event.current.type == EventType.Repaint)
            {
                Rect colorRect = GUILayoutUtility.GetLastRect();
                UiControls.DrawRounded(new Rect(colorRect.x + PickerButton(styles).padding.left, Mathf.Round(colorRect.y + (colorRect.height - dot) * 0.5f), dot, dot), ToColor(swatch), dot * 0.5f);
            }

            GUILayout.EndHorizontal();
            if (_isColorOpen)
            {
                DrawColorPalette(styles, labelWidth, formWidth);
            }

            //== 알람: 드롭다운(칸 아래에 목록을 펼침)
            GUILayout.BeginHorizontal();
            FieldLabel(Texts.Get("schedule.field.alarm"), labelWidth, h);
            if (_alarmPicker.DrawField(styles, PickerButton(styles), GetAlarmLabels(), _alarmIndex, GUILayout.ExpandWidth(true), GUILayout.Height(h)))
            {
                CloseOtherPickers(_alarmPicker);
            }

            GUILayout.EndHorizontal();
            if (_alarmPicker.Draw(styles, GetAlarmLabels()))
            {
                int alarmIndex = _alarmPicker.Selected;
                _deferred.Add(() => _alarmIndex = alarmIndex);
            }

            bool hasAlarm = GetSelectedAlarmMinutes() >= 0;
            if (hasAlarm)
            {
                //== 언제 울리는지와 남은 시간(예: 12월 22일 (화) 08:50에 울려요 · 20분 뒤). 입력 열 글 시작에 맞춘다
                FieldHint(FormatAlarmMoment(), labelWidth);
            }

            //== 알람이 있을 때만: [◀] 소리 이름(가운데) [▶] [듣기]
            if (_alarmSounds != null && hasAlarm)
            {
                DrawAlarmSoundRow(styles, labelWidth, h);
            }

            //== 쓰는 것만 줄로: 반복, D-Day, 장소, 링크
            if (_showRepeat || _isDDay || _showLocation || _showLink)
            {
                DrawSeparator(styles);
            }

            if (_showRepeat)
            {
                DrawRepeatRows(styles, labelWidth, h, today, hasStartDate ? startDate : _day);
            }

            if (_isDDay)
            {
                GUILayout.BeginHorizontal();
                FieldLabel(Texts.Get("schedule.field.dday"), labelWidth, h);
                string dday = hasStartDate ? FormatDDay(startDate, today) : string.Empty;
                GUILayout.Label(Texts.Format("schedule.dday_hint", dday), _formValue, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(h));
                if (RemoveButton(h))
                {
                    _deferred.Add(() => _isDDay = false);
                }

                GUILayout.EndHorizontal();
            }

            if (_showLocation)
            {
                GUILayout.BeginHorizontal();
                FieldLabel(Texts.Get("schedule.field.location"), labelWidth, h);
                _location = GUILayout.TextField(_location ?? string.Empty, styles.TextField, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(h));
                if (RemoveButton(h))
                {
                    _deferred.Add(() =>
                    {
                        _location = string.Empty;
                        _showLocation = false;
                    });
                }

                GUILayout.EndHorizontal();
            }

            if (_showLink)
            {
                GUILayout.BeginHorizontal();
                FieldLabel(Texts.Get("schedule.field.link"), labelWidth, h);
                _link = GUILayout.TextField(_link ?? string.Empty, styles.TextField, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(h));

                //== 열기 단추는 자리를 늘 잡아 주소를 고치는 동안 칸 너비가 바뀌지 않게 한다
                string url = ToOpenableUrl(_link);
                bool wasEnabled = GUI.enabled;
                GUI.enabled = wasEnabled && url != null;
                if (UiControls.LayoutButton(Texts.Get("schedule.link.open"), _formButton, GUILayout.ExpandWidth(false), GUILayout.Height(h)) && url != null)
                {
                    Application.OpenURL(url);
                }

                GUI.enabled = wasEnabled;
                if (RemoveButton(h))
                {
                    _deferred.Add(() =>
                    {
                        _link = string.Empty;
                        _showLink = false;
                    });
                }

                GUILayout.EndHorizontal();
            }

            //== [+] 반복 · D-Day · 장소 · 링크 중 안 쓰는 것
            DrawAddChips(styles, formWidth, h);

            //== 메모: 이름은 칸 첫 줄 높이에, 칸은 입력 열에서 아래까지
            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            FieldLabel(Texts.Get("schedule.field.memo"), labelWidth, h);
            _memo = GUILayout.TextArea(_memo ?? string.Empty, styles.TextArea, GUILayout.ExpandWidth(true), GUILayout.MinHeight(styles.Px(100f)), GUILayout.ExpandHeight(true));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint)
            {
                _editorViewHeight = GUILayoutUtility.GetLastRect().height;
            }

            DrawEditorFooter(styles, formWidth);
        }

        //== 오류와 저장·삭제는 스크롤 밖, 창 아래에 늘 보이게(입력 칸과 같은 너비)
        private void DrawEditorFooter(UiStyles styles, float formWidth)
        {
            if (_errorKey != null)
            {
                GUILayout.Label(Texts.Get(_errorKey), styles.ErrorLabel, GUILayout.Width(formWidth));
            }

            GUILayout.Space(styles.Px(6f));
            float buttonHeight = styles.Px(36f);
            ScheduleEntry editing = _editing;
            bool isConfirmingDelete = editing != null && _confirmDeleteId == editing.Id;
            if (isConfirmingDelete)
            {
                //== 지우기 확인: [지우기] [그만두기]. 반복 일정이면 반복 전체가 지워진다고 알린다
                GUILayout.Label(Texts.Get(editing.IsRepeating ? "schedule.delete_confirm_series" : "schedule.delete_confirm"), styles.ErrorLabel, GUILayout.Width(formWidth));
                GUILayout.BeginHorizontal(GUILayout.Width(formWidth));
                if (UiControls.LayoutButton(Texts.Get(editing.IsRepeating ? "schedule.delete_series" : "common.delete"), DangerButton(styles), GUILayout.Height(buttonHeight)))
                {
                    _deferred.Add(() =>
                    {
                        RemoveEntry(editing.Id);
                        if (_draft != null && _draft.EntryId == editing.Id)
                        {
                            _draft = null;
                        }

                        CloseEditor();
                    });
                }

                if (UiControls.LayoutButton(Texts.Get("common.cancel"), _formButton, GUILayout.Height(buttonHeight)))
                {
                    _deferred.Add(() => _confirmDeleteId = 0);
                }

                GUILayout.EndHorizontal();
                return;
            }

            //== [저장] (+ 있던 일정이면 [보내기] [삭제]). 취소는 위의 ×
            GUILayout.BeginHorizontal(GUILayout.Width(formWidth));
            if (UiControls.LayoutButton(Texts.Get("common.save"), _formPrimary, GUILayout.Height(buttonHeight)))
            {
                _deferred.Add(Save);
            }

            if (editing != null && SendRequested != null && UiControls.LayoutButton(Texts.Get("schedule.send"), _formButton, GUILayout.Width(styles.Px(72f)), GUILayout.Height(buttonHeight)))
            {
                _deferred.Add(() =>
                {
                    if (_repository.TryGet(editing.Id, out ScheduleEntry saved))
                    {
                        SendRequested?.Invoke(saved);
                    }
                });
            }

            if (editing != null && SendRequested != null)
            {
                UiTooltip.Register(GUILayoutUtility.GetLastRect(), Texts.Get("tooltip.schedule_send"));
            }

            if (editing != null && UiControls.LayoutButton(Texts.Get("common.delete"), DangerSecondaryButton(styles), GUILayout.Width(styles.Px(72f)), GUILayout.Height(buttonHeight)))
            {
                _deferred.Add(() => _confirmDeleteId = editing.Id);
            }

            GUILayout.EndHorizontal();
        }

        //== [이름] [날짜 ▾] [시각 ▾]. 종일이면 시각 칸을 빼고 날짜 칸이 넓어진다
        private void DrawDateTimeRow(UiStyles styles, string label, float labelWidth, float h, string dateText, bool hasDate, DateTime date, string time, DatePickerPanel datePicker, TimePickerPanel timePicker, int fallbackHour)
        {
            GUILayout.BeginHorizontal();
            FieldLabel(label, labelWidth, h);
            string shown = hasDate ? Texts.FormatDate(date, "format.picker_date") : dateText;
            if (UiControls.LayoutDropdownButton(shown, PickerButton(styles), styles, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(h)))
            {
                CloseOtherPickers(datePicker);
                datePicker.Toggle(date, null, false, false);
            }

            if (_isAllDay == false)
            {
                if (UiControls.LayoutDropdownButton(time, PickerButton(styles), styles, GUILayout.Width(styles.Px(84f)), GUILayout.Height(h)))
                {
                    CloseOtherPickers(timePicker);
                    timePicker.Toggle(ParseTimeOr(time, fallbackHour));
                }
            }

            GUILayout.EndHorizontal();
        }

        //== [이름] [스위치] ··· . 바뀐 값을 돌려준다(적용은 부른 쪽이 다음 Layout 에)
        private bool SwitchRow(UiStyles styles, string label, bool value, float labelWidth, float h)
        {
            GUILayout.BeginHorizontal();
            FieldLabel(label, labelWidth, h);
            float switchWidth = styles.Px(64f);
            Rect switchCell = GUILayoutUtility.GetRect(GUIContent.none, _formLabel, GUILayout.Width(switchWidth), GUILayout.Height(h));
            float switchHeight = styles.Px(UiControls.SwitchHeight);
            Rect switchRect = new Rect(switchCell.x, Mathf.Round(switchCell.y + (switchCell.height - switchHeight) * 0.5f), switchWidth, switchHeight);
            bool result = UiControls.Switch(switchRect, value, styles);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            return result;
        }

        //== [◀] 소리 이름(가운데) [▶] [듣기]
        private void DrawAlarmSoundRow(UiStyles styles, float labelWidth, float h)
        {
            GUILayout.BeginHorizontal();
            FieldLabel(Texts.Get("schedule.field.alarm_sound"), labelWidth, h);
            if (UiControls.LayoutButton("◀", _formButton, GUILayout.Width(h), GUILayout.Height(h)))
            {
                _deferred.Add(() => _alarmSound = AlarmSounds.Next(_alarmSounds.Ids, _alarmSound, -1));
            }

            GUILayout.Label(_alarmSounds.GetLabel(_alarmSound), CenteredStrong(styles), GUILayout.ExpandWidth(true), GUILayout.Height(h));
            if (UiControls.LayoutButton("▶", _formButton, GUILayout.Width(h), GUILayout.Height(h)))
            {
                _deferred.Add(() => _alarmSound = AlarmSounds.Next(_alarmSounds.Ids, _alarmSound, 1));
            }

            //== 듣기 단추는 자리를 늘 잡아 소리 이름이 '소리 없음' 일 때도 가운데가 움직이지 않게 한다
            bool canPreview = _alarmSound != AlarmSounds.None;
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && canPreview;
            if (UiControls.LayoutButton(Texts.Get("schedule.alarm_sound.preview"), _formButton, GUILayout.ExpandWidth(false), GUILayout.Height(h)) && canPreview)
            {
                string sound = _alarmSound;
                _alarmSounds.Preview(sound);
            }

            GUI.enabled = wasEnabled;
            GUILayout.EndHorizontal();
        }

        //== 반복: [드롭다운] [×], 반복이면 [반복 끝] 줄과 안내
        private void DrawRepeatRows(UiStyles styles, float labelWidth, float h, DateTime today, DateTime startDate)
        {
            GUILayout.BeginHorizontal();
            FieldLabel(Texts.Get("schedule.field.repeat"), labelWidth, h);
            if (_repeatPicker.DrawField(styles, PickerButton(styles), GetRepeatLabels(), _repeatIndex, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(h)))
            {
                CloseOtherPickers(_repeatPicker);
            }

            if (RemoveButton(h))
            {
                _deferred.Add(() =>
                {
                    _repeatIndex = 0;
                    _repeatUntil = string.Empty;
                    _showRepeat = false;
                    _repeatPicker.Close();
                    _untilPicker.Close();
                });
            }

            GUILayout.EndHorizontal();
            if (_repeatPicker.Draw(styles, GetRepeatLabels()))
            {
                int repeatIndex = _repeatPicker.Selected;
                _deferred.Add(() => _repeatIndex = repeatIndex);
            }

            if (_repeatIndex <= 0)
            {
                return;
            }

            ScheduleRepeat repeat = Repeats[Mathf.Clamp(_repeatIndex, 0, Repeats.Length - 1)];
            if (_isLunar && (repeat == ScheduleRepeat.Monthly || repeat == ScheduleRepeat.Yearly))
            {
                FieldHint(Texts.Get("schedule.lunar_repeat_hint"), labelWidth);
            }

            GUILayout.BeginHorizontal();
            FieldLabel(Texts.Get("schedule.field.repeat_until"), labelWidth, h);
            bool hasUntil = DateTimeInput.TryParseDate(_repeatUntil, _clock.Now, out DateTime shownUntil);
            string untilText = hasUntil ? Texts.FormatDate(shownUntil, "format.picker_date") : Texts.Get("schedule.repeat_until_hint");
            if (UiControls.LayoutDropdownButton(untilText, PickerButton(styles), styles, GUILayout.ExpandWidth(true), GUILayout.Height(h)))
            {
                CloseOtherPickers(_untilPicker);
                _untilPicker.Toggle(hasUntil ? shownUntil : startDate, null, false, true);
            }

            GUILayout.EndHorizontal();
            switch (_untilPicker.Draw(styles, today))
            {
                case DatePickerPanel.Result.Picked:
                    _repeatUntil = DateTimeInput.FormatDate(_untilPicker.SelectedDate);
                    break;
                case DatePickerPanel.Result.Cleared:
                    _repeatUntil = string.Empty;
                    break;
            }

            if (_editing != null && _editing.IsRepeating)
            {
                FieldHint(Texts.Get("schedule.repeat_edit_hint"), labelWidth);
            }
        }

        //== 줄 끝의 작은 × (그 항목 빼기)
        private bool RemoveButton(float h)
        {
            return UiControls.LayoutButton("×", _formButton, GUILayout.Width(h), GUILayout.Height(h));
        }

        //== 색 동그라미를 한 줄에 들어가는 만큼 놓고 넘치면 다음 줄로. 고른 색은 테두리 고리, 누르면 고르고 닫는다
        private void DrawColorPalette(UiStyles styles, float labelWidth, float formWidth)
        {
            float size = styles.Px(26f);
            float gap = styles.Px(8f);
            float inset = labelWidth + _formLabel.margin.left;

            //== Layout 과 Repaint 가 같은 줄 수를 쓰도록 편집 칸 너비로 센다
            float available = Mathf.Max(size, formWidth - inset - styles.Px(4f));
            int perRow = Mathf.Max(1, Mathf.FloorToInt((available + gap) / (size + gap)));
            int rows = (ScheduleColors.All.Length + perRow - 1) / perRow;
            Rect panel = GUILayoutUtility.GetRect(0f, rows * (size + gap) + gap * 0.5f, GUILayout.ExpandWidth(true));
            int selected = Mathf.Max(0, ScheduleColors.IndexOf(_color));
            for (int i = 0; i < ScheduleColors.All.Length; i++)
            {
                ScheduleColors.Swatch swatch = ScheduleColors.All[i];
                Rect cell = new Rect(panel.x + inset + (i % perRow) * (size + gap), panel.y + (i / perRow) * (size + gap) + gap * 0.25f, size, size);
                if (Event.current.type == EventType.Repaint)
                {
                    if (i == selected)
                    {
                        float ring = styles.Px(3f);
                        UiControls.DrawRounded(new Rect(cell.x - ring, cell.y - ring, size + ring * 2f, size + ring * 2f), UiTheme.Ink, (size + ring * 2f) * 0.5f);
                        UiControls.DrawRounded(new Rect(cell.x - ring * 0.5f, cell.y - ring * 0.5f, size + ring, size + ring), UiTheme.Surface, (size + ring) * 0.5f);
                    }

                    UiControls.DrawRounded(cell, ToColor(swatch), size * 0.5f);
                }

                if (UiControls.Button(cell, string.Empty, GUIStyle.none))
                {
                    string id = swatch.Id;
                    _deferred.Add(() =>
                    {
                        _color = id;
                        _isColorOpen = false;
                    });
                }
            }
        }

        //== [+] 칩: 반복 · D-Day · 장소 · 링크 중 아직 줄이 없는 것. 한 줄에 다 안 들어가면 다음 줄로
        private void DrawAddChips(UiStyles styles, float formWidth, float h)
        {
            _chipKeys.Clear();
            if (_showRepeat == false)
            {
                _chipKeys.Add("schedule.field.repeat");
            }

            if (_isDDay == false)
            {
                _chipKeys.Add("schedule.field.dday");
            }

            if (_showLocation == false)
            {
                _chipKeys.Add("schedule.field.location");
            }

            if (_showLink == false)
            {
                _chipKeys.Add("schedule.field.link");
            }

            if (_chipKeys.Count == 0)
            {
                return;
            }

            DrawSeparator(styles);
            GUIStyle chip = styles.Chip;
            float gap = styles.Px(6f);
            float chipHeight = styles.Px(28f);
            float width = formWidth - styles.Px(4f);

            //== 줄 수를 먼저 세어 높이를 잡는다(Layout·Repaint 가 같은 값을 쓰도록 글 너비로만 정함)
            float x = 0f;
            int lines = 1;
            for (int i = 0; i < _chipKeys.Count; i++)
            {
                float w = ChipWidth(chip, _chipKeys[i]);
                if (x > 0f && x + w > width)
                {
                    lines++;
                    x = 0f;
                }

                x += w + gap;
            }

            Rect block = GUILayoutUtility.GetRect(0f, lines * (chipHeight + gap), GUILayout.ExpandWidth(true));
            x = 0f;
            float y = 0f;
            for (int i = 0; i < _chipKeys.Count; i++)
            {
                string key = _chipKeys[i];
                float w = ChipWidth(chip, key);
                if (x > 0f && x + w > width)
                {
                    x = 0f;
                    y += chipHeight + gap;
                }

                if (UiControls.Button(new Rect(block.x + x, block.y + y, w, chipHeight), "+ " + Texts.Get(key), chip))
                {
                    _deferred.Add(() => ShowOption(key));
                }

                x += w + gap;
            }
        }

        private static float ChipWidth(GUIStyle chip, string key)
        {
            return Mathf.Ceil(chip.CalcSize(new GUIContent("+ " + Texts.Get(key))).x);
        }

        //== 칩을 누르면 그 줄을 연다. 반복은 '매주' 처럼 바로 고를 수 있게 목록을 펼친다
        private void ShowOption(string key)
        {
            switch (key)
            {
                case "schedule.field.repeat":
                    _showRepeat = true;
                    CloseOtherPickers(_repeatPicker);
                    _repeatPicker.Toggle(_repeatIndex);
                    break;
                case "schedule.field.dday":
                    _isDDay = true;
                    break;
                case "schedule.field.location":
                    _showLocation = true;
                    break;
                case "schedule.field.link":
                    _showLink = true;
                    break;
            }
        }

        //== 펼친 고르기 칸은 하나만. keep 은 남길 것(null 이면 모두 닫음)
        private void CloseOtherPickers(object keep)
        {
            if (keep != _datePicker)
            {
                _datePicker.Close();
            }

            if (keep != _endDatePicker)
            {
                _endDatePicker.Close();
            }

            if (keep != _untilPicker)
            {
                _untilPicker.Close();
            }

            if (keep != _startPicker)
            {
                _startPicker.Close();
            }

            if (keep != _endPicker)
            {
                _endPicker.Close();
            }

            if (keep != _alarmPicker)
            {
                _alarmPicker.Close();
            }

            if (keep != _repeatPicker)
            {
                _repeatPicker.Close();
            }

            //== 색 칸은 이 탭이 그리므로 다음 Layout 에 닫는다(고르기 칸들은 스스로 미룬다)
            if (keep != null && _isColorOpen)
            {
                _deferred.Add(() => _isColorOpen = false);
            }
        }

        //== 묶음 사이 옅은 가로선
        private static void DrawSeparator(UiStyles styles)
        {
            GUILayout.Space(styles.Px(4f));
            Rect line = GUILayoutUtility.GetRect(0f, 1f, GUILayout.ExpandWidth(true));
            UiControls.DrawLine(line, UiTheme.RowBorder);
            GUILayout.Space(styles.Px(4f));
        }

        //== 쓰던 일정이 임시 저장돼 있으면: [작성하던 일정: 제목] [이어 쓰기] [버리기]
        private void DrawDraftBanner(UiStyles styles)
        {
            Draft draft = _draft;
            if (draft == null)
            {
                return;
            }

            float height = styles.Px(UiControls.FieldHeight);
            GUILayout.BeginHorizontal(styles.SettingRow);
            string title = string.IsNullOrWhiteSpace(draft.Title) ? Texts.Get("schedule.untitled") : draft.Title.Trim();
            GUILayout.Label(Texts.Format("schedule.draft", title), DraftLabel(styles), GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(height));
            if (UiControls.LayoutButton(Texts.Get("schedule.draft.resume"), styles.Button, GUILayout.ExpandWidth(false), GUILayout.Height(height)))
            {
                _deferred.Add(ResumeDraft);
            }

            if (UiControls.LayoutButton(Texts.Get("schedule.draft.discard"), styles.SecondaryButton, GUILayout.ExpandWidth(false), GUILayout.Height(height)))
            {
                _deferred.Add(() => _draft = null);
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(styles.Px(4f));
        }

        //== 임시 저장한 일정을 그대로 다시 연다. 고치던 일정이 그사이 지워졌으면 새 일정으로
        private void ResumeDraft()
        {
            Draft draft = _draft;
            if (draft == null)
            {
                return;
            }

            _draft = null;
            ScheduleEntry entry = draft.EntryId != 0 && _repository.TryGet(draft.EntryId, out ScheduleEntry stored) ? stored : null;
            _day = draft.Day;
            _isDirty = true;
            BeginEdit(entry);
            Apply(draft);
        }

        //== 저장하지 않고 편집을 닫는다(×, 지우기 뒤, 페이지 떠날 때)
        private void CloseEditor()
        {
            _isEditing = false;
            _errorKey = null;
            _confirmDeleteId = 0;
            CloseOtherPickers(null);
            _isColorOpen = false;
        }

        private Draft Snapshot()
        {
            return new Draft
            {
                EntryId = _editing != null ? _editing.Id : 0,
                Day = _day,
                Title = _title,
                Date = _date,
                EndDate = _endDate,
                Start = _start,
                End = _end,
                IsAllDay = _isAllDay,
                AlarmMinutesBefore = GetSelectedAlarmMinutes(),
                AlarmSound = _alarmSound,
                RepeatIndex = _repeatIndex,
                RepeatUntil = _repeatUntil,
                Memo = _memo,
                IsLunar = _isLunar,
                Color = _color,
                IsDDay = _isDDay,
                IsShared = _isShared,
                Location = _location,
                Link = _link,
                ShowRepeat = _showRepeat,
                ShowLocation = _showLocation,
                ShowLink = _showLink
            };
        }

        private void Apply(Draft draft)
        {
            _title = draft.Title;
            _date = draft.Date;
            _endDate = draft.EndDate;
            _start = draft.Start;
            _end = draft.End;
            _isAllDay = draft.IsAllDay;
            SelectAlarm(draft.AlarmMinutesBefore);
            _alarmSound = draft.AlarmSound;
            _repeatIndex = draft.RepeatIndex;
            _repeatUntil = draft.RepeatUntil;
            _memo = draft.Memo;
            _isLunar = draft.IsLunar;
            _color = draft.Color;
            _isDDay = draft.IsDDay;
            _isShared = draft.IsShared;
            _location = draft.Location;
            _link = draft.Link;
            _showRepeat = draft.ShowRepeat;
            _showLocation = draft.ShowLocation;
            _showLink = draft.ShowLink;
        }

        //== 편집 칸의 날짜·시작·알람으로 언제 울리는지. 읽지 못하면 빈 글
        private string FormatAlarmMoment()
        {
            DateTime now = _clock.Now;
            if (DateTimeInput.TryParseDate(_date, now, out DateTime date) == false)
            {
                return string.Empty;
            }

            TimeSpan start = TimeSpan.Zero;
            if (_isAllDay == false && DateTimeInput.TryParseTime(_start, out TimeSpan parsed))
            {
                start = parsed;
            }

            DateTime alarmAt = date.Date.Add(start).AddMinutes(-GetSelectedAlarmMinutes());
            string day = Texts.FormatDate(alarmAt, "format.day_title");
            string time = DateTimeInput.FormatTime(alarmAt);
            return alarmAt > now
                ? Texts.Format("schedule.alarm_at", day, time, FormatDuration(alarmAt - now))
                : Texts.Format("schedule.alarm_at_past", day, time);
        }

        //== 남은 시간: 1시간 안이면 분, 하루 안이면 시간(·분), 그보다 길면 일
        private static string FormatDuration(TimeSpan span)
        {
            int minutes = Math.Max(1, (int)Math.Ceiling(span.TotalMinutes));
            if (minutes < 60)
            {
                return Texts.Format("duration.minutes", minutes);
            }

            if (minutes < 24 * 60)
            {
                int hours = minutes / 60;
                int rest = minutes % 60;
                return rest == 0 ? Texts.Format("duration.hours", hours) : Texts.Format("duration.hours_minutes", hours, rest);
            }

            return Texts.Format("duration.days", (int)Math.Floor(span.TotalDays));
        }

        private GUIStyle CenteredStrong(UiStyles styles)
        {
            if (_centeredSource != styles.StrongLabel)
            {
                _centeredSource = styles.StrongLabel;
                _centeredStrong = new GUIStyle(styles.StrongLabel) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip, margin = new RectOffset(styles.TextField.margin.left, styles.TextField.margin.right, styles.TextField.margin.top, styles.TextField.margin.bottom), padding = new RectOffset() };
                _draftLabel = new GUIStyle(styles.Label) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            }

            return _centeredStrong;
        }

        private GUIStyle DraftLabel(UiStyles styles)
        {
            CenteredStrong(styles);
            return _draftLabel;
        }

        //== 빨간 바탕 단추(지우기 확인)
        private GUIStyle DangerButton(UiStyles styles)
        {
            EnsureDangerStyles(styles);
            return _dangerButton;
        }

        //== 빨간 글씨의 옅은 단추(지우기)
        private GUIStyle DangerSecondaryButton(UiStyles styles)
        {
            EnsureDangerStyles(styles);
            return _dangerSecondary;
        }

        private void EnsureDangerStyles(UiStyles styles)
        {
            if (_dangerSource == styles.Button)
            {
                return;
            }

            _dangerSource = styles.Button;
            RectOffset fieldMargin = styles.TextField.margin;
            _dangerSecondary = new GUIStyle(styles.SecondaryButton) { margin = new RectOffset(fieldMargin.left, fieldMargin.right, fieldMargin.top, fieldMargin.bottom) };
            _dangerSecondary.normal.textColor = UiTheme.Error;
            _dangerSecondary.hover.textColor = UiTheme.Error;
            _dangerSecondary.active.textColor = UiTheme.Error;
            _dangerButton = new GUIStyle(styles.Button) { margin = new RectOffset(fieldMargin.left, fieldMargin.right, fieldMargin.top, fieldMargin.bottom) };
            int radius = Mathf.Max(0, styles.Button.border.left - 1);
            Color hover = Color.Lerp(UiTheme.Error, Color.white, 0.12f);
            Color pressed = Color.Lerp(UiTheme.Error, Color.black, 0.12f);
            _dangerButton.normal.background = UiTextures.Rounded(UiTheme.Error, UiTheme.Error, radius, 0);
            _dangerButton.focused.background = _dangerButton.normal.background;
            _dangerButton.hover.background = UiTextures.Rounded(hover, hover, radius, 0);
            _dangerButton.active.background = UiTextures.Rounded(pressed, pressed, radius, 0);
        }

        private static TimeSpan ParseTimeOr(string text, int fallbackHour)
        {
            return DateTimeInput.TryParseTime(text, out TimeSpan time) ? time : TimeSpan.FromHours(fallbackHour);
        }

        //== 시작 시각을 옮기면 길이를 지켜 끝(날짜·시각)도 같이 옮긴다. 끝이 시작보다 앞이거나 읽지 못하면 한 시간 뒤. 자정을 넘으면 끝 날짜가 다음 날로
        private void SetStart(TimeSpan start)
        {
            DateTime now = _clock.Now;
            DateTime startDate = DateTimeInput.TryParseDate(_date, now, out DateTime parsedStart) ? parsedStart.Date : _day;
            TimeSpan duration = TimeSpan.FromHours(1);
            if (TryGetEditRange(out DateTime oldStart, out DateTime oldEnd) && oldEnd > oldStart)
            {
                duration = oldEnd - oldStart;
            }

            DateTime newStart = startDate + new TimeSpan(start.Hours, start.Minutes, 0);
            DateTime newEnd = newStart + duration;
            _start = TimeGrid.Format(newStart.Hour, newStart.Minute);
            _end = TimeGrid.Format(newEnd.Hour, newEnd.Minute);
            _endDate = DateTimeInput.FormatDate(newEnd);
        }

        //== 시작 날을 옮기면 끝 날도 같은 날 수만큼 옮긴다(여러 날 일정의 길이를 지킴)
        private void SetStartDate(DateTime date)
        {
            DateTime now = _clock.Now;
            int shift = 0;
            if (DateTimeInput.TryParseDate(_date, now, out DateTime oldStart))
            {
                shift = (date.Date - oldStart.Date).Days;
            }

            DateTime oldEnd = DateTimeInput.TryParseDate(_endDate, now, out DateTime parsedEnd) ? parsedEnd.Date : date.Date;
            _date = DateTimeInput.FormatDate(date);
            DateTime newEnd = oldEnd.AddDays(shift);
            _endDate = DateTimeInput.FormatDate(newEnd < date.Date ? date.Date : newEnd);
        }

        //== 편집 칸의 시작·끝(종일이면 0시와 마지막 날 23:59). 읽지 못하면 false
        private bool TryGetEditRange(out DateTime startAt, out DateTime endAt)
        {
            DateTime now = _clock.Now;
            startAt = default;
            endAt = default;
            if (DateTimeInput.TryParseDate(_date, now, out DateTime startDate) == false || DateTimeInput.TryParseDate(_endDate, now, out DateTime endDate) == false)
            {
                return false;
            }

            if (_isAllDay)
            {
                startAt = startDate.Date;
                endAt = endDate.Date.AddDays(1).AddMinutes(-1);
                return true;
            }

            if (DateTimeInput.TryParseTime(_start, out TimeSpan startTime) == false || DateTimeInput.TryParseTime(_end, out TimeSpan endTime) == false)
            {
                return false;
            }

            startAt = startDate.Date + startTime;
            endAt = endDate.Date + endTime;
            return true;
        }

        private GUIStyle PickerButton(UiStyles styles)
        {
            if (_pickerSource != styles.TextField)
            {
                _pickerSource = styles.TextField;
                _pickerButton = new GUIStyle(styles.TextField) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
                _pickerButton.hover = _pickerButton.normal;
                _pickerButton.active = _pickerButton.focused;
            }

            return _pickerButton;
        }

        //== 이름 열의 글. 입력 칸과 같은 높이·바깥 여백이라 글이 칸 글과 한 줄에 선다
        private void FieldLabel(string text, float labelWidth, float height)
        {
            GUILayout.Label(text, _formLabel, GUILayout.Width(labelWidth), GUILayout.Height(height));
        }

        //== 입력 칸 아래 안내 글. 이름 열만큼 들여 칸 안 글 시작점에 맞춘다
        private void FieldHint(string text, float labelWidth)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Space(labelWidth + _formLabel.margin.left);
            GUILayout.Label(text, _formHint, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
        }

        //== 편집 양식 글 모양: 이름·안내·작은 단추·제목. 바깥 여백은 입력 칸(TextField)과 같게 둔다
        private void EnsureFormStyles(UiStyles styles)
        {
            if (_formSource == styles.TextField)
            {
                return;
            }

            _formSource = styles.TextField;
            RectOffset fieldMargin = styles.TextField.margin;
            _formLabel = new GUIStyle(styles.Label)
            {
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip,
                margin = new RectOffset(fieldMargin.left, fieldMargin.right, fieldMargin.top, fieldMargin.bottom),
                padding = new RectOffset()
            };
            _formHint = new GUIStyle(styles.SmallLabel)
            {
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                margin = new RectOffset(fieldMargin.left, fieldMargin.right, 0, fieldMargin.bottom + styles.PxInt(2f)),
                padding = new RectOffset(styles.TextField.padding.left, 0, 0, 0)
            };
            _formButton = new GUIStyle(styles.SecondaryButton)
            {
                margin = new RectOffset(fieldMargin.left, fieldMargin.right, fieldMargin.top, fieldMargin.bottom),
                padding = new RectOffset(styles.PxInt(8f), styles.PxInt(8f), 0, 0)
            };
            _formPrimary = new GUIStyle(styles.Button)
            {
                margin = new RectOffset(fieldMargin.left, fieldMargin.right, fieldMargin.top, fieldMargin.bottom)
            };
            _formHeader = new GUIStyle(styles.SectionHeader)
            {
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                margin = new RectOffset(fieldMargin.left, fieldMargin.right, fieldMargin.top, fieldMargin.bottom),
                padding = new RectOffset()
            };
            _formValue = new GUIStyle(_formLabel);
            _formValue.normal.textColor = UiTheme.InkMuted;
            _titleField = new GUIStyle(styles.TextField)
            {
                fontSize = styles.TextField.fontSize + styles.PxInt(4f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false
            };
            _titleHint = new GUIStyle(_titleField) { padding = new RectOffset() };
            _titleHint.normal.background = null;
            _titleHint.normal.textColor = UiTheme.WithAlpha(UiTheme.InkMuted, 0.6f);
            _colorButton = null;
        }

        private GUIStyle TitleField(UiStyles styles)
        {
            EnsureFormStyles(styles);
            return _titleField;
        }

        //== 글 앞에 색 동그라미 자리를 비운 고르기 단추
        private GUIStyle ColorButton(UiStyles styles, float dot)
        {
            GUIStyle picker = PickerButton(styles);
            if (_colorButton == null || Mathf.Approximately(_colorButtonDot, dot) == false || _colorButton.fontSize != picker.fontSize)
            {
                _colorButtonDot = dot;
                _colorButton = new GUIStyle(picker);
                _colorButton.padding.left = picker.padding.left + Mathf.RoundToInt(dot + styles.Px(6f));
            }

            return _colorButton;
        }

        private GUIStyle RichRow(UiStyles styles)
        {
            if (_richRowSource != styles.Row)
            {
                _richRowSource = styles.Row;
                _richRow = new GUIStyle(styles.Row) { richText = true };
            }

            return _richRow;
        }

        //== 언어마다 낱말 길이가 달라 가장 긴 칸 이름에 맞춘다
        private float LabelWidth(UiStyles styles)
        {
            EnsureFormStyles(styles);
            float width = styles.Px(48f);
            string[] keys =
            {
                "schedule.field.all_day", "schedule.field.start", "schedule.field.end", "schedule.field.lunar", "schedule.field.shared", "schedule.field.color", "schedule.field.alarm",
                "schedule.field.alarm_sound", "schedule.field.repeat", "schedule.field.repeat_until", "schedule.field.dday", "schedule.field.location",
                "schedule.field.link", "schedule.field.memo"
            };

            for (int i = 0; i < keys.Length; i++)
            {
                width = Mathf.Max(width, _formLabel.CalcSize(new GUIContent(Texts.Get(keys[i]))).x);
            }

            return Mathf.Ceil(width + styles.Px(6f));
        }

        //== 드롭다운에서 고른 알람(분). -1 이면 없음
        private int GetSelectedAlarmMinutes()
        {
            return _alarmChoices[Mathf.Clamp(_alarmIndex, 0, _alarmChoices.Count - 1)];
        }

        //== 알람 값을 고른다. 기본 선택지에 없는 값(0 이상)이면 크기 순서 자리에 끼워 넣는다
        private void SelectAlarm(int minutes)
        {
            _alarmChoices.Clear();
            _alarmChoices.AddRange(AlarmMinutes);
            if (minutes >= 0 && _alarmChoices.Contains(minutes) == false)
            {
                int at = 0;
                while (at < _alarmChoices.Count && _alarmChoices[at] < minutes)
                {
                    at++;
                }

                _alarmChoices.Insert(at, minutes);
            }

            if (_alarmLabels.Length != _alarmChoices.Count)
            {
                _alarmLabels = new string[_alarmChoices.Count];
            }

            _alarmLabelsVersion = -1;
            _alarmIndex = Math.Max(0, _alarmChoices.IndexOf(minutes < 0 ? -1 : minutes));
        }

        private string[] GetAlarmLabels()
        {
            if (_alarmLabelsVersion == Texts.Version)
            {
                return _alarmLabels;
            }

            for (int i = 0; i < _alarmChoices.Count; i++)
            {
                _alarmLabels[i] = FormatAlarmLabel(_alarmChoices[i]);
            }

            _alarmLabelsVersion = Texts.Version;
            return _alarmLabels;
        }

        /// <summary>알람 '몇 분 전' 글(없음, 시작할 때, 시작 10분 전, 시작 1일 전 …). 달력 툴팁도 씁니다.</summary>
        internal static string FormatAlarmLabel(int minutes)
        {
            if (minutes < 0)
            {
                return Texts.Get("schedule.alarm.none");
            }

            if (minutes == 0)
            {
                return Texts.Get("schedule.alarm.on_time");
            }

            if (minutes % MinutesPerWeek == 0)
            {
                return Texts.Format("schedule.alarm.weeks_before", minutes / MinutesPerWeek);
            }

            if (minutes % MinutesPerDay == 0)
            {
                return Texts.Format("schedule.alarm.days_before", minutes / MinutesPerDay);
            }

            if (minutes % 60 == 0)
            {
                return Texts.Format("schedule.alarm.hours_before", minutes / 60);
            }

            return Texts.Format("schedule.alarm.minutes_before", minutes);
        }

        /// <summary>반복 글(매일, 평일, 매주 …). 모르는 값이면 빈 글. 달력 툴팁도 씁니다.</summary>
        internal static string FormatRepeatLabel(ScheduleRepeat repeat)
        {
            int index = Array.IndexOf(Repeats, repeat);
            return index >= 0 ? Texts.Get(RepeatKeys[index]) : string.Empty;
        }

        private string[] GetRepeatLabels()
        {
            if (_repeatLabelsVersion != Texts.Version)
            {
                for (int i = 0; i < RepeatKeys.Length; i++)
                {
                    _repeatLabels[i] = Texts.Get(RepeatKeys[i]);
                }

                _repeatLabelsVersion = Texts.Version;
            }

            return _repeatLabels;
        }

        //== ● 색 점, 시각(여러 날이면 날짜 범위), 음력 표시, 제목, D-Day, 장소, 알림 남은 시간, 구글. 알림은 '몇 분 전' 대신 울릴 때까지 남은 시간으로(이미 지났으면 쓰지 않음)
        private static string FormatRow(ScheduleOccurrence occurrence, DateTime now)
        {
            ScheduleEntry entry = occurrence.Entry;
            string time = FormatRowTime(occurrence);
            if (entry.IsRepeating)
            {
                time = "↻ " + time;
            }

            if (entry.IsLunar)
            {
                time += " " + Texts.Get("schedule.row.lunar");
            }

            string alarm = string.Empty;
            if (entry.HasAlarm)
            {
                DateTime alarmAt = occurrence.StartAt.AddMinutes(-entry.AlarmMinutesBefore);
                if (alarmAt > now)
                {
                    alarm = "  · " + Texts.Format("schedule.row.alarm_in", FormatDuration(alarmAt - now));
                }
            }

            string google = entry.HasGoogleEvent && entry.NeedsGooglePush == false ? "  · " + Texts.Get("schedule.row.google") : string.Empty;
            string title = EscapeRich(string.IsNullOrEmpty(entry.Title) ? Texts.Get("schedule.untitled") : entry.Title);
            string dday = entry.IsDDay ? "  <b>" + FormatDDay(occurrence.StartAt.Date, now.Date) + "</b>" : string.Empty;
            string place = string.IsNullOrWhiteSpace(entry.Location) ? string.Empty : "  · " + EscapeRich(entry.Location.Trim());
            string dot = "<color=" + ScheduleColors.Get(entry.Color).Hex + ">●</color> ";
            return $"{dot}{time}  {title}{dday}<color=#6F8FB0>{place}{alarm}{google}</color>";
        }

        //== 하루 안: 09:00–10:00, 종일: 종일. 여러 날: 12/24 09:00 – 12/26 18:00, 종일 12/24 – 12/26
        private static string FormatRowTime(ScheduleOccurrence occurrence)
        {
            ScheduleEntry entry = occurrence.Entry;

            //== 종일 일정의 끝이 다음 날 0시로 저장돼 있으면(가져온 일정) 그 전날까지다
            DateTime lastDay = entry.IsAllDay && occurrence.EndAt.TimeOfDay == TimeSpan.Zero && occurrence.EndAt > occurrence.StartAt ? occurrence.EndAt.AddMinutes(-1) : occurrence.EndAt;
            bool isMultiDay = lastDay.Date > occurrence.StartAt.Date;
            if (entry.IsAllDay)
            {
                return isMultiDay
                    ? $"{Texts.FormatDate(occurrence.StartAt, "format.month_day")} – {Texts.FormatDate(lastDay, "format.month_day")}"
                    : Texts.Get("schedule.field.all_day");
            }

            if (isMultiDay)
            {
                return $"{Texts.FormatDate(occurrence.StartAt, "format.month_day")} {DateTimeInput.FormatTime(occurrence.StartAt)} – {Texts.FormatDate(occurrence.EndAt, "format.month_day")} {DateTimeInput.FormatTime(occurrence.EndAt)}";
            }

            return $"{DateTimeInput.FormatTime(occurrence.StartAt)}–{DateTimeInput.FormatTime(occurrence.EndAt)}";
        }

        //== 남은 날: 오늘이면 D-Day, 앞이면 D-3, 지났으면 D+2
        private static string FormatDDay(DateTime date, DateTime today)
        {
            int days = (date.Date - today.Date).Days;
            return days == 0 ? "D-Day" : days > 0 ? "D-" + days : "D+" + (-days);
        }

        //== 음력 11월 14일 / 음력 윤2월 1일. 음력으로 바꿀 수 없는 날이면 그 안내
        private static string FormatLunar(DateTime date)
        {
            if (LunarCalendar.TryToLunar(date, out LunarDate lunar) == false)
            {
                return Texts.Get("schedule.error.lunar_range");
            }

            return Texts.Format(lunar.IsLeapMonth ? "schedule.lunar_date_leap" : "schedule.lunar_date", lunar.Month, lunar.Day);
        }

        private static string ColorName(ScheduleColors.Swatch swatch)
        {
            return Texts.Get("schedule.color." + (string.IsNullOrEmpty(swatch.Id) ? "default" : swatch.Id));
        }

        /// <summary>일정 색(UI 색). 달력 막대도 같은 색을 쓴다.</summary>
        public static Color ToColor(ScheduleColors.Swatch swatch)
        {
            int rgb = swatch.Rgb;
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
        }

        //== 열 수 있는 주소(http·https·mailto). 'www.' 처럼 앞이 빠졌으면 https:// 를 붙인다. 아니면 null
        private static string ToOpenableUrl(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            string url = text.Trim();
            if (url.IndexOf(' ') >= 0)
            {
                return null;
            }

            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }

            return url.IndexOf('.') > 0 && url.IndexOf("://", StringComparison.Ordinal) < 0 ? "https://" + url : null;
        }

        //== 리치 텍스트로 그리는 줄에서 사용자 글의 < 가 태그로 읽히지 않게
        private static string EscapeRich(string text)
        {
            return string.IsNullOrEmpty(text) ? text : text.Replace("<", "<\u200B");
        }

        #endregion

        #region Private Helpers - Edit

        private void BeginEdit(ScheduleEntry entry)
        {
            BeginEditCore(entry);
            _editStart = Snapshot();
        }

        private void BeginEditCore(ScheduleEntry entry)
        {
            _isEditing = true;
            _errorKey = null;
            _confirmDeleteId = 0;
            _editing = entry;
            _editorScroll = Vector2.zero;
            CloseOtherPickers(null);
            _isColorOpen = false;

            if (entry == null)
            {
                //== 오늘이면 다음 정시, 다른 날이면 오전 9시
                DateTime now = _clock.Now;
                DateTime start = _day == now.Date ? now.Date.AddHours(now.Hour + 1) : _day.AddHours(9);
                if (start.Date != _day)
                {
                    start = _day.AddHours(23);
                }

                //== 끝은 한 시간 뒤, 자정을 넘으면 그날 23:59(새 일정이 저절로 이틀짜리가 되지 않게)
                DateTime end = start.AddHours(1);
                if (end.Date != start.Date)
                {
                    end = start.Date.AddDays(1).AddMinutes(-1);
                }

                _title = string.Empty;
                _date = DateTimeInput.FormatDate(_day);
                _endDate = DateTimeInput.FormatDate(end);
                _start = DateTimeInput.FormatTime(start);
                _end = DateTimeInput.FormatTime(end);
                _isAllDay = false;
                SelectAlarm(10);
                _alarmSound = AlarmSounds.Default;
                _repeatIndex = 0;
                _repeatUntil = string.Empty;
                _memo = string.Empty;
                _isLunar = false;
                _color = string.Empty;
                _isDDay = false;
                _isShared = false;
                _location = string.Empty;
                _link = string.Empty;
                _showRepeat = false;
                _showLocation = false;
                _showLink = false;
                return;
            }

            _title = entry.Title ?? string.Empty;
            _date = DateTimeInput.FormatDate(entry.StartAt);

            //== 끝 날짜: 종일 일정의 끝이 다음 날 0시로 저장돼 있으면(가져온 일정) 그 전날. 끝이 시작보다 앞이면 시작 날
            DateTime endAt = entry.EndAt < entry.StartAt ? entry.StartAt : entry.EndAt;
            DateTime lastDay = entry.IsAllDay && endAt.TimeOfDay == TimeSpan.Zero && endAt > entry.StartAt ? endAt.AddMinutes(-1) : endAt;
            _endDate = DateTimeInput.FormatDate(lastDay);
            _start = DateTimeInput.FormatTime(entry.StartAt);
            _end = DateTimeInput.FormatTime(endAt);
            _isAllDay = entry.IsAllDay;
            SelectAlarm(entry.AlarmMinutesBefore);
            _alarmSound = entry.AlarmSound ?? AlarmSounds.Default;
            _repeatIndex = Math.Max(0, Array.IndexOf(Repeats, entry.Repeat));
            _repeatUntil = entry.RepeatUntil.HasValue ? DateTimeInput.FormatDate(entry.RepeatUntil.Value) : string.Empty;
            _memo = entry.Memo ?? string.Empty;
            _isLunar = entry.IsLunar;
            _color = entry.Color ?? string.Empty;
            _isDDay = entry.IsDDay;
            _isShared = entry.IsShared;
            _location = entry.Location ?? string.Empty;
            _link = entry.Link ?? string.Empty;
            _showRepeat = entry.IsRepeating;
            _showLocation = string.IsNullOrWhiteSpace(entry.Location) == false;
            _showLink = string.IsNullOrWhiteSpace(entry.Link) == false;
        }

        //== 오류 글을 보이고 오류 소리를 낸다. 지울 때는 _errorKey 에 바로 null 을 넣는다
        private void SetError(string errorKey)
        {
            _errorKey = errorKey;
            UiControls.Play(UiSound.Error);
        }

        private void RemoveEntry(long id)
        {
            if (_repository.Remove(id))
            {
                UiControls.Play(UiSound.Delete);
            }
        }

        private void Save()
        {
            if (string.IsNullOrWhiteSpace(_title))
            {
                SetError("schedule.error.title");
                return;
            }

            DateTime now = _clock.Now;
            if (DateTimeInput.TryParseDate(_date, now, out DateTime date) == false || DateTimeInput.TryParseDate(_endDate, now, out _) == false)
            {
                SetError("schedule.error.date");
                return;
            }

            if (_isAllDay == false)
            {
                if (DateTimeInput.TryParseTime(_start, out _) == false)
                {
                    SetError("schedule.error.start");
                    return;
                }

                if (DateTimeInput.TryParseTime(_end, out _) == false)
                {
                    SetError("schedule.error.end");
                    return;
                }
            }

            //== 끝은 다른 날이어도 되지만 시작보다 앞일 수는 없다(같으면 그 시각 하나)
            if (TryGetEditRange(out DateTime startAt, out DateTime endAt) == false || endAt < startAt)
            {
                SetError("schedule.error.end_before_start");
                return;
            }

            if (_isLunar && LunarCalendar.TryToLunar(startAt, out _) == false)
            {
                SetError("schedule.error.lunar_range");
                return;
            }

            ScheduleRepeat repeat = _showRepeat ? Repeats[Mathf.Clamp(_repeatIndex, 0, Repeats.Length - 1)] : ScheduleRepeat.None;
            DateTime? repeatUntil = null;
            if (repeat != ScheduleRepeat.None && string.IsNullOrWhiteSpace(_repeatUntil) == false)
            {
                if (DateTimeInput.TryParseDate(_repeatUntil, _clock.Now, out DateTime until) == false || until.Date < date.Date)
                {
                    SetError("schedule.error.repeat_until");
                    return;
                }

                repeatUntil = until.Date;
            }

            ScheduleEntry entry = _editing != null ? _editing.Clone() : new ScheduleEntry();
            entry.Title = _title.Trim();
            entry.StartAt = startAt;
            entry.EndAt = endAt;
            entry.IsAllDay = _isAllDay;
            entry.AlarmMinutesBefore = GetSelectedAlarmMinutes();
            entry.AlarmSound = string.IsNullOrEmpty(_alarmSound) ? null : _alarmSound;
            entry.Memo = string.IsNullOrWhiteSpace(_memo) ? null : _memo;
            entry.Repeat = repeat;
            entry.RepeatUntil = repeatUntil;
            entry.IsLunar = _isLunar;
            entry.Color = string.IsNullOrEmpty(_color) ? null : _color;
            entry.IsDDay = _isDDay;
            entry.IsShared = _isShared;
            entry.Location = _showLocation && string.IsNullOrWhiteSpace(_location) == false ? _location.Trim() : null;
            entry.Link = _showLink && string.IsNullOrWhiteSpace(_link) == false ? _link.Trim() : null;

            if (_repository.Upsert(entry) <= 0)
            {
                SetError("schedule.error.save");
                return;
            }

            _isEditing = false;
            _errorKey = null;

            //== 반복이면 보던 날에 머문다(시작 날로 옮기면 지금 발생이 안 보인다)
            if (repeat == ScheduleRepeat.None)
            {
                _day = date;
            }

            _isDirty = true;
        }

        //== 월간 달력에서는 한 달씩 옮긴다
        private void MoveDay(int delta)
        {
            _deferred.Add(() =>
            {
                _day = _isMonthView ? _day.AddMonths(delta) : _day.AddDays(delta);
                _isDirty = true;
                _confirmDeleteId = 0;
            });
        }

        private void PickDay(DateTime day)
        {
            _deferred.Add(() =>
            {
                _day = day.Date;
                _isMonthView = false;
                _isDirty = true;
            });
        }

        //== 달력의 일정 막대: 그 일정 고치기(저장·취소하면 달력으로 돌아옴)
        private void PickEntry(ScheduleEntry entry, DateTime day)
        {
            _deferred.Add(() =>
            {
                _day = day.Date;
                _isDirty = true;
                if (entry != null && _repository.TryGet(entry.Id, out ScheduleEntry stored))
                {
                    BeginEdit(stored);
                }
            });
        }

        //== 달력의 할 일 막대: 할 일 탭에서 연다
        private void PickTodo(long id)
        {
            _deferred.Add(() => TodoOpened?.Invoke(id));
        }

        private void MarkDirty()
        {
            _isDirty = true;
            _monthView.MarkDirty();
        }

        #endregion

        #region Nested Types

        //== 쓰던 일정 내용(임시 저장)
        private sealed class Draft
        {
            public long EntryId;
            public DateTime Day;
            public string Title;
            public string Date;
            public string EndDate;
            public string Start;
            public string End;
            public bool IsAllDay;
            public int AlarmMinutesBefore;
            public string AlarmSound;
            public int RepeatIndex;
            public string RepeatUntil;
            public string Memo;
            public bool IsLunar;
            public string Color;
            public bool IsDDay;
            public bool IsShared;
            public string Location;
            public string Link;
            public bool ShowRepeat;
            public bool ShowLocation;
            public bool ShowLink;

            //== 줄을 열기만 하고 비워 둔 것(ShowLocation 등)은 바뀐 내용으로 보지 않는다
            public bool IsSameAs(Draft other)
            {
                return other != null
                    && EntryId == other.EntryId
                    && Title == other.Title
                    && Date == other.Date
                    && EndDate == other.EndDate
                    && Start == other.Start
                    && End == other.End
                    && IsAllDay == other.IsAllDay
                    && AlarmMinutesBefore == other.AlarmMinutesBefore
                    && AlarmSound == other.AlarmSound
                    && RepeatIndex == other.RepeatIndex
                    && RepeatUntil == other.RepeatUntil
                    && Memo == other.Memo
                    && IsLunar == other.IsLunar
                    && (Color ?? string.Empty) == (other.Color ?? string.Empty)
                    && IsDDay == other.IsDDay
                    && IsShared == other.IsShared
                    && (Location ?? string.Empty) == (other.Location ?? string.Empty)
                    && (Link ?? string.Empty) == (other.Link ?? string.Empty);
            }
        }

        #endregion
    }
}
