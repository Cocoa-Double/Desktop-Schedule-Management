using System;
using System.Runtime.InteropServices;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// Windows 의 앱 모드(설정 > 개인 설정 > 색 > 기본 앱 모드)가 어두운지 읽습니다. 화면 모드를 "시스템 설정"으로 두었을 때 씁니다.
    /// </summary>
    /// <remarks>
    /// HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize 의 AppsUseLightTheme(DWORD, 0 이면 어두움)를 읽습니다.
    /// 값이 없거나(오래된 Windows) 읽지 못하면 밝게로 봅니다. 실행한 Windows 빌드에서만 읽고, 에디터·다른 플랫폼에서는 false 입니다.
    /// 읽기만 하고 아무것도 저장하지 않습니다.
    /// </remarks>
    public static class WindowsSystemTheme
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        #region Native

        private static readonly IntPtr HKEY_CURRENT_USER = new IntPtr(unchecked((int)0x80000001));
        private const int KEY_READ = 0x20019;
        private const int ERROR_SUCCESS = 0;
        private const int REG_DWORD = 4;
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string AppsUseLightTheme = "AppsUseLightTheme";

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegOpenKeyEx(IntPtr hKey, string subKey, int options, int samDesired, out IntPtr result);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegQueryValueEx(IntPtr hKey, string valueName, IntPtr reserved, out int type, byte[] data, ref int dataLength);

        [DllImport("advapi32.dll")]
        private static extern int RegCloseKey(IntPtr hKey);

        #endregion
#endif

        #region Public API

        /// <summary>Windows 앱 모드가 어두우면 true.</summary>
        public static bool IsAppsDark()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (RegOpenKeyEx(HKEY_CURRENT_USER, PersonalizeKey, 0, KEY_READ, out IntPtr key) != ERROR_SUCCESS)
            {
                return false;
            }

            try
            {
                byte[] data = new byte[4];
                int length = data.Length;
                if (RegQueryValueEx(key, AppsUseLightTheme, IntPtr.Zero, out int type, data, ref length) != ERROR_SUCCESS || type != REG_DWORD || length < 4)
                {
                    return false;
                }

                return BitConverter.ToInt32(data, 0) == 0;
            }
            finally
            {
                RegCloseKey(key);
            }
#else
            return false;
#endif
        }

        #endregion
    }
}
