using System;
using System.Runtime.InteropServices;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// Windows 의 마지막 입력 시각(GetLastInputInfo)으로 자리 비움 시간을 잽니다.
    /// </summary>
    /// <remarks>
    /// PC 전체의 마우스·키보드 입력 기준입니다. Windows 가 아니면 늘 0 을 돌려줍니다.
    /// GetLastInputInfo 는 부팅 뒤 밀리초(32비트)라 약 49.7일마다 한 바퀴 돌지만, 차이를 부호 없는 값으로 빼서 넘어가도 맞게 잽니다.
    /// </remarks>
    public sealed class WindowsUserActivity : IUserActivity
    {
        #region Nested Types

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        private struct LastInputInfo
        {
            public uint cbSize;
            public uint dwTime;
        }
#endif

        #endregion

        #region Properties

        public TimeSpan IdleTime
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                LastInputInfo info = new LastInputInfo();
                info.cbSize = (uint)Marshal.SizeOf(typeof(LastInputInfo));
                if (GetLastInputInfo(ref info) == false)
                {
                    return TimeSpan.Zero;
                }

                uint elapsed = unchecked((uint)Environment.TickCount - info.dwTime);
                return TimeSpan.FromMilliseconds(elapsed);
#else
                return TimeSpan.Zero;
#endif
            }
        }

        #endregion

        #region Native

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LastInputInfo info);
#endif

        #endregion
    }
}
