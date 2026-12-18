using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Notification;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 알림 탭. 모은 알림(슬랙·카카오톡·기타)을 최신순으로 보여 주고, 누르면 읽음, 모두 읽음을 할 수 있습니다.
    /// </summary>
    /// <remarks>
    /// 받은 편지함(NotificationInbox)을 그대로 읽습니다. 수집과 읽음 동기화는 앱이 하고, 목록은 받은 편지함이 바뀌었을 때 Layout 에서만 다시 읽습니다.
    /// 안 읽은 알림은 앞에 ● 을 붙입니다. 수집을 못 하거나 꺼져 있으면 그 이유를 보여 줍니다.
    /// </remarks>
    public sealed class NotificationTab
    {
        #region Constants

        private static readonly string[] FilterKeys = { "notification.filter.all", "notification.app.slack", "notification.app.kakaotalk", "notification.app.etc" };

        #endregion

        #region Fields

        private readonly NotificationInbox _inbox;
        private readonly Func<bool> _isAvailable;
        private readonly Func<bool> _isEnabled;
        private readonly DeferredActions _deferred = new DeferredActions();

        private readonly List<NotificationItem> _items = new List<NotificationItem>();
        private readonly string[] _filterLabels = new string[FilterKeys.Length];
        private int _filterLabelsVersion = -1;
        private int _filter;
        private bool _isDirty = true;
        private Vector2 _scroll;

        #endregion

        #region Initialization

        /// <param name="inbox">받은 편지함.</param>
        /// <param name="isAvailable">이 PC 에서 알림을 읽을 수 있는지.</param>
        /// <param name="isEnabled">설정에서 수집을 켰는지.</param>
        public NotificationTab(NotificationInbox inbox, Func<bool> isAvailable, Func<bool> isEnabled)
        {
            _inbox = inbox ?? throw new ArgumentNullException(nameof(inbox));
            _isAvailable = isAvailable;
            _isEnabled = isEnabled;
            _inbox.NotificationAdded += OnChanged;
            _inbox.NotificationRead += OnChanged;
            _inbox.NotificationRemoved += OnChanged;
        }

        #endregion

        #region Public API

        public void Dispose()
        {
            _inbox.NotificationAdded -= OnChanged;
            _inbox.NotificationRead -= OnChanged;
            _inbox.NotificationRemoved -= OnChanged;
        }

        /// <summary>안 읽은 알림 수. 탭 이름에 붙입니다.</summary>
        public int UnreadCount
        {
            get { return _inbox.GetUnreadCount(); }
        }

        public void Draw(UiStyles styles)
        {
            _deferred.RunOnLayout();
            if (_isDirty && Event.current.type == EventType.Layout)
            {
                Reload();
            }

            if (_isEnabled != null && _isEnabled() == false)
            {
                GUILayout.Label(Texts.Get("notification.disabled"), styles.MutedLabel);
                return;
            }

            if (_isAvailable != null && _isAvailable() == false)
            {
                GUILayout.Label(Texts.Get("notification.unavailable"), styles.MutedLabel);
                return;
            }

            GUILayout.BeginHorizontal();
            int filter = GUILayout.Toolbar(_filter, GetFilterLabels(), styles.Tab, GUILayout.Height(styles.Px(30f)));
            if (filter != _filter)
            {
                UiControls.RaiseClicked();
                _deferred.Add(() =>
                {
                    _filter = filter;
                    _isDirty = true;
                    _scroll = Vector2.zero;
                });
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(styles.Px(6f));

            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            if (_items.Count == 0)
            {
                GUILayout.Label(Texts.Get("notification.empty"), styles.MutedLabel);
            }

            for (int i = 0; i < _items.Count; i++)
            {
                NotificationItem item = _items[i];
                if (UiControls.LayoutButton(FormatRow(item), item.IsRead ? styles.Row : styles.SelectedRow, GUILayout.Height(styles.Px(34f))))
                {
                    long id = item.Id;
                    _deferred.Add(() => _inbox.MarkRead(id));
                }
            }

            GUILayout.EndScrollView();
            GUILayout.Space(styles.Px(6f));

            GUILayout.BeginHorizontal();
            GUILayout.Label(Texts.Get("notification.hint"), styles.SmallLabel, GUILayout.ExpandWidth(true));
            if (UiControls.LayoutButton(Texts.Get("notification.mark_all_read"), styles.Button, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(34f))))
            {
                _deferred.Add(MarkFilteredRead);
            }

            GUILayout.EndHorizontal();
        }

        /// <summary>알림 이름. 메뉴·말풍선에서도 같은 이름을 씁니다.</summary>
        public static string GetAppName(NotificationApp app)
        {
            switch (app)
            {
                case NotificationApp.Slack:
                    return Texts.Get("notification.app.slack");
                case NotificationApp.KakaoTalk:
                    return Texts.Get("notification.app.kakaotalk");
                default:
                    return Texts.Get("notification.app.etc");
            }
        }

        #endregion

        #region Private Helpers

        private void Reload()
        {
            _items.Clear();
            IReadOnlyList<NotificationItem> all = _inbox.Items;
            for (int i = 0; i < all.Count; i++)
            {
                if (Matches(all[i].App))
                {
                    _items.Add(all[i]);
                }
            }

            _isDirty = false;
        }

        private bool Matches(NotificationApp app)
        {
            switch (_filter)
            {
                case 1:
                    return app == NotificationApp.Slack;
                case 2:
                    return app == NotificationApp.KakaoTalk;
                case 3:
                    return app != NotificationApp.Slack && app != NotificationApp.KakaoTalk;
                default:
                    return true;
            }
        }

        private void MarkFilteredRead()
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].IsRead == false)
                {
                    _inbox.MarkRead(_items[i].Id);
                }
            }
        }

        private string[] GetFilterLabels()
        {
            if (_filterLabelsVersion != Texts.Version)
            {
                for (int i = 0; i < FilterKeys.Length; i++)
                {
                    _filterLabels[i] = Texts.Get(FilterKeys[i]);
                }

                _filterLabelsVersion = Texts.Version;
            }

            return _filterLabels;
        }

        private static string FormatRow(NotificationItem item)
        {
            string mark = item.IsRead ? string.Empty : "● ";
            string text = string.IsNullOrEmpty(item.Body) ? item.Title : $"{item.Title} — {item.Body.Replace('\n', ' ')}";
            return $"{mark}[{GetAppName(item.App)}] {DateTimeInput.FormatTime(item.ArrivedAt)}  {text}";
        }

        private void OnChanged(NotificationItem item)
        {
            _isDirty = true;
        }

        #endregion
    }
}
