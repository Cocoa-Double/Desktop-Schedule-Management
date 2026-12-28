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
    /// <para>
    /// 여러 날 일정은 걸친 날마다 점을 찍습니다. 칸은 달·일정·오늘·언어가 바뀔 때만 다시 만들고, 고른 날만 바뀌면 그 칸들의 동그라미와 글색만 고칩니다
    /// (누를 때마다 42칸을 새로 만들면 화면이 깜빡인다). 아래 목록은 늘 다시 만듭니다.
    /// </para>
    /// </remarks>
    public sealed class MonthScreen
    {
        #region Constants

        private const int MaxDots = 3;
        private const float WeekdayHeight = 64f;
        private const float CellHeight = 136f;
        private const float NumberSize = 92f;
        private const float DotSize = 14f;
        private const float DotGap = 6f;

        /// <summary>한 달이 걸치는 가장 많은 주 수.</summary>
        private const int MaxWeeks = 6;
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
        private readonly HeaderTodayButton _today;
        private RowPool<ScheduleRowView> _rows;
        private TextRowView _empty;
        private readonly List<ScheduleOccurrence> _occurrences = new List<ScheduleOccurrence>();
        private readonly Dictionary<DateTime, List<Color>> _dots = new Dictionary<DateTime, List<Color>>();
        private readonly List<Cell> _cells = new List<Cell>();
        private readonly List<GameObject> _weekRows = new List<GameObject>();
        private readonly List<Text> _weekdayLabels = new List<Text>();
        private DateTime _selected;
        private string _gridKey;

        #endregion

        #region Events

        /// <summary>◀(-1) 또는 ▶(+1).</summary>
        public event Action<int> MonthMoved;

        /// <summary>날짜 칸을 눌렀습니다.</summary>
        public event Action<DateTime> DaySelected;

        /// <summary>[오늘]을 눌렀습니다(이번 달·오늘로).</summary>
        public event Action TodayRequested;

        /// <summary>머리줄 톱니를 눌렀습니다.</summary>
        public event Action SettingsRequested;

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
            //== 하루 화면과 같은 머리줄: [설정][◀] 2026년 12월 [▶][오늘]
            MobileUi.CreateHeaderIconButton(header.transform, "Settings", MobileIcon.Settings, () => SettingsRequested?.Invoke());
            MobileUi.CreateHeaderIconButton(header.transform, "Prev", MobileIcon.ChevronLeft, () => MonthMoved?.Invoke(-1));
            _title = MobileUi.CreateHeaderTitle(header.transform, 2);
            MobileUi.CreateHeaderIconButton(header.transform, "Next", MobileIcon.ChevronRight, () => MonthMoved?.Invoke(1));
            _today = new HeaderTodayButton(header.transform, () => TodayRequested?.Invoke());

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
            _today.Show(selected.Date == today && month.Year == today.Year && month.Month == today.Month);

            string gridKey = BuildGridKey(month, today, firstDay, schedules);
            if (gridKey == _gridKey)
            {
                RefreshSelection(today);
                ShowList(agenda, today);
                return;
            }

            _gridKey = gridKey;
            MobileUi.ApplyFont(_title);
            _title.text = Texts.FormatDate(month, "format.month_title");
            CollectDots(schedules, gridStart, weekCount * 7);

            //== 요일 이름과 6주×7칸은 처음 한 번만 만들고, 달을 옮기면 글·색·점만 바꾼다
            EnsureGrid();
            string[] names = Texts.Culture.DateTimeFormat.AbbreviatedDayNames;
            for (int i = 0; i < 7; i++)
            {
                DayOfWeek day = (DayOfWeek)(((int)firstDay + i) % 7);
                Text label = _weekdayLabels[i];
                MobileUi.ApplyFont(label);
                MobileUi.SetBold(label);
                label.text = names[(int)day];
                label.color = WeekdayColor(day, true);
            }

            for (int week = 0; week < MaxWeeks; week++)
            {
                bool isShown = week < weekCount;
                if (_weekRows[week].activeSelf != isShown)
                {
                    _weekRows[week].SetActive(isShown);
                }

                for (int i = 0; i < 7 && isShown; i++)
                {
                    BindCell(_cells[week * 7 + i], gridStart.AddDays(week * 7 + i), month, today);
                }
            }

            ShowList(agenda, today);
        }

        #endregion

        #region Private Helpers

        //== 칸을 다시 만들어야 하는지 가리는 열쇠: 달, 오늘, 주 시작 요일, 언어, 일정 수와 마지막 수정 시각
        private static string BuildGridKey(DateTime month, DateTime today, DayOfWeek firstDay, IReadOnlyList<ScheduleEntry> schedules)
        {
            long latest = 0;
            int count = schedules != null ? schedules.Count : 0;
            for (int i = 0; i < count; i++)
            {
                latest = Math.Max(latest, schedules[i].UpdatedTicks);
            }

            return month.Ticks + "|" + today.Ticks + "|" + (int)firstDay + "|" + Texts.LanguageCode + "|" + count + "|" + latest;
        }

        //== 고른 날만 바뀌었을 때: 동그라미와 숫자 색만 고친다
        private void RefreshSelection(DateTime today)
        {
            for (int i = 0; i < _cells.Count; i++)
            {
                if (_cells[i].IsBound)
                {
                    ApplyCellState(_cells[i], today);
                }
            }
        }

        private void ApplyCellState(Cell cell, DateTime today)
        {
            bool isSelected = cell.Date == _selected;
            bool isToday = cell.Date == today;
            if (isSelected)
            {
                MobileSkin.Apply(cell.Circle, MobileTheme.Accent, Color.clear, NumberSize * 0.5f, 0f);
            }
            else if (isToday)
            {
                //== 오늘은 테두리 원(토요일 파란 숫자와 구별되게)
                MobileSkin.Apply(cell.Circle, new Color(MobileTheme.Accent.r, MobileTheme.Accent.g, MobileTheme.Accent.b, 0f), MobileTheme.AccentText, NumberSize * 0.5f, MobileTheme.EdgeLine);
            }
            else
            {
                cell.Circle.sprite = null;
                cell.Circle.color = Color.clear;
            }

            cell.Number.color = isSelected ? MobileTheme.InkOnAccent : isToday ? MobileTheme.AccentText : WeekdayColor(cell.Date.DayOfWeek, cell.IsInMonth);
            MobileUi.SetBold(cell.Number, isSelected || isToday);
        }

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

        private void EnsureGrid()
        {
            if (_weekRows.Count > 0)
            {
                return;
            }

            for (int i = 0; i < 7; i++)
            {
                _weekdayLabels.Add(MobileUi.CreateText("Weekday", _weekdays, string.Empty, MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.MiddleCenter));
            }

            for (int week = 0; week < MaxWeeks; week++)
            {
                RectTransform row = CreateRow("Week", _grid, CellHeight);
                _weekRows.Add(row.gameObject);
                for (int i = 0; i < 7; i++)
                {
                    _cells.Add(CreateCell(row));
                }
            }
        }

        private Cell CreateCell(RectTransform row)
        {
            Cell cell = new Cell();
            Button button = MobileUi.CreateButton("Day", row, string.Empty, MobileTheme.SmallSize, Color.clear, MobileTheme.Row, MobileTheme.Ink, () => DaySelected?.Invoke(cell.Date));
            button.GetComponentInChildren<Text>().gameObject.SetActive(false);

            //== 숫자 동그라미(고른 날은 강조색, 오늘은 테두리; ApplyCellState 가 칠함)
            cell.Circle = MobileUi.CreateImage("Circle", button.transform, Color.clear);
            cell.Circle.raycastTarget = false;
            RectTransform circleRect = cell.Circle.rectTransform;
            circleRect.anchorMin = new Vector2(0.5f, 1f);
            circleRect.anchorMax = new Vector2(0.5f, 1f);
            circleRect.pivot = new Vector2(0.5f, 1f);
            circleRect.sizeDelta = new Vector2(NumberSize, NumberSize);
            circleRect.anchoredPosition = new Vector2(0f, -6f);
            cell.Number = MobileUi.CreateText("Number", cell.Circle.transform, string.Empty, MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.MiddleCenter);
            MobileUi.Stretch(cell.Number.rectTransform);

            //== 일정 색 점 3개(가운데 정렬은 켜진 점 수로 위치를 정함)
            cell.Dots = new Image[MaxDots];
            for (int i = 0; i < MaxDots; i++)
            {
                Image dot = MobileUi.CreateImage("Dot", button.transform, Color.white);
                dot.raycastTarget = false;
                RectTransform dotRect = dot.rectTransform;
                dotRect.anchorMin = new Vector2(0.5f, 0f);
                dotRect.anchorMax = new Vector2(0.5f, 0f);
                dotRect.pivot = new Vector2(0.5f, 0f);
                dotRect.sizeDelta = new Vector2(DotSize, DotSize);
                dot.gameObject.SetActive(false);
                cell.Dots[i] = dot;
            }

            return cell;
        }

        private void BindCell(Cell cell, DateTime date, DateTime month, DateTime today)
        {
            cell.Date = date;
            cell.IsInMonth = date.Month == month.Month && date.Year == month.Year;
            cell.IsBound = true;
            MobileUi.ApplyFont(cell.Number);
            cell.Number.text = date.Day.ToString();
            ApplyCellState(cell, today);

            int count = 0;
            if (cell.IsInMonth && _dots.TryGetValue(date, out List<Color> colors))
            {
                count = Mathf.Min(colors.Count, MaxDots);
                for (int i = 0; i < count; i++)
                {
                    MobileSkin.Apply(cell.Dots[i], colors[i], Color.clear, DotSize * 0.5f, 0f);
                }
            }

            float width = count * DotSize + Mathf.Max(0, count - 1) * DotGap;
            for (int i = 0; i < MaxDots; i++)
            {
                bool isShown = i < count;
                Image dot = cell.Dots[i];
                if (dot.gameObject.activeSelf != isShown)
                {
                    dot.gameObject.SetActive(isShown);
                }

                if (isShown)
                {
                    dot.rectTransform.anchoredPosition = new Vector2(-width * 0.5f + DotSize * 0.5f + i * (DotSize + DotGap), 12f);
                }
            }
        }

        private void ShowList(DayAgenda agenda, DateTime today)
        {
            MobileUi.ApplyFont(_dayTitle);
            string title = Texts.FormatDate(_selected, "format.day_title");
            _dayTitle.text = _selected == today ? title + " · " + Texts.Get("common.today") : title;
            MobileUi.SetBold(_dayTitle);
            MobileUi.SetLabel(_newButton, Texts.Get("schedule.new_button"));
            //== 긴 언어에서 두 줄로 꺾이지 않게 글 길이에 맞춰 넓힌다
            float newWidth = Mathf.Max(NewButtonWidth, _newButton.GetComponentInChildren<Text>().preferredWidth + MobileTheme.Padding * 1.6f);
            MobileUi.SetSize(_newButton, MobileTheme.RowHeight * 0.75f, newWidth);

            //== 고른 날을 바꿀 때마다 줄을 만들지 않고 다시 쓴다
            if (_rows == null)
            {
                _rows = new RowPool<ScheduleRowView>(() => new ScheduleRowView(_list), row => row.GameObject);
                _empty = new TextRowView(_list, MobileTheme.SmallSize, MobileTheme.InkMuted, false, MobileTheme.RowHeight, TextAnchor.MiddleLeft);
            }

            _rows.Begin();
            bool isEmpty = agenda == null || agenda.Schedules.Count == 0;
            _empty.GameObject.SetActive(isEmpty);
            if (isEmpty)
            {
                _empty.Bind(Texts.Get("day.schedule.empty"));
                _empty.GameObject.transform.SetAsFirstSibling();
                _rows.End();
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
                _rows.Next(i).Bind(when, name, MobileUi.FromRgb(ScheduleColors.Get(entry.Color).Rgb), dday, () => ScheduleOpened?.Invoke(id, startAt));
            }

            _rows.End();
        }

        //== 일요일 빨강, 토요일 파랑. 다른 달은 흐리게
        private static Color WeekdayColor(DayOfWeek day, bool isInMonth)
        {
            Color color = day == DayOfWeek.Sunday ? MobileTheme.Error : day == DayOfWeek.Saturday ? MobileTheme.AccentText : MobileTheme.Ink;
            if (isInMonth == false)
            {
                color.a = 0.35f;
            }

            return color;
        }

        #endregion

        #region Nested Types

        //== 고른 날이 바뀔 때 고칠 칸의 그림들
        //== 만들어 둔 날짜 칸 하나(달을 옮기면 날짜·점만 바꿈)
        private sealed class Cell
        {
            public DateTime Date;
            public bool IsInMonth;
            public bool IsBound;
            public Image Circle;
            public Text Number;
            public Image[] Dots;
        }

        #endregion
    }
}
