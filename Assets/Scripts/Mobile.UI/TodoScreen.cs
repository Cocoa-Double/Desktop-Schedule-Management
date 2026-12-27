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
        private readonly Text _title;
        private readonly InputField _input;
        private readonly Button _addButton;
        private readonly List<TodoEntry> _done = new List<TodoEntry>();

        #endregion

        #region Events

        public event Action<long> TodoToggled;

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
            MobileUi.FillBelowHeader((RectTransform)scroll.transform, MobileTheme.InputBarHeight);
            _input = MobileUi.CreateInputBar(_root, string.Empty, string.Empty, text => AddRequested?.Invoke(text), out _addButton);
        }

        #endregion

        #region Public API

        /// <summary>입력 줄에 커서를 놓고 키보드를 엽니다(바로가기 '새 할 일').</summary>
        public void FocusInput()
        {
            _input.Select();
            _input.ActivateInputField();
        }

        public void Show(IReadOnlyList<TodoEntry> todos)
        {
            _title.font = MobileUi.Font;
            _title.text = Texts.Get("dashboard.tab.todo");
            MobileUi.SetLabel(_addButton, Texts.Get("todo.add"));
            if (_input.placeholder is Text hint)
            {
                hint.font = MobileUi.Font;
                hint.text = Texts.Get("mobile.todo.placeholder");
            }

            _input.textComponent.font = MobileUi.Font;

            MobileUi.Clear(_list);
            _done.Clear();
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

            if (undone == 0)
            {
                Text empty = MobileUi.CreateText("Empty", _list, Texts.Get("day.todo.empty"), MobileTheme.SmallSize, MobileTheme.InkMuted);
                MobileUi.SetSize(empty, MobileTheme.RowHeight * 0.7f);
            }

            if (_done.Count == 0)
            {
                return;
            }

            Text section = MobileUi.CreateText("Section", _list, Texts.Get("day.section.done"), MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.LowerLeft);
            section.fontStyle = FontStyle.Bold;
            MobileUi.SetSize(section, MobileTheme.SectionHeight);
            for (int i = 0; i < _done.Count; i++)
            {
                AddRow(_done[i]);
            }

            Button archive = MobileUi.CreateButton("Archive", _list, Texts.Format("todo.archive_done", _done.Count), MobileTheme.SmallSize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Accent, () => ArchiveRequested?.Invoke());
            MobileUi.SetSize(archive, MobileTheme.RowHeight * 0.8f);
        }

        #endregion

        #region Private Helpers

        //== [□] (기한) 내용
        private void AddRow(TodoEntry todo)
        {
            Image row = MobileUi.CreateImage("Todo", _list, MobileTheme.Row);
            MobileUi.SetSize(row, MobileTheme.RowHeight);
            long id = todo.Id;
            float inset = MobileTheme.Padding * 0.75f;
            Button check = MobileUi.CreateButton("Check", row.transform, string.Empty, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, () => TodoToggled?.Invoke(id));
            RectTransform checkRect = check.image.rectTransform;
            checkRect.anchorMin = new Vector2(0f, 0.5f);
            checkRect.anchorMax = new Vector2(0f, 0.5f);
            checkRect.pivot = new Vector2(0f, 0.5f);
            checkRect.sizeDelta = new Vector2(MobileTheme.CheckSize, MobileTheme.CheckSize);
            checkRect.anchoredPosition = new Vector2(inset, 0f);
            if (todo.IsDone)
            {
                Image mark = MobileUi.CreateImage("Mark", check.transform, MobileTheme.Accent);
                MobileUi.Stretch(mark.rectTransform);
                mark.rectTransform.offsetMin = new Vector2(10f, 10f);
                mark.rectTransform.offsetMax = new Vector2(-10f, -10f);
                mark.raycastTarget = false;
            }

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

            Text label = MobileUi.CreateText("Label", row.transform, text, MobileTheme.BodySize, todo.IsDone ? MobileTheme.InkMuted : MobileTheme.Ink);
            RectTransform labelRect = label.rectTransform;
            MobileUi.Stretch(labelRect);
            labelRect.offsetMin = new Vector2(inset * 2f + MobileTheme.CheckSize, 0f);
            labelRect.offsetMax = new Vector2(-inset, 0f);
        }

        #endregion
    }
}
