using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 모든 IMGUI 화면이 쓰는 스타일 묶음. 하늘색 테마(UiTheme), UI 크기 배율(UiScale), 현재 언어의 글꼴을 반영합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// OnGUI 안에서 Get(기본 글자 크기)으로 받습니다. 배율·언어가 바뀌면 다음 Get 에서 새로 만듭니다.
    /// 화면은 OnGUI 처음에 Begin 을 불러 스킨(스크롤바·커서 색)을 맞춥니다.
    /// </para>
    /// <para>
    /// 크기 값(여백, 너비, 높이)은 배율을 곱해 씁니다. 코드에서는 Px(값)으로 바꿉니다.
    /// </para>
    /// </remarks>
    public sealed class UiStyles
    {
        #region Constants

        /// <summary>가장 작은 글자 크기(1배 기준). 작은 글자·달력 칩도 이 아래로 내리지 않습니다.</summary>
        public const float MinFontSize = 12f;

        #endregion

        #region Static Fields

        private static readonly Dictionary<int, UiStyles> _cache = new Dictionary<int, UiStyles>();
        private static float _cacheScale = -1f;
        private static float _cacheFontFactor = -1f;
        private static int _cacheTextVersion = -1;
        private static int _cacheThemeVersion = -1;

        #endregion

        #region Properties - Metrics

        public float Scale { get; private set; }

        /// <summary>배율을 곱한 기본 글자 크기.</summary>
        public int FontSize { get; private set; }

        public Font Font { get; private set; }

        public GUISkin Skin { get; private set; }

        #endregion

        #region Properties - Window

        public GUIStyle Window { get; private set; }
        public GUIStyle TitleBar { get; private set; }
        public GUIStyle TitleText { get; private set; }
        public GUIStyle CloseButton { get; private set; }
        public GUIStyle Sidebar { get; private set; }

        #endregion

        #region Properties - Text

        public GUIStyle Label { get; private set; }
        public GUIStyle StrongLabel { get; private set; }
        public GUIStyle MutedLabel { get; private set; }
        public GUIStyle SmallLabel { get; private set; }
        public GUIStyle ErrorLabel { get; private set; }
        public GUIStyle Title { get; private set; }
        public GUIStyle BigLabel { get; private set; }
        public GUIStyle SectionHeader { get; private set; }

        #endregion

        #region Properties - Controls

        public GUIStyle Button { get; private set; }
        public GUIStyle SecondaryButton { get; private set; }
        public GUIStyle SmallButton { get; private set; }
        public GUIStyle Tab { get; private set; }
        public GUIStyle SidebarTab { get; private set; }
        public GUIStyle Row { get; private set; }
        public GUIStyle SelectedRow { get; private set; }
        public GUIStyle SettingRow { get; private set; }

        /// <summary>칸 아래에 펼치는 날짜·시각 고르기 상자. 흰 바탕이라 안의 단추(◀ ▶ 오늘, 시·분 칸)가 바탕과 섞이지 않습니다.</summary>
        public GUIStyle PickerPanel { get; private set; }
        public GUIStyle Chip { get; private set; }
        public GUIStyle SelectedChip { get; private set; }
        public GUIStyle TextField { get; private set; }
        public GUIStyle TextArea { get; private set; }
        public GUIStyle Dropdown { get; private set; }
        public GUIStyle DropdownList { get; private set; }
        public GUIStyle DropdownItem { get; private set; }
        public GUIStyle DropdownItemSelected { get; private set; }
        public GUIStyle SwitchOnText { get; private set; }
        public GUIStyle SwitchOffText { get; private set; }

        #endregion

        #region Properties - Form

        /// <summary>편집 양식의 칸 이름. Label 과 같은 글이되 한 줄(잘라 냄)이고, 바깥 여백이 입력 칸(TextField)과 같아 칸과 한 줄에 맞습니다.</summary>
        public GUIStyle FormLabel { get; private set; }

        /// <summary>편집 양식의 묶음 제목. SectionHeader 와 같은 글이되 바깥 여백이 입력 칸과 같습니다.</summary>
        public GUIStyle FormHeader { get; private set; }

        /// <summary>한 줄 작은 글(단추 옆 안내·남은 개수 등). SmallLabel 과 같은 글이되 줄바꿈하지 않고 칸 안에서 잘라 냅니다(UI_GUIDE 6장 한 줄 칸).</summary>
        public GUIStyle FormSmallLabel { get; private set; }

        #endregion

        #region Properties - Menu, Bubble

        public GUIStyle MenuPanel { get; private set; }
        public GUIStyle MenuItem { get; private set; }
        public GUIStyle MenuItemChecked { get; private set; }
        public GUIStyle Bubble { get; private set; }
        public GUIStyle BubbleTitle { get; private set; }
        public GUIStyle BubbleBody { get; private set; }
        public GUIStyle BubbleHint { get; private set; }

        #endregion

        #region Public API

        /// <summary>
        /// 스타일을 새로 만들 때마다(배율·글자 크기·언어·테마가 바뀌면) 올라가는 번호.
        /// 스타일을 키로 다른 GUIStyle 을 캐시하는 곳은 이 값이 바뀌면 캐시를 비웁니다(옛 스타일이 쌓이지 않게).
        /// </summary>
        public static int Generation { get; private set; }

        /// <summary>기본 글자 크기(배율 1 기준)의 스타일. OnGUI 안에서만 부릅니다.</summary>
        public static UiStyles Get(int baseFontSize)
        {
            float scale = UiScale.Factor;
            float fontFactor = UiScale.FontFactor;
            if (Mathf.Approximately(scale, _cacheScale) == false || Mathf.Approximately(fontFactor, _cacheFontFactor) == false || _cacheTextVersion != Texts.Version || _cacheThemeVersion != UiTheme.Version)
            {
                _cache.Clear();
                Generation++;
                _cacheThemeVersion = UiTheme.Version;
                _cacheScale = scale;
                _cacheFontFactor = fontFactor;
                _cacheTextVersion = Texts.Version;
            }

            if (_cache.TryGetValue(baseFontSize, out UiStyles styles))
            {
                return styles;
            }

            styles = Create(baseFontSize, scale, fontFactor);
            _cache[baseFontSize] = styles;
            return styles;
        }

        /// <summary>OnGUI 처음에 부릅니다. 스크롤바·커서 색 등 스킨을 이 테마로 바꿉니다.</summary>
        public void Begin()
        {
            GUI.skin = Skin;
        }

        /// <summary>
        /// source 글 모양을 입력 칸(TextField)과 같은 바깥 여백, 안쪽 여백 없음, 왼쪽 가운데 맞춤으로 복사합니다. 편집 양식에서 칸 옆·아래에 두는 글에 씁니다.
        /// </summary>
        /// <remarks>새 GUIStyle 을 만들므로 화면 쪽에서 UiStyles 가 바뀔 때만 불러 캐시합니다.</remarks>
        public GUIStyle CreateFormText(GUIStyle source, bool wordWrap)
        {
            return new GUIStyle(source)
            {
                alignment = TextAnchor.MiddleLeft,
                wordWrap = wordWrap,
                margin = CopyOffset(TextField.margin),
                padding = new RectOffset()
            };
        }

        /// <summary>배율 1 기준 픽셀을 지금 배율로.</summary>
        public float Px(float value)
        {
            return value * Scale;
        }

        public int PxInt(float value)
        {
            return Mathf.RoundToInt(value * Scale);
        }

        #endregion

        #region Private Helpers - Create

        private static UiStyles Create(int baseFontSize, float scale, float fontFactor)
        {
            UiStyles s = new UiStyles();
            s.Scale = scale;
            s.FontSize = Mathf.Max(8, Mathf.RoundToInt(baseFontSize * scale * fontFactor));
            s.Font = UiTheme.GetFont(Texts.LanguageCode, 16);
            int size = s.FontSize;

            int radius = s.PxInt(12f);
            int smallRadius = s.PxInt(8f);
            int line = Mathf.Max(1, s.PxInt(1f));
            int frame = Mathf.Max(2, s.PxInt(3f));

            //== 창
            s.Window = Background(UiTextures.Rounded(UiTheme.Panel, UiTheme.Frame, radius, frame), UiTextures.Border(radius, frame));
            s.TitleBar = Background(UiTextures.Rounded(UiTheme.TitleBar, UiTheme.TitleBar, radius, 0), UiTextures.Border(radius, 0));
            s.TitleText = Text(s, size + 1, UiTheme.InkOnTitleBar, TextAnchor.MiddleLeft, FontStyle.Bold);
            s.TitleText.clipping = TextClipping.Clip;
            s.CloseButton = ButtonStyle(s, size + 2, UiTheme.InkOnTitleBar, Color.clear, UiTheme.WithAlpha(Color.white, 0.35f), UiTheme.WithAlpha(Color.white, 0.55f), smallRadius);
            s.CloseButton.padding = new RectOffset(0, 0, 0, s.PxInt(2f));
            s.Sidebar = Background(UiTextures.Rounded(UiTheme.Sidebar, UiTheme.Sidebar, smallRadius, 0), UiTextures.Border(smallRadius, 0));

            //== 글
            s.Label = Text(s, size, UiTheme.Ink, TextAnchor.MiddleLeft, FontStyle.Normal);
            s.Label.wordWrap = true;
            s.Label.margin = Offset(s, 4f, 4f, 3f, 3f);
            s.StrongLabel = new GUIStyle(s.Label) { fontStyle = FontStyle.Bold };
            s.MutedLabel = new GUIStyle(s.Label);
            SetTextColor(s.MutedLabel, UiTheme.InkMuted);
            //== 작은 글자도 12px(1배 기준) 아래로 내리지 않는다
            s.SmallLabel = new GUIStyle(s.MutedLabel) { fontSize = Mathf.Max(s.PxInt(MinFontSize), size - s.PxInt(2f)) };
            s.ErrorLabel = new GUIStyle(s.Label);
            SetTextColor(s.ErrorLabel, UiTheme.Error);
            //== 제목·큰 글·묶음 제목은 한 줄 칸이다. 칸보다 길면 옆 요소 위로 넘치지 않게 잘라 낸다
            s.Title = new GUIStyle(s.Label) { fontSize = size + s.PxInt(3f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip };
            s.BigLabel = new GUIStyle(s.Label) { fontSize = size * 3, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip };
            SetTextColor(s.BigLabel, UiTheme.AccentText);
            s.SectionHeader = new GUIStyle(s.Label) { fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
            SetTextColor(s.SectionHeader, UiTheme.AccentText);

            //== 버튼
            s.Button = ButtonStyle(s, size, UiTheme.InkOnAccent, UiTheme.Accent, UiTheme.AccentHover, UiTheme.AccentPressed, smallRadius);
            s.SecondaryButton = ButtonStyle(s, size, UiTheme.Ink, UiTheme.Row, UiTheme.RowHover, UiTheme.RowPressed, smallRadius);
            s.SmallButton = new GUIStyle(s.SecondaryButton) { fontSize = Mathf.Max(s.PxInt(MinFontSize), size - s.PxInt(2f)), padding = Offset(s, 8f, 8f, 3f, 3f) };

            //== 탭(툴바). 고른 탭은 on 상태
            s.Tab = ButtonStyle(s, size, UiTheme.InkMuted, UiTheme.Row, UiTheme.RowHover, UiTheme.RowPressed, smallRadius);
            s.Tab.fontStyle = FontStyle.Bold;
            Texture2D tabOn = UiTextures.Rounded(UiTheme.Accent, UiTheme.Accent, smallRadius, 0);
            s.Tab.onNormal.background = tabOn;
            s.Tab.onHover.background = tabOn;
            s.Tab.onActive.background = tabOn;
            s.Tab.onNormal.textColor = UiTheme.InkOnAccent;
            s.Tab.onHover.textColor = UiTheme.InkOnAccent;
            s.Tab.onActive.textColor = UiTheme.InkOnAccent;

            s.SidebarTab = ButtonStyle(s, size, UiTheme.InkMuted, Color.clear, UiTheme.RowHover, UiTheme.RowPressed, smallRadius);
            s.SidebarTab.alignment = TextAnchor.MiddleLeft;
            s.SidebarTab.padding = Offset(s, 14f, 8f, 6f, 6f);
            s.SidebarTab.fontStyle = FontStyle.Bold;
            Texture2D sideOn = UiTextures.Rounded(UiTheme.Surface, UiTheme.RowBorder, smallRadius, line);
            s.SidebarTab.onNormal.background = sideOn;
            s.SidebarTab.onHover.background = sideOn;
            s.SidebarTab.onActive.background = sideOn;
            s.SidebarTab.onNormal.textColor = UiTheme.AccentText;
            s.SidebarTab.onHover.textColor = UiTheme.AccentText;
            s.SidebarTab.onActive.textColor = UiTheme.AccentText;

            //== 목록 줄
            s.Row = ButtonStyle(s, size, UiTheme.Ink, UiTheme.Row, UiTheme.RowHover, UiTheme.RowPressed, smallRadius);
            s.Row.alignment = TextAnchor.MiddleLeft;
            s.Row.wordWrap = false;
            s.Row.clipping = TextClipping.Clip;
            s.Row.padding = Offset(s, 10f, 10f, 6f, 6f);
            s.SelectedRow = ButtonStyle(s, size, UiTheme.InkOnAccent, UiTheme.Accent, UiTheme.AccentHover, UiTheme.AccentPressed, smallRadius);
            s.SelectedRow.alignment = TextAnchor.MiddleLeft;
            s.SelectedRow.wordWrap = false;
            s.SelectedRow.clipping = TextClipping.Clip;
            s.SelectedRow.padding = s.Row.padding;
            s.SelectedRow.fontStyle = FontStyle.Bold;
            s.SettingRow = Background(UiTextures.Rounded(UiTheme.Row, UiTheme.RowBorder, smallRadius, line), UiTextures.Border(smallRadius, line));
            s.PickerPanel = Background(UiTextures.Rounded(UiTheme.Field, UiTheme.RowBorder, smallRadius, line), UiTextures.Border(smallRadius, line));

            s.Chip = new GUIStyle(s.SmallButton);
            s.SelectedChip = ButtonStyle(s, s.SmallButton.fontSize, UiTheme.InkOnAccent, UiTheme.Accent, UiTheme.AccentHover, UiTheme.AccentPressed, smallRadius);
            s.SelectedChip.padding = s.SmallButton.padding;
            s.SelectedChip.fontStyle = FontStyle.Bold;

            //== 입력 칸
            Texture2D field = UiTextures.Rounded(UiTheme.Field, UiTheme.FieldBorder, smallRadius, line);
            Texture2D fieldFocused = UiTextures.Rounded(UiTheme.Field, UiTheme.Accent, smallRadius, Mathf.Max(2, line * 2));
            s.TextField = Text(s, size, UiTheme.Ink, TextAnchor.MiddleLeft, FontStyle.Normal);
            s.TextField.normal.background = field;
            s.TextField.hover.background = field;
            s.TextField.focused.background = fieldFocused;
            s.TextField.active.background = fieldFocused;
            s.TextField.border = UiTextures.Border(smallRadius, Mathf.Max(2, line * 2));
            s.TextField.padding = Offset(s, 8f, 8f, 5f, 5f);
            s.TextField.margin = Offset(s, 4f, 4f, 3f, 3f);
            s.TextField.clipping = TextClipping.Clip;
            s.TextArea = new GUIStyle(s.TextField) { wordWrap = true, alignment = TextAnchor.UpperLeft };

            //== 편집 양식 글: 바깥 여백을 입력 칸과 같게
            s.FormLabel = s.CreateFormText(s.Label, false);
            s.FormLabel.clipping = TextClipping.Clip;
            s.FormHeader = s.CreateFormText(s.SectionHeader, false);
            s.FormSmallLabel = s.CreateFormText(s.SmallLabel, false);
            s.FormSmallLabel.clipping = TextClipping.Clip;

            s.Dropdown = ButtonStyle(s, size, UiTheme.Ink, UiTheme.Field, UiTheme.Field, UiTheme.Row, smallRadius);
            s.Dropdown.normal.background = field;
            s.Dropdown.hover.background = fieldFocused;
            s.Dropdown.border = s.TextField.border;
            s.Dropdown.alignment = TextAnchor.MiddleLeft;
            s.Dropdown.clipping = TextClipping.Clip;
            s.Dropdown.padding = Offset(s, 10f, 26f, 4f, 4f);
            s.DropdownList = Background(UiTextures.Rounded(UiTheme.Surface, UiTheme.Accent, smallRadius, Mathf.Max(2, line * 2)), UiTextures.Border(smallRadius, Mathf.Max(2, line * 2)));
            s.DropdownList.padding = Offset(s, 4f, 4f, 4f, 4f);
            s.DropdownItem = ButtonStyle(s, size, UiTheme.Ink, Color.clear, UiTheme.RowHover, UiTheme.RowPressed, smallRadius);
            s.DropdownItem.alignment = TextAnchor.MiddleLeft;
            s.DropdownItem.padding = Offset(s, 10f, 10f, 3f, 3f);
            s.DropdownItemSelected = new GUIStyle(s.DropdownItem) { fontStyle = FontStyle.Bold };
            SetTextColor(s.DropdownItemSelected, UiTheme.AccentText);

            s.SwitchOnText = Text(s, Mathf.Max(8, size - s.PxInt(3f)), UiTheme.InkOnAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            s.SwitchOffText = Text(s, Mathf.Max(8, size - s.PxInt(3f)), UiTheme.InkMuted, TextAnchor.MiddleCenter, FontStyle.Bold);

            //== 우클릭 메뉴
            s.MenuPanel = Background(UiTextures.Rounded(UiTheme.Panel, UiTheme.Frame, radius, Mathf.Max(2, line * 2)), UiTextures.Border(radius, Mathf.Max(2, line * 2)));
            s.MenuItem = ButtonStyle(s, size, UiTheme.Ink, Color.clear, UiTheme.RowHover, UiTheme.RowPressed, smallRadius);
            s.MenuItem.alignment = TextAnchor.MiddleLeft;
            s.MenuItem.padding = Offset(s, 12f, 12f, 2f, 2f);
            s.MenuItem.wordWrap = false;
            s.MenuItemChecked = new GUIStyle(s.MenuItem) { fontStyle = FontStyle.Bold };
            SetTextColor(s.MenuItemChecked, UiTheme.AccentText);

            //== 말풍선
            s.Bubble = Background(UiTextures.Rounded(UiTheme.Surface, UiTheme.Frame, radius, frame), UiTextures.Border(radius, frame));
            s.BubbleTitle = new GUIStyle(s.Label) { fontStyle = FontStyle.Bold, margin = new RectOffset() };
            SetTextColor(s.BubbleTitle, UiTheme.AccentText);
            s.BubbleBody = new GUIStyle(s.Label) { margin = new RectOffset() };
            s.BubbleHint = new GUIStyle(s.SmallLabel) { wordWrap = false, margin = new RectOffset() };

            s.Skin = CreateSkin(s, line);
            return s;
        }

        //== 기본 스킨을 복사해 스크롤바·커서·선택 색만 테마에 맞춘다. 기본 스킨 자체는 건드리지 않는다
        private static GUISkin CreateSkin(UiStyles s, int line)
        {
            GUISkin skin = Object.Instantiate(GUI.skin);
            skin.hideFlags = HideFlags.HideAndDontSave;
            skin.font = s.Font;
            skin.settings.cursorColor = UiTheme.Ink;
            skin.settings.selectionColor = UiTheme.Selection;

            //== 세로 스크롤바: 옅은 하늘색 길에 하늘색 손잡이. 가로 스크롤바는 쓰지 않는다(내용을 창 너비에 맞춤)
            int barWidth = Mathf.Max(6, s.PxInt(8f));
            int barRadius = barWidth / 2;
            skin.verticalScrollbar.normal.background = UiTextures.Rounded(UiTheme.Sidebar, UiTheme.Sidebar, barRadius, 0);
            skin.verticalScrollbar.border = UiTextures.Border(barRadius, 0);
            skin.verticalScrollbar.fixedWidth = barWidth;
            skin.verticalScrollbar.margin = new RectOffset(s.PxInt(4f), 0, 0, 0);
            skin.verticalScrollbarThumb.normal.background = UiTextures.Rounded(UiTheme.Frame, UiTheme.Frame, barRadius, 0);
            skin.verticalScrollbarThumb.hover.background = UiTextures.Rounded(UiTheme.Accent, UiTheme.Accent, barRadius, 0);
            skin.verticalScrollbarThumb.active.background = UiTextures.Rounded(UiTheme.AccentPressed, UiTheme.AccentPressed, barRadius, 0);
            skin.verticalScrollbarThumb.border = UiTextures.Border(barRadius, 0);
            skin.verticalScrollbarThumb.fixedWidth = barWidth;
            skin.verticalScrollbarUpButton.fixedHeight = 0f;
            skin.verticalScrollbarDownButton.fixedHeight = 0f;
            HideScrollbar(skin.horizontalScrollbar);
            HideScrollbar(skin.horizontalScrollbarThumb);
            HideScrollbar(skin.horizontalScrollbarLeftButton);
            HideScrollbar(skin.horizontalScrollbarRightButton);
            skin.scrollView.normal.background = null;
            return skin;
        }

        private static void HideScrollbar(GUIStyle style)
        {
            style.normal.background = null;
            style.hover.background = null;
            style.active.background = null;
            style.fixedHeight = 0f;
            style.fixedWidth = 0f;
            style.margin = new RectOffset();
            style.padding = new RectOffset();
            style.border = new RectOffset();
        }

        private static GUIStyle Background(Texture2D texture, RectOffset border)
        {
            GUIStyle style = new GUIStyle();
            style.normal.background = texture;
            style.border = border;
            return style;
        }

        private static GUIStyle Text(UiStyles s, int size, Color color, TextAnchor anchor, FontStyle fontStyle)
        {
            GUIStyle style = new GUIStyle();
            style.font = s.Font;
            style.fontSize = size;
            style.alignment = anchor;
            style.fontStyle = fontStyle;
            style.richText = false;
            SetTextColor(style, color);
            return style;
        }

        private static GUIStyle ButtonStyle(UiStyles s, int size, Color textColor, Color normal, Color hover, Color pressed, int radius)
        {
            GUIStyle style = Text(s, size, textColor, TextAnchor.MiddleCenter, FontStyle.Normal);
            style.normal.background = normal.a > 0f ? UiTextures.Rounded(normal, normal, radius, 0) : null;
            style.hover.background = hover.a > 0f ? UiTextures.Rounded(hover, hover, radius, 0) : null;
            style.active.background = pressed.a > 0f ? UiTextures.Rounded(pressed, pressed, radius, 0) : null;
            style.focused.background = style.normal.background;
            style.border = UiTextures.Border(radius, 0);
            style.padding = Offset(s, 12f, 12f, 6f, 6f);

            //== 바깥 여백은 글·입력 칸(Label, TextField)과 같게 둔다. 단추와 입력 칸이 한 줄·한 열에 설 때 가장자리가 1px 씩 어긋나지 않게
            style.margin = Offset(s, 4f, 4f, 3f, 3f);
            style.clipping = TextClipping.Clip;
            return style;
        }

        private static void SetTextColor(GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
            style.onNormal.textColor = color;
            style.onHover.textColor = color;
            style.onActive.textColor = color;
            style.onFocused.textColor = color;
        }

        private static RectOffset CopyOffset(RectOffset source)
        {
            return new RectOffset(source.left, source.right, source.top, source.bottom);
        }

        private static RectOffset Offset(UiStyles s, float left, float right, float top, float bottom)
        {
            return new RectOffset(s.PxInt(left), s.PxInt(right), s.PxInt(top), s.PxInt(bottom));
        }

        #endregion
    }
}
