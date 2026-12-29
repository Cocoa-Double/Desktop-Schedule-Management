using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Cocoa.Lib.Network;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace DesktopSchedule.Data.Google
{
    /// <summary>
    /// 구글 OAuth 토큰을 공급합니다. CocoaLib NetworkClient 의 IAuthProvider 로 넣어 Calendar·Drive API 요청에 Bearer 토큰을 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 구글 액세스 토큰은 JWT 가 아니라 CocoaLib JwtAuthProvider 로는 만료를 읽지 못합니다. 그래서 토큰 응답의 expires_in 으로 만료 시각을 직접 잽니다.
    /// 액세스 토큰은 메모리에만, 리프레시 토큰은 GoogleTokenStore(암호화 파일)에 둡니다.
    /// </para>
    /// <para>
    /// 리프레시 토큰이 없거나 갱신이 거절되면(앱이 테스트 상태면 7일마다 만료) LoginAsync 로 다시 로그인합니다.
    /// 로그인은 브라우저를 열어 구글 동의 화면을 띄우고, 127.0.0.1 의 임시 포트로 돌아온 인증 코드를 PKCE 와 함께 토큰으로 바꿉니다.
    /// </para>
    /// <para>
    /// 캘린더 올리기와 드라이브 동기화가 같은 로그인을 나눠 씁니다. 필요한 범위가 없으면(HasScope) 그 범위로 다시 로그인하고, 이미 허락받은 범위는 함께 남깁니다.
    /// </para>
    /// <para>
    /// 모바일은 비밀 키 없는 공개 클라이언트(iOS 유형)로 로그인합니다: ClientSecret 이 비어 있으면 보내지 않고, 응답은 딥링크 수신기로 받습니다(receiverFactory).
    /// </para>
    /// <para>메인 스레드에서만 씁니다. 연동은 한 번에 하나씩 하므로 동시 갱신을 합치지 않습니다.</para>
    /// </remarks>
    public sealed class GoogleAuthProvider : IAuthProvider
    {
        #region Nested Types

        [Serializable]
        private sealed class TokenResponse
        {
            public string access_token;
            public int expires_in;
            public string refresh_token;
            public string scope;
        }

        #endregion

        #region Constants

        public const string CalendarEventsScope = "https://www.googleapis.com/auth/calendar.events";

        //== 이 앱이 만든 캘린더(공유 캘린더)만 만들고 그 안 일정을 고치는 범위. 사용자의 다른 캘린더는 건드리지 못한다
        public const string CalendarAppCreatedScope = "https://www.googleapis.com/auth/calendar.app.created";

        //== 앱 전용 숨김 폴더(appDataFolder)만 읽고 쓰는 범위. 사용자의 다른 드라이브 파일은 볼 수 없다
        public const string DriveAppDataScope = "https://www.googleapis.com/auth/drive.appdata";

        private const string AuthorizeUrl = "https://accounts.google.com/o/oauth2/v2/auth";
        private const string TokenUrl = "https://oauth2.googleapis.com/token";
        private const string FormContentType = "application/x-www-form-urlencoded";

        //== 실제 만료보다 이만큼 먼저 갱신한다
        private const int ExpirySkewSeconds = 60;

        //== 브라우저에서 로그인을 마칠 때까지 기다리는 시간
        private const int LoginTimeoutMinutes = 5;

        #endregion

        #region Fields

        private readonly GoogleClientSecrets _secrets;
        private readonly GoogleTokenStore _tokenStore;
        private readonly INetworkClient _tokenClient;
        private readonly Func<IAuthRedirectReceiver> _receiverFactory;

        private string _accessToken = string.Empty;
        private DateTime _accessTokenExpiresUtc = DateTime.MinValue;

        #endregion

        #region Properties

        /// <summary>저장된 리프레시 토큰이 있는지. 없으면 연동 때 로그인부터 합니다.</summary>
        public bool HasRefreshToken
        {
            get { return string.IsNullOrEmpty(_tokenStore.GetRefreshToken()) == false; }
        }

        /// <summary>
        /// 저장된 로그인이 scope 를 허락받았는지. 범위를 기록하기 전의 로그인은 캘린더만 허락받은 것으로 봅니다.
        /// </summary>
        public bool HasScope(string scope)
        {
            if (HasRefreshToken == false || string.IsNullOrEmpty(scope))
            {
                return false;
            }

            string granted = _tokenStore.GetGrantedScopes();
            if (string.IsNullOrEmpty(granted))
            {
                return scope == CalendarEventsScope;
            }

            string[] parts = granted.Split(' ');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == scope)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>허락받은 범위 기록을 지웁니다. 구글이 범위가 모자란다고 거절했을 때 다음엔 다시 로그인하게 합니다.</summary>
        public void ForgetGrantedScopes()
        {
            _tokenStore.SetGrantedScopes(CalendarEventsScope);
        }

        #endregion

        #region Initialization

        /// <param name="secrets">데스크톱 OAuth 클라이언트 정보.</param>
        /// <param name="tokenStore">리프레시 토큰 저장소.</param>
        /// <param name="tokenClient">토큰 엔드포인트 호출에 쓸 클라이언트. 인증 공급자 없이 만든 것을 넘깁니다.</param>
        /// <param name="receiverFactory">로그인 응답을 받을 곳. 비우면 데스크톱 루프백(127.0.0.1 임시 포트). 모바일은 딥링크 수신기를 넘깁니다.</param>
        public GoogleAuthProvider(GoogleClientSecrets secrets, GoogleTokenStore tokenStore, INetworkClient tokenClient, Func<IAuthRedirectReceiver> receiverFactory = null)
        {
            _receiverFactory = receiverFactory ?? (() => new LoopbackAuthReceiver());
            _secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));
            _tokenStore = tokenStore ?? throw new ArgumentNullException(nameof(tokenStore));
            _tokenClient = tokenClient ?? throw new ArgumentNullException(nameof(tokenClient));
        }

        #endregion

        #region Public API - IAuthProvider

        public string GetAccessToken()
        {
            return _accessToken;
        }

        public UniTask<bool> EnsureValidAsync(CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(_accessToken) == false && DateTime.UtcNow < _accessTokenExpiresUtc)
            {
                return UniTask.FromResult(true);
            }

            return RefreshAsync(cancellationToken);
        }

        public async UniTask<bool> RefreshAsync(CancellationToken cancellationToken)
        {
            string refreshToken = _tokenStore.GetRefreshToken();
            if (string.IsNullOrEmpty(refreshToken))
            {
                return false;
            }

            string form = BuildForm(
                "grant_type", "refresh_token",
                "refresh_token", refreshToken,
                "client_id", _secrets.ClientId,
                "client_secret", _secrets.ClientSecret);

            NetworkResult<TokenResponse> result = await PostFormAsync(form, cancellationToken);
            if (result.IsSuccess && result.Value != null && string.IsNullOrEmpty(result.Value.access_token) == false)
            {
                ApplyTokens(result.Value);
                return true;
            }

            //== 400 invalid_grant: 리프레시 토큰이 만료되거나 취소됨. 지워서 다음엔 로그인부터 하게 한다
            if (result.HttpStatusCode == 400 || result.HttpStatusCode == 401)
            {
                Log.Warning("[Google] 저장된 로그인이 만료되었다. 다시 로그인해야 한다.");
                ClearTokens();
            }
            else
            {
                Log.Error($"[Google] 토큰 갱신 실패: {result}");
            }

            return false;
        }

        #endregion

        #region Public API - Login

        /// <summary>
        /// 브라우저로 구글 로그인을 띄우고, 돌아온 인증 코드를 토큰으로 바꿔 저장합니다. 성공하면 true.
        /// </summary>
        /// <param name="scopes">허락받을 범위(공백으로 나눔). 이미 허락받은 범위는 함께 남습니다(include_granted_scopes).</param>
        public async UniTask<bool> LoginAsync(CancellationToken cancellationToken, string scopes = CalendarEventsScope)
        {
            string verifier = CreateCodeVerifier();
            string state = CreateRandomToken(16);

            using (IAuthRedirectReceiver receiver = _receiverFactory())
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeout.CancelAfter(TimeSpan.FromMinutes(LoginTimeoutMinutes));

                string url = AuthorizeUrl
                    + "?client_id=" + Uri.EscapeDataString(_secrets.ClientId)
                    + "&redirect_uri=" + Uri.EscapeDataString(receiver.RedirectUri)
                    + "&response_type=code"
                    + "&scope=" + Uri.EscapeDataString(string.IsNullOrEmpty(scopes) ? CalendarEventsScope : scopes)
                    + "&include_granted_scopes=true"
                    + "&code_challenge=" + CreateCodeChallenge(verifier)
                    + "&code_challenge_method=S256"
                    + "&state=" + state
                    + "&access_type=offline"
                    + "&prompt=consent";

                receiver.ExpectState(state);
                Log.Info("[Google] 브라우저에서 구글 로그인을 기다린다.");
                Application.OpenURL(url);

                LoopbackAuthReceiver.Callback callback;
                try
                {
                    callback = await receiver.WaitAsync(timeout.Token);
                }
                catch (Exception) when (timeout.IsCancellationRequested && cancellationToken.IsCancellationRequested == false)
                {
                    Log.Warning($"[Google] {LoginTimeoutMinutes}분 안에 로그인을 마치지 않아 취소했다.");
                    return false;
                }

                if (callback.HasCode == false)
                {
                    Log.Warning($"[Google] 로그인이 취소되었다({callback.Error}).");
                    return false;
                }

                if (callback.State != state)
                {
                    Log.Error("[Google] 로그인 응답의 state 가 맞지 않아 버렸다.");
                    return false;
                }

                string form = BuildForm(
                    "grant_type", "authorization_code",
                    "code", callback.Code,
                    "redirect_uri", receiver.RedirectUri,
                    "client_id", _secrets.ClientId,
                    "client_secret", _secrets.ClientSecret,
                    "code_verifier", verifier);

                NetworkResult<TokenResponse> result = await PostFormAsync(form, cancellationToken);
                if (result.IsSuccess == false || result.Value == null || string.IsNullOrEmpty(result.Value.access_token))
                {
                    Log.Error($"[Google] 인증 코드를 토큰으로 바꾸지 못했다: {result}");
                    return false;
                }

                if (string.IsNullOrEmpty(result.Value.refresh_token))
                {
                    Log.Warning("[Google] 리프레시 토큰을 받지 못했다. 이번 실행 동안만 연동할 수 있다.");
                }

                ApplyTokens(result.Value);
                Log.Info("[Google] 로그인 완료.");
                return true;
            }
        }

        /// <summary>메모리와 저장소의 토큰을 모두 지웁니다. 다음 연동 때 다시 로그인합니다.</summary>
        public void ClearTokens()
        {
            _accessToken = string.Empty;
            _accessTokenExpiresUtc = DateTime.MinValue;
            _tokenStore.Clear();
        }

        #endregion

        #region Private Helpers

        private UniTask<NetworkResult<TokenResponse>> PostFormAsync(string form, CancellationToken cancellationToken)
        {
            NetworkRequest request = NetworkRequest.Post(TokenUrl, Encoding.UTF8.GetBytes(form), false)
                .WithHeader("Content-Type", FormContentType)
                .WithRetry(RetryPolicy.None);
            return _tokenClient.SendAsync<TokenResponse>(request, cancellationToken);
        }

        private void ApplyTokens(TokenResponse response)
        {
            _accessToken = response.access_token;
            int lifetime = Math.Max(0, response.expires_in - ExpirySkewSeconds);
            _accessTokenExpiresUtc = DateTime.UtcNow.AddSeconds(lifetime);

            //== 구글은 갱신 때 보통 리프레시 토큰을 다시 주지 않는다. 받았을 때만 바꾼다
            if (string.IsNullOrEmpty(response.refresh_token) == false)
            {
                _tokenStore.SetRefreshToken(response.refresh_token);
            }

            //== 응답의 scope 는 이 토큰이 실제로 허락받은 범위다(사용자가 동의 화면에서 일부만 고를 수 있음)
            if (string.IsNullOrEmpty(response.scope) == false && HasRefreshToken)
            {
                _tokenStore.SetGrantedScopes(response.scope);
            }
        }

        private static string BuildForm(params string[] pairs)
        {
            StringBuilder builder = new StringBuilder(256);
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                //== 모바일(비밀 키 없는 공개 클라이언트)은 client_secret 을 보내지 않는다
                if (string.IsNullOrEmpty(pairs[i + 1]))
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append('&');
                }

                builder.Append(Uri.EscapeDataString(pairs[i])).Append('=').Append(Uri.EscapeDataString(pairs[i + 1] ?? string.Empty));
            }

            return builder.ToString();
        }

        //== PKCE code_verifier: 43~128자의 [A-Za-z0-9-._~]. 32바이트 난수의 base64url 은 43자
        private static string CreateCodeVerifier()
        {
            return CreateRandomToken(32);
        }

        private static string CreateCodeChallenge(string verifier)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            }
        }

        private static string CreateRandomToken(int byteCount)
        {
            byte[] bytes = new byte[byteCount];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(bytes);
            }

            return Base64Url(bytes);
        }

        private static string Base64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        #endregion
    }
}
