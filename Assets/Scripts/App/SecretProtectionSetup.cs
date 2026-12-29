using DesktopSchedule.Core.Common;
using DesktopSchedule.Platform.Windows;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 데스크톱(Windows)에서 작은 비밀 글(구글 토큰·AI 키·동기화 비밀번호)을 DPAPI 로 지키도록 앱이 시작하자마자 보호기를 넣습니다.
    /// </summary>
    /// <remarks>저장소(ProtectedStringStore)를 처음 쓰기 전에 넣어야 하므로 가장 이른 시점(SubsystemRegistration)에 실행합니다.</remarks>
    internal static class SecretProtectionSetup
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install()
        {
            if (DpapiSecretProtector.IsAvailable)
            {
                SecretProtection.Current = new DpapiSecretProtector();
            }
        }
    }
}
