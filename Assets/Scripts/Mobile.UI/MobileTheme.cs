using System.Collections.Generic;
using UnityEngine;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 화면의 색·크기·글꼴. 색은 데스크톱 UiTheme 을 바탕으로 하되 작은 화면에서 글이 잘 읽히게 Accent·InkMuted·Error·FieldBorder 는 더 진하게 했고, 크기는 기준 해상도 1080×1920 의 픽셀입니다(CanvasScaler 가 늘이고 줄임).
    /// </summary>
    /// <remarks>
    /// <para>모서리 반지름·선 굵기는 데스크톱 UiStyles(작은 반지름 8, 창 12, 선 1)를 모바일 글자 크기 비율(약 3배)로 늘린 값입니다.</para>
    /// <para>
    /// 글꼴: 한국어와 라틴·키릴·베트남 문자를 쓰는 언어는 앱에 넣은 Pretendard(Resources/Fonts, SIL OFL)를 씁니다. 기기마다 같은 모양이고 굵은 글은 Pretendard SemiBold 로 그립니다.
    /// 일본어·중국어·태국어는 Pretendard 에 글자가 없으므로 OS 글꼴(Font.CreateDynamicFontFromOSFont)을 씁니다. 이때 굵은 글은 FontStyle.Bold 입니다.
    /// </para>
    /// </remarks>
    public static class MobileTheme
    {
        #region Colors

        public static readonly Color Ink = Hex(0x1F3A5F);
        public static readonly Color InkMuted = Hex(0x4A6582);
        public static readonly Color InkOnAccent = Color.white;
        public static readonly Color Error = Hex(0xB53A36);
        public static readonly Color ErrorPressed = Hex(0x8F2B28);
        public static readonly Color Accent = Hex(0x2468AD);
        public static readonly Color AccentPressed = Hex(0x1B4F86);
        public static readonly Color Frame = Hex(0x7CC4EE);
        public static readonly Color TitleBar = Hex(0x8ACFF4);
        public static readonly Color Panel = Hex(0xF4FAFF);
        public static readonly Color Row = Hex(0xDDEFFC);
        public static readonly Color RowPressed = Hex(0xB8DCF7);
        public static readonly Color RowBorder = Hex(0xB9DDF5);
        public static readonly Color Field = Color.white;
        public static readonly Color FieldBorder = Hex(0x6A95BB);
        public static readonly Color Sidebar = Hex(0xE3F2FC);

        /// <summary>꺼진 스위치 판. 바탕(Panel)과 구별되게 Row 보다 진합니다.</summary>
        public static readonly Color Track = Hex(0xC9DCEB);
        public static readonly Color TrackPressed = Hex(0xA9C3D8);
        /// <summary>바탕이 투명한 단추(머리줄·탭·달력 칸)를 눌렀을 때 위에 덮는 판.</summary>
        public static readonly Color PressOverlay = new Color(0.12f, 0.23f, 0.37f, 0.14f);
        public static readonly Color Toast = new Color(0.12f, 0.16f, 0.22f, 0.94f);

        #endregion

        #region Sizes

        public const float ReferenceWidth = 1080f;
        public const float ReferenceHeight = 1920f;

        public const float HeaderHeight = 168f;
        public const float TabBarHeight = 160f;
        public const float InputBarHeight = 150f;
        public const float SearchBarHeight = 160f;
        public const float HeaderButtonWidth = 150f;
        public const float IconSize = 66f;
        public const float SwitchWidth = 230f;
        public const float SwitchHeight = 84f;
        public const float LabelWidth = 190f;
        public const float SectionHeight = 96f;
        public const float RowHeight = 128f;
        public const float CheckSize = 60f;
        public const float Padding = 40f;
        public const float Gap = 16f;

        /// <summary>목록 줄 안쪽 왼쪽 여백. 일정 색 띠와 할 일 네모가 같은 세로선에서 시작합니다.</summary>
        public const float RowInset = 24f;

        //== 모서리·선(데스크톱 값 × 3)
        public const float SmallRadius = 24f;
        public const float Radius = 36f;
        public const float Line = 3f;
        public const float EdgeLine = 4f;

        public const int TitleSize = 50;
        public const int BodySize = 42;
        public const int SmallSize = 36;

        /// <summary>구역 제목(일정·할 일·한 일, 설정의 묶음 이름). 본문보다 작고 흐리게, 굵게 써서 줄 제목과 구별합니다.</summary>
        public const int SectionSize = 34;
        public const int TabLabelSize = 32;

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

        //== Pretendard 에 글자가 없어 OS 글꼴을 쓰는 언어
        private static readonly HashSet<string> OsFontLanguages = new HashSet<string> { "ja", "zh-Hans", "zh-Hant", "th" };

        private const string RegularFontPath = "Fonts/Pretendard-Regular";
        private const string BoldFontPath = "Fonts/Pretendard-SemiBold";
        private const string NekoFacePath = "Mobile/NekoFace";

        private static readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();
        private static Font _bundledRegular;
        private static Sprite _nekoFace;
        private static bool _isNekoLoaded;
        private static Font _bundledBold;
        private static bool _isBundledLoaded;

        #endregion

        #region Public API

        /// <summary>앱에 넣은 굵은 글꼴(Pretendard SemiBold). 굵은 글인지 가릴 때도 씁니다. 못 읽었으면 null.</summary>
        public static Font BundledBoldFont
        {
            get
            {
                LoadBundled();
                return _bundledBold;
            }
        }

        /// <summary>언어에 맞는 글꼴. 같은 언어는 다시 만들지 않습니다.</summary>
        /// <summary>Neko 얼굴(앱 아이콘과 같은 픽셀 그림). Resources/Mobile/NekoFace. 없으면 null.</summary>
        public static Sprite NekoFace
        {
            get
            {
                if (_isNekoLoaded == false)
                {
                    _isNekoLoaded = true;
                    _nekoFace = Resources.Load<Sprite>(NekoFacePath);
                }

                return _nekoFace;
            }
        }

        public static Font GetFont(string languageCode)
        {
            if (UsesBundledFont(languageCode))
            {
                LoadBundled();
                if (_bundledRegular != null)
                {
                    return _bundledRegular;
                }
            }

            return GetOsFont(languageCode);
        }

        /// <summary>굵은 글에 쓸 글꼴. OS 글꼴을 쓰는 언어면 null(그때는 FontStyle.Bold 로 굵게).</summary>
        public static Font GetBoldFont(string languageCode)
        {
            if (UsesBundledFont(languageCode) == false)
            {
                return null;
            }

            LoadBundled();
            return _bundledRegular != null ? _bundledBold : null;
        }

        #endregion

        #region Private Helpers

        private static bool UsesBundledFont(string languageCode)
        {
            return languageCode == null || OsFontLanguages.Contains(languageCode) == false;
        }

        private static void LoadBundled()
        {
            if (_isBundledLoaded)
            {
                return;
            }

            _isBundledLoaded = true;
            _bundledRegular = Resources.Load<Font>(RegularFontPath);
            _bundledBold = Resources.Load<Font>(BoldFontPath);
            if (_bundledRegular == null)
            {
                Debug.LogWarning($"[Mobile] Resources/{RegularFontPath} 글꼴이 없어 OS 글꼴을 쓴다.");
            }
        }

        private static Font GetOsFont(string languageCode)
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

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        #endregion
    }
}
