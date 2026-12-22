using DesktopSchedule.Platform.Windows;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 발표·화면 공유처럼 조용해야 할 때인지 알려 줍니다. 그동안 말풍선은 제목·내용을 숨기고, 소리와 메신저 알림 말풍선·재촉은 쉬며, 끝나면 모아서 알립니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Windows 의 알림 상태(WindowsQuietState: 프레젠테이션 모드, 전체 화면 앱, 방해 금지)를 CheckSeconds 마다 한 번만 묻고 그 사이에는 기억한 값을 씁니다.
    /// 판단은 메모리에서만 하고 아무것도 저장하지 않습니다.
    /// </para>
    /// <para>
    /// 설정에서 끌 수 있게 IsEnabled 를 둡니다(SettingsController 가 넣음). 에디터에서는 Windows 상태가 에디터 창 기준이라 참고만 됩니다.
    /// </para>
    /// </remarks>
    public static class QuietMode
    {
        #region Constants

        private const float CheckSeconds = 2f;

        #endregion

        #region Static Fields

        private static float _nextCheckTime = -1f;
        private static bool _isQuiet;

        #endregion

        #region Properties

        /// <summary>끄면 늘 조용하지 않은 것으로 봅니다.</summary>
        public static bool IsEnabled { get; set; } = true;

        /// <summary>지금 조용히 해야 하는지.</summary>
        public static bool IsQuiet
        {
            get
            {
                if (IsEnabled == false)
                {
                    return false;
                }

                float now = Time.unscaledTime;
                if (now >= _nextCheckTime)
                {
                    _nextCheckTime = now + CheckSeconds;
                    _isQuiet = WindowsQuietState.IsQuiet();
                }

                return _isQuiet;
            }
        }

        #endregion
    }
}
