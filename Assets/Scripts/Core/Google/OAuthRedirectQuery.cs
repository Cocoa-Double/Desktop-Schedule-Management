using System;

namespace DesktopSchedule.Core.Google
{
    /// <summary>
    /// OAuth 로그인 뒤 돌아온 주소(루프백 요청 줄, 앱 딥 링크)의 물음표 뒤에서 code·state·error 를 읽는다.
    /// </summary>
    /// <remarks>
    /// 값은 퍼센트 인코딩과 '+'(공백)를 풀어 돌려준다. 이름이 없거나 '=' 가 없는 조각은 건너뛰고, 없는 값은 null 이다.
    /// 값이 하나도 없을 때 어떻게 할지는 부른 쪽이 정한다.
    /// </remarks>
    public static class OAuthRedirectQuery
    {
        #region Public API

        /// <summary>주소의 물음표 뒤를 읽는다. 물음표가 없으면 false(세 값 모두 null).</summary>
        public static bool TryParse(string url, out string code, out string state, out string error)
        {
            code = null;
            state = null;
            error = null;
            int queryStart = url != null ? url.IndexOf('?') : -1;
            if (queryStart < 0)
            {
                return false;
            }

            string[] pairs = url.Substring(queryStart + 1).Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                int equals = pairs[i].IndexOf('=');
                if (equals <= 0)
                {
                    continue;
                }

                string name = pairs[i].Substring(0, equals);
                string value = Uri.UnescapeDataString(pairs[i].Substring(equals + 1).Replace('+', ' '));
                switch (name)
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

            return true;
        }

        #endregion
    }
}
