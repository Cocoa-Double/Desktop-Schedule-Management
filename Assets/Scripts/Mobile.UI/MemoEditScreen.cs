using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 메모 쓰기·고치기 화면. 본문(여러 줄), 태그, 고정을 고르고 아래에 고정된 [삭제]·[저장]을 누릅니다(일정 고치기와 같은 구성).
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
    public sealed class MemoEditScreen
    {
        #region Constants

        private const float DeleteConfirmSeconds = 4f;
        private const float FooterHeight = 160f;
        private const float FooterButtonHeight = 116f;
        private const float MinTextHeight = MobileTheme.RowHeight * 6f;
        private const float TextPadding = 40f;

        #endregion

        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly ScrollRect _scroll;
        private readonly Text _title;
        private readonly InputField _textField;
        private readonly LayoutElement _textSize;
        private readonly Text _hint;
        private readonly Text _tagsLabel;
        private readonly InputField _tagsField;
        private readonly Text _pinLabel;
        private readonly MobileSwitch _pinSwitch;
        private readonly Button _deleteButton;
        private readonly Button _saveButton;
        private readonly RectTransform _errorBanner;
        private readonly Text _error;
        private readonly MobileConfirmSheet _confirm;

        private MemoEntry _source;
        private bool _isPinned;
        private string _openSignature = string.Empty;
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
            MobileUi.CreateHeaderIconButton(header.transform, "Back", MobileIcon.ChevronLeft, RequestClose);
            _title = MobileUi.CreateHeaderTitle(header.transform);

            _list = MobileUi.CreateScrollList("List", _root, out _scroll);
            MobileUi.FillBelowHeader((RectTransform)_scroll.transform, FooterHeight);

            _textField = MobileUi.CreateInputField("Text", _list, string.Empty, MobileTheme.BodySize, false);
            _textField.lineType = InputField.LineType.MultiLineNewline;
            Text body = _textField.textComponent;
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.rectTransform.offsetMin = new Vector2(body.rectTransform.offsetMin.x, 20f);
            body.rectTransform.offsetMax = new Vector2(body.rectTransform.offsetMax.x, -20f);
            _textSize = MobileUi.SetSize(_textField, MinTextHeight);
            _textField.onValueChanged.AddListener(_ => FitText());

            _hint = MobileUi.CreateText("Hint", _list, string.Empty, MobileTheme.SmallSize, MobileTheme.InkMuted);
            MobileUi.SetSize(_hint, MobileTheme.RowHeight * 0.8f);

            _tagsLabel = MobileUi.CreateText("TagsLabel", _list, string.Empty, MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.LowerLeft);
            MobileUi.SetSize(_tagsLabel, MobileTheme.SectionHeight * 0.7f);
            _tagsField = MobileUi.CreateInputField("Tags", _list, string.Empty, MobileTheme.BodySize, false);
            MobileUi.SetSize(_tagsField, MobileTheme.RowHeight);

            //== [고정 ........ (스위치)] 줄. 줄 어디를 눌러도 바뀐다
            RectTransform pinRow = MobileUi.CreateRect("Pin", _list);
            HorizontalLayoutGroup pinLayout = pinRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            pinLayout.childAlignment = TextAnchor.MiddleLeft;
            pinLayout.childControlWidth = true;
            pinLayout.childControlHeight = true;
            pinLayout.childForceExpandWidth = false;
            pinLayout.childForceExpandHeight = false;
            pinLayout.padding = new RectOffset(Mathf.RoundToInt(MobileTheme.Padding * 0.3f), 0, 0, 0);
            MobileUi.SetSize(pinRow, MobileTheme.RowHeight);
            _pinLabel = MobileUi.CreateText("Label", pinRow, string.Empty, MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.MiddleLeft);
            LayoutElement pinLabelElement = _pinLabel.gameObject.AddComponent<LayoutElement>();
            pinLabelElement.flexibleWidth = 1f;
            _pinSwitch = MobileUi.CreateSwitch(pinRow, isOn => _isPinned = isOn);
            MobileUi.MakeRowToggle(pinRow, _pinSwitch);

            //== 아래에 고정된 단추 줄(위에 옅은 선)
            Image footer = MobileUi.CreateImage("Footer", _root, MobileTheme.Panel);
            RectTransform footerRect = footer.rectTransform;
            footerRect.anchorMin = new Vector2(0f, 0f);
            footerRect.anchorMax = new Vector2(1f, 0f);
            footerRect.pivot = new Vector2(0.5f, 0f);
            footerRect.sizeDelta = new Vector2(0f, FooterHeight);
            MobileUi.AddEdgeLine(footerRect, true);
            HorizontalLayoutGroup footerRow = footer.gameObject.AddComponent<HorizontalLayoutGroup>();
            int padding = Mathf.RoundToInt(MobileTheme.Padding);
            footerRow.padding = new RectOffset(padding, padding, Mathf.RoundToInt(MobileTheme.Gap * 1.25f), Mathf.RoundToInt(MobileTheme.Gap * 1.5f));
            footerRow.spacing = MobileTheme.Gap;
            footerRow.childControlWidth = true;
            footerRow.childControlHeight = true;
            footerRow.childForceExpandWidth = false;
            footerRow.childForceExpandHeight = true;
            _deleteButton = MobileUi.CreateButton("Delete", footerRect, string.Empty, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Error, OnDelete);
            MobileUi.SetSize(_deleteButton, FooterButtonHeight, 220f);
            _saveButton = MobileUi.CreateButton("Save", footerRect, string.Empty, MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, OnSave);
            MobileUi.SetBold(_saveButton.GetComponentInChildren<Text>());
            MobileUi.SetSize(_saveButton, FooterButtonHeight);

            //== 오류는 단추 줄 바로 위에 띄운다
            Image banner = MobileUi.CreateImage("ErrorBanner", _root, MobileTheme.Panel);
            _errorBanner = banner.rectTransform;
            _errorBanner.anchorMin = new Vector2(0f, 0f);
            _errorBanner.anchorMax = new Vector2(1f, 0f);
            _errorBanner.pivot = new Vector2(0.5f, 0f);
            _errorBanner.anchoredPosition = new Vector2(0f, FooterHeight);
            _errorBanner.sizeDelta = new Vector2(0f, MobileTheme.RowHeight * 0.8f);
            _error = MobileUi.CreateText("Error", _errorBanner, string.Empty, MobileTheme.SmallSize, MobileTheme.Error, TextAnchor.MiddleLeft);
            MobileUi.Stretch(_error.rectTransform);
            _error.rectTransform.offsetMin = new Vector2(MobileTheme.Padding, 0f);
            _error.rectTransform.offsetMax = new Vector2(-MobileTheme.Padding, 0f);
            _errorBanner.gameObject.SetActive(false);

            _confirm = new MobileConfirmSheet(_root);
            _root.gameObject.SetActive(false);
        }

        #endregion

        #region Public API

        /// <param name="memo">고칠 메모. null 이면 새 메모.</param>
        public void Open(MemoEntry memo)
        {
            bool isNew = memo == null;
            _source = memo;
            _deleteArmedUntil = float.NegativeInfinity;
            _isPinned = isNew == false && memo.IsPinned;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            ShowError(string.Empty);

            MobileUi.ApplyFont(_title);
            _title.text = Texts.Get(isNew ? "memo.edit.new" : "memo.edit.existing");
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
            _pinSwitch.Refresh();
            _deleteButton.gameObject.SetActive(isNew == false);
            MobileUi.SetLabel(_deleteButton, Texts.Get("common.delete"));
            MobileUi.SetLabel(_saveButton, Texts.Get("common.save"));
            _openSignature = Signature();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_list);
            FitText();

            _scroll.StopMovement();
            _list.anchoredPosition = new Vector2(_list.anchoredPosition.x, 0f);
            if (isNew)
            {
                _textField.ActivateInputField();
            }
        }

        /// <summary>바꾼 것이 있으면 저장하지 않고 나갈지 묻고, 없으면 바로 닫습니다([◀]·뒤로 가기).</summary>
        public void RequestClose()
        {
            if (IsOpen == false)
            {
                return;
            }

            if (_confirm.IsOpen)
            {
                _confirm.Close();
                return;
            }

            if (Signature() == _openSignature)
            {
                Close();
                return;
            }

            _confirm.Open(Texts.Get("mobile.discard.title"), Texts.Get("mobile.discard.stay"), Texts.Get("mobile.discard.leave"), Close);
        }

        public void Close()
        {
            if (_root.gameObject.activeSelf == false)
            {
                return;
            }

            _confirm.Close();
            _root.gameObject.SetActive(false);
            Closed?.Invoke();
        }

        public void ShowError(string message)
        {
            string text = message ?? string.Empty;
            MobileUi.ApplyFont(_error);
            _error.text = text;
            _errorBanner.gameObject.SetActive(text.Length > 0);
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

        //== 열 때와 비교해 바뀌었는지 볼 값(본문·태그·고정)
        private string Signature()
        {
            return (_textField.text ?? string.Empty) + "\u0001" + (_tagsField.text ?? string.Empty) + "\u0001" + (_isPinned ? "1" : "0");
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
