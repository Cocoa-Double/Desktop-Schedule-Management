using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Todo;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 할 일 고치기 판(아래에서 올라옴): 글, 기한 날짜·시각, [삭제]·[저장]. 할 일 줄의 글 부분이나 찾기 결과를 누르면 엽니다.
    /// </summary>
    /// <remarks>
    /// 원래 할 일을 복사해 글과 기한만 바꾸므로 시작 날짜·메모·완료 표시는 그대로 남습니다(데스크톱 할 일 탭에서 고친 것과 같음).
    /// 기한 시각은 날짜가 있을 때만 정할 수 있고, 날짜를 비우면 시각도 지워집니다. 삭제는 잘못 누르지 않게 4초 안에 한 번 더 눌러야 합니다.
    /// 칸은 처음 한 번만 만들고 열 때·고를 때 글만 바꿉니다.
    /// </remarks>
    public sealed class MobileTodoSheet : MobileSheet
    {
        #region Constants

        private const float RemoveWidth = 120f;

        #endregion

        #region Fields

        private readonly Text _caption;
        private readonly InputField _textField;
        private readonly Text _dueLabel;
        private readonly Button _dueButton;
        private readonly Button _dueClear;
        private readonly GameObject _timeRow;
        private readonly Text _timeLabel;
        private readonly Button _timeButton;
        private readonly Button _timeClear;
        private readonly Text _error;
        private readonly Button _deleteButton;
        private readonly Button _saveButton;
        private readonly MobileDatePicker _datePicker;
        private readonly MobileTimePicker _timePicker;
        private readonly MobileDeleteGuard _deleteGuard = new MobileDeleteGuard();

        private TodoEntry _source;
        private DateTime? _due;
        private TimeSpan? _dueTime;

        #endregion

        #region Events

        /// <summary>[저장]. 고친 할 일.</summary>
        public event Action<TodoEntry> SaveRequested;

        /// <summary>[삭제]를 두 번 눌렀습니다. 할 일 Id.</summary>
        public event Action<long> DeleteRequested;

        #endregion

        #region Initialization

        public MobileTodoSheet(RectTransform parent) : base("TodoSheet", parent)
        {
            _caption = MobileUi.CreateText("Caption", Content, string.Empty, MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.LowerLeft);
            MobileUi.SetBold(_caption);
            MobileUi.SetSize(_caption, MobileTheme.SectionHeight * 0.8f);

            _textField = MobileUi.CreateInputField("Text", Content, string.Empty, MobileTheme.BodySize, false);
            MobileUi.SetSize(_textField, MobileTheme.RowHeight);

            RectTransform dueRow = MobileUi.CreateLabeledRow("Due", Content, string.Empty, MobileTheme.RowHeight, out _dueLabel);
            _dueButton = MobileUi.CreateDropdownButton(dueRow, string.Empty, OpenDate);
            _dueClear = MobileUi.CreateRemoveButton(dueRow, RemoveWidth, () =>
            {
                _due = null;
                _dueTime = null;
                Refresh();
            });

            RectTransform timeRow = MobileUi.CreateLabeledRow("Time", Content, string.Empty, MobileTheme.RowHeight, out _timeLabel);
            _timeRow = timeRow.gameObject;
            _timeButton = MobileUi.CreateDropdownButton(timeRow, string.Empty, OpenTime);
            _timeClear = MobileUi.CreateRemoveButton(timeRow, RemoveWidth, () =>
            {
                _dueTime = null;
                Refresh();
            });

            _error = MobileUi.CreateText("Error", Content, string.Empty, MobileTheme.SmallSize, MobileTheme.Error, TextAnchor.MiddleLeft);
            MobileUi.SetWrapped(_error, MobileTheme.RowHeight * 0.5f);

            RectTransform buttons = MobileUi.CreateEvenRow("Buttons", Content, MobileTheme.RowHeight, MobileTheme.Gap);
            _deleteButton = MobileUi.CreateButton("Delete", buttons, string.Empty, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Error, OnDelete);
            _saveButton = MobileUi.CreateButton("Save", buttons, string.Empty, MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, OnSave);
            MobileUi.SetBold(_saveButton.GetComponentInChildren<Text>());

            _datePicker = new MobileDatePicker(parent);
            _timePicker = new MobileTimePicker(parent);
        }

        #endregion

        #region Public API

        public void Open(TodoEntry todo)
        {
            if (todo == null)
            {
                return;
            }

            _source = todo;
            _due = todo.Due;
            _dueTime = todo.DueTime;
            _deleteGuard.Reset();
            MobileUi.ApplyFont(_caption);
            _caption.text = Texts.Get("mobile.todo.edit_title");
            MobileUi.ApplyFont(_textField.textComponent);
            _textField.text = todo.Text ?? string.Empty;
            MobileUi.SetLabel(_deleteButton, Texts.Get("common.delete"));
            MobileUi.SetLabel(_saveButton, Texts.Get("common.save"));
            ShowError(string.Empty);
            Refresh();
            Show();
        }

        #endregion

        #region Private Helpers

        private void Refresh()
        {
            MobileUi.ApplyFont(_dueLabel);
            _dueLabel.text = Texts.Get("todo.field.due");
            MobileUi.ApplyFont(_timeLabel);
            _timeLabel.text = Texts.Get("picker.time");

            //== 이름 열은 두 이름 중 긴 쪽에 맞춘다(긴 언어에서 글자 단위로 꺾이지 않게)
            float labelWidth = MobileUi.MeasureLabelColumn(_dueLabel, _dueLabel.text, _timeLabel.text);
            MobileUi.SetLabelWidth(_dueLabel, labelWidth);
            MobileUi.SetLabelWidth(_timeLabel, labelWidth);

            MobileUi.SetLabel(_dueButton, _due.HasValue ? FormatDue(_due.Value, labelWidth) : Texts.Get("todo.field.due_none"));
            _dueClear.gameObject.SetActive(_due.HasValue);

            //== 시각은 날짜가 있을 때만
            _timeRow.SetActive(_due.HasValue);
            string time = _due.HasValue && _dueTime.HasValue ? DateTimeInput.FormatTime(_due.Value + _dueTime.Value) : "-";
            MobileUi.SetLabel(_timeButton, time);
            _timeClear.gameObject.SetActive(_dueTime.HasValue);
        }

        //== 연도까지 든 날짜가 칸을 넘으면(좁은 화면·긴 언어) 연도 없는 날짜. 칸 너비 = 판 - 안쪽 여백 - 이름 열 - [×] - 사이 여백
        private string FormatDue(DateTime due, float labelWidth)
        {
            RectOffset padding = Content.GetComponent<VerticalLayoutGroup>().padding;
            float width = Content.rect.width - padding.horizontal - labelWidth - RemoveWidth - MobileTheme.Gap * 2f - MobileUi.DropdownTextInset;
            return MobileUi.PickFitting(_dueLabel, width, Texts.FormatDate(due, "format.picker_date"), Texts.FormatDate(due, "format.day_title"));
        }

        private void OpenDate()
        {
            _datePicker.Open(_due ?? DateTime.Today, date =>
            {
                _due = date.Date;
                Refresh();
            });
        }

        private void OpenTime()
        {
            _timePicker.Open(_dueTime ?? new TimeSpan(Mathf.Clamp(DateTime.Now.Hour + 1, 9, 22), 0, 0), time =>
            {
                _dueTime = time;
                Refresh();
            });
        }

        private void ShowError(string message)
        {
            string text = message ?? string.Empty;
            MobileUi.ApplyFont(_error);
            _error.text = text;
            _error.gameObject.SetActive(text.Length > 0);
        }

        private void OnSave()
        {
            string text = _textField.text;
            if (_source == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                ShowError(Texts.Get("todo.error.empty"));
                return;
            }

            TodoEntry todo = _source.Clone();
            todo.Text = text.Trim();
            todo.SetDue(_due, _due.HasValue ? _dueTime : null);
            Close();
            SaveRequested?.Invoke(todo);
        }

        private void OnDelete()
        {
            if (_source == null)
            {
                return;
            }

            if (_deleteGuard.Press() == false)
            {
                MobileUi.SetLabel(_deleteButton, Texts.Get("memo.delete_confirm") + "?");
                return;
            }

            long id = _source.Id;
            Close();
            DeleteRequested?.Invoke(id);
        }

        #endregion
    }
}
