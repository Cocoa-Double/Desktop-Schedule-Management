using System.Collections.Generic;
using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 색 둥근 사각형에 글자 하나를 얹은 작은 배지. 메신저 아이콘 대신 씁니다(상표 로고는 쓰지 않음).
    /// </summary>
    public static class UiBadge
    {
        #region Static Fields

        //== UI 크기(UiStyles)와 색마다 한 번만 만든다
        private static readonly Dictionary<(UiStyles, int), GUIStyle> _styles = new Dictionary<(UiStyles, int), GUIStyle>();
        private static int _styleGeneration = -1;

        #endregion

        #region Public API

        /// <summary>rect 에 배지를 그립니다. rgb 는 0xRRGGBB.</summary>
        public static void Draw(Rect rect, string text, int rgb, UiStyles styles)
        {
            if (Event.current.type != EventType.Repaint || styles == null)
            {
                return;
            }

            GetStyle(rgb, styles).Draw(rect, UiControls.TempContent(text), false, false, false, false);
        }

        /// <summary>GUILayout 흐름에 정사각 배지를 하나 놓습니다.</summary>
        public static void Layout(float size, string text, int rgb, UiStyles styles)
        {
            Rect rect = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
            Draw(rect, text, rgb, styles);
        }

        #endregion

        #region Private Helpers

        private static GUIStyle GetStyle(int rgb, UiStyles styles)
        {
            //== 스타일이 새로 만들어졌으면 옛 UiStyles 를 키로 한 것은 버린다
            if (_styleGeneration != UiStyles.Generation)
            {
                _styleGeneration = UiStyles.Generation;
                _styles.Clear();
            }

            if (_styles.TryGetValue((styles, rgb), out GUIStyle style))
            {
                return style;
            }

            Color color = new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
            int radius = styles.PxInt(5f);
            style = new GUIStyle(styles.StrongLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(),
                margin = new RectOffset(),
                fontSize = Mathf.Max(8, styles.StrongLabel.fontSize - styles.PxInt(1f)),
                border = UiTextures.Border(radius, 0)
            };
            style.normal.background = UiTextures.Rounded(color, color, radius, 0);
            style.normal.textColor = Color.white;
            _styles[(styles, rgb)] = style;
            return style;
        }

        #endregion
    }
}
