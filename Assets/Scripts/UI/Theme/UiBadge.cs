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
        private static readonly Dictionary<(UiStyles, int, int, int), GUIStyle> _roundStyles = new Dictionary<(UiStyles, int, int, int), GUIStyle>();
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

        /// <summary>
        /// rect 에 알약·동그라미 배지를 그립니다(정사각 rect 면 동그라미). 바탕화면 위에서도 보이게 Surface 색 테두리를 두릅니다. rgb 는 0xRRGGBB.
        /// </summary>
        /// <param name="fontSize">글자 크기(픽셀, 배율 적용 뒤).</param>
        public static void DrawRound(Rect rect, string text, int rgb, UiStyles styles, int fontSize)
        {
            if (Event.current.type != EventType.Repaint || styles == null)
            {
                return;
            }

            int radius = Mathf.Max(2, Mathf.FloorToInt(Mathf.Min(rect.width, rect.height) * 0.5f));
            GetRoundStyle(rgb, styles, radius, fontSize).Draw(rect, UiControls.TempContent(text), false, false, false, false);
        }

        /// <summary>DrawRound 와 같은 글자 모양(너비 재기용).</summary>
        public static GUIStyle RoundTextStyle(UiStyles styles, int fontSize)
        {
            return GetRoundStyle(0, styles, styles.PxInt(8f), fontSize);
        }

        /// <summary>테마 색을 배지 색(0xRRGGBB)으로 바꿉니다.</summary>
        public static int ToRgb(Color color)
        {
            Color32 c = color;
            return (c.r << 16) | (c.g << 8) | c.b;
        }

        #endregion

        #region Private Helpers

        private static GUIStyle GetRoundStyle(int rgb, UiStyles styles, int radius, int fontSize)
        {
            if (_styleGeneration != UiStyles.Generation)
            {
                _styleGeneration = UiStyles.Generation;
                _styles.Clear();
                _roundStyles.Clear();
            }

            if (_roundStyles.TryGetValue((styles, rgb, radius, fontSize), out GUIStyle style))
            {
                return style;
            }

            Color color = new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
            int borderWidth = Mathf.Min(radius, styles.PxInt(2f));
            style = new GUIStyle(styles.StrongLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip,
                padding = new RectOffset(),
                margin = new RectOffset(),
                fontSize = Mathf.Max(8, fontSize),
                border = UiTextures.Border(radius, borderWidth)
            };
            style.normal.background = UiTextures.Rounded(color, UiTheme.Surface, radius, borderWidth);
            style.normal.textColor = Color.white;
            _roundStyles[(styles, rgb, radius, fontSize)] = style;
            return style;
        }

        private static GUIStyle GetStyle(int rgb, UiStyles styles)
        {
            //== 스타일이 새로 만들어졌으면 옛 UiStyles 를 키로 한 것은 버린다
            if (_styleGeneration != UiStyles.Generation)
            {
                _styleGeneration = UiStyles.Generation;
                _styles.Clear();
                _roundStyles.Clear();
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
