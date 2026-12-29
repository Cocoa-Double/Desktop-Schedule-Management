using System.Collections.Generic;
using UnityEngine;

namespace DesktopSchedule.Shared.Graphics
{
    /// <summary>
    /// 언어별 OS 글꼴을 만들어 둡니다. 데스크톱(UiTheme)과 모바일(MobileTheme)이 각자의 글꼴 이름 목록으로 씁니다.
    /// </summary>
    /// <remarks>
    /// 그 언어의 우선 글꼴 다음에 공통 대체 글꼴을 겹치지 않게 붙여 Font.CreateDynamicFontFromOSFont 로 만듭니다.
    /// 같은 언어·크기는 다시 만들지 않습니다. 한 앱 안에서는 같은 목록만 쓴다는 전제입니다(데스크톱과 모바일은 서로 다른 앱).
    /// </remarks>
    public static class OsFonts
    {
        #region Fields

        private static readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();
        private static readonly List<string> _names = new List<string>();

        #endregion

        #region Public Methods

        /// <summary>languageCode 의 글꼴. primaryFonts 에 그 언어가 없으면 fallbackFonts 만으로 만듭니다.</summary>
        public static Font Get(string languageCode, int size, IReadOnlyDictionary<string, string[]> primaryFonts, string[] fallbackFonts)
        {
            string key = (languageCode ?? string.Empty) + "/" + size;
            if (_fonts.TryGetValue(key, out Font font) && font != null)
            {
                return font;
            }

            _names.Clear();
            if (languageCode != null && primaryFonts.TryGetValue(languageCode, out string[] primary))
            {
                _names.AddRange(primary);
            }

            for (int i = 0; i < fallbackFonts.Length; i++)
            {
                if (_names.Contains(fallbackFonts[i]) == false)
                {
                    _names.Add(fallbackFonts[i]);
                }
            }

            font = Font.CreateDynamicFontFromOSFont(_names.ToArray(), size);
            if (font != null)
            {
                font.hideFlags = HideFlags.DontSave;
            }

            _fonts[key] = font;
            return font;
        }

        #endregion
    }
}
