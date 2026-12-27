using System.Collections.Generic;
using UnityEngine;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 화면의 색·크기·글꼴. 색은 데스크톱 UiTheme 과 같은 값이고, 크기는 기준 해상도 1080×1920 의 픽셀입니다(CanvasScaler 가 늘이고 줄임).
    /// </summary>
    /// <remarks>
    /// 글꼴은 OS 글꼴(Font.CreateDynamicFontFromOSFont)을 씁니다. 한글·한자 글꼴 파일을 앱에 넣지 않아도 되고, 없는 글자는 목록의 다음 글꼴에서 찾습니다.
    /// </remarks>
    public static class MobileTheme
    {
        #region Colors

        public static readonly Color Ink = Hex(0x1F3A5F);
        public static readonly Color InkMuted = Hex(0x4A6582);
        public static readonly Color InkOnAccent = Color.white;
        public static readonly Color Error = Hex(0xB53A36);
        public static readonly Color Accent = Hex(0x2B76C0);
        public static readonly Color AccentPressed = Hex(0x1E5A96);
        public static readonly Color Frame = Hex(0x7CC4EE);
        public static readonly Color TitleBar = Hex(0x8ACFF4);
        public static readonly Color Panel = Hex(0xF4FAFF);
        public static readonly Color Row = Hex(0xDDEFFC);
        public static readonly Color RowPressed = Hex(0xB8DCF7);
        public static readonly Color RowBorder = Hex(0xB9DDF5);
        public static readonly Color Field = Color.white;

        #endregion

        #region Sizes

        public const float ReferenceWidth = 1080f;
        public const float ReferenceHeight = 1920f;

        public const float HeaderHeight = 168f;
        public const float TabBarHeight = 150f;
        public const float InputBarHeight = 150f;
        public const float SearchBarHeight = 160f;
        public const float HeaderButtonWidth = 150f;
        public const float SectionHeight = 96f;
        public const float RowHeight = 128f;
        public const float CheckSize = 60f;
        public const float Padding = 40f;
        public const float Gap = 16f;

        public const int TitleSize = 50;
        public const int BodySize = 42;
        public const int SmallSize = 36;

        #endregion

        #region Static Fields

        //== 언어별 첫 글꼴(안드로이드·iOS·에디터용 Windows 이름을 함께 둔다)
        private static readonly Dictionary<string, string[]> PrimaryFonts = new Dictionary<string, string[]>
        {
            { "ko", new[] { "NotoSansCJKkr-Regular", "Noto Sans CJK KR", "AppleSDGothicNeo-Regular", "Apple SD Gothic Neo", "Malgun Gothic" } },
            { "ja", new[] { "NotoSansCJKjp-Regular", "Noto Sans CJK JP", "HiraginoSans-W3", "Hiragino Sans", "Yu Gothic UI" } },
            { "zh-Hans", new[] { "NotoSansCJKsc-Regular", "Noto Sans CJK SC", "PingFangSC-Regular", "PingFang SC", "Microsoft YaHei UI" } },
            { "zh-Hant", new[] { "NotoSansCJKtc-Regular", "Noto Sans CJK TC", "PingFangTC-Regular", "PingFang TC", "Microsoft JhengHei UI" } },
            { "th", new[] { "NotoSansThai-Regular", "Noto Sans Thai", "Thonburi", "Leelawadee UI" } }
        };

        private static readonly string[] FallbackFonts =
        {
            "Roboto-Regular", "Roboto", "NotoSansCJK-Regular", "Noto Sans CJK KR", "DroidSansFallback",
            "Helvetica Neue", "AppleSDGothicNeo-Regular", "Segoe UI", "Malgun Gothic", "Arial"
        };

        private static readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();

        #endregion

        #region Public API

        /// <summary>언어에 맞는 OS 글꼴. 같은 언어는 다시 만들지 않습니다.</summary>
        public static Font GetFont(string languageCode)
        {
            string key = languageCode ?? string.Empty;
            if (_fonts.TryGetValue(key, out Font font) && font != null)
            {
                return font;
            }

            List<string> names = new List<string>();
            if (languageCode != null && PrimaryFonts.TryGetValue(languageCode, out string[] primary))
            {
                names.AddRange(primary);
            }

            for (int i = 0; i < FallbackFonts.Length; i++)
            {
                if (names.Contains(FallbackFonts[i]) == false)
                {
                    names.Add(FallbackFonts[i]);
                }
            }

            font = Font.CreateDynamicFontFromOSFont(names.ToArray(), BodySize);
            if (font != null)
            {
                font.hideFlags = HideFlags.DontSave;
            }

            _fonts[key] = font;
            return font;
        }

        #endregion

        #region Private Helpers

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        #endregion
    }
}
