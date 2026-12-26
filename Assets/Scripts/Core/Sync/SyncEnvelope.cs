using System;
using System.Globalization;

namespace DesktopSchedule.Core.Sync
{
    /// <summary>
    /// 동기화 비밀번호로 암호화한 동기화 파일의 겉모양. 암호화 자체는 Data 가 합니다(AuthenticatedCipher).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 형식: 첫 줄 "DSSYNC1", 둘째 줄 소금(Base64), 셋째 줄 PBKDF2 반복 횟수, 넷째 줄 암호문(Base64).
    /// 소금과 반복 횟수를 파일에 담으므로, 같은 동기화 비밀번호를 넣은 기기는 어느 기기가 쓴 파일이든 키를 다시 만들어 열 수 있습니다.
    /// 소금은 비밀이 아닙니다. 기기마다 따로 정한 비밀 모드 비밀번호와는 상관없습니다.
    /// </para>
    /// <para>평문 동기화 파일은 JSON('{' 로 시작)이라 이 형식과 겹치지 않습니다.</para>
    /// </remarks>
    public static class SyncEnvelope
    {
        #region Constants

        public const string Marker = "DSSYNC1";

        //== 지나치게 큰 반복 횟수로 멈추지 않게 받는 쪽 한도
        public const int MaxIterations = 5_000_000;

        #endregion

        #region Public API

        /// <summary>암호화한 동기화 파일 글인지.</summary>
        public static bool IsSealed(string text)
        {
            return text != null && text.StartsWith(Marker, StringComparison.Ordinal);
        }

        public static string Build(byte[] salt, int iterations, byte[] sealedData)
        {
            if (salt == null || salt.Length == 0 || iterations <= 0 || sealedData == null)
            {
                throw new ArgumentException("소금·반복 횟수·암호문이 올바르지 않다.");
            }

            return Marker + "\n" + Convert.ToBase64String(salt) + "\n" + iterations.ToString(CultureInfo.InvariantCulture) + "\n" + Convert.ToBase64String(sealedData);
        }

        /// <summary>겉모양을 풉니다. 형식이 맞지 않으면 false.</summary>
        public static bool TryParse(string text, out byte[] salt, out int iterations, out byte[] sealedData)
        {
            salt = null;
            iterations = 0;
            sealedData = null;
            if (IsSealed(text) == false)
            {
                return false;
            }

            string[] lines = text.Replace("\r", string.Empty).Split('\n');
            if (lines.Length < 4 || lines[0] != Marker)
            {
                return false;
            }

            if (int.TryParse(lines[2].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out iterations) == false || iterations <= 0 || iterations > MaxIterations)
            {
                iterations = 0;
                return false;
            }

            try
            {
                salt = Convert.FromBase64String(lines[1].Trim());
                sealedData = Convert.FromBase64String(lines[3].Trim());
            }
            catch (FormatException)
            {
                salt = null;
                sealedData = null;
                iterations = 0;
                return false;
            }

            if (salt.Length == 0 || sealedData.Length == 0)
            {
                salt = null;
                sealedData = null;
                iterations = 0;
                return false;
            }

            return true;
        }

        #endregion
    }
}
