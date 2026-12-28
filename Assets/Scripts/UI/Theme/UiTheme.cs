using System.Collections.Generic;
using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 앱 UI 의 색과 글꼴. 캐릭터(하늘색 유카타)에 맞춰 하늘색·파란색 계열로 맞춥니다.
    /// </summary>
    /// <remarks>
    /// 색을 바꿀 때는 여기만 고칩니다. 모든 창·메뉴·말풍선이 UiStyles 를 거쳐 이 값을 씁니다. 밝게·어둡게 두 팔레트가 있고 SetDark 로 고릅니다(설정의 화면 모드).
    /// 대비 기준(WCAG): 글자는 바탕과 4.5:1 이상, 입력 칸 테두리·아이콘은 3:1 이상. 색을 바꾸면 이 기준을 다시 잽니다.
    /// 하늘색 느낌은 창 틀·제목줄·바탕이 맡고, 흰 글자를 올리는 강조 색만 진하게 둡니다(흰 글자 4.71:1). 제목줄 글자는 진한 남색입니다.
    /// 글꼴은 Windows 글꼴을 언어에 맞춰 고릅니다. 앞 글꼴에 없는 글자(예: 언어 목록의 다른 문자)는 뒤 글꼴로 채웁니다.
    /// </remarks>
    public static class UiTheme
    {
        #region Colors

        //== 색은 지금 팔레트(밝게·어둡게)를 따른다. SetDark 로 바꾸면 Version 이 올라 UiStyles 가 스타일을 새로 만든다(IMGUI 는 매 프레임 그리므로 바로 바뀜)
        public static Color Ink => _palette.Ink;
        //== 흐린 글자. 줄 바탕(Row)에서도 5:1 이상
        public static Color InkMuted => _palette.InkMuted;
        public static Color InkOnAccent => _palette.InkOnAccent;

        //== 제목줄 위의 글자·닫기 단추
        public static Color InkOnTitleBar => _palette.InkOnTitleBar;
        public static Color Error => _palette.Error;

        //== 강조(버튼, 켜진 스위치, 선택). 흰 글자를 올리므로 진하게
        public static Color Accent => _palette.Accent;
        public static Color AccentHover => _palette.AccentHover;
        public static Color AccentPressed => _palette.AccentPressed;

        //== 강조 글자(묶음 제목, 고른 탭, 링크). 어둡게에서는 Accent 글자가 바탕과 대비가 낮아 더 밝은 파랑을 쓴다
        public static Color AccentText => _palette.AccentText;

        //== 창
        public static Color Frame => _palette.Frame;
        public static Color TitleBar => _palette.TitleBar;
        public static Color Panel => _palette.Panel;
        public static Color Sidebar => _palette.Sidebar;

        //== 떠 있는 판(말풍선·펼친 목록·고른 옆 탭). 밝게는 흰색
        public static Color Surface => _palette.Surface;

        //== 줄, 칩, 보조 버튼
        public static Color Row => _palette.Row;
        public static Color RowHover => _palette.RowHover;
        public static Color RowPressed => _palette.RowPressed;
        public static Color RowBorder => _palette.RowBorder;

        //== 입력 칸. 테두리는 칸 위에서 3:1 이상
        public static Color Field => _palette.Field;
        public static Color FieldBorder => _palette.FieldBorder;

        //== 스위치·막대
        public static Color Track => _palette.Track;
        public static Color Knob => _palette.Knob;

        //== 일요일·토요일 글자(달력)
        public static Color Sunday => _palette.Sunday;
        public static Color Saturday => _palette.Saturday;

        //== 글 선택·커서
        public static readonly Color Selection = new Color(0.36f, 0.66f, 0.93f, 0.35f);

        /// <summary>어두운 팔레트인지.</summary>
        public static bool IsDark { get; private set; }

        /// <summary>팔레트가 바뀔 때마다 1씩 오릅니다. 색으로 만든 것(스타일·텍스처)을 다시 만들지 판단할 때 씁니다.</summary>
        public static int Version { get; private set; }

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

        //== 밝게: 캐릭터(하늘색 유카타)에 맞춘 하늘색 스킨. 흰 글자를 올리는 강조색 4.71:1
        private static readonly Palette LightPalette = new Palette
        {
            Ink = Hex(0x1F3A5F),
            InkMuted = Hex(0x4A6582),
            InkOnAccent = Color.white,
            InkOnTitleBar = Hex(0x1F3A5F),
            Error = Hex(0xB53A36),
            Accent = Hex(0x2B76C0),
            AccentHover = Hex(0x2468AC),
            AccentPressed = Hex(0x1E5A96),
            AccentText = Hex(0x2B76C0),
            Frame = Hex(0x7CC4EE),
            TitleBar = Hex(0x8ACFF4),
            Panel = Hex(0xF4FAFF),
            Sidebar = Hex(0xE3F2FC),
            Surface = Color.white,
            Row = Hex(0xDDEFFC),
            RowHover = Hex(0xCBE6FA),
            RowPressed = Hex(0xB8DCF7),
            RowBorder = Hex(0xB9DDF5),
            Field = Color.white,
            FieldBorder = Hex(0x6A95BB),
            Track = Hex(0xC9DCEB),
            Knob = Color.white,
            Sunday = new Color(0.85f, 0.29f, 0.27f),
            Saturday = new Color(0.17f, 0.46f, 0.80f)
        };

        //== 어둡게: 남색 바탕에 같은 파랑 계열. 글자 4.5:1 이상(강조색 위 흰 글 4.3:1). 강조 글자는 Accent 대신 AccentText(#7DB8EE, 바탕 위 8:1 안팎). 모바일 어두운 팔레트와 같은 값
        private static readonly Palette DarkPalette = new Palette
        {
            Ink = Hex(0xE3EDF7),
            InkMuted = Hex(0x9DB3C9),
            InkOnAccent = Color.white,
            InkOnTitleBar = Hex(0xE3EDF7),
            Error = Hex(0xF0827D),
            Accent = Hex(0x2F7CC8),
            AccentHover = Hex(0x3A88D4),
            AccentPressed = Hex(0x2566A8),
            AccentText = Hex(0x7DB8EE),
            Frame = Hex(0x2C4A66),
            TitleBar = Hex(0x1A3550),
            Panel = Hex(0x121B26),
            Sidebar = Hex(0x0F1720),
            Surface = Hex(0x1A2633),
            Row = Hex(0x1B2836),
            RowHover = Hex(0x223247),
            RowPressed = Hex(0x2A3D55),
            RowBorder = Hex(0x2C4058),
            Field = Hex(0x0E151E),
            FieldBorder = Hex(0x5C7FA3),
            Track = Hex(0x33475C),
            Knob = Hex(0xD9E4EF),
            Sunday = Hex(0xF0827D),
            Saturday = Hex(0x6CB2F2)
        };

        private static Palette _palette = LightPalette;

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

        /// <summary>밝은·어두운 팔레트를 고릅니다. 바뀌면 Version 이 올라 다음 OnGUI 부터 새 색으로 그립니다.</summary>
        public static void SetDark(bool isDark)
        {
            if (IsDark == isDark && Version > 0)
            {
                return;
            }

            IsDark = isDark;
            _palette = isDark ? DarkPalette : LightPalette;
            Version++;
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
    
        //== 한 벌의 색
        private sealed class Palette
        {
            public Color Ink;
            public Color InkMuted;
            public Color InkOnAccent;
            public Color InkOnTitleBar;
            public Color Error;
            public Color Accent;
            public Color AccentHover;
            public Color AccentPressed;
            public Color AccentText;
            public Color Frame;
            public Color TitleBar;
            public Color Panel;
            public Color Sidebar;
            public Color Surface;
            public Color Row;
            public Color RowHover;
            public Color RowPressed;
            public Color RowBorder;
            public Color Field;
            public Color FieldBorder;
            public Color Track;
            public Color Knob;
            public Color Sunday;
            public Color Saturday;
        }
    }
}
