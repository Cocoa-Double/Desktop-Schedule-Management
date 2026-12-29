
namespace DesktopSchedule.Data.Ai
{
    /// <summary>
    /// AI API 키를 persistentDataPath/ai 아래에 AI 마다 따로 암호화해 저장합니다.
    /// </summary>
    /// <remarks>
    /// 구글 토큰과 같은 방식입니다(ProtectedStringStore: CocoaLib EncryptedSaveStorage, 키는 빌드에 든 값과 Windows 사용자·PC 이름으로 만듦).
    /// 파일만 다른 PC 나 계정으로 복사하면 열리지 않습니다. 같은 PC 의 같은 사용자가 마음먹고 꺼내는 것까지 막지는 못합니다.
    /// 키는 설정 파일(app_settings)이나 로그에 남기지 않습니다.
    /// </remarks>
    public sealed class AiKeyStore
    {
        #region Constants

        //== 키를 만드는 데 섞는 값. 바꾸면 저장된 API 키를 열 수 없어 다시 넣어야 한다
        private const string AppSecret = "DesktopSchedule.AiKey.v1.3f9d2c7e81b64a05a7e4d1c96b0f5e28";

        #endregion

        #region Fields

        private readonly ProtectedStringStore _store;

        #endregion

        #region Initialization

        public AiKeyStore()
        {
            _store = new ProtectedStringStore("ai", AppSecret);
        }

        #endregion

        #region Public API

        public string Get(AiProvider provider)
        {
            if (provider == AiProvider.None)
            {
                return string.Empty;
            }

            return _store.Get(KeyName(provider));
        }

        /// <summary>키를 저장합니다. 비우면 지웁니다.</summary>
        public void Set(AiProvider provider, string apiKey)
        {
            if (provider == AiProvider.None)
            {
                return;
            }

            _store.Set(KeyName(provider), string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim());
        }

        #endregion

        #region Private Helpers

        private static string KeyName(AiProvider provider)
        {
            return "key_" + provider.ToString().ToLowerInvariant();
        }

        #endregion
    }
}
