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
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class ContextMenuView : MonoBehaviour
    {
        #region Constants

        private const float Padding = 6f;
        private const float ItemHeight = 30f;
        private const float SeparatorHeight = 11f;
        private const float MinWidth = 160f;
        private const float ItemTextPadding = 28f;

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

            _anchor = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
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

            return _rect.Contains(new Vector2(screenPosition.x, Screen.height - screenPosition.y));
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

                bool isEnabled = GUI.enabled;
                GUI.enabled = item.IsEnabled;
                bool isClicked = UiControls.Button(itemRect, item.Label, item.IsChecked ? s.MenuItemChecked : s.MenuItem);
                GUI.enabled = isEnabled;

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

                GUIStyle style = item.IsChecked ? s.MenuItemChecked : s.MenuItem;
                float textWidth = style.CalcSize(new GUIContent(item.Label)).x + s.Px(ItemTextPadding);
                width = Mathf.Max(width, textWidth);
                height += s.Px(ItemHeight);
            }

            float x = Mathf.Clamp(_anchor.x, 0f, Mathf.Max(0f, Screen.width - width));
            float y = Mathf.Clamp(_anchor.y, 0f, Mathf.Max(0f, Screen.height - height));
            _rect = new Rect(x, y, width, height);
        }

        #endregion
    }
}
