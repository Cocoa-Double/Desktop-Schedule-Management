using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 하루 화면. 위에 [◀] 날짜 [오늘] [▶] [설정], 아래에 일정·할 일·한 일 목록(데스크톱 하루 탭과 같은 구성)을 그립니다.
    /// </summary>
    /// <remarks>
    /// 내용은 DayAgenda 로 받아 Show 할 때마다 목록을 다시 만듭니다(하루 치라 몇십 줄). 할 일의 네모를 누르면 TodoToggled 로 알립니다.
    /// 일정 줄을 누르면 고치기, [+ 새 일정]은 새로 쓰기, 아래 한 줄 입력은 "내일 3시 회의"(일정)·"장보기"(할 일)로 바로 넣습니다.
    /// </remarks>
    public sealed class DayScreen
    {
        #region Constants

        private const float AccentStripWidth = 10f;

        #endregion

        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly ScrollRect _scroll;
        private readonly Text _title;
        private readonly Button _todayButton;
        private readonly Button _settingsButton;
        private readonly InputField _quick;
        private readonly Button _quickButton;

        #endregion

        #region Events

        /// <summary>◀(-1) 또는 ▶(+1)을 눌렀습니다.</summary>
        public event Action<int> DayMoved;

        /// <summary>[오늘]을 눌렀습니다.</summary>
        public event Action TodayRequested;

        /// <summary>[설정]을 눌렀습니다.</summary>
        public event Action SettingsRequested;

        /// <summary>일정 줄을 눌렀습니다. 일정 Id 와 그 발생의 시작 시각.</summary>
        public event Action<long, DateTime> ScheduleOpened;

        /// <summary>[+ 새 일정]을 눌렀습니다.</summary>
        public event Action NewScheduleRequested;

        /// <summary>아래 한 줄 입력에서 [추가]를 눌렀습니다(일정 또는 할 일).</summary>
        public event Action<string> QuickSubmitted;

        /// <summary>할 일의 네모를 눌렀습니다. 할 일 Id.</summary>
        public event Action<long> TodoToggled;

        #endregion

        #region Initialization

        /// <param name="parent">화면을 놓을 곳(안전 영역).</param>
        public DayScreen(RectTransform parent)
        {
            _root = MobileUi.CreateRect("DayScreen", parent);
            MobileUi.Stretch(_root);
            Image background = MobileUi.CreateImage("Background", _root, MobileTheme.Panel);
            MobileUi.Stretch(background.rectTransform);

            //== 머리줄: 위에 붙고 높이 고정
            Image header = MobileUi.CreateImage("Header", _root, MobileTheme.TitleBar);
            RectTransform headerRect = header.rectTransform;
            MobileUi.AddEdgeLine(headerRect, false);
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.sizeDelta = new Vector2(0f, MobileTheme.HeaderHeight);
            headerRect.anchoredPosition = Vector2.zero;
            HorizontalLayoutGroup row = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            int padding = Mathf.RoundToInt(MobileTheme.Gap);
            row.padding = new RectOffset(padding, padding, padding, padding);
            row.spacing = MobileTheme.Gap;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = true;

            float buttonHeight = MobileTheme.HeaderHeight - MobileTheme.Gap * 2f;
            Button prev = MobileUi.CreateButton("Prev", header.transform, "◀", MobileTheme.TitleSize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, () => DayMoved?.Invoke(-1));
            MobileUi.SetSize(prev, buttonHeight, MobileTheme.HeaderButtonWidth);

            _title = MobileUi.CreateText("Title", header.transform, string.Empty, MobileTheme.TitleSize, MobileTheme.Ink, TextAnchor.MiddleCenter);
            MobileUi.SetBold(_title);
            MobileUi.SetSize(_title, buttonHeight);

            _todayButton = MobileUi.CreateButton("Today", header.transform, string.Empty, MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, () => TodayRequested?.Invoke());
            MobileUi.SetSize(_todayButton, buttonHeight, MobileTheme.HeaderButtonWidth * 1.3f);

            Button next = MobileUi.CreateButton("Next", header.transform, "▶", MobileTheme.TitleSize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, () => DayMoved?.Invoke(1));
            MobileUi.SetSize(next, buttonHeight, MobileTheme.HeaderButtonWidth);

            _settingsButton = MobileUi.CreateButton("Settings", header.transform, string.Empty, MobileTheme.SmallSize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, () => SettingsRequested?.Invoke());
            MobileUi.SetSize(_settingsButton, buttonHeight, MobileTheme.HeaderButtonWidth);

            //== 목록: 머리줄과 아래 입력 줄 사이를 채운다
            _list = MobileUi.CreateScrollList("List", _root, out _scroll);
            MobileUi.FillBelowHeader((RectTransform)_scroll.transform, MobileTheme.InputBarHeight);

            _quick = MobileUi.CreateInputBar(_root, string.Empty, string.Empty, text => QuickSubmitted?.Invoke(text), out _quickButton);
        }

        #endregion

        #region Properties

        public bool IsVisible
        {
            get { return _root.gameObject.activeSelf; }
            set { _root.gameObject.SetActive(value); }
        }

        #endregion

        #region Public API

        /// <summary>내용을 그립니다. 날짜가 바뀌었으면 목록을 맨 위로 올립니다.</summary>
        public void Show(DayAgenda agenda, bool scrollToTop)
        {
            string title = Texts.FormatDate(agenda.Day, "format.day_title");
            MobileUi.ApplyFont(_title);
            _title.text = agenda.IsToday ? title + " · " + Texts.Get("common.today") : title;
            Text todayLabel = _todayButton.GetComponentInChildren<Text>();
            MobileUi.ApplyFont(todayLabel);
            todayLabel.text = Texts.Get("common.today");
            _todayButton.gameObject.SetActive(agenda.IsToday == false);
            Text settingsLabel = _settingsButton.GetComponentInChildren<Text>();
            MobileUi.ApplyFont(settingsLabel);
            settingsLabel.text = Texts.Get("menu.settings");
            MobileUi.SetLabel(_quickButton, Texts.Get("todo.add"));
            if (_quick.placeholder is Text hint)
            {
                MobileUi.ApplyFont(hint);
                hint.text = Texts.Get("mobile.quick.placeholder");
            }

            MobileUi.ApplyFont(_quick.textComponent);

            MobileUi.Clear(_list);
            AddSection(Texts.Get("day.section.schedule"));
            if (agenda.Schedules.Count == 0)
            {
                AddEmpty(Texts.Get("day.schedule.empty"));
            }

            for (int i = 0; i < agenda.Schedules.Count; i++)
            {
                AddSchedule(agenda, agenda.Schedules[i]);
            }

            Button add = MobileUi.CreateButton("NewSchedule", _list, Texts.Get("schedule.new_button"), MobileTheme.SmallSize, MobileTheme.Panel, MobileTheme.RowPressed, MobileTheme.Accent, () => NewScheduleRequested?.Invoke());
            MobileUi.SetSize(add, MobileTheme.RowHeight * 0.75f);

            AddSection(Texts.Get("day.section.todo"));
            if (agenda.Todos.Count == 0)
            {
                AddEmpty(Texts.Get("day.todo.empty"));
            }

            for (int i = 0; i < agenda.Todos.Count; i++)
            {
                AddTodo(agenda.Todos[i], false);
            }

            AddSection(Texts.Get("day.section.done"));
            if (agenda.Done.Count == 0)
            {
                AddEmpty(Texts.Get("day.done.empty"));
            }

            for (int i = 0; i < agenda.Done.Count; i++)
            {
                AddTodo(agenda.Done[i], true);
            }

            if (scrollToTop)
            {
                Canvas.ForceUpdateCanvases();
                _scroll.verticalNormalizedPosition = 1f;
            }
        }

        #endregion

        #region Private Helpers

        private void AddSection(string text)
        {
            Text label = MobileUi.CreateText("Section", _list, text, MobileTheme.BodySize, MobileTheme.Ink);
            MobileUi.SetBold(label);
            label.alignment = TextAnchor.LowerLeft;
            MobileUi.SetSize(label, MobileTheme.SectionHeight);
        }

        private void AddEmpty(string text)
        {
            Text label = MobileUi.CreateText("Empty", _list, text, MobileTheme.SmallSize, MobileTheme.InkMuted);
            MobileUi.SetSize(label, MobileTheme.RowHeight * 0.7f);
        }

        /// <summary>하루 목록의 시각 글: '15:00', 종일·여러 날 일정은 '종일', '~ 12:00', '20:00 ~'. 홈 위젯도 씁니다.</summary>
        public static string FormatWhen(DayTimeLabel label, ScheduleOccurrence occurrence)
        {
            switch (label)
            {
                case DayTimeLabel.AllDay:
                    return Texts.Get("schedule.field.all_day");
                case DayTimeLabel.Until:
                    return "~ " + DateTimeInput.FormatTime(occurrence.EndAt);
                case DayTimeLabel.From:
                    return DateTimeInput.FormatTime(occurrence.StartAt) + " ~";
                default:
                    return DateTimeInput.FormatTime(occurrence.StartAt);
            }
        }

        //== [시각] 제목. 시각 글은 FormatWhen
        private void AddSchedule(DayAgenda agenda, ScheduleOccurrence occurrence)
        {
            ScheduleEntry entry = occurrence.Entry;
            string when = FormatWhen(agenda.TimeLabelOf(occurrence), occurrence);
            string title = string.IsNullOrEmpty(entry.Title) ? Texts.Get("schedule.untitled") : entry.Title;

            long id = entry.Id;
            DateTime startAt = occurrence.StartAt;
            Button row = MobileUi.CreateButton("Schedule", _list, string.Empty, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, () => ScheduleOpened?.Invoke(id, startAt));
            MobileUi.SetSize(row, MobileTheme.RowHeight);
            Text label = row.GetComponentInChildren<Text>();
            label.text = when + "   " + title;
            label.alignment = TextAnchor.MiddleLeft;
            float inset = MobileTheme.Padding * 0.75f;
            Inset(label.rectTransform, inset);
            label.rectTransform.offsetMin = new Vector2(inset + AccentStripWidth + MobileTheme.Gap, 0f);

            //== 왼쪽의 강조색 띠(데스크톱 일정 줄의 색 표시와 같은 자리)
            Image strip = MobileUi.CreateCard("Strip", row.transform, MobileTheme.Accent, AccentStripWidth * 0.5f);
            strip.raycastTarget = false;
            RectTransform stripRect = strip.rectTransform;
            stripRect.anchorMin = new Vector2(0f, 0f);
            stripRect.anchorMax = new Vector2(0f, 1f);
            stripRect.pivot = new Vector2(0f, 0.5f);
            stripRect.sizeDelta = new Vector2(AccentStripWidth, -MobileTheme.Gap * 2.5f);
            stripRect.anchoredPosition = new Vector2(inset, 0f);
        }

        //== [□] 시각 내용. 안 끝낸 할 일은 기한 시각, 한 일은 끝낸 시각을 앞에 쓴다
        private void AddTodo(TodoEntry todo, bool isDoneList)
        {
            Image row = MobileUi.CreateCard("Todo", _list, MobileTheme.Row);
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
            MobileUi.SetCheckbox(check, todo.IsDone);

            string text = todo.OneLineText;
            if (isDoneList && todo.DoneTicks > 0)
            {
                text = DateTimeInput.FormatTime(new DateTime(todo.DoneTicks)) + "   " + text;
            }
            else if (isDoneList == false && todo.DueTime.HasValue)
            {
                text = DateTimeInput.FormatTime(new DateTime(todo.DueTicks)) + "   " + text;
            }

            Text label = MobileUi.CreateText("Label", row.transform, text, MobileTheme.BodySize, todo.IsDone ? MobileTheme.InkMuted : MobileTheme.Ink);
            Inset(label.rectTransform, inset);
            label.rectTransform.offsetMin = new Vector2(inset * 2f + MobileTheme.CheckSize, 0f);
        }

        private static void Inset(RectTransform rect, float horizontal)
        {
            MobileUi.Stretch(rect);
            rect.offsetMin = new Vector2(horizontal, 0f);
            rect.offsetMax = new Vector2(-horizontal, 0f);
        }

        #endregion
    }
}
