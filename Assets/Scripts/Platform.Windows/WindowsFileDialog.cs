using System;
using System.Runtime.InteropServices;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// Windows 의 '열기' 파일 고르기 창. 사용자가 고른 파일 경로를 돌려줍니다(구글 클라이언트 JSON 고르기 등).
    /// </summary>
    /// <remarks>
    /// 창이 닫힐 때까지 메인 스레드가 멈춥니다(모달). Windows(빌드·에디터)가 아니면 늘 false 입니다.
    /// 고른 경로는 호출한 쪽이 바로 쓰고 기록하지 않습니다.
    /// </remarks>
    public static class WindowsFileDialog
    {
        #region Public API

        public static bool IsAvailable
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>파일 하나를 고르게 합니다. filter 는 Windows 형식("JSON (*.json)\0*.json\0").</summary>
        public static bool TryOpen(string title, string filter, out string path)
        {
            path = null;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                const int MaxPath = 1024;
                NativeOpenFileName ofn = new NativeOpenFileName
                {
                    StructSize = Marshal.SizeOf(typeof(NativeOpenFileName)),
                    Owner = GetActiveWindow(),
                    Filter = filter + "\0",
                    File = new string('\0', MaxPath),
                    MaxFile = MaxPath,
                    Title = title,
                    //== OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR | OFN_EXPLORER
                    Flags = 0x00001000 | 0x00000800 | 0x00000008 | 0x00080000
                };

                if (GetOpenFileName(ref ofn) == false)
                {
                    return false;
                }

                int end = ofn.File.IndexOf('\0');
                path = end >= 0 ? ofn.File.Substring(0, end) : ofn.File;
                return string.IsNullOrEmpty(path) == false;
            }
            catch (Exception)
            {
                path = null;
                return false;
            }
#else
            return false;
#endif
        }

        #endregion

        #region Native

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NativeOpenFileName
        {
            public int StructSize;
            public IntPtr Owner;
            public IntPtr Instance;
            public string Filter;
            public string CustomFilter;
            public int MaxCustomFilter;
            public int FilterIndex;
            public string File;
            public int MaxFile;
            public string FileTitle;
            public int MaxFileTitle;
            public string InitialDir;
            public string Title;
            public int Flags;
            public short FileOffset;
            public short FileExtension;
            public string DefaultExtension;
            public IntPtr CustomData;
            public IntPtr Hook;
            public string TemplateName;
            public IntPtr Reserved;
            public int ReservedInt;
            public int FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetOpenFileName(ref NativeOpenFileName ofn);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();
#endif

        #endregion
    }
}
