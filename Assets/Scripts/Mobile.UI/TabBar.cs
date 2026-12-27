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
            Image bar = MobileUi.CreateImage("TabBar", parent, MobileTheme.Sidebar);
            RectTransform rect = bar.rectTransform;
            MobileUi.AddEdgeLine(rect, true);
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(0f, MobileTheme.TabBarHeight);
            rect.anchoredPosition = Vector2.zero;
            HorizontalLayoutGroup row = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            int padding = Mathf.RoundToInt(MobileTheme.Gap * 0.75f);
            row.padding = new RectOffset(padding, padding, padding + Mathf.RoundToInt(MobileTheme.EdgeLine), padding);
            row.spacing = padding;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;

            _buttons = new Button[count];
            for (int i = 0; i < count; i++)
            {
                int index = i;
                _buttons[i] = MobileUi.CreateButton("Tab" + i, bar.transform, string.Empty, MobileTheme.BodySize, Color.clear, MobileTheme.RowPressed, MobileTheme.InkMuted, () => Selected?.Invoke(index));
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
                //== 데스크톱 탭처럼 고른 탭만 강조색 판, 나머지는 판 없이 흐린 글
                MobileUi.SetButtonColors(_buttons[i], isSelected ? MobileTheme.Accent : Color.clear, isSelected ? MobileTheme.AccentPressed : MobileTheme.RowPressed);
                Text label = _buttons[i].GetComponentInChildren<Text>();
                label.color = isSelected ? MobileTheme.InkOnAccent : MobileTheme.InkMuted;
                MobileUi.SetBold(label, isSelected);
            }
        }

        public int SelectedIndex
        {
            get { return _selected; }
        }

        #endregion
    }
}
