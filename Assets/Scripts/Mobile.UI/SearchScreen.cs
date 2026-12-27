using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Search;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 찾기 화면. 검색 줄 하나로 일정·할 일·메모를 함께 찾아 종류별로 나눠 보여 줍니다.
    /// </summary>
    /// <remarks>
    /// 찾는 규칙과 결과는 데스크톱 찾기 탭과 같습니다(GlobalSearch: 띄어 쓴 낱말은 모두 들어 있어야 하고, 종류마다 30개까지). 검색어가 비면 안내 글만 보입니다.
    /// 행은 제목과, 날짜·찾은 낱말 둘레 한 줄을 보여 주고, 누르면 HitOpened(앱이 그 종류의 화면을 엶).
    /// </remarks>
    public sealed class SearchScreen
    {
        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly Text _title;
        private readonly InputField _search;

        #endregion

        #region Events

        public event Action<SearchHit> HitOpened;

        /// <summary>검색 줄의 글이 바뀌었습니다.</summary>
        public event Action<string> QueryChanged;

        #endregion

        #region Properties

        public bool IsVisible
        {
            get { return _root.gameObject.activeSelf; }
            set { _root.gameObject.SetActive(value); }
        }

        public string Query
        {
            get { return _search.text ?? string.Empty; }
        }

        #endregion

        #region Initialization

        public SearchScreen(RectTransform parent)
        {
            _root = MobileUi.CreateRect("SearchScreen", parent);
            MobileUi.Stretch(_root);
            Image background = MobileUi.CreateImage("Background", _root, MobileTheme.Panel);
            MobileUi.Stretch(background.rectTransform);

            Image header = MobileUi.CreateHeader(_root);
            _title = MobileUi.CreateHeaderTitle(header.transform);

            _search = MobileUi.CreateSearchBar(_root, text => QueryChanged?.Invoke(text));
            _list = MobileUi.CreateScrollList("List", _root, out ScrollRect scroll);
            MobileUi.FillBelowSearchBar((RectTransform)scroll.transform);
        }

        #endregion

        #region Public API

        public void Show(IReadOnlyList<SearchHit> hits)
        {
            _title.font = MobileUi.Font;
            _title.text = Texts.Get("dashboard.tab.search");
            MobileUi.SetPlaceholder(_search, Texts.Get("dashboard.tab.search"));

            MobileUi.Clear(_list);
            if (string.IsNullOrWhiteSpace(Query) || hits.Count == 0)
            {
                string message = string.IsNullOrWhiteSpace(Query) ? Texts.Get("search.hint") : Texts.Get("search.not_found");
                Text empty = MobileUi.CreateText("Empty", _list, message, MobileTheme.SmallSize, MobileTheme.InkMuted);
                MobileUi.SetSize(empty, MobileTheme.RowHeight * 1.4f);
                return;
            }

            AddSection(hits, SearchKind.Schedule, "search.kind.schedule");
            AddSection(hits, SearchKind.Todo, "search.kind.todo");
            AddSection(hits, SearchKind.Memo, "search.kind.memo");
        }

        #endregion

        #region Private Helpers

        private void AddSection(IReadOnlyList<SearchHit> hits, SearchKind kind, string titleKey)
        {
            int count = 0;
            for (int i = 0; i < hits.Count; i++)
            {
                if (hits[i].Kind == kind)
                {
                    count++;
                }
            }

            if (count == 0)
            {
                return;
            }

            Text section = MobileUi.CreateText("Section", _list, Texts.Format(titleKey, count), MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.LowerLeft);
            section.fontStyle = FontStyle.Bold;
            MobileUi.SetSize(section, MobileTheme.SectionHeight);
            for (int i = 0; i < hits.Count; i++)
            {
                SearchHit hit = hits[i];
                if (hit.Kind != kind)
                {
                    continue;
                }

                MobileUi.CreateTwoLineRow(_list, hit.Title, Describe(hit), () => HitOpened?.Invoke(hit));
            }
        }

        //== "12월 26일  ·  …찾은 낱말 둘레…" (할 일은 끝냈으면 앞에 ✓)
        private static string Describe(SearchHit hit)
        {
            string text = hit.Date.HasValue ? Texts.FormatDate(hit.Date.Value, "format.month_day") : string.Empty;
            if (hit.Kind == SearchKind.Todo && hit.IsDone)
            {
                text = "✓ " + text;
            }

            if (string.IsNullOrEmpty(hit.Snippet) == false)
            {
                text = text.Length > 0 ? text + "  ·  " + hit.Snippet : hit.Snippet;
            }

            return text.Trim();
        }

        #endregion
    }
}
