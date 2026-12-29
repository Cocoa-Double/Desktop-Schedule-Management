using DesktopSchedule.Shared.Localization;
using UnityEngine;

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 모바일의 문자열 공급자. 데스크톱 AppLocalization 과 같은 UI 표를 씁니다. 공통 동작은 LocalizationSource(Shared)에 있습니다.
    /// </summary>
    /// <remarks>
    /// 처음에는 기기 언어를 따르고(Localization 설정의 시작 언어 선택기), 설정 화면에서 고르면 Localizer 가 저장해 다음 실행에도 씁니다.
    /// MobileApp 보다 먼저 만들어야 합니다(MobileBoot).
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class MobileLocalization : LocalizationSource
    {
        #region Properties

        protected override string FailureHint
        {
            get { return "모바일 빌드에 Addressables 내용이 들어갔는지 확인할 것."; }
        }

        #endregion
    }
}
