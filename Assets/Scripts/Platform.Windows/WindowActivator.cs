using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// 이 앱의 Unity 창을 맨 앞으로 가져와 키보드 입력을 받게 합니다. 전역 단축키로 입력창을 열 때 씁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Windows 는 사용자가 직접 고르지 않은 창이 앞으로 나오는 것을 막습니다(포커스 훔치기 방지). 마지막 입력을 받은 프로세스만 SetForegroundWindow 가 통합니다.
    /// 그래서 Alt 키를 한 번 눌렀다 뗀 입력을 이 프로세스에서 보내 '마지막 입력'을 만든 뒤 창을 앞으로 가져옵니다. 널리 쓰이는 방법이며, 그래도 막히면 작업 표시줄에서 깜빡입니다.
    /// </para>
    /// <para>
    /// 창은 이 프로세스의 보이는 최상위 Unity 창(UnityWndClass)을 찾아 씁니다. 에디터에서는 아무것도 하지 않습니다(에디터 창 전체가 앞으로 오지 않게).
    /// </para>
    /// </remarks>
    public static class WindowActivator
    {
        #region Constants

        private const string UnityWindowClass = "UnityWndClass";
        private const byte VkAlt = 0x12;
        private const uint KeyEventKeyUp = 0x0002;
        private const int SwRestore = 9;

        #endregion

        #region Public API

        /// <summary>이 앱 창을 앞으로 가져옵니다. 성공하면 true. 에디터와 Windows 가 아닌 곳에서는 false.</summary>
        public static bool BringToFront()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            IntPtr window = FindOwnWindow();
            if (window == IntPtr.Zero)
            {
                return false;
            }

            if (IsIconic(window))
            {
                ShowWindow(window, SwRestore);
            }

            keybd_event(VkAlt, 0, 0, UIntPtr.Zero);
            keybd_event(VkAlt, 0, KeyEventKeyUp, UIntPtr.Zero);
            return SetForegroundWindow(window);
#else
            return false;
#endif
        }

        #endregion

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        #region Private Helpers

        private delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

        private static IntPtr _found;
        private static uint _processId;

        private static IntPtr FindOwnWindow()
        {
            _found = IntPtr.Zero;
            _processId = (uint)Process.GetCurrentProcess().Id;
            EnumWindows(OnEnumWindow, IntPtr.Zero);
            return _found;
        }

        //== IL2CPP 에서도 콜백이 되도록 정적 함수로 둔다
        [AOT.MonoPInvokeCallback(typeof(EnumWindowsProc))]
        private static bool OnEnumWindow(IntPtr window, IntPtr parameter)
        {
            GetWindowThreadProcessId(window, out uint processId);
            if (processId != _processId || IsWindowVisible(window) == false)
            {
                return true;
            }

            StringBuilder className = new StringBuilder(64);
            GetClassName(window, className, className.Capacity);
            if (className.ToString() != UnityWindowClass)
            {
                return true;
            }

            _found = window;
            return false;
        }

        #endregion

        #region Native

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder className, int maxCount);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr window, int command);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte virtualKey, byte scanCode, uint flags, UIntPtr extraInfo);

        #endregion
#endif
    }
}
