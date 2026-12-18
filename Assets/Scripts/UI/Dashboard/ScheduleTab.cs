using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 일정 탭. 하루 단위로 일정을 보고, 추가·수정·삭제합니다.
    /// </summary>
    /// <remarks>
    /// 날짜·시각 칸은 너그럽게 받습니다(예: 내일, 12/24, 9, 930, 오후 3시). 규칙은 DateTimeInput 참고.
    /// 목록은 저장소가 바뀌거나 날짜를 옮길 때만 다시 읽습니다.
    /// 화면 구성을 바꾸는 동작(편집 열기·닫기, 종일 전환, 삭제 확인)은 DeferredActions 로 미뤄 다음 Layout 에 적용합니다.
    /// 한 이벤트 안에서 컨트롤 수가 바뀌면 IMGUI 가 레이아웃 오류를 내기 때문입니다.
    /// </remarks>
    public sealed class ScheduleTab
    {
        #region Static

        private static readonly int[] AlarmMinutes = { -1, 0, 5, 10, 30, 60 };

        #endregion

        #region Fields

        private readonly IScheduleRepository _repository;
        private readonly IClock _clock;
        private readonly DeferredActions _deferred = new DeferredActions();

        private DateTime _day;
        private IReadOnlyList<ScheduleEntry> _entries = Array.Empty<ScheduleEntry>();
        private bool _isDirty = true;
        private Vector2 _listScroll;
        private long _confirmDeleteId;

        //== 편집 칸. 편집 중이 아니면 _isEditing 이 false
        private bool _isEditing;
        private ScheduleEntry _editing;
        private string _title = string.Empty;
        private string _date = string.Empty;
        private string _start = string.Empty;
        private string _end = string.Empty;
        private bool _isAllDay;
        private int _alarmIndex;
        private string _memo = string.Empty;
        private string _errorKey;

        //== 알람 선택지 글. 언어가 바뀌면 다시 만든다
        private readonly string[] _alarmLabels = new string[AlarmMinutes.Length];
        private int _alarmLabelsVersion = -1;

        #endregion

        #region Initialization

        public ScheduleTab(IScheduleRepository repository, IClock clock)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _day = _clock.Now.Date;
            _repository.Changed += MarkDirty;
        }

        #endregion

        #region Public API

        public void Dispose()
        {
            _repository.Changed -= MarkDirty;
        }

        public void Draw(UiStyles styles)
        {
            _deferred.RunOnLayout();

            //== 목록 개수가 Layout 과 그리기 사이에 바뀌면 IMGUI 가 오류를 내므로 Layout 때만 다시 읽는다
            if (_isDirty && Event.current.type == EventType.Layout)
            {
                _entries = _repository.GetRange(_day, _day.AddDays(1));
                _isDirty = false;
            }

            DrawDayHeader(styles);
            GUILayout.Space(6f);

            if (_isEditing)
            {
                DrawEditor(styles);
                return;
            }

            DrawList(styles);
            GUILayout.Space(6f);
            if (UiControls.LayoutButton(Texts.Get("schedule.new_button"), styles.Button, GUILayout.Height(styles.Px(36f))))
            {
                _deferred.Add(() => BeginEdit(null));
            }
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

        private void DrawDayHeader(UiStyles styles)
        {
            GUILayout.BeginHorizontal();
            if (UiControls.LayoutButton("◀", styles.SecondaryButton, GUILayout.Width(styles.Px(40f))))
            {
                MoveDay(-1);
            }

            bool isToday = _day == _clock.Now.Date;
            string title = Texts.FormatDate(_day, "format.day_title") + (isToday ? "  · " + Texts.Get("common.today") : string.Empty);
            GUILayout.Label(title, styles.Title, GUILayout.ExpandWidth(true), GUILayout.Height(styles.Px(32f)));

            if (UiControls.LayoutButton("▶", styles.SecondaryButton, GUILayout.Width(styles.Px(40f))))
            {
                MoveDay(1);
            }

            if (isToday == false && UiControls.LayoutButton(Texts.Get("common.today"), styles.SecondaryButton))
            {
                _deferred.Add(() =>
                {
                    _day = _clock.Now.Date;
                    _isDirty = true;
                });
            }

            GUILayout.EndHorizontal();
        }

        private void DrawList(UiStyles styles)
        {
            _listScroll = GUILayout.BeginScrollView(_listScroll, GUILayout.ExpandHeight(true));
            if (_entries.Count == 0)
            {
                GUILayout.Label(Texts.Get("schedule.empty_day"), styles.MutedLabel);
            }

            float rowHeight = styles.Px(34f);
            for (int i = 0; i < _entries.Count; i++)
            {
                ScheduleEntry entry = _entries[i];
                GUILayout.BeginHorizontal();
                if (UiControls.LayoutButton(FormatRow(entry), styles.Row, GUILayout.ExpandWidth(true), GUILayout.Height(rowHeight)))
                {
                    _deferred.Add(() => BeginEdit(entry));
                }

                if (_confirmDeleteId == entry.Id)
                {
                    if (UiControls.LayoutButton(Texts.Get("common.delete"), styles.Button, GUILayout.Height(rowHeight)))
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

            GUILayout.EndScrollView();
        }

        private void DrawEditor(UiStyles styles)
        {
            GUILayout.Label(Texts.Get(_editing == null ? "schedule.edit.new" : "schedule.edit.existing"), styles.SectionHeader);
            float labelWidth = LabelWidth(styles);

            _title = LabeledField(styles, Texts.Get("schedule.field.title"), _title, labelWidth);
            _date = LabeledField(styles, Texts.Get("schedule.field.date"), _date, labelWidth);

            bool isAllDay = UiControls.LayoutSwitch(Texts.Get("schedule.field.all_day"), _isAllDay, styles);
            if (isAllDay != _isAllDay)
            {
                _deferred.Add(() => _isAllDay = isAllDay);
            }

            if (_isAllDay == false)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(Texts.Get("schedule.field.start"), styles.Label, GUILayout.Width(labelWidth));
                _start = GUILayout.TextField(_start, styles.TextField, GUILayout.Width(styles.Px(90f)));
                GUILayout.Space(styles.Px(8f));
                GUILayout.Label(Texts.Get("schedule.field.end"), styles.Label, GUILayout.ExpandWidth(false));
                _end = GUILayout.TextField(_end, styles.TextField, GUILayout.Width(styles.Px(90f)));
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }

            GUILayout.Label(Texts.Get("schedule.field.alarm"), styles.Label);
            int alarmIndex = GUILayout.SelectionGrid(_alarmIndex, GetAlarmLabels(), 3, styles.Tab);
            if (alarmIndex != _alarmIndex)
            {
                UiControls.RaiseClicked();
                _alarmIndex = alarmIndex;
            }

            GUILayout.Label(Texts.Get("schedule.field.memo"), styles.Label);
            _memo = GUILayout.TextArea(_memo, styles.TextArea, GUILayout.MinHeight(styles.Px(54f)));

            GUILayout.Label(Texts.Get("schedule.input_help"), styles.SmallLabel);
            GUILayout.Label(_errorKey != null ? Texts.Get(_errorKey) : string.Empty, styles.ErrorLabel);

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (UiControls.LayoutButton(Texts.Get("common.save"), styles.Button, GUILayout.Height(styles.Px(36f))))
            {
                _deferred.Add(Save);
            }

            if (UiControls.LayoutButton(Texts.Get("common.cancel"), styles.SecondaryButton, GUILayout.Height(styles.Px(36f))))
            {
                _deferred.Add(() =>
                {
                    _isEditing = false;
                    _errorKey = null;
                });
            }

            GUILayout.EndHorizontal();
        }

        private static string LabeledField(UiStyles styles, string label, string value, float labelWidth)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, styles.Label, GUILayout.Width(labelWidth));
            string result = GUILayout.TextField(value ?? string.Empty, styles.TextField, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            return result;
        }

        //== 언어마다 낱말 길이가 달라 가장 긴 칸 이름에 맞춘다
        private static float LabelWidth(UiStyles styles)
        {
            float width = styles.Px(48f);
            width = Mathf.Max(width, styles.Label.CalcSize(new GUIContent(Texts.Get("schedule.field.title"))).x);
            width = Mathf.Max(width, styles.Label.CalcSize(new GUIContent(Texts.Get("schedule.field.date"))).x);
            width = Mathf.Max(width, styles.Label.CalcSize(new GUIContent(Texts.Get("schedule.field.start"))).x);
            return width + styles.Px(4f);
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

        private static string FormatRow(ScheduleEntry entry)
        {
            string time = entry.IsAllDay ? Texts.Get("schedule.field.all_day") : $"{DateTimeInput.FormatTime(entry.StartAt)}–{DateTimeInput.FormatTime(entry.EndAt)}";
            string alarm = string.Empty;
            if (entry.HasAlarm)
            {
                alarm = "  · " + (entry.AlarmMinutesBefore == 0 ? Texts.Get("schedule.row.alarm_on_time") : Texts.Format("schedule.row.alarm_before", entry.AlarmMinutesBefore));
            }

            string google = entry.HasGoogleEvent && entry.NeedsGooglePush == false ? "  · " + Texts.Get("schedule.row.google") : string.Empty;
            string title = string.IsNullOrEmpty(entry.Title) ? Texts.Get("schedule.untitled") : entry.Title;
            return $"{time}  {title}{alarm}{google}";
        }

        #endregion

        #region Private Helpers - Edit

        private void BeginEdit(ScheduleEntry entry)
        {
            _isEditing = true;
            _errorKey = null;
            _confirmDeleteId = 0;
            _editing = entry;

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
                _memo = string.Empty;
                return;
            }

            _title = entry.Title ?? string.Empty;
            _date = DateTimeInput.FormatDate(entry.StartAt);
            _start = DateTimeInput.FormatTime(entry.StartAt);
            _end = DateTimeInput.FormatTime(entry.EndAt);
            _isAllDay = entry.IsAllDay;
            _alarmIndex = Math.Max(0, Array.IndexOf(AlarmMinutes, entry.AlarmMinutesBefore));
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

            ScheduleEntry entry = _editing != null ? _editing.Clone() : new ScheduleEntry();
            entry.Title = _title.Trim();
            entry.StartAt = startAt;
            entry.EndAt = endAt;
            entry.IsAllDay = _isAllDay;
            entry.AlarmMinutesBefore = AlarmMinutes[Mathf.Clamp(_alarmIndex, 0, AlarmMinutes.Length - 1)];
            entry.Memo = string.IsNullOrWhiteSpace(_memo) ? null : _memo;

            if (_repository.Upsert(entry) <= 0)
            {
                _errorKey = "schedule.error.save";
                return;
            }

            _isEditing = false;
            _errorKey = null;
            _day = date;
            _isDirty = true;
        }

        private void MoveDay(int delta)
        {
            _deferred.Add(() =>
            {
                _day = _day.AddDays(delta);
                _isDirty = true;
                _confirmDeleteId = 0;
            });
        }

        private void MarkDirty()
        {
            _isDirty = true;
        }

        #endregion
    }
}
