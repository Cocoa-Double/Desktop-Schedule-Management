using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Settings
{
    /// <summary>
    /// 설정 창. 왼쪽 탭과 오른쪽 옵션 줄(스위치, 드롭다운, 슬라이더, 버튼, 단축키)을 그립니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 무엇을 바꾸는지는 앱이 SetPages 로 넘긴 SettingsPage 가 정합니다. 이 화면은 줄을 그리고, 바뀐 값을 줄의 Set 으로 돌려줄 뿐입니다.
    /// 모양은 하늘색 테마(UiStyles), 크기는 UiScale 배율을 따르며 아래 상수는 1배 기준입니다.
    /// </para>
    /// <para>
    /// GUILayout 을 쓰지 않고 사각형을 직접 계산합니다. 드롭다운 목록은 다른 줄 위에 떠야 하므로, 열려 있으면 OnGUI 처음에 클릭을 먼저 처리하고 맨 나중에 그립니다.
    /// 제목 띠를 끌어 옮기고, 위치는 다음 실행까지 기억합니다. ESC 는 드롭다운, 그다음 창을 닫습니다.
    /// 열린 동안 창(과 펼친 드롭다운) 위에서만 클릭을 받도록 IScreenPanel 로 알립니다.
    /// </para>
    /// <para>
    /// 단축키 줄: 단추를 누르면 입력을 기다리고(HotkeyCapture.IsActive), 다음 조합을 받습니다. Esc 는 취소, 수식 키 없는 Backspace 는 지우기.
    /// 받아들이지 못하면(수식 키 없음, 다른 동작과 겹침) 그 줄 설명 자리에 이유를 보여 줍니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class SettingsView : MonoBehaviour, IScreenPanel
    {
        #region Constants

        private const string PositionKeyX = "DesktopSchedule.Settings.X";
        private const string PositionKeyY = "DesktopSchedule.Settings.Y";

        //== 대시보드(-50)보다 위, 말풍선(-60)보다 아래
        private const int GuiDepth = -55;

        private const float Inset = 6f;
        private const float TitleHeight = 36f;
        private const float SidebarWidth = 132f;
        private const float TabHeight = 40f;
        private const float Gap = 8f;
        private const float RowPadding = 12f;

        //== 줄 이름 왼쪽 배지 한 변(UI 크기 1배 기준)
        private const float BadgeSize = 22f;
        private const float RowMinHeight = 48f;
        private const float HeaderHeight = 30f;
        private const float SwitchWidth = 64f;
        private const float SwitchHeight = 28f;
        private const float DropdownWidth = 210f;
        private const float TextWidth = 260f;
        private const float ControlHeight = 32f;
        private const float SliderWidth = 160f;
        private const float SliderValueWidth = 52f;
        private const int PopupMaxVisible = 8;

        #endregion

        #region Fields

        [Tooltip("글자 크기(UI 크기 1배 기준).")]
        [SerializeField]
        private int _fontSize = 14;

        [Tooltip("창 크기(UI 크기 1배 기준, 픽셀).")]
        [SerializeField]
        private Vector2 _size = new Vector2(640f, 500f);

        private readonly List<SettingsPage> _pages = new List<SettingsPage>();
        private int _page;

        private bool _isOpen;
        private Rect _rect;
        private bool _hasRect;
        private Vector2 _scroll;
        private UiStyles _styles;

        //== 제목 띠 끌기
        private bool _isDragging;
        private Vector2 _dragOffset;

        //== 펼친 드롭다운. 없으면 null
        private SettingsChoiceRow _popupRow;
        private Rect _popupRect;
        private int _popupFirst;
        private IReadOnlyList<string> _popupOptions;

        //== 입력을 기다리는 단축키 줄. 없으면 null. 마지막으로 거절된 줄과 이유
        private SettingsHotkeyRow _captureRow;
        private SettingsHotkeyRow _hotkeyErrorRow;
        private string _hotkeyErrorKey;

        //== 줄 글 모양(바깥 여백 없음)과 드롭다운 ▾. 원본이 바뀌면(배율) 다시 만든다
        //== 옆 탭 너비 캐시(SidebarWidthFor)
        private float _sidebarWidth;
        private GUIStyle _sidebarWidthStyle;
        private int _sidebarWidthVersion = -1;
        private bool _isSidebarWidthValid;

        private GUIStyle _rowStyleSource;
        private GUIStyle _rowLabel;
        private GUIStyle _rowDescription;
        private GUIStyle _sliderValue;
        private GUIStyle _dropdownArrow;

        #endregion

        #region Events

        /// <summary>창이 열리거나 닫혔습니다.</summary>
        public event Action<bool> OpenChanged;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _isOpen; }
        }

        #endregion

        #region Unity Events

        private void OnGUI()
        {
            if (_isOpen == false || _pages.Count == 0)
            {
                return;
            }

            GUI.depth = GuiDepth;
            _styles = UiStyles.Get(_fontSize);
            _styles.Begin();
            EnsureRowStyles(_styles);
            EnsureRect();

            Event current = Event.current;
            if (_captureRow != null && HandleCaptureInput(current))
            {
                return;
            }

            if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape && GUIUtility.keyboardControl == 0)
            {
                current.Use();
                if (_popupRow != null)
                {
                    ClosePopup();
                }
                else
                {
                    Close();
                }

                return;
            }

            //== 펼친 드롭다운이 아래 줄보다 먼저 클릭을 받아야 한다
            if (_popupRow != null && HandlePopupInput(current))
            {
                return;
            }

            HandleTitleDrag(current);
            DrawWindow();

            if (_popupRow != null)
            {
                DrawPopup();
            }
        }

        private void OnDisable()
        {
            Close();
        }

        #endregion

        #region Public API

        /// <summary>그릴 탭들. 다시 부르면 바꿉니다.</summary>
        public void SetPages(IReadOnlyList<SettingsPage> pages)
        {
            _pages.Clear();
            if (pages != null)
            {
                for (int i = 0; i < pages.Count; i++)
                {
                    if (pages[i] != null)
                    {
                        _pages.Add(pages[i]);
                    }
                }
            }

            _page = Mathf.Clamp(_page, 0, Mathf.Max(0, _pages.Count - 1));
            _isSidebarWidthValid = false;
            ClosePopup();
        }

        /// <summary>titleKey 탭을 골라 엽니다(예: 할 일 탭의 'AI 설정 열기'). 없는 탭이면 지금 탭 그대로.</summary>
        public void OpenPage(string titleKey)
        {
            for (int i = 0; i < _pages.Count; i++)
            {
                if (_pages[i].TitleKey == titleKey)
                {
                    _page = i;
                    _scroll = Vector2.zero;
                    ClosePopup();
                    break;
                }
            }

            Open();
        }

        public void Open()
        {
            if (_isOpen)
            {
                return;
            }

            _isOpen = true;
            OpenChanged?.Invoke(true);
            UiControls.Play(UiSound.Open);
        }

        public void Close()
        {
            if (_isOpen == false)
            {
                return;
            }

            _isOpen = false;
            _isDragging = false;
            ClosePopup();
            StopCapture();
            _hotkeyErrorRow = null;
            GUIUtility.keyboardControl = 0;
            SavePosition();
            OpenChanged?.Invoke(false);
            UiControls.Play(UiSound.Close);
        }

        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            if (_isOpen == false || _hasRect == false)
            {
                return false;
            }

            Vector2 gui = UiScreen.ToGui(screenPosition);
            return _rect.Contains(gui) || (_popupRow != null && _popupRect.Contains(gui));
        }

        #endregion

        #region Private Helpers - Window

        private void DrawWindow()
        {
            UiStyles s = _styles;
            if (Event.current.type == EventType.Repaint)
            {
                s.Window.Draw(_rect, false, false, false, false);
            }

            Rect title = TitleRect();
            if (UiControls.TitleBar(title, Texts.Get("settings.title"), s))
            {
                Close();
                return;
            }

            float top = title.yMax + s.Px(Gap + 2f);
            float bottom = _rect.yMax - s.Px(14f);
            Rect sidebar = new Rect(_rect.x + s.Px(14f), top, SidebarWidthFor(s), bottom - top);
            DrawSidebar(sidebar);

            Rect content = new Rect(sidebar.xMax + s.Px(12f), top, _rect.xMax - s.Px(14f) - sidebar.xMax - s.Px(12f), bottom - top);
            DrawRows(content);
        }

        private void DrawSidebar(Rect rect)
        {
            UiStyles s = _styles;
            if (Event.current.type == EventType.Repaint)
            {
                s.Sidebar.Draw(rect, false, false, false, false);
            }

            float y = rect.y + s.Px(6f);
            for (int i = 0; i < _pages.Count; i++)
            {
                Rect tab = new Rect(rect.x + s.Px(6f), y, rect.width - s.Px(12f), s.Px(TabHeight));
                bool isSelected = i == _page;
                bool isClicked = GUI.Toggle(tab, isSelected, Texts.Get(_pages[i].TitleKey), s.SidebarTab) != isSelected;
                if (isClicked && isSelected == false)
                {
                    UiControls.RaiseClicked();
                    _page = i;
                    _scroll = Vector2.zero;
                    ClosePopup();
                    StopCapture();
                    _hotkeyErrorRow = null;
                }

                y += s.Px(TabHeight + 4f);
            }
        }

        private void DrawRows(Rect content)
        {
            UiStyles s = _styles;
            SettingsPage page = _pages[_page];
            float width = content.width;
            float totalHeight = MeasureRows(page, width);
            bool needsScroll = totalHeight > content.height;
            float innerWidth = needsScroll ? width - s.Px(14f) : width;
            if (needsScroll)
            {
                totalHeight = MeasureRows(page, innerWidth);
            }

            _scroll = GUI.BeginScrollView(content, _scroll, new Rect(0f, 0f, innerWidth, totalHeight), false, false, GUIStyle.none, needsScroll ? GUI.skin.verticalScrollbar : GUIStyle.none);
            float y = 0f;
            for (int i = 0; i < page.Rows.Count; i++)
            {
                SettingsRow row = page.Rows[i];
                if (row.IsVisible == false)
                {
                    continue;
                }

                float height = MeasureRow(row, innerWidth);
                Rect rect = new Rect(0f, y, innerWidth, height);
                DrawRow(row, rect, content);
                y += height + s.Px(Gap);
            }

            GUI.EndScrollView();
        }

        private void DrawRow(SettingsRow row, Rect rect, Rect content)
        {
            UiStyles s = _styles;
            if (row is SettingsHeaderRow)
            {
                GUI.Label(rect, "▶ " + Texts.Get(row.LabelKey), s.SectionHeader);
                return;
            }

            if (Event.current.type == EventType.Repaint)
            {
                s.SettingRow.Draw(rect, false, false, false, false);
            }

            bool isEnabled = row.IsEnabled;
            float controlWidth = ControlWidth(row);
            float padding = s.Px(RowPadding);
            float badge = BadgeWidth(row);
            float textWidth = rect.width - controlWidth - padding * 3f - badge;
            string description = GetDescription(row, isEnabled);
            float labelHeight = UiControls.TextHeight(s.StrongLabel, Texts.Get(row.LabelKey), textWidth);
            float descHeight = string.IsNullOrEmpty(description) ? 0f : UiControls.TextHeight(s.SmallLabel, description, textWidth);
            float textTop = rect.y + (rect.height - labelHeight - descHeight) * 0.5f;
            float textLeft = rect.x + padding + badge;

            if (badge > 0f)
            {
                float size = s.Px(BadgeSize);
                Rect badgeRect = new Rect(rect.x + padding, Mathf.Round(rect.y + (rect.height - size) * 0.5f), size, size);
                Texture icon = row.BadgeIconGetter != null ? row.BadgeIconGetter() : null;
                if (icon != null)
                {
                    if (Event.current.type == EventType.Repaint)
                    {
                        GUI.DrawTexture(badgeRect, icon, ScaleMode.ScaleToFit, true);
                    }
                }
                else
                {
                    UiBadge.Draw(badgeRect, row.BadgeText, row.BadgeColor, s);
                }
            }

            //== 소수 좌표면 글이 흐려지고 줄마다 반 픽셀씩 어긋나 보이므로 정수로 맞춘다
            textTop = Mathf.Round(textTop);
            GUI.Label(new Rect(textLeft, textTop, textWidth, labelHeight), Texts.Get(row.LabelKey), _rowLabel);
            if (descHeight > 0f)
            {
                GUI.Label(new Rect(textLeft, textTop + labelHeight, textWidth, descHeight), description, _rowDescription);
            }

            Rect control = new Rect(rect.xMax - padding - controlWidth, rect.y, controlWidth, rect.height);
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && isEnabled;
            switch (row)
            {
                case SettingsToggleRow toggle:
                    DrawToggle(toggle, control, isEnabled);
                    break;
                case SettingsChoiceRow choice:
                    DrawChoice(choice, control, content);
                    break;
                case SettingsSliderRow slider:
                    DrawSlider(slider, control);
                    break;
                case SettingsButtonRow button:
                    DrawButton(button, control);
                    break;
                case SettingsHotkeyRow hotkey:
                    DrawHotkey(hotkey, control);
                    break;
                case SettingsTextRow text:
                    DrawText(text, control);
                    break;
                case SettingsPictureRow picture:
                    DrawPicture(picture, control);
                    break;
            }

            GUI.enabled = wasEnabled;
        }

        private void DrawToggle(SettingsToggleRow row, Rect control, bool isEnabled)
        {
            UiStyles s = _styles;
            Rect rect = Center(control, s.Px(SwitchWidth), s.Px(SwitchHeight));
            bool value = row.Get();
            bool next = UiControls.Switch(rect, value, s, isEnabled);
            if (next != value)
            {
                row.Set(next);
            }
        }

        private void DrawChoice(SettingsChoiceRow row, Rect control, Rect content)
        {
            UiStyles s = _styles;
            Rect rect = Center(control, control.width, s.Px(ControlHeight));
            IReadOnlyList<string> options = row.Options();
            int index = row.Get();
            string text = options != null && index >= 0 && index < options.Count ? options[index] : "-";

            if (UiControls.Button(rect, text, s.Dropdown) && options != null && options.Count > 0)
            {
                //== 스크롤 영역 안 좌표를 화면 좌표로 바꿔 둔다. 목록은 스크롤 영역 밖에 그린다
                Rect anchor = new Rect(content.x + rect.x - _scroll.x, content.y + rect.y - _scroll.y, rect.width, rect.height);
                OpenPopup(row, anchor, options, index);
            }

            //== ▾ 는 다른 화면의 드롭다운(UiControls.LayoutDropdownButton)과 같은 자리·색: 오른쪽 끝에서 6px 안, 16px 칸 가운데
            if (Event.current.type == EventType.Repaint)
            {
                float arrowWidth = s.Px(16f);
                GUI.Label(new Rect(rect.xMax - arrowWidth - s.Px(6f), rect.y, arrowWidth, rect.height), "▾", _dropdownArrow);
            }
        }

        private void DrawSlider(SettingsSliderRow row, Rect control)
        {
            UiStyles s = _styles;
            float valueWidth = row.Format != null ? s.Px(SliderValueWidth) : 0f;
            Rect sliderRect = Center(new Rect(control.x, control.y, control.width - valueWidth, control.height), control.width - valueWidth, s.Px(22f));
            float value = row.Get();
            float next = UiControls.Slider(sliderRect, value, row.Min, row.Max, s);
            if (Mathf.Abs(next - value) > 0.0001f)
            {
                row.Set(next);
                value = next;
            }

            if (row.Format != null)
            {
                GUI.Label(new Rect(control.xMax - valueWidth, control.y, valueWidth, control.height), row.Format(value), _sliderValue);
            }
        }

        private void DrawButton(SettingsButtonRow row, Rect control)
        {
            UiStyles s = _styles;
            Rect rect = Center(control, control.width, s.Px(ControlHeight));
            if (UiControls.Button(rect, Texts.Get(row.ButtonKey), s.Button))
            {
                row.OnClick();
            }
        }

        private void DrawPicture(SettingsPictureRow row, Rect control)
        {
            Texture texture = row.Get();
            if (texture == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            float size = _styles.Px(row.Size);
            GUI.DrawTexture(Center(control, size, size), texture, ScaleMode.ScaleToFit, true);
        }

        private void DrawText(SettingsTextRow row, Rect control)
        {
            UiStyles s = _styles;
            Rect rect = Center(control, control.width, s.Px(ControlHeight));
            string value = row.Get() ?? string.Empty;
            string next = row.IsSecret ? GUI.PasswordField(rect, value, '●', s.TextField) : GUI.TextField(rect, value, s.TextField);
            if (next != value)
            {
                row.Set(next);
            }
        }

        private void DrawHotkey(SettingsHotkeyRow row, Rect control)
        {
            UiStyles s = _styles;
            Rect rect = Center(control, control.width, s.Px(ControlHeight));
            bool isCapturing = _captureRow == row;
            HotkeyBinding binding = row.Get();
            string text = isCapturing ? Texts.Get("settings.hotkey.press") : binding.IsEmpty ? Texts.Get("settings.hotkey.none") : binding.ToString();
            if (UiControls.Button(rect, text, isCapturing ? s.Button : s.Dropdown))
            {
                if (isCapturing)
                {
                    StopCapture();
                }
                else
                {
                    ClosePopup();
                    _captureRow = row;
                    _hotkeyErrorRow = null;
                    GUIUtility.keyboardControl = 0;
                    HotkeyCapture.IsActive = true;
                }
            }
        }

        //== 단축키를 기다리는 중의 키 입력. 처리했으면 true
        private bool HandleCaptureInput(Event current)
        {
            if (current.type != EventType.KeyDown || current.keyCode == KeyCode.None)
            {
                return false;
            }

            current.Use();
            SettingsHotkeyRow row = _captureRow;
            if (current.keyCode == KeyCode.Escape)
            {
                StopCapture();
                return true;
            }

            HotkeyBinding binding;
            if (current.keyCode == KeyCode.Backspace && current.control == false && current.alt == false && current.shift == false && current.command == false)
            {
                binding = HotkeyBinding.None;
            }
            else if (HotkeyCapture.TryRead(current, out binding) == false)
            {
                //== 수식 키만 누른 중. 계속 기다린다
                return true;
            }
            else if (binding.IsUsable == false)
            {
                _hotkeyErrorRow = row;
                _hotkeyErrorKey = "settings.hotkey.need_modifier";
                StopCapture();
                return true;
            }

            string errorKey = row.Set(binding);
            _hotkeyErrorRow = errorKey != null ? row : null;
            _hotkeyErrorKey = errorKey;
            UiControls.RaiseClicked();
            StopCapture();
            return true;
        }

        private void StopCapture()
        {
            _captureRow = null;
            HotkeyCapture.IsActive = false;
        }

        #endregion

        #region Private Helpers - Popup

        private void OpenPopup(SettingsChoiceRow row, Rect anchor, IReadOnlyList<string> options, int index)
        {
            UiStyles s = _styles;
            _popupRow = row;
            _popupOptions = options;

            int visible = Mathf.Min(PopupMaxVisible, options.Count);
            float itemHeight = s.Px(ControlHeight);
            float padding = s.DropdownList.padding.vertical;
            float height = visible * itemHeight + padding;
            float width = Mathf.Max(anchor.width, MeasureOptions(options) + s.Px(32f));
            float y = anchor.yMax + s.Px(2f);
            if (y + height > Screen.height && anchor.y - height - s.Px(2f) >= 0f)
            {
                y = anchor.y - height - s.Px(2f);
            }

            float x = Mathf.Clamp(anchor.xMax - width, 0f, Mathf.Max(0f, Screen.width - width));
            _popupRect = new Rect(x, Mathf.Clamp(y, 0f, Mathf.Max(0f, Screen.height - height)), width, height);
            _popupFirst = Mathf.Clamp(index - visible / 2, 0, Mathf.Max(0, options.Count - visible));
        }

        private void ClosePopup()
        {
            _popupRow = null;
            _popupOptions = null;
        }

        //== 처리했으면 true(이번 이벤트는 다른 곳에 주지 않는다)
        private bool HandlePopupInput(Event current)
        {
            UiStyles s = _styles;
            if (current.type == EventType.ScrollWheel && _popupRect.Contains(current.mousePosition))
            {
                int visible = Mathf.Min(PopupMaxVisible, _popupOptions.Count);
                _popupFirst = Mathf.Clamp(_popupFirst + (current.delta.y > 0f ? 1 : -1), 0, Mathf.Max(0, _popupOptions.Count - visible));
                current.Use();
                return true;
            }

            if (current.type != EventType.MouseDown)
            {
                return false;
            }

            if (_popupRect.Contains(current.mousePosition))
            {
                float itemHeight = s.Px(ControlHeight);
                int index = _popupFirst + Mathf.FloorToInt((current.mousePosition.y - _popupRect.y - s.DropdownList.padding.top) / itemHeight);
                if (index >= 0 && index < _popupOptions.Count)
                {
                    SettingsChoiceRow row = _popupRow;
                    ClosePopup();
                    UiControls.RaiseClicked();
                    if (row.Get() != index)
                    {
                        row.Set(index);
                    }
                }

                current.Use();
                return true;
            }

            //== 목록 밖을 누르면 닫기만 한다. 드롭다운 자신을 다시 누른 경우도 여기서 닫힌다
            ClosePopup();
            current.Use();
            return true;
        }

        private void DrawPopup()
        {
            UiStyles s = _styles;
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            s.DropdownList.Draw(_popupRect, false, false, false, false);
            float itemHeight = s.Px(ControlHeight);
            int visible = Mathf.Min(PopupMaxVisible, _popupOptions.Count);
            int selected = _popupRow.Get();
            Vector2 mouse = Event.current.mousePosition;
            float x = _popupRect.x + s.DropdownList.padding.left;
            float width = _popupRect.width - s.DropdownList.padding.horizontal;
            for (int i = 0; i < visible; i++)
            {
                int index = _popupFirst + i;
                Rect item = new Rect(x, _popupRect.y + s.DropdownList.padding.top + i * itemHeight, width, itemHeight);
                bool isHover = item.Contains(mouse);
                (index == selected ? s.DropdownItemSelected : s.DropdownItem).Draw(item, _popupOptions[index], isHover, false, false, false);
            }

            //== 더 있으면 오른쪽에 위치 막대
            if (_popupOptions.Count > visible)
            {
                float trackHeight = _popupRect.height - s.Px(12f);
                float thumbHeight = trackHeight * visible / _popupOptions.Count;
                float thumbY = _popupRect.y + s.Px(6f) + (trackHeight - thumbHeight) * _popupFirst / Mathf.Max(1, _popupOptions.Count - visible);
                UiControls.DrawRounded(new Rect(_popupRect.xMax - s.Px(8f), thumbY, s.Px(4f), thumbHeight), UiTheme.Frame, s.Px(2f));
            }
        }

        private float MeasureOptions(IReadOnlyList<string> options)
        {
            float width = 0f;
            for (int i = 0; i < options.Count; i++)
            {
                width = Mathf.Max(width, UiControls.TextWidth(_styles.DropdownItemSelected, options[i]));
            }

            return width;
        }

        #endregion

        #region Private Helpers - Layout

        //== 옆 탭 너비: SidebarWidth 이상, 가장 긴 탭 이름(긴 언어)이 잘리지 않게 넓히되 창 너비의 40% 까지. 언어·스타일이 바뀔 때만 다시 잰다
        private float SidebarWidthFor(UiStyles s)
        {
            if (_sidebarWidthStyle == s.SidebarTab && _sidebarWidthVersion == Texts.Version && _isSidebarWidthValid)
            {
                return Mathf.Min(_sidebarWidth, _rect.width * 0.4f);
            }

            float width = s.Px(SidebarWidth);
            for (int i = 0; i < _pages.Count; i++)
            {
                //== 탭 단추는 옆 탭 안쪽에 좌우 6 씩 들어가 그려진다
                width = Mathf.Max(width, Mathf.Ceil(UiControls.TextWidth(s.SidebarTab, Texts.Get(_pages[i].TitleKey))) + s.Px(12f));
            }

            _sidebarWidth = width;
            _sidebarWidthStyle = s.SidebarTab;
            _sidebarWidthVersion = Texts.Version;
            _isSidebarWidthValid = true;
            return Mathf.Min(_sidebarWidth, _rect.width * 0.4f);
        }

        private Rect TitleRect()
        {
            return new Rect(_rect.x + _styles.Px(Inset), _rect.y + _styles.Px(Inset), _rect.width - _styles.Px(Inset * 2f), _styles.Px(TitleHeight));
        }

        private float MeasureRows(SettingsPage page, float width)
        {
            float height = 0f;
            for (int i = 0; i < page.Rows.Count; i++)
            {
                if (page.Rows[i].IsVisible)
                {
                    height += MeasureRow(page.Rows[i], width) + _styles.Px(Gap);
                }
            }

            return Mathf.Max(0f, height - _styles.Px(Gap));
        }

        private float MeasureRow(SettingsRow row, float width)
        {
            UiStyles s = _styles;
            if (row is SettingsHeaderRow)
            {
                return s.Px(HeaderHeight);
            }

            float padding = s.Px(RowPadding);
            float textWidth = width - ControlWidth(row) - padding * 3f - BadgeWidth(row);
            float height = UiControls.TextHeight(s.StrongLabel, Texts.Get(row.LabelKey), textWidth);
            string description = GetDescription(row, row.IsEnabled);
            if (string.IsNullOrEmpty(description) == false)
            {
                height += UiControls.TextHeight(s.SmallLabel, description, textWidth);
            }

            float minHeight = row is SettingsPictureRow picture ? s.Px(picture.Size) : 0f;
            return Mathf.Max(Mathf.Max(s.Px(RowMinHeight), minHeight + padding * 2f), height + padding * 2f);
        }

        //== 배지가 있으면 배지와 그 뒤 간격만큼 글 칸을 줄인다
        private float BadgeWidth(SettingsRow row)
        {
            return string.IsNullOrEmpty(row.BadgeText) && row.BadgeIconGetter == null ? 0f : _styles.Px(BadgeSize + 8f);
        }

        private float ControlWidth(SettingsRow row)
        {
            UiStyles s = _styles;
            switch (row)
            {
                case SettingsToggleRow _:
                    return s.Px(SwitchWidth);
                case SettingsChoiceRow _:
                    return s.Px(DropdownWidth);
                case SettingsSliderRow slider:
                    return s.Px(SliderWidth) + (slider.Format != null ? s.Px(SliderValueWidth) : 0f);
                case SettingsButtonRow button:
                    return Mathf.Max(s.Px(96f), UiControls.TextWidth(s.Button, Texts.Get(button.ButtonKey)) + s.Px(8f));
                case SettingsHotkeyRow _:
                    return s.Px(DropdownWidth);
                case SettingsTextRow _:
                    return s.Px(TextWidth);
                case SettingsPictureRow picture:
                    return s.Px(picture.Size);
                default:
                    return 0f;
            }
        }

        private string GetDescription(SettingsRow row, bool isEnabled)
        {
            if (isEnabled == false)
            {
                return Texts.Get("settings.unsupported");
            }

            //== 방금 거절된 단축키는 이유를 보여 준다
            if (row == _hotkeyErrorRow && string.IsNullOrEmpty(_hotkeyErrorKey) == false)
            {
                return "⚠ " + Texts.Get(_hotkeyErrorKey);
            }

            if (row.DescriptionGetter != null)
            {
                return row.DescriptionGetter();
            }

            return string.IsNullOrEmpty(row.DescriptionKey) ? null : Texts.Get(row.DescriptionKey);
        }

        //== 정수 좌표로 맞춰 글·테두리가 흐려지지 않게 한다
        private static Rect Center(Rect area, float width, float height)
        {
            return new Rect(Mathf.Round(area.x + (area.width - width) * 0.5f), Mathf.Round(area.y + (area.height - height) * 0.5f), width, height);
        }

        private void EnsureRowStyles(UiStyles s)
        {
            if (_rowStyleSource == s.StrongLabel)
            {
                return;
            }

            _rowStyleSource = s.StrongLabel;
            _rowLabel = new GUIStyle(s.StrongLabel) { margin = new RectOffset(), padding = new RectOffset() };
            _rowDescription = new GUIStyle(s.SmallLabel) { margin = new RectOffset(), padding = new RectOffset(), wordWrap = true };
            _sliderValue = new GUIStyle(s.StrongLabel) { alignment = TextAnchor.MiddleRight, wordWrap = false, margin = new RectOffset(), padding = new RectOffset() };
            _dropdownArrow = new GUIStyle(s.Label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, margin = new RectOffset(), padding = new RectOffset() };
            _dropdownArrow.normal.textColor = UiTheme.InkMuted;
            _dropdownArrow.hover.textColor = UiTheme.InkMuted;
        }

        //== 처음 열 때 저장된 위치, 없으면 화면 가운데. 배율이 바뀌면 크기만 바꾼다
        private void EnsureRect()
        {
            Vector2 size = _size * _styles.Scale;
            size.x = Mathf.Min(size.x, Screen.width);
            size.y = Mathf.Min(size.y, Screen.height);
            if (_hasRect)
            {
                _rect.size = size;
                _rect = UiScreen.ClampToScreen(_rect);
                return;
            }

            _rect = UiScreen.LoadRect(PositionKeyX, PositionKeyY, size, new Vector2((Screen.width - size.x) * 0.5f, (Screen.height - size.y) * 0.5f));
            _hasRect = true;
        }

        private void HandleTitleDrag(Event current)
        {
            Rect title = TitleRect();
            Rect handle = new Rect(title.x, title.y, title.width - title.height, title.height);
            switch (current.type)
            {
                case EventType.MouseDown:
                    if (current.button == 0 && handle.Contains(current.mousePosition))
                    {
                        _isDragging = true;
                        _dragOffset = current.mousePosition - _rect.position;
                        ClosePopup();
                        current.Use();
                    }

                    break;
                case EventType.MouseDrag:
                    if (_isDragging)
                    {
                        _rect.position = current.mousePosition - _dragOffset;
                        _rect = UiScreen.ClampToScreen(_rect);
                        current.Use();
                    }

                    break;
                case EventType.MouseUp:
                    if (_isDragging)
                    {
                        _isDragging = false;
                        SavePosition();
                        current.Use();
                    }

                    break;
            }
        }

        private void SavePosition()
        {
            if (_hasRect == false)
            {
                return;
            }

            UiScreen.SavePosition(PositionKeyX, PositionKeyY, _rect.position);
        }

        #endregion
    }
}
