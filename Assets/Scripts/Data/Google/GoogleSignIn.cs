namespace DesktopSchedule.Data.Google
{
    /// <summary>
    /// 저장한 구글 로그인(토큰)을 지웁니다. 클라이언트(google_client.json, 휴대폰 클라이언트 ID)를 바꾸면 예전 클라이언트로 받은 토큰은 쓸 수 없어 부릅니다.
    /// </summary>
    /// <remarks>
    /// GoogleTokenStore 는 CocoaLib.Network 의 ITokenStore 를 구현하므로, 그 어셈블리를 참조하지 않는 App·Mobile 은 이 정적 진입점으로 지웁니다.
    /// </remarks>
    public static class GoogleSignIn
    {
        public static void Forget()
        {
            new GoogleTokenStore().Clear();
        }
    }
}
