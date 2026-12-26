using System;
using System.Globalization;
using Cocoa.Lib.Localization;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Common;
using UnityEngine;

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 모바일의 문자열 공급자. 데스크톱 AppLocalization 과 같은 UI 표(UI.csv → String Table "UI")를 CocoaLib Localizer 로 읽어 Core Texts 에 연결합니다.
    /// </summary>
    /// <remarks>
    /// 언어는 기기 언어를 따릅니다(Localization 설정의 시작 언어 선택기). 고르는 화면은 아직 없습니다.
    /// 준비되면 Texts.NotifyChanged 로 알려 화면이 다시 그려지게 합니다. MobileApp 보다 먼저 만들어야 합니다(MobileBoot).
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class MobileLocalization : MonoBehaviour, ITextSource
    {
        #region Constants

        public const string TableName = "UI";
        private const string FallbackCode = "en";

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
                Log.Error("[Localization] 문자열 테이블을 준비하지 못해 키가 그대로 보인다. 모바일 빌드에 Addressables 내용이 들어갔는지 확인할 것.");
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
