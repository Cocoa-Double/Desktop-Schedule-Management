using System;
using Cocoa.Lib.Save;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Data
{
    /// <summary>
    /// 작은 비밀 글(토큰·API 키·동기화 비밀번호)을 persistentDataPath/&lt;폴더&gt; 아래 .dat 파일에 키마다 암호화해 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 값은 먼저 운영체제 보호(SecretProtection.Current: Windows DPAPI, 안드로이드 Keystore)로 감싸고, 그것을 다시 CocoaLib EncryptedSaveStorage 로 파일에 씁니다.
    /// 운영체제 보호는 그 사용자 계정(안드로이드는 기기 안의 키)이 아니면 풀 수 없어, 데이터 폴더를 복사하거나 백업에서 꺼내도 열리지 않습니다.
    /// 바깥의 EncryptedSaveStorage 키는 빌드에 든 값(appSecret)과 사용자·PC 이름으로 만들므로 그것만으로는 비밀이 아닙니다(저장소가 공개).
    /// </para>
    /// <para>
    /// 예전 방식으로 저장된 값(운영체제 보호 없음)은 읽을 때 보호해 다시 저장합니다. 보호기를 쓸 수 없는 환경(에디터의 모바일 씬)에서는 예전 방식으로 둡니다.
    /// 다른 보호기로 저장된 값을 지금 보호기가 못 열면 빈 글로 봅니다(다시 로그인). 파일이 없거나 손상돼도 빈 글입니다.
    /// GoogleTokenStore·AiKeyStore·SyncPasswordStore 가 씁니다.
    /// </para>
    /// </remarks>
    internal sealed class ProtectedStringStore
    {
        #region Fields

        //== 운영체제 보호로 감싼 값의 첫 글자(사람이 쓰는 값에는 나오지 않음). 뒤에 "보호기이름:" 이 온다
        private const char ProtectedMark = '\u0001';

        private readonly SaveManager _saveManager;

        #endregion

        #region Initialization

        /// <param name="folder">persistentDataPath 아래 폴더 이름. 바꾸면 저장된 값을 못 찾는다.</param>
        /// <param name="appSecret">키를 만드는 데 섞는 값. 바꾸면 저장된 값을 열 수 없다.</param>
        public ProtectedStringStore(string folder, string appSecret)
        {
            DerivedSaveKeyProvider keys = new DerivedSaveKeyProvider(appSecret, GetOwnerId);
            _saveManager = new SaveManager(new EncryptedSaveStorage(new FileSaveStorage(folder, ".dat"), keys));
        }

        #endregion

        #region Public API

        /// <summary>저장된 값. 없거나 열 수 없으면 빈 글. 예전 방식 값은 이때 운영체제 보호로 다시 저장합니다.</summary>
        public string Get(string key)
        {
            LoadResult<string> result = _saveManager.Load<string>(key);
            string stored = result.IsSuccess && result.Value != null ? result.Value : string.Empty;
            if (stored.Length == 0)
            {
                return string.Empty;
            }

            if (stored[0] != ProtectedMark)
            {
                //== 예전 방식 값: 보호기가 있으면 보호해 다시 쓴다
                if (SecretProtection.Current != null)
                {
                    Set(key, stored);
                }

                return stored;
            }

            int colon = stored.IndexOf(':');
            ISecretProtector protector = SecretProtection.Current;
            if (colon < 2 || protector == null || string.CompareOrdinal(stored, 1, protector.Scheme, 0, colon - 1) != 0 || protector.Scheme.Length != colon - 1)
            {
                return string.Empty;
            }

            return protector.Unprotect(stored.Substring(colon + 1)) ?? string.Empty;
        }

        /// <summary>값을 저장합니다. null·빈 글이면 지웁니다.</summary>
        public void Set(string key, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                _saveManager.Delete(key);
                return;
            }

            ISecretProtector protector = SecretProtection.Current;
            string payload = protector != null ? protector.Protect(value) : null;
            _saveManager.Save(key, payload != null ? ProtectedMark + protector.Scheme + ":" + payload : value);
        }

        public void Delete(string key)
        {
            _saveManager.Delete(key);
        }

        #endregion

        #region Private Helpers

        private static string GetOwnerId()
        {
            return Environment.UserName + "@" + Environment.MachineName;
        }

        #endregion
    }
}
