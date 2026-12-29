using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 화면 아래에서 올라오는 고르기 판의 바탕. 뒤를 어둡게 덮고, 바깥을 누르면 닫힙니다.
    /// </summary>
    /// <remarks>
    /// 판은 둥근 창(Panel 바탕, 창 틀 테두리 없음)이고 내용 높이만큼 자랍니다. 내용은 Content 에 위에서부터 쌓습니다.
    /// 판을 놓을 곳(parent)은 고르기를 여는 화면의 뿌리입니다. 열 때마다 맨 앞으로 올립니다.
    /// </remarks>
    public class MobileSheet
    {
        #region Fields

        private const float DimAlpha = 0.4f;
        private const float SlideSeconds = 0.18f;
        private const float SlideDistance = 480f;
        private const float HandleWidth = 120f;
        private const float HandleHeight = 12f;

        private static readonly List<MobileSheet> Opened = new List<MobileSheet>();

        private readonly RectTransform _root;
        private readonly RectTransform _content;
        private readonly Image _dim;
        private float _openedAt = -1f;

        #endregion

        #region Initialization

        protected MobileSheet(string name, RectTransform parent)
        {
            Image dim = MobileUi.CreateImage(name, parent, new Color(0f, 0f, 0f, DimAlpha));
            _dim = dim;
            _root = dim.rectTransform;
            MobileUi.Stretch(_root);
            Button outside = dim.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(Close);

            Image panel = MobileUi.CreateCard("Panel", _root, MobileTheme.Panel, MobileTheme.Radius);
            RectTransform panelRect = panel.rectTransform;
            panelRect.anchorMin = new Vector2(0f, 0f);
            panelRect.anchorMax = new Vector2(1f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.offsetMin = new Vector2(MobileTheme.Gap, MobileTheme.Gap);
            panelRect.offsetMax = new Vector2(-MobileTheme.Gap, MobileTheme.Gap);
            VerticalLayoutGroup column = MobileUi.AddColumnLayout(panel, MobileTheme.Gap);
            int padding = Mathf.RoundToInt(MobileTheme.Padding * 0.75f);
            column.padding = new RectOffset(padding, padding, padding, padding);
            ContentSizeFitter fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _content = panelRect;

            //== 위 가운데 손잡이(아래에서 올라온 판이라는 표시)
            RectTransform handleSlot = MobileUi.CreateRect("Handle", panelRect);
            MobileUi.SetSize(handleSlot, HandleHeight);
            Image handle = MobileUi.CreateImage("Bar", handleSlot, Color.white);
            MobileSkin.Apply(handle, MobileTheme.RowBorder, Color.clear, HandleHeight * 0.5f, 0f);
            handle.raycastTarget = false;
            MobileUi.Place(handle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(HandleWidth, HandleHeight), Vector2.zero);
            _root.gameObject.SetActive(false);
        }

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _root.gameObject.activeSelf; }
        }

        protected RectTransform Content
        {
            get { return _content; }
        }

        #endregion

        #region Public API

        public void Close()
        {
            Opened.Remove(this);
            _root.gameObject.SetActive(false);
        }

        /// <summary>화면을 다시 만들 때 지운 판들을 목록에서 뺍니다.</summary>
        public static void ForgetAll()
        {
            Opened.Clear();
        }

        /// <summary>열린 판이 하나라도 있는지(밀어 넘기기 등 아래 화면 조작을 막을 때).</summary>
        public static bool IsAnyOpen
        {
            get
            {
                for (int i = 0; i < Opened.Count; i++)
                {
                    if (Opened[i]._root != null && Opened[i].IsOpen)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>마지막에 연 판을 닫습니다(뒤로 가기). 닫았으면 true.</summary>
        public static bool CloseTopmost()
        {
            for (int i = Opened.Count - 1; i >= 0; i--)
            {
                MobileSheet sheet = Opened[i];
                Opened.RemoveAt(i);
                if (sheet._root != null && sheet.IsOpen)
                {
                    sheet.Close();
                    return true;
                }
            }

            return false;
        }

        #endregion

        #region Protected Helpers

        protected void Show()
        {
            bool wasOpen = IsOpen;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            Opened.Remove(this);
            Opened.Add(this);
            if (wasOpen == false)
            {
                _openedAt = Time.unscaledTime;
                Animate(0f);
            }
        }

        /// <summary>열리는 판을 아래에서 올리고 어두운 막을 짙게 합니다(0.18초). MobileApp.Update 에서 매 프레임 부릅니다.</summary>
        public static void TickAll(float now)
        {
            for (int i = 0; i < Opened.Count; i++)
            {
                MobileSheet sheet = Opened[i];
                if (sheet._openedAt < 0f || sheet._root == null)
                {
                    continue;
                }

                float t = Mathf.Clamp01((now - sheet._openedAt) / SlideSeconds);
                sheet.Animate(t);
                if (t >= 1f)
                {
                    sheet._openedAt = -1f;
                }
            }
        }

        private void Animate(float t)
        {
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            _dim.color = new Color(0f, 0f, 0f, DimAlpha * eased);
            Vector2 position = _content.anchoredPosition;
            _content.anchoredPosition = new Vector2(position.x, Mathf.Lerp(-SlideDistance, MobileTheme.Gap, eased));
        }

        protected static Text CreateCaption(Transform parent, string text)
        {
            Text caption = MobileUi.CreateText("Caption", parent, text, MobileTheme.SectionSize, MobileTheme.InkMuted, TextAnchor.LowerLeft);
            MobileUi.SetBold(caption);
            MobileUi.SetSize(caption, MobileTheme.SectionHeight * 0.6f);
            return caption;
        }

        /// <summary>고른 칸은 강조색, 아니면 흰 칸.</summary>
        protected static Button CreateCell(Transform parent, string label, bool isSelected, Action onClick)
        {
            Color background = isSelected ? MobileTheme.Accent : MobileTheme.Field;
            Color pressed = isSelected ? MobileTheme.AccentPressed : MobileTheme.RowPressed;
            Button cell = MobileUi.CreateButton("Cell", parent, label, MobileTheme.BodySize, background, pressed, isSelected ? MobileTheme.InkOnAccent : MobileTheme.Ink, onClick);
            if (isSelected)
            {
                MobileUi.SetBold(cell.GetComponentInChildren<Text>());
            }

            return cell;
        }

        /// <summary>만들어 둔 칸의 고름 표시를 바꿉니다(CreateCell 과 같은 색).</summary>
        protected static void ApplyCell(Button cell, bool isSelected)
        {
            MobileUi.SetButtonColors(cell, isSelected ? MobileTheme.Accent : MobileTheme.Field, isSelected ? MobileTheme.AccentPressed : MobileTheme.RowPressed);
            Text label = cell.GetComponentInChildren<Text>();
            label.color = isSelected ? MobileTheme.InkOnAccent : MobileTheme.Ink;
            MobileUi.SetBold(label, isSelected);
        }

        protected Button CreateCloseButton(Transform parent)
        {
            return MobileUi.CreateButton("Close", parent, Texts.Get("picker.close"), MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, Close);
        }

        #endregion
    }

    /// <summary>
    /// 날짜 고르기(달력). ◀ ▶ 로 달을 옮기고 날짜를 누르면 고르고 닫힙니다. [오늘]은 오늘을 고릅니다.
    /// </summary>
    public sealed class MobileDatePicker : MobileSheet
    {
        #region Constants

        private const int Weeks = 6;
        private const float CellHeight = 104f;
        private const float CellRadius = 16f;

        #endregion

        #region Fields

        private readonly Text _title;
        private readonly Text[] _weekdayLabels = new Text[7];
        private readonly Button[] _cells = new Button[Weeks * 7];
        private readonly Text[] _cellLabels = new Text[Weeks * 7];
        private readonly DateTime[] _cellDates = new DateTime[Weeks * 7];
        private readonly Button _todayButton;
        private readonly Button _clearButton;
        private readonly Button _closeButton;
        private Action<DateTime> _picked;
        private Action _cleared;
        private DateTime _month;
        private DateTime _selected;

        #endregion

        #region Initialization

        public MobileDatePicker(RectTransform parent) : base("DatePicker", parent)
        {
            RectTransform header = MobileUi.CreateRect("Header", Content);
            MobileUi.AddRowLayout(header, MobileTheme.Gap, TextAnchor.UpperLeft, false, true);
            MobileUi.SetSize(header, MobileTheme.RowHeight);
            Button prev = MobileUi.CreateButton("Prev", header, string.Empty, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, () => Move(-1));
            MobileUi.CreateIcon(prev.transform, MobileIcon.ChevronLeft, MobileTheme.Ink, 48f);
            MobileUi.SetSize(prev, MobileTheme.RowHeight, MobileTheme.HeaderButtonWidth);
            _title = MobileUi.CreateText("Title", header, string.Empty, MobileTheme.TitleSize, MobileTheme.Ink, TextAnchor.MiddleCenter);
            MobileUi.SetSize(_title, MobileTheme.RowHeight);
            Button next = MobileUi.CreateButton("Next", header, string.Empty, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, () => Move(1));
            MobileUi.CreateIcon(next.transform, MobileIcon.ChevronRight, MobileTheme.Ink, 48f);
            MobileUi.SetSize(next, MobileTheme.RowHeight, MobileTheme.HeaderButtonWidth);

            //== 요일 이름과 6주×7칸은 한 번만 만들고, 달을 옮기면 글·색만 바꾼다
            RectTransform weekdays = MobileUi.CreateEvenRow("Weekdays", Content, MobileTheme.SectionHeight * 0.7f, 0f);
            for (int i = 0; i < 7; i++)
            {
                _weekdayLabels[i] = MobileUi.CreateText("Weekday", weekdays, string.Empty, MobileTheme.SmallSize, MobileTheme.Ink, TextAnchor.MiddleCenter);
            }

            RectTransform grid = MobileUi.CreateRect("Grid", Content);
            MobileUi.AddColumnLayout(grid, 6f);
            for (int week = 0; week < Weeks; week++)
            {
                RectTransform row = MobileUi.CreateEvenRow("Week", grid, CellHeight, 6f);
                for (int i = 0; i < 7; i++)
                {
                    int index = week * 7 + i;
                    Button cell = MobileUi.CreateButton("Day", row, string.Empty, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, () => Pick(_cellDates[index]));
                    _cells[index] = cell;
                    _cellLabels[index] = cell.GetComponentInChildren<Text>();
                }
            }

            RectTransform buttons = MobileUi.CreateEvenRow("Buttons", Content, MobileTheme.RowHeight, MobileTheme.Gap);
            _todayButton = MobileUi.CreateButton("Today", buttons, string.Empty, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.AccentText, () => Pick(DateTime.Now.Date));
            _clearButton = MobileUi.CreateButton("Clear", buttons, string.Empty, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, Clear);
            _closeButton = CreateCloseButton(buttons);
        }

        #endregion

        #region Public API

        /// <param name="selected">처음 고른 날짜(그 달을 보임).</param>
        /// <param name="picked">고른 날짜를 받습니다.</param>
        /// <param name="clearLabel">[비우기] 단추 글(반복 끝처럼 날짜를 비울 수 있을 때). null 이면 단추 없음.</param>
        /// <param name="cleared">[비우기]를 눌렀을 때.</param>
        public void Open(DateTime selected, Action<DateTime> picked, string clearLabel = null, Action cleared = null)
        {
            _selected = selected.Date;
            _month = new DateTime(_selected.Year, _selected.Month, 1);
            _picked = picked;
            _cleared = cleared;
            _clearButton.gameObject.SetActive(cleared != null);
            if (cleared != null)
            {
                MobileUi.SetLabel(_clearButton, clearLabel ?? string.Empty);
            }

            MobileUi.SetLabel(_todayButton, Texts.Get("common.today"));
            MobileUi.SetLabel(_closeButton, Texts.Get("picker.close"));
            Rebuild();
            Show();
        }

        #endregion

        #region Private Helpers

        private void Move(int months)
        {
            _month = _month.AddMonths(months);
            Rebuild();
        }

        private void Pick(DateTime date)
        {
            Close();
            _picked?.Invoke(date.Date);
        }

        private void Clear()
        {
            Close();
            _cleared?.Invoke();
        }

        private void Rebuild()
        {
            DayOfWeek firstDay = Texts.Culture.DateTimeFormat.FirstDayOfWeek;
            DateTime gridStart = CalendarGrid.GetGridStart(_month, firstDay);
            DateTime today = DateTime.Now.Date;
            MobileUi.ApplyFont(_title);
            _title.text = Texts.FormatDate(_month, "format.month_title");
            MobileUi.SetBold(_title);

            string[] names = Texts.Culture.DateTimeFormat.AbbreviatedDayNames;
            for (int i = 0; i < 7; i++)
            {
                DayOfWeek day = (DayOfWeek)(((int)firstDay + i) % 7);
                Text label = _weekdayLabels[i];
                MobileUi.ApplyFont(label);
                label.text = names[(int)day];
                label.color = MobileTheme.WeekdayColor(day, true);
            }

            for (int i = 0; i < _cells.Length; i++)
            {
                DateTime date = gridStart.AddDays(i);
                BindCell(i, date, date == _selected, date == today, date.Month == _month.Month);
            }
        }

        //== 고른 날은 강조색 칸, 이번 달은 흰 칸, 다른 달은 바탕색 칸
        private void BindCell(int index, DateTime date, bool isSelected, bool isToday, bool isInMonth)
        {
            Color background = isSelected ? MobileTheme.Accent : isInMonth ? MobileTheme.Field : MobileTheme.Panel;
            Color ink = isSelected ? MobileTheme.InkOnAccent : MobileTheme.WeekdayColor(date.DayOfWeek, isInMonth);
            Color pressed = isSelected ? MobileTheme.AccentPressed : MobileTheme.RowPressed;
            Button cell = _cells[index];
            _cellDates[index] = date;
            MobileUi.SetButtonColors(cell, background, pressed, CellRadius);
            //== 오늘은 강조색 테두리(채우면 빨강·파랑 글이 잘 안 읽힘)
            if (isToday && isSelected == false)
            {
                MobileSkin.Apply(cell.image, background, MobileTheme.AccentText, CellRadius, MobileTheme.EdgeLine);
            }

            Text label = _cellLabels[index];
            label.color = ink;
            MobileUi.SetBold(label, isSelected || isToday);
            label.text = date.Day.ToString();
        }

        #endregion
    }

    /// <summary>
    /// 시각 고르기(데스크톱 TimeGrid 와 같은 칸). 시(00~23)를 누르면 그 칸만 고르고, 분(5분 단위)을 누르면 반영하고 닫힙니다.
    /// [확인]은 지금 고른 시·분으로 반영하고 [취소]·바깥·뒤로 가기는 바꾸지 않고 닫습니다.
    /// </summary>
    /// <remarks>칸은 처음 한 번만 만들고, 고를 때는 색만 바꿉니다.</remarks>
    public sealed class MobileTimePicker : MobileSheet
    {
        #region Constants

        private const int Columns = 6;
        private const int MinuteStep = 5;
        private const float CellHeight = 100f;

        #endregion

        #region Fields

        private readonly Text _hourCaption;
        private readonly Text _minuteCaption;
        private readonly Button[] _hourCells = new Button[24];
        private readonly Button[] _minuteCells = new Button[60 / MinuteStep];
        private readonly Button _cancelButton;
        private readonly Button _okButton;
        private Action<TimeSpan> _picked;
        private int _hour;
        private int _minute;

        #endregion

        #region Initialization

        public MobileTimePicker(RectTransform parent) : base("TimePicker", parent)
        {
            _hourCaption = CreateCaption(Content, string.Empty);
            RectTransform hours = CreateGrid("Hours");
            for (int row = 0; row < 4; row++)
            {
                RectTransform line = MobileUi.CreateEvenRow("Row", hours, CellHeight, 6f);
                for (int column = 0; column < Columns; column++)
                {
                    int value = row * Columns + column;
                    _hourCells[value] = CreateCell(line, value.ToString("00"), false, () => PickHour(value));
                }
            }

            _minuteCaption = CreateCaption(Content, string.Empty);
            RectTransform minutes = CreateGrid("Minutes");
            for (int row = 0; row < 2; row++)
            {
                RectTransform line = MobileUi.CreateEvenRow("Row", minutes, CellHeight, 6f);
                for (int column = 0; column < Columns; column++)
                {
                    int index = row * Columns + column;
                    int value = index * MinuteStep;
                    _minuteCells[index] = CreateCell(line, value.ToString("00"), false, () => PickMinute(value));
                }
            }

            RectTransform buttons = MobileUi.CreateEvenRow("Buttons", Content, MobileTheme.RowHeight, MobileTheme.Gap);
            _cancelButton = MobileUi.CreateButton("Cancel", buttons, string.Empty, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, Close);
            _okButton = MobileUi.CreateButton("Ok", buttons, string.Empty, MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, Confirm);
            MobileUi.SetBold(_okButton.GetComponentInChildren<Text>());
        }

        #endregion

        #region Public API

        /// <param name="selected">처음 고른 시각.</param>
        /// <param name="picked">고른 시각을 받습니다([확인] 또는 분을 눌렀을 때 한 번).</param>
        public void Open(TimeSpan selected, Action<TimeSpan> picked)
        {
            _hour = Mathf.Clamp(selected.Hours, 0, 23);
            _minute = Mathf.Clamp(selected.Minutes, 0, 59);
            _picked = picked;
            MobileUi.ApplyFont(_hourCaption);
            _hourCaption.text = Texts.Get("picker.hour");
            MobileUi.ApplyFont(_minuteCaption);
            _minuteCaption.text = Texts.Get("picker.minute");
            MobileUi.SetLabel(_cancelButton, Texts.Get("common.cancel"));
            MobileUi.SetLabel(_okButton, Texts.Get("picker.ok"));
            Refresh();
            Show();
        }

        #endregion

        #region Private Helpers

        private RectTransform CreateGrid(string name)
        {
            RectTransform grid = MobileUi.CreateRect(name, Content);
            MobileUi.AddColumnLayout(grid, 6f);
            return grid;
        }

        //== 5분 단위가 아닌 분(예: 17분)은 어느 칸도 고르지 않은 채 둔다
        private void Refresh()
        {
            for (int i = 0; i < _hourCells.Length; i++)
            {
                ApplyCell(_hourCells[i], i == _hour);
            }

            for (int i = 0; i < _minuteCells.Length; i++)
            {
                ApplyCell(_minuteCells[i], i * MinuteStep == _minute);
            }
        }

        private void PickHour(int hour)
        {
            _hour = hour;
            Refresh();
        }

        private void PickMinute(int minute)
        {
            _minute = minute;
            Confirm();
        }

        private void Confirm()
        {
            Close();
            _picked?.Invoke(new TimeSpan(_hour, _minute, 0));
        }

        #endregion
    }

    /// <summary>
    /// 목록에서 하나 고르기(알람 시각, 언어 등). 누르면 고르고 닫힙니다. 많으면 판 안에서 스크롤됩니다.
    /// </summary>
    public sealed class MobileChoicePicker : MobileSheet
    {
        #region Constants

        private const float MaxListHeight = 1100f;

        #endregion

        #region Fields

        private readonly Text _caption;
        private readonly RectTransform _list;
        private readonly LayoutElement _listSize;
        private readonly Button _closeButton;
        private readonly List<Button> _options = new List<Button>();
        private Action<int> _picked;

        #endregion

        #region Initialization

        public MobileChoicePicker(RectTransform parent) : base("ChoicePicker", parent)
        {
            _caption = CreateCaption(Content, string.Empty);
            _list = MobileUi.CreateScrollList("List", Content, out ScrollRect scroll);
            VerticalLayoutGroup layout = _list.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 0, 0);
            _listSize = scroll.gameObject.AddComponent<LayoutElement>();
            RectTransform buttons = MobileUi.CreateEvenRow("Buttons", Content, MobileTheme.RowHeight, MobileTheme.Gap);
            _closeButton = CreateCloseButton(buttons);
        }

        #endregion

        #region Public API

        /// <param name="title">판 위의 이름.</param>
        /// <param name="options">고를 글.</param>
        /// <param name="selected">지금 고른 순서(-1 이면 없음).</param>
        /// <param name="picked">고른 순서를 받습니다.</param>
        public void Open(string title, IReadOnlyList<string> options, int selected, Action<int> picked)
        {
            _picked = picked;
            MobileUi.ApplyFont(_caption);
            _caption.text = title ?? string.Empty;
            MobileUi.SetLabel(_closeButton, Texts.Get("picker.close"));

            //== 줄은 만들어 둔 것을 다시 쓴다(열 때마다 만들고 지우지 않게). 남는 줄은 끈다
            int count = options != null ? options.Count : 0;
            for (int i = 0; i < count; i++)
            {
                Button row = i < _options.Count ? _options[i] : CreateOption(i);
                if (row.gameObject.activeSelf == false)
                {
                    row.gameObject.SetActive(true);
                }

                ApplyCell(row, i == selected);
                row.GetComponentInChildren<Text>().text = options[i];
            }

            for (int i = count; i < _options.Count; i++)
            {
                _options[i].gameObject.SetActive(false);
            }

            float height = Mathf.Min(MaxListHeight, count * (MobileTheme.RowHeight + MobileTheme.Gap));
            _listSize.minHeight = height;
            _listSize.preferredHeight = height;
            _listSize.flexibleHeight = 0f;
            Show();
        }

        /// <summary>Open 과 같고, 이름과 고를 글을 현지화 키로 받아 지금 언어로 보입니다.</summary>
        public void OpenKeys(string titleKey, IReadOnlyList<string> optionKeys, int selected, Action<int> picked)
        {
            string[] labels = new string[optionKeys.Count];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = Texts.Get(optionKeys[i]);
            }

            Open(Texts.Get(titleKey), labels, selected, picked);
        }

        #endregion

        #region Private Helpers

        //== 목록의 index 번째 줄(왼쪽 맞춤 글, 줄 높이)
        private Button CreateOption(int index)
        {
            Button row = CreateCell(_list, string.Empty, false, () => Pick(index));
            Text label = row.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(MobileTheme.Padding * 0.6f, 0f);
            MobileUi.SetSize(row, MobileTheme.RowHeight);
            _options.Add(row);
            return row;
        }

        private void Pick(int index)
        {
            Close();
            _picked?.Invoke(index);
        }

        #endregion
    }

    /// <summary>
    /// 묻는 판: 글 한 줄과 [취소 쪽][하기 쪽] 두 단추. 하기 쪽을 누르면 닫고 confirmed 를 부릅니다(저장 안 하고 나가기 등).
    /// </summary>
    public sealed class MobileConfirmSheet : MobileSheet
    {
        #region Fields

        private readonly Text _message;
        private readonly Button _cancelButton;
        private readonly Button _confirmButton;
        private Action _confirmed;

        #endregion

        #region Initialization

        public MobileConfirmSheet(RectTransform parent) : base("ConfirmSheet", parent)
        {
            _message = MobileUi.CreateText("Message", Content, string.Empty, MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.MiddleLeft);
            LayoutElement size = MobileUi.SetSize(_message, MobileTheme.RowHeight);
            size.preferredHeight = -1f;
            RectTransform buttons = MobileUi.CreateEvenRow("Buttons", Content, MobileTheme.RowHeight, MobileTheme.Gap);
            _cancelButton = MobileUi.CreateButton("Cancel", buttons, string.Empty, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, Close);
            _confirmButton = MobileUi.CreateButton("Confirm", buttons, string.Empty, MobileTheme.BodySize, MobileTheme.Error, MobileTheme.ErrorPressed, MobileTheme.InkOnAccent, Confirm);
            MobileUi.SetBold(_confirmButton.GetComponentInChildren<Text>());
        }

        #endregion

        #region Public API

        public void Open(string message, string cancelLabel, string confirmLabel, Action confirmed)
        {
            _confirmed = confirmed;
            MobileUi.ApplyFont(_message);
            _message.text = message ?? string.Empty;
            MobileUi.SetLabel(_cancelButton, cancelLabel);
            MobileUi.SetLabel(_confirmButton, confirmLabel);
            Show();
        }

        #endregion

        #region Private Helpers

        private void Confirm()
        {
            Close();
            _confirmed?.Invoke();
        }

        #endregion
    }
}
