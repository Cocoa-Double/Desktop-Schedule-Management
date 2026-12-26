using System;
using Cocoa.Lib.Save;
using DesktopSchedule.Core.Secret;

namespace DesktopSchedule.Data.Sync
{
    /// <summary>
    /// 동기화 비밀번호와 이 PC 파일에 쓸 소금을 persistentDataPath/sync 아래에 암호화해 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 동기화 비밀번호는 드라이브에 올리는 동기화 파일만 암호화합니다. 모든 기기에 같은 비밀번호를 넣어야 서로 읽힙니다.
    /// 기기마다 따로 정하는 비밀 모드 비밀번호(기기 안 데이터 잠금)와는 별개입니다.
    /// </para>
    /// <para>
    /// 자동 동기화가 매번 묻지 않도록 비밀번호를 구글 토큰·AI 키와 같은 방식(빌드에 든 값 + Windows 사용자·PC 이름으로 만든 키)으로 암호화해 둡니다.
    /// 파일만 다른 PC 로 옮기면 열리지 않습니다. 비밀번호를 바꾸면 소금도 새로 만듭니다.
    /// </para>
    /// </remarks>
    public sealed class SyncPasswordStore
    {
        #region Constants

        private const string PasswordKey = "sync_password";
        private const string SaltKey = "sync_salt";

        //== 키를 만드는 데 섞는 값. 바꾸면 저장된 동기화 비밀번호를 열 수 없어 다시 넣어야 한다
        private const string AppSecret = "DesktopSchedule.SyncPassword.v1.5b2e8d14c7a94f63b0d9e2a17c6f4e91";

        #endregion

        #region Fields

        private readonly SaveManager _saveManager;

        #endregion

        #region Initialization

        public SyncPasswordStore()
        {
            DerivedSaveKeyProvider keys = new DerivedSaveKeyProvider(AppSecret, GetOwnerId);
            _saveManager = new SaveManager(new EncryptedSaveStorage(new FileSaveStorage("sync", ".dat"), keys));
        }

        #endregion

        #region Public API

        /// <summary>저장된 동기화 비밀번호. 없으면 빈 글.</summary>
        public string GetPassword()
        {
            LoadResult<string> result = _saveManager.Load<string>(PasswordKey);
            return result.IsSuccess && result.Value != null ? result.Value : string.Empty;
        }

        /// <summary>이 PC 파일을 암호화할 때 쓸 소금. 없으면 만들어 저장합니다.</summary>
        public byte[] GetOrCreateSalt()
        {
            LoadResult<string> result = _saveManager.Load<string>(SaltKey);
            if (result.IsSuccess && string.IsNullOrEmpty(result.Value) == false)
            {
                try
                {
                    return Convert.FromBase64String(result.Value);
                }
                catch (FormatException)
                {
                    //== 깨졌으면 새로 만든다
                }
            }

            byte[] salt = SecretLock.NewSalt();
            _saveManager.Save(SaltKey, Convert.ToBase64String(salt));
            return salt;
        }

        /// <summary>동기화 비밀번호를 바꿉니다. 빈 글이면 지웁니다(암호화하지 않음). 소금도 새로 만듭니다.</summary>
        public void SetPassword(string password)
        {
            _saveManager.Delete(SaltKey);
            if (string.IsNullOrEmpty(password))
            {
                _saveManager.Delete(PasswordKey);
                return;
            }

            _saveManager.Save(PasswordKey, password);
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
