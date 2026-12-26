using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 일정 쓰기·고치기 화면. 제목, 날짜, 종일, 시작·끝 시각, 알람, 메모를 고르고 [저장]·[삭제]합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 고칠 때는 원래 일정을 복사해 고른 칸만 바꾸므로 반복·색·장소처럼 이 화면에 없는 값은 그대로 남습니다(반복 일정은 날짜를 바꾸면 반복 시작이 옮겨짐).
    /// 날짜는 "2026-12-26"·"12/26"·"내일"처럼, 시각은 "15:00"·"3시"처럼 데스크톱 일정 탭과 같은 규칙(DateTimeInput)으로 읽습니다.
    /// </para>
    /// <para>
    /// 저장은 SaveRequested 로 완성된 일정을 넘기고, 저장소가 거절하면 ShowError 로 알립니다. 삭제는 잘못 누르지 않게 4초 안에 한 번 더 눌러야 합니다.
    /// </para>
    /// </remarks>
    public sealed class ScheduleEditScreen
    {
        #region Constants

        private const float DeleteConfirmSeconds = 4f;

        private static readonly int[] AlarmChoices = { -1, 0, 5, 10, 30, 60, 1440, 10080 };

        #endregion

        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly Text _title;
        private InputField _titleField;
        private InputField _dateField;
        private InputField _startField;
        private InputField _endField;
        private InputField _memoField;
        private Button _allDayButton;
        private Button _alarmButton;
        private Button _sharedButton;
        private Button _deleteButton;
        private Text _error;
        private GameObject _timeRow;

        private ScheduleEntry _source;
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
            _title.font = MobileUi.Font;
            _title.text = Texts.Get(isNew ? "schedule.edit.new" : "schedule.edit.existing");
            MobileUi.Clear(_list);

            DateTime start = isNew ? day.Date.AddHours(Mathf.Clamp(DateTime.Now.Hour + 1, 9, 22)) : entry.StartAt;
            DateTime end = isNew ? start.AddHours(1) : entry.EndAt;
            _isAllDay = isNew == false && entry.IsAllDay;
            _alarmMinutes = isNew ? 10 : entry.AlarmMinutesBefore;
            _isShared = isNew == false && entry.IsShared;

            _titleField = AddField("schedule.field.title", isNew ? string.Empty : entry.Title, false);
            _dateField = AddField("schedule.field.date", DateTimeInput.FormatDate(start), false);

            _allDayButton = AddChoice("AllDay", ToggleAllDay);
            _timeRow = MobileUi.CreateRect("Times", _list).gameObject;
            HorizontalLayoutGroup times = _timeRow.AddComponent<HorizontalLayoutGroup>();
            times.spacing = MobileTheme.Gap;
            times.childControlWidth = true;
            times.childControlHeight = true;
            times.childForceExpandWidth = true;
            times.childForceExpandHeight = true;
            MobileUi.SetSize(_timeRow.transform, MobileTheme.RowHeight * 1.6f);
            _startField = AddFieldTo(_timeRow.transform, "schedule.field.start", DateTimeInput.FormatTime(start));
            _endField = AddFieldTo(_timeRow.transform, "schedule.field.end", DateTimeInput.FormatTime(end));

            _alarmButton = AddChoice("Alarm", CycleAlarm);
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

        //== 가로 줄 안의 [이름 / 입력 칸] 한 묶음
        private static InputField AddFieldTo(Transform row, string labelKey, string value)
        {
            RectTransform group = MobileUi.CreateRect("Group", row);
            VerticalLayoutGroup column = group.gameObject.AddComponent<VerticalLayoutGroup>();
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            Text label = MobileUi.CreateText("Label", group, Texts.Get(labelKey), MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.LowerLeft);
            MobileUi.SetSize(label, MobileTheme.SectionHeight * 0.6f);
            InputField field = MobileUi.CreateInputField("Field", group, string.Empty, MobileTheme.BodySize, false);
            field.text = value;
            MobileUi.SetSize(field, MobileTheme.RowHeight);
            return field;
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

            RefreshChoices();
        }

        //== 공유 캘린더는 PC 가 올린다(휴대폰은 켜고 끄기만 하고 동기화로 PC 에 전함)
        private void ToggleShared()
        {
            _isShared = _isShared == false;
            RefreshChoices();
        }

        private void CycleAlarm()
        {
            int index = Array.IndexOf(AlarmChoices, _alarmMinutes);
            _alarmMinutes = AlarmChoices[(index + 1) % AlarmChoices.Length];
            RefreshChoices();
        }

        private void RefreshChoices()
        {
            MobileUi.SetLabel(_allDayButton, Texts.Get("schedule.field.all_day") + " : " + Texts.Get(_isAllDay ? "common.on" : "common.off"));
            MobileUi.SetLabel(_alarmButton, Texts.Get("schedule.field.alarm") + " : " + FormatAlarm(_alarmMinutes));
            MobileUi.SetLabel(_sharedButton, Texts.Get("schedule.field.shared") + " : " + Texts.Get(_isShared ? "common.on" : "common.off"));
            _timeRow.SetActive(_isAllDay == false);
        }

        private void OnSave()
        {
            string title = _titleField.text.Trim();
            if (title.Length == 0)
            {
                ShowError(Texts.Get("schedule.error.title"));
                return;
            }

            DateTime today = DateTime.Now.Date;
            if (DateTimeInput.TryParseDate(_dateField.text, today, out DateTime date) == false)
            {
                ShowError(Texts.Get("schedule.error.date"));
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
                entry.StartAt = date.Date;
                entry.EndAt = date.Date.AddDays(1).AddMinutes(-1);
            }
            else
            {
                if (DateTimeInput.TryParseTime(_startField.text, out TimeSpan startTime) == false)
                {
                    ShowError(Texts.Get("schedule.error.start"));
                    return;
                }

                DateTime start = date.Date.Add(startTime);
                DateTime end;
                if (string.IsNullOrWhiteSpace(_endField.text))
                {
                    end = start.AddHours(1);
                }
                else if (DateTimeInput.TryParseTime(_endField.text, out TimeSpan endTime))
                {
                    end = date.Date.Add(endTime);
                    //== 끝이 시작보다 이르면 다음 날 새벽까지로 본다(23:00 ~ 01:00)
                    if (end <= start)
                    {
                        end = end.AddDays(1);
                    }
                }
                else
                {
                    ShowError(Texts.Get("schedule.error.end"));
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
