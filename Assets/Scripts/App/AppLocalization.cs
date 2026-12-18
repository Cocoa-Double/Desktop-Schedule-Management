using System;
using System.Collections.Generic;
using System.Globalization;
using Cocoa.Lib.Localization;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Common;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// CocoaLib Localizer 를 시작하고, Core 의 Texts 가 그 문자열 테이블("UI")에서 글을 찾게 잇습니다. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 글의 원본은 Assets/Localization/UI.csv 이고, 에디터 도구(LocalizationCsvSync)가 String Table 로 옮깁니다. 새 글은 CSV 에 키를 더하고 Texts.Get(키)로 씁니다.
    /// Localizer 는 미리 읽기 모드(COCOALIB_LOCALIZATION_PRELOAD)로 써서 조회가 바로 끝납니다.
    /// </para>
    /// <para>
    /// 시작 언어는 Localizer 가 정합니다: 사용자가 고른 언어(저장됨) → Windows 언어 → 영어. 준비되기 전에는 Texts 가 키를 돌려주므로,
    /// 시작하자마자 글을 보여 줄 곳(말풍선 인사 등)은 Texts.IsReady 를 기다립니다. 초기화가 실패해도 준비 완료로 알리고(키가 보임) 오류를 남깁니다.
    /// </para>
    /// </remarks>
    [DefaultExecutionOrder(-300)]
    [DisallowMultipleComponent]
    public sealed class AppLocalization : MonoBehaviour, ITextSource
    {
        #region Constants

        public const string TableName = "UI";
        private const string FallbackCode = "en";

        //== 언어 목록에 보일 이름. 그 언어로 적는다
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

        #region Fields

        private bool _isReady;
        private string _cultureCode;
        private CultureInfo _culture = CultureInfo.InvariantCulture;

        #endregion

        #region Properties

        public bool IsReady
        {
            get { return _isReady; }
        }

        public string LanguageCode
        {
            get { return Localizer.CurrentCode ?? string.Empty; }
        }

        public CultureInfo Culture
        {
            get
            {
                string code = LanguageCode;
                if (code != _cultureCode)
                {
                    _cultureCode = code;
                    _culture = Texts.CreateCulture(code);
                }

                return _culture;
            }
        }

        /// <summary>고를 수 있는 언어 코드. 준비 전에는 비어 있습니다.</summary>
        public IReadOnlyList<string> AvailableCodes
        {
            get { return Localizer.AvailableCodes; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            Texts.SetSource(this);
            InitializeAsync().Forget();
        }

        private void OnEnable()
        {
            Localizer.LanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            Localizer.LanguageChanged -= OnLanguageChanged;
        }

        #endregion

        #region Public API

        public bool TryGet(string key, out string text)
        {
            if (Localizer.IsReady == false)
            {
                text = null;
                return false;
            }

            return Localizer.TryGet(TableName, key, out text);
        }

        /// <summary>언어를 바꿉니다. 고른 언어는 Localizer 가 저장해 다음 실행에도 씁니다.</summary>
        public void SetLanguage(string code)
        {
            if (string.IsNullOrEmpty(code) || code == LanguageCode)
            {
                return;
            }

            Localizer.SetLanguageAsync(code).Forget();
        }

        /// <summary>언어 코드를 그 언어로 쓴 이름. 모르면 코드.</summary>
        public static string GetNativeName(string code)
        {
            return code != null && NativeNames.TryGetValue(code, out string name) ? name : code ?? string.Empty;
        }

        #endregion

        #region Private Helpers

        private async UniTaskVoid InitializeAsync()
        {
            try
            {
                await Localizer.InitializeAsync(new LocalizationOptions
                {
                    FallbackCode = FallbackCode,
                    PreloadTables = new[] { TableName },
                    PreloadFallback = true
                });
            }
            catch (Exception exception)
            {
                Log.Error($"[Localization] 초기화 중 예외.\n{exception}");
            }

            if (this == null)
            {
                return;
            }

            if (Localizer.IsReady == false)
            {
                Log.Error("[Localization] 문자열 테이블을 준비하지 못해 키가 그대로 보인다. Tools > Desktop Schedule > 문자열 동기화 를 실행했는지 확인할 것.");
            }

            _isReady = true;
            Texts.NotifyChanged();
        }

        private void OnLanguageChanged(string code)
        {
            Texts.NotifyChanged();
        }

        #endregion
    }
}
