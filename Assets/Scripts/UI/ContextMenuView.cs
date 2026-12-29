using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Interaction;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI
{
    /// <summary>
    /// 우클릭 메뉴를 그립니다. 항목(ContextMenuItem)을 받아 연 위치에 세로로 나열하고, 고르면 그 항목을 실행한 뒤 닫힙니다.
    /// </summary>
    /// <remarks>
    /// 프리팹·패널 설정 없이 IMGUI 로 그립니다. 모양은 UiStyles(하늘색 테마), 크기는 UiScale 배율을 따릅니다(아래 상수는 1배 기준).
    /// 메뉴 밖을 누르거나 ESC 를 누르면 아무것도 실행하지 않고 닫힙니다.
    /// 머리 줄(Header)은 옅은 강조 바탕, 체크 줄(Check)은 왼쪽에 체크 상자 그림, 단축키 글은 오른쪽 열에 흐리게 그립니다.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class ContextMenuView : MonoBehaviour
    {
        #region Constants

        private const float Padding = 6f;
        private const float ItemHeight = 30f;
        private const float SeparatorHeight = 11f;
        private const float MinWidth = 160f;

        //== 글이 길어도 이 너비를 넘지 않는다(넘는 글은 잘림)
        private const float MaxWidth = 320f;
        private const float ItemTextPadding = 28f;

        //== 체크 상자 크기와 글과의 간격, 단축키 열과 글 사이 간격(1배 기준)
        private const float CheckSize = 14f;
        private const float CheckGap = 8f;
        private const float ShortcutGap = 24f;

        //== 숫자가 작을수록 다른 OnGUI 보다 위에 그린다
        private const int GuiDepth = -100;

        #endregion

        #region Fields

        [Tooltip("글자 크기.")]
        [SerializeField]
        private int _fontSize = 14;

        private readonly List<ContextMenuItem> _items = new List<ContextMenuItem>();

        private bool _isOpen;

        //== 연 위치. IMGUI 좌표(왼쪽 위 원점)
        private Vector2 _anchor;

        private Rect _rect;

        private bool _isLayoutDirty;

        //== 메뉴를 연 프레임. 그 우클릭이 바로 "메뉴 밖 클릭"으로 처리되지 않게 한다
        private int _openedFrame = -1;

        private UiStyles _styles;

        //== 줄 모양별 스타일. 배율이 바뀌면 다시 만든다
        private UiStyles _styleSource;
        private GUIStyle _checkItem;
        private GUIStyle _headerItem;
        private GUIStyle _shortcutLabel;

        #endregion

        #region Events

        /// <summary>메뉴가 닫혔습니다. 항목을 골라 닫힌 경우 항목 실행보다 먼저 옵니다.</summary>
        public event Action Closed;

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
            if (_isOpen == false)
            {
                return;
            }

            GUI.depth = GuiDepth;
            UiStyles styles = UiStyles.Get(_fontSize);
            if (styles != _styles)
            {
                _styles = styles;
                _isLayoutDirty = true;
            }

            _styles.Begin();
            if (_isLayoutDirty)
            {
                CalculateLayout();
                _isLayoutDirty = false;
            }

            Event current = Event.current;
            if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape)
            {
                current.Use();
                Close();
                return;
            }

            if (current.type == EventType.MouseDown && Time.frameCount != _openedFrame && _rect.Contains(current.mousePosition) == false)
            {
                Close();
                return;
            }

            DrawMenu();
        }

        private void OnDisable()
        {
            Close();
        }

        #endregion

        #region Public API

        /// <summary>메뉴를 엽니다. 이미 열려 있으면 새 항목과 위치로 다시 엽니다. 항목은 복사해 두므로 넘긴 목록을 다시 써도 됩니다.</summary>
        /// <param name="items">표시할 항목.</param>
        /// <param name="screenPosition">연 위치. Input System 화면 좌표(왼쪽 아래 원점, 픽셀).</param>
        public void Open(IReadOnlyList<ContextMenuItem> items, Vector2 screenPosition)
        {
            _items.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null)
                {
                    _items.Add(items[i]);
                }
            }

            if (_items.Count == 0)
            {
                Close();
                return;
            }

            _anchor = UiScreen.ToGui(screenPosition);
            _isLayoutDirty = true;
            _openedFrame = Time.frameCount;
            _isOpen = true;
        }

        public void Close()
        {
            if (_isOpen == false)
            {
                return;
            }

            _isOpen = false;
            _items.Clear();
            Closed?.Invoke();
        }

        /// <summary>화면 좌표(왼쪽 아래 원점)가 열린 메뉴 위인지. 클릭 통과 판정에 씁니다. 연 뒤 첫 그리기 전에는 false.</summary>
        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            if (_isOpen == false || _isLayoutDirty)
            {
                return false;
            }

            return UiScreen.Contains(_rect, screenPosition);
        }

        #endregion

        #region Private Helpers

        private void DrawMenu()
        {
            UiStyles s = _styles;
            if (Event.current.type == EventType.Repaint)
            {
                s.MenuPanel.Draw(_rect, false, false, false, false);
            }

            float padding = s.Px(Padding);
            float itemHeight = s.Px(ItemHeight);
            float separatorHeight = s.Px(SeparatorHeight);
            float y = _rect.y + padding;
            float width = _rect.width - padding * 2f;
            for (int i = 0; i < _items.Count; i++)
            {
                ContextMenuItem item = _items[i];
                if (item.IsSeparator)
                {
                    Rect line = new Rect(_rect.x + padding * 2f, y + separatorHeight * 0.5f, width - padding * 2f, Mathf.Max(1f, s.Px(1f)));
                    UiControls.DrawLine(line, UiTheme.RowBorder);
                    y += separatorHeight;
                    continue;
                }

                Rect itemRect = new Rect(_rect.x + padding, y, width, itemHeight);
                y += itemHeight;

                GUIStyle style = GetItemStyle(item);
                bool isEnabled = GUI.enabled;
                GUI.enabled = item.IsEnabled || item.ItemKind == ContextMenuItem.Kind.Header;
                bool hasShortcut = string.IsNullOrEmpty(item.Shortcut) == false;

                //== 단축키가 있으면 이름 글은 단축키 앞에서 자른다(메뉴가 최대 너비라 긴 이름이 단축키 글 밑으로 겹쳤음). 단추(마우스 올림 바탕)는 줄 전체
                bool isClicked = UiControls.Button(itemRect, hasShortcut ? string.Empty : item.Label, style) && item.IsEnabled;
                if (hasShortcut && Event.current.type == EventType.Repaint)
                {
                    float shortcutWidth = UiControls.TextWidth(_shortcutLabel, item.Shortcut) + s.Px(ShortcutGap);
                    style.Draw(new Rect(itemRect.x, itemRect.y, Mathf.Max(0f, itemRect.width - shortcutWidth), itemRect.height), UiControls.TempContent(item.Label), false, false, false, false);
                }

                GUI.enabled = isEnabled;

                if (Event.current.type == EventType.Repaint)
                {
                    DrawExtras(item, itemRect, style);
                }

                if (isClicked)
                {
                    //== 닫으면 목록을 비우므로 실행할 항목을 먼저 잡아 두고, 실행 안에서 메뉴를 다시 열 수 있게 닫은 뒤 실행한다
                    ContextMenuItem selected = item;
                    Close();
                    selected.Select();
                    return;
                }
            }
        }

        private GUIStyle GetItemStyle(ContextMenuItem item)
        {
            EnsureItemStyles();
            switch (item.ItemKind)
            {
                case ContextMenuItem.Kind.Header:
                    return _headerItem;
                case ContextMenuItem.Kind.Check:
                    return _checkItem;
                default:
                    return item.IsChecked ? _styles.MenuItemChecked : _styles.MenuItem;
            }
        }

        //== 체크 상자(글 시작점 앞)와 오른쪽 단축키 글
        private void DrawExtras(ContextMenuItem item, Rect itemRect, GUIStyle style)
        {
            UiStyles s = _styles;
            if (item.ItemKind == ContextMenuItem.Kind.Check)
            {
                float box = Mathf.Round(s.Px(CheckSize));
                float x = itemRect.x + s.MenuItem.padding.left;
                float top = itemRect.y + (itemRect.height - box) * 0.5f;
                GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(top), box, box), UiTextures.Checkbox(item.IsChecked), ScaleMode.StretchToFill, true);
            }

            if (string.IsNullOrEmpty(item.Shortcut) == false)
            {
                Rect shortcutRect = new Rect(itemRect.x, itemRect.y, itemRect.width - style.padding.right, itemRect.height);
                _shortcutLabel.Draw(shortcutRect, item.Shortcut, false, false, false, false);
            }
        }

        private void EnsureItemStyles()
        {
            if (_styleSource == _styles)
            {
                return;
            }

            _styleSource = _styles;
            UiStyles s = _styles;
            RectOffset basePadding = s.MenuItem.padding;
            _checkItem = new GUIStyle(s.MenuItem) { clipping = TextClipping.Clip, padding = new RectOffset(basePadding.left + s.PxInt(CheckSize + CheckGap), basePadding.right, basePadding.top, basePadding.bottom) };
            _headerItem = new GUIStyle(s.MenuItemChecked) { fontStyle = FontStyle.Bold, clipping = TextClipping.Clip };
            _shortcutLabel = new GUIStyle(s.SmallLabel) { alignment = TextAnchor.MiddleRight, wordWrap = false, clipping = TextClipping.Overflow, margin = new RectOffset(), padding = new RectOffset() };
            _shortcutLabel.normal.textColor = UiTheme.InkMuted;
        }

        //== 가장 긴 글자에 맞춰 너비를 정하고, 화면 밖으로 나가지 않게 위치를 당긴다
        private void CalculateLayout()
        {
            UiStyles s = _styles;
            float width = s.Px(MinWidth);
            float height = s.Px(Padding) * 2f;
            for (int i = 0; i < _items.Count; i++)
            {
                ContextMenuItem item = _items[i];
                if (item.IsSeparator)
                {
                    height += s.Px(SeparatorHeight);
                    continue;
                }

                GUIStyle style = GetItemStyle(item);
                float textWidth = UiControls.TextWidth(style, item.Label) + s.Px(ItemTextPadding);
                if (string.IsNullOrEmpty(item.Shortcut) == false)
                {
                    textWidth += UiControls.TextWidth(_shortcutLabel, item.Shortcut) + s.Px(ShortcutGap);
                }

                width = Mathf.Max(width, textWidth);
                height += s.Px(ItemHeight);
            }

            width = Mathf.Min(width, s.Px(MaxWidth));
            float x = Mathf.Clamp(_anchor.x, 0f, Mathf.Max(0f, Screen.width - width));
            float y = Mathf.Clamp(_anchor.y, 0f, Mathf.Max(0f, Screen.height - height));
            _rect = new Rect(x, y, width, height);
        }

        #endregion
    }
}
