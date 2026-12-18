using System;
using Cocoa.Lib.Network;
using Cocoa.Lib.Save;

namespace DesktopSchedule.Data.Google
{
    /// <summary>
    /// 구글 리프레시 토큰을 persistentDataPath/google 아래에 암호화해 저장합니다.
    /// </summary>
    /// <remarks>
    /// CocoaLib EncryptedSaveStorage 로 감싸고, 키는 빌드에 든 값과 Windows 사용자·PC 이름으로 만듭니다.
    /// 파일만 다른 PC 나 다른 계정으로 복사하면 열리지 않습니다. 같은 PC 의 같은 사용자가 마음먹고 꺼내는 것까지 막지는 못합니다.
    /// 파일이 손상돼 열리지 않으면 토큰이 없는 것으로 보고, 다음 연동 때 다시 로그인합니다.
    /// </remarks>
    public sealed class GoogleTokenStore : ITokenStore
    {
        #region Constants

        private const string SaveKey = "refresh_token";

        //== 키를 만드는 데 섞는 값. 바꾸면 저장된 토큰을 열 수 없어 다시 로그인해야 한다
        private const string AppSecret = "DesktopSchedule.GoogleToken.v1.7c1e9a52d4f84b0b9e3a6f15c2d8b471";

        #endregion

        #region Fields

        private readonly SaveManager _saveManager;

        #endregion

        #region Initialization

        public GoogleTokenStore()
        {
            DerivedSaveKeyProvider keys = new DerivedSaveKeyProvider(AppSecret, GetOwnerId);
            _saveManager = new SaveManager(new EncryptedSaveStorage(new FileSaveStorage("google", ".dat"), keys));
        }

        #endregion

        #region Public API

        public string GetRefreshToken()
        {
            LoadResult<string> result = _saveManager.Load<string>(SaveKey);
            return result.IsSuccess && result.Value != null ? result.Value : string.Empty;
        }

        public void SetRefreshToken(string refreshToken)
        {
            if (string.IsNullOrEmpty(refreshToken))
            {
                Clear();
                return;
            }

            _saveManager.Save(SaveKey, refreshToken);
        }

        public void Clear()
        {
            _saveManager.Delete(SaveKey);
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
