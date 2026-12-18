using DesktopSchedule.UI.Settings;

namespace DesktopSchedule.UI.Onboarding
{
    /// <summary>
    /// 첫 실행 안내의 한 쪽. 제목·설명 글과, 그 자리에서 바로 바꿀 수 있는 설정 줄(선택)을 담는다.
    /// </summary>
    /// <remarks>
    /// 설정 줄은 설정 창과 같은 SettingsPage 를 쓴다(값을 읽고 쓰는 곳이 하나가 되게). 묶음 제목 줄은 안내에서는 그리지 않는다.
    /// </remarks>
    public sealed class OnboardingStep
    {
        public OnboardingStep(string titleKey, string bodyKey, SettingsPage page = null)
        {
            TitleKey = titleKey;
            BodyKey = bodyKey;
            Page = page;
        }

        public string TitleKey { get; }

        public string BodyKey { get; }

        //== 이 쪽에서 바로 바꿀 설정. 없으면 null
        public SettingsPage Page { get; }
    }
}
