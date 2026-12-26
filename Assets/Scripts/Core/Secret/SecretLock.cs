using System;
using System.Security.Cryptography;
using System.Text;

namespace DesktopSchedule.Core.Secret
{
    /// <summary>
    /// 비밀 모드의 잠금 기록. 비밀번호 자체는 어디에도 남기지 않고, 맞는지 확인할 값과 키를 만드는 재료만 둡니다.
    /// </summary>
    /// <remarks>저장 직렬화를 위해 필드는 public 으로 둡니다. 값은 Base64 입니다.</remarks>
    [Serializable]
    public sealed class SecretRecord
    {
        public int Version = 1;

        //== 무작위 소금(16바이트)
        public string Salt;

        //== PBKDF2 반복 횟수
        public int Iterations;

        //== 확인값 = SHA-256(유도한 64바이트 중 뒤 32바이트). 이것으로 키(앞 32바이트)는 알 수 없다
        public string Verifier;
    }

    /// <summary>
    /// 비밀 모드의 비밀번호 → 데이터 키 유도와 확인.
    /// </summary>
    /// <remarks>
    /// <para>
    /// PBKDF2-HMAC-SHA256(비밀번호, 무작위 소금, Iterations)으로 64바이트를 만들어 앞 32바이트는 데이터 암호화 키로(메모리에서만),
    /// 뒤 32바이트는 SHA-256 을 한 번 더 걸어 확인값으로 저장합니다. 비밀번호와 키는 저장하지 않으므로 앱도, 파일을 연 누구도(사람이든 AI 든) 거꾸로 풀어 낼 수 없습니다.
    /// </para>
    /// <para>
    /// 할 수 있는 공격은 비밀번호를 하나씩 넣어 보는 것뿐이라 반복 횟수로 한 번 시도를 느리게 만듭니다. 짧거나 흔한 비밀번호는 그래도 뚫릴 수 있으므로 길게 쓰도록 안내합니다.
    /// 비밀번호를 잊으면 키를 다시 만들 수 없어 데이터를 되찾을 길이 없습니다(의도된 동작).
    /// </para>
    /// </remarks>
    public static class SecretLock
    {
        #region Constants

        public const int DefaultIterations = 600_000;
        public const int MinPasswordLength = 6;
        public const int KeyLength = 32;
        private const int SaltLength = 16;

        #endregion

        #region Public API

        /// <summary>새 비밀번호로 기록과 데이터 키를 만듭니다.</summary>
        public static SecretRecord Create(string password, out byte[] key, int iterations = DefaultIterations)
        {
            if (IsAcceptable(password) == false)
            {
                throw new ArgumentException("비밀번호가 너무 짧다.", nameof(password));
            }

            byte[] salt = new byte[SaltLength];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(salt);
            }

            byte[] derived = Derive(password, salt, iterations);
            key = Slice(derived, 0, KeyLength);
            SecretRecord record = new SecretRecord
            {
                Salt = Convert.ToBase64String(salt),
                Iterations = iterations,
                Verifier = Convert.ToBase64String(Hash(Slice(derived, KeyLength, KeyLength)))
            };
            Array.Clear(derived, 0, derived.Length);
            return record;
        }

        /// <summary>비밀번호가 맞으면 데이터 키를 돌려줍니다.</summary>
        public static bool TryUnlock(SecretRecord record, string password, out byte[] key)
        {
            key = null;
            if (record == null || string.IsNullOrEmpty(password) || string.IsNullOrEmpty(record.Salt) || string.IsNullOrEmpty(record.Verifier) || record.Iterations <= 0)
            {
                return false;
            }

            byte[] salt;
            byte[] expected;
            try
            {
                salt = Convert.FromBase64String(record.Salt);
                expected = Convert.FromBase64String(record.Verifier);
            }
            catch (FormatException)
            {
                return false;
            }

            byte[] derived = Derive(password, salt, record.Iterations);
            byte[] actual = Hash(Slice(derived, KeyLength, KeyLength));
            if (FixedTimeEquals(actual, expected) == false)
            {
                Array.Clear(derived, 0, derived.Length);
                return false;
            }

            key = Slice(derived, 0, KeyLength);
            Array.Clear(derived, 0, derived.Length);
            return true;
        }

        public static bool IsAcceptable(string password)
        {
            return string.IsNullOrEmpty(password) == false && password.Length >= MinPasswordLength;
        }

        /// <summary>무작위 소금(16바이트).</summary>
        public static byte[] NewSalt()
        {
            byte[] salt = new byte[SaltLength];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(salt);
            }

            return salt;
        }

        /// <summary>
        /// 비밀번호와 소금으로 32바이트 키를 만듭니다(잠금 기록과 같은 PBKDF2-HMAC-SHA256). 기기마다 따로 정한 비밀 모드 비밀번호와 별개인
        /// 동기화 비밀번호 키에 씁니다. 반복 횟수가 커서 오래 걸리므로 메인 스레드 밖에서 부릅니다.
        /// </summary>
        public static byte[] DeriveKey(string password, byte[] salt, int iterations)
        {
            if (string.IsNullOrEmpty(password) || salt == null || salt.Length == 0 || iterations <= 0)
            {
                throw new ArgumentException("비밀번호·소금·반복 횟수가 올바르지 않다.");
            }

            byte[] derived = Derive(password, salt, iterations);
            byte[] key = Slice(derived, 0, KeyLength);
            Array.Clear(derived, 0, derived.Length);
            return key;
        }

        #endregion

        #region Private Helpers

        private static byte[] Derive(string password, byte[] salt, int iterations)
        {
            using (Rfc2898DeriveBytes pbkdf2 = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256))
            {
                return pbkdf2.GetBytes(KeyLength * 2);
            }
        }

        private static byte[] Hash(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return sha.ComputeHash(data);
            }
        }

        private static byte[] Slice(byte[] source, int offset, int length)
        {
            byte[] result = new byte[length];
            Buffer.BlockCopy(source, offset, result, 0, length);
            return result;
        }

        //== 앞에서부터 다른 곳을 찾자마자 멈추지 않아 걸린 시간으로 값을 짐작할 수 없게 한다
        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }

            return diff == 0;
        }

        #endregion
    }
}
