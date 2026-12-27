using System;
using System.Runtime.InteropServices;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// HKEY_CURRENT_USER 아래 한 키의 값들을 다른 키로 그대로 베낍니다. 제품 이름을 바꾼 뒤 예전 PlayerPrefs(창 위치·볼륨 등)를 옮길 때 씁니다.
    /// </summary>
    /// <remarks>
    /// 값 이름과 종류·바이트를 그대로 베끼므로 PlayerPrefs 의 이름 끝 해시도 맞습니다. 대상 키에 값이 하나라도 있으면 아무것도 하지 않습니다(이미 옮겼거나 새로 쓴 값 보호).
    /// 하위 키는 베끼지 않고, 읽지 못한 값은 건너뜁니다(이 어셈블리는 로그 라이브러리를 참조하지 않음). 실행한 Windows 빌드에서만 동작하고, 에디터·다른 플랫폼에서는 false 입니다.
    /// </remarks>
    public static class RegistryValueCopier
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        #region Native

        private static readonly IntPtr HKEY_CURRENT_USER = new IntPtr(unchecked((int)0x80000001));
        private const int KEY_READ = 0x20019;
        private const int KEY_ALL_ACCESS = 0xF003F;
        private const int ERROR_SUCCESS = 0;
        private const int ERROR_NO_MORE_ITEMS = 259;
        private const int ERROR_MORE_DATA = 234;

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegOpenKeyEx(IntPtr hKey, string subKey, int options, int samDesired, out IntPtr result);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegCreateKeyEx(IntPtr hKey, string subKey, int reserved, string className, int options, int samDesired, IntPtr security, out IntPtr result, out int disposition);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegEnumValue(IntPtr hKey, int index, char[] name, ref int nameLength, IntPtr reserved, out int type, byte[] data, ref int dataLength);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegSetValueEx(IntPtr hKey, string name, int reserved, int type, byte[] data, int dataLength);

        [DllImport("advapi32.dll")]
        private static extern int RegCloseKey(IntPtr hKey);

        #endregion
#endif

        #region Public API

        /// <summary>fromSubKey 의 값을 toSubKey 로 베낍니다. 베낀 값 수(대상에 이미 값이 있거나 원본이 없으면 0). 실패하면 -1.</summary>
        public static int CopyValues(string fromSubKey, string toSubKey)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (RegOpenKeyEx(HKEY_CURRENT_USER, fromSubKey, 0, KEY_READ, out IntPtr from) != ERROR_SUCCESS)
            {
                return 0;
            }

            try
            {
                if (RegCreateKeyEx(HKEY_CURRENT_USER, toSubKey, 0, null, 0, KEY_ALL_ACCESS, IntPtr.Zero, out IntPtr to, out int _) != ERROR_SUCCESS)
                {
                    return -1;
                }

                try
                {
                    if (HasAnyValue(to))
                    {
                        return 0;
                    }

                    int copied = 0;
                    char[] name = new char[16384];
                    byte[] data = new byte[4096];
                    for (int index = 0; ; index++)
                    {
                        int nameLength = name.Length;
                        int dataLength = data.Length;
                        int result = RegEnumValue(from, index, name, ref nameLength, IntPtr.Zero, out int type, data, ref dataLength);
                        if (result == ERROR_MORE_DATA)
                        {
                            data = new byte[dataLength];
                            nameLength = name.Length;
                            result = RegEnumValue(from, index, name, ref nameLength, IntPtr.Zero, out type, data, ref dataLength);
                        }

                        if (result == ERROR_NO_MORE_ITEMS)
                        {
                            break;
                        }

                        if (result != ERROR_SUCCESS)
                        {
                            continue;
                        }

                        if (RegSetValueEx(to, new string(name, 0, nameLength), 0, type, data, dataLength) == ERROR_SUCCESS)
                        {
                            copied++;
                        }
                    }

                    return copied;
                }
                finally
                {
                    RegCloseKey(to);
                }
            }
            catch (Exception)
            {
                return -1;
            }
            finally
            {
                RegCloseKey(from);
            }
#else
            return -1;
#endif
        }

        #endregion

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        #region Private Helpers

        private static bool HasAnyValue(IntPtr key)
        {
            char[] name = new char[16384];
            int nameLength = name.Length;
            int dataLength = 0;
            int result = RegEnumValue(key, 0, name, ref nameLength, IntPtr.Zero, out int _, null, ref dataLength);
            return result == ERROR_SUCCESS || result == ERROR_MORE_DATA;
        }

        #endregion
#endif
    }
}
