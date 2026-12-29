using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 원본 앱 식별자(AUMID 등)를 NotificationApp으로 분류한다. 식별자에 키워드가 포함되어 있는지로 판단한다.
    /// </summary>
    /// <remarks>
    /// 실제 AUMID는 설치 방식(스토어/설치형)에 따라 달라서 정확 일치 대신 포함 검사를 쓴다. 규칙은 먼저 등록한 것이 우선한다.
    /// 'line', 'teams' 처럼 다른 낱말 속에 흔히 들어가는 짧은 이름은 RegisterToken 으로 낱말 단위(영문·숫자 이외 문자로 나눈 조각)로만 맞춘다.
    /// </remarks>
    public sealed class NotificationAppResolver
    {
        #region Nested Types

        private readonly struct Rule
        {
            public readonly string Keyword;
            public readonly NotificationApp App;
            public readonly bool IsToken;

            public Rule(string keyword, NotificationApp app, bool isToken)
            {
                Keyword = keyword;
                App = app;
                IsToken = isToken;
            }
        }

        #endregion

        #region Static

        //== 기본 규칙(메신저들)이 등록된 공용 인스턴스
        public static NotificationAppResolver Default { get; } = CreateDefault();

        #endregion

        #region Fields

        private readonly List<Rule> _rules = new List<Rule>();

        #endregion

        #region Initialization

        public static NotificationAppResolver CreateDefault()
        {
            NotificationAppResolver resolver = new NotificationAppResolver();
            resolver.Register("slack", NotificationApp.Slack);
            resolver.Register("kakaowork", NotificationApp.KakaoWork);
            resolver.Register("kakaotalk", NotificationApp.KakaoTalk);
            resolver.Register("msteams", NotificationApp.Teams);
            resolver.RegisterToken("teams", NotificationApp.Teams);
            resolver.Register("discord", NotificationApp.Discord);
            resolver.Register("telegram", NotificationApp.Telegram);

            //== 네이버웍스(옛 라인웍스)를 라인보다 먼저 본다
            resolver.Register("worksmobile", NotificationApp.NaverWorks);
            resolver.Register("naverworks", NotificationApp.NaverWorks);
            resolver.Register("lineworks", NotificationApp.NaverWorks);
            resolver.Register("linecorp", NotificationApp.Line);
            resolver.Register("naver.line", NotificationApp.Line);
            resolver.RegisterToken("line", NotificationApp.Line);
            resolver.Register("whatsapp", NotificationApp.WhatsApp);
            resolver.Register("jandi", NotificationApp.Jandi);
            resolver.Register("tosslab", NotificationApp.Jandi);

            //== Claude 데스크톱 앱(설치형 com.squirrel.AnthropicClaude.claude, 스토어형 Claude_…!Claude)
            resolver.Register("anthropic", NotificationApp.Claude);
            resolver.RegisterToken("claude", NotificationApp.Claude);
            return resolver;
        }

        #endregion

        #region Public API

        public void Register(string keyword, NotificationApp app)
        {
            if (string.IsNullOrEmpty(keyword))
            {
                throw new ArgumentException("keyword가 비어 있다.", nameof(keyword));
            }

            _rules.Add(new Rule(keyword, app, false));
        }

        /// <summary>식별자를 영문·숫자 이외 문자로 나눈 조각 중 하나가 keyword 와 같을 때만 맞춘다.</summary>
        public void RegisterToken(string keyword, NotificationApp app)
        {
            if (string.IsNullOrEmpty(keyword))
            {
                throw new ArgumentException("keyword가 비어 있다.", nameof(keyword));
            }

            _rules.Add(new Rule(keyword, app, true));
        }

        /// <summary>
        /// 식별자가 비어 있으면 Default, 규칙에 맞는 것이 없으면 Etc를 반환한다.
        /// </summary>
        public NotificationApp Resolve(string sourceAppId)
        {
            if (string.IsNullOrEmpty(sourceAppId))
            {
                return NotificationApp.Default;
            }

            for (int i = 0; i < _rules.Count; i++)
            {
                Rule rule = _rules[i];
                bool isMatch = rule.IsToken ? ContainsToken(sourceAppId, rule.Keyword) : sourceAppId.IndexOf(rule.Keyword, StringComparison.OrdinalIgnoreCase) >= 0;
                if (isMatch)
                {
                    return rule.App;
                }
            }

            return NotificationApp.Etc;
        }

        #endregion

        #region Private Helpers

        private static bool ContainsToken(string text, string token)
        {
            int start = 0;
            while (start <= text.Length - token.Length)
            {
                int index = text.IndexOf(token, start, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                {
                    return false;
                }

                int end = index + token.Length;
                bool isStart = index == 0 || char.IsLetterOrDigit(text[index - 1]) == false;
                bool isEnd = end == text.Length || char.IsLetterOrDigit(text[end]) == false;
                if (isStart && isEnd)
                {
                    return true;
                }

                start = index + 1;
            }

            return false;
        }

        #endregion
    }
}
