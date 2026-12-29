using DesktopSchedule.Shared.Localization;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 데스크톱의 문자열 공급자. 공통 동작은 LocalizationSource(Shared)에 있습니다. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// 시작 언어는 사용자가 고른 언어(저장됨) → Windows 언어 → 영어. 다른 컴포넌트보다 먼저 Texts 를 잇도록 실행 순서를 앞에 둡니다.
    /// </remarks>
    [DefaultExecutionOrder(-300)]
    [DisallowMultipleComponent]
    public sealed class AppLocalization : LocalizationSource
    {
        #region Properties

        protected override string FailureHint
        {
            get { return "Tools > Neko Schedule > 문자열 동기화 를 실행했는지 확인할 것."; }
        }

        #endregion
    }
}
