using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 일정·메모·집중 창의 IMGUI 스타일. 한글이 깨지지 않도록 Windows 글꼴(맑은 고딕)을 씁니다.
    /// </summary>
    /// <remarks>
    /// GUI.skin 은 OnGUI 안에서만 읽을 수 있으므로 처음 그릴 때 Create 로 만듭니다.
    /// 맑은 고딕이 없으면 Unity 기본 글꼴을 그대로 씁니다.
    /// </remarks>
    public sealed class DashboardStyles
    {
        #region Static

        private static readonly string[] FontNames = { "Malgun Gothic", "맑은 고딕", "Segoe UI" };

        public static readonly Color AccentColor = new Color(0.45f, 0.72f, 0.95f, 1f);
        public static readonly Color ErrorColor = new Color(1f, 0.5f, 0.45f, 1f);
        public static readonly Color MutedColor = new Color(1f, 1f, 1f, 0.55f);

        #endregion

        #region Properties

        public Font Font { get; private set; }

        public GUIStyle Window { get; private set; }
        public GUIStyle Title { get; private set; }
        public GUIStyle Label { get; private set; }
        public GUIStyle MutedLabel { get; private set; }
        public GUIStyle ErrorLabel { get; private set; }
        public GUIStyle BigLabel { get; private set; }
        public GUIStyle Button { get; private set; }
        public GUIStyle SmallButton { get; private set; }
        public GUIStyle Tab { get; private set; }
        public GUIStyle Toggle { get; private set; }
        public GUIStyle TextField { get; private set; }
        public GUIStyle TextArea { get; private set; }
        public GUIStyle Row { get; private set; }
        public GUIStyle SelectedRow { get; private set; }
        public GUIStyle Chip { get; private set; }
        public GUIStyle SelectedChip { get; private set; }

        #endregion

        #region Public API

        public static DashboardStyles Create(int fontSize)
        {
            DashboardStyles styles = new DashboardStyles();
            styles.Font = Font.CreateDynamicFontFromOSFont(FontNames, fontSize);
            GUISkin skin = GUI.skin;

            styles.Window = WithFont(new GUIStyle(skin.window), styles.Font, fontSize);
            styles.Window.normal.background = MakeTexture(new Color(0.13f, 0.14f, 0.17f, 0.97f));
            styles.Window.onNormal.background = styles.Window.normal.background;
            styles.Window.normal.textColor = Color.white;
            styles.Window.onNormal.textColor = Color.white;
            styles.Window.padding = new RectOffset(10, 10, 30, 10);
            styles.Window.border = new RectOffset(2, 2, 2, 2);
            styles.Window.fontStyle = FontStyle.Bold;

            styles.Label = WithFont(new GUIStyle(skin.label), styles.Font, fontSize);
            styles.Label.wordWrap = true;
            styles.Label.normal.textColor = Color.white;

            styles.Title = new GUIStyle(styles.Label) { fontSize = fontSize + 3, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            styles.MutedLabel = new GUIStyle(styles.Label);
            styles.MutedLabel.normal.textColor = MutedColor;
            styles.ErrorLabel = new GUIStyle(styles.Label);
            styles.ErrorLabel.normal.textColor = ErrorColor;
            styles.BigLabel = new GUIStyle(styles.Label) { fontSize = fontSize * 3, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

            styles.Button = WithFont(new GUIStyle(skin.button), styles.Font, fontSize);
            styles.Button.padding = new RectOffset(10, 10, 5, 5);
            styles.SmallButton = new GUIStyle(styles.Button) { fontSize = fontSize - 2, padding = new RectOffset(6, 6, 2, 2) };

            styles.Tab = new GUIStyle(styles.Button);
            styles.Tab.onNormal.textColor = AccentColor;
            styles.Tab.fontStyle = FontStyle.Bold;

            styles.Toggle = WithFont(new GUIStyle(skin.toggle), styles.Font, fontSize);
            styles.Toggle.normal.textColor = Color.white;
            styles.Toggle.onNormal.textColor = Color.white;

            styles.TextField = WithFont(new GUIStyle(skin.textField), styles.Font, fontSize);
            styles.TextField.padding = new RectOffset(6, 6, 4, 4);
            styles.TextArea = WithFont(new GUIStyle(skin.textArea), styles.Font, fontSize);
            styles.TextArea.wordWrap = true;
            styles.TextArea.padding = new RectOffset(6, 6, 4, 4);

            styles.Row = WithFont(new GUIStyle(skin.button), styles.Font, fontSize);
            styles.Row.alignment = TextAnchor.MiddleLeft;
            styles.Row.wordWrap = false;
            styles.Row.clipping = TextClipping.Clip;
            styles.Row.padding = new RectOffset(8, 8, 5, 5);
            styles.SelectedRow = new GUIStyle(styles.Row) { fontStyle = FontStyle.Bold };
            styles.SelectedRow.normal.textColor = AccentColor;
            styles.SelectedRow.hover.textColor = AccentColor;

            styles.Chip = new GUIStyle(styles.SmallButton);
            styles.SelectedChip = new GUIStyle(styles.Chip) { fontStyle = FontStyle.Bold };
            styles.SelectedChip.normal.textColor = AccentColor;
            styles.SelectedChip.hover.textColor = AccentColor;
            return styles;
        }

        /// <summary>진행 막대. value 는 0~1.</summary>
        public static void DrawProgress(Rect rect, float value)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, 0.12f), 0f, 4f);
            Rect fill = new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(value), rect.height);
            if (fill.width > 0.5f)
            {
                GUI.DrawTexture(fill, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, AccentColor, 0f, 4f);
            }
        }

        #endregion

        #region Private Helpers

        private static GUIStyle WithFont(GUIStyle style, Font font, int fontSize)
        {
            if (font != null)
            {
                style.font = font;
            }

            style.fontSize = fontSize;
            return style;
        }

        private static Texture2D MakeTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        #endregion
    }
}
