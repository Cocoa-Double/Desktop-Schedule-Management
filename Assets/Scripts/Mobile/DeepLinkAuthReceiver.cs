using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Data.Google;
using UnityEngine;

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 모바일 구글 로그인 응답을 앱 딥링크로 받습니다. 브라우저가 com.googleusercontent.apps.&lt;ID&gt;:/oauth2redirect?code=… 로 앱을 열면 Application.deepLinkActivated 로 들어옵니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 스킴은 iOS 유형 OAuth 클라이언트 ID 를 거꾸로 쓴 것(구글이 정한 형식)입니다. 안드로이드는 매니페스트 intent-filter, iOS 는 Player Settings 의 Supported URL schemes 에
    /// 같은 스킴을 넣어야 앱이 열립니다. 이 스킴의 다른 주소나 다른 앱 딥링크는 무시합니다.
    /// </para>
    /// <para>한 번 쓰고 버립니다(Dispose 에서 구독을 끊음). 메인 스레드에서만 씁니다.</para>
    /// <para>
    /// 기다리는 동안은 IsWaiting 이 true 라 설정 화면이 "브라우저에서 로그인을 마치고 돌아와 주세요"와 [로그인 취소]를 보입니다.
    /// CancelWaiting 은 사용자가 취소한 응답(error=canceled_by_user)으로 끝내므로 로그인은 실패로 끝나고 동기화는 다시 누를 수 있습니다.
    /// </para>
    /// </remarks>
    public sealed class DeepLinkAuthReceiver : IAuthRedirectReceiver
    {
        #region Fields

        private readonly string _scheme;
        private readonly UniTaskCompletionSource<LoopbackAuthReceiver.Callback> _completion = new UniTaskCompletionSource<LoopbackAuthReceiver.Callback>();
        private bool _isDisposed;
        private static DeepLinkAuthReceiver _waiting;

        #endregion

        #region Properties

        public string RedirectUri { get; }

        /// <summary>브라우저 로그인 응답을 기다리는 중인지.</summary>
        public static bool IsWaiting
        {
            get { return _waiting != null; }
        }

        #endregion

        #region Initialization

        /// <param name="scheme">딥링크 스킴(예: com.googleusercontent.apps.1234-abc).</param>
        public DeepLinkAuthReceiver(string scheme)
        {
            if (string.IsNullOrEmpty(scheme))
            {
                throw new ArgumentException("딥링크 스킴이 비었다.", nameof(scheme));
            }

            _scheme = scheme;
            RedirectUri = scheme + ":/oauth2redirect";
            Application.deepLinkActivated += OnDeepLink;
        }

        #endregion

        #region Public API

        public async UniTask<LoopbackAuthReceiver.Callback> WaitAsync(CancellationToken cancellationToken)
        {
            _waiting = this;
            try
            {
                using (cancellationToken.Register(() => _completion.TrySetCanceled(cancellationToken)))
                {
                    return await _completion.Task;
                }
            }
            finally
            {
                if (_waiting == this)
                {
                    _waiting = null;
                }
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            if (_waiting == this)
            {
                _waiting = null;
            }

            Application.deepLinkActivated -= OnDeepLink;
            _completion.TrySetCanceled();
        }

        /// <summary>기다리던 로그인을 사용자가 취소한 것으로 끝냅니다(설정의 [로그인 취소]).</summary>
        public static void CancelWaiting()
        {
            _waiting?._completion.TrySetResult(new LoopbackAuthReceiver.Callback(null, null, "canceled_by_user"));
        }

        /// <summary>OAuth 클라이언트 ID 로 딥링크 스킴을 만듭니다("1234-abc.apps.googleusercontent.com" → "com.googleusercontent.apps.1234-abc").</summary>
        public static string SchemeFor(string clientId)
        {
            const string Suffix = ".apps.googleusercontent.com";
            if (string.IsNullOrEmpty(clientId) || clientId.EndsWith(Suffix, StringComparison.Ordinal) == false)
            {
                return null;
            }

            return "com.googleusercontent.apps." + clientId.Substring(0, clientId.Length - Suffix.Length);
        }

        #endregion

        #region Private Helpers

        private void OnDeepLink(string url)
        {
            if (string.IsNullOrEmpty(url) || url.StartsWith(_scheme + ":", StringComparison.OrdinalIgnoreCase) == false)
            {
                return;
            }

            string code = null;
            string state = null;
            string error = null;
            int query = url.IndexOf('?');
            if (query >= 0)
            {
                string[] pairs = url.Substring(query + 1).Split('&');
                for (int i = 0; i < pairs.Length; i++)
                {
                    int equals = pairs[i].IndexOf('=');
                    if (equals <= 0)
                    {
                        continue;
                    }

                    string key = pairs[i].Substring(0, equals);
                    string value = Uri.UnescapeDataString(pairs[i].Substring(equals + 1).Replace('+', ' '));
                    switch (key)
                    {
                        case "code":
                            code = value;
                            break;
                        case "state":
                            state = value;
                            break;
                        case "error":
                            error = value;
                            break;
                    }
                }
            }

            if (string.IsNullOrEmpty(code) && string.IsNullOrEmpty(error))
            {
                error = "no_code";
            }

            _completion.TrySetResult(new LoopbackAuthReceiver.Callback(code, state, error));
        }

        #endregion
    }
}
