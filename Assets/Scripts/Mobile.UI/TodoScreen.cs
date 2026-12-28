using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Todo;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 할 일 화면. 안 끝낸 할 일(기한 시각·날짜와 함께), 그 아래 끝낸 할 일, 아래 입력 줄로 추가합니다.
    /// </summary>
    /// <remarks>
    /// 목록 순서는 저장소 순서(안 끝낸 것은 기한 순, 끝낸 것은 최근 순)입니다. 하루 탭으로 옮긴(IsArchived) 할 일은 보이지 않고,
    /// 끝낸 할 일이 있으면 [끝낸 N개 하루 탭으로 옮기기]가 나옵니다(지우지 않아 하루 화면의 '한 일'에 남음).
    /// </remarks>
    public sealed class TodoScreen
    {
        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly ScrollRect _scroll;
        private readonly Text _title;
        private readonly InputField _input;
        private readonly Button _addButton;
        private readonly List<TodoEntry> _done = new List<TodoEntry>();
        private readonly RowPool<TodoRowView> _rows;
        private readonly TextRowView _empty;
        private readonly TextRowView _section;
        private readonly Button _archive;
        private int _order;

        #endregion

        #region Events

        public event Action<long> TodoToggled;

        /// <summary>할 일의 글 쪽을 눌렀습니다(고치기). 할 일 Id.</summary>
        public event Action<long> TodoOpened;

        /// <summary>입력 줄에서 [추가]. "내일 3시 보고서"처럼 기한 낱말은 기한이 됩니다(TodoInput).</summary>
        public event Action<string> AddRequested;

        /// <summary>[끝낸 N개 하루 탭으로 옮기기].</summary>
        public event Action ArchiveRequested;

        #endregion

        #region Properties

        public bool IsVisible
        {
            get { return _root.gameObject.activeSelf; }
            set { _root.gameObject.SetActive(value); }
        }

        #endregion

        #region Initialization

        public TodoScreen(RectTransform parent)
        {
            _root = MobileUi.CreateRect("TodoScreen", parent);
            MobileUi.Stretch(_root);
            Image background = MobileUi.CreateImage("Background", _root, MobileTheme.Panel);
            MobileUi.Stretch(background.rectTransform);

            Image header = MobileUi.CreateHeader(_root);
            _title = MobileUi.CreateHeaderTitle(header.transform);

            _list = MobileUi.CreateScrollList("List", _root, out ScrollRect scroll);
            _scroll = scroll;
            MobileUi.FillBelowHeader((RectTransform)scroll.transform, MobileTheme.InputBarHeight);
            _input = MobileUi.CreateInputBar(_root, string.Empty, string.Empty, text => AddRequested?.Invoke(text), out _addButton);

            //== 줄은 만들어 둔 것을 다시 쓴다(체크할 때마다 목록 전체를 만들지 않게)
            _rows = new RowPool<TodoRowView>(() => new TodoRowView(_list), row => row.GameObject);
            _empty = new TextRowView(_list, MobileTheme.SmallSize, MobileTheme.InkMuted, false, MobileTheme.RowHeight * 0.7f, TextAnchor.MiddleLeft);
            _section = new TextRowView(_list, MobileTheme.SectionSize, MobileTheme.InkMuted, true, MobileTheme.SectionHeight, TextAnchor.LowerLeft);
            _archive = MobileUi.CreateButton("Archive", _list, string.Empty, MobileTheme.SmallSize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Accent, () => ArchiveRequested?.Invoke());
            MobileUi.SetSize(_archive, MobileTheme.RowHeight * 0.8f);
        }

        #endregion

        #region Public API

        /// <summary>목록을 맨 위로(지금 탭을 한 번 더 눌렀을 때).</summary>
        public void ScrollToTop()
        {
            _scroll.StopMovement();
            _list.anchoredPosition = new Vector2(_list.anchoredPosition.x, 0f);
        }

        /// <summary>입력 줄에 커서를 놓고 키보드를 엽니다(바로가기 '새 할 일').</summary>
        public void FocusInput()
        {
            _input.Select();
            _input.ActivateInputField();
        }

        public void Show(IReadOnlyList<TodoEntry> todos)
        {
            MobileUi.ApplyFont(_title);
            _title.text = Texts.Get("dashboard.tab.todo");
            MobileUi.SetLabel(_addButton, Texts.Get("todo.add"));
            if (_input.placeholder is Text hint)
            {
                MobileUi.ApplyFont(hint);
                hint.text = Texts.Get("mobile.todo.placeholder");
            }

            MobileUi.ApplyFont(_input.textComponent);

            _done.Clear();
            _order = 0;
            _rows.Begin();
            int undone = 0;
            for (int i = 0; i < todos.Count; i++)
            {
                TodoEntry todo = todos[i];
                if (todo == null || todo.IsArchived)
                {
                    continue;
                }

                if (todo.IsDone)
                {
                    _done.Add(todo);
                    continue;
                }

                AddRow(todo);
                undone++;
            }

            Place(_empty.GameObject, undone == 0);
            if (undone == 0)
            {
                _empty.Bind(Texts.Get("day.todo.empty"));
            }

            Place(_section.GameObject, _done.Count > 0);
            _section.Bind(Texts.Get("day.section.done"));
            for (int i = 0; i < _done.Count; i++)
            {
                AddRow(_done[i]);
            }

            _rows.End();
            Place(_archive.gameObject, _done.Count > 0);
            if (_done.Count > 0)
            {
                MobileUi.SetLabel(_archive, Texts.Format("todo.archive_done", _done.Count));
            }
        }

        #endregion

        #region Private Helpers

        //== [□] (기한) 내용. 네모 쪽은 체크, 글 쪽은 고치기
        private void AddRow(TodoEntry todo)
        {
            long id = todo.Id;
            string text = todo.OneLineText;
            if (todo.IsDone == false && todo.Due.HasValue)
            {
                string due = Texts.FormatDate(todo.Due.Value, "format.month_day");
                if (todo.DueTime.HasValue)
                {
                    due += " " + DateTimeInput.FormatTime(new DateTime(todo.DueTicks));
                }

                text = due + "   " + text;
            }

            _rows.Next(_order++).Bind(text, todo.IsDone, () => TodoToggled?.Invoke(id), () => TodoOpened?.Invoke(id));
        }

        //== 고정 줄(안내·구역 제목·보관 단추)을 보이면 지금 순서 자리에 둔다
        private void Place(GameObject row, bool isShown)
        {
            if (row.activeSelf != isShown)
            {
                row.SetActive(isShown);
            }

            if (isShown)
            {
                row.transform.SetSiblingIndex(_order++);
            }
        }

        #endregion
    }
}
