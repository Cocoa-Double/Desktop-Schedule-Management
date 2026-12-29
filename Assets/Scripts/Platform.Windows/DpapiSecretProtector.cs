using System;
using System.Runtime.InteropServices;
using System.Text;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// Windows DPAPI(CryptProtectData, 현재 사용자 범위)로 작은 비밀 글을 지킵니다. 그 Windows 사용자로 로그인해야만 풀립니다.
    /// </summary>
    /// <remarks>
    /// 데이터 폴더를 다른 PC·다른 계정으로 복사하거나 백업에서 꺼내도 열리지 않습니다. 같은 사용자로 도는 프로그램은 풀 수 있습니다(운영체제가 주는 한계).
    /// Scheme·Entropy 를 바꾸면 저장된 값을 못 엽니다. Windows 가 아니면 IsAvailable 이 false 입니다.
    /// </remarks>
    public sealed class DpapiSecretProtector : ISecretProtector
    {
        #region Constants

        private const string EntropyText = "NekoSchedule.ProtectedStringStore.v1";

        #endregion

        #region Properties

        public string Scheme
        {
            get { return "dpapi1"; }
        }

        /// <summary>이 환경에서 쓸 수 있는지(Windows).</summary>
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

        public string Protect(string plain)
        {
            byte[] result = Transform(Encoding.UTF8.GetBytes(plain ?? string.Empty), true);
            return result != null ? Convert.ToBase64String(result) : null;
        }

        public string Unprotect(string payload)
        {
            try
            {
                byte[] result = Transform(Convert.FromBase64String(payload), false);
                return result != null ? Encoding.UTF8.GetString(result) : null;
            }
            catch (FormatException)
            {
                return null;
            }
        }

        #endregion

        #region Private Helpers

        private static byte[] Transform(byte[] input, bool isProtecting)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            byte[] entropy = Encoding.UTF8.GetBytes(EntropyText);
            DataBlob inBlob = ToBlob(input);
            DataBlob entropyBlob = ToBlob(entropy);
            DataBlob outBlob = default(DataBlob);
            try
            {
                bool isOk = isProtecting
                    ? CryptProtectData(ref inBlob, null, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, ref outBlob)
                    : CryptUnprotectData(ref inBlob, IntPtr.Zero, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, ref outBlob);
                if (isOk == false || outBlob.Data == IntPtr.Zero)
                {
                    return null;
                }

                byte[] output = new byte[outBlob.Size];
                Marshal.Copy(outBlob.Data, output, 0, output.Length);
                return output;
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                FreeBlob(inBlob);
                FreeBlob(entropyBlob);
                if (outBlob.Data != IntPtr.Zero)
                {
                    LocalFree(outBlob.Data);
                }
            }
#else
            return null;
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const int CryptProtectUiForbidden = 0x1;

        [StructLayout(LayoutKind.Sequential)]
        private struct DataBlob
        {
            public int Size;
            public IntPtr Data;
        }

        private static DataBlob ToBlob(byte[] bytes)
        {
            DataBlob blob = new DataBlob { Size = bytes.Length, Data = Marshal.AllocHGlobal(Math.Max(1, bytes.Length)) };
            Marshal.Copy(bytes, 0, blob.Data, bytes.Length);
            return blob;
        }

        private static void FreeBlob(DataBlob blob)
        {
            if (blob.Data != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(blob.Data);
            }
        }

        [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CryptProtectData(ref DataBlob dataIn, string description, ref DataBlob entropy, IntPtr reserved, IntPtr prompt, int flags, ref DataBlob dataOut);

        [DllImport("crypt32.dll", SetLastError = true)]
        private static extern bool CryptUnprotectData(ref DataBlob dataIn, IntPtr description, ref DataBlob entropy, IntPtr reserved, IntPtr prompt, int flags, ref DataBlob dataOut);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);
#endif

        #endregion
    }
}
