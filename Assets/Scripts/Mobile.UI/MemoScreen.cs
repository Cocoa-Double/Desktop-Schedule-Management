using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using UnityEngine;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 메모장 화면. 머리줄의 [+]로 새 메모, 그 아래 검색 줄, 그 아래 메모 목록(고정한 메모 먼저, 그다음 최근에 고친 순)입니다.
    /// </summary>
    /// <remarks>
    /// 검색 줄은 데스크톱 메모장과 같은 규칙입니다(MemoQuery: 띄어 쓴 낱말은 모두 들어 있어야 하고, #태그는 그 태그가 붙은 메모만).
    /// 행은 첫 줄(제목)과, 고친 날짜·태그 한 줄을 보여 줍니다. 누르면 MemoOpened. 글을 칠 때마다 다시 그리므로 줄은 RowPool 로 다시 씁니다.
    /// </remarks>
    public sealed class MemoScreen : MobileSearchListScreen
    {
        #region Fields

        private readonly RowPool<TwoLineRowView> _rows;
        private readonly EmptyStateView _empty;

        #endregion

        #region Events

        public event Action<long> MemoOpened;

        public event Action NewMemoRequested;

        #endregion

        #region Initialization

        public MemoScreen(RectTransform parent) : base("MemoScreen", parent)
        {
            MobileUi.CreateHeaderIconButton(Header, "New", MobileIcon.Plus, () => NewMemoRequested?.Invoke());
            _rows = new RowPool<TwoLineRowView>(() => new TwoLineRowView(List), row => row.GameObject);
            _empty = new EmptyStateView(List);
            _empty.GameObject.SetActive(false);
        }

        #endregion

        #region Public API

        /// <param name="memos">보여 줄 메모(이미 검색한 결과).</param>
        /// <param name="hasAny">저장소에 메모가 하나라도 있는지(빈 화면 글을 고르는 데 씀).</param>
        public void Show(IReadOnlyList<MemoEntry> memos, bool hasAny)
        {
            ApplyHeaderTexts(Texts.Get("dashboard.tab.memo"), Texts.Get("memo.search"));

            _rows.Begin();
            bool isEmpty = memos.Count == 0;
            _empty.GameObject.SetActive(isEmpty);
            if (isEmpty)
            {
                string message = hasAny ? Texts.Get("memo.not_found") : Texts.Get("memo.empty") + "\n" + Texts.Get("memo.empty_hint");
                _empty.Bind(message);
                _empty.GameObject.transform.SetAsFirstSibling();
                _rows.End();
                return;
            }

            int order = 0;
            for (int i = 0; i < memos.Count; i++)
            {
                MemoEntry memo = memos[i];
                if (memo == null)
                {
                    continue;
                }

                long id = memo.Id;
                string title = memo.IsPinned ? Texts.Get("memo.pinned_mark") + " " + memo.Title : memo.Title;
                _rows.Next(order++).Bind(title, Describe(memo), () => MemoOpened?.Invoke(id));
            }

            _rows.End();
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
