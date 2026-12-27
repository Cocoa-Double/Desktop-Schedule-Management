using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 월 달력(위: 작은 달력, 아래: 고른 날의 일정 목록). 위에 [◀] 2026년 12월 [▶], 요일 줄, 그 달에 걸친 주만(4~6주).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 칸마다 날짜 숫자와 그날 걸친 일정 색 점(최대 3개)을 보입니다. 고른 날은 강조색 동그라미, 오늘은 강조색 굵은 숫자, 다른 달 날짜는 흐리게.
    /// 날짜를 누르면 DaySelected 로 알리고(앱이 고른 날을 바꿔 다시 그림), 아래 목록에서 일정을 누르면 ScheduleOpened, [＋ 새 일정]은 그날로 새 일정을 엽니다.
    /// </para>
    /// <para>여러 날 일정은 걸친 날마다 점을 찍습니다. Show 할 때마다 칸과 목록을 다시 만듭니다.</para>
    /// </remarks>
    public sealed class MonthScreen
    {
        #region Constants

        private const int MaxDots = 3;
        private const float WeekdayHeight = 64f;
        private const float CellHeight = 136f;
        private const float NumberSize = 92f;
        private const float DotSize = 14f;
        private const float NewButtonWidth = 300f;

        #endregion

        #region Fields

        private readonly RectTransform _root;
        private readonly Text _title;
        private readonly RectTransform _weekdays;
        private readonly RectTransform _grid;
        private readonly Text _dayTitle;
        private readonly Button _newButton;
        private readonly RectTransform _list;
        private readonly List<ScheduleOccurrence> _occurrences = new List<ScheduleOccurrence>();
        private readonly Dictionary<DateTime, List<Color>> _dots = new Dictionary<DateTime, List<Color>>();
        private DateTime _selected;

        #endregion

        #region Events

        /// <summary>◀(-1) 또는 ▶(+1).</summary>
        public event Action<int> MonthMoved;

        /// <summary>날짜 칸을 눌렀습니다.</summary>
        public event Action<DateTime> DaySelected;

        /// <summary>목록의 일정을 눌렀습니다(일정 Id, 그 발생의 시작).</summary>
        public event Action<long, DateTime> ScheduleOpened;

        /// <summary>[＋ 새 일정]을 눌렀습니다(고른 날).</summary>
        public event Action<DateTime> NewScheduleRequested;

        #endregion

        #region Initialization

        public MonthScreen(RectTransform parent)
        {
            _root = MobileUi.CreateRect("MonthScreen", parent);
            MobileUi.Stretch(_root);
            Image background = MobileUi.CreateImage("Background", _root, MobileTheme.Panel);
            MobileUi.Stretch(background.rectTransform);
            Image header = MobileUi.CreateHeader(_root);
            MobileUi.CreateHeaderButton(header.transform, "Prev", "◀", () => MonthMoved?.Invoke(-1));
            _title = MobileUi.CreateHeaderTitle(header.transform);
            MobileUi.CreateHeaderButton(header.transform, "Next", "▶", () => MonthMoved?.Invoke(1));

            RectTransform body = MobileUi.CreateRect("Body", _root);
            MobileUi.FillBelowHeader(body);
            VerticalLayoutGroup column = body.gameObject.AddComponent<VerticalLayoutGroup>();
            int padding = Mathf.RoundToInt(MobileTheme.Gap);
            column.padding = new RectOffset(padding, padding, padding, 0);
            column.spacing = 0f;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            _weekdays = CreateRow("Weekdays", body, WeekdayHeight);
            _grid = MobileUi.CreateRect("Grid", body);
            VerticalLayoutGroup weeks = _grid.gameObject.AddComponent<VerticalLayoutGroup>();
            weeks.childControlWidth = true;
            weeks.childControlHeight = true;
            weeks.childForceExpandWidth = true;
            weeks.childForceExpandHeight = false;

            //== 아래 목록 판(위만 둥근 흰 판, 남는 높이를 모두 차지)
            RectTransform panelSlot = MobileUi.CreateRect("PanelSlot", body);
            LayoutElement slotElement = panelSlot.gameObject.AddComponent<LayoutElement>();
            slotElement.flexibleHeight = 1f;
            Image panel = MobileUi.CreateCard("Panel", panelSlot, MobileTheme.Field, MobileTheme.Radius);
            RectTransform panelRect = panel.rectTransform;
            MobileUi.Stretch(panelRect);
            panelRect.offsetMin = new Vector2(-padding - MobileTheme.Line, -MobileTheme.Radius);
            panelRect.offsetMax = new Vector2(padding + MobileTheme.Line, -MobileTheme.Gap);

            RectTransform panelHeader = MobileUi.CreateRect("PanelHeader", panelRect);
            panelHeader.anchorMin = new Vector2(0f, 1f);
            panelHeader.anchorMax = new Vector2(1f, 1f);
            panelHeader.pivot = new Vector2(0.5f, 1f);
            panelHeader.sizeDelta = new Vector2(-MobileTheme.Padding * 2f, MobileTheme.RowHeight);
            panelHeader.anchoredPosition = new Vector2(0f, -MobileTheme.Gap);
            HorizontalLayoutGroup headerRow = panelHeader.gameObject.AddComponent<HorizontalLayoutGroup>();
            headerRow.childAlignment = TextAnchor.MiddleLeft;
            headerRow.spacing = MobileTheme.Gap;
            headerRow.childControlWidth = true;
            headerRow.childControlHeight = true;
            headerRow.childForceExpandWidth = false;
            headerRow.childForceExpandHeight = false;
            _dayTitle = MobileUi.CreateText("DayTitle", panelHeader, string.Empty, MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.MiddleLeft);
            MobileUi.SetBold(_dayTitle);
            LayoutElement dayTitleElement = _dayTitle.gameObject.AddComponent<LayoutElement>();
            dayTitleElement.flexibleWidth = 1f;
            _newButton = MobileUi.CreateButton("New", panelHeader, string.Empty, MobileTheme.SmallSize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, () => NewScheduleRequested?.Invoke(_selected));
            MobileUi.SetBold(_newButton.GetComponentInChildren<Text>());
            MobileUi.SetSize(_newButton, MobileTheme.RowHeight * 0.75f, NewButtonWidth);

            _list = MobileUi.CreateScrollList("List", panelRect, out ScrollRect scroll);
            RectTransform listRect = (RectTransform)scroll.transform;
            MobileUi.Stretch(listRect);
            listRect.offsetMin = new Vector2(0f, MobileTheme.Radius);
            listRect.offsetMax = new Vector2(0f, -(MobileTheme.RowHeight + MobileTheme.Gap));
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

        /// <param name="month">보일 달(1일).</param>
        /// <param name="selected">고른 날(아래 목록의 날).</param>
        /// <param name="today">오늘.</param>
        /// <param name="schedules">일정 전체(점 찍기).</param>
        /// <param name="agenda">고른 날의 내용(목록).</param>
        public void Show(DateTime month, DateTime selected, DateTime today, IReadOnlyList<ScheduleEntry> schedules, DayAgenda agenda)
        {
            month = new DateTime(month.Year, month.Month, 1);
            _selected = selected.Date;
            today = today.Date;
            DayOfWeek firstDay = Texts.Culture.DateTimeFormat.FirstDayOfWeek;
            DateTime gridStart = CalendarGrid.GetGridStart(month, firstDay);
            DateTime monthEnd = month.AddMonths(1);
            int weekCount = (int)Math.Ceiling((monthEnd - gridStart).TotalDays / 7.0);

            MobileUi.ApplyFont(_title);
            _title.text = Texts.FormatDate(month, "format.month_title");
            CollectDots(schedules, gridStart, weekCount * 7);

            MobileUi.Clear(_weekdays);
            string[] names = Texts.Culture.DateTimeFormat.AbbreviatedDayNames;
            for (int i = 0; i < 7; i++)
            {
                DayOfWeek day = (DayOfWeek)(((int)firstDay + i) % 7);
                Text label = MobileUi.CreateText("Weekday", _weekdays, names[(int)day], MobileTheme.SmallSize, WeekdayColor(day, true), TextAnchor.MiddleCenter);
                MobileUi.SetBold(label);
            }

            MobileUi.Clear(_grid);
            for (int week = 0; week < weekCount; week++)
            {
                RectTransform row = CreateRow("Week", _grid, CellHeight);
                for (int i = 0; i < 7; i++)
                {
                    AddCell(row, gridStart.AddDays(week * 7 + i), month, today);
                }
            }

            ShowList(agenda, today);
        }

        #endregion

        #region Private Helpers

        private static RectTransform CreateRow(string name, Transform parent, float height)
        {
            RectTransform row = MobileUi.CreateRect(name, parent);
            HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            MobileUi.SetSize(row, height);
            return row;
        }

        //== 날마다 걸친 일정의 색(종일·이른 시각 먼저)
        private void CollectDots(IReadOnlyList<ScheduleEntry> schedules, DateTime gridStart, int days)
        {
            _dots.Clear();
            _occurrences.Clear();
            if (schedules == null)
            {
                return;
            }

            DateTime gridEnd = gridStart.AddDays(days);
            ScheduleRecurrence.Collect(schedules, gridStart, gridEnd, _occurrences);
            _occurrences.Sort((a, b) =>
            {
                int byAllDay = b.Entry.IsAllDay.CompareTo(a.Entry.IsAllDay);
                return byAllDay != 0 ? byAllDay : a.StartAt.CompareTo(b.StartAt);
            });

            for (int i = 0; i < _occurrences.Count; i++)
            {
                ScheduleOccurrence occurrence = _occurrences[i];
                Color color = MobileUi.FromRgb(ScheduleColors.Get(occurrence.Entry.Color).Rgb);
                DateTime first = occurrence.StartAt.Date;
                //== 끝이 0시 정각이면 그날은 걸치지 않은 것으로 본다
                DateTime last = occurrence.EndAt > occurrence.StartAt ? occurrence.EndAt.AddTicks(-1).Date : first;
                for (DateTime day = first < gridStart ? gridStart : first; day <= last && day < gridEnd; day = day.AddDays(1))
                {
                    if (_dots.TryGetValue(day, out List<Color> colors) == false)
                    {
                        colors = new List<Color>();
                        _dots[day] = colors;
                    }

                    colors.Add(color);
                }
            }
        }

        private void AddCell(RectTransform row, DateTime date, DateTime month, DateTime today)
        {
            bool isInMonth = date.Month == month.Month && date.Year == month.Year;
            bool isSelected = date == _selected;
            bool isToday = date == today;
            Button cell = MobileUi.CreateButton("Day", row, string.Empty, MobileTheme.SmallSize, Color.clear, MobileTheme.Row, MobileTheme.Ink, () => DaySelected?.Invoke(date));
            cell.GetComponentInChildren<Text>().gameObject.SetActive(false);

            //== 숫자 동그라미(고른 날만 강조색)
            Image circle = MobileUi.CreateImage("Circle", cell.transform, Color.white);
            circle.raycastTarget = false;
            if (isSelected)
            {
                MobileSkin.Apply(circle, MobileTheme.Accent, Color.clear, NumberSize * 0.5f, 0f);
            }
            else
            {
                circle.color = Color.clear;
            }

            RectTransform circleRect = circle.rectTransform;
            circleRect.anchorMin = new Vector2(0.5f, 1f);
            circleRect.anchorMax = new Vector2(0.5f, 1f);
            circleRect.pivot = new Vector2(0.5f, 1f);
            circleRect.sizeDelta = new Vector2(NumberSize, NumberSize);
            circleRect.anchoredPosition = new Vector2(0f, -6f);

            Color ink = isSelected ? MobileTheme.InkOnAccent : isToday ? MobileTheme.Accent : WeekdayColor(date.DayOfWeek, isInMonth);
            Text number = MobileUi.CreateText("Number", circle.transform, date.Day.ToString(), MobileTheme.BodySize, ink, TextAnchor.MiddleCenter);
            MobileUi.Stretch(number.rectTransform);
            MobileUi.SetBold(number, isSelected || isToday);

            //== 일정 색 점
            if (isInMonth == false || _dots.TryGetValue(date, out List<Color> colors) == false)
            {
                return;
            }

            RectTransform dots = MobileUi.CreateRect("Dots", cell.transform);
            dots.anchorMin = new Vector2(0f, 0f);
            dots.anchorMax = new Vector2(1f, 0f);
            dots.pivot = new Vector2(0.5f, 0f);
            dots.sizeDelta = new Vector2(0f, DotSize);
            dots.anchoredPosition = new Vector2(0f, 12f);
            HorizontalLayoutGroup dotRow = dots.gameObject.AddComponent<HorizontalLayoutGroup>();
            dotRow.childAlignment = TextAnchor.MiddleCenter;
            dotRow.spacing = 6f;
            dotRow.childControlWidth = false;
            dotRow.childControlHeight = false;
            dotRow.childForceExpandWidth = false;
            dotRow.childForceExpandHeight = false;
            int count = Mathf.Min(colors.Count, MaxDots);
            for (int i = 0; i < count; i++)
            {
                Image dot = MobileUi.CreateImage("Dot", dots, Color.white);
                MobileSkin.Apply(dot, colors[i], Color.clear, DotSize * 0.5f, 0f);
                dot.raycastTarget = false;
                dot.rectTransform.sizeDelta = new Vector2(DotSize, DotSize);
            }
        }

        private void ShowList(DayAgenda agenda, DateTime today)
        {
            MobileUi.ApplyFont(_dayTitle);
            string title = Texts.FormatDate(_selected, "format.day_title");
            _dayTitle.text = _selected == today ? title + " · " + Texts.Get("common.today") : title;
            MobileUi.SetBold(_dayTitle);
            MobileUi.SetLabel(_newButton, Texts.Get("schedule.new_button"));

            MobileUi.Clear(_list);
            if (agenda == null || agenda.Schedules.Count == 0)
            {
                Text empty = MobileUi.CreateText("Empty", _list, Texts.Get("day.schedule.empty"), MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.MiddleLeft);
                MobileUi.SetSize(empty, MobileTheme.RowHeight);
                return;
            }

            for (int i = 0; i < agenda.Schedules.Count; i++)
            {
                ScheduleOccurrence occurrence = agenda.Schedules[i];
                ScheduleEntry entry = occurrence.Entry;
                string when = DayScreen.FormatWhen(agenda.TimeLabelOf(occurrence), occurrence);
                string name = string.IsNullOrEmpty(entry.Title) ? Texts.Get("schedule.untitled") : entry.Title;
                string dday = entry.IsDDay ? DayScreen.FormatDDay(occurrence.StartAt.Date, today) : null;
                long id = entry.Id;
                DateTime startAt = occurrence.StartAt;
                MobileUi.CreateScheduleRow(_list, when, name, MobileUi.FromRgb(ScheduleColors.Get(entry.Color).Rgb), dday, () => ScheduleOpened?.Invoke(id, startAt));
            }
        }

        //== 일요일 빨강, 토요일 파랑. 다른 달은 흐리게
        private static Color WeekdayColor(DayOfWeek day, bool isInMonth)
        {
            Color color = day == DayOfWeek.Sunday ? MobileTheme.Error : day == DayOfWeek.Saturday ? MobileTheme.Accent : MobileTheme.Ink;
            if (isInMonth == false)
            {
                color.a = 0.35f;
            }

            return color;
        }

        #endregion
    }
}
