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

        private const float DeleteConfirmSeconds = 4f;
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

        private TodoEntry _source;
        private DateTime? _due;
        private TimeSpan? _dueTime;
        private float _deleteArmedUntil = float.NegativeInfinity;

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

            RectTransform dueRow = CreateFieldRow("Due", out _dueLabel);
            _dueButton = CreateDropdown(dueRow, OpenDate);
            _dueClear = CreateRemove(dueRow, () =>
            {
                _due = null;
                _dueTime = null;
                Refresh();
            });

            RectTransform timeRow = CreateFieldRow("Time", out _timeLabel);
            _timeRow = timeRow.gameObject;
            _timeButton = CreateDropdown(timeRow, OpenTime);
            _timeClear = CreateRemove(timeRow, () =>
            {
                _dueTime = null;
                Refresh();
            });

            _error = MobileUi.CreateText("Error", Content, string.Empty, MobileTheme.SmallSize, MobileTheme.Error, TextAnchor.MiddleLeft);
            MobileUi.SetSize(_error, MobileTheme.RowHeight * 0.5f);

            RectTransform buttons = CreateRow("Buttons", Content, MobileTheme.RowHeight, MobileTheme.Gap);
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
            _deleteArmedUntil = float.NegativeInfinity;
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

        //== [이름][내용 ▼][×] 한 줄
        private RectTransform CreateFieldRow(string name, out Text label)
        {
            RectTransform row = MobileUi.CreateRect(name, Content);
            HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = MobileTheme.Gap;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            MobileUi.SetSize(row, MobileTheme.RowHeight);
            label = MobileUi.CreateText("Label", row, string.Empty, MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.MiddleLeft);
            LayoutElement element = label.gameObject.AddComponent<LayoutElement>();
            element.minWidth = MobileTheme.LabelWidth;
            element.preferredWidth = MobileTheme.LabelWidth;
            element.flexibleWidth = 0f;
            return row;
        }

        private static Button CreateDropdown(Transform row, Action onClick)
        {
            Button button = MobileUi.CreateButton("Dropdown", row, string.Empty, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, onClick);
            MobileSkin.Apply(button.image, MobileTheme.Field, MobileTheme.FieldBorder, MobileTheme.SmallRadius, MobileTheme.Line);
            Text text = button.GetComponentInChildren<Text>();
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.rectTransform.offsetMin = new Vector2(28f, 0f);
            text.rectTransform.offsetMax = new Vector2(-60f, 0f);
            Image arrow = MobileUi.CreateIcon(button.transform, MobileIcon.ChevronDown, MobileTheme.InkMuted, 36f);
            RectTransform arrowRect = arrow.rectTransform;
            arrowRect.anchorMin = new Vector2(1f, 0.5f);
            arrowRect.anchorMax = new Vector2(1f, 0.5f);
            arrowRect.pivot = new Vector2(1f, 0.5f);
            arrowRect.anchoredPosition = new Vector2(-20f, 0f);
            LayoutElement element = button.gameObject.AddComponent<LayoutElement>();
            element.flexibleWidth = 1f;
            element.minWidth = 0f;
            return button;
        }

        private static Button CreateRemove(Transform row, Action onClick)
        {
            Button remove = MobileUi.CreateButton("Remove", row, string.Empty, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.InkMuted, onClick);
            MobileUi.CreateIcon(remove.transform, MobileIcon.Close, MobileTheme.InkMuted, 48f);
            LayoutElement element = remove.gameObject.AddComponent<LayoutElement>();
            element.minWidth = RemoveWidth;
            element.preferredWidth = RemoveWidth;
            element.flexibleWidth = 0f;
            return remove;
        }

        private void Refresh()
        {
            MobileUi.ApplyFont(_dueLabel);
            _dueLabel.text = Texts.Get("todo.field.due");
            MobileUi.SetLabel(_dueButton, _due.HasValue ? Texts.FormatDate(_due.Value, "format.picker_date") : Texts.Get("todo.field.due_none"));
            _dueClear.gameObject.SetActive(_due.HasValue);

            //== 시각은 날짜가 있을 때만
            _timeRow.SetActive(_due.HasValue);
            MobileUi.ApplyFont(_timeLabel);
            _timeLabel.text = Texts.Get("picker.time");
            string time = _due.HasValue && _dueTime.HasValue ? DateTimeInput.FormatTime(_due.Value + _dueTime.Value) : "-";
            MobileUi.SetLabel(_timeButton, time);
            _timeClear.gameObject.SetActive(_dueTime.HasValue);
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

            if (Time.unscaledTime > _deleteArmedUntil)
            {
                _deleteArmedUntil = Time.unscaledTime + DeleteConfirmSeconds;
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
