using System;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 화면 아래의 탭 줄. 고른 탭은 파란 바탕입니다.
    /// </summary>
    public sealed class TabBar
    {
        #region Fields

        private readonly Button[] _buttons;
        private int _selected = -1;

        #endregion

        #region Events

        /// <summary>탭을 눌렀습니다(순서 번호).</summary>
        public event Action<int> Selected;

        #endregion

        #region Initialization

        /// <param name="parent">안전 영역. 탭 줄은 그 아래에 붙습니다.</param>
        /// <param name="count">탭 수.</param>
        public TabBar(RectTransform parent, int count)
        {
            Image bar = MobileUi.CreateImage("TabBar", parent, MobileTheme.Frame);
            RectTransform rect = bar.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(0f, MobileTheme.TabBarHeight);
            rect.anchoredPosition = Vector2.zero;
            HorizontalLayoutGroup row = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            int padding = Mathf.RoundToInt(MobileTheme.Gap * 0.5f);
            row.padding = new RectOffset(padding, padding, padding, padding);
            row.spacing = padding;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;

            _buttons = new Button[count];
            for (int i = 0; i < count; i++)
            {
                int index = i;
                _buttons[i] = MobileUi.CreateButton("Tab" + i, bar.transform, string.Empty, MobileTheme.BodySize, MobileTheme.Panel, MobileTheme.RowPressed, MobileTheme.Ink, () => Selected?.Invoke(index));
            }
        }

        #endregion

        #region Public API

        public void SetLabel(int index, string text)
        {
            MobileUi.SetLabel(_buttons[index], text);
        }

        public void Select(int index)
        {
            _selected = index;
            for (int i = 0; i < _buttons.Length; i++)
            {
                bool isSelected = i == index;
                ColorBlock colors = _buttons[i].colors;
                Color background = isSelected ? MobileTheme.Accent : MobileTheme.Panel;
                colors.normalColor = background;
                colors.highlightedColor = background;
                colors.selectedColor = background;
                colors.pressedColor = isSelected ? MobileTheme.AccentPressed : MobileTheme.RowPressed;
                _buttons[i].colors = colors;
                Text label = _buttons[i].GetComponentInChildren<Text>();
                label.color = isSelected ? MobileTheme.InkOnAccent : MobileTheme.Ink;
                label.fontStyle = isSelected ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        public int SelectedIndex
        {
            get { return _selected; }
        }

        #endregion
    }
}
