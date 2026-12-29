using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 무시할 알림 하나: 이 앱에서 이 제목(보낸 사람·대화방 이름)으로 오는 알림. 저장 직렬화를 위해 필드는 public 으로 둔다.
    /// </summary>
    [Serializable]
    public sealed class NotificationIgnoreRule
    {
        //== NotificationApps.Info.Key (기타·미분류는 "etc")
        public string App;

        //== 알림 제목. 대소문자·앞뒤 공백은 가리지 않는다
        public string Title;
    }

    /// <summary>
    /// 사용자가 '이 대화 무시'로 고른 알림 목록. 맞는 알림은 받은 편지함에 읽음으로 들어가 알리거나 재촉하지 않고, 머리 위 개수에도 세지 않는다.
    /// </summary>
    /// <remarks>
    /// 사용자가 직접 고른 설정이라 저장한다(자동으로 쌓는 사용 기록이 아님). 알림 제목(보낸 사람·대화방 이름)이 들어가므로 설정에서 언제든 모두 풀 수 있다.
    /// 제목이 없는 알림(메신저 창 신호로 만든 '새 메시지' 등)은 대화를 가릴 수 없어 무시할 수 없다. 그런 알림은 앱 알림을 끈다.
    /// </remarks>
    public sealed class NotificationIgnoreList
    {
        #region Constants

        //== 제목은 사람이 고른 것이라 이만큼이면 충분하다. 넘치면 오래된 것부터 뺀다
        public const int MaxRules = 200;

        #endregion

        #region Fields

        private readonly List<NotificationIgnoreRule> _rules = new List<NotificationIgnoreRule>();

        #endregion

        #region Events

        /// <summary>목록이 바뀌었을 때(더함·뺌·비움). 불러오기(Load)는 알리지 않는다.</summary>
        public event Action Changed;

        #endregion

        #region Properties

        public int Count
        {
            get { return _rules.Count; }
        }

        public IReadOnlyList<NotificationIgnoreRule> Rules
        {
            get { return _rules; }
        }

        #endregion

        #region Public API

        /// <summary>저장해 둔 목록으로 바꾼다. 빈 칸·겹치는 것은 뺀다.</summary>
        public void Load(IReadOnlyList<NotificationIgnoreRule> rules)
        {
            _rules.Clear();
            if (rules == null)
            {
                return;
            }

            for (int i = 0; i < rules.Count && _rules.Count < MaxRules; i++)
            {
                NotificationIgnoreRule rule = rules[i];
                if (rule == null || string.IsNullOrWhiteSpace(rule.App) || string.IsNullOrWhiteSpace(rule.Title) || IndexOf(rule.App, rule.Title) >= 0)
                {
                    continue;
                }

                _rules.Add(new NotificationIgnoreRule { App = rule.App.Trim(), Title = rule.Title.Trim() });
            }
        }

        /// <summary>저장용 복사본.</summary>
        public List<NotificationIgnoreRule> Capture()
        {
            List<NotificationIgnoreRule> copy = new List<NotificationIgnoreRule>(_rules.Count);
            for (int i = 0; i < _rules.Count; i++)
            {
                copy.Add(new NotificationIgnoreRule { App = _rules[i].App, Title = _rules[i].Title });
            }

            return copy;
        }

        /// <summary>제목으로 가려 무시할 수 있는 알림인지(제목이 있어야 함).</summary>
        public static bool CanIgnore(NotificationItem item)
        {
            return item != null && string.IsNullOrWhiteSpace(item.Title) == false;
        }

        public bool IsIgnored(NotificationItem item)
        {
            return CanIgnore(item) && IndexOf(KeyOf(item.App), item.Title) >= 0;
        }

        /// <summary>이 알림과 같은 앱·제목을 무시한다. 새로 더했으면 true.</summary>
        public bool Add(NotificationItem item)
        {
            if (CanIgnore(item) == false || IndexOf(KeyOf(item.App), item.Title) >= 0)
            {
                return false;
            }

            if (_rules.Count >= MaxRules)
            {
                _rules.RemoveAt(0);
            }

            _rules.Add(new NotificationIgnoreRule { App = KeyOf(item.App), Title = item.Title.Trim() });
            Changed?.Invoke();
            return true;
        }

        /// <summary>이 알림과 같은 앱·제목 무시를 푼다. 풀었으면 true.</summary>
        public bool Remove(NotificationItem item)
        {
            if (CanIgnore(item) == false)
            {
                return false;
            }

            int index = IndexOf(KeyOf(item.App), item.Title);
            if (index < 0)
            {
                return false;
            }

            _rules.RemoveAt(index);
            Changed?.Invoke();
            return true;
        }

        public void Clear()
        {
            if (_rules.Count == 0)
            {
                return;
            }

            _rules.Clear();
            Changed?.Invoke();
        }

        /// <summary>규칙의 앱 키(기타·미분류는 같은 키).</summary>
        public static string KeyOf(NotificationApp app)
        {
            return NotificationApps.Get(app).Key;
        }

        #endregion

        #region Private Helpers

        private int IndexOf(string app, string title)
        {
            string trimmed = title != null ? title.Trim() : string.Empty;
            for (int i = 0; i < _rules.Count; i++)
            {
                if (string.Equals(_rules[i].App, app, StringComparison.OrdinalIgnoreCase) && string.Equals(_rules[i].Title, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        #endregion
    }
}
