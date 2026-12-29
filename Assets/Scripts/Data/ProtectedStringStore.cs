using System;
using Cocoa.Lib.Save;

namespace DesktopSchedule.Data
{
    /// <summary>
    /// 작은 비밀 글(토큰·API 키·동기화 비밀번호)을 persistentDataPath/&lt;폴더&gt; 아래 .dat 파일에 키마다 암호화해 둡니다.
    /// </summary>
    /// <remarks>
    /// CocoaLib EncryptedSaveStorage 로 감싸고, 키는 빌드에 든 값(appSecret)과 사용자·PC 이름으로 만듭니다.
    /// 파일만 다른 PC 나 다른 계정으로 복사하면 열리지 않습니다. 같은 PC 의 같은 사용자가 마음먹고 꺼내는 것까지 막지는 못합니다.
    /// 파일이 없거나 손상돼 열리지 않으면 빈 글로 봅니다. GoogleTokenStore·AiKeyStore·SyncPasswordStore 가 씁니다.
    /// </remarks>
    internal sealed class ProtectedStringStore
    {
        #region Fields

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

        /// <summary>저장된 값. 없거나 열 수 없으면 빈 글.</summary>
        public string Get(string key)
        {
            LoadResult<string> result = _saveManager.Load<string>(key);
            return result.IsSuccess && result.Value != null ? result.Value : string.Empty;
        }

        /// <summary>값을 저장합니다. null·빈 글이면 지웁니다.</summary>
        public void Set(string key, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                _saveManager.Delete(key);
                return;
            }

            _saveManager.Save(key, value);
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
