using DesktopSchedule.Core.Platform;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// 실행 환경에 맞는 IDesktopOverlay 구현을 만든다. Windows 플레이어면 Win32 구현, 그 외(에디터 포함)는 Null 구현.
    /// </summary>
    public static class DesktopOverlayFactory
    {
        public static IDesktopOverlay Create()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            return new WindowsDesktopOverlay();
#else
            return new NullDesktopOverlay();
#endif
        }
    }
}
