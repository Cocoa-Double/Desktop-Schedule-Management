using System;
using DesktopSchedule.Core.Common;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 쓰기·고치기 화면의 공통 틀(일정·메모 고치기): 머리줄 [◀] 제목, 가운데 스크롤 목록, 아래에 고정된 단추 줄(위에 옅은 선)과 그 바로 위 오류 글.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 칸은 자식이 생성자에서 List 에 한 번만 만들고, 열 때는 BeginOpen → 값 넣기 → EndOpen 순서로 부릅니다(EndOpen 이 '열 때 값'을 기억하고 목록을 맨 위로 올림).
    /// [◀]·뒤로 가기(RequestClose)는 Signature 가 열 때와 다르면 저장하지 않고 나갈지 묻습니다. 입력 칸의 글을 상태로 옮겨 두는 화면은 CaptureFields 를 덮어씁니다.
    /// </para>
    /// <para>
    /// 단추 줄의 단추는 CreateFooterButton·CreateSaveButton 으로 만듭니다. 삭제 단추는 잘못 누르지 않게 DeleteGuard 로 4초 안에 두 번 눌러야 지웁니다.
    /// 화면은 만든 뒤 꺼져 있고, 고르기 판(MobileSheet)은 Root 에 만들어 둡니다(열 때 맨 앞으로 올라옴).
    /// </para>
    /// </remarks>
    public abstract class MobileEditScreen : MobileScreen
    {
        #region Constants

        /// <summary>아래 단추 줄 높이.</summary>
        protected const float FooterHeight = 160f;

        /// <summary>단추 줄 안 단추 높이.</summary>
        protected const float FooterButtonHeight = 116f;

        /// <summary>단추 줄의 보조 단추([삭제]·[보내기]) 너비.</summary>
        protected const float FooterSideButtonWidth = 220f;

        /// <summary>오류 띠의 한 줄일 때 높이와 글 위아래 여백.</summary>
        private const float ErrorBannerHeight = MobileTheme.RowHeight * 0.8f;
        private const float ErrorBannerPadding = 8f;

        #endregion

        #region Fields

        private readonly Text _title;
        private readonly RectTransform _list;
        private readonly ScrollRect _scroll;
        private readonly RectTransform _footer;
        private readonly RectTransform _errorBanner;
        private readonly Text _error;
        private readonly MobileConfirmSheet _confirm;
        private readonly MobileDeleteGuard _deleteGuard = new MobileDeleteGuard();
        private string _openSignature = string.Empty;

        #endregion

        #region Events

        public event Action Closed;

        #endregion

        #region Initialization

        protected MobileEditScreen(string name, RectTransform parent) : base(name, parent)
        {
            MobileUi.CreateHeaderIconButton(Header, "Back", MobileIcon.ChevronLeft, RequestClose);
            _title = MobileUi.CreateHeaderTitle(Header);

            _list = MobileUi.CreateScrollList("List", Root, out _scroll);
            MobileUi.FillBelowHeader((RectTransform)_scroll.transform, FooterHeight);

            //== 아래에 고정된 단추 줄(위에 옅은 선)
            Image footer = MobileUi.CreateImage("Footer", Root, MobileTheme.Panel);
            _footer = footer.rectTransform;
            MobileUi.DockEdge(_footer, false, FooterHeight);
            HorizontalLayoutGroup footerRow = MobileUi.AddRowLayout(footer, MobileTheme.Gap, TextAnchor.UpperLeft, false, true);
            int footerPadding = Mathf.RoundToInt(MobileTheme.Padding);
            footerRow.padding = new RectOffset(footerPadding, footerPadding, Mathf.RoundToInt(MobileTheme.Gap * 1.25f), Mathf.RoundToInt(MobileTheme.Gap * 1.5f));
            MobileUi.AddEdgeLine(_footer, true);

            //== 오류·삭제 확인 글은 목록 끝이 아니라 단추 줄 바로 위에 띄운다(목록 끝은 스크롤해야 보여서 저장이 안 되는 이유를 모른다).
            //   한 줄이면 ErrorBannerHeight, 글이 길면(긴 언어) 줄 수만큼 위로 늘어난다
            Image banner = MobileUi.CreateImage("ErrorBanner", Root, MobileTheme.Panel);
            _errorBanner = banner.rectTransform;
            MobileUi.DockEdge(_errorBanner, false, ErrorBannerHeight, FooterHeight);
            int padding = Mathf.RoundToInt(MobileTheme.Padding);
            int vertical = Mathf.RoundToInt(ErrorBannerPadding);
            MobileUi.FitHeightToContent(_errorBanner, new RectOffset(padding, padding, vertical, vertical), TextAnchor.MiddleLeft);
            _error = MobileUi.CreateText("Error", _errorBanner, string.Empty, MobileTheme.SmallSize, MobileTheme.Error, TextAnchor.MiddleLeft);
            MobileUi.SetWrapped(_error, ErrorBannerHeight - ErrorBannerPadding * 2f);
            _errorBanner.gameObject.SetActive(false);

            _confirm = new MobileConfirmSheet(Root);
            Root.gameObject.SetActive(false);
        }

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return Root.gameObject.activeSelf; }
        }

        /// <summary>칸을 쌓는 스크롤 목록.</summary>
        protected RectTransform List
        {
            get { return _list; }
        }

        /// <summary>두 번 눌러야 지우는 [삭제] 단추의 상태. 열 때 BeginOpen 이 되돌립니다.</summary>
        protected MobileDeleteGuard DeleteGuard
        {
            get { return _deleteGuard; }
        }

        #endregion

        #region Public API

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

            CaptureFields();
            if (Signature() == _openSignature)
            {
                Close();
                return;
            }

            _confirm.Open(Texts.Get("mobile.discard.title"), Texts.Get("mobile.discard.stay"), Texts.Get("mobile.discard.leave"), Close);
        }

        public void Close()
        {
            if (Root.gameObject.activeSelf == false)
            {
                return;
            }

            _confirm.Close();
            OnClosing();
            Root.gameObject.SetActive(false);
            Closed?.Invoke();
        }

        /// <summary>단추 줄 바로 위에 오류(또는 삭제 확인) 글을 띄웁니다. 빈 글이면 숨깁니다.</summary>
        public void ShowError(string message)
        {
            string text = message ?? string.Empty;
            MobileUi.ApplyFont(_error);
            _error.text = text;
            _errorBanner.gameObject.SetActive(text.Length > 0);
        }

        #endregion

        #region Protected Helpers

        /// <summary>열 때 맨 먼저: 삭제 확인을 되돌리고, 화면을 켜 맨 앞으로 올리고, 오류 글을 지웁니다.</summary>
        protected void BeginOpen()
        {
            _deleteGuard.Reset();
            Root.gameObject.SetActive(true);
            Root.SetAsLastSibling();
            ShowError(string.Empty);
        }

        /// <summary>값을 다 넣은 뒤: 바뀌었는지 볼 '열 때 값'을 기억하고 목록을 맨 위로 올립니다.</summary>
        protected void EndOpen()
        {
            _openSignature = Signature();
            MobileUi.ResetScroll(_scroll);
        }

        /// <summary>제목을 지금 언어로 넣습니다.</summary>
        protected void SetTitle(string text)
        {
            MobileUi.SetHeaderTitle(_title, text);
        }

        /// <summary>단추 줄 보조 단추의 글을 넣습니다. 긴 글('Supprimer ?')은 단추가 넓어지고 [저장]이 남는 너비를 씁니다.</summary>
        protected static void SetFooterLabel(Button button, string text)
        {
            MobileUi.SetLabelFitted(button, text, FooterSideButtonWidth);
        }

        /// <summary>단추 줄의 보조 단추(Field 바탕, 너비 FooterSideButtonWidth 이상). 글은 열 때 SetFooterLabel 로 넣습니다.</summary>
        protected Button CreateFooterButton(string name, Color ink, Action onClick)
        {
            Button button = MobileUi.CreateButton(name, _footer, string.Empty, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, ink, onClick);
            MobileUi.SetSize(button, FooterButtonHeight, FooterSideButtonWidth);
            return button;
        }

        /// <summary>단추 줄의 [저장](강조색, 굵은 글, 남는 너비를 채움). 마지막에 만듭니다.</summary>
        protected Button CreateSaveButton(Action onClick)
        {
            Button button = MobileUi.CreateButton("Save", _footer, string.Empty, MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, onClick);
            MobileUi.SetBold(button.GetComponentInChildren<Text>());
            MobileUi.SetSize(button, FooterButtonHeight);
            return button;
        }

        /// <summary>열 때와 비교해 바뀌었는지 볼 값(이 화면에서 고르는 모든 칸을 이은 글).</summary>
        protected abstract string Signature();

        /// <summary>입력 칸의 글을 상태로 옮깁니다(Signature 를 보기 전에 부름). 칸의 글을 바로 읽는 화면은 덮어쓰지 않아도 됩니다.</summary>
        protected virtual void CaptureFields()
        {
        }

        /// <summary>닫기 직전(이 화면이 연 고르기 판을 닫을 때).</summary>
        protected virtual void OnClosing()
        {
        }

        #endregion
    }

    /// <summary>
    /// 두 번 눌러야 지우는 [삭제] 단추의 상태. 처음 누르면 4초 동안 기다리고(단추 글을 '삭제?' 등으로 바꾸는 것은 부른 쪽), 그 안에 다시 누르면 지웁니다.
    /// </summary>
    public sealed class MobileDeleteGuard
    {
        #region Constants

        private const float ConfirmSeconds = 4f;

        #endregion

        #region Fields

        private float _armedUntil = float.NegativeInfinity;

        #endregion

        #region Public API

        /// <summary>기다림을 없앱니다(화면·판을 열 때).</summary>
        public void Reset()
        {
            _armedUntil = float.NegativeInfinity;
        }

        /// <summary>[삭제]를 눌렀을 때 부릅니다. 4초 안의 두 번째 누름이면 true(지움), 처음이면 기다리기 시작하고 false.</summary>
        public bool Press()
        {
            if (Time.unscaledTime > _armedUntil)
            {
                _armedUntil = Time.unscaledTime + ConfirmSeconds;
                return false;
            }

            return true;
        }

        #endregion
    }
}
