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


        #endregion

        #region Fields

        private readonly NotificationInbox _inbox;
        private readonly Func<bool> _isAvailable;
        private readonly Func<bool> _isEnabled;
        private readonly DeferredActions _deferred = new DeferredActions();

        private readonly List<NotificationItem> _items = new List<NotificationItem>();
        //== 필터 칸: 전체 + 알림이 있는 메신저 + 기타. 알림이 오갈 때마다 Layout 에서 다시 만든다
        private readonly List<NotificationApp?> _filterApps = new List<NotificationApp?>();
        private readonly List<NotificationApp> _presentApps = new List<NotificationApp>();
        private string[] _filterLabels = new string[0];
        private int _filterLabelsVersion = -1;
        private NotificationApp? _filterApp;
        private bool _isDirty = true;
        private Vector2 _scroll;

        //== 진단: 누르면 결과 글을 목록 위에 보인다. 저장하지 않는다
        private Func<string> _diagnose;
        private string _diagnosis;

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

            if (_diagnosis != null)
            {
                GUILayout.BeginHorizontal(styles.SettingRow);
                GUILayout.Label(_diagnosis, styles.Label, GUILayout.ExpandWidth(true));
                if (UiControls.LayoutButton("×", styles.SecondaryButton, GUILayout.ExpandWidth(false)))
                {
                    _deferred.Add(() => _diagnosis = null);
                }

                GUILayout.EndHorizontal();
                GUILayout.Space(styles.Px(6f));
            }

            if (Event.current.type == EventType.Layout && _filterLabelsVersion != Texts.Version)
            {
                RebuildFilters();
            }

            GUILayout.BeginHorizontal();
            int current = Mathf.Max(0, _filterApps.IndexOf(_filterApp));
            int filter = GUILayout.Toolbar(current, _filterLabels, styles.Tab, GUILayout.Height(styles.Px(30f)));
            if (filter != current && filter >= 0 && filter < _filterApps.Count)
            {
                UiControls.RaiseClicked();
                NotificationApp? next = _filterApps[filter];
                _deferred.Add(() =>
                {
                    _filterApp = next;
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

            float rowHeight = styles.Px(34f);
            float badgeSize = styles.Px(22f);
            for (int i = 0; i < _items.Count; i++)
            {
                NotificationItem item = _items[i];
                NotificationApps.Info info = NotificationApps.Get(item.App);
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical(GUILayout.Width(badgeSize), GUILayout.Height(rowHeight));
                GUILayout.FlexibleSpace();
                UiBadge.Layout(badgeSize, info.Initial, info.BadgeColor, styles);
                GUILayout.FlexibleSpace();
                GUILayout.EndVertical();
                GUILayout.Space(styles.Px(6f));
                if (UiControls.LayoutButton(FormatRow(item), item.IsRead ? styles.Row : styles.SelectedRow, GUILayout.Height(rowHeight)))
                {
                    long id = item.Id;
                    _deferred.Add(() => _inbox.MarkRead(id));
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();
            GUILayout.Space(styles.Px(6f));

            GUILayout.BeginHorizontal();
            GUILayout.Label(Texts.Get("notification.hint"), styles.SmallLabel, GUILayout.ExpandWidth(true));
            if (_diagnose != null && UiControls.LayoutButton(Texts.Get("notification.diagnose"), styles.SecondaryButton, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(34f))))
            {
                _deferred.Add(() => _diagnosis = _diagnose());
            }

            if (UiControls.LayoutButton(Texts.Get("notification.mark_all_read"), styles.Button, GUILayout.ExpandWidth(false), GUILayout.Height(styles.Px(34f))))
            {
                _deferred.Add(MarkFilteredRead);
            }

            GUILayout.EndHorizontal();
        }

        /// <summary>'알림이 안 와요?' 진단 함수. null 이면 단추를 숨깁니다.</summary>
        public void SetDiagnosis(Func<string> diagnose)
        {
            _diagnose = diagnose;
        }

        /// <summary>알림 이름. 메뉴·말풍선에서도 같은 이름을 씁니다.</summary>
        public static string GetAppName(NotificationApp app)
        {
            return Texts.Get(NotificationApps.Get(app).NameKey);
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

            RebuildFilters();
            _isDirty = false;
        }

        //== 전체, 알림이 있는(또는 지금 고른) 메신저, 기타 순
        private void RebuildFilters()
        {
            _presentApps.Clear();
            IReadOnlyList<NotificationItem> all = _inbox.Items;
            bool hasEtc = false;
            for (int i = 0; i < all.Count; i++)
            {
                NotificationApp app = all[i].App;
                if (NotificationApps.IsMessenger(app))
                {
                    if (_presentApps.Contains(app) == false)
                    {
                        _presentApps.Add(app);
                    }
                }
                else
                {
                    hasEtc = true;
                }
            }

            _filterApps.Clear();
            _filterApps.Add(null);
            for (int i = 0; i < NotificationApps.All.Count; i++)
            {
                NotificationApp app = NotificationApps.All[i].App;
                if (_presentApps.Contains(app) || _filterApp == app)
                {
                    _filterApps.Add(app);
                }
            }

            if (hasEtc || _filterApp == NotificationApp.Etc)
            {
                _filterApps.Add(NotificationApp.Etc);
            }

            if (_filterLabels.Length != _filterApps.Count)
            {
                _filterLabels = new string[_filterApps.Count];
            }

            for (int i = 0; i < _filterApps.Count; i++)
            {
                _filterLabels[i] = _filterApps[i].HasValue ? GetAppName(_filterApps[i].Value) : Texts.Get("notification.filter.all");
            }

            _filterLabelsVersion = Texts.Version;
        }

        private bool Matches(NotificationApp app)
        {
            if (_filterApp.HasValue == false)
            {
                return true;
            }

            return _filterApp.Value == NotificationApp.Etc ? NotificationApps.IsMessenger(app) == false : app == _filterApp.Value;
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

        private static string FormatRow(NotificationItem item)
        {
            string mark = item.IsRead ? string.Empty : "● ";
            string text = string.IsNullOrEmpty(item.Body) ? item.Title : $"{item.Title} — {item.Body.Replace('\n', ' ')}";
            return $"{mark}{GetAppName(item.App)} · {DateTimeInput.FormatTime(item.ArrivedAt)}  {text}";
        }

        private void OnChanged(NotificationItem item)
        {
            _isDirty = true;
        }

        #endregion
    }
}
