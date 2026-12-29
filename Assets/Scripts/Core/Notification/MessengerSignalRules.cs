using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>메신저가 Windows 알림 대신 보내는 창 신호의 종류.</summary>
    public enum MessengerSignalKind
    {
        //== 작업 표시줄 단추 깜빡임(FlashWindowEx → 셸 훅 HSHELL_FLASH)
        Flash = 0,

        //== 메신저 자체 알림 창(오른쪽 아래 작은 팝업)이 새로 뜸
        Popup = 1
    }

    /// <summary>
    /// 창 신호 규칙 하나: 이 프로세스의 이 신호가 오면 그 메신저의 새 메시지로 본다.
    /// </summary>
    public readonly struct MessengerSignalRule
    {
        public MessengerSignalRule(NotificationApp app, string processName, MessengerSignalKind kind, string classContains = null, int maxWidth = 0, int maxHeight = 0)
        {
            App = app;
            ProcessName = processName;
            Kind = kind;
            ClassContains = classContains;
            MaxWidth = maxWidth;
            MaxHeight = maxHeight;
        }

        public NotificationApp App { get; }

        /// <summary>실행 파일 이름(예: KakaoTalk.exe). 대소문자 무시.</summary>
        public string ProcessName { get; }

        public MessengerSignalKind Kind { get; }

        /// <summary>Popup 만: 창 클래스 이름에 들어 있어야 할 글(비면 아무 클래스).</summary>
        public string ClassContains { get; }

        /// <summary>Popup 만: 알림 창으로 볼 최대 크기(픽셀, 0 이면 기본값).</summary>
        public int MaxWidth { get; }

        public int MaxHeight { get; }
    }

    /// <summary>
    /// Windows 알림(알림 센터)을 쓰지 않고 자체 팝업·작업 표시줄 깜빡임으로 알리는 메신저를 알아보는 규칙.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 메신저가 업데이트되면 프로세스 이름·창 클래스·크기가 바뀔 수 있습니다. 고치는 방법과 확인 도구는 docs/MESSENGER_SIGNALS.md 에 있습니다.
    /// 앱을 다시 빌드하지 않고 고칠 수 있도록, 데이터 폴더의 messenger_signals.json 으로 규칙을 더하거나 바꿀 수 있습니다(ParseOverrides).
    /// </para>
    /// <para>
    /// Popup 은 '항상 위 + 작업 표시줄에 안 보이는 도구 창 + 작은 크기' 인 새 최상위 창만 봅니다. 메신저의 대화 창·메인 창은 여기에 걸리지 않습니다.
    /// 같은 메시지가 Windows 알림으로도 오면 WindowSignalTracker 가 하나로 합칩니다.
    /// </para>
    /// </remarks>
    public static class MessengerSignalRules
    {
        #region Constants

        public const int DefaultPopupMaxWidth = 640;
        public const int DefaultPopupMaxHeight = 360;

        /// <summary>규칙 덮어쓰기 파일 이름(데이터 폴더).</summary>
        public const string OverrideFileName = "messenger_signals.json";

        #endregion

        #region Fields

        //== 자체 알림을 쓰는 메신저. 2026-12 기준(카카오톡 PC 4.x: 작업 표시줄 깜빡임 + 오른쪽 아래 팝업)
        private static readonly MessengerSignalRule[] Defaults =
        {
            new MessengerSignalRule(NotificationApp.KakaoTalk, "KakaoTalk.exe", MessengerSignalKind.Flash),
            new MessengerSignalRule(NotificationApp.KakaoTalk, "KakaoTalk.exe", MessengerSignalKind.Popup),
            new MessengerSignalRule(NotificationApp.Line, "LINE.exe", MessengerSignalKind.Flash),
            new MessengerSignalRule(NotificationApp.Line, "LINE.exe", MessengerSignalKind.Popup),
            new MessengerSignalRule(NotificationApp.KakaoWork, "KakaoWork.exe", MessengerSignalKind.Flash),
        };

        #endregion

        #region Properties

        /// <summary>기본 규칙.</summary>
        public static IReadOnlyList<MessengerSignalRule> Default
        {
            get { return Defaults; }
        }

        #endregion

        #region Public API

        /// <summary>
        /// 신호 하나가 규칙에 맞는 메신저를 찾습니다. Popup 은 isToolPopup(항상 위 도구 창, 주인 창 없음)이고 크기가 최대 크기 안이어야 합니다.
        /// </summary>
        public static bool TryMatch(IReadOnlyList<MessengerSignalRule> rules, string processName, MessengerSignalKind kind, string className, int width, int height, bool isToolPopup, out NotificationApp app)
        {
            app = NotificationApp.Default;
            if (rules == null || string.IsNullOrEmpty(processName))
            {
                return false;
            }

            for (int i = 0; i < rules.Count; i++)
            {
                MessengerSignalRule rule = rules[i];
                if (rule.Kind != kind || string.Equals(rule.ProcessName, processName, StringComparison.OrdinalIgnoreCase) == false)
                {
                    continue;
                }

                if (kind == MessengerSignalKind.Popup)
                {
                    int maxWidth = rule.MaxWidth > 0 ? rule.MaxWidth : DefaultPopupMaxWidth;
                    int maxHeight = rule.MaxHeight > 0 ? rule.MaxHeight : DefaultPopupMaxHeight;
                    if (isToolPopup == false || width <= 0 || height <= 0 || width > maxWidth || height > maxHeight)
                    {
                        continue;
                    }

                    if (string.IsNullOrEmpty(rule.ClassContains) == false && (className == null || className.IndexOf(rule.ClassContains, StringComparison.OrdinalIgnoreCase) < 0))
                    {
                        continue;
                    }
                }

                app = rule.App;
                return true;
            }

            return false;
        }

        /// <summary>규칙에 나오는 프로세스 이름인지(진단 기록을 메신저 창으로만 좁힐 때).</summary>
        public static bool IsWatchedProcess(IReadOnlyList<MessengerSignalRule> rules, string processName)
        {
            if (rules == null || string.IsNullOrEmpty(processName))
            {
                return false;
            }

            for (int i = 0; i < rules.Count; i++)
            {
                if (string.Equals(rules[i].ProcessName, processName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// messenger_signals.json 을 읽어 쓸 규칙을 만듭니다. 형식:
        /// <c>{"replace": false, "rules": [{"app": "kakaotalk", "process": "KakaoTalk.exe", "kind": "popup", "class": "EVA_", "maxWidth": 600, "maxHeight": 300}]}</c>.
        /// replace 가 true 면 기본 규칙을 버리고 파일 규칙만, 아니면 파일 규칙을 기본 규칙 앞에 둡니다. 잘못된 줄은 건너뛰고 errors 에 남깁니다.
        /// </summary>
        public static List<MessengerSignalRule> ParseOverrides(string json, List<string> errors)
        {
            List<MessengerSignalRule> result = new List<MessengerSignalRule>();
            bool isReplacing = false;
            if (string.IsNullOrWhiteSpace(json) == false)
            {
                object parsed = null;
                try
                {
                    parsed = MiniJson.Parse(json);
                }
                catch (Exception exception)
                {
                    errors?.Add("JSON 을 읽지 못했다: " + exception.Message);
                }

                Dictionary<string, object> root = parsed as Dictionary<string, object>;
                if (root == null)
                {
                    errors?.Add("최상위가 { } 객체가 아니다.");
                }
                else
                {
                    isReplacing = root.TryGetValue("replace", out object replace) && replace is bool && (bool)replace;
                    if (root.TryGetValue("rules", out object rulesValue) && rulesValue is List<object> list)
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            if (TryReadRule(list[i] as Dictionary<string, object>, out MessengerSignalRule rule, out string error))
                            {
                                result.Add(rule);
                            }
                            else
                            {
                                errors?.Add($"rules[{i}]: {error}");
                            }
                        }
                    }
                }
            }

            if (isReplacing == false)
            {
                result.AddRange(Defaults);
            }

            return result;
        }

        #endregion

        #region Private Helpers

        private static bool TryReadRule(Dictionary<string, object> item, out MessengerSignalRule rule, out string error)
        {
            rule = default(MessengerSignalRule);
            if (item == null)
            {
                error = "객체가 아니다.";
                return false;
            }

            if (NotificationApps.TryParse(ReadString(item, "app"), out NotificationApp app) == false)
            {
                error = "app 이 알 수 없는 메신저다(NotificationApps 의 키: kakaotalk, line, kakaowork …).";
                return false;
            }

            string process = ReadString(item, "process");
            if (string.IsNullOrEmpty(process))
            {
                error = "process 가 비었다.";
                return false;
            }

            string kindText = ReadString(item, "kind");
            MessengerSignalKind kind;
            if (string.Equals(kindText, "flash", StringComparison.OrdinalIgnoreCase))
            {
                kind = MessengerSignalKind.Flash;
            }
            else if (string.Equals(kindText, "popup", StringComparison.OrdinalIgnoreCase))
            {
                kind = MessengerSignalKind.Popup;
            }
            else
            {
                error = "kind 는 flash 또는 popup 이다.";
                return false;
            }

            rule = new MessengerSignalRule(app, process, kind, ReadString(item, "class"), ReadInt(item, "maxWidth"), ReadInt(item, "maxHeight"));
            error = null;
            return true;
        }

        private static string ReadString(Dictionary<string, object> item, string key)
        {
            return item.TryGetValue(key, out object value) ? value as string : null;
        }

        private static int ReadInt(Dictionary<string, object> item, string key)
        {
            if (item.TryGetValue(key, out object value) == false || value == null)
            {
                return 0;
            }

            if (value is long)
            {
                return (int)(long)value;
            }

            if (value is double)
            {
                return (int)(double)value;
            }

            return 0;
        }

        #endregion
    }
}
