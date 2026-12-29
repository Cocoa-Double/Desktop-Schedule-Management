using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 메모 쓰기·고치기 화면. 본문(여러 줄), 태그, 고정을 고르고 아래에 고정된 [삭제]·[저장]을 누릅니다(일정 고치기와 같은 구성, MobileEditScreen).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 고칠 때는 원래 메모를 복사해 바꾸므로 만든 시각·전역 ID 는 그대로 남습니다. 태그 칸은 데스크톱과 같은 규칙(MemoTags.ParseInput: "업무, 급함"·"#업무 #급함")이고,
    /// 본문의 #해시태그는 따로 적지 않아도 태그로 잡힙니다(안내 글).
    /// </para>
    /// <para>
    /// 칸은 처음 한 번만 만들고 열 때 값만 넣습니다. 저장은 SaveRequested 로 넘기고, 저장소가 거절하면 ShowError 로 단추 줄 위에 알립니다.
    /// 삭제는 잘못 누르지 않게 4초 안에 한 번 더 눌러야 합니다. [◀]·뒤로 가기로 나갈 때 바꾼 것이 있으면 저장하지 않고 나갈지 묻습니다(RequestClose).
    /// </para>
    /// </remarks>
    public sealed class MemoEditScreen : MobileEditScreen
    {
        #region Constants

        private const float MinTextHeight = MobileTheme.RowHeight * 6f;
        private const float TextPadding = 40f;

        #endregion

        #region Fields

        private readonly InputField _textField;
        private readonly LayoutElement _textSize;
        private readonly Text _hint;
        private readonly Text _tagsLabel;
        private readonly InputField _tagsField;
        private readonly Text _pinLabel;
        private readonly MobileSwitch _pinSwitch;
        private readonly Button _deleteButton;
        private readonly Button _saveButton;

        private MemoEntry _source;
        private bool _isPinned;

        #endregion

        #region Events

        /// <summary>[저장]. 고친 메모(새 메모면 Id 0).</summary>
        public event Action<MemoEntry> SaveRequested;

        /// <summary>[삭제]를 두 번 눌렀습니다. 메모 Id.</summary>
        public event Action<long> DeleteRequested;

        #endregion

        #region Initialization

        public MemoEditScreen(RectTransform parent) : base("MemoEditScreen", parent)
        {
            _textField = MobileUi.CreateInputField("Text", List, string.Empty, MobileTheme.BodySize, false);
            _textField.lineType = InputField.LineType.MultiLineNewline;
            Text body = _textField.textComponent;
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.rectTransform.offsetMin = new Vector2(body.rectTransform.offsetMin.x, 20f);
            body.rectTransform.offsetMax = new Vector2(body.rectTransform.offsetMax.x, -20f);
            _textSize = MobileUi.SetSize(_textField, MinTextHeight);
            _textField.onValueChanged.AddListener(_ => FitText());

            //== 안내 글은 긴 언어에서 여러 줄이 되면 그만큼 높아진다
            _hint = MobileUi.CreateText("Hint", List, string.Empty, MobileTheme.SmallSize, MobileTheme.InkMuted);
            MobileUi.SetWrapped(_hint, MobileTheme.RowHeight * 0.8f);

            _tagsLabel = MobileUi.CreateText("TagsLabel", List, string.Empty, MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.LowerLeft);
            MobileUi.SetSize(_tagsLabel, MobileTheme.SectionHeight * 0.7f);
            _tagsField = MobileUi.CreateInputField("Tags", List, string.Empty, MobileTheme.BodySize, false);
            MobileUi.SetSize(_tagsField, MobileTheme.RowHeight);

            //== [고정 ........ (스위치)] 줄. 줄 어디를 눌러도 바뀐다
            RectTransform pinRow = MobileUi.CreateRect("Pin", List);
            HorizontalLayoutGroup pinLayout = MobileUi.AddRowLayout(pinRow, 0f, TextAnchor.MiddleLeft, false, false);
            pinLayout.padding = new RectOffset(Mathf.RoundToInt(MobileTheme.Padding * 0.3f), 0, 0, 0);
            MobileUi.SetSize(pinRow, MobileTheme.RowHeight);
            _pinLabel = MobileUi.CreateText("Label", pinRow, string.Empty, MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.MiddleLeft);
            LayoutElement pinLabelElement = _pinLabel.gameObject.AddComponent<LayoutElement>();
            pinLabelElement.flexibleWidth = 1f;
            _pinSwitch = MobileUi.CreateSwitch(pinRow, isOn => _isPinned = isOn);
            MobileUi.MakeRowToggle(pinRow, _pinSwitch);

            _deleteButton = CreateFooterButton("Delete", MobileTheme.Error, OnDelete);
            _saveButton = CreateSaveButton(OnSave);
        }

        #endregion

        #region Public API

        /// <param name="memo">고칠 메모. null 이면 새 메모.</param>
        public void Open(MemoEntry memo)
        {
            bool isNew = memo == null;
            _source = memo;
            _isPinned = isNew == false && memo.IsPinned;
            BeginOpen();

            SetTitle(Texts.Get(isNew ? "memo.edit.new" : "memo.edit.existing"));
            MobileUi.ApplyFont(_textField.textComponent);
            MobileUi.ApplyFont(_tagsField.textComponent);
            _textField.text = isNew ? string.Empty : memo.Text ?? string.Empty;
            _tagsField.text = isNew ? string.Empty : MemoTags.Format(memo.Tags);
            MobileUi.ApplyFont(_hint);
            _hint.text = Texts.Get("memo.hashtag_hint");
            MobileUi.ApplyFont(_tagsLabel);
            _tagsLabel.text = Texts.Get("memo.field.tags");
            MobileUi.ApplyFont(_pinLabel);
            _pinLabel.text = Texts.Get("memo.field.pin");
            _pinSwitch.IsOn = _isPinned;
            _deleteButton.gameObject.SetActive(isNew == false);
            SetFooterLabel(_deleteButton, Texts.Get("common.delete"));
            MobileUi.SetLabel(_saveButton, Texts.Get("common.save"));
            LayoutRebuilder.ForceRebuildLayoutImmediate(List);
            FitText();
            EndOpen();
            if (isNew)
            {
                _textField.ActivateInputField();
            }
        }

        #endregion

        #region Protected Methods

        //== 열 때와 비교해 바뀌었는지 볼 값(본문·태그·고정)
        protected override string Signature()
        {
            return (_textField.text ?? string.Empty) + "\u0001" + (_tagsField.text ?? string.Empty) + "\u0001" + (_isPinned ? "1" : "0");
        }

        #endregion

        #region Private Helpers

        //== 본문 칸은 글이 길면 줄 수만큼 늘어난다(목록을 내려 끝까지 읽을 수 있게)
        private void FitText()
        {
            Text body = _textField.textComponent;
            if (body.rectTransform.rect.width <= 1f)
            {
                return;
            }

            float height = Mathf.Max(MinTextHeight, body.preferredHeight + TextPadding);
            if (Mathf.Abs(_textSize.preferredHeight - height) > 0.5f)
            {
                _textSize.preferredHeight = height;
                _textSize.minHeight = height;
            }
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
            if (_source == null)
            {
                return;
            }

            if (DeleteGuard.Press() == false)
            {
                SetFooterLabel(_deleteButton, Texts.Get("memo.delete_confirm") + "?");
                return;
            }

            DeleteRequested?.Invoke(_source.Id);
        }

        #endregion
    }
}
