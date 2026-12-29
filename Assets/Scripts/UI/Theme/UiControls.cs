using System;
using DesktopSchedule.Core.Common;
using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 테마에 맞춘 IMGUI 컨트롤. 버튼은 여기를 거쳐 그려야 소리(SoundRequested)가 납니다.
    /// </summary>
    /// <remarks>
    /// 스위치(ON/OFF 알약), 슬라이더, 진행 막대는 기본 스킨 모양이 테마와 맞지 않아 직접 그립니다.
    /// GUILayout 안에서 쓰는 Layout* 함수와 사각형을 받는 함수가 있습니다.
    /// </remarks>
    public static class UiControls
    {
        #region Static Fields

        private static readonly int SliderHash = "DesktopSchedule.UiSlider".GetHashCode();

        /// <summary>입력 칸·버튼 한 줄 높이(UI 크기 1배 기준). 화면마다 따로 두지 않고 여기서 가져옵니다.</summary>
        public const float FieldHeight = 30f;

        /// <summary>작은 단추·안내 글 한 줄 높이(UI 크기 1배 기준).</summary>
        public const float SmallRowHeight = 24f;

        /// <summary>켜기·끄기 스위치 알약 높이(UI 크기 1배 기준).</summary>
        public const float SwitchHeight = 26f;

        //== 드롭다운 단추의 ▾ 자리(UI 크기 1배 기준)
        private const float DropdownArrowWidth = 16f;

        //== 원본 모양마다 오른쪽 여백을 넓힌 복사본. 원본이 바뀌면(배율) 새로 만든다
        private static readonly System.Collections.Generic.Dictionary<GUIStyle, GUIStyle> _dropdownPadded = new System.Collections.Generic.Dictionary<GUIStyle, GUIStyle>();
        private static readonly System.Collections.Generic.Dictionary<GUIStyle, GUIStyle> _marginOnly = new System.Collections.Generic.Dictionary<GUIStyle, GUIStyle>();
        private static int _styleGeneration = -1;
        private static GUIStyle _dropdownArrowSource;
        private static GUIStyle _dropdownArrow;

        //== 글 크기를 잴 때 다시 쓰는 GUIContent. OnGUI 마다 new GUIContent 를 만들지 않게 한다
        private static readonly GUIContent _tempContent = new GUIContent();

        #endregion

        #region Events

        /// <summary>화면에서 소리를 낼 일이 생겼습니다(버튼, 스위치, 완료, 지우기, 오류 등). 앱이 종류에 맞는 소리를 붙입니다.</summary>
        public static event Action<UiSound> SoundRequested;

        #endregion

        #region Public API - Buttons

        public static bool Button(Rect rect, string text, GUIStyle style, UiSound sound = UiSound.Click)
        {
            if (GUI.Button(rect, text, style) == false)
            {
                return false;
            }

            Play(sound);
            return true;
        }

        /// <summary>
        /// 드롭다운처럼 보이는 단추: 글은 style 대로, ▾ 는 단추 오른쪽 끝에 붙입니다. 글이 ▾ 와 겹치지 않게 오른쪽 여백을 넓힌 모양을 씁니다.
        /// </summary>
        public static bool LayoutDropdownButton(string text, GUIStyle style, UiStyles styles, params GUILayoutOption[] options)
        {
            GUIStyle padded = DropdownPadded(style, styles);
            bool isClicked = GUILayout.Button(text, padded, options);
            Rect rect = GUILayoutUtility.GetLastRect();
            if (Event.current.type == EventType.Repaint)
            {
                float arrowWidth = styles.Px(DropdownArrowWidth);
                GUI.Label(new Rect(rect.xMax - arrowWidth - styles.Px(6f), rect.y, arrowWidth, rect.height), "▾", DropdownArrow(styles));
            }

            if (isClicked == false)
            {
                return false;
            }

            Play(UiSound.Open);
            return true;
        }

        public static bool LayoutButton(string text, GUIStyle style, params GUILayoutOption[] options)
        {
            if (GUILayout.Button(text, style, options) == false)
            {
                return false;
            }

            RaiseClicked();
            return true;
        }

        /// <summary>
        /// 체크 상자. size 크기 칸을 잡고 가운데에 그림(UiTextures.Checkbox)을 그립니다. 눌렸으면 true(값은 부른 쪽이 바꿈).
        /// 마우스를 올리면 칸 바탕이 옅게 보입니다.
        /// </summary>
        public static bool LayoutCheckbox(bool isChecked, float size)
        {
            return LayoutCheckbox(isChecked, size, null);
        }

        /// <summary>
        /// LayoutCheckbox 와 같되 marginSource 의 바깥 여백으로 자리를 잡습니다. 같은 줄의 단추(styles.Row 등)를 넘기면 위아래가 그 단추와 맞습니다.
        /// </summary>
        public static bool LayoutCheckbox(bool isChecked, float size, GUIStyle marginSource)
        {
            Rect rect = marginSource != null
                ? GUILayoutUtility.GetRect(GUIContent.none, MarginOnly(marginSource), GUILayout.Width(size), GUILayout.Height(size))
                : GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
            if (Event.current.type == EventType.Repaint)
            {
                if (GUI.enabled && rect.Contains(Event.current.mousePosition))
                {
                    DrawRounded(rect, UiTheme.RowHover, size * 0.25f);
                }

                float box = Mathf.Round(size * 0.6f);
                Rect boxRect = new Rect(Mathf.Round(rect.x + (rect.width - box) * 0.5f), Mathf.Round(rect.y + (rect.height - box) * 0.5f), box, box);
                GUI.DrawTexture(boxRect, UiTextures.Checkbox(isChecked), ScaleMode.StretchToFill, true);
            }

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none) == false)
            {
                return false;
            }

            RaiseClicked();
            return true;
        }

        /// <summary>앱 밖에서 직접 그린 컨트롤(말풍선 클릭 등)도 같은 소리를 내도록 부릅니다.</summary>
        public static void RaiseClicked()
        {
            Play(UiSound.Click);
        }

        /// <summary>
        /// 종류를 골라 소리를 냅니다. 완료·지우기·오류는 단추를 누른 때가 아니라 결과가 정해진 곳에서 부릅니다(같은 때 난 클릭 소리는 앱이 결과 소리로 바꿈).
        /// </summary>
        public static void Play(UiSound sound)
        {
            SoundRequested?.Invoke(sound);
        }

        #endregion

        #region Public API - Measure

        /// <summary>
        /// text 를 담은 임시 GUIContent. 바로 재거나 그릴 때만 쓰고 들고 있지 않습니다(다음 호출에서 글이 바뀜).
        /// </summary>
        public static GUIContent TempContent(string text)
        {
            _tempContent.text = text;
            _tempContent.image = null;
            _tempContent.tooltip = null;
            return _tempContent;
        }

        /// <summary>style 로 한 줄에 그렸을 때의 글 너비(여백 포함, style.CalcSize 의 x).</summary>
        public static float TextWidth(GUIStyle style, string text)
        {
            return style.CalcSize(TempContent(text)).x;
        }

        /// <summary>style 로 width 너비에 그렸을 때의 높이(style.CalcHeight).</summary>
        public static float TextHeight(GUIStyle style, string text, float width)
        {
            return style.CalcHeight(TempContent(text), width);
        }

        #endregion

        #region Public API - Window

        /// <summary>창 위쪽 제목 띠. 제목과 오른쪽 닫기(×) 단추를 그리고, 닫기를 눌렀으면 true.</summary>
        public static bool TitleBar(Rect rect, string title, UiStyles styles)
        {
            if (Event.current.type == EventType.Repaint)
            {
                styles.TitleBar.Draw(rect, false, false, false, false);
            }

            float closeSize = rect.height - styles.Px(8f);
            Rect close = new Rect(rect.xMax - closeSize - styles.Px(6f), rect.y + styles.Px(4f), closeSize, closeSize);
            GUI.Label(new Rect(rect.x + styles.Px(14f), rect.y, rect.width - closeSize - styles.Px(26f), rect.height), title, styles.TitleText);
            return Button(close, "×", styles.CloseButton, UiSound.Close);
        }

        #endregion

        #region Public API - Scroll

        //== 세로 스크롤바 너비(여백 포함, UI 크기 1배 기준). 목록 너비를 셀 때 뺀다
        private const float ScrollbarReserve = 14f;

        /// <summary>
        /// 줄이 바뀌는 글(wordWrap)을 높이를 직접 재서 width 너비로 그립니다.
        /// GUILayout 이 스스로 잡는 높이는 가로 묶음 안에서 한 줄 높이로 잡히는 일이 있어(글이 칸 위아래로 넘침), 여러 줄 글은 이것으로 그립니다.
        /// </summary>
        /// <param name="minHeight">글이 한 줄이어도 차지할 높이(옆 단추와 맞출 때).</param>
        public static void WrappedLabel(string text, GUIStyle style, float width, float minHeight = 0f)
        {
            GUIContent content = TempContent(text ?? string.Empty);
            float height = Mathf.Max(minHeight, Mathf.Ceil(style.CalcHeight(content, width)));
            Rect rect = GUILayoutUtility.GetRect(width, height, style, GUILayout.Width(width), GUILayout.Height(height));
            GUI.Label(rect, content, style);
        }

        /// <summary>
        /// 세로로만 스크롤하는 영역. 가로 스크롤바는 그리지 않으므로 안의 내용은 ListWidth 로 너비를 맞춥니다.
        /// </summary>
        public static Vector2 BeginVerticalScroll(Vector2 scroll, params GUILayoutOption[] options)
        {
            return GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, options);
        }

        /// <summary>스크롤 영역 안에서 쓸 수 있는 너비. 세로 스크롤바 자리를 늘 비워 둡니다.</summary>
        public static float ListWidth(float available, UiStyles styles)
        {
            return Mathf.Max(styles.Px(80f), available - styles.Px(ScrollbarReserve));
        }

        #endregion

        #region Public API - Switch

        /// <summary>ON/OFF 알약 스위치. 누르면 바뀐 값을 돌려줍니다.</summary>
        public static bool Switch(Rect rect, bool value, UiStyles styles, bool isEnabled = true)
        {
            if (Event.current.type == EventType.Repaint)
            {
                DrawSwitch(rect, value, styles, isEnabled);
            }

            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && isEnabled;
            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            GUI.enabled = wasEnabled;
            if (clicked)
            {
                Play(value ? UiSound.ToggleOff : UiSound.ToggleOn);
                return value == false;
            }

            return value;
        }

        /// <summary>GUILayout 한 줄: 왼쪽 글, 오른쪽 스위치.</summary>
        public static bool LayoutSwitch(string label, bool value, UiStyles styles)
        {
            //== 글과 스위치 칸을 같은 높이·같은 바깥 여백(입력 칸과 같음)으로 잡아 글이 스위치와 한 줄에 서고, 오른쪽 끝이 다른 칸과 맞게 한다
            float height = styles.Px(FieldHeight);
            float width = styles.Px(64f);
            float switchHeight = styles.Px(SwitchHeight);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, styles.Label, GUILayout.ExpandWidth(true), GUILayout.Height(height));
            Rect cell = GUILayoutUtility.GetRect(GUIContent.none, styles.TextField, GUILayout.Width(width), GUILayout.Height(height));
            Rect rect = new Rect(cell.x, Mathf.Round(cell.y + (cell.height - switchHeight) * 0.5f), width, switchHeight);
            bool result = Switch(rect, value, styles);
            GUILayout.EndHorizontal();
            return result;
        }

        #endregion

        #region Public API - Slider, Progress

        /// <summary>둥근 막대 슬라이더. 막대 어디를 눌러도 그 값으로 옮기고 끌 수 있습니다.</summary>
        public static float Slider(Rect rect, float value, float min, float max, UiStyles styles)
        {
            int id = GUIUtility.GetControlID(SliderHash, FocusType.Passive, rect);
            Event current = Event.current;
            float knob = rect.height;
            Rect track = new Rect(rect.x + knob * 0.5f, rect.y + rect.height * 0.35f, rect.width - knob, rect.height * 0.3f);

            switch (current.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (current.button == 0 && rect.Contains(current.mousePosition))
                    {
                        GUIUtility.hotControl = id;
                        value = ValueAt(current.mousePosition.x, track, min, max);
                        GUI.changed = true;
                        current.Use();
                    }

                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        value = ValueAt(current.mousePosition.x, track, min, max);
                        GUI.changed = true;
                        current.Use();
                    }

                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = 0;
                        current.Use();
                        RaiseClicked();
                    }

                    break;
                case EventType.Repaint:
                    float t = Mathf.InverseLerp(min, max, value);
                    DrawRounded(track, UiTheme.Track, track.height * 0.5f);
                    DrawRounded(new Rect(track.x, track.y, track.width * t, track.height), UiTheme.Accent, track.height * 0.5f);
                    Rect knobRect = new Rect(track.x + track.width * t - knob * 0.5f, rect.y, knob, knob);
                    DrawRounded(knobRect, UiTheme.Accent, knob * 0.5f);
                    DrawRounded(new Rect(knobRect.x + knob * 0.2f, knobRect.y + knob * 0.2f, knob * 0.6f, knob * 0.6f), UiTheme.Knob, knob * 0.3f);
                    break;
            }

            return Mathf.Clamp(value, min, max);
        }

        /// <summary>진행 막대. value 는 0~1.</summary>
        public static void Progress(Rect rect, float value)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            DrawRounded(rect, UiTheme.Track, rect.height * 0.5f);
            Rect fill = new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(value), rect.height);
            if (fill.width > 0.5f)
            {
                DrawRounded(fill, UiTheme.Accent, rect.height * 0.5f);
            }
        }

        #endregion

        #region Public API - Drawing

        public static void DrawRounded(Rect rect, Color color, float radius)
        {
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return;
            }

            radius = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);
        }

        public static void DrawLine(Rect rect, Color color)
        {
            if (Event.current.type == EventType.Repaint)
            {
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
            }
        }

        #endregion

        #region Private Helpers

        //== 스타일이 새로 만들어졌으면 옛 스타일을 키로 한 캐시를 비운다(UiStyles.Generation)
        private static void ForgetOldStyles()
        {
            if (_styleGeneration == UiStyles.Generation)
            {
                return;
            }

            _styleGeneration = UiStyles.Generation;
            _marginOnly.Clear();
            _dropdownPadded.Clear();
        }

        //== 바깥 여백만 원본과 같은 빈 모양(자리 잡기용)
        private static GUIStyle MarginOnly(GUIStyle source)
        {
            ForgetOldStyles();
            if (_marginOnly.TryGetValue(source, out GUIStyle style))
            {
                return style;
            }

            style = new GUIStyle { margin = new RectOffset(source.margin.left, source.margin.right, source.margin.top, source.margin.bottom) };
            _marginOnly[source] = style;
            return style;
        }

        private static GUIStyle DropdownPadded(GUIStyle style, UiStyles styles)
        {
            ForgetOldStyles();
            if (_dropdownPadded.TryGetValue(style, out GUIStyle padded))
            {
                return padded;
            }

            padded = new GUIStyle(style);
            padded.padding = new RectOffset(style.padding.left, style.padding.right + styles.PxInt(DropdownArrowWidth + 6f), style.padding.top, style.padding.bottom);
            padded.clipping = TextClipping.Clip;
            _dropdownPadded[style] = padded;
            return padded;
        }

        private static GUIStyle DropdownArrow(UiStyles styles)
        {
            if (_dropdownArrowSource != styles.Label)
            {
                _dropdownArrowSource = styles.Label;
                _dropdownArrow = new GUIStyle(styles.Label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, margin = new RectOffset(), padding = new RectOffset() };
                _dropdownArrow.normal.textColor = UiTheme.InkMuted;
            }

            return _dropdownArrow;
        }

        private static void DrawSwitch(Rect rect, bool value, UiStyles styles, bool isEnabled)
        {
            float alpha = isEnabled ? 1f : 0.45f;
            Color track = UiTheme.WithAlpha(value ? UiTheme.Accent : UiTheme.Track, alpha);
            DrawRounded(rect, track, rect.height * 0.5f);

            float inset = Mathf.Max(2f, rect.height * 0.12f);
            float knob = rect.height - inset * 2f;
            float knobX = value ? rect.xMax - inset - knob : rect.x + inset;
            DrawRounded(new Rect(knobX, rect.y + inset, knob, knob), UiTheme.WithAlpha(UiTheme.Knob, alpha), knob * 0.5f);

            //== 알약 안에 ON/OFF 글자. 손잡이 반대쪽에 둔다
            GUIStyle text = value ? styles.SwitchOnText : styles.SwitchOffText;
            Rect label = value
                ? new Rect(rect.x + inset, rect.y, rect.width - knob - inset * 3f, rect.height)
                : new Rect(rect.x + knob + inset * 2f, rect.y, rect.width - knob - inset * 3f, rect.height);
            Color previous = GUI.color;
            GUI.color = UiTheme.WithAlpha(previous, alpha);
            GUI.Label(label, value ? Texts.Get("common.on") : Texts.Get("common.off"), text);
            GUI.color = previous;
        }

        private static float ValueAt(float x, Rect track, float min, float max)
        {
            float t = track.width > 0f ? Mathf.Clamp01((x - track.x) / track.width) : 0f;
            return Mathf.Lerp(min, max, t);
        }

        #endregion
    }
}
