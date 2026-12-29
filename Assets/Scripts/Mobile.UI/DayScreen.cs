using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 하루 화면. 위에 [설정][◀] 날짜 [▶][오늘], 아래에 일정·할 일·한 일 목록(데스크톱 하루 탭과 같은 구성)을 그립니다.
    /// </summary>
    /// <remarks>
    /// 내용은 DayAgenda 로 받아 Show 할 때마다 줄을 다시 씁니다(RowPool: 만들어 둔 줄의 글·색만 바꿈). 할 일 줄을 누르면 TodoToggled 로 알립니다.
    /// 일정 줄을 누르면 고치기, [+ 새 일정]은 새로 쓰기, 아래 한 줄 입력은 "내일 3시 회의"(일정)·"장보기"(할 일)로 바로 넣습니다.
    /// </remarks>
    public sealed class DayScreen : MobileScreen
    {
        #region Constants

        private const float FloatingWidth = 330f;
        private const float FloatingHeight = 136f;
        private const float ShadowBlur = 24f;
        private const float ShadowOffset = 6f;
        private const float PlusSize = 48f;

        #endregion

        #region Fields

        private readonly RectTransform _list;
        private readonly ScrollRect _scroll;
        private readonly Text _title;
        private readonly HeaderTodayButton _today;
        private readonly InputField _quick;
        private readonly Button _quickButton;
        private readonly Button _newButton;
        private readonly Text _newLabel;
        private readonly RectTransform _newShadow;
        private readonly RectTransform _spacer;
        private readonly NekoCardView _nekoCard;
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
        public DayScreen(RectTransform parent) : base("DayScreen", parent)
        {
            //== 머리줄: [설정][◀]  12월 28일 (월)  [▶][오늘]
            _title = CreateDateNavigation(() => SettingsRequested?.Invoke(), days => DayMoved?.Invoke(days), () => TodayRequested?.Invoke(), out _today);

            //== 목록: 머리줄과 아래 입력 줄 사이를 채운다
            _list = MobileUi.CreateScrollList("List", Root, out _scroll);
            MobileUi.FillBelowHeader((RectTransform)_scroll.transform, MobileTheme.InputBarHeight);
            _sections = new RowPool<TextRowView>(() => new TextRowView(_list, MobileTheme.SectionSize, MobileTheme.InkMuted, true, MobileTheme.SectionHeight, TextAnchor.LowerLeft), row => row.GameObject);
            _empties = new RowPool<TextRowView>(() => new TextRowView(_list, MobileTheme.SmallSize, MobileTheme.InkMuted, false, MobileTheme.RowHeight * 0.7f, TextAnchor.MiddleLeft), row => row.GameObject);
            _schedules = new RowPool<ScheduleRowView>(() => new ScheduleRowView(_list), row => row.GameObject);
            _todos = new RowPool<TodoRowView>(() => new TodoRowView(_list), row => row.GameObject);
            _nekoCard = new NekoCardView(_list);

            //== 떠 있는 새 일정 단추가 마지막 줄을 가리지 않게 맨 아래 빈칸
            _spacer = MobileUi.CreateRect("Spacer", _list);
            MobileUi.SetSize(_spacer, FloatingHeight + MobileTheme.Padding);

            _quick = MobileUi.CreateInputBar(Root, string.Empty, string.Empty, text => QuickSubmitted?.Invoke(text), out _quickButton);

            //== 떠 있는 [＋ 새 일정] 단추(입력 줄 위 오른쪽)와 그 아래 부드러운 그림자(파란 줄 위에서도 떠 보이게)
            Vector2 bottomRight = new Vector2(1f, 0f);
            Image shadow = MobileUi.CreateImage("NewScheduleShadow", Root, MobileTheme.Shadow);
            shadow.sprite = MobileSkin.Shadow(FloatingHeight * 0.5f, ShadowBlur);
            shadow.type = Image.Type.Sliced;
            shadow.raycastTarget = false;
            _newShadow = shadow.rectTransform;
            _newShadow.anchorMin = bottomRight;
            _newShadow.anchorMax = bottomRight;
            _newShadow.pivot = bottomRight;
            _newButton = MobileUi.CreateButton("NewSchedule", Root, string.Empty, MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, () => NewScheduleRequested?.Invoke());
            MobileUi.SetButtonColors(_newButton, MobileTheme.Accent, MobileTheme.AccentPressed, FloatingHeight * 0.5f);
            _newLabel = _newButton.GetComponentInChildren<Text>();
            MobileUi.SetBold(_newLabel);
            MobileUi.Place((RectTransform)_newButton.transform, bottomRight, bottomRight, new Vector2(FloatingWidth, FloatingHeight), new Vector2(-MobileTheme.Padding, MobileTheme.InputBarHeight + MobileTheme.Padding));
            Image plus = MobileUi.CreateIcon(_newButton.transform, MobileIcon.Plus, MobileTheme.InkOnAccent, PlusSize);
            RectTransform plusRect = plus.rectTransform;
            plusRect.anchorMin = new Vector2(0f, 0.5f);
            plusRect.anchorMax = new Vector2(0f, 0.5f);
            plusRect.pivot = new Vector2(0f, 0.5f);
            plusRect.anchoredPosition = new Vector2(MobileTheme.Padding * 0.9f, 0f);
            _newLabel.rectTransform.offsetMin = new Vector2(MobileTheme.Padding * 0.9f + PlusSize, 0f);
            PlaceShadow();
        }

        #endregion

        #region Public API

        /// <summary>내용을 그립니다. 날짜가 바뀌었으면 목록을 맨 위로 올립니다.</summary>
        public void Show(DayAgenda agenda, bool scrollToTop)
        {
            //== [오늘] 단추가 긴 언어에서 넓어지면 제목 칸이 줄어드므로 단추를 먼저 맞춘다
            _today.Show(agenda.IsToday);
            MobileUi.SetHeaderTitle(_title, Texts.FormatDate(agenda.Day, "format.day_title"));
            //== 앞의 '+' 는 아이콘으로 그리므로 글에서 뺀다
            MobileUi.ApplyFont(_newLabel);
            _newLabel.text = Texts.Get("schedule.new_button").TrimStart('+', '＋', ' ');
            //== 긴 언어(fr·ru 등)에서 두 줄로 꺾이지 않게 글 길이에 맞춰 넓힌다
            RectTransform newRect = (RectTransform)_newButton.transform;
            float newWidth = Mathf.Max(FloatingWidth, _newLabel.preferredWidth + PlusSize + MobileTheme.Padding * 2.4f);
            if (newRect.sizeDelta.x != newWidth)
            {
                newRect.sizeDelta = new Vector2(newWidth, FloatingHeight);
                PlaceShadow();
            }

            MobileUi.SetLabelFitted(_quickButton, Texts.Get("todo.add"), MobileUi.InputBarButtonWidth);
            MobileUi.SetPlaceholder(_quick, Texts.Get("mobile.quick.placeholder"));

            //== 줄은 지우지 않고 다시 쓴다(날짜를 넘길 때 깜빡임·끊김이 없게)
            _order = 0;
            _sections.Begin();
            _empties.Begin();
            _schedules.Begin();
            _todos.Begin();

            //== 오늘을 볼 때만 맨 위에 Neko 가 다음 일정을 알려 준다
            bool isToday = agenda.IsToday;
            if (_nekoCard.GameObject.activeSelf != isToday)
            {
                _nekoCard.GameObject.SetActive(isToday);
            }

            if (isToday)
            {
                _nekoCard.Bind(DescribeNext(agenda));
                _nekoCard.GameObject.transform.SetSiblingIndex(_order++);
            }

            AddSection(Texts.Get("day.section.schedule"));
            if (agenda.Schedules.Count == 0)
            {
                AddEmpty(Texts.Get("day.schedule.empty"));
            }

            DateTime today = DateTime.Now.Date;
            for (int i = 0; i < agenda.Schedules.Count; i++)
            {
                AddSchedule(agenda, agenda.Schedules[i], today);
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

            if (scrollToTop)
            {
                MobileUi.ResetScroll(_scroll);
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

        //== [시각] 제목 (D-Day 배지)
        private void AddSchedule(DayAgenda agenda, ScheduleOccurrence occurrence, DateTime today)
        {
            long id = occurrence.Entry.Id;
            DateTime startAt = occurrence.StartAt;
            _schedules.Next(_order++).Bind(agenda, occurrence, today, () => ScheduleOpened?.Invoke(id, startAt));
        }

        //== 아직 끝나지 않은 첫 시각 일정(종일 일정은 빼고). 없으면 남은 일정이 없다는 말
        private static string DescribeNext(DayAgenda agenda)
        {
            DateTime now = DateTime.Now;
            for (int i = 0; i < agenda.Schedules.Count; i++)
            {
                ScheduleOccurrence occurrence = agenda.Schedules[i];
                if (occurrence.Entry.IsAllDay || occurrence.EndAt <= now)
                {
                    continue;
                }

                string key = occurrence.StartAt <= now ? "mobile.neko.now" : "mobile.neko.next";
                return Texts.Format(key, DateTimeInput.FormatTime(occurrence.StartAt), ScheduleText.TitleOf(occurrence.Entry));
            }

            return Texts.Get(agenda.Schedules.Count > 0 ? "mobile.neko.done" : "mobile.neko.free");
        }

        //== 그림자는 단추보다 번지는 만큼 크고 조금 아래에
        private void PlaceShadow()
        {
            RectTransform button = (RectTransform)_newButton.transform;
            _newShadow.sizeDelta = button.sizeDelta + new Vector2(ShadowBlur * 2f, ShadowBlur * 2f);
            _newShadow.anchoredPosition = button.anchoredPosition + new Vector2(ShadowBlur, -ShadowBlur - ShadowOffset);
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
