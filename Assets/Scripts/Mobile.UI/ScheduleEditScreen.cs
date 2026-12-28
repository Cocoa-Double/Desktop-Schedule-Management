using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 일정 쓰기·고치기 화면. 데스크톱 일정 탭과 같은 구성입니다: 왼쪽 이름 열 + 오른쪽 입력,
    /// 제목 / 종일·시작·끝·음력 / 색상·알람·공유 / 반복·D-Day·장소·링크(쓰는 것만 줄로, 나머지는 [＋] 칩) / 메모, 아래에 고정된 [저장].
    /// </summary>
    /// <remarks>
    /// <para>
    /// 고칠 때는 원래 일정을 복사해 고른 칸만 바꾸므로 이 화면에 없는 값(알람 소리, 구글 연동 표시 등)은 그대로 남습니다.
    /// 시작 날짜를 옮기면 끝 날짜도 같은 날 수만큼 옮기고, 시작 시각을 바꾸면 길이를 유지한 채 끝을 옮깁니다(데스크톱 ScheduleTab.SetStartDate·SetStart 와 같음).
    /// 저장 규칙(끝 ≥ 시작, 음력 범위, 반복 끝 ≥ 시작 날, 빈 장소·링크는 지움)도 데스크톱 ScheduleTab.Save 와 같습니다.
    /// </para>
    /// <para>
    /// 줄이 생기거나 없어지는 바꿈(음력·반복·칩·×·알람)은 제목과 메모 사이 줄만 다시 만듭니다. 그 전에 입력 칸의 글을 상태로 옮겨 두므로 쓰던 글은 남고,
    /// 제목·메모 칸은 처음 한 번만 만들어 그대로 씁니다.
    /// 삭제는 잘못 누르지 않게 4초 안에 한 번 더 눌러야 합니다.
    /// </para>
    /// </remarks>
    public sealed class ScheduleEditScreen
    {
        #region Constants

        private const float DeleteConfirmSeconds = 4f;
        private const float TimeButtonWidth = 250f;
        private const float FieldRowHeight = 120f;
        private const float FooterHeight = 160f;
        private const float ChipHeight = 88f;
        private const float FooterButtonHeight = 116f;

        private static readonly int[] AlarmChoices = { -1, 0, 5, 10, 30, 60, 1440, 10080 };

        private static readonly ScheduleRepeat[] Repeats =
        {
            ScheduleRepeat.None, ScheduleRepeat.Daily, ScheduleRepeat.Weekdays, ScheduleRepeat.Weekly, ScheduleRepeat.Monthly, ScheduleRepeat.Yearly
        };

        private static readonly string[] RepeatKeys =
        {
            "schedule.repeat.none", "schedule.repeat.daily", "schedule.repeat.weekdays", "schedule.repeat.weekly", "schedule.repeat.monthly", "schedule.repeat.yearly"
        };

        #endregion

        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly ScrollRect _scroll;
        private RectTransform _body;
        private Text _memoLabel;
        private readonly RectTransform _footer;
        private readonly Text _title;
        private readonly MobileDatePicker _datePicker;
        private readonly MobileTimePicker _timePicker;
        private readonly MobileChoicePicker _choicePicker;
        private readonly MobileConfirmSheet _confirm;
        private string _openSignature = string.Empty;
        private DateTime? _occurrenceDay;
        private InputField _titleField;
        private InputField _memoField;
        private InputField _locationField;
        private InputField _linkField;
        private Button _deleteButton;
        private readonly RectTransform _errorBanner;
        private readonly Text _error;

        private ScheduleEntry _source;
        private string _titleText = string.Empty;
        private string _memoText = string.Empty;
        private string _location = string.Empty;
        private string _link = string.Empty;
        private DateTime _startDate;
        private DateTime _endDate;
        private TimeSpan _startTime;
        private TimeSpan _endTime;
        private bool _isAllDay;
        private bool _isShared;
        private bool _isLunar;
        private bool _isDDay;
        private bool _showRepeat;
        private bool _showLocation;
        private bool _showLink;
        private int _repeatIndex;
        private DateTime? _repeatUntil;
        private string _color = string.Empty;
        private int _alarmMinutes;
        private string _errorText = string.Empty;
        private float _deleteArmedUntil = float.NegativeInfinity;

        #endregion

        #region Events

        /// <summary>[저장]. 고친 일정(새 일정이면 Id 0).</summary>
        public event Action<ScheduleEntry> SaveRequested;

        /// <summary>[삭제]를 두 번 눌렀습니다. 일정 Id.</summary>
        public event Action<long> DeleteRequested;

        /// <summary>[보내기]를 눌렀습니다(저장된 일정을 .ics 로 공유). 일정 Id.</summary>
        public event Action<long> SendRequested;

        public event Action Closed;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _root.gameObject.activeSelf; }
        }

        #endregion

        #region Initialization

        public ScheduleEditScreen(RectTransform parent)
        {
            _root = MobileUi.CreateRect("ScheduleEditScreen", parent);
            MobileUi.Stretch(_root);
            Image background = MobileUi.CreateImage("Background", _root, MobileTheme.Panel);
            MobileUi.Stretch(background.rectTransform);

            Image header = MobileUi.CreateHeader(_root);
            MobileUi.CreateHeaderIconButton(header.transform, "Back", MobileIcon.ChevronLeft, RequestClose);
            _title = MobileUi.CreateHeaderTitle(header.transform);

            _list = MobileUi.CreateScrollList("List", _root, out ScrollRect scroll);
            _scroll = scroll;
            MobileUi.FillBelowHeader((RectTransform)scroll.transform, FooterHeight);
            VerticalLayoutGroup listLayout = _list.GetComponent<VerticalLayoutGroup>();
            listLayout.spacing = MobileTheme.Gap * 0.5f;

            //== 아래에 고정된 단추 줄(위에 옅은 선)
            Image footer = MobileUi.CreateImage("Footer", _root, MobileTheme.Panel);
            _footer = footer.rectTransform;
            _footer.anchorMin = new Vector2(0f, 0f);
            _footer.anchorMax = new Vector2(1f, 0f);
            _footer.pivot = new Vector2(0.5f, 0f);
            _footer.sizeDelta = new Vector2(0f, FooterHeight);
            HorizontalLayoutGroup footerRow = footer.gameObject.AddComponent<HorizontalLayoutGroup>();
            int padding = Mathf.RoundToInt(MobileTheme.Padding);
            footerRow.padding = new RectOffset(padding, padding, Mathf.RoundToInt(MobileTheme.Gap * 1.25f), Mathf.RoundToInt(MobileTheme.Gap * 1.5f));
            footerRow.spacing = MobileTheme.Gap;
            footerRow.childControlWidth = true;
            footerRow.childControlHeight = true;
            footerRow.childForceExpandWidth = false;
            footerRow.childForceExpandHeight = true;
            MobileUi.AddEdgeLine(_footer, true).name = "Line";

            //== 오류·삭제 확인 글은 목록 끝이 아니라 단추 줄 바로 위에 띄운다(목록 끝은 스크롤해야 보여서 저장이 안 되는 이유를 모른다)
            Image banner = MobileUi.CreateImage("ErrorBanner", _root, MobileTheme.Panel);
            _errorBanner = banner.rectTransform;
            _errorBanner.anchorMin = new Vector2(0f, 0f);
            _errorBanner.anchorMax = new Vector2(1f, 0f);
            _errorBanner.pivot = new Vector2(0.5f, 0f);
            _errorBanner.anchoredPosition = new Vector2(0f, FooterHeight);
            _errorBanner.sizeDelta = new Vector2(0f, MobileTheme.RowHeight * 0.8f);
            _error = MobileUi.CreateText("Error", _errorBanner, string.Empty, MobileTheme.SmallSize, MobileTheme.Error, TextAnchor.MiddleLeft);
            MobileUi.Stretch(_error.rectTransform);
            _error.rectTransform.offsetMin = new Vector2(MobileTheme.Padding, 0f);
            _error.rectTransform.offsetMax = new Vector2(-MobileTheme.Padding, 0f);
            _errorBanner.gameObject.SetActive(false);

            _datePicker = new MobileDatePicker(_root);
            _timePicker = new MobileTimePicker(_root);
            _choicePicker = new MobileChoicePicker(_root);
            _confirm = new MobileConfirmSheet(_root);
            _root.gameObject.SetActive(false);
        }

        #endregion

        #region Public API

        /// <param name="entry">고칠 일정. null 이면 새 일정.</param>
        /// <param name="day">새 일정의 날짜.</param>
        public void Open(ScheduleEntry entry, DateTime day)
        {
            _source = entry;
            //== 반복 일정의 다른 날을 눌러 열었으면 그 날을 알려 준다(고치면 반복 전체가 바뀜)
            _occurrenceDay = entry != null && entry.IsRepeating && day.Date != entry.StartAt.Date ? day.Date : (DateTime?)null;
            _deleteArmedUntil = float.NegativeInfinity;
            ShowError(string.Empty);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            Load(entry, day);

            //== 지난번에 쓴 칸의 글이 새로 읽은 값을 덮지 않게 먼저 넣어 둔다(장소·링크 줄은 다시 만든다)
            if (_titleField != null)
            {
                _titleField.text = _titleText;
                _memoField.text = _memoText;
            }

            _locationField = null;
            _linkField = null;
            Rebuild();
            _openSignature = Signature();
            _scroll.StopMovement();
            _list.anchoredPosition = new Vector2(_list.anchoredPosition.x, 0f);
            if (entry == null)
            {
                _titleField.ActivateInputField();
            }
        }

        /// <summary>바꾼 것이 있으면 저장하지 않고 나갈지 묻고, 없으면 바로 닫습니다([◀]·뒤로 가기).</summary>
        public void RequestClose()
        {
            if (IsOpen == false)
            {
                return;
            }

            if (_confirm.IsOpen)
            {
                _confirm.Close();
                return;
            }

            CaptureFields();
            if (Signature() == _openSignature)
            {
                Close();
                return;
            }

            _confirm.Open(Texts.Get("mobile.discard.title"), Texts.Get("mobile.discard.stay"), Texts.Get("mobile.discard.leave"), Close);
        }

        public void Close()
        {
            if (_root.gameObject.activeSelf == false)
            {
                return;
            }

            _confirm.Close();
            _datePicker.Close();
            _timePicker.Close();
            _choicePicker.Close();
            _root.gameObject.SetActive(false);
            Closed?.Invoke();
        }

        public void ShowError(string message)
        {
            _errorText = message ?? string.Empty;
            _error.text = _errorText;
            _errorBanner.gameObject.SetActive(_errorText.Length > 0);
        }

        #endregion

        #region Private Helpers — 상태

        private void Load(ScheduleEntry entry, DateTime day)
        {
            bool isNew = entry == null;
            DateTime start = isNew ? day.Date.AddHours(Mathf.Clamp(DateTime.Now.Hour + 1, 9, 22)) : entry.StartAt;
            DateTime end = isNew ? start.AddHours(1) : entry.EndAt;
            _titleText = isNew ? string.Empty : entry.Title ?? string.Empty;
            _memoText = isNew ? string.Empty : entry.Memo ?? string.Empty;
            _isAllDay = isNew == false && entry.IsAllDay;
            _alarmMinutes = isNew ? 10 : entry.AlarmMinutesBefore;
            _isShared = isNew == false && entry.IsShared;
            _isLunar = isNew == false && entry.IsLunar;
            _isDDay = isNew == false && entry.IsDDay;
            _color = isNew ? string.Empty : entry.Color ?? string.Empty;
            _repeatIndex = isNew ? 0 : Mathf.Max(0, Array.IndexOf(Repeats, entry.Repeat));
            _showRepeat = _repeatIndex > 0;
            _repeatUntil = isNew ? null : entry.RepeatUntil;
            _location = isNew ? string.Empty : entry.Location ?? string.Empty;
            _link = isNew ? string.Empty : entry.Link ?? string.Empty;
            _showLocation = _location.Length > 0;
            _showLink = _link.Length > 0;

            _startDate = start.Date;
            _startTime = new TimeSpan(start.Hour, start.Minute, 0);
            if (_isAllDay)
            {
                //== 종일 일정의 끝은 마지막 날 23:59 또는 다음 날 0시로 저장돼 있다
                _endDate = end > start ? end.AddTicks(-1).Date : start.Date;
                DateTime later = start.AddHours(1);
                _endTime = new TimeSpan(later.Hour, later.Minute, 0);
            }
            else
            {
                _endDate = end.Date;
                _endTime = new TimeSpan(end.Hour, end.Minute, 0);
            }
        }

        //== 열 때와 비교해 바뀌었는지 볼 값(이 화면에서 고르는 모든 칸)
        private string Signature()
        {
            return string.Join("\u0001", new[]
            {
                _titleText, _memoText, _location, _link, _startDate.Ticks.ToString(), _endDate.Ticks.ToString(), _startTime.Ticks.ToString(), _endTime.Ticks.ToString(),
                _isAllDay ? "1" : "0", _isShared ? "1" : "0", _isLunar ? "1" : "0", _isDDay ? "1" : "0", _repeatIndex.ToString(), _repeatUntil.HasValue ? _repeatUntil.Value.Ticks.ToString() : "-",
                _color ?? string.Empty, _alarmMinutes.ToString()
            });
        }

        //== 다시 그리기 전에 입력 칸의 글을 상태로 옮긴다
        private void CaptureFields()
        {
            if (_titleField != null)
            {
                _titleText = _titleField.text;
            }

            if (_memoField != null)
            {
                _memoText = _memoField.text;
            }

            if (_locationField != null)
            {
                _location = _locationField.text;
            }

            if (_linkField != null)
            {
                _link = _linkField.text;
            }
        }

        #endregion

        #region Private Helpers — 그리기

        private void Rebuild()
        {
            CaptureFields();
            _locationField = null;
            _linkField = null;
            bool isNew = _source == null;
            MobileUi.ApplyFont(_title);
            MobileUi.ApplyFont(_error);
            _title.text = Texts.Get(isNew ? "schedule.edit.new" : "schedule.edit.existing");
            RefreshFixedRows();
            MobileUi.Clear(_body);
            if (_occurrenceDay.HasValue)
            {
                Text note = MobileUi.CreateText("Occurrence", _body, Texts.Format("mobile.edit.occurrence", Texts.FormatDate(_occurrenceDay.Value, "format.picker_date")), MobileTheme.SmallSize, MobileTheme.AccentText, TextAnchor.MiddleLeft);
                LayoutElement noteSize = MobileUi.SetSize(note, MobileTheme.RowHeight * 0.6f);
                noteSize.preferredHeight = -1f;
            }

            AddSeparator();

            //== 언제
            AddSwitch("schedule.field.all_day", _isAllDay, OnAllDayChanged);
            AddDateTimeRow("schedule.field.start", _startDate, _startTime, OpenStartDate, OpenStartTime);
            if (_isLunar)
            {
                AddHint(FormatLunar(_startDate));
            }

            AddDateTimeRow("schedule.field.end", _endDate, _endTime, OpenEndDate, OpenEndTime);
            AddSwitch("schedule.field.lunar", _isLunar, isOn =>
            {
                _isLunar = isOn;
                Rebuild();
            });
            AddSeparator();

            //== 색·알람·공유
            ScheduleColors.Swatch swatch = ScheduleColors.Get(_color);
            RectTransform colorRow = AddRow("schedule.field.color");
            AddDropdown(colorRow, ColorLabel(swatch), OpenColor);
            RectTransform alarmRow = AddRow("schedule.field.alarm");
            AddDropdown(alarmRow, FormatAlarm(_alarmMinutes), OpenAlarm);
            if (_alarmMinutes >= 0)
            {
                AddHint(FormatAlarmMoment());
            }

            AddSwitch("schedule.field.shared", _isShared, isOn => _isShared = isOn);

            //== 쓰는 것만 줄로: 반복, D-Day, 장소, 링크
            if (_showRepeat || _isDDay || _showLocation || _showLink)
            {
                AddSeparator();
            }

            if (_showRepeat)
            {
                AddRepeatRows();
            }

            if (_isDDay)
            {
                RectTransform row = AddRow("schedule.field.dday");
                Text hint = MobileUi.CreateText("DDay", row, Texts.Format("schedule.dday_hint", DayScreen.FormatDDay(_startDate, DateTime.Now.Date)), MobileTheme.SmallSize, MobileTheme.Ink, TextAnchor.MiddleLeft);
                Flex(hint.gameObject);
                AddRemove(row, () =>
                {
                    _isDDay = false;
                    Rebuild();
                });
            }

            if (_showLocation)
            {
                RectTransform row = AddRow("schedule.field.location");
                _locationField = MobileUi.CreateInputField("Location", row, string.Empty, MobileTheme.BodySize, false);
                _locationField.text = _location;
                Flex(_locationField.gameObject);
                AddRemove(row, () =>
                {
                    CaptureFields();
                    _location = string.Empty;
                    _showLocation = false;
                    _locationField = null;
                    Rebuild();
                });
            }

            if (_showLink)
            {
                RectTransform row = AddRow("schedule.field.link");
                _linkField = MobileUi.CreateInputField("Link", row, string.Empty, MobileTheme.BodySize, false);
                _linkField.text = _link;
                Flex(_linkField.gameObject);
                Button open = MobileUi.CreateButton("Open", row, Texts.Get("schedule.link.open"), MobileTheme.SmallSize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.AccentText, OpenLink);
                MobileUi.SetSize(open, FieldRowHeight, 150f);
                AddRemove(row, () =>
                {
                    CaptureFields();
                    _link = string.Empty;
                    _showLink = false;
                    _linkField = null;
                    Rebuild();
                });
            }

            AddChips();
            AddSeparator();

            BuildFooter(isNew);
        }

        /// <summary>
        /// 제목 칸과 메모 줄은 한 번만 만들고 그 사이(_body)만 다시 만듭니다. 스위치·칩을 눌러도 쓰던 칸이 없어졌다 생기지 않아 커서·한글 조합이 끊기지 않습니다.
        /// </summary>
        private void RefreshFixedRows()
        {
            if (_body == null)
            {
                _titleField = MobileUi.CreateInputField("Title", _list, string.Empty, MobileTheme.TitleSize, false);
                _titleField.text = _titleText;
                MobileUi.SetSize(_titleField, MobileTheme.RowHeight);

                _body = MobileUi.CreateRect("Body", _list);
                VerticalLayoutGroup bodyLayout = _body.gameObject.AddComponent<VerticalLayoutGroup>();
                bodyLayout.spacing = MobileTheme.Gap * 0.5f;
                bodyLayout.childControlWidth = true;
                bodyLayout.childControlHeight = true;
                bodyLayout.childForceExpandWidth = true;
                bodyLayout.childForceExpandHeight = false;

                //== 메모(이름은 위에 맞춤)
                RectTransform memoRow = AddRow("schedule.field.memo", MobileTheme.RowHeight * 2.4f, _list);
                memoRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
                _memoLabel = memoRow.GetComponentInChildren<Text>();
                _memoField = MobileUi.CreateInputField("Memo", memoRow, string.Empty, MobileTheme.BodySize, false);
                _memoField.lineType = InputField.LineType.MultiLineNewline;
                _memoField.textComponent.alignment = TextAnchor.UpperLeft;
                _memoField.textComponent.horizontalOverflow = HorizontalWrapMode.Wrap;
                RectTransform memoText = _memoField.textComponent.rectTransform;
                memoText.offsetMin = new Vector2(memoText.offsetMin.x, 16f);
                memoText.offsetMax = new Vector2(memoText.offsetMax.x, -16f);
                _memoField.text = _memoText;
                Flex(_memoField.gameObject);
            }

            //== 언어가 바뀌었을 수 있다
            Text placeholder = _titleField.placeholder as Text;
            if (placeholder != null)
            {
                MobileUi.ApplyFont(placeholder);
                placeholder.text = Texts.Get("schedule.field.title");
            }

            MobileUi.ApplyFont(_titleField.textComponent);
            MobileUi.ApplyFont(_memoField.textComponent);
            MobileUi.ApplyFont(_memoLabel);
            _memoLabel.text = Texts.Get("schedule.field.memo");
        }

        private void BuildFooter(bool isNew)
        {
            for (int i = _footer.childCount - 1; i >= 0; i--)
            {
                Transform child = _footer.GetChild(i);
                if (child.name != "Line" && child.gameObject.activeSelf)
                {
                    //== 지우기는 프레임 끝에 되므로 먼저 꺼서 이번 프레임 배치에서 뺀다
                    child.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(child.gameObject);
                }
            }

            _deleteButton = null;
            if (isNew == false)
            {
                _deleteButton = MobileUi.CreateButton("Delete", _footer, Texts.Get("common.delete"), MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Error, OnDelete);
                MobileUi.SetSize(_deleteButton, FooterButtonHeight, 220f);
                if (SendRequested != null)
                {
                    long id = _source.Id;
                    Button send = MobileUi.CreateButton("Send", _footer, Texts.Get("schedule.send"), MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, () => SendRequested?.Invoke(id));
                    MobileUi.SetSize(send, FooterButtonHeight, 220f);
                }
            }

            Button save = MobileUi.CreateButton("Save", _footer, Texts.Get("common.save"), MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, OnSave);
            MobileUi.SetBold(save.GetComponentInChildren<Text>());
            MobileUi.SetSize(save, FooterButtonHeight);
            Flex(save.gameObject);
        }

        //== [이름 열][내용] 한 줄. 내용을 놓을 곳을 돌려준다
        private RectTransform AddRow(string labelKey, float height = FieldRowHeight, Transform parent = null)
        {
            RectTransform row = MobileUi.CreateRect("Row", parent != null ? parent : _body);
            HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = MobileTheme.Gap;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            MobileUi.SetSize(row, height);
            Text label = MobileUi.CreateText("Label", row, Texts.Get(labelKey), MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.MiddleLeft);
            LayoutElement labelElement = label.gameObject.AddComponent<LayoutElement>();
            labelElement.minWidth = MobileTheme.LabelWidth;
            labelElement.preferredWidth = MobileTheme.LabelWidth;
            labelElement.flexibleWidth = 0f;
            if (height > FieldRowHeight)
            {
                label.alignment = TextAnchor.UpperLeft;
                label.rectTransform.offsetMax = new Vector2(0f, -24f);
            }

            return row;
        }

        //== 스위치는 늘어나지 않게(줄 높이 가운데)
        private void AddSwitch(string labelKey, bool isOn, Action<bool> onToggle)
        {
            RectTransform row = AddRow(labelKey);
            HorizontalLayoutGroup layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.childForceExpandHeight = false;
            MobileSwitch toggle = MobileUi.CreateSwitch(row, onToggle);
            toggle.IsOn = isOn;
            MobileUi.MakeRowToggle(row, toggle);
        }

        //== [날짜 ▼][시각 ▼]
        private void AddDateTimeRow(string labelKey, DateTime date, TimeSpan time, Action openDate, Action openTime)
        {
            RectTransform row = AddRow(labelKey);
            Button dateButton = AddDropdown(row, Texts.FormatDate(date, "format.picker_date"), openDate);
            if (_isAllDay == false)
            {
                Button timeButton = AddDropdown(row, DateTimeInput.FormatTime(date + time), openTime);
                LayoutElement element = timeButton.GetComponent<LayoutElement>();
                element.flexibleWidth = 0f;
                element.minWidth = TimeButtonWidth;
                element.preferredWidth = TimeButtonWidth;
            }

            dateButton.GetComponent<LayoutElement>().flexibleWidth = 1f;
        }

        //== 흰 칸에 왼쪽 글, 오른쪽 작은 ▼(눌러서 고르는 칸). 늘어나며 줄을 채운다
        private static Button AddDropdown(Transform parent, string text, Action onClick)
        {
            Button button = MobileUi.CreateButton("Dropdown", parent, text, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, onClick);
            MobileUi.SetButtonColors(button, MobileTheme.Field, MobileTheme.RowPressed);
            Image image = button.targetGraphic as Image;
            if (image != null)
            {
                MobileSkin.Apply(image, MobileTheme.Field, MobileTheme.FieldBorder, MobileTheme.SmallRadius, MobileTheme.Line);
            }

            Text label = button.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.rectTransform.offsetMin = new Vector2(28f, 0f);
            label.rectTransform.offsetMax = new Vector2(-60f, 0f);
            Image arrow = MobileUi.CreateIcon(button.transform, MobileIcon.ChevronDown, MobileTheme.InkMuted, 36f);
            RectTransform arrowRect = arrow.rectTransform;
            arrowRect.anchorMin = new Vector2(1f, 0.5f);
            arrowRect.anchorMax = new Vector2(1f, 0.5f);
            arrowRect.pivot = new Vector2(1f, 0.5f);
            arrowRect.sizeDelta = new Vector2(36f, 36f);
            arrowRect.anchoredPosition = new Vector2(-20f, 0f);
            Flex(button.gameObject);
            return button;
        }

        //== 줄 끝의 작은 × (그 항목 빼기)
        private static void AddRemove(Transform row, Action onClick)
        {
            Button remove = MobileUi.CreateButton("Remove", row, string.Empty, MobileTheme.TitleSize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.InkMuted, onClick);
            MobileUi.CreateIcon(remove.transform, MobileIcon.Close, MobileTheme.InkMuted, 48f);
            MobileUi.SetSize(remove, FieldRowHeight, FieldRowHeight);
        }

        //== 입력 열에 맞춘 작은 안내 글
        private void AddHint(string text)
        {
            RectTransform slot = MobileUi.CreateRect("HintRow", _body);
            MobileUi.SetSize(slot, 52f);
            Text hint = MobileUi.CreateText("Hint", slot, text, MobileTheme.SmallSize - 4, MobileTheme.InkMuted, TextAnchor.UpperLeft);
            MobileUi.Stretch(hint.rectTransform);
            hint.rectTransform.offsetMin = new Vector2(MobileTheme.LabelWidth + MobileTheme.Gap, 0f);
        }

        private void AddSeparator()
        {
            RectTransform slot = MobileUi.CreateRect("Separator", _body);
            MobileUi.SetSize(slot, MobileTheme.Gap * 2f);
            Image line = MobileUi.CreateImage("Line", slot, MobileTheme.RowBorder);
            line.raycastTarget = false;
            RectTransform rect = line.rectTransform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(0f, MobileTheme.Line);
        }

        //== 반복: [목록 ▼][×], 반복이면 [반복 끝] 줄과 안내
        private void AddRepeatRows()
        {
            RectTransform row = AddRow("schedule.field.repeat");
            AddDropdown(row, Texts.Get(RepeatKeys[Mathf.Clamp(_repeatIndex, 0, RepeatKeys.Length - 1)]), OpenRepeat);
            AddRemove(row, () =>
            {
                _repeatIndex = 0;
                _repeatUntil = null;
                _showRepeat = false;
                Rebuild();
            });
            if (_repeatIndex <= 0)
            {
                return;
            }

            ScheduleRepeat repeat = Repeats[_repeatIndex];
            if (_isLunar && (repeat == ScheduleRepeat.Monthly || repeat == ScheduleRepeat.Yearly))
            {
                AddHint(Texts.Get("schedule.lunar_repeat_hint"));
            }

            RectTransform untilRow = AddRow("schedule.field.repeat_until");
            string untilText = _repeatUntil.HasValue ? Texts.FormatDate(_repeatUntil.Value, "format.picker_date") : Texts.Get("schedule.repeat_until_hint");
            AddDropdown(untilRow, untilText, OpenRepeatUntil);
            if (_source != null && _source.IsRepeating)
            {
                AddHint(Texts.Get("schedule.repeat_edit_hint"));
            }
        }

        //== [+] 칩: 반복 · D-Day · 장소 · 링크 중 아직 줄이 없는 것
        private void AddChips()
        {
            if (_showRepeat && _isDDay && _showLocation && _showLink)
            {
                return;
            }

            AddSeparator();
            RectTransform row = MobileUi.CreateRect("Chips", _body);
            HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = MobileTheme.Gap;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            MobileUi.SetSize(row, ChipHeight);
            if (_showRepeat == false)
            {
                AddChip(row, "schedule.field.repeat", () =>
                {
                    _showRepeat = true;
                    Rebuild();
                    OpenRepeat();
                });
            }

            if (_isDDay == false)
            {
                AddChip(row, "schedule.field.dday", () =>
                {
                    _isDDay = true;
                    Rebuild();
                });
            }

            if (_showLocation == false)
            {
                AddChip(row, "schedule.field.location", () =>
                {
                    _showLocation = true;
                    Rebuild();
                });
            }

            if (_showLink == false)
            {
                AddChip(row, "schedule.field.link", () =>
                {
                    _showLink = true;
                    Rebuild();
                });
            }
        }

        private static void AddChip(Transform row, string key, Action onClick)
        {
            string text = "+ " + Texts.Get(key);
            Button chip = MobileUi.CreateButton("Chip", row, text, MobileTheme.SmallSize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, onClick);
            //== 칩은 알약 모양(높이의 반이 반지름)
            MobileUi.SetButtonColors(chip, MobileTheme.Row, MobileTheme.RowPressed, ChipHeight * 0.5f);
            Text label = chip.GetComponentInChildren<Text>();
            LayoutElement element = chip.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = label.preferredWidth + 56f;
            element.flexibleWidth = 0f;
        }

        private static void Flex(GameObject target)
        {
            LayoutElement element = target.GetComponent<LayoutElement>();
            if (element == null)
            {
                element = target.AddComponent<LayoutElement>();
            }

            element.flexibleWidth = 1f;
            element.minWidth = 0f;
        }

        #endregion

        #region Private Helpers — 고르기

        private void OpenStartDate()
        {
            _datePicker.Open(_startDate, SetStartDate);
        }

        private void OpenEndDate()
        {
            _datePicker.Open(_endDate, date =>
            {
                _endDate = date;
                Rebuild();
            });
        }

        private void OpenStartTime()
        {
            _timePicker.Open(_startTime, SetStartTime);
        }

        //== 하루 안쪽 일정(끝이 같은 날이거나, 다음 날 새벽으로 넘어간 것)이면 끝 날짜를 고를 때마다 다시 정한다.
        //   시각 고르기는 '시'를 누를 때도 알려 주므로, 한 번 다음 날로 올렸다고 그대로 두면 '시 → 분' 순서로 고르는 동안 하루가 붙어 버린다
        private void OpenEndTime()
        {
            bool isWithinDay = _endDate == _startDate || (_endDate == _startDate.AddDays(1) && _endTime <= _startTime);
            _timePicker.Open(_endTime, time =>
            {
                _endTime = time;
                if (isWithinDay)
                {
                    //== 끝이 시작보다 이르거나 같으면 다음 날 새벽까지로 본다(23:00 ~ 01:00)
                    _endDate = _endTime > _startTime ? _startDate : _startDate.AddDays(1);
                }

                Rebuild();
            });
        }

        //== 끝 날짜도 같은 날 수만큼 옮긴다(시작보다 앞서지 않게)
        private void SetStartDate(DateTime date)
        {
            int shift = (date.Date - _startDate).Days;
            _startDate = date.Date;
            DateTime newEnd = _endDate.AddDays(shift);
            _endDate = newEnd < _startDate ? _startDate : newEnd;
            Rebuild();
        }

        //== 길이를 유지한 채 끝을 옮긴다
        private void SetStartTime(TimeSpan time)
        {
            DateTime oldStart = _startDate + _startTime;
            DateTime oldEnd = _endDate + _endTime;
            TimeSpan duration = oldEnd > oldStart ? oldEnd - oldStart : TimeSpan.FromHours(1);
            DateTime newEnd = _startDate + time + duration;
            _startTime = time;
            _endDate = newEnd.Date;
            _endTime = newEnd.TimeOfDay;
            Rebuild();
        }

        private void OnAllDayChanged(bool isOn)
        {
            _isAllDay = isOn;
            if (_isAllDay && _alarmMinutes > 0 && _alarmMinutes < 1440)
            {
                _alarmMinutes = -1;
            }

            //== 시각을 다시 쓰게 되면 끝이 시작보다 늦도록 맞춘다
            if (_isAllDay == false && _endDate + _endTime <= _startDate + _startTime)
            {
                DateTime end = _startDate + _startTime + TimeSpan.FromHours(1);
                _endDate = end.Date;
                _endTime = end.TimeOfDay;
            }

            Rebuild();
        }

        private void OpenColor()
        {
            string[] labels = new string[ScheduleColors.All.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = ColorLabel(ScheduleColors.All[i]);
            }

            int selected = Mathf.Max(0, ScheduleColors.IndexOf(_color));
            _choicePicker.Open(Texts.Get("schedule.field.color"), labels, selected, index =>
            {
                _color = ScheduleColors.All[index].Id ?? string.Empty;
                Rebuild();
            });
        }

        private void OpenAlarm()
        {
            string[] labels = new string[AlarmChoices.Length];
            for (int i = 0; i < AlarmChoices.Length; i++)
            {
                labels[i] = FormatAlarm(AlarmChoices[i]);
            }

            _choicePicker.Open(Texts.Get("schedule.field.alarm"), labels, Array.IndexOf(AlarmChoices, _alarmMinutes), index =>
            {
                _alarmMinutes = AlarmChoices[index];
                Rebuild();
            });
        }

        private void OpenRepeat()
        {
            string[] labels = new string[RepeatKeys.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = Texts.Get(RepeatKeys[i]);
            }

            _choicePicker.Open(Texts.Get("schedule.field.repeat"), labels, _repeatIndex, index =>
            {
                _repeatIndex = index;
                if (index == 0)
                {
                    _repeatUntil = null;
                }

                Rebuild();
            });
        }

        private void OpenRepeatUntil()
        {
            DateTime shown = _repeatUntil ?? _startDate;
            _datePicker.Open(shown, date =>
            {
                _repeatUntil = date.Date;
                Rebuild();
            }, Texts.Get("picker.clear"), () =>
            {
                _repeatUntil = null;
                Rebuild();
            });
        }

        private void OpenLink()
        {
            CaptureFields();
            string url = ToOpenableUrl(_link);
            if (url != null)
            {
                Application.OpenURL(url);
            }
        }

        #endregion

        #region Private Helpers — 저장·삭제

        private void OnSave()
        {
            CaptureFields();
            string title = _titleText.Trim();
            if (title.Length == 0)
            {
                ShowError(Texts.Get("schedule.error.title"));
                return;
            }

            DateTime startAt;
            DateTime endAt;
            if (_isAllDay)
            {
                startAt = _startDate;
                endAt = _endDate.AddDays(1).AddMinutes(-1);
                if (_endDate < _startDate)
                {
                    ShowError(Texts.Get("schedule.error.end_before_start"));
                    return;
                }
            }
            else
            {
                startAt = _startDate + _startTime;
                endAt = _endDate + _endTime;
                //== 끝은 다른 날이어도 되지만 시작보다 앞일 수는 없다(같으면 그 시각 하나)
                if (endAt < startAt)
                {
                    ShowError(Texts.Get("schedule.error.end_before_start"));
                    return;
                }
            }

            if (_isLunar && LunarCalendar.TryToLunar(startAt, out _) == false)
            {
                ShowError(Texts.Get("schedule.error.lunar_range"));
                return;
            }

            ScheduleRepeat repeat = _showRepeat ? Repeats[Mathf.Clamp(_repeatIndex, 0, Repeats.Length - 1)] : ScheduleRepeat.None;
            DateTime? repeatUntil = repeat != ScheduleRepeat.None ? _repeatUntil : null;
            if (repeatUntil.HasValue && repeatUntil.Value.Date < _startDate)
            {
                ShowError(Texts.Get("schedule.error.repeat_until"));
                return;
            }

            ScheduleEntry entry = _source != null ? _source.Clone() : new ScheduleEntry();
            entry.Title = title;
            entry.StartAt = startAt;
            entry.EndAt = endAt;
            entry.IsAllDay = _isAllDay;
            entry.AlarmMinutesBefore = _alarmMinutes;
            entry.IsShared = _isShared;
            string memo = _memoText.Trim();
            entry.Memo = memo.Length > 0 ? memo : null;
            entry.Repeat = repeat;
            entry.RepeatUntil = repeatUntil;
            entry.IsLunar = _isLunar;
            entry.Color = string.IsNullOrEmpty(_color) ? null : _color;
            entry.IsDDay = _isDDay;
            entry.Location = _showLocation && string.IsNullOrWhiteSpace(_location) == false ? _location.Trim() : null;
            entry.Link = _showLink && string.IsNullOrWhiteSpace(_link) == false ? _link.Trim() : null;
            ShowError(string.Empty);
            SaveRequested?.Invoke(entry);
        }

        private void OnDelete()
        {
            if (_source == null)
            {
                return;
            }

            if (Time.unscaledTime > _deleteArmedUntil)
            {
                _deleteArmedUntil = Time.unscaledTime + DeleteConfirmSeconds;
                ShowError(Texts.Get(_source.IsRepeating ? "schedule.delete_confirm_series" : "schedule.delete_confirm"));
                if (_deleteButton != null)
                {
                    MobileUi.SetLabel(_deleteButton, Texts.Get("common.delete") + "?");
                }

                return;
            }

            DeleteRequested?.Invoke(_source.Id);
        }

        #endregion

        #region Private Helpers — 글

        private static string ColorLabel(ScheduleColors.Swatch swatch)
        {
            string name = Texts.Get("schedule.color." + (string.IsNullOrEmpty(swatch.Id) ? "default" : swatch.Id));
            return "<color=" + swatch.Hex + ">●</color>  " + name;
        }

        //== 12월 28일 (월) 08:50에 울려요 · 11시간 38분 뒤 (데스크톱과 같은 글)
        private string FormatAlarmMoment()
        {
            DateTime now = DateTime.Now;
            TimeSpan start = _isAllDay ? TimeSpan.Zero : _startTime;
            DateTime alarmAt = _startDate.Add(start).AddMinutes(-_alarmMinutes);
            string day = Texts.FormatDate(alarmAt, "format.day_title");
            string time = DateTimeInput.FormatTime(alarmAt);
            return alarmAt > now
                ? Texts.Format("schedule.alarm_at", day, time, FormatDuration(alarmAt - now))
                : Texts.Format("schedule.alarm_at_past", day, time);
        }

        //== 남은 시간: 1시간 안이면 분, 하루 안이면 시간(·분), 그보다 길면 일
        private static string FormatDuration(TimeSpan span)
        {
            int minutes = Math.Max(1, (int)Math.Ceiling(span.TotalMinutes));
            if (minutes < 60)
            {
                return Texts.Format("duration.minutes", minutes);
            }

            if (minutes < 24 * 60)
            {
                int hours = minutes / 60;
                int rest = minutes % 60;
                return rest == 0 ? Texts.Format("duration.hours", hours) : Texts.Format("duration.hours_minutes", hours, rest);
            }

            return Texts.Format("duration.days", (int)Math.Floor(span.TotalDays));
        }

        //== 음력 11월 14일 / 음력 윤2월 1일
        private static string FormatLunar(DateTime date)
        {
            if (LunarCalendar.TryToLunar(date, out LunarDate lunar) == false)
            {
                return Texts.Get("schedule.error.lunar_range");
            }

            return Texts.Format(lunar.IsLeapMonth ? "schedule.lunar_date_leap" : "schedule.lunar_date", lunar.Month, lunar.Day);
        }

        //== 주소로 열 수 있는 글이면 그 주소(데스크톱 ScheduleTab.ToOpenableUrl 과 같음)
        private static string ToOpenableUrl(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            string url = text.Trim();
            if (url.IndexOf(' ') >= 0)
            {
                return null;
            }

            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }

            return url.IndexOf('.') > 0 && url.IndexOf("://", StringComparison.Ordinal) < 0 ? "https://" + url : null;
        }

        private static string FormatAlarm(int minutes)
        {
            if (minutes < 0)
            {
                return Texts.Get("schedule.alarm.none");
            }

            if (minutes == 0)
            {
                return Texts.Get("schedule.alarm.on_time");
            }

            if (minutes % 10080 == 0)
            {
                return Texts.Format("schedule.alarm.weeks_before", minutes / 10080);
            }

            if (minutes % 1440 == 0)
            {
                return Texts.Format("schedule.alarm.days_before", minutes / 1440);
            }

            if (minutes % 60 == 0)
            {
                return Texts.Format("schedule.alarm.hours_before", minutes / 60);
            }

            return Texts.Format("schedule.alarm.minutes_before", minutes);
        }

        #endregion
    }
}
