using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 언어 코드를 그 언어로 쓴 이름(언어 고르기 목록). 데스크톱과 휴대폰이 함께 씁니다.
    /// </summary>
    public static class LanguageNames
    {
        #region Static Fields

        private static readonly Dictionary<string, string> NativeNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "ko", "한국어" },
            { "en", "English" },
            { "ja", "日本語" },
            { "zh-Hans", "简体中文" },
            { "zh-Hant", "繁體中文" },
            { "es", "Español" },
            { "fr", "Français" },
            { "de", "Deutsch" },
            { "it", "Italiano" },
            { "pt-BR", "Português (Brasil)" },
            { "ru", "Русский" },
            { "vi", "Tiếng Việt" },
            { "th", "ไทย" },
            { "id", "Bahasa Indonesia" }
        };

        #endregion

        #region Public API

        /// <summary>언어 코드를 그 언어로 쓴 이름. 모르면 코드.</summary>
        public static string GetNativeName(string code)
        {
            return code != null && NativeNames.TryGetValue(code, out string name) ? name : code ?? string.Empty;
        }

        #endregion
    }
}
