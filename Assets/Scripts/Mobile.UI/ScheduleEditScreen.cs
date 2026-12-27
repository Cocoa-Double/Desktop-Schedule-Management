using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 일정 쓰기·고치기 화면. 제목, 종일, 시작·끝(날짜와 시각), 알람, 공유, 메모를 고르고 [저장]·[삭제]합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 고칠 때는 원래 일정을 복사해 고른 칸만 바꾸므로 반복·색·장소처럼 이 화면에 없는 값은 그대로 남습니다(반복 일정은 날짜를 바꾸면 반복 시작이 옮겨짐).
    /// 시작·끝은 데스크톱 일정 탭처럼 [날짜 ▼][시각 ▼] 단추로 고릅니다(MobileDatePicker·MobileTimePicker). 시작 날짜를 옮기면 끝 날짜도 같은 날 수만큼 옮기고,
    /// 시작 시각을 바꾸면 길이를 유지한 채 끝을 옮깁니다(데스크톱 ScheduleTab.SetStartDate·SetStart 와 같음). 알람은 목록에서 고릅니다.
    /// </para>
    /// <para>
    /// 저장은 SaveRequested 로 완성된 일정을 넘기고, 저장소가 거절하면 ShowError 로 알립니다. 삭제는 잘못 누르지 않게 4초 안에 한 번 더 눌러야 합니다.
    /// </para>
    /// </remarks>
    public sealed class ScheduleEditScreen
    {
        #region Constants

        private const float DeleteConfirmSeconds = 4f;
        private const float TimeButtonWidth = 300f;

        private static readonly int[] AlarmChoices = { -1, 0, 5, 10, 30, 60, 1440, 10080 };

        #endregion

        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly Text _title;
        private readonly MobileDatePicker _datePicker;
        private readonly MobileTimePicker _timePicker;
        private readonly MobileChoicePicker _choicePicker;
        private InputField _titleField;
        private InputField _memoField;
        private Button _allDayButton;
        private Button _startDateButton;
        private Button _startTimeButton;
        private Button _endDateButton;
        private Button _endTimeButton;
        private Button _alarmButton;
        private Button _sharedButton;
        private Button _deleteButton;
        private Text _error;

        private ScheduleEntry _source;
        private DateTime _startDate;
        private DateTime _endDate;
        private TimeSpan _startTime;
        private TimeSpan _endTime;
        private bool _isAllDay;
        private bool _isShared;
        private int _alarmMinutes;
        private float _deleteArmedUntil = float.NegativeInfinity;

        #endregion

        #region Events

        /// <summary>[저장]. 고친 일정(새 일정이면 Id 0).</summary>
        public event Action<ScheduleEntry> SaveRequested;

        /// <summary>[삭제]를 두 번 눌렀습니다. 일정 Id.</summary>
        public event Action<long> DeleteRequested;

        /// <summary>[보내기]를 눌렀습니다(저장된 일정을 .ics 로 공유). 일정 Id.</summary>
        public event Action<long> SendRequested;

        public event Action Closed;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _root.gameObject.activeSelf; }
        }

        #endregion

        #region Initialization

        public ScheduleEditScreen(RectTransform parent)
        {
            _root = MobileUi.CreateRect("ScheduleEditScreen", parent);
            MobileUi.Stretch(_root);
            Image background = MobileUi.CreateImage("Background", _root, MobileTheme.Panel);
            MobileUi.Stretch(background.rectTransform);

            Image header = MobileUi.CreateHeader(_root);
            MobileUi.CreateHeaderButton(header.transform, "Back", "◀", Close);
            _title = MobileUi.CreateHeaderTitle(header.transform);

            _list = MobileUi.CreateScrollList("List", _root, out ScrollRect scroll);
            MobileUi.FillBelowHeader((RectTransform)scroll.transform);
            _datePicker = new MobileDatePicker(_root);
            _timePicker = new MobileTimePicker(_root);
            _choicePicker = new MobileChoicePicker(_root);
            _root.gameObject.SetActive(false);
        }

        #endregion

        #region Public API

        /// <param name="entry">고칠 일정. null 이면 새 일정.</param>
        /// <param name="day">새 일정의 날짜.</param>
        public void Open(ScheduleEntry entry, DateTime day)
        {
            _source = entry;
            _deleteArmedUntil = float.NegativeInfinity;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            Build(entry, day);
        }

        public void Close()
        {
            if (_root.gameObject.activeSelf == false)
            {
                return;
            }

            _datePicker.Close();
            _timePicker.Close();
            _choicePicker.Close();
            _root.gameObject.SetActive(false);
            Closed?.Invoke();
        }

        public void ShowError(string message)
        {
            if (_error != null)
            {
                _error.text = message ?? string.Empty;
                _error.color = MobileTheme.Error;
            }
        }

        #endregion

        #region Private Helpers

        private void Build(ScheduleEntry entry, DateTime day)
        {
            bool isNew = entry == null;
            MobileUi.ApplyFont(_title);
            _title.text = Texts.Get(isNew ? "schedule.edit.new" : "schedule.edit.existing");
            MobileUi.Clear(_list);

            DateTime start = isNew ? day.Date.AddHours(Mathf.Clamp(DateTime.Now.Hour + 1, 9, 22)) : entry.StartAt;
            DateTime end = isNew ? start.AddHours(1) : entry.EndAt;
            _isAllDay = isNew == false && entry.IsAllDay;
            _alarmMinutes = isNew ? 10 : entry.AlarmMinutesBefore;
            _isShared = isNew == false && entry.IsShared;
            _startDate = start.Date;
            _startTime = new TimeSpan(start.Hour, start.Minute, 0);
            if (_isAllDay)
            {
                //== 종일 일정의 끝은 마지막 날 23:59 또는 다음 날 0시로 저장돼 있다
                _endDate = end > start ? end.AddTicks(-1).Date : start.Date;
                _endTime = _startTime + TimeSpan.FromHours(1);
            }
            else
            {
                _endDate = end.Date;
                _endTime = new TimeSpan(end.Hour, end.Minute, 0);
            }

            _titleField = AddField("schedule.field.title", isNew ? string.Empty : entry.Title, false);
            _allDayButton = AddChoice("AllDay", ToggleAllDay);
            AddDateTimeRow("schedule.field.start", OpenStartDate, OpenStartTime, out _startDateButton, out _startTimeButton);
            AddDateTimeRow("schedule.field.end", OpenEndDate, OpenEndTime, out _endDateButton, out _endTimeButton);

            _alarmButton = AddChoice("Alarm", OpenAlarm);
            _sharedButton = AddChoice("Shared", ToggleShared);
            _memoField = AddField("schedule.field.memo", isNew ? string.Empty : entry.Memo ?? string.Empty, true);

            _error = MobileUi.CreateText("Error", _list, string.Empty, MobileTheme.SmallSize, MobileTheme.Error);
            MobileUi.SetSize(_error, MobileTheme.RowHeight * 0.6f);

            RectTransform buttons = MobileUi.CreateRect("Buttons", _list);
            HorizontalLayoutGroup row = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = MobileTheme.Gap;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;
            MobileUi.SetSize(buttons, MobileTheme.RowHeight);
            MobileUi.CreateButton("Cancel", buttons, Texts.Get("common.cancel"), MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, Close);
            if (isNew == false)
            {
                _deleteButton = MobileUi.CreateButton("Delete", buttons, Texts.Get("common.delete"), MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Error, OnDelete);
                if (SendRequested != null)
                {
                    long id = entry.Id;
                    MobileUi.CreateButton("Send", buttons, Texts.Get("schedule.send"), MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, () => SendRequested?.Invoke(id));
                }
            }

            MobileUi.CreateButton("Save", buttons, Texts.Get("common.save"), MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, OnSave);

            RefreshChoices();
        }

        private InputField AddField(string labelKey, string value, bool isMultiline)
        {
            Text label = MobileUi.CreateText("Label", _list, Texts.Get(labelKey), MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.LowerLeft);
            MobileUi.SetSize(label, MobileTheme.SectionHeight * 0.7f);
            InputField field = MobileUi.CreateInputField("Field", _list, string.Empty, MobileTheme.BodySize, false);
            field.text = value;
            if (isMultiline)
            {
                field.lineType = InputField.LineType.MultiLineNewline;
                field.textComponent.alignment = TextAnchor.UpperLeft;
                field.textComponent.horizontalOverflow = HorizontalWrapMode.Wrap;
                field.textComponent.rectTransform.offsetMin = new Vector2(field.textComponent.rectTransform.offsetMin.x, 16f);
                field.textComponent.rectTransform.offsetMax = new Vector2(field.textComponent.rectTransform.offsetMax.x, -16f);
                MobileUi.SetSize(field, MobileTheme.RowHeight * 2.4f);
            }
            else
            {
                MobileUi.SetSize(field, MobileTheme.RowHeight);
            }

            return field;
        }

        //== [이름] 아래 [날짜 ▼][시각 ▼] 한 줄(데스크톱 일정 탭의 시작·끝 줄과 같은 모양)
        private void AddDateTimeRow(string labelKey, Action openDate, Action openTime, out Button dateButton, out Button timeButton)
        {
            Text label = MobileUi.CreateText("Label", _list, Texts.Get(labelKey), MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.LowerLeft);
            MobileUi.SetSize(label, MobileTheme.SectionHeight * 0.7f);
            RectTransform row = MobileUi.CreateRect("DateTime", _list);
            HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = MobileTheme.Gap;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            MobileUi.SetSize(row, MobileTheme.RowHeight);
            dateButton = CreateDropdown(row, "Date", openDate);
            MobileUi.SetSize(dateButton, MobileTheme.RowHeight);
            timeButton = CreateDropdown(row, "Time", openTime);
            MobileUi.SetSize(timeButton, MobileTheme.RowHeight, TimeButtonWidth);
        }

        //== 흰 칸에 왼쪽 글, 오른쪽 ▼(눌러서 고르는 칸)
        private static Button CreateDropdown(Transform parent, string name, Action onClick)
        {
            Button button = MobileUi.CreateButton(name, parent, string.Empty, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, onClick);
            Text label = button.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(MobileTheme.Padding * 0.6f, 0f);
            label.rectTransform.offsetMax = new Vector2(-MobileTheme.Padding * 1.4f, 0f);
            Text arrow = MobileUi.CreateText("Arrow", button.transform, "▼", MobileTheme.SmallSize - 8, MobileTheme.InkMuted, TextAnchor.MiddleRight);
            MobileUi.Stretch(arrow.rectTransform);
            arrow.rectTransform.offsetMax = new Vector2(-MobileTheme.Padding * 0.5f, 0f);
            return button;
        }

        private void OpenStartDate()
        {
            _datePicker.Open(_startDate, SetStartDate);
        }

        private void OpenEndDate()
        {
            _datePicker.Open(_endDate, date =>
            {
                _endDate = date;
                RefreshChoices();
            });
        }

        private void OpenStartTime()
        {
            _timePicker.Open(_startTime, SetStartTime);
        }

        private void OpenEndTime()
        {
            _timePicker.Open(_endTime, time =>
            {
                _endTime = time;
                //== 같은 날 끝이 시작보다 이르면 다음 날 새벽까지로 본다(23:00 ~ 01:00)
                if (_endDate == _startDate && _endTime <= _startTime)
                {
                    _endDate = _startDate.AddDays(1);
                }

                RefreshChoices();
            });
        }

        //== 끝 날짜도 같은 날 수만큼 옮긴다(시작보다 앞서지 않게)
        private void SetStartDate(DateTime date)
        {
            int shift = (date.Date - _startDate).Days;
            _startDate = date.Date;
            DateTime newEnd = _endDate.AddDays(shift);
            _endDate = newEnd < _startDate ? _startDate : newEnd;
            RefreshChoices();
        }

        //== 길이를 유지한 채 끝을 옮긴다
        private void SetStartTime(TimeSpan time)
        {
            DateTime oldStart = _startDate + _startTime;
            DateTime oldEnd = _endDate + _endTime;
            TimeSpan duration = oldEnd > oldStart ? oldEnd - oldStart : TimeSpan.FromHours(1);
            DateTime newStart = _startDate + time;
            DateTime newEnd = newStart + duration;
            _startTime = time;
            _endDate = newEnd.Date;
            _endTime = newEnd.TimeOfDay;
            RefreshChoices();
        }

        private void OpenAlarm()
        {
            string[] labels = new string[AlarmChoices.Length];
            for (int i = 0; i < AlarmChoices.Length; i++)
            {
                labels[i] = FormatAlarm(AlarmChoices[i]);
            }

            _choicePicker.Open(Texts.Get("schedule.field.alarm"), labels, Array.IndexOf(AlarmChoices, _alarmMinutes), index =>
            {
                _alarmMinutes = AlarmChoices[index];
                RefreshChoices();
            });
        }

        private Button AddChoice(string name, Action onClick)
        {
            Button button = MobileUi.CreateButton(name, _list, string.Empty, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, onClick);
            Text label = button.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(MobileTheme.Padding * 0.6f, 0f);
            MobileUi.SetSize(button, MobileTheme.RowHeight);
            return button;
        }

        private void ToggleAllDay()
        {
            _isAllDay = _isAllDay == false;
            if (_isAllDay && _alarmMinutes > 0 && _alarmMinutes < 1440)
            {
                _alarmMinutes = -1;
            }

            //== 시각을 다시 쓰게 되면 끝이 시작보다 늦도록 맞춘다
            if (_isAllDay == false && _endDate + _endTime <= _startDate + _startTime)
            {
                DateTime end = _startDate + _startTime + TimeSpan.FromHours(1);
                _endDate = end.Date;
                _endTime = end.TimeOfDay;
            }

            RefreshChoices();
        }

        //== 공유 캘린더는 PC 가 올린다(휴대폰은 켜고 끄기만 하고 동기화로 PC 에 전함)
        private void ToggleShared()
        {
            _isShared = _isShared == false;
            RefreshChoices();
        }

        private void RefreshChoices()
        {
            MobileUi.SetLabel(_allDayButton, Texts.Get("schedule.field.all_day") + " : " + Texts.Get(_isAllDay ? "common.on" : "common.off"));
            MobileUi.SetLabel(_alarmButton, Texts.Get("schedule.field.alarm") + " : " + FormatAlarm(_alarmMinutes));
            MobileUi.SetLabel(_sharedButton, Texts.Get("schedule.field.shared") + " : " + Texts.Get(_isShared ? "common.on" : "common.off"));
            MobileUi.SetLabel(_startDateButton, Texts.FormatDate(_startDate, "format.picker_date"));
            MobileUi.SetLabel(_endDateButton, Texts.FormatDate(_endDate, "format.picker_date"));
            MobileUi.SetLabel(_startTimeButton, DateTimeInput.FormatTime(_startDate + _startTime));
            MobileUi.SetLabel(_endTimeButton, DateTimeInput.FormatTime(_endDate + _endTime));
            _startTimeButton.gameObject.SetActive(_isAllDay == false);
            _endTimeButton.gameObject.SetActive(_isAllDay == false);
        }

        private void OnSave()
        {
            string title = _titleField.text.Trim();
            if (title.Length == 0)
            {
                ShowError(Texts.Get("schedule.error.title"));
                return;
            }

            ScheduleEntry entry = _source != null ? _source.Clone() : new ScheduleEntry();
            entry.Title = title;
            entry.IsAllDay = _isAllDay;
            entry.AlarmMinutesBefore = _alarmMinutes;
            entry.IsShared = _isShared;
            string memo = _memoField.text.Trim();
            entry.Memo = memo.Length > 0 ? memo : null;
            if (_isAllDay)
            {
                if (_endDate < _startDate)
                {
                    ShowError(Texts.Get("schedule.error.end_before_start"));
                    return;
                }

                entry.StartAt = _startDate;
                entry.EndAt = _endDate.AddDays(1).AddMinutes(-1);
            }
            else
            {
                DateTime start = _startDate + _startTime;
                DateTime end = _endDate + _endTime;
                if (end <= start)
                {
                    ShowError(Texts.Get("schedule.error.end_before_start"));
                    return;
                }

                entry.StartAt = start;
                entry.EndAt = end;
            }

            ShowError(string.Empty);
            SaveRequested?.Invoke(entry);
        }

        private void OnDelete()
        {
            if (_source == null)
            {
                return;
            }

            if (Time.unscaledTime > _deleteArmedUntil)
            {
                _deleteArmedUntil = Time.unscaledTime + DeleteConfirmSeconds;
                ShowError(Texts.Get(_source.IsRepeating ? "schedule.delete_confirm_series" : "schedule.delete_confirm"));
                MobileUi.SetLabel(_deleteButton, Texts.Get("common.delete") + "?");
                return;
            }

            DeleteRequested?.Invoke(_source.Id);
        }

        private static string FormatAlarm(int minutes)
        {
            if (minutes < 0)
            {
                return Texts.Get("schedule.alarm.none");
            }

            if (minutes == 0)
            {
                return Texts.Get("schedule.alarm.on_time");
            }

            if (minutes % 10080 == 0)
            {
                return Texts.Format("schedule.alarm.weeks_before", minutes / 10080);
            }

            if (minutes % 1440 == 0)
            {
                return Texts.Format("schedule.alarm.days_before", minutes / 1440);
            }

            if (minutes % 60 == 0)
            {
                return Texts.Format("schedule.alarm.hours_before", minutes / 60);
            }

            return Texts.Format("schedule.alarm.minutes_before", minutes);
        }

        #endregion
    }
}
