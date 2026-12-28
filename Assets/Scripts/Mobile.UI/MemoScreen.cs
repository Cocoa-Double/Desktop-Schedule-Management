using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 메모장 화면. 머리줄의 [+]로 새 메모, 그 아래 검색 줄, 그 아래 메모 목록(고정한 메모 먼저, 그다음 최근에 고친 순)입니다.
    /// </summary>
    /// <remarks>
    /// 검색 줄은 데스크톱 메모장과 같은 규칙입니다(MemoQuery: 띄어 쓴 낱말은 모두 들어 있어야 하고, #태그는 그 태그가 붙은 메모만).
    /// 행은 첫 줄(제목)과, 고친 날짜·태그 한 줄을 보여 줍니다. 누르면 MemoOpened.
    /// </remarks>
    public sealed class MemoScreen
    {
        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly ScrollRect _scroll;
        private readonly Text _title;
        private readonly InputField _search;

        #endregion

        #region Events

        public event Action<long> MemoOpened;

        public event Action NewMemoRequested;

        /// <summary>검색 줄의 글이 바뀌었습니다.</summary>
        public event Action<string> QueryChanged;

        #endregion

        #region Properties

        public bool IsVisible
        {
            get { return _root.gameObject.activeSelf; }
            set { _root.gameObject.SetActive(value); }
        }

        /// <summary>지금 검색 줄의 글.</summary>
        public string Query
        {
            get { return _search.text ?? string.Empty; }
        }

        #endregion

        #region Initialization

        public MemoScreen(RectTransform parent)
        {
            _root = MobileUi.CreateRect("MemoScreen", parent);
            MobileUi.Stretch(_root);
            Image background = MobileUi.CreateImage("Background", _root, MobileTheme.Panel);
            MobileUi.Stretch(background.rectTransform);

            Image header = MobileUi.CreateHeader(_root);
            _title = MobileUi.CreateHeaderTitle(header.transform);
            MobileUi.CreateHeaderIconButton(header.transform, "New", MobileIcon.Plus, () => NewMemoRequested?.Invoke());

            _search = MobileUi.CreateSearchBar(_root, text => QueryChanged?.Invoke(text));
            _list = MobileUi.CreateScrollList("List", _root, out ScrollRect scroll);
            _scroll = scroll;
            MobileUi.FillBelowSearchBar((RectTransform)scroll.transform);
        }

        #endregion

        #region Public API

        /// <summary>목록을 맨 위로(지금 탭을 한 번 더 눌렀을 때).</summary>
        public void ScrollToTop()
        {
            _scroll.StopMovement();
            _list.anchoredPosition = new Vector2(_list.anchoredPosition.x, 0f);
        }

        /// <param name="memos">보여 줄 메모(이미 검색한 결과).</param>
        /// <param name="hasAny">저장소에 메모가 하나라도 있는지(빈 화면 글을 고르는 데 씀).</param>
        public void Show(IReadOnlyList<MemoEntry> memos, bool hasAny)
        {
            MobileUi.ApplyFont(_title);
            _title.text = Texts.Get("dashboard.tab.memo");
            MobileUi.SetPlaceholder(_search, Texts.Get("memo.search"));

            MobileUi.Clear(_list);
            if (memos.Count == 0)
            {
                string message = hasAny ? Texts.Get("memo.not_found") : Texts.Get("memo.empty") + "\n" + Texts.Get("memo.empty_hint");
                Text empty = MobileUi.CreateText("Empty", _list, message, MobileTheme.SmallSize, MobileTheme.InkMuted);
                MobileUi.SetSize(empty, MobileTheme.RowHeight * 1.4f);
                return;
            }

            for (int i = 0; i < memos.Count; i++)
            {
                MemoEntry memo = memos[i];
                if (memo == null)
                {
                    continue;
                }

                long id = memo.Id;
                string title = memo.IsPinned ? Texts.Get("memo.pinned_mark") + " " + memo.Title : memo.Title;
                MobileUi.CreateTwoLineRow(_list, title, Describe(memo), () => MemoOpened?.Invoke(id));
            }
        }

        #endregion

        #region Private Helpers

        //== "12/26  ·  #업무 #회의"
        private static string Describe(MemoEntry memo)
        {
            string text = Texts.FormatDate(memo.UpdatedAt, "format.month_day");
            List<string> tags = memo.AllTags;
            if (tags.Count > 0)
            {
                text += "  ·  " + MemoTags.Format(tags);
            }

            return text;
        }

        #endregion
    }
}
