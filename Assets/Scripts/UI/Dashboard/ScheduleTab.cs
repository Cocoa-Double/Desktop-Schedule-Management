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
    /// 화면 구성을 바꾸는 동작(편집 열기·닫기, 종일 전환, 삭제 확인)은 DeferredActions 로 미뤄 다음 Layout 에 적용합니다.
    /// 한 이벤트 안에서 컨트롤 수가 바뀌면 IMGUI 가 레이아웃 오류를 내기 때문입니다.
    /// </remarks>
    public sealed class ScheduleTab
    {
        #region Static

        private static readonly int[] AlarmMinutes = { -1, 0, 5, 10, 30, 60 };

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
        private string _errorKey;

        //== 편집 칸은 길어서 스크롤하고, 저장·취소는 아래에 고정한다
        private Vector2 _editorScroll;
        private readonly DatePickerPanel _datePicker = new DatePickerPanel();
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

        //== 편집 양식 줄 높이(UI 크기 1배 기준)와 글 모양. 원본이 바뀌면(배율) 다시 만든다
        private const float FieldHeight = 30f;
        private GUIStyle _formSource;
        private GUIStyle _formLabel;
        private GUIStyle _formHint;
        private GUIStyle _formButton;
        private GUIStyle _formHeader;
        private GUIStyle _formPrimary;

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
        private readonly string[] _alarmLabels = new string[AlarmMinutes.Length];
        private int _alarmLabelsVersion = -1;
        private readonly string[] _repeatLabels = new string[Repeats.Length];
        private int _repeatLabelsVersion = -1;

        #endregion

        #region Events

        /// <summary>하루 목록의 할 일을 눌렀다(Id). 할 일 탭에서 열도록 DashboardView 가 받습니다.</summary>
        public event Action<long> TodoOpened;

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
                GUILayout.Label(Texts.Get("schedule.empty_day"), styles.MutedLabel);
            }

            float rowHeight = styles.Px(34f);
            for (int i = 0; i < _occurrences.Count; i++)
            {
                ScheduleOccurrence occurrence = _occurrences[i];
                ScheduleEntry entry = occurrence.Entry;
                GUILayout.BeginHorizontal();
                if (UiControls.LayoutButton(FormatRow(occurrence, _clock.Now), styles.Row, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(rowHeight)))
                {
                    _deferred.Add(() => BeginEdit(entry));
                }

                if (_confirmDeleteId == entry.Id)
                {
                    string deleteLabel = Texts.Get(entry.IsRepeating ? "schedule.delete_series" : "common.delete");
                    if (UiControls.LayoutButton(deleteLabel, styles.Button, GUILayout.Height(rowHeight)))
                    {
                        _deferred.Add(() =>
                        {
                            _repository.Remove(entry.Id);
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
                        _todos.Upsert(copy);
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

        //== 편집 칸은 [이름 열 | 입력 열] 양식이다. 모든 줄을 같은 높이(FieldHeight)·같은 바깥 여백으로 그려 이름 글과 칸 글이 한 줄에 서고,
        //== 칸 아래 안내 글은 입력 열의 글 시작점에 맞춘다. 제목 줄과 아래 단추 줄도 입력 칸과 같은 너비(스크롤 막대 자리 뺌)로 맞춘다
        private void DrawEditor(UiStyles styles)
        {
            EnsureFormStyles(styles);
            float h = styles.Px(FieldHeight);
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

            //== 제목
            GUILayout.BeginHorizontal();
            FieldLabel(Texts.Get("schedule.field.title"), labelWidth, h);
            _title = GUILayout.TextField(_title ?? string.Empty, styles.TextField, GUILayout.ExpandWidth(true), GUILayout.Height(h));
            GUILayout.EndHorizontal();

            //== 날짜는 눌러서 달력으로 고른다
            GUILayout.BeginHorizontal();
            FieldLabel(Texts.Get("schedule.field.date"), labelWidth, h);
            bool hasDate = DateTimeInput.TryParseDate(_date, _clock.Now, out DateTime shownDate);
            string dateText = hasDate ? Texts.FormatDate(shownDate, "format.picker_date") : _date;
            if (UiControls.LayoutDropdownButton(dateText, PickerButton(styles), styles, GUILayout.ExpandWidth(true), GUILayout.Height(h)))
            {
                _untilPicker.Close();
                _datePicker.Toggle(hasDate ? shownDate : _day, null, false, false);
            }

            GUILayout.EndHorizontal();
            if (_datePicker.Draw(styles, today) == DatePickerPanel.Result.Picked)
            {
                _date = DateTimeInput.FormatDate(_datePicker.SelectedDate);
            }

            //== 종일: 스위치를 입력 열 시작에
            GUILayout.BeginHorizontal();
            FieldLabel(Texts.Get("schedule.field.all_day"), labelWidth, h);
            float switchWidth = styles.Px(64f);
            Rect switchCell = GUILayoutUtility.GetRect(GUIContent.none, _formLabel, GUILayout.Width(switchWidth), GUILayout.Height(h));
            float switchHeight = styles.Px(26f);
            Rect switchRect = new Rect(switchCell.x, Mathf.Round(switchCell.y + (switchCell.height - switchHeight) * 0.5f), switchWidth, switchHeight);
            bool isAllDay = UiControls.Switch(switchRect, _isAllDay, styles);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if (isAllDay != _isAllDay)
            {
                _deferred.Add(() => _isAllDay = isAllDay);
            }

            if (_isAllDay == false)
            {
                //== 시작·끝은 눌러서 시·분 칸으로 고른다(입력하지 않음)
                float timeWidth = styles.Px(96f);
                GUILayout.BeginHorizontal();
                FieldLabel(Texts.Get("schedule.field.start"), labelWidth, h);
                if (UiControls.LayoutDropdownButton(_start, PickerButton(styles), styles, GUILayout.Width(timeWidth), GUILayout.Height(h)))
                {
                    _endPicker.Close();
                    _startPicker.Toggle(ParseTimeOr(_start, 9));
                }

                GUILayout.Space(styles.Px(6f));
                GUILayout.Label(Texts.Get("schedule.field.end"), _formLabel, GUILayout.ExpandWidth(false), GUILayout.Height(h));
                if (UiControls.LayoutDropdownButton(_end, PickerButton(styles), styles, GUILayout.Width(timeWidth), GUILayout.Height(h)))
                {
                    _startPicker.Close();
                    _endPicker.Toggle(ParseTimeOr(_end, 10));
                }

                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();

                if (_startPicker.Draw(styles))
                {
                    SetStart(_startPicker.Selected);
                }

                if (_endPicker.Draw(styles))
                {
                    _end = TimeGrid.Format(_endPicker.Selected.Hours, _endPicker.Selected.Minutes);
                }
            }

            //== 알람: 드롭다운(칸 아래에 목록을 펼침)
            GUILayout.BeginHorizontal();
            FieldLabel(Texts.Get("schedule.field.alarm"), labelWidth, h);
            if (_alarmPicker.DrawField(styles, PickerButton(styles), GetAlarmLabels(), _alarmIndex, GUILayout.ExpandWidth(true), GUILayout.Height(h)))
            {
                _repeatPicker.Close();
            }

            GUILayout.EndHorizontal();
            if (_alarmPicker.Draw(styles, GetAlarmLabels()))
            {
                int alarmIndex = _alarmPicker.Selected;
                _deferred.Add(() => _alarmIndex = alarmIndex);
            }

            bool hasAlarm = AlarmMinutes[Mathf.Clamp(_alarmIndex, 0, AlarmMinutes.Length - 1)] >= 0;
            if (hasAlarm)
            {
                //== 언제 울리는지와 남은 시간(예: 12월 22일 (화) 08:50에 울려요 · 20분 뒤). 입력 열 글 시작에 맞춘다
                FieldHint(FormatAlarmMoment(), labelWidth);
            }

            //== 알람이 있을 때만: [◀] 소리 이름(가운데) [▶] [듣기]
            if (_alarmSounds != null && hasAlarm)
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

            //== 반복: 드롭다운
            GUILayout.BeginHorizontal();
            FieldLabel(Texts.Get("schedule.field.repeat"), labelWidth, h);
            if (_repeatPicker.DrawField(styles, PickerButton(styles), GetRepeatLabels(), _repeatIndex, GUILayout.ExpandWidth(true), GUILayout.Height(h)))
            {
                _alarmPicker.Close();
            }

            GUILayout.EndHorizontal();
            if (_repeatPicker.Draw(styles, GetRepeatLabels()))
            {
                int repeatIndex = _repeatPicker.Selected;
                _deferred.Add(() => _repeatIndex = repeatIndex);
            }

            if (_repeatIndex > 0)
            {
                GUILayout.BeginHorizontal();
                FieldLabel(Texts.Get("schedule.field.repeat_until"), labelWidth, h);
                bool hasUntil = DateTimeInput.TryParseDate(_repeatUntil, _clock.Now, out DateTime shownUntil);
                string untilText = hasUntil ? Texts.FormatDate(shownUntil, "format.picker_date") : Texts.Get("schedule.repeat_until_hint");
                if (UiControls.LayoutDropdownButton(untilText, PickerButton(styles), styles, GUILayout.ExpandWidth(true), GUILayout.Height(h)))
                {
                    _datePicker.Close();
                    DateTime start = hasDate ? shownDate : _day;
                    _untilPicker.Toggle(hasUntil ? shownUntil : start, null, false, true);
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

            //== 메모: 이름은 칸 첫 줄 높이에, 칸은 입력 열에서 아래까지
            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            FieldLabel(Texts.Get("schedule.field.memo"), labelWidth, h);
            _memo = GUILayout.TextArea(_memo ?? string.Empty, styles.TextArea, GUILayout.ExpandWidth(true), GUILayout.MinHeight(styles.Px(120f)), GUILayout.ExpandHeight(true));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint)
            {
                _editorViewHeight = GUILayoutUtility.GetLastRect().height;
            }

            //== 오류와 저장·삭제는 스크롤 밖, 창 아래에 늘 보이게(입력 칸과 같은 너비)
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
                        _repository.Remove(editing.Id);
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

            //== [저장] (+ 있던 일정이면 [삭제]). 취소는 위의 ×
            GUILayout.BeginHorizontal(GUILayout.Width(formWidth));
            if (UiControls.LayoutButton(Texts.Get("common.save"), _formPrimary, GUILayout.Height(buttonHeight)))
            {
                _deferred.Add(Save);
            }

            if (editing != null && UiControls.LayoutButton(Texts.Get("common.delete"), DangerSecondaryButton(styles), GUILayout.Width(styles.Px(72f)), GUILayout.Height(buttonHeight)))
            {
                _deferred.Add(() => _confirmDeleteId = editing.Id);
            }

            GUILayout.EndHorizontal();
        }

        //== 쓰던 일정이 임시 저장돼 있으면: [작성하던 일정: 제목] [이어 쓰기] [버리기]
        private void DrawDraftBanner(UiStyles styles)
        {
            Draft draft = _draft;
            if (draft == null)
            {
                return;
            }

            float height = styles.Px(30f);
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
            _datePicker.Close();
            _untilPicker.Close();
            _startPicker.Close();
            _endPicker.Close();
            _alarmPicker.Close();
            _repeatPicker.Close();
        }

        private Draft Snapshot()
        {
            return new Draft
            {
                EntryId = _editing != null ? _editing.Id : 0,
                Day = _day,
                Title = _title,
                Date = _date,
                Start = _start,
                End = _end,
                IsAllDay = _isAllDay,
                AlarmIndex = _alarmIndex,
                AlarmSound = _alarmSound,
                RepeatIndex = _repeatIndex,
                RepeatUntil = _repeatUntil,
                Memo = _memo
            };
        }

        private void Apply(Draft draft)
        {
            _title = draft.Title;
            _date = draft.Date;
            _start = draft.Start;
            _end = draft.End;
            _isAllDay = draft.IsAllDay;
            _alarmIndex = draft.AlarmIndex;
            _alarmSound = draft.AlarmSound;
            _repeatIndex = draft.RepeatIndex;
            _repeatUntil = draft.RepeatUntil;
            _memo = draft.Memo;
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

            DateTime alarmAt = date.Date.Add(start).AddMinutes(-AlarmMinutes[Mathf.Clamp(_alarmIndex, 0, AlarmMinutes.Length - 1)]);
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

        //== 시작을 옮기면 길이를 지켜 끝도 같이 옮긴다(끝이 시작보다 앞이거나 읽지 못하면 한 시간 뒤)
        private void SetStart(TimeSpan start)
        {
            TimeSpan duration = TimeSpan.FromHours(1);
            if (DateTimeInput.TryParseTime(_start, out TimeSpan oldStart) && DateTimeInput.TryParseTime(_end, out TimeSpan oldEnd) && oldEnd > oldStart)
            {
                duration = oldEnd - oldStart;
            }

            TimeSpan end = start + duration;
            if (end.TotalHours >= 24)
            {
                end = new TimeSpan(23, 55, 0);
            }

            _start = TimeGrid.Format(start.Hours, start.Minutes);
            _end = TimeGrid.Format(end.Hours, end.Minutes);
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
        }

        //== 언어마다 낱말 길이가 달라 가장 긴 칸 이름에 맞춘다
        private float LabelWidth(UiStyles styles)
        {
            EnsureFormStyles(styles);
            float width = styles.Px(48f);
            string[] keys =
            {
                "schedule.field.title", "schedule.field.date", "schedule.field.all_day", "schedule.field.start", "schedule.field.alarm",
                "schedule.field.alarm_sound", "schedule.field.repeat", "schedule.field.repeat_until", "schedule.field.memo"
            };

            for (int i = 0; i < keys.Length; i++)
            {
                width = Mathf.Max(width, _formLabel.CalcSize(new GUIContent(Texts.Get(keys[i]))).x);
            }

            return Mathf.Ceil(width + styles.Px(6f));
        }

        private string[] GetAlarmLabels()
        {
            if (_alarmLabelsVersion == Texts.Version)
            {
                return _alarmLabels;
            }

            for (int i = 0; i < AlarmMinutes.Length; i++)
            {
                int minutes = AlarmMinutes[i];
                if (minutes < 0)
                {
                    _alarmLabels[i] = Texts.Get("schedule.alarm.none");
                }
                else if (minutes == 0)
                {
                    _alarmLabels[i] = Texts.Get("schedule.alarm.on_time");
                }
                else if (minutes % 60 == 0)
                {
                    _alarmLabels[i] = Texts.Format("schedule.alarm.hours_before", minutes / 60);
                }
                else
                {
                    _alarmLabels[i] = Texts.Format("schedule.alarm.minutes_before", minutes);
                }
            }

            _alarmLabelsVersion = Texts.Version;
            return _alarmLabels;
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

        //== 알림은 '몇 분 전' 대신 울릴 때까지 남은 시간으로(이미 지났으면 쓰지 않음)
        private static string FormatRow(ScheduleOccurrence occurrence, DateTime now)
        {
            ScheduleEntry entry = occurrence.Entry;
            string time = entry.IsAllDay ? Texts.Get("schedule.field.all_day") : $"{DateTimeInput.FormatTime(occurrence.StartAt)}–{DateTimeInput.FormatTime(occurrence.EndAt)}";
            if (entry.IsRepeating)
            {
                time = "↻ " + time;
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
            string title = string.IsNullOrEmpty(entry.Title) ? Texts.Get("schedule.untitled") : entry.Title;
            return $"{time}  {title}{alarm}{google}";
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
            _datePicker.Close();
            _untilPicker.Close();
            _startPicker.Close();
            _endPicker.Close();
            _alarmPicker.Close();
            _repeatPicker.Close();

            if (entry == null)
            {
                //== 오늘이면 다음 정시, 다른 날이면 오전 9시
                DateTime now = _clock.Now;
                DateTime start = _day == now.Date ? now.Date.AddHours(now.Hour + 1) : _day.AddHours(9);
                if (start.Date != _day)
                {
                    start = _day.AddHours(23);
                }

                _title = string.Empty;
                _date = DateTimeInput.FormatDate(_day);
                _start = DateTimeInput.FormatTime(start);
                _end = DateTimeInput.FormatTime(start.AddHours(1) > _day.AddDays(1) ? _day.AddDays(1).AddMinutes(-1) : start.AddHours(1));
                _isAllDay = false;
                _alarmIndex = 3;
                _alarmSound = AlarmSounds.Default;
                _repeatIndex = 0;
                _repeatUntil = string.Empty;
                _memo = string.Empty;
                return;
            }

            _title = entry.Title ?? string.Empty;
            _date = DateTimeInput.FormatDate(entry.StartAt);
            _start = DateTimeInput.FormatTime(entry.StartAt);
            _end = DateTimeInput.FormatTime(entry.EndAt);
            _isAllDay = entry.IsAllDay;
            _alarmIndex = Math.Max(0, Array.IndexOf(AlarmMinutes, entry.AlarmMinutesBefore));
            _alarmSound = entry.AlarmSound ?? AlarmSounds.Default;
            _repeatIndex = Math.Max(0, Array.IndexOf(Repeats, entry.Repeat));
            _repeatUntil = entry.RepeatUntil.HasValue ? DateTimeInput.FormatDate(entry.RepeatUntil.Value) : string.Empty;
            _memo = entry.Memo ?? string.Empty;
        }

        private void Save()
        {
            if (string.IsNullOrWhiteSpace(_title))
            {
                _errorKey = "schedule.error.title";
                return;
            }

            if (DateTimeInput.TryParseDate(_date, _clock.Now, out DateTime date) == false)
            {
                _errorKey = "schedule.error.date";
                return;
            }

            DateTime startAt = date;
            DateTime endAt = date.AddDays(1).AddMinutes(-1);
            if (_isAllDay == false)
            {
                if (DateTimeInput.TryParseTime(_start, out TimeSpan startTime) == false)
                {
                    _errorKey = "schedule.error.start";
                    return;
                }

                if (DateTimeInput.TryParseTime(_end, out TimeSpan endTime) == false)
                {
                    _errorKey = "schedule.error.end";
                    return;
                }

                startAt = date + startTime;
                endAt = date + endTime;

                //== 끝이 시작보다 이르면 다음 날로 넘어가는 일정으로 본다(예: 23:00–01:00)
                if (endAt < startAt)
                {
                    endAt = endAt.AddDays(1);
                }
            }

            ScheduleRepeat repeat = Repeats[Mathf.Clamp(_repeatIndex, 0, Repeats.Length - 1)];
            DateTime? repeatUntil = null;
            if (repeat != ScheduleRepeat.None && string.IsNullOrWhiteSpace(_repeatUntil) == false)
            {
                if (DateTimeInput.TryParseDate(_repeatUntil, _clock.Now, out DateTime until) == false || until.Date < date.Date)
                {
                    _errorKey = "schedule.error.repeat_until";
                    return;
                }

                repeatUntil = until.Date;
            }

            ScheduleEntry entry = _editing != null ? _editing.Clone() : new ScheduleEntry();
            entry.Title = _title.Trim();
            entry.StartAt = startAt;
            entry.EndAt = endAt;
            entry.IsAllDay = _isAllDay;
            entry.AlarmMinutesBefore = AlarmMinutes[Mathf.Clamp(_alarmIndex, 0, AlarmMinutes.Length - 1)];
            entry.AlarmSound = string.IsNullOrEmpty(_alarmSound) ? null : _alarmSound;
            entry.Memo = string.IsNullOrWhiteSpace(_memo) ? null : _memo;
            entry.Repeat = repeat;
            entry.RepeatUntil = repeatUntil;

            if (_repository.Upsert(entry) <= 0)
            {
                _errorKey = "schedule.error.save";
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
            public string Start;
            public string End;
            public bool IsAllDay;
            public int AlarmIndex;
            public string AlarmSound;
            public int RepeatIndex;
            public string RepeatUntil;
            public string Memo;

            public bool IsSameAs(Draft other)
            {
                return other != null
                    && EntryId == other.EntryId
                    && Title == other.Title
                    && Date == other.Date
                    && Start == other.Start
                    && End == other.End
                    && IsAllDay == other.IsAllDay
                    && AlarmIndex == other.AlarmIndex
                    && AlarmSound == other.AlarmSound
                    && RepeatIndex == other.RepeatIndex
                    && RepeatUntil == other.RepeatUntil
                    && Memo == other.Memo;
            }
        }

        #endregion
    }
}
