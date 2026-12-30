using System;
using System.Text.RegularExpressions;

namespace DesktopSchedule.Core.Google
{
    /// <summary>
    /// 사용자가 만든 구글 OAuth 클라이언트를 앱에 넣는 데 쓰는 규칙: 클라이언트 ID 모양, 휴대폰 로그인 스킴, PC → 휴대폰으로 ID 를 넘기는 설정 링크.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 공개 릴리즈에는 작성자 클라이언트를 넣지 않고, 사용자가 자기 Google Cloud 프로젝트에 클라이언트를 만듭니다(docs/GOOGLE_SETUP.md).
    /// PC 는 데스크톱 클라이언트 JSON 파일, 휴대폰은 iOS 유형 클라이언트 ID(비밀 키 없는 공개 값)를 씁니다.
    /// </para>
    /// <para>
    /// 휴대폰 로그인 스킴: 빌드에 클라이언트를 넣으면 그 ID 를 뒤집은 스킴(com.googleusercontent.apps.…)을 매니페스트에 넣을 수 있지만,
    /// 실행 중에 받은 ID 는 매니페스트가 미리 알 수 없습니다. 그래서 iOS 유형 클라이언트가 함께 받아 주는 번들 ID 스킴(AppScheme)을 늘 등록해 둡니다.
    /// 사용자는 iOS 유형 클라이언트를 번들 ID AppScheme 으로 만들어야 합니다.
    /// </para>
    /// <para>
    /// 설정 링크: "personal.cocoa.nekoschedule://setup?client_id=…" 를 PC 가 QR 로 보여 주고, 휴대폰 카메라로 찍으면 앱이 열려 ID 를 저장합니다.
    /// 붙여 넣은 글에서 ID 를 찾는 ExtractClientId 는 JSON 통째로 붙여 넣어도 됩니다.
    /// </para>
    /// </remarks>
    public static class GoogleClientSetup
    {
        #region Constants

        /// <summary>휴대폰 앱 스킴. 아이폰 번들 ID 와 같고, iOS 유형 OAuth 클라이언트를 이 번들 ID 로 만듭니다.</summary>
        public const string AppScheme = "personal.cocoa.nekoschedule";

        public const string RedirectPath = "oauth2redirect";
        public const string SetupHost = "setup";
        public const string ClientIdSuffix = ".apps.googleusercontent.com";

        private const int MaxClientIdLength = 200;

        private static readonly Regex ClientIdPattern = new Regex(@"[0-9]+-[0-9a-z]+\.apps\.googleusercontent\.com", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        #endregion

        #region Public API

        /// <summary>구글 OAuth 클라이언트 ID 모양인지("123-abc.apps.googleusercontent.com").</summary>
        public static bool IsValidClientId(string clientId)
        {
            if (string.IsNullOrEmpty(clientId) || clientId.Length > MaxClientIdLength)
            {
                return false;
            }

            Match match = ClientIdPattern.Match(clientId);
            return match.Success && match.Index == 0 && match.Length == clientId.Length;
        }

        /// <summary>글(클라이언트 ID, 내려받은 JSON, 설정 링크 등)에서 클라이언트 ID 를 찾아 소문자로 돌려줍니다. 없으면 null.</summary>
        public static string ExtractClientId(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            Match match = ClientIdPattern.Match(text);
            return match.Success && match.Length <= MaxClientIdLength ? match.Value.ToLowerInvariant() : null;
        }

        /// <summary>로그인 응답을 받을 주소("personal.cocoa.nekoschedule:/oauth2redirect" 처럼 스킴 뒤 / 하나).</summary>
        public static string RedirectUriFor(string scheme)
        {
            return scheme + ":/" + RedirectPath;
        }

        /// <summary>빌드에 넣은 클라이언트 ID 를 뒤집은 스킴("1234-abc.apps.googleusercontent.com" → "com.googleusercontent.apps.1234-abc"). 모양이 다르면 null.</summary>
        public static string ReversedClientScheme(string clientId)
        {
            if (string.IsNullOrEmpty(clientId) || clientId.EndsWith(ClientIdSuffix, StringComparison.Ordinal) == false)
            {
                return null;
            }

            return "com.googleusercontent.apps." + clientId.Substring(0, clientId.Length - ClientIdSuffix.Length);
        }

        /// <summary>url 이 scheme 의 로그인 응답 주소인지(설정 링크 등 같은 스킴의 다른 주소는 아님).</summary>
        public static bool IsRedirect(string url, string scheme)
        {
            if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(scheme) || url.StartsWith(scheme + ":", StringComparison.OrdinalIgnoreCase) == false)
            {
                return false;
            }

            string rest = url.Substring(scheme.Length + 1).TrimStart('/');
            return rest.StartsWith(RedirectPath, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>PC 가 QR 로 보여 줄 설정 링크.</summary>
        public static string BuildSetupLink(string clientId)
        {
            return AppScheme + "://" + SetupHost + "?client_id=" + Uri.EscapeDataString(clientId ?? string.Empty);
        }

        /// <summary>휴대폰 앱이 받은 주소가 설정 링크면 그 클라이언트 ID 를 꺼냅니다.</summary>
        public static bool TryParseSetupLink(string url, out string clientId)
        {
            clientId = null;
            string prefix = AppScheme + "://" + SetupHost;
            if (string.IsNullOrEmpty(url) || url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == false)
            {
                return false;
            }

            int query = url.IndexOf('?');
            if (query < 0)
            {
                return false;
            }

            string[] pairs = url.Substring(query + 1).Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                int equals = pairs[i].IndexOf('=');
                if (equals <= 0 || pairs[i].Substring(0, equals) != "client_id")
                {
                    continue;
                }

                string value = Uri.UnescapeDataString(pairs[i].Substring(equals + 1)).Trim().ToLowerInvariant();
                if (IsValidClientId(value))
                {
                    clientId = value;
                    return true;
                }
            }

            return false;
        }

        /// <summary>화면에 보일 짧은 ID(앞 6자리…, 끝까지 보이지 않게).</summary>
        public static string Abbreviate(string clientId)
        {
            if (string.IsNullOrEmpty(clientId))
            {
                return string.Empty;
            }

            int dash = clientId.IndexOf('-');
            string head = dash > 0 ? clientId.Substring(0, Math.Min(dash, 6)) : clientId.Substring(0, Math.Min(clientId.Length, 6));
            return head + "…";
        }

        #endregion
    }
}
