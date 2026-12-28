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
    /// 내용은 DayAgenda 로 받아 Show 할 때마다 줄을 다시 씁니다(RowPool: 만들어 둔 줄의 글·색만 바꿈). 할 일 줄을 누르면 TodoToggled 로 알립니다.
    /// 일정 줄을 누르면 고치기, [+ 새 일정]은 새로 쓰기, 아래 한 줄 입력은 "내일 3시 회의"(일정)·"장보기"(할 일)로 바로 넣습니다.
    /// </remarks>
    public sealed class DayScreen
    {
        #region Constants

        private const float FloatingWidth = 330f;
        private const float FloatingHeight = 136f;
        private const float TodayChipHeight = 72f;

        #endregion

        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly ScrollRect _scroll;
        private readonly Text _title;
        private readonly Button _todayButton;
        private readonly Image _todayChip;
        private readonly Button _settingsButton;
        private readonly InputField _quick;
        private readonly Button _quickButton;
        private readonly Button _newButton;
        private readonly RectTransform _spacer;
        private readonly RowPool<TextRowView> _sections;
        private readonly RowPool<TextRowView> _empties;
        private readonly RowPool<ScheduleRowView> _schedules;
        private readonly RowPool<TodoRowView> _todos;
        private int _order;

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

        /// <summary>할 일의 글 쪽을 눌렀습니다(고치기). 할 일 Id.</summary>
        public event Action<long> TodoOpened;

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
            //== [설정][◀]  12월 28일 (월)  [▶][오늘]: 양쪽 단추 수를 같게 해 제목이 가운데에 온다
            Image header = MobileUi.CreateHeader(_root);
            _settingsButton = MobileUi.CreateHeaderIconButton(header.transform, "Settings", MobileIcon.Settings, () => SettingsRequested?.Invoke());
            MobileUi.CreateHeaderIconButton(header.transform, "Prev", MobileIcon.ChevronLeft, () => DayMoved?.Invoke(-1));
            _title = MobileUi.CreateHeaderTitle(header.transform, 2);
            MobileUi.CreateHeaderIconButton(header.transform, "Next", MobileIcon.ChevronRight, () => DayMoved?.Invoke(1));
            _todayButton = MobileUi.CreateHeaderButton(header.transform, "Today", string.Empty, () => TodayRequested?.Invoke());
            _todayButton.GetComponentInChildren<Text>().fontSize = MobileTheme.SmallSize;

            //== [오늘]은 흰 알약 칩(하늘색 머리줄 위 파란 글만으로는 잘 안 읽힘)
            _todayChip = MobileUi.CreateImage("Chip", _todayButton.transform, Color.white);
            MobileSkin.Apply(_todayChip, MobileTheme.Field, Color.clear, TodayChipHeight * 0.5f, 0f);
            _todayChip.raycastTarget = false;
            _todayChip.transform.SetAsFirstSibling();
            RectTransform chipRect = _todayChip.rectTransform;
            chipRect.anchorMin = new Vector2(0.5f, 0.5f);
            chipRect.anchorMax = new Vector2(0.5f, 0.5f);
            chipRect.sizeDelta = new Vector2(MobileTheme.HeaderButtonWidth - MobileTheme.Gap, TodayChipHeight);
            //== 칩이 눌림을 보인다(오늘일 때 흐림은 칩 색 알파로 하므로 꺼진 색도 흰색)
            _todayButton.targetGraphic = _todayChip;
            ColorBlock chipColors = _todayButton.colors;
            chipColors.normalColor = Color.white;
            chipColors.highlightedColor = Color.white;
            chipColors.selectedColor = Color.white;
            chipColors.pressedColor = new Color(0.78f, 0.87f, 0.95f, 1f);
            chipColors.disabledColor = Color.white;
            chipColors.fadeDuration = 0f;
            _todayButton.colors = chipColors;
            chipColors.fadeDuration = 0.08f;
            _todayButton.colors = chipColors;

            //== 목록: 머리줄과 아래 입력 줄 사이를 채운다
            _list = MobileUi.CreateScrollList("List", _root, out _scroll);
            MobileUi.FillBelowHeader((RectTransform)_scroll.transform, MobileTheme.InputBarHeight);
            _sections = new RowPool<TextRowView>(() => new TextRowView(_list, MobileTheme.SectionSize, MobileTheme.InkMuted, true, MobileTheme.SectionHeight, TextAnchor.LowerLeft), row => row.GameObject);
            _empties = new RowPool<TextRowView>(() => new TextRowView(_list, MobileTheme.SmallSize, MobileTheme.InkMuted, false, MobileTheme.RowHeight * 0.7f, TextAnchor.MiddleLeft), row => row.GameObject);
            _schedules = new RowPool<ScheduleRowView>(() => new ScheduleRowView(_list), row => row.GameObject);
            _todos = new RowPool<TodoRowView>(() => new TodoRowView(_list), row => row.GameObject);

            //== 떠 있는 새 일정 단추가 마지막 줄을 가리지 않게 맨 아래 빈칸
            _spacer = MobileUi.CreateRect("Spacer", _list);
            MobileUi.SetSize(_spacer, FloatingHeight + MobileTheme.Padding);

            _quick = MobileUi.CreateInputBar(_root, string.Empty, string.Empty, text => QuickSubmitted?.Invoke(text), out _quickButton);

            //== 떠 있는 [＋ 새 일정] 단추(입력 줄 위 오른쪽)
            _newButton = MobileUi.CreateButton("NewSchedule", _root, string.Empty, MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, () => NewScheduleRequested?.Invoke());
            MobileUi.SetButtonColors(_newButton, MobileTheme.Accent, MobileTheme.AccentPressed, FloatingHeight * 0.5f);
            MobileUi.SetBold(_newButton.GetComponentInChildren<Text>());
            RectTransform newRect = (RectTransform)_newButton.transform;
            newRect.anchorMin = new Vector2(1f, 0f);
            newRect.anchorMax = new Vector2(1f, 0f);
            newRect.pivot = new Vector2(1f, 0f);
            newRect.sizeDelta = new Vector2(FloatingWidth, FloatingHeight);
            newRect.anchoredPosition = new Vector2(-MobileTheme.Padding, MobileTheme.InputBarHeight + MobileTheme.Padding);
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
            _title.text = title;
            Text todayLabel = _todayButton.GetComponentInChildren<Text>();
            MobileUi.ApplyFont(todayLabel);
            todayLabel.text = Texts.Get("common.today");
            //== 오늘이면 [오늘]을 흐리게(자리는 남겨 제목이 움직이지 않게)
            todayLabel.color = agenda.IsToday ? MobileTheme.InkMuted : MobileTheme.Accent;
            MobileUi.SetBold(todayLabel, true);
            _todayChip.color = new Color(1f, 1f, 1f, agenda.IsToday ? 0.45f : 1f);
            float chipWidth = Mathf.Min(MobileTheme.HeaderButtonWidth - 8f, Mathf.Max(110f, todayLabel.preferredWidth + MobileTheme.Padding));
            _todayChip.rectTransform.sizeDelta = new Vector2(chipWidth, TodayChipHeight);
            _todayButton.interactable = agenda.IsToday == false;
            MobileUi.SetLabel(_newButton, Texts.Get("schedule.new_button"));
            //== 긴 언어(fr·ru 등)에서 두 줄로 꺾이지 않게 글 길이에 맞춰 넓힌다
            RectTransform newRect = (RectTransform)_newButton.transform;
            float newWidth = Mathf.Max(FloatingWidth, _newButton.GetComponentInChildren<Text>().preferredWidth + MobileTheme.Padding * 2.4f);
            newRect.sizeDelta = new Vector2(newWidth, FloatingHeight);
            MobileUi.SetLabel(_quickButton, Texts.Get("todo.add"));
            if (_quick.placeholder is Text hint)
            {
                MobileUi.ApplyFont(hint);
                hint.text = Texts.Get("mobile.quick.placeholder");
            }

            MobileUi.ApplyFont(_quick.textComponent);

            //== 줄은 지우지 않고 다시 쓴다(날짜를 넘길 때 깜빡임·끊김이 없게)
            _order = 0;
            _sections.Begin();
            _empties.Begin();
            _schedules.Begin();
            _todos.Begin();
            AddSection(Texts.Get("day.section.schedule"));
            if (agenda.Schedules.Count == 0)
            {
                AddEmpty(Texts.Get("day.schedule.empty"));
            }

            for (int i = 0; i < agenda.Schedules.Count; i++)
            {
                AddSchedule(agenda, agenda.Schedules[i]);
            }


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

            _sections.End();
            _empties.End();
            _schedules.End();
            _todos.End();
            _spacer.SetAsLastSibling();

            //== 목록 뿌리는 위쪽 고정이라 y=0 이 맨 위다(레이아웃을 미리 돌릴 필요 없음)
            if (scrollToTop)
            {
                _scroll.StopMovement();
                _list.anchoredPosition = new Vector2(_list.anchoredPosition.x, 0f);
            }
        }

        #endregion

        #region Private Helpers

        private void AddSection(string text)
        {
            _sections.Next(_order++).Bind(text);
        }

        private void AddEmpty(string text)
        {
            _empties.Next(_order++).Bind(text);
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
            string dday = entry.IsDDay ? FormatDDay(occurrence.StartAt.Date, DateTime.Now.Date) : null;
            Color color = MobileUi.FromRgb(ScheduleColors.Get(entry.Color).Rgb);
            _schedules.Next(_order++).Bind(when, title, color, dday, () => ScheduleOpened?.Invoke(id, startAt));
        }

        /// <summary>D-3, D-Day, D+2(데스크톱 일정 목록과 같음).</summary>
        public static string FormatDDay(DateTime date, DateTime today)
        {
            int days = (int)(date.Date - today.Date).TotalDays;
            return days == 0 ? "D-Day" : days > 0 ? "D-" + days : "D+" + (-days);
        }

        //== [□] 시각 내용. 안 끝낸 할 일은 기한 시각, 한 일은 끝낸 시각을 앞에 쓴다
        private void AddTodo(TodoEntry todo, bool isDoneList)
        {
            long id = todo.Id;
            string text = todo.OneLineText;
            if (isDoneList && todo.DoneTicks > 0)
            {
                text = DateTimeInput.FormatTime(new DateTime(todo.DoneTicks)) + "   " + text;
            }
            else if (isDoneList == false && todo.DueTime.HasValue)
            {
                text = DateTimeInput.FormatTime(new DateTime(todo.DueTicks)) + "   " + text;
            }

            _todos.Next(_order++).Bind(text, todo.IsDone, () => TodoToggled?.Invoke(id), () => TodoOpened?.Invoke(id));
        }

        #endregion
    }
}
