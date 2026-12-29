using System.Collections.Generic;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 모아 볼 수 있는 메신저 목록과 앱마다의 이름 키·배지 모양. Claude 데스크톱 앱도 '그 외 앱'에 섞이지 않게 여기 둔다.
    /// </summary>
    /// <remarks>
    /// 배지는 상표 로고 대신 앱 이름 첫 글자와 색으로 그린다(UI 가 BadgeColor 를 색으로 바꾼다).
    /// 설정 키(Key)는 저장 파일에 남으므로 바꾸지 않는다.
    /// </remarks>
    public static class NotificationApps
    {
        #region Nested Types

        public readonly struct Info
        {
            public Info(NotificationApp app, string key, string initial, int badgeColor, params string[] processNames)
            {
                App = app;
                Key = key;
                Initial = initial;
                BadgeColor = badgeColor;
                ProcessNames = processNames ?? new string[0];
            }

            public NotificationApp App { get; }

            //== 설정 저장·문자열 키(notification.app.{Key})
            public string Key { get; }

            //== 배지 글자
            public string Initial { get; }

            //== 배지 색 0xRRGGBB
            public int BadgeColor { get; }

            //== 실행 파일 이름(.exe 없이, 대소문자 무관). 켜져 있는지 보고 아이콘을 받을 때 쓴다. 메신저가 이름을 바꾸면 여기를 고친다(docs/MESSENGER_SIGNALS.md)
            public IReadOnlyList<string> ProcessNames { get; }

            public string NameKey
            {
                get { return "notification.app." + Key; }
            }

            //== 머리 위 동그라미에 넣는 짧은 이름(notification.short.{Key})
            public string ShortNameKey
            {
                get { return "notification.short." + Key; }
            }
        }

        #endregion

        #region Fields

        //== 설정·필터에 보이는 순서
        private static readonly Info[] Messengers =
        {
            new Info(NotificationApp.Slack, "slack", "S", 0x611F69, "slack"),
            new Info(NotificationApp.KakaoTalk, "kakaotalk", "K", 0xE0B800, "KakaoTalk"),
            new Info(NotificationApp.Teams, "teams", "T", 0x5059C9, "ms-teams", "Teams"),
            new Info(NotificationApp.Discord, "discord", "D", 0x5865F2, "Discord"),
            new Info(NotificationApp.Telegram, "telegram", "T", 0x2AA3DF, "Telegram"),
            new Info(NotificationApp.Line, "line", "L", 0x06A845, "LINE"),
            new Info(NotificationApp.WhatsApp, "whatsapp", "W", 0x1FA855, "WhatsApp", "WhatsApp.Root"),
            new Info(NotificationApp.KakaoWork, "kakaowork", "W", 0xD99A00, "KakaoWork"),
            new Info(NotificationApp.NaverWorks, "naverworks", "N", 0x00A84E, "NAVER WORKS", "NaverWorks"),
            new Info(NotificationApp.Jandi, "jandi", "J", 0x2A9DF4, "JANDI"),
            new Info(NotificationApp.Claude, "claude", "C", 0xB85A3C, "claude"),
        };

        private static readonly Info EtcInfo = new Info(NotificationApp.Etc, "etc", "…", 0x7D8FA3);

        #endregion

        #region Properties

        /// <summary>메신저(기타 제외)와 Claude 목록. 이 순서로 설정 줄·필터 칩·머리 위 동그라미를 놓는다.</summary>
        public static IReadOnlyList<Info> All
        {
            get { return Messengers; }
        }

        #endregion

        #region Public API

        /// <summary>앱 정보. 목록에 없는 앱(Default, Etc)은 '기타' 정보.</summary>
        public static Info Get(NotificationApp app)
        {
            for (int i = 0; i < Messengers.Length; i++)
            {
                if (Messengers[i].App == app)
                {
                    return Messengers[i];
                }
            }

            return EtcInfo;
        }

        /// <summary>메신저 목록에 있는 앱인지(기타·미분류가 아닌지).</summary>
        public static bool IsMessenger(NotificationApp app)
        {
            return Get(app).App == app && app != NotificationApp.Etc;
        }

        /// <summary>목록 순서(설정·머리 위 배치용). 목록에 없는 앱(기타·미분류)은 맨 뒤.</summary>
        public static int OrderOf(NotificationApp app)
        {
            for (int i = 0; i < Messengers.Length; i++)
            {
                if (Messengers[i].App == app)
                {
                    return i;
                }
            }

            return Messengers.Length;
        }

        public static bool TryParse(string key, out NotificationApp app)
        {
            for (int i = 0; i < Messengers.Length; i++)
            {
                if (string.Equals(Messengers[i].Key, key, System.StringComparison.OrdinalIgnoreCase))
                {
                    app = Messengers[i].App;
                    return true;
                }
            }

            app = NotificationApp.Etc;
            return false;
        }

        #endregion
    }
}
