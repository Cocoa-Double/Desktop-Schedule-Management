using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 원본 앱 식별자(AUMID 등)를 NotificationApp으로 분류한다. 식별자에 키워드가 포함되어 있는지로 판단한다.
    /// </summary>
    /// <remarks>
    /// 실제 AUMID는 설치 방식(스토어/설치형)에 따라 달라서 정확 일치 대신 포함 검사를 쓴다. 규칙은 먼저 등록한 것이 우선한다.
    /// </remarks>
    public sealed class NotificationAppResolver
    {
        #region Nested Types

        private readonly struct Rule
        {
            public readonly string Keyword;
            public readonly NotificationApp App;

            public Rule(string keyword, NotificationApp app)
            {
                Keyword = keyword;
                App = app;
            }
        }

        #endregion

        #region Static

        //== 기본 규칙(Slack, 카카오톡)이 등록된 공용 인스턴스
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
            resolver.Register("kakaotalk", NotificationApp.KakaoTalk);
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

            _rules.Add(new Rule(keyword, app));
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
                if (sourceAppId.IndexOf(_rules[i].Keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return _rules[i].App;
                }
            }

            return NotificationApp.Etc;
        }

        #endregion
    }
}
