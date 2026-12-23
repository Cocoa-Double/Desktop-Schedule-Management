using System.Runtime.InteropServices;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// Windows 마우스 상태를 앱 창과 상관없이 읽습니다. 왼쪽 버튼이 눌렸는지와 시스템 커서 크기.
    /// </summary>
    /// <remarks>
    /// 창이 클릭 통과 중이면 유니티가 마우스 입력을 받지 못하므로 운영체제에서 직접 읽습니다(GetAsyncKeyState 는 다른 창을 누를 때도 알 수 있음).
    /// 커서 크기는 GetSystemMetrics(SM_CYCURSOR) 로, 화면 배율과 '마우스 포인터 크기' 설정이 반영된 실제 픽셀입니다. Windows 가 아니면 32 를 돌려줍니다.
    /// </remarks>
    public static class WindowsPointer
    {
        #region Constants

        public const int DefaultCursorSize = 32;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const int VkLeftButton = 0x01;
        private const int SmCyCursor = 14;
#endif

        #endregion

        #region Properties

        /// <summary>왼쪽(물리) 버튼이 지금 눌려 있는지.</summary>
        public static bool IsLeftButtonDown
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                return (GetAsyncKeyState(VkLeftButton) & 0x8000) != 0;
#else
                return false;
#endif
            }
        }

        /// <summary>시스템 커서 한 칸의 픽셀 크기(보통 100% 배율에서 32).</summary>
        public static int CursorSize
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                int size = GetSystemMetrics(SmCyCursor);
                return size > 0 ? size : DefaultCursorSize;
#else
                return DefaultCursorSize;
#endif
            }
        }

        #endregion

        #region Native

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);
#endif

        #endregion
    }
}
