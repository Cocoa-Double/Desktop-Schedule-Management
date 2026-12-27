using System;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 화면 아래의 탭 줄. 탭마다 선 그림과 작은 이름을 위아래로 놓고, 고른 탭만 강조색으로 칠합니다(판 없음).
    /// </summary>
    public sealed class TabBar
    {
        #region Fields

        private readonly Button[] _buttons;
        private readonly Image[] _icons;
        private readonly Text[] _labels;
        private int _selected = -1;

        #endregion

        #region Constants

        private const int TabLabelSize = 30;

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
            _icons = new Image[count];
            _labels = new Text[count];
            for (int i = 0; i < count; i++)
            {
                int index = i;
                Button button = MobileUi.CreateButton("Tab" + i, bar.transform, string.Empty, TabLabelSize, Color.clear, MobileTheme.RowPressed, MobileTheme.InkMuted, () => Selected?.Invoke(index));
                Text label = button.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.LowerCenter;
                label.rectTransform.offsetMin = new Vector2(0f, 6f);

                Image icon = MobileUi.CreateIcon(button.transform, MobileIcon.Day, MobileTheme.InkMuted, MobileTheme.IconSize);
                RectTransform iconRect = icon.rectTransform;
                iconRect.anchorMin = new Vector2(0.5f, 1f);
                iconRect.anchorMax = new Vector2(0.5f, 1f);
                iconRect.pivot = new Vector2(0.5f, 1f);
                iconRect.anchoredPosition = new Vector2(0f, -8f);
                _buttons[i] = button;
                _icons[i] = icon;
                _labels[i] = label;
            }
        }

        #endregion

        #region Public API

        public void SetLabel(int index, string text)
        {
            MobileUi.SetLabel(_buttons[index], text);
        }

        public void SetIcon(int index, MobileIcon icon)
        {
            _icons[index].sprite = MobileSkin.Icon(icon);
        }

        public void Select(int index)
        {
            _selected = index;
            for (int i = 0; i < _buttons.Length; i++)
            {
                bool isSelected = i == index;
                Color color = isSelected ? MobileTheme.Accent : MobileTheme.InkMuted;
                _icons[i].color = color;
                _labels[i].color = color;
                MobileUi.SetBold(_labels[i], isSelected);
            }
        }

        public int SelectedIndex
        {
            get { return _selected; }
        }

        #endregion
    }
}
