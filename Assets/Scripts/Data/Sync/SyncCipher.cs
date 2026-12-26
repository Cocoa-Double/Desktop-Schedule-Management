using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Cocoa.Lib.Security;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Secret;
using DesktopSchedule.Core.Sync;

namespace DesktopSchedule.Data.Sync
{
    /// <summary>
    /// 동기화 비밀번호로 동기화 파일을 암호화하고 풉니다(SyncEnvelope 형식, AuthenticatedCipher).
    /// </summary>
    /// <remarks>
    /// 키는 비밀번호와 파일에 적힌 소금으로 만들고(PBKDF2, 오래 걸려 스레드 풀에서) 소금마다 메모리에 기억해 둡니다.
    /// 비밀번호가 다르면 풀기에 실패합니다(인증 태그가 맞지 않음). 비밀번호를 바꾸면 새로 만듭니다.
    /// </remarks>
    public sealed class SyncCipher
    {
        #region Constants

        public const int Iterations = SecretLock.DefaultIterations;

        private static readonly byte[] AssociatedData = Encoding.UTF8.GetBytes("DesktopSchedule.Sync");

        #endregion

        #region Fields

        private readonly string _password;
        private readonly Dictionary<string, AuthenticatedCipher> _ciphers = new Dictionary<string, AuthenticatedCipher>();

        #endregion

        #region Properties

        public string Password
        {
            get { return _password; }
        }

        #endregion

        #region Initialization

        public SyncCipher(string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                throw new ArgumentException("동기화 비밀번호가 비었다.", nameof(password));
            }

            _password = password;
        }

        #endregion

        #region Public API

        /// <summary>JSON 을 이 PC 소금으로 암호화한 파일 글로.</summary>
        public async UniTask<string> SealAsync(string json, byte[] salt, CancellationToken cancellationToken)
        {
            AuthenticatedCipher cipher = await GetCipherAsync(salt, Iterations, cancellationToken);
            return SyncEnvelope.Build(salt, Iterations, cipher.Encrypt(Encoding.UTF8.GetBytes(json), AssociatedData));
        }

        /// <summary>암호화한 파일 글을 JSON 으로. 형식이 틀리거나 비밀번호가 다르면 null.</summary>
        public async UniTask<string> OpenAsync(string text, CancellationToken cancellationToken)
        {
            if (SyncEnvelope.TryParse(text, out byte[] salt, out int iterations, out byte[] sealedData) == false)
            {
                return null;
            }

            AuthenticatedCipher cipher = await GetCipherAsync(salt, iterations, cancellationToken);
            return cipher.TryDecrypt(sealedData, out byte[] plain, AssociatedData) ? Encoding.UTF8.GetString(plain) : null;
        }

        #endregion

        #region Private Helpers

        private async UniTask<AuthenticatedCipher> GetCipherAsync(byte[] salt, int iterations, CancellationToken cancellationToken)
        {
            string cacheKey = Convert.ToBase64String(salt) + ":" + iterations;
            if (_ciphers.TryGetValue(cacheKey, out AuthenticatedCipher cached))
            {
                return cached;
            }

            string password = _password;
            byte[] key = await UniTask.RunOnThreadPool(() => SecretLock.DeriveKey(password, salt, iterations), cancellationToken: cancellationToken);
            AuthenticatedCipher cipher = new AuthenticatedCipher(key);
            _ciphers[cacheKey] = cipher;
            return cipher;
        }

        #endregion
    }
}
