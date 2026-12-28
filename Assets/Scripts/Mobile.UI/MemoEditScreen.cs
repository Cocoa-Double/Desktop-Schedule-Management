using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 메모 쓰기·고치기 화면. 본문(여러 줄), 태그, 고정을 고르고 [저장]·[삭제]합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 고칠 때는 원래 메모를 복사해 바꾸므로 만든 시각·전역 ID 는 그대로 남습니다. 태그 칸은 데스크톱과 같은 규칙(MemoTags.ParseInput: "업무, 급함"·"#업무 #급함")이고,
    /// 본문의 #해시태그는 따로 적지 않아도 태그로 잡힙니다(안내 글).
    /// </para>
    /// <para>
    /// 저장은 SaveRequested 로 넘기고, 저장소가 거절하면 ShowError 로 알립니다. 삭제는 잘못 누르지 않게 4초 안에 한 번 더 눌러야 합니다.
    /// </para>
    /// </remarks>
    public sealed class MemoEditScreen
    {
        #region Constants

        private const float DeleteConfirmSeconds = 4f;

        #endregion

        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly Text _title;
        private InputField _textField;
        private InputField _tagsField;
        private Button _pinButton;
        private Button _deleteButton;
        private Text _error;

        private MemoEntry _source;
        private bool _isPinned;
        private float _deleteArmedUntil = float.NegativeInfinity;

        #endregion

        #region Events

        /// <summary>[저장]. 고친 메모(새 메모면 Id 0).</summary>
        public event Action<MemoEntry> SaveRequested;

        /// <summary>[삭제]를 두 번 눌렀습니다. 메모 Id.</summary>
        public event Action<long> DeleteRequested;

        public event Action Closed;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _root.gameObject.activeSelf; }
        }

        #endregion

        #region Initialization

        public MemoEditScreen(RectTransform parent)
        {
            _root = MobileUi.CreateRect("MemoEditScreen", parent);
            MobileUi.Stretch(_root);
            Image background = MobileUi.CreateImage("Background", _root, MobileTheme.Panel);
            MobileUi.Stretch(background.rectTransform);

            Image header = MobileUi.CreateHeader(_root);
            MobileUi.CreateHeaderIconButton(header.transform, "Back", MobileIcon.ChevronLeft, Close);
            _title = MobileUi.CreateHeaderTitle(header.transform);

            _list = MobileUi.CreateScrollList("List", _root, out ScrollRect scroll);
            MobileUi.FillBelowHeader((RectTransform)scroll.transform);
            _root.gameObject.SetActive(false);
        }

        #endregion

        #region Public API

        /// <param name="memo">고칠 메모. null 이면 새 메모.</param>
        public void Open(MemoEntry memo)
        {
            _source = memo;
            _deleteArmedUntil = float.NegativeInfinity;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            Build(memo);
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

        private void Build(MemoEntry memo)
        {
            bool isNew = memo == null;
            MobileUi.ApplyFont(_title);
            _title.text = Texts.Get(isNew ? "memo.edit.new" : "memo.edit.existing");
            _isPinned = isNew == false && memo.IsPinned;
            MobileUi.Clear(_list);

            _textField = MobileUi.CreateInputField("Text", _list, string.Empty, MobileTheme.BodySize, false);
            _textField.text = isNew ? string.Empty : memo.Text ?? string.Empty;
            _textField.lineType = InputField.LineType.MultiLineNewline;
            Text body = _textField.textComponent;
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.rectTransform.offsetMin = new Vector2(body.rectTransform.offsetMin.x, 20f);
            body.rectTransform.offsetMax = new Vector2(body.rectTransform.offsetMax.x, -20f);
            MobileUi.SetSize(_textField, MobileTheme.RowHeight * 6f);

            Text hint = MobileUi.CreateText("Hint", _list, Texts.Get("memo.hashtag_hint"), MobileTheme.SmallSize, MobileTheme.InkMuted);
            MobileUi.SetSize(hint, MobileTheme.RowHeight * 0.8f);

            Text tagsLabel = MobileUi.CreateText("TagsLabel", _list, Texts.Get("memo.field.tags"), MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.LowerLeft);
            MobileUi.SetSize(tagsLabel, MobileTheme.SectionHeight * 0.7f);
            _tagsField = MobileUi.CreateInputField("Tags", _list, string.Empty, MobileTheme.BodySize, false);
            _tagsField.text = isNew ? string.Empty : MemoTags.Format(memo.Tags);
            MobileUi.SetSize(_tagsField, MobileTheme.RowHeight);

            _pinButton = MobileUi.CreateButton("Pin", _list, string.Empty, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, TogglePin);
            Text pinLabel = _pinButton.GetComponentInChildren<Text>();
            pinLabel.alignment = TextAnchor.MiddleLeft;
            pinLabel.rectTransform.offsetMin = new Vector2(MobileTheme.Padding * 0.6f, 0f);
            MobileUi.SetSize(_pinButton, MobileTheme.RowHeight);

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
            _deleteButton = null;
            if (isNew == false)
            {
                _deleteButton = MobileUi.CreateButton("Delete", buttons, Texts.Get("common.delete"), MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Error, OnDelete);
            }

            MobileUi.CreateButton("Save", buttons, Texts.Get("common.save"), MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, OnSave);
            RefreshPin();
        }

        private void TogglePin()
        {
            _isPinned = _isPinned == false;
            RefreshPin();
        }

        private void RefreshPin()
        {
            MobileUi.SetLabel(_pinButton, Texts.Get("memo.field.pin") + " : " + Texts.Get(_isPinned ? "common.on" : "common.off"));
        }

        private void OnSave()
        {
            string text = _textField.text;
            if (string.IsNullOrWhiteSpace(text))
            {
                ShowError(Texts.Get("memo.error.empty"));
                return;
            }

            MemoEntry memo = _source != null ? _source.Clone() : new MemoEntry();
            memo.Text = text.TrimEnd();
            memo.Tags = MemoTags.ParseInput(_tagsField.text);
            memo.IsPinned = _isPinned;
            SaveRequested?.Invoke(memo);
        }

        private void OnDelete()
        {
            if (_source == null || _deleteButton == null)
            {
                return;
            }

            if (Time.unscaledTime > _deleteArmedUntil)
            {
                _deleteArmedUntil = Time.unscaledTime + DeleteConfirmSeconds;
                MobileUi.SetLabel(_deleteButton, Texts.Get("memo.delete_confirm") + "?");
                return;
            }

            DeleteRequested?.Invoke(_source.Id);
        }

        #endregion
    }
}
