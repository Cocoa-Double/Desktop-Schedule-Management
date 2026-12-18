using System;
using System.Globalization;

namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 화면에 보일 글을 키로 찾는 곳. 모든 어셈블리가 이것으로 현지화된 글을 얻습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 글의 원본은 Assets/Localization/UI.csv 이고, 실행 중에는 앱이 SetSource 로 넣은 공급자(Unity Localization)가 답합니다.
    /// Core 는 Unity 를 모르므로 공급자를 인터페이스로만 받습니다. 테스트는 CSV 의 한국어 열로 만든 DictionaryTextSource 를 넣습니다.
    /// </para>
    /// <para>
    /// 키가 없거나 공급자가 없으면 키를 그대로 돌려줍니다. 화면에 키가 보이면 CSV 에 빠진 것입니다.
    /// 언어가 바뀌면 Changed 가 오고 Version 이 올라갑니다. 글을 캐시하는 곳은 Version 을 보고 다시 만듭니다.
    /// </para>
    /// </remarks>
    public static class Texts
    {
        #region Static Fields

        private static ITextSource _source;
        private static int _version;

        #endregion

        #region Events

        /// <summary>공급자가 바뀌었거나 언어가 바뀌었습니다.</summary>
        public static event Action Changed;

        #endregion

        #region Properties

        /// <summary>글을 찾을 준비가 됐는지. 앱 시작 직후에는 잠깐 false 입니다.</summary>
        public static bool IsReady
        {
            get { return _source != null && _source.IsReady; }
        }

        /// <summary>현재 언어 코드. 예: ko, en, zh-Hans. 준비 전에는 빈 문자열.</summary>
        public static string LanguageCode
        {
            get { return _source != null ? _source.LanguageCode ?? string.Empty : string.Empty; }
        }

        /// <summary>숫자·날짜 서식에 쓸 문화권.</summary>
        public static CultureInfo Culture
        {
            get { return _source != null && _source.Culture != null ? _source.Culture : CultureInfo.InvariantCulture; }
        }

        /// <summary>언어가 바뀔 때마다 1씩 올라갑니다.</summary>
        public static int Version
        {
            get { return _version; }
        }

        #endregion

        #region Public API

        public static void SetSource(ITextSource source)
        {
            _source = source;
            NotifyChanged();
        }

        /// <summary>공급자가 언어를 바꿨거나 준비를 마쳤을 때 부릅니다.</summary>
        public static void NotifyChanged()
        {
            _version++;
            Changed?.Invoke();
        }

        /// <summary>키의 글. 없으면 키.</summary>
        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            return _source != null && _source.TryGet(key, out string text) && text != null ? text : key;
        }

        /// <summary>키의 글에 {0}, {1} … 을 채웁니다. 서식이 틀리면 채우지 않은 글.</summary>
        public static string Format(string key, params object[] args)
        {
            string format = Get(key);
            try
            {
                return string.Format(Culture, format, args);
            }
            catch (FormatException)
            {
                return format;
            }
        }

        /// <summary>날짜를 키에 적힌 서식(예: "M월 d일 (ddd)")과 현재 문화권으로 씁니다.</summary>
        public static string FormatDate(DateTime date, string formatKey)
        {
            try
            {
                return date.ToString(Get(formatKey), Culture);
            }
            catch (FormatException)
            {
                return date.ToString("d", Culture);
            }
        }

        /// <summary>언어 코드에 맞는 문화권. 날짜 서식이 되도록 지역까지 정합니다(zh-Hans → zh-CN). 모르면 InvariantCulture.</summary>
        public static CultureInfo CreateCulture(string languageCode)
        {
            string name = ToCultureName(languageCode);
            if (string.IsNullOrEmpty(name))
            {
                return CultureInfo.InvariantCulture;
            }

            try
            {
                return CultureInfo.GetCultureInfo(name);
            }
            catch (CultureNotFoundException)
            {
                return CultureInfo.InvariantCulture;
            }
        }

        #endregion

        #region Private Helpers

        private static string ToCultureName(string code)
        {
            switch (code)
            {
                case null:
                case "":
                    return null;
                case "ko":
                    return "ko-KR";
                case "en":
                    return "en-US";
                case "ja":
                    return "ja-JP";
                case "zh-Hans":
                    return "zh-CN";
                case "zh-Hant":
                    return "zh-TW";
                case "es":
                    return "es-ES";
                case "fr":
                    return "fr-FR";
                case "de":
                    return "de-DE";
                case "it":
                    return "it-IT";
                case "ru":
                    return "ru-RU";
                case "vi":
                    return "vi-VN";
                case "th":
                    return "th-TH";
                case "id":
                    return "id-ID";
                default:
                    return code;
            }
        }

        #endregion
    }

    /// <summary>
    /// Texts 가 글을 묻는 공급자.
    /// </summary>
    public interface ITextSource
    {
        bool IsReady { get; }

        string LanguageCode { get; }

        CultureInfo Culture { get; }

        /// <summary>키의 글. 없으면 false.</summary>
        bool TryGet(string key, out string text);
    }
}
