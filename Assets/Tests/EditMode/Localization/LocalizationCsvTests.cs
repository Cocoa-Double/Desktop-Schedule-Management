using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DesktopSchedule.Core.Common;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Localization
{
    /// <summary>
    /// 문자열 원본 CSV 가 앱에서 깨지지 않는지 확인합니다. 번역을 고친 뒤 돌려 보세요.
    /// </summary>
    public class LocalizationCsvTests
    {
        #region Static

        //== {0}, {1:00} 같은 자리 표시
        private static readonly Regex Placeholder = new Regex(@"(?<!\{)\{(\d+)(?:[,:][^}]*)?\}(?!\})", RegexOptions.Compiled);

        private static readonly string[] RequiredCodes = { "ko", "en", "ja", "zh-Hans", "zh-Hant" };

        #endregion

        #region Fields

        private CsvTable _table;

        #endregion

        #region Setup

        [OneTimeSetUp]
        public void LoadTable()
        {
            _table = KoreanTextsSetUp.LoadCsv();
        }

        #endregion

        #region Tests

        [Test]
        public void Header_StartsWithKey_AndHasRequiredLanguages()
        {
            Assert.AreEqual("key", _table.Header[0]);
            for (int i = 0; i < RequiredCodes.Length; i++)
            {
                Assert.Greater(_table.FindColumn(RequiredCodes[i]), 0, $"{RequiredCodes[i]} 열이 없다");
            }
        }

        [Test]
        public void Keys_AreUnique()
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _table.Rows.Count; i++)
            {
                CsvTable.Row row = _table.Rows[i];
                Assert.IsTrue(keys.Add(row.Key), $"{row.LineNumber}번째 줄: 키 '{row.Key}' 가 겹친다");
            }
        }

        [Test]
        public void RequiredLanguages_HaveEveryKey()
        {
            for (int c = 0; c < RequiredCodes.Length; c++)
            {
                int column = _table.FindColumn(RequiredCodes[c]);
                for (int i = 0; i < _table.Rows.Count; i++)
                {
                    CsvTable.Row row = _table.Rows[i];
                    Assert.IsFalse(string.IsNullOrEmpty(row.Get(column)), $"{row.LineNumber}번째 줄 '{row.Key}' 의 {RequiredCodes[c]} 가 비었다");
                }
            }
        }

        [Test]
        public void Placeholders_MatchKorean()
        {
            int korean = _table.FindColumn("ko");
            for (int i = 0; i < _table.Rows.Count; i++)
            {
                CsvTable.Row row = _table.Rows[i];
                if (row.Key.StartsWith("format.", StringComparison.Ordinal))
                {
                    continue;
                }

                string expected = CollectPlaceholders(row.Get(korean));
                for (int column = 1; column < _table.Header.Length; column++)
                {
                    string text = row.Get(column);
                    if (string.IsNullOrEmpty(text))
                    {
                        continue;
                    }

                    Assert.AreEqual(expected, CollectPlaceholders(text), $"{row.LineNumber}번째 줄 '{row.Key}' 의 {_table.Header[column]} 자리 표시가 한국어와 다르다: {text}");
                }
            }
        }

        [Test]
        public void DateFormats_WorkInEveryLanguage()
        {
            DateTime sample = new DateTime(2026, 12, 19, 15, 0, 0);
            for (int i = 0; i < _table.Rows.Count; i++)
            {
                CsvTable.Row row = _table.Rows[i];
                if (row.Key.StartsWith("format.", StringComparison.Ordinal) == false)
                {
                    continue;
                }

                for (int column = 1; column < _table.Header.Length; column++)
                {
                    string format = row.Get(column);
                    if (string.IsNullOrEmpty(format))
                    {
                        continue;
                    }

                    string code = _table.Header[column];
                    Assert.DoesNotThrow(() => sample.ToString(format, Texts.CreateCulture(code)), $"'{row.Key}' 의 {code} 서식이 틀렸다: {format}");
                }
            }
        }

        [Test]
        public void Texts_FallsBackToKey()
        {
            Assert.AreEqual("no.such.key", Texts.Get("no.such.key"));
            Assert.AreEqual("오늘 집중 3회", Texts.Format("focus.completed_today", 3));
        }

        [Test]
        public void FormatDate_UsesLanguageCulture()
        {
            Assert.AreEqual("12월 19일 (토)", Texts.FormatDate(new DateTime(2026, 12, 19), "format.day_title"));
        }

        #endregion

        #region Private Helpers

        private static string CollectPlaceholders(string text)
        {
            SortedSet<int> indexes = new SortedSet<int>();
            foreach (Match match in Placeholder.Matches(text ?? string.Empty))
            {
                indexes.Add(int.Parse(match.Groups[1].Value));
            }

            return string.Join(",", indexes);
        }

        #endregion
    }
}
