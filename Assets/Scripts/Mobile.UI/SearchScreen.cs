using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Search;
using UnityEngine;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 찾기 화면. 검색 줄 하나로 일정·할 일·메모를 함께 찾아 종류별로 나눠 보여 줍니다.
    /// </summary>
    /// <remarks>
    /// 찾는 규칙과 결과는 데스크톱 찾기 탭과 같습니다(GlobalSearch: 띄어 쓴 낱말은 모두 들어 있어야 하고, 종류마다 30개까지). 검색어가 비면 안내 글만 보입니다.
    /// 행은 제목과, 날짜·찾은 낱말 둘레 한 줄을 보여 주고, 누르면 HitOpened(앱이 그 종류의 화면을 엶). 글을 칠 때마다 다시 그리므로 줄은 RowPool 로 다시 씁니다.
    /// </remarks>
    public sealed class SearchScreen : MobileSearchListScreen
    {
        #region Fields

        private readonly RowPool<TextRowView> _sections;
        private readonly RowPool<TwoLineRowView> _rows;
        private readonly EmptyStateView _empty;
        private int _order;

        #endregion

        #region Events

        public event Action<SearchHit> HitOpened;

        #endregion

        #region Initialization

        public SearchScreen(RectTransform parent) : base("SearchScreen", parent)
        {
            _sections = new RowPool<TextRowView>(() => new TextRowView(List, MobileTheme.BodySize, MobileTheme.Ink, true, MobileTheme.SectionHeight, TextAnchor.LowerLeft), row => row.GameObject);
            _rows = new RowPool<TwoLineRowView>(() => new TwoLineRowView(List), row => row.GameObject);
            _empty = new EmptyStateView(List);
            _empty.GameObject.SetActive(false);
        }

        #endregion

        #region Public API

        public void Show(IReadOnlyList<SearchHit> hits)
        {
            string search = Texts.Get("dashboard.tab.search");
            ApplyHeaderTexts(search, search);

            _order = 0;
            _sections.Begin();
            _rows.Begin();
            bool hasQuery = string.IsNullOrWhiteSpace(Query) == false;
            bool isEmpty = hasQuery == false || hits.Count == 0;
            _empty.GameObject.SetActive(isEmpty);
            if (isEmpty)
            {
                _empty.Bind(hasQuery ? Texts.Get("search.not_found") : Texts.Get("search.hint"));
                _empty.GameObject.transform.SetAsFirstSibling();
            }
            else
            {
                AddSection(hits, SearchKind.Schedule, "search.kind.schedule");
                AddSection(hits, SearchKind.Todo, "search.kind.todo");
                AddSection(hits, SearchKind.Memo, "search.kind.memo");
            }

            _sections.End();
            _rows.End();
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

            _sections.Next(_order++).Bind(Texts.Format(titleKey, count));
            for (int i = 0; i < hits.Count; i++)
            {
                SearchHit hit = hits[i];
                if (hit.Kind != kind)
                {
                    continue;
                }

                _rows.Next(_order++).Bind(hit.Title, Describe(hit), () => HitOpened?.Invoke(hit));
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
