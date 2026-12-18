using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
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

        private static readonly string[] AlarmLabels = { "없음", "정각", "5분 전", "10분 전", "30분 전", "1시간 전" };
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
        private string _error;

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

        public void Draw(DashboardStyles styles)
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
            if (GUILayout.Button("+ 새 일정", styles.Button))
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

        private void DrawDayHeader(DashboardStyles styles)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◀", styles.Button, GUILayout.Width(40f)))
            {
                MoveDay(-1);
            }

            bool isToday = _day == _clock.Now.Date;
            GUILayout.Label(DateTimeInput.FormatDayTitle(_day) + (isToday ? "  오늘" : string.Empty), styles.Title, GUILayout.ExpandWidth(true));

            if (GUILayout.Button("▶", styles.Button, GUILayout.Width(40f)))
            {
                MoveDay(1);
            }

            if (isToday == false && GUILayout.Button("오늘", styles.Button, GUILayout.Width(56f)))
            {
                _deferred.Add(() =>
                {
                    _day = _clock.Now.Date;
                    _isDirty = true;
                });
            }

            GUILayout.EndHorizontal();
        }

        private void DrawList(DashboardStyles styles)
        {
            _listScroll = GUILayout.BeginScrollView(_listScroll, GUILayout.ExpandHeight(true));
            if (_entries.Count == 0)
            {
                GUILayout.Label("이 날은 일정이 없어요.", styles.MutedLabel);
            }

            for (int i = 0; i < _entries.Count; i++)
            {
                ScheduleEntry entry = _entries[i];
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(FormatRow(entry), styles.Row, GUILayout.ExpandWidth(true)))
                {
                    _deferred.Add(() => BeginEdit(entry));
                }

                if (_confirmDeleteId == entry.Id)
                {
                    if (GUILayout.Button("삭제", styles.SmallButton, GUILayout.Width(48f)))
                    {
                        _deferred.Add(() =>
                        {
                            _repository.Remove(entry.Id);
                            _confirmDeleteId = 0;
                        });
                    }

                    if (GUILayout.Button("취소", styles.SmallButton, GUILayout.Width(48f)))
                    {
                        _deferred.Add(() => _confirmDeleteId = 0);
                    }
                }
                else if (GUILayout.Button("×", styles.SmallButton, GUILayout.Width(30f)))
                {
                    _deferred.Add(() => _confirmDeleteId = entry.Id);
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();
        }

        private void DrawEditor(DashboardStyles styles)
        {
            GUILayout.Label(_editing == null ? "새 일정" : "일정 수정", styles.Label);

            _title = LabeledField(styles, "제목", _title);
            _date = LabeledField(styles, "날짜", _date);

            bool isAllDay = GUILayout.Toggle(_isAllDay, " 종일", styles.Toggle);
            if (isAllDay != _isAllDay)
            {
                _deferred.Add(() => _isAllDay = isAllDay);
            }
            if (_isAllDay == false)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("시작", styles.Label, GUILayout.Width(48f));
                _start = GUILayout.TextField(_start, styles.TextField, GUILayout.Width(90f));
                GUILayout.Label("끝", styles.Label, GUILayout.Width(24f));
                _end = GUILayout.TextField(_end, styles.TextField, GUILayout.Width(90f));
                GUILayout.EndHorizontal();
            }

            GUILayout.Label("알람", styles.Label);
            _alarmIndex = GUILayout.SelectionGrid(_alarmIndex, AlarmLabels, 3, styles.SmallButton);

            GUILayout.Label("메모", styles.Label);
            _memo = GUILayout.TextArea(_memo, styles.TextArea, GUILayout.MinHeight(54f));

            GUILayout.Label("날짜: 2026-12-24, 12/24, 내일 · 시각: 9, 930, 14:30, 오후 3시", styles.MutedLabel);
            GUILayout.Label(_error ?? string.Empty, styles.ErrorLabel);

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("저장", styles.Button))
            {
                _deferred.Add(Save);
            }

            if (GUILayout.Button("취소", styles.Button))
            {
                _deferred.Add(() =>
                {
                    _isEditing = false;
                    _error = null;
                });
            }

            GUILayout.EndHorizontal();
        }

        private static string LabeledField(DashboardStyles styles, string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, styles.Label, GUILayout.Width(48f));
            string result = GUILayout.TextField(value ?? string.Empty, styles.TextField, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            return result;
        }

        private static string FormatRow(ScheduleEntry entry)
        {
            string time = entry.IsAllDay ? "종일" : $"{DateTimeInput.FormatTime(entry.StartAt)}–{DateTimeInput.FormatTime(entry.EndAt)}";
            string alarm = entry.HasAlarm ? (entry.AlarmMinutesBefore == 0 ? "  · 알림 정각" : $"  · 알림 {entry.AlarmMinutesBefore}분 전") : string.Empty;
            string google = entry.HasGoogleEvent && entry.NeedsGooglePush == false ? "  · 구글" : string.Empty;
            string title = string.IsNullOrEmpty(entry.Title) ? "(제목 없음)" : entry.Title;
            return $"{time}  {title}{alarm}{google}";
        }

        #endregion

        #region Private Helpers - Edit

        private void BeginEdit(ScheduleEntry entry)
        {
            _isEditing = true;
            _error = null;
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
                _error = "제목을 입력하세요.";
                return;
            }

            if (DateTimeInput.TryParseDate(_date, _clock.Now, out DateTime date) == false)
            {
                _error = "날짜를 알아볼 수 없어요.";
                return;
            }

            DateTime startAt = date;
            DateTime endAt = date.AddDays(1).AddMinutes(-1);
            if (_isAllDay == false)
            {
                if (DateTimeInput.TryParseTime(_start, out TimeSpan startTime) == false)
                {
                    _error = "시작 시각을 알아볼 수 없어요.";
                    return;
                }

                if (DateTimeInput.TryParseTime(_end, out TimeSpan endTime) == false)
                {
                    _error = "끝 시각을 알아볼 수 없어요.";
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
                _error = "저장하지 못했어요. 일정 파일을 읽지 못한 상태일 수 있어요.";
                return;
            }

            _isEditing = false;
            _error = null;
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
