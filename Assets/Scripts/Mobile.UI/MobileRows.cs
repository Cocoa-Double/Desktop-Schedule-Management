using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 목록 줄을 지우지 않고 다시 씁니다. Begin 뒤 Next 로 필요한 만큼 꺼내 Bind 하고, End 에서 남은 줄을 끕니다.
    /// </summary>
    /// <remarks>
    /// 날짜를 넘기거나 할 일을 체크할 때마다 줄 GameObject 를 만들고 지우면 프레임이 끊기고 쓰레기가 쌓입니다. 줄을 그대로 두고 글·색만 바꾸면
    /// Text·Image 는 값이 같을 때 다시 그리지 않으므로 거의 비용이 없습니다. 여러 종류의 줄이 섞이면 종류마다 풀을 두고, 꺼낼 때 순서(siblingIndex)를 맞춥니다.
    /// </remarks>
    public sealed class RowPool<T> where T : class
    {
        #region Fields

        private readonly List<T> _items = new List<T>();
        private readonly Func<T> _create;
        private readonly Func<T, GameObject> _gameObjectOf;
        private int _used;

        #endregion

        #region Initialization

        public RowPool(Func<T> create, Func<T, GameObject> gameObjectOf)
        {
            _create = create;
            _gameObjectOf = gameObjectOf;
        }

        #endregion

        #region Public API

        public void Begin()
        {
            _used = 0;
        }

        /// <summary>줄 하나를 꺼내 켜고, 목록에서 order 번째 자리에 둡니다.</summary>
        public T Next(int order)
        {
            T item;
            if (_used < _items.Count)
            {
                item = _items[_used];
            }
            else
            {
                item = _create();
                _items.Add(item);
            }

            _used++;
            GameObject go = _gameObjectOf(item);
            if (go.activeSelf == false)
            {
                go.SetActive(true);
            }

            if (go.transform.GetSiblingIndex() != order)
            {
                go.transform.SetSiblingIndex(order);
            }

            return item;
        }

        /// <summary>이번에 쓰지 않은 줄을 끕니다(레이아웃에서 빠짐).</summary>
        public void End()
        {
            for (int i = _used; i < _items.Count; i++)
            {
                GameObject go = _gameObjectOf(_items[i]);
                if (go.activeSelf)
                {
                    go.SetActive(false);
                }
            }
        }

        #endregion
    }

    /// <summary>
    /// 일정 한 줄: 왼쪽에 일정 색 띠, 흐린 시각, 제목, 오른쪽에 D-3 같은 배지(D-Day 당일은 강조색으로 채움). 하루·달력·찾기 화면이 함께 씁니다.
    /// </summary>
    public sealed class ScheduleRowView
    {
        #region Constants

        private const float StripWidth = 12f;
        private const float WhenWidth = 200f;
        private const float BadgeHeight = 52f;
        private const int BadgeTextSize = 30;
        private const string DDayText = "D-Day";

        #endregion

        #region Fields

        private readonly Image _strip;
        private readonly Text _when;
        private readonly Text _title;
        private readonly Image _badge;
        private readonly Text _badgeText;
        private Action _onClick;
        private Color _stripColor = Color.clear;
        private bool _isBadgeFilled;
        private float _titleRight = -1f;

        #endregion

        #region Initialization

        public ScheduleRowView(Transform parent)
        {
            Button = MobileUi.CreateButton("Schedule", parent, string.Empty, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, () => _onClick?.Invoke());
            MobileUi.SetSize(Button, MobileTheme.RowHeight);
            float inset = MobileTheme.RowInset;
            _strip = MobileUi.CreateImage("Strip", Button.transform, Color.white);
            _strip.raycastTarget = false;
            RectTransform stripRect = _strip.rectTransform;
            stripRect.anchorMin = new Vector2(0f, 0f);
            stripRect.anchorMax = new Vector2(0f, 1f);
            stripRect.pivot = new Vector2(0f, 0.5f);
            stripRect.sizeDelta = new Vector2(StripWidth, -MobileTheme.Gap * 3f);
            stripRect.anchoredPosition = new Vector2(inset, 0f);

            _when = Button.GetComponentInChildren<Text>();
            _when.fontSize = MobileTheme.SmallSize;
            _when.color = MobileTheme.InkMuted;
            _when.alignment = TextAnchor.MiddleLeft;
            //== 시각 칸은 너비가 정해져 있어 긴 글('Toute la journée')은 넘쳐 제목을 덮지 않고 칸 안에서 두 줄로 꺾는다(줄 높이에 두 줄까지 들어감)
            _when.horizontalOverflow = HorizontalWrapMode.Wrap;
            float whenLeft = inset + StripWidth + MobileTheme.Gap * 1.5f;
            RectTransform whenRect = _when.rectTransform;
            MobileUi.Stretch(whenRect);
            whenRect.anchorMax = new Vector2(0f, 1f);
            whenRect.pivot = new Vector2(0f, 0.5f);
            whenRect.sizeDelta = new Vector2(WhenWidth, 0f);
            whenRect.anchoredPosition = new Vector2(whenLeft, 0f);

            _title = MobileUi.CreateText("Title", Button.transform, string.Empty, MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.MiddleLeft);
            RectTransform titleRect = _title.rectTransform;
            MobileUi.Stretch(titleRect);
            titleRect.offsetMin = new Vector2(whenLeft + WhenWidth + MobileTheme.Gap, 0f);
            titleRect.offsetMax = new Vector2(-inset, 0f);
            MobileUi.SetSingleLine(_title);

            //== 오른쪽 D-Day 배지(글 길이에 맞춘 알약)
            _badge = MobileUi.CreateImage("Badge", Button.transform, Color.white);
            _badge.raycastTarget = false;
            MobileUi.Place(_badge.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(BadgeHeight * 2f, BadgeHeight), new Vector2(-inset, 0f));
            _badgeText = MobileUi.CreateText("Text", _badge.transform, string.Empty, BadgeTextSize, MobileTheme.AccentText, TextAnchor.MiddleCenter);
            _badgeText.horizontalOverflow = HorizontalWrapMode.Overflow;
            MobileUi.Stretch(_badgeText.rectTransform);
            ApplyBadgeStyle(false);
            _badge.gameObject.SetActive(false);
        }

        #endregion

        #region Properties

        public Button Button { get; }

        public GameObject GameObject
        {
            get { return Button.gameObject; }
        }

        #endregion

        #region Public API

        /// <summary>하루 목록(DayAgenda)의 일정 하나를 그립니다: 시각 글(ScheduleText.FormatWhen), 제목, 일정 색, D-Day 일정이면 배지.</summary>
        public ScheduleRowView Bind(DayAgenda agenda, ScheduleOccurrence occurrence, DateTime today, Action onClick)
        {
            ScheduleEntry entry = occurrence.Entry;
            string when = ScheduleText.FormatWhen(agenda.TimeLabelOf(occurrence), occurrence);
            string dday = entry.IsDDay ? ScheduleText.FormatDDay(occurrence.StartAt.Date, today) : null;
            return Bind(when, ScheduleText.TitleOf(entry), MobileUi.FromRgb(ScheduleColors.Get(entry.Color).Rgb), dday, onClick);
        }

        public ScheduleRowView Bind(string when, string title, Color color, string suffix, Action onClick)
        {
            _onClick = onClick;
            MobileUi.ApplyFont(_when);
            MobileUi.ApplyFont(_title);
            _when.text = when ?? string.Empty;
            _title.text = title ?? string.Empty;
            bool hasBadge = string.IsNullOrEmpty(suffix) == false;
            _badge.gameObject.SetActive(hasBadge);
            float titleRight = MobileTheme.RowInset;
            if (hasBadge)
            {
                MobileUi.ApplyFont(_badgeText);
                MobileUi.SetBold(_badgeText, true);
                _badgeText.text = suffix;
                ApplyBadgeStyle(suffix == DDayText);
                float badgeWidth = Mathf.Max(BadgeHeight * 1.6f, _badgeText.preferredWidth + BadgeHeight * 0.8f);
                _badge.rectTransform.sizeDelta = new Vector2(badgeWidth, BadgeHeight);
                titleRight += badgeWidth + MobileTheme.Gap;
            }

            //== 같은 값이면 RectTransform 을 건드리지 않는다(레이아웃 다시 계산을 피함)
            if (_titleRight != titleRight)
            {
                _titleRight = titleRight;
                _title.rectTransform.offsetMax = new Vector2(-titleRight, _title.rectTransform.offsetMax.y);
            }

            if (_stripColor != color)
            {
                _stripColor = color;
                MobileSkin.Apply(_strip, color, Color.clear, StripWidth * 0.5f, 0f);
            }

            return this;
        }

        #endregion

        #region Private Helpers

        //== 보통은 흰 바탕 + 하늘색 테두리 + 파란 글, 당일은 강조색 바탕 + 흰 글
        private void ApplyBadgeStyle(bool isFilled)
        {
            if (_isBadgeFilled == isFilled && _badge.sprite != null)
            {
                return;
            }

            _isBadgeFilled = isFilled;
            if (isFilled)
            {
                MobileSkin.Apply(_badge, MobileTheme.Accent, Color.clear, BadgeHeight * 0.5f, 0f);
                _badgeText.color = MobileTheme.InkOnAccent;
            }
            else
            {
                MobileSkin.Apply(_badge, MobileTheme.Field, MobileTheme.RowBorder, BadgeHeight * 0.5f, MobileTheme.Line);
                _badgeText.color = MobileTheme.AccentText;
            }
        }

        #endregion
    }

    /// <summary>
    /// 할 일 한 줄: [□] 글. 네모 쪽(왼쪽 넓은 칸)을 누르면 체크가 바뀌고, 글 쪽을 누르면 고치기를 엽니다(열 곳이 없으면 줄 어디를 눌러도 체크).
    /// </summary>
    public sealed class TodoRowView
    {
        #region Fields

        private readonly Button _check;
        private readonly Text _label;
        private Action _onToggle;
        private Action _onOpen;

        #endregion

        #region Initialization

        public TodoRowView(Transform parent)
        {
            Button = MobileUi.CreateButton("Todo", parent, string.Empty, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, OnRowClicked);
            MobileUi.SetSize(Button, MobileTheme.RowHeight);
            float inset = MobileTheme.RowInset;
            _check = MobileUi.CreateButton("Check", Button.transform, string.Empty, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, null);
            _check.image.raycastTarget = false;
            MobileUi.Place(_check.image.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(MobileTheme.CheckSize, MobileTheme.CheckSize), new Vector2(inset, 0f));

            //== 네모만 누르기엔 작으므로 왼쪽 칸 전체(줄 높이만큼)를 체크 영역으로
            Button checkHit = MobileUi.CreateButton("CheckHit", Button.transform, string.Empty, MobileTheme.BodySize, Color.clear, Color.clear, MobileTheme.Ink, () => _onToggle?.Invoke());
            RectTransform hitRect = (RectTransform)checkHit.transform;
            hitRect.anchorMin = new Vector2(0f, 0f);
            hitRect.anchorMax = new Vector2(0f, 1f);
            hitRect.pivot = new Vector2(0f, 0.5f);
            hitRect.sizeDelta = new Vector2(inset * 2f + MobileTheme.CheckSize, 0f);
            hitRect.anchoredPosition = Vector2.zero;

            _label = Button.GetComponentInChildren<Text>();
            _label.alignment = TextAnchor.MiddleLeft;
            RectTransform labelRect = _label.rectTransform;
            MobileUi.Stretch(labelRect);
            labelRect.offsetMin = new Vector2(inset + MobileTheme.CheckSize + MobileTheme.Gap * 1.5f, 0f);
            labelRect.offsetMax = new Vector2(-inset, 0f);
            MobileUi.SetSingleLine(_label);
        }

        #endregion

        #region Properties

        public Button Button { get; }

        public GameObject GameObject
        {
            get { return Button.gameObject; }
        }

        #endregion

        #region Public API

        public TodoRowView Bind(string text, bool isDone, Action onToggle, Action onOpen = null)
        {
            _onToggle = onToggle;
            _onOpen = onOpen;
            MobileUi.SetCheckbox(_check, isDone);
            MobileUi.ApplyFont(_label);
            _label.text = text ?? string.Empty;
            _label.color = isDone ? MobileTheme.InkMuted : MobileTheme.Ink;
            return this;
        }

        #endregion

        #region Private Helpers

        private void OnRowClicked()
        {
            if (_onOpen != null)
            {
                _onOpen();
            }
            else
            {
                _onToggle?.Invoke();
            }
        }

        #endregion
    }

    /// <summary>
    /// 목록의 두 줄 행(위: 굵은 제목, 아래: 흐린 설명). 누르면 Bind 로 넣은 동작. 설명이 비면 한 줄 높이입니다. 메모장·찾기 화면이 RowPool 로 다시 씁니다.
    /// 제목과 설명은 각각 한 줄 칸이라 길면 잘립니다(전체는 눌러서 여는 화면에서).
    /// </summary>
    public sealed class TwoLineRowView
    {
        #region Constants

        //== 설명이 있을 때 제목 칸(행 높이 0.45~1)과 설명 칸(0~0.45)의 세로 가운데
        private const float TitleCenterWithDetail = 0.725f;
        private const float DetailCenter = 0.225f;

        #endregion

        #region Fields

        private readonly Text _title;
        private readonly Text _detail;
        private readonly LayoutElement _size;
        private Action _onClick;
        private int _shape = -1;

        #endregion

        #region Initialization

        public TwoLineRowView(Transform list)
        {
            Button = MobileUi.CreateButton("Row", list, string.Empty, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, () => _onClick?.Invoke());
            _size = MobileUi.SetSize(Button, MobileTheme.RowHeight);
            MobileUi.HideLabel(Button);

            float inset = MobileTheme.Padding * 0.75f;
            _title = MobileUi.CreateText("Title", Button.transform, string.Empty, MobileTheme.BodySize, MobileTheme.Ink);
            MobileUi.SetBold(_title);
            RectTransform titleRect = _title.rectTransform;
            titleRect.anchorMin = Vector2.zero;
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = new Vector2(inset, 0f);
            titleRect.offsetMax = new Vector2(-inset, 0f);
            MobileUi.SetSingleLine(_title);

            _detail = MobileUi.CreateText("Detail", Button.transform, string.Empty, MobileTheme.SmallSize, MobileTheme.InkMuted);
            RectTransform detailRect = _detail.rectTransform;
            detailRect.anchorMin = new Vector2(0f, 0f);
            detailRect.anchorMax = new Vector2(1f, 0.45f);
            detailRect.offsetMin = new Vector2(inset, 0f);
            detailRect.offsetMax = new Vector2(-inset, 0f);
            MobileUi.SetSingleLine(_detail, DetailCenter);
            _detail.gameObject.SetActive(false);
        }

        #endregion

        #region Properties

        public Button Button { get; }

        public GameObject GameObject
        {
            get { return Button.gameObject; }
        }

        #endregion

        #region Public API

        public TwoLineRowView Bind(string title, string detail, Action onClick)
        {
            _onClick = onClick;
            bool hasDetail = string.IsNullOrEmpty(detail) == false;
            int shape = hasDetail ? 1 : 0;
            if (_shape != shape)
            {
                _shape = shape;
                float height = hasDetail ? MobileTheme.RowHeight * 1.35f : MobileTheme.RowHeight;
                _size.minHeight = height;
                _size.preferredHeight = height;
                MobileUi.SetSingleLine(_title, hasDetail ? TitleCenterWithDetail : 0.5f);
                _detail.gameObject.SetActive(hasDetail);
            }

            MobileUi.ApplyFont(_title);
            _title.text = title ?? string.Empty;
            if (hasDetail)
            {
                MobileUi.ApplyFont(_detail);
                _detail.text = detail;
            }

            return this;
        }

        #endregion
    }

    /// <summary>글 줄(구역 제목, 빈 목록 안내). 높이는 height 이상이고, 글이 길면(긴 언어·큰 글자) 줄 수만큼 늘어납니다.</summary>
    public sealed class TextRowView
    {
        #region Initialization

        public TextRowView(Transform parent, int size, Color color, bool isBold, float height, TextAnchor alignment)
        {
            Text = MobileUi.CreateText(isBold ? "Section" : "Empty", parent, string.Empty, size, color, alignment);
            MobileUi.SetBold(Text, isBold);
            MobileUi.SetWrapped(Text, height);
        }

        #endregion

        #region Properties

        public Text Text { get; }

        public GameObject GameObject
        {
            get { return Text.gameObject; }
        }

        #endregion

        #region Public API

        public TextRowView Bind(string text)
        {
            MobileUi.ApplyFont(Text);
            Text.text = text ?? string.Empty;
            return this;
        }

        #endregion
    }

    /// <summary>
    /// 머리줄의 [오늘] 단추: 하늘색 머리줄 위 흰 알약 칩(파란 굵은 글). 이미 오늘이면 칩을 흐리게 하고 누를 수 없게 합니다(자리는 남겨 제목이 움직이지 않음).
    /// 하루·달력 화면이 함께 씁니다.
    /// </summary>
    /// <remarks>
    /// 칩은 글 길이에 맞춥니다. 글이 단추 너비(HeaderButtonWidth)를 넘는 언어('Aujourd'hui')에서는 단추가 넓어지고, 그만큼 제목 칸의 오른쪽을 줄입니다(제목이 칩에 덮이지 않게).
    /// </remarks>
    public sealed class HeaderTodayButton
    {
        #region Constants

        private const float ChipHeight = 72f;
        private const float MinChipWidth = 110f;

        #endregion

        #region Fields

        private readonly Button _button;
        private readonly Image _chip;
        private readonly Text _label;
        private readonly Text _title;
        private readonly float _titleRight;
        private float _width = MobileTheme.HeaderButtonWidth;

        #endregion

        #region Initialization

        /// <param name="title">같은 머리줄의 제목(MobileUi.CreateHeaderTitle). 단추가 넓어지면 제목 칸 오른쪽을 그만큼 줄입니다.</param>
        public HeaderTodayButton(Transform header, Action onClick, Text title)
        {
            _title = title;
            _titleRight = title != null ? -title.rectTransform.offsetMax.x : 0f;
            _button = MobileUi.CreateHeaderButton(header, "Today", string.Empty, onClick);
            _label = _button.GetComponentInChildren<Text>();
            _label.fontSize = MobileTheme.SmallSize;

            _chip = MobileUi.CreateImage("Chip", _button.transform, Color.white);
            MobileSkin.Apply(_chip, MobileTheme.Field, Color.clear, ChipHeight * 0.5f, 0f);
            _chip.raycastTarget = false;
            _chip.transform.SetAsFirstSibling();
            MobileUi.Place(_chip.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(MobileTheme.HeaderButtonWidth - MobileTheme.Gap, ChipHeight), Vector2.zero);

            //== 칩이 눌림을 보인다(오늘일 때 흐림은 칩 색 알파로 하므로 꺼진 색도 흰색)
            _button.targetGraphic = _chip;
            ColorBlock colors = _button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.78f, 0.87f, 0.95f, 1f);
            colors.disabledColor = Color.white;
            colors.fadeDuration = 0f;
            _button.colors = colors;
            colors.fadeDuration = 0.08f;
            _button.colors = colors;
        }

        #endregion

        #region Public API

        public void Show(bool isToday)
        {
            MobileUi.ApplyFont(_label);
            _label.text = Texts.Get("common.today");
            _label.color = isToday ? MobileTheme.InkMuted : MobileTheme.AccentText;
            MobileUi.SetBold(_label, true);
            _chip.color = new Color(1f, 1f, 1f, isToday ? 0.45f : 1f);
            float width = Mathf.Max(MinChipWidth, _label.preferredWidth + MobileTheme.Padding);
            _chip.rectTransform.sizeDelta = new Vector2(width, ChipHeight);
            _button.interactable = isToday == false;

            //== 칩이 단추보다 넓으면(긴 언어) 단추를 넓히고 제목 칸을 그만큼 줄인다
            float buttonWidth = Mathf.Max(MobileTheme.HeaderButtonWidth, width + 8f);
            if (_width != buttonWidth)
            {
                _width = buttonWidth;
                MobileUi.SetSize(_button, MobileUi.HeaderButtonHeight, buttonWidth);
                if (_title != null)
                {
                    RectTransform titleRect = _title.rectTransform;
                    titleRect.offsetMax = new Vector2(-(_titleRight + buttonWidth - MobileTheme.HeaderButtonWidth), titleRect.offsetMax.y);
                }
            }
        }

        #endregion
    }

    /// <summary>
    /// 빈 목록 안내: 가운데 Neko 얼굴과 흐린 안내 글. 할 일·메모·찾기 화면이 씁니다(그림이 없으면 글만).
    /// </summary>
    /// <remarks>높이는 Height 이상이고, 안내 글이 길면(여러 줄·긴 언어) 줄 수만큼 늘어납니다.</remarks>
    public sealed class EmptyStateView
    {
        #region Constants

        private const float FaceSize = 168f;
        private const float Height = 340f;

        #endregion

        #region Fields

        private readonly Text _text;

        #endregion

        #region Initialization

        public EmptyStateView(Transform parent)
        {
            RectTransform root = MobileUi.CreateRect("EmptyState", parent);
            GameObject = root.gameObject;

            //== 위에서부터 [여백][얼굴][Gap][글]. 글 칸은 한 줄일 때 Height 를 채우는 높이 이상
            Image face = MobileUi.CreateNekoFace(root, new Vector2(0.5f, 1f), FaceSize, Vector2.zero);
            float top = face != null ? MobileTheme.Gap * 3f : MobileTheme.Gap * 4f;
            int padding = Mathf.RoundToInt(MobileTheme.Padding);
            VerticalLayoutGroup column = MobileUi.AddColumnLayout(root, MobileTheme.Gap, TextAnchor.UpperCenter);
            column.padding = new RectOffset(padding, padding, Mathf.RoundToInt(top), 0);
            if (face != null)
            {
                //== 너비는 줄을 채우지만 preserveAspect 라 가운데 정사각형으로 그려진다
                MobileUi.SetSize(face, FaceSize);
            }

            _text = MobileUi.CreateText("Text", root, string.Empty, MobileTheme.SectionSize, MobileTheme.InkMuted, TextAnchor.UpperCenter);
            float used = top + (face != null ? FaceSize + MobileTheme.Gap : 0f);
            MobileUi.SetWrapped(_text, Height - used);
        }

        #endregion

        #region Properties

        public GameObject GameObject { get; }

        #endregion

        #region Public API

        public EmptyStateView Bind(string text)
        {
            MobileUi.ApplyFont(_text);
            _text.text = text ?? string.Empty;
            return this;
        }

        #endregion
    }

    /// <summary>
    /// 하루 화면 맨 위 Neko 말풍선(오늘을 볼 때만): 왼쪽에 Neko 얼굴, 오른쪽 말풍선에 다음 일정이나 남은 일정이 없다는 말.
    /// </summary>
    /// <remarks>말풍선은 한 줄이면 Height 높이이고, 일정 제목이 길어 여러 줄이 되면 줄 수만큼 높아집니다(얼굴은 세로 가운데).</remarks>
    public sealed class NekoCardView
    {
        #region Constants

        private const float FaceSize = 128f;
        private const float Height = 152f;
        private const float TextVerticalPadding = 16f;

        #endregion

        #region Fields

        private readonly Text _text;

        #endregion

        #region Initialization

        public NekoCardView(Transform parent)
        {
            //== 얼굴은 왼쪽 세로 가운데에 고정하고, 말풍선만 레이아웃으로 늘린다. 줄 높이 = 위아래 Gap + 말풍선 높이(한 줄이면 Height)
            RectTransform root = MobileUi.CreateRect("NekoCard", parent);
            MobileUi.SetMinHeight(root, Height);
            GameObject = root.gameObject;

            Image face = MobileUi.CreateNekoFace(root, new Vector2(0f, 0.5f), FaceSize, Vector2.zero);
            if (face != null)
            {
                face.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }

            int gap = Mathf.RoundToInt(MobileTheme.Gap);
            int bubbleLeft = face != null ? Mathf.RoundToInt(FaceSize + MobileTheme.Gap) : 0;
            HorizontalLayoutGroup row = MobileUi.AddRowLayout(root, 0f, TextAnchor.MiddleLeft, false, false);
            row.padding = new RectOffset(bubbleLeft, 0, gap, gap);

            Image bubble = MobileUi.CreateImage("Bubble", root, Color.white);
            MobileSkin.Apply(bubble, MobileTheme.Field, MobileTheme.RowBorder, MobileTheme.Radius, MobileTheme.Line);
            bubble.raycastTarget = false;
            MobileUi.SetMinHeight(bubble, Height - MobileTheme.Gap * 2f);
            MobileUi.SetFlexibleWidth(bubble);
            int inset = Mathf.RoundToInt(MobileTheme.Padding * 0.75f);
            int vertical = Mathf.RoundToInt(TextVerticalPadding);
            VerticalLayoutGroup column = MobileUi.AddColumnLayout(bubble, 0f, TextAnchor.MiddleLeft);
            column.padding = new RectOffset(inset, inset, vertical, vertical);

            _text = MobileUi.CreateText("Text", bubble.transform, string.Empty, MobileTheme.SmallSize, MobileTheme.Ink, TextAnchor.MiddleLeft);
            MobileUi.SetWrapped(_text, 0f);
        }

        #endregion

        #region Properties

        public GameObject GameObject { get; }

        #endregion

        #region Public API

        public NekoCardView Bind(string text)
        {
            MobileUi.ApplyFont(_text);
            _text.text = text ?? string.Empty;
            return this;
        }

        #endregion
    }
}
