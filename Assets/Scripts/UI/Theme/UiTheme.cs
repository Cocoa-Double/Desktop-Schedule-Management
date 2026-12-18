using System.Collections.Generic;
using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 앱 UI 의 색과 글꼴. 캐릭터(하늘색 유카타)에 맞춰 하늘색·파란색 계열로 맞춥니다.
    /// </summary>
    /// <remarks>
    /// 색을 바꿀 때는 여기만 고칩니다. 모든 창·메뉴·말풍선이 UiStyles 를 거쳐 이 값을 씁니다.
    /// 글꼴은 Windows 글꼴을 언어에 맞춰 고릅니다. 앞 글꼴에 없는 글자(예: 언어 목록의 다른 문자)는 뒤 글꼴로 채웁니다.
    /// </remarks>
    public static class UiTheme
    {
        #region Colors

        //== 글자
        public static readonly Color Ink = Hex(0x1F3A5F);
        public static readonly Color InkMuted = Hex(0x5D7A97);
        public static readonly Color InkOnAccent = Color.white;
        public static readonly Color Error = Hex(0xD9534F);

        //== 강조(버튼, 켜진 스위치, 선택)
        public static readonly Color Accent = Hex(0x3A8EDB);
        public static readonly Color AccentHover = Hex(0x4F9FE6);
        public static readonly Color AccentPressed = Hex(0x2B76C0);

        //== 창
        public static readonly Color Frame = Hex(0x7CC4EE);
        public static readonly Color TitleBar = Hex(0x8ACFF4);
        public static readonly Color Panel = Hex(0xF4FAFF);
        public static readonly Color Sidebar = Hex(0xE3F2FC);

        //== 줄, 칩, 보조 버튼
        public static readonly Color Row = Hex(0xDDEFFC);
        public static readonly Color RowHover = Hex(0xCBE6FA);
        public static readonly Color RowPressed = Hex(0xB8DCF7);
        public static readonly Color RowBorder = Hex(0xB9DDF5);

        //== 입력 칸
        public static readonly Color Field = Color.white;
        public static readonly Color FieldBorder = Hex(0xA6D3F1);

        //== 스위치·막대
        public static readonly Color Track = Hex(0xC9DCEB);
        public static readonly Color Knob = Color.white;

        //== 글 선택·커서
        public static readonly Color Selection = new Color(0.36f, 0.66f, 0.93f, 0.35f);

        #endregion

        #region Static Fields

        //== 언어별 첫 글꼴. 없으면 Segoe UI
        private static readonly Dictionary<string, string[]> PrimaryFonts = new Dictionary<string, string[]>
        {
            { "ko", new[] { "Malgun Gothic", "맑은 고딕" } },
            { "ja", new[] { "Yu Gothic UI", "Meiryo UI", "MS UI Gothic" } },
            { "zh-Hans", new[] { "Microsoft YaHei UI", "Microsoft YaHei" } },
            { "zh-Hant", new[] { "Microsoft JhengHei UI", "Microsoft JhengHei" } },
            { "th", new[] { "Leelawadee UI", "Tahoma" } }
        };

        //== 모든 언어 공통 대체 글꼴. 언어 목록처럼 여러 문자가 섞인 글을 위해 둔다
        private static readonly string[] FallbackFonts =
        {
            "Segoe UI", "Malgun Gothic", "Yu Gothic UI", "Microsoft YaHei UI", "Microsoft JhengHei UI", "Leelawadee UI", "Arial"
        };

        private static readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();

        #endregion

        #region Public API

        /// <summary>언어와 크기에 맞는 Windows 글꼴. 같은 조합은 다시 만들지 않습니다.</summary>
        public static Font GetFont(string languageCode, int size)
        {
            string key = (languageCode ?? string.Empty) + "/" + size;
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

            font = Font.CreateDynamicFontFromOSFont(names.ToArray(), size);
            if (font != null)
            {
                font.hideFlags = HideFlags.DontSave;
            }

            _fonts[key] = font;
            return font;
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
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
