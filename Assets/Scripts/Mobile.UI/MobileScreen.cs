using System;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 화면 하나의 바탕: 부모(안전 영역)를 꽉 채우는 뿌리, Panel 바탕, 위에 붙는 머리줄(MobileUi.CreateHeader).
    /// </summary>
    /// <remarks>
    /// 탭 화면(하루·달력·할 일·메모장·찾기), 고치기 화면(MobileEditScreen), 설정 화면이 이 위에 머리줄 단추·제목과 내용을 얹습니다.
    /// 머리줄 안의 순서(단추·제목)는 만든 순서대로이므로, 제목(MobileUi.CreateHeaderTitle)과 단추는 화면마다 원하는 순서로 Header 에 붙입니다.
    /// </remarks>
    public abstract class MobileScreen
    {
        #region Fields

        private readonly RectTransform _root;
        private readonly Image _header;

        #endregion

        #region Initialization

        /// <param name="name">뿌리 GameObject 이름.</param>
        /// <param name="parent">화면을 놓을 곳(안전 영역이나 탭 화면 자리).</param>
        protected MobileScreen(string name, RectTransform parent)
        {
            _root = MobileUi.CreateRect(name, parent);
            MobileUi.Stretch(_root);
            Image background = MobileUi.CreateImage("Background", _root, MobileTheme.Panel);
            MobileUi.Stretch(background.rectTransform);
            _header = MobileUi.CreateHeader(_root);
        }

        #endregion

        #region Properties

        /// <summary>화면이 보이는지(탭 화면은 고른 탭만 켭니다).</summary>
        public bool IsVisible
        {
            get { return _root.gameObject.activeSelf; }
            set { _root.gameObject.SetActive(value); }
        }

        /// <summary>화면의 뿌리(머리줄·목록·떠 있는 판을 놓는 곳).</summary>
        protected RectTransform Root
        {
            get { return _root; }
        }

        /// <summary>머리줄(가로로 단추·제목을 늘어놓음).</summary>
        protected Transform Header
        {
            get { return _header.transform; }
        }

        #endregion

        #region Protected Helpers

        /// <summary>
        /// 하루·달력 화면의 머리줄: [설정][◀]  제목  [▶][오늘]. 양쪽 단추 수를 같게 해 제목이 가운데에 옵니다.
        /// </summary>
        /// <param name="onSettings">톱니를 눌렀을 때.</param>
        /// <param name="onMove">◀(-1)·▶(+1)을 눌렀을 때.</param>
        /// <param name="onToday">[오늘]을 눌렀을 때.</param>
        /// <param name="today">만든 [오늘] 단추(오늘이면 흐리게 할 때 씀).</param>
        /// <returns>가운데 제목.</returns>
        protected Text CreateDateNavigation(Action onSettings, Action<int> onMove, Action onToday, out HeaderTodayButton today)
        {
            MobileUi.CreateHeaderIconButton(Header, "Settings", MobileIcon.Settings, onSettings);
            MobileUi.CreateHeaderIconButton(Header, "Prev", MobileIcon.ChevronLeft, () => onMove(-1));
            Text title = MobileUi.CreateHeaderTitle(Header, 2);
            MobileUi.CreateHeaderIconButton(Header, "Next", MobileIcon.ChevronRight, () => onMove(1));
            today = new HeaderTodayButton(Header, onToday);
            return title;
        }

        #endregion
    }

    /// <summary>
    /// 머리줄 아래에 검색 줄, 그 아래 스크롤 목록이 있는 탭 화면(메모장·찾기). 검색 줄의 글이 바뀌면 QueryChanged 로 알립니다.
    /// </summary>
    public abstract class MobileSearchListScreen : MobileScreen
    {
        #region Fields

        private readonly Text _title;
        private readonly InputField _search;
        private readonly RectTransform _list;
        private readonly ScrollRect _scroll;

        #endregion

        #region Events

        /// <summary>검색 줄의 글이 바뀌었습니다.</summary>
        public event Action<string> QueryChanged;

        #endregion

        #region Initialization

        /// <remarks>머리줄에는 제목만 만듭니다. 오른쪽 단추([+] 등)는 자식이 생성자에서 Header 에 붙입니다.</remarks>
        protected MobileSearchListScreen(string name, RectTransform parent) : base(name, parent)
        {
            _title = MobileUi.CreateHeaderTitle(Header);
            _search = MobileUi.CreateSearchBar(Root, text => QueryChanged?.Invoke(text));
            _list = MobileUi.CreateScrollList("List", Root, out _scroll);
            MobileUi.FillBelowSearchBar((RectTransform)_scroll.transform);
        }

        #endregion

        #region Properties

        /// <summary>지금 검색 줄의 글.</summary>
        public string Query
        {
            get { return _search.text ?? string.Empty; }
        }

        /// <summary>목록(줄을 차례로 붙임).</summary>
        protected RectTransform List
        {
            get { return _list; }
        }

        #endregion

        #region Public API

        /// <summary>목록을 맨 위로(지금 탭을 한 번 더 눌렀을 때).</summary>
        public void ScrollToTop()
        {
            MobileUi.ResetScroll(_scroll);
        }

        #endregion

        #region Protected Helpers

        /// <summary>머리줄 제목과 검색 줄 안내 글을 지금 언어로 넣습니다(그릴 때마다).</summary>
        protected void ApplyHeaderTexts(string title, string placeholder)
        {
            MobileUi.ApplyFont(_title);
            _title.text = title;
            MobileUi.SetPlaceholder(_search, placeholder);
        }

        #endregion
    }
}
