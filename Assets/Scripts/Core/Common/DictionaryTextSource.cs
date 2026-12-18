using System;
using System.Collections.Generic;
using System.Globalization;

namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 사전으로 답하는 글 공급자. 테스트와, Unity Localization 을 쓸 수 없을 때의 대신으로 씁니다.
    /// </summary>
    public sealed class DictionaryTextSource : ITextSource
    {
        #region Fields

        private readonly Dictionary<string, string> _texts;

        #endregion

        #region Initialization

        public DictionaryTextSource(string languageCode, IDictionary<string, string> texts)
        {
            LanguageCode = languageCode ?? string.Empty;
            Culture = Texts.CreateCulture(languageCode);
            _texts = texts != null ? new Dictionary<string, string>(texts, StringComparer.Ordinal) : new Dictionary<string, string>(StringComparer.Ordinal);
        }

        #endregion

        #region Properties

        public bool IsReady
        {
            get { return true; }
        }

        public string LanguageCode { get; }

        public CultureInfo Culture { get; }

        #endregion

        #region Public API

        /// <summary>CSV 의 한 언어 열로 만듭니다. 빈 칸은 fallbackCode 열(없으면 비움)로 채웁니다.</summary>
        public static DictionaryTextSource FromCsv(CsvTable table, string languageCode, string fallbackCode = null)
        {
            int column = table.FindColumn(languageCode);
            int fallback = string.IsNullOrEmpty(fallbackCode) ? -1 : table.FindColumn(fallbackCode);
            Dictionary<string, string> texts = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < table.Rows.Count; i++)
            {
                CsvTable.Row row = table.Rows[i];
                string text = column > 0 ? row.Get(column) : string.Empty;
                if (string.IsNullOrEmpty(text) && fallback > 0)
                {
                    text = row.Get(fallback);
                }

                if (string.IsNullOrEmpty(text) == false)
                {
                    texts[row.Key] = text;
                }
            }

            return new DictionaryTextSource(languageCode, texts);
        }

        public bool TryGet(string key, out string text)
        {
            return _texts.TryGetValue(key, out text);
        }

        #endregion
    }
}
