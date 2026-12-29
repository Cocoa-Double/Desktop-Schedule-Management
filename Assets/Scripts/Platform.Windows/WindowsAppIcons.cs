using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// 이 PC 에 설치된 앱의 아이콘을 Windows 셸에서 받아 픽셀로 돌려줍니다. 앱 식별자(AUMID, 스토어 앱 포함)나 실행 파일 경로로 찾습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 작업 표시줄·알림 센터처럼 그 PC 에 있는 앱이 가진 아이콘을 보여 주기만 하므로, 저장소에 로고 파일을 넣지 않습니다.
    /// 받은 아이콘은 호출한 쪽이 메모리에만 두고 파일로 남기지 않습니다.
    /// </para>
    /// <para>
    /// 셸 항목("shell:AppsFolder\{AUMID}" 또는 파일 경로)의 IShellItemImageFactory 로 그림을 받고, GetDIBits 로 아래에서 위 순서(Unity 텍스처와 같음)의 RGBA 로 바꿉니다.
    /// 셸은 알파를 곱해 둔 값(premultiplied)을 주므로 되돌립니다. 알파가 전혀 없는 그림은 불투명으로 봅니다.
    /// Windows(빌드·에디터)가 아니면 아무것도 찾지 못합니다. 실패는 모두 false 로 돌려주고 던지지 않습니다.
    /// </para>
    /// </remarks>
    public static class WindowsAppIcons
    {
        #region Constants

        //== SIIGBF_BIGGERSIZEOK | SIIGBF_ICONONLY: 썸네일 말고 아이콘, 정확한 크기가 없으면 큰 것
        private const int ImageFlags = 0x1 | 0x4;
        private const uint ProcessQueryLimitedInformation = 0x1000;

        #endregion

        #region Properties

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

        #endregion

        #region Public API

        /// <summary>
        /// 앱 식별자로 아이콘을 받습니다. 식별자가 실행 파일 경로면 그 파일로, 아니면 시작 메뉴의 앱(AUMID)으로 찾습니다.
        /// </summary>
        /// <param name="rgba">아래 줄부터 RGBA 8비트(너비 × 높이 × 4).</param>
        public static bool TryLoadForAppId(string appId, int size, out byte[] rgba, out int width, out int height)
        {
            rgba = null;
            width = 0;
            height = 0;
            if (string.IsNullOrWhiteSpace(appId))
            {
                return false;
            }

            if (LooksLikePath(appId))
            {
                return File.Exists(appId) && TryLoad(appId, size, out rgba, out width, out height);
            }

            return TryLoad("shell:AppsFolder\\" + appId, size, out rgba, out width, out height);
        }

        /// <summary>실행 파일(또는 셸이 아는 경로)의 아이콘을 받습니다.</summary>
        public static bool TryLoadForFile(string path, int size, out byte[] rgba, out int width, out int height)
        {
            rgba = null;
            width = 0;
            height = 0;
            return string.IsNullOrWhiteSpace(path) == false && File.Exists(path) && TryLoad(path, size, out rgba, out width, out height);
        }

        /// <summary>
        /// 이름이 processNames 중 하나인 프로세스가 지금 켜져 있으면 그 실행 파일 경로를 돌려줍니다(경로를 못 읽으면 빈 글로 true).
        /// 켜져 있는지만 그 순간 보고 기록하지 않습니다.
        /// </summary>
        public static bool TryFindRunning(IReadOnlyList<string> processNames, out string path)
        {
            path = null;
            if (IsAvailable == false || processNames == null)
            {
                return false;
            }

            for (int i = 0; i < processNames.Count; i++)
            {
                Process[] processes;
                try
                {
                    processes = Process.GetProcessesByName(processNames[i]);
                }
                catch (Exception)
                {
                    continue;
                }

                try
                {
                    if (processes.Length == 0)
                    {
                        continue;
                    }

                    path = string.Empty;
                    for (int j = 0; j < processes.Length; j++)
                    {
                        string found = GetImagePath(processes[j]);
                        if (string.IsNullOrEmpty(found) == false)
                        {
                            path = found;
                            break;
                        }
                    }

                    return true;
                }
                finally
                {
                    for (int j = 0; j < processes.Length; j++)
                    {
                        processes[j].Dispose();
                    }
                }
            }

            return false;
        }

        #endregion

        #region Private Helpers

        private static bool LooksLikePath(string appId)
        {
            return appId.Length > 3 && appId[1] == ':' && (appId[2] == '\\' || appId[2] == '/');
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static bool _isComReady;

        private static bool TryLoad(string parsingName, int size, out byte[] rgba, out int width, out int height)
        {
            rgba = null;
            width = 0;
            height = 0;
            IntPtr bitmap = IntPtr.Zero;
            IShellItemImageFactory factory = null;
            try
            {
                EnsureCom();
                Guid iid = typeof(IShellItemImageFactory).GUID;
                if (SHCreateItemFromParsingName(parsingName, IntPtr.Zero, ref iid, out factory) != 0 || factory == null)
                {
                    return false;
                }

                if (factory.GetImage(new NativeSize { Width = size, Height = size }, ImageFlags, out bitmap) != 0 || bitmap == IntPtr.Zero)
                {
                    return false;
                }

                return ReadBitmap(bitmap, out rgba, out width, out height);
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (bitmap != IntPtr.Zero)
                {
                    DeleteObject(bitmap);
                }

                if (factory != null)
                {
                    Marshal.ReleaseComObject(factory);
                }
            }
        }

        //== 셸 함수는 COM 이 초기화된 스레드에서 불러야 한다. 이미 다른 방식으로 초기화돼 있으면 그대로 쓴다
        private static void EnsureCom()
        {
            if (_isComReady)
            {
                return;
            }

            _isComReady = true;
            CoInitializeEx(IntPtr.Zero, 0x2);
        }

        private static bool ReadBitmap(IntPtr bitmap, out byte[] rgba, out int width, out int height)
        {
            rgba = null;
            width = 0;
            height = 0;
            NativeBitmap info = new NativeBitmap();
            if (GetObject(bitmap, Marshal.SizeOf(typeof(NativeBitmap)), ref info) == 0 || info.Width <= 0 || info.Height <= 0)
            {
                return false;
            }

            width = info.Width;
            height = Math.Abs(info.Height);
            NativeBitmapInfoHeader header = new NativeBitmapInfoHeader
            {
                Size = Marshal.SizeOf(typeof(NativeBitmapInfoHeader)),
                Width = width,
                //== 양수면 아래 줄부터(Unity 텍스처와 같은 순서)
                Height = height,
                Planes = 1,
                BitCount = 32,
                Compression = 0
            };

            byte[] bgra = new byte[width * height * 4];
            IntPtr dc = GetDC(IntPtr.Zero);
            try
            {
                if (GetDIBits(dc, bitmap, 0, (uint)height, bgra, ref header, 0) == 0)
                {
                    return false;
                }
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, dc);
            }

            bool hasAlpha = false;
            for (int i = 3; i < bgra.Length; i += 4)
            {
                if (bgra[i] != 0)
                {
                    hasAlpha = true;
                    break;
                }
            }

            rgba = new byte[bgra.Length];
            for (int i = 0; i < bgra.Length; i += 4)
            {
                byte b = bgra[i];
                byte g = bgra[i + 1];
                byte r = bgra[i + 2];
                byte a = hasAlpha ? bgra[i + 3] : (byte)255;
                if (hasAlpha && a > 0 && a < 255)
                {
                    r = (byte)Math.Min(255, r * 255 / a);
                    g = (byte)Math.Min(255, g * 255 / a);
                    b = (byte)Math.Min(255, b * 255 / a);
                }

                rgba[i] = r;
                rgba[i + 1] = g;
                rgba[i + 2] = b;
                rgba[i + 3] = a;
            }

            return true;
        }

        private static string GetImagePath(Process process)
        {
            IntPtr handle = IntPtr.Zero;
            try
            {
                handle = OpenProcess(ProcessQueryLimitedInformation, false, (uint)process.Id);
                if (handle == IntPtr.Zero)
                {
                    return null;
                }

                StringBuilder builder = new StringBuilder(1024);
                int length = builder.Capacity;
                return QueryFullProcessImageName(handle, 0, builder, ref length) ? builder.ToString(0, length) : null;
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                if (handle != IntPtr.Zero)
                {
                    CloseHandle(handle);
                }
            }
        }

        [ComImport]
        [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig]
            int GetImage(NativeSize size, int flags, out IntPtr bitmap);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeSize
        {
            public int Width;
            public int Height;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeBitmap
        {
            public int Type;
            public int Width;
            public int Height;
            public int WidthBytes;
            public ushort Planes;
            public ushort BitsPixel;
            public IntPtr Bits;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeBitmapInfoHeader
        {
            public int Size;
            public int Width;
            public int Height;
            public short Planes;
            public short BitCount;
            public int Compression;
            public int SizeImage;
            public int XPelsPerMeter;
            public int YPelsPerMeter;
            public int ClrUsed;
            public int ClrImportant;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr bindContext, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);

        [DllImport("ole32.dll")]
        private static extern int CoInitializeEx(IntPtr reserved, uint flags);

        [DllImport("gdi32.dll")]
        private static extern int GetObject(IntPtr handle, int size, ref NativeBitmap bitmap);

        [DllImport("gdi32.dll")]
        private static extern int GetDIBits(IntPtr dc, IntPtr bitmap, uint start, uint lines, [Out] byte[] bits, ref NativeBitmapInfoHeader info, uint usage);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
#else
        private static bool TryLoad(string parsingName, int size, out byte[] rgba, out int width, out int height)
        {
            rgba = null;
            width = 0;
            height = 0;
            return false;
        }

        private static string GetImagePath(Process process)
        {
            return null;
        }
#endif

        #endregion
    }
}
