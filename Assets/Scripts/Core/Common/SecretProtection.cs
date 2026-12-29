namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 운영체제가 사용자 계정에 묶어 지키는 암호화(Windows DPAPI, 안드로이드 Keystore). 작은 비밀 글(토큰·API 키·동기화 비밀번호)에 씁니다.
    /// </summary>
    /// <remarks>
    /// 구현은 플랫폼 쪽에 있습니다(Platform.Windows DpapiSecretProtector, Mobile AndroidKeystoreProtector). 앱이 시작할 때 SecretProtection.Current 에 넣습니다.
    /// 실패하면 null 을 돌려주고, 그때 저장소는 예전 방식으로 둡니다.
    /// </remarks>
    public interface ISecretProtector
    {
        /// <summary>저장한 글 앞에 붙는 이름(예: dpapi1). 바꾸면 저장한 값을 못 엽니다.</summary>
        string Scheme { get; }

        /// <summary>글을 지킨 값(저장할 글)으로. 실패하면 null.</summary>
        string Protect(string plain);

        /// <summary>Protect 한 값을 되돌립니다. 열 수 없으면 null.</summary>
        string Unprotect(string payload);
    }

    /// <summary>지금 플랫폼의 ISecretProtector. 없으면(에디터의 모바일 씬 등) null.</summary>
    public static class SecretProtection
    {
        public static ISecretProtector Current { get; set; }
    }
}
