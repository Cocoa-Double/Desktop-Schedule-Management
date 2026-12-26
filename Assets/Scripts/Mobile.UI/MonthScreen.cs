using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 월 달력. 위에 [◀] 2026년 12월 [▶], 아래에 요일 줄과 6주 칸. 칸마다 날짜와 일정 제목 몇 개(넘치면 +N)를 보이고, 누르면 그날 하루 화면으로 갑니다.
    /// </summary>
    /// <remarks>
    /// 여러 날 일정은 걸친 날마다 보입니다. 오늘은 파란 테두리, 이번 달이 아닌 날은 흐리게. Show 할 때마다 칸을 다시 만듭니다(42칸).
    /// </remarks>
    public sealed class MonthScreen
    {
        #region Constants

        private const int Weeks = 6;
        private const int MaxLinesPerDay = 3;
        private const int LineSize = 26;
        private const float WeekdayHeight = 64f;

        #endregion

        #region Fields

        private readonly RectTransform _root;
        private readonly Text _title;
        private readonly RectTransform _weekdays;
        private readonly RectTransform _grid;
        private readonly List<ScheduleOccurrence> _occurrences = new List<ScheduleOccurrence>();
        private readonly List<string>[] _titles = new List<string>[Weeks * 7];

        #endregion

        #region Events

        /// <summary>◀(-1) 또는 ▶(+1).</summary>
        public event Action<int> MonthMoved;

        /// <summary>날짜 칸을 눌렀습니다.</summary>
        public event Action<DateTime> DaySelected;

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
            int padding = Mathf.RoundToInt(MobileTheme.Gap * 0.5f);
            column.padding = new RectOffset(padding, padding, padding, padding);
            column.spacing = 4f;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            _weekdays = MobileUi.CreateRect("Weekdays", body);
            HorizontalLayoutGroup weekdayRow = _weekdays.gameObject.AddComponent<HorizontalLayoutGroup>();
            weekdayRow.childControlWidth = true;
            weekdayRow.childControlHeight = true;
            weekdayRow.childForceExpandWidth = true;
            weekdayRow.childForceExpandHeight = true;
            MobileUi.SetSize(_weekdays, WeekdayHeight);

            _grid = MobileUi.CreateRect("Grid", body);
            VerticalLayoutGroup weeks = _grid.gameObject.AddComponent<VerticalLayoutGroup>();
            weeks.spacing = 4f;
            weeks.childControlWidth = true;
            weeks.childControlHeight = true;
            weeks.childForceExpandWidth = true;
            weeks.childForceExpandHeight = true;
            LayoutElement gridElement = _grid.gameObject.AddComponent<LayoutElement>();
            gridElement.flexibleHeight = 1f;
            gridElement.flexibleWidth = 1f;

            for (int i = 0; i < _titles.Length; i++)
            {
                _titles[i] = new List<string>();
            }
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
        /// <param name="today">오늘.</param>
        /// <param name="schedules">일정 전체.</param>
        public void Show(DateTime month, DateTime today, IReadOnlyList<ScheduleEntry> schedules)
        {
            month = new DateTime(month.Year, month.Month, 1);
            today = today.Date;
            DayOfWeek firstDay = Texts.Culture.DateTimeFormat.FirstDayOfWeek;
            DateTime gridStart = CalendarGrid.GetGridStart(month, firstDay);
            int days = Weeks * 7;

            _title.font = MobileUi.Font;
            _title.text = Texts.FormatDate(month, "format.month_title");
            CollectTitles(schedules, gridStart, days);

            MobileUi.Clear(_weekdays);
            string[] names = Texts.Culture.DateTimeFormat.AbbreviatedDayNames;
            for (int i = 0; i < 7; i++)
            {
                DayOfWeek day = (DayOfWeek)(((int)firstDay + i) % 7);
                Text label = MobileUi.CreateText("Weekday", _weekdays, names[(int)day], MobileTheme.SmallSize, WeekdayColor(day, true), TextAnchor.MiddleCenter);
                label.fontStyle = FontStyle.Bold;
            }

            MobileUi.Clear(_grid);
            for (int week = 0; week < Weeks; week++)
            {
                RectTransform row = MobileUi.CreateRect("Week", _grid);
                HorizontalLayoutGroup cells = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                cells.spacing = 4f;
                cells.childControlWidth = true;
                cells.childControlHeight = true;
                cells.childForceExpandWidth = true;
                cells.childForceExpandHeight = true;
                for (int i = 0; i < 7; i++)
                {
                    int index = week * 7 + i;
                    AddCell(row, gridStart.AddDays(index), month, today, _titles[index]);
                }
            }
        }

        #endregion

        #region Private Helpers

        //== 칸마다 그날 걸친 일정 제목을 모은다(종일·이른 시각 먼저)
        private void CollectTitles(IReadOnlyList<ScheduleEntry> schedules, DateTime gridStart, int days)
        {
            for (int i = 0; i < _titles.Length; i++)
            {
                _titles[i].Clear();
            }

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
                string title = string.IsNullOrEmpty(occurrence.Entry.Title) ? Texts.Get("schedule.untitled") : occurrence.Entry.Title;
                DateTime first = occurrence.StartAt.Date;
                //== 끝이 0시 정각이면 그날은 걸치지 않은 것으로 본다
                DateTime last = occurrence.EndAt > occurrence.StartAt ? occurrence.EndAt.AddTicks(-1).Date : first;
                for (DateTime day = first < gridStart ? gridStart : first; day <= last && day < gridEnd; day = day.AddDays(1))
                {
                    _titles[(int)(day - gridStart).TotalDays].Add(title);
                }
            }
        }

        private void AddCell(RectTransform row, DateTime date, DateTime month, DateTime today, List<string> titles)
        {
            bool isInMonth = date.Month == month.Month && date.Year == month.Year;
            bool isToday = date == today;
            Button cell = MobileUi.CreateButton("Day", row, string.Empty, LineSize, isToday ? MobileTheme.Frame : MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, () => DaySelected?.Invoke(date));
            Image cellImage = cell.image;
            if (isInMonth == false)
            {
                ColorBlock colors = cell.colors;
                colors.normalColor = MobileTheme.Panel;
                colors.highlightedColor = MobileTheme.Panel;
                colors.selectedColor = MobileTheme.Panel;
                cell.colors = colors;
            }

            //== 단추 가운데 글은 쓰지 않고 날짜·제목을 위에서부터 놓는다
            Text unused = cell.GetComponentInChildren<Text>();
            unused.gameObject.SetActive(false);

            Text number = MobileUi.CreateText("Number", cellImage.transform, date.Day.ToString(), MobileTheme.SmallSize, WeekdayColor(date.DayOfWeek, isInMonth), TextAnchor.UpperLeft);
            number.fontStyle = isToday ? FontStyle.Bold : FontStyle.Normal;
            RectTransform numberRect = number.rectTransform;
            numberRect.anchorMin = new Vector2(0f, 1f);
            numberRect.anchorMax = new Vector2(1f, 1f);
            numberRect.pivot = new Vector2(0.5f, 1f);
            numberRect.sizeDelta = new Vector2(-12f, 44f);
            numberRect.anchoredPosition = new Vector2(0f, -4f);

            if (titles.Count == 0)
            {
                return;
            }

            int shown = Mathf.Min(titles.Count, MaxLinesPerDay);
            string text = string.Empty;
            for (int i = 0; i < shown; i++)
            {
                text += (i > 0 ? "\n" : string.Empty) + titles[i];
            }

            if (titles.Count > shown)
            {
                text += "\n+" + (titles.Count - shown);
            }

            Text lines = MobileUi.CreateText("Titles", cellImage.transform, text, LineSize, isInMonth ? MobileTheme.Ink : MobileTheme.InkMuted, TextAnchor.UpperLeft);
            lines.horizontalOverflow = HorizontalWrapMode.Overflow;
            RectTransform linesRect = lines.rectTransform;
            MobileUi.Stretch(linesRect);
            linesRect.offsetMin = new Vector2(6f, 4f);
            linesRect.offsetMax = new Vector2(-2f, -50f);
            //== 칸 밖으로 넘친 글자를 자른다
            cellImage.gameObject.AddComponent<RectMask2D>();
        }

        private static Color WeekdayColor(DayOfWeek day, bool isInMonth)
        {
            Color color = day == DayOfWeek.Sunday ? MobileTheme.Error : day == DayOfWeek.Saturday ? MobileTheme.Accent : MobileTheme.Ink;
            if (isInMonth == false)
            {
                color.a = 0.4f;
            }

            return color;
        }

        #endregion
    }
}
