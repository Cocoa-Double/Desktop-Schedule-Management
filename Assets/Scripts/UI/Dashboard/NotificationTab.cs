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
    /// 줄 끝 […] 을 누르면 그 줄 아래에 [이 대화 무시]/[무시 풀기]·[이 앱 알림 끄기] 단추가 펼쳐집니다(SetIgnore 로 연결했을 때). 무시하는 대화의 알림은 앞에 표시를 붙입니다.
    /// </remarks>
    public sealed class NotificationTab
    {
        #region Constants

        //== 줄 위에 커서를 이만큼 두면 전체 내용을 펼친다(지나가기만 할 때 깜빡이지 않게)
        private const float HoverDelaySeconds = 0.35f;

        //== 아래 줄 안내 글이 단추 옆에 설 수 있는 가장 좁은 너비(UI 크기 1배 기준). 더 좁으면 안내 글을 위 줄로 올린다
        private const float FooterHintMinWidth = 120f;

        #endregion

        #region Fields

        private readonly NotificationInbox _inbox;
        private readonly Func<bool> _isAvailable;
        private readonly Func<bool> _isEnabled;
        private readonly DeferredActions _deferred = new DeferredActions();

        private readonly List<NotificationItem> _items = new List<NotificationItem>();

        //== 목록 줄 글. 목록을 다시 읽을 때마다 _listVersion 을 올려 캐시를 비운다
        private readonly RowTextCache _rowTexts = new RowTextCache();
        private int _listVersion;

        //== 필터 칸: 전체 + 알림이 있는 메신저 + 기타. 알림이 오갈 때마다 Layout 에서 다시 만든다
        private readonly List<NotificationApp?> _filterApps = new List<NotificationApp?>();
        private readonly List<NotificationApp> _presentApps = new List<NotificationApp>();
        private string[] _filterLabels = new string[0];
        private int _filterLabelsVersion = -1;
        private NotificationApp? _filterApp;
        private bool _isDirty = true;
        private Vector2 _scroll;

        //== 커서를 올려 둔 알림(전체 내용 펼치기)
        //== 마우스를 올렸을 때 보일 본문 길이
        private const int DetailMaxLines = 8;
        private const int DetailMaxChars = 320;

        private long _hoverId;
        private float _hoverSince;
        private GUIStyle _detailSource;
        private GUIStyle _detailBox;
        private GUIStyle _detailSmall;
        private GUIStyle _detailTitle;
        private GUIStyle _detailBody;

        //== 줄 모양: 배지 칸(목록 줄과 같은 바깥 여백), 아래 안내 글, 진단 상자·글. 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _layoutSource;
        private GUIStyle _badgeCell;
        private GUIStyle _footerHint;
        private GUIStyle _diagnosisBox;
        private GUIStyle _diagnosisText;
        private GUIStyle _squareButton;

        //== 진단: 누르면 결과 글을 목록 위에 보인다. 저장하지 않는다
        private Func<string> _diagnose;
        private string _diagnosis;

        //== 무시: 목록, 무시하기(지금 안 읽은 것도 읽음으로), 앱 끄기. 펼친 줄의 알림 Id(0 이면 없음)
        private NotificationIgnoreList _ignoreList;
        private Action<NotificationItem> _ignore;
        private Action<NotificationApp> _muteApp;
        private long _menuId;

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
            if (_ignoreList != null)
            {
                _ignoreList.Changed -= OnIgnoreChanged;
            }
        }

        /// <summary>
        /// 줄마다 […] 로 펼치는 무시 단추를 켭니다. ignore 는 무시 목록에 더하고 지금 안 읽은 같은 대화도 읽음으로, muteApp 은 그 앱 알림을 끕니다.
        /// </summary>
        public void SetIgnore(NotificationIgnoreList ignoreList, Action<NotificationItem> ignore, Action<NotificationApp> muteApp)
        {
            if (_ignoreList != null)
            {
                _ignoreList.Changed -= OnIgnoreChanged;
            }

            _ignoreList = ignoreList;
            _ignore = ignore;
            _muteApp = muteApp;
            if (_ignoreList != null)
            {
                _ignoreList.Changed += OnIgnoreChanged;
            }

            _isDirty = true;
        }

        /// <summary>앱 필터를 고릅니다(null 이면 전체, Etc 는 목록에 없는 앱). 머리 위 동그라미를 눌렀을 때 씁니다. OnGUI 밖에서 부릅니다.</summary>
        public void SetFilter(NotificationApp? app)
        {
            _filterApp = app;
            _menuId = 0;
            _isDirty = true;
            _scroll = Vector2.zero;
        }

        /// <summary>안 읽은 알림 수. 탭 이름에 붙입니다.</summary>
        public int UnreadCount
        {
            get { return _inbox.GetUnreadCount(); }
        }

        /// <param name="contentWidth">탭 안쪽 너비. 목록 줄을 이 너비에 맞춰 스크롤바에 가리지 않게 합니다.</param>
        public void Draw(UiStyles styles, float contentWidth)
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

            //== 스크롤 밖 줄(진단·필터·아래 단추)도 목록과 같은 너비로 그려 오른쪽 끝을 맞춘다
            EnsureLayoutStyles(styles);
            float listWidth = UiControls.ListWidth(contentWidth, styles);
            float controlHeight = styles.Px(34f);
            if (_diagnosis != null)
            {
                //== [진단 글(줄바꿈) | ×]. 한 줄이면 글이 × 가운데 높이에, 여러 줄이면 × 는 첫 줄 옆에 선다
                float closeSize = styles.Px(30f);
                float textWidth = Mathf.Max(styles.Px(80f), listWidth - _diagnosisBox.padding.horizontal - _diagnosisBox.margin.horizontal - closeSize - _squareButton.margin.horizontal - _diagnosisText.margin.horizontal);
                GUILayout.BeginHorizontal(_diagnosisBox, GUILayout.Width(listWidth - _diagnosisBox.margin.horizontal));
                UiControls.WrappedLabel(_diagnosis, _diagnosisText, textWidth, closeSize);
                GUILayout.FlexibleSpace();
                if (UiControls.LayoutButton("×", _squareButton, GUILayout.Width(closeSize), GUILayout.Height(closeSize)))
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

            //== 앱 필터는 탭이 아니라 칩(디자인 규칙: 탭은 화면 전환에만). 메신저가 많아 한 줄을 넘으면 다음 줄로 넘긴다
            GUILayout.BeginVertical(GUILayout.Width(listWidth));
            UiFlowRow flow = UiFlowRow.Begin(listWidth);
            int current = Mathf.Max(0, _filterApps.IndexOf(_filterApp));
            int filter = current;
            for (int i = 0; i < _filterLabels.Length && i < _filterApps.Count; i++)
            {
                if (flow.Button(_filterLabels[i], i == current ? styles.SelectedChip : styles.Chip, styles.Px(28f)))
                {
                    filter = i;
                }
            }

            flow.End();
            if (filter != current && filter >= 0 && filter < _filterApps.Count)
            {
                NotificationApp? next = _filterApps[filter];
                _deferred.Add(() =>
                {
                    _filterApp = next;
                    _isDirty = true;
                    _scroll = Vector2.zero;
                });
            }

            GUILayout.EndVertical();
            GUILayout.Space(styles.Px(6f));

            bool isRepaint = Event.current.type == EventType.Repaint;
            NotificationItem hovered = null;
            Rect hoveredRect = default;
            _scroll = UiControls.BeginVerticalScroll(_scroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(listWidth));
            if (_items.Count == 0)
            {
                GUILayout.Label(Texts.Get("notification.empty"), styles.MutedLabel);
                if (_diagnose != null)
                {
                    GUILayout.Label(Texts.Get("notification.empty_hint"), styles.SmallLabel);
                }
            }

            float rowHeight = styles.Px(34f);
            float badgeSize = styles.Px(22f);
            bool hasMenu = _ignoreList != null;

            //== 줄 글은 목록이 그대로면 같은 초 안에서는 지난번 것을 쓴다
            _rowTexts.Validate(_items.Count, _listVersion, (long)Time.unscaledTime);
            for (int i = 0; i < _items.Count; i++)
            {
                NotificationItem item = _items[i];
                NotificationApps.Info info = NotificationApps.Get(item.App);
                GUILayout.BeginHorizontal();
                //== 배지 칸은 목록 줄 단추와 같은 바깥 여백(위 3)을 두어 배지 가운데가 줄 글 가운데와 같은 높이에 선다
                GUILayout.BeginVertical(_badgeCell, GUILayout.Width(badgeSize), GUILayout.Height(rowHeight));
                GUILayout.FlexibleSpace();
                UiBadge.Layout(badgeSize, info.Initial, info.BadgeColor, styles);
                GUILayout.FlexibleSpace();
                GUILayout.EndVertical();
                GUILayout.Space(styles.Px(6f));
                if (_rowTexts.TryGet(i, out string row) == false)
                {
                    row = FormatRow(item);
                    _rowTexts.Set(i, row);
                }

                GUIStyle rowStyle = item.IsRead ? styles.Row : styles.SelectedRow;
                if (UiControls.LayoutButton(row, rowStyle, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(rowHeight)))
                {
                    long id = item.Id;
                    _deferred.Add(() => _inbox.MarkRead(id));
                }

                //== 한 줄에 다 안 보이는 알림만, 커서가 올라간 줄을 기억해 둔다(스크롤 밖에서 그 줄 아래에 펼침)
                if (isRepaint)
                {
                    Rect rect = GUILayoutUtility.GetLastRect();
                    if (rect.Contains(Event.current.mousePosition) && UiControls.TextWidth(rowStyle, row) > rect.width)
                    {
                        hovered = item;
                        hoveredRect = GUIUtility.GUIToScreenRect(rect);
                    }
                }

                //== […]: 그 줄 아래에 무시 단추를 펼치고 접는다
                if (hasMenu && UiControls.LayoutButton("…", _squareButton, GUILayout.Width(rowHeight), GUILayout.Height(rowHeight)))
                {
                    long id = item.Id;
                    _deferred.Add(() => _menuId = _menuId == id ? 0 : id);
                }

                GUILayout.EndHorizontal();
                if (hasMenu && _menuId == item.Id)
                {
                    DrawRowMenu(styles, item, listWidth, badgeSize);
                }
            }

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            if (isRepaint)
            {
                DrawHoverDetail(styles, hovered, hoveredRect, GUILayoutUtility.GetLastRect());
            }

            GUILayout.Space(styles.Px(6f));

            DrawFooter(styles, listWidth, controlHeight);
        }

        //== [안내 글 ··· 알림이 안 와요?][모두 읽음]. 안내 글은 단추와 같은 높이로 그려 단추 글과 한 줄에 서고, 단추 옆 남은 너비에서 줄을 바꾼다(높이는 글에 맞춤).
        //== 남은 너비가 너무 좁으면(긴 언어·좁은 창) 안내 글을 위 줄에 너비 전체로 두고 단추는 아래 줄 오른쪽에
        private void DrawFooter(UiStyles styles, float listWidth, float controlHeight)
        {
            string hint = Texts.Get("notification.hint");
            string diagnoseLabel = _diagnose != null ? Texts.Get("notification.diagnose") : null;
            string markLabel = Texts.Get("notification.mark_all_read");
            float buttons = UiControls.TextWidth(styles.Button, markLabel) + styles.Button.margin.horizontal;
            if (diagnoseLabel != null)
            {
                buttons += UiControls.TextWidth(styles.SecondaryButton, diagnoseLabel) + styles.SecondaryButton.margin.horizontal;
            }

            float hintWidth = listWidth - buttons - _footerHint.margin.horizontal;
            bool isHintBeside = hintWidth >= Mathf.Min(UiControls.TextWidth(_footerHint, hint), styles.Px(FooterHintMinWidth));
            if (isHintBeside == false)
            {
                UiControls.WrappedLabel(hint, _footerHint, listWidth - _footerHint.margin.horizontal);
            }

            GUILayout.BeginHorizontal(GUILayout.Width(listWidth));
            if (isHintBeside)
            {
                UiControls.WrappedLabel(hint, _footerHint, hintWidth, controlHeight);
            }
            else
            {
                GUILayout.FlexibleSpace();
            }

            if (diagnoseLabel != null && UiControls.LayoutButton(diagnoseLabel, styles.SecondaryButton, GUILayout.ExpandWidth(false), GUILayout.Height(controlHeight)))
            {
                _deferred.Add(() => _diagnosis = _diagnose());
            }

            if (UiControls.LayoutButton(markLabel, styles.Button, GUILayout.ExpandWidth(false), GUILayout.Height(controlHeight)))
            {
                _deferred.Add(MarkFilteredRead);
            }

            GUILayout.EndHorizontal();
        }

        //== 펼친 줄의 단추: [이 대화 무시]/[무시 풀기](제목이 있을 때) · [이 앱 알림 끄기]. 배지 칸만큼 들여 쓰고, 좁으면 다음 줄로 넘긴다
        private void DrawRowMenu(UiStyles styles, NotificationItem item, float listWidth, float indent)
        {
            float left = indent + styles.Px(6f);
            GUILayout.BeginHorizontal(GUILayout.Width(listWidth));
            GUILayout.Space(left);
            GUILayout.BeginVertical();
            UiFlowRow flow = UiFlowRow.Begin(listWidth - left);
            float height = styles.Px(28f);
            if (NotificationIgnoreList.CanIgnore(item))
            {
                bool isIgnored = _ignoreList.IsIgnored(item);
                if (flow.Button(Texts.Get(isIgnored ? "notification.unignore" : "notification.ignore"), styles.SmallButton, height))
                {
                    _deferred.Add(() =>
                    {
                        if (isIgnored)
                        {
                            _ignoreList.Remove(item);
                        }
                        else
                        {
                            _ignore?.Invoke(item);
                        }

                        _menuId = 0;
                    });
                }
            }

            if (_muteApp != null && flow.Button(Texts.Format("notification.mute_app", GetAppName(item.App)), styles.SmallButton, height))
            {
                NotificationApp app = item.App;
                _deferred.Add(() =>
                {
                    _muteApp(app);
                    _menuId = 0;
                });
            }

            flow.End();
            if (NotificationIgnoreList.CanIgnore(item) == false)
            {
                UiControls.WrappedLabel(Texts.Get("notification.ignore_untitled"), styles.SmallLabel, listWidth - left);
            }

            GUILayout.EndVertical();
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
            _listVersion++;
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

        //== 커서를 잠깐 올려 둔 알림의 전체 내용. 커서를 따라가지 않고 그 줄 바로 아래(공간이 없으면 위)에 고정해서 그린다
        private void DrawHoverDetail(UiStyles styles, NotificationItem hovered, Rect hoveredScreenRect, Rect listRect)
        {
            float now = Time.realtimeSinceStartup;
            if (hovered == null || listRect.Contains(Event.current.mousePosition) == false)
            {
                _hoverId = 0;
                return;
            }

            if (hovered.Id != _hoverId)
            {
                _hoverId = hovered.Id;
                _hoverSince = now;
                return;
            }

            if (now - _hoverSince < HoverDelaySeconds)
            {
                return;
            }

            EnsureDetailStyles(styles);
            Rect row = GUIUtility.ScreenToGUIRect(hoveredScreenRect);
            float padding = styles.Px(10f);
            float width = Mathf.Max(styles.Px(120f), row.width);
            string header = $"{GetAppName(hovered.App)} · {Texts.FormatDate(hovered.ArrivedAt, "format.memo_time")}";
            string title = string.IsNullOrEmpty(hovered.Title) ? "-" : hovered.Title;
            //== 긴 공지는 앞부분만. 전체는 메신저에서 본다
            string body = NotificationText.Excerpt(hovered.Body, DetailMaxLines, DetailMaxChars);
            float textWidth = width - padding * 2f;
            float headerHeight = UiControls.TextHeight(_detailSmall, header, textWidth);
            float titleHeight = UiControls.TextHeight(_detailTitle, title, textWidth);
            float bodyHeight = body.Length > 0 ? UiControls.TextHeight(_detailBody, body, textWidth) : 0f;
            float height = Mathf.Min(listRect.height, headerHeight + titleHeight + bodyHeight + padding * 2f + styles.Px(4f));

            float y = row.yMax + styles.Px(2f);
            if (y + height > listRect.yMax)
            {
                y = Mathf.Max(listRect.yMin, row.yMin - height - styles.Px(2f));
            }

            Rect box = new Rect(row.x, y, width, height);
            _detailBox.Draw(box, false, false, false, false);
            GUI.BeginClip(new Rect(box.x + padding, box.y + padding, textWidth, box.height - padding * 2f));
            float cursor = 0f;
            GUI.Label(new Rect(0f, cursor, textWidth, headerHeight), header, _detailSmall);
            cursor += headerHeight;
            GUI.Label(new Rect(0f, cursor, textWidth, titleHeight), title, _detailTitle);
            cursor += titleHeight + styles.Px(4f);
            if (bodyHeight > 0f)
            {
                GUI.Label(new Rect(0f, cursor, textWidth, bodyHeight), body, _detailBody);
            }

            GUI.EndClip();
        }

        private void EnsureDetailStyles(UiStyles styles)
        {
            if (_detailSource == styles.Label)
            {
                return;
            }

            _detailSource = styles.Label;
            _detailBox = new GUIStyle(styles.Window);
            _detailSmall = new GUIStyle(styles.SmallLabel) { wordWrap = true, margin = new RectOffset(), padding = new RectOffset() };
            _detailTitle = new GUIStyle(styles.StrongLabel) { wordWrap = true, margin = new RectOffset(), padding = new RectOffset() };
            _detailBody = new GUIStyle(styles.Label) { wordWrap = true, alignment = TextAnchor.UpperLeft, margin = new RectOffset(), padding = new RectOffset() };
        }

        private void EnsureLayoutStyles(UiStyles styles)
        {
            if (_layoutSource == styles.Row)
            {
                return;
            }

            _layoutSource = styles.Row;
            RectOffset rowMargin = styles.Row.margin;
            _badgeCell = new GUIStyle { margin = new RectOffset(0, 0, rowMargin.top, rowMargin.bottom) };
            RectOffset buttonMargin = styles.SecondaryButton.margin;
            _footerHint = new GUIStyle(styles.SmallLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true,
                margin = new RectOffset(buttonMargin.left, buttonMargin.right, buttonMargin.top, buttonMargin.bottom),
                padding = new RectOffset()
            };

            //== 진단 상자: 아래 목록 줄과 같은 좌우 바깥 여백, 안쪽 여백을 두어 글이 테두리에 붙지 않게
            _diagnosisBox = new GUIStyle(styles.SettingRow)
            {
                margin = new RectOffset(rowMargin.left, rowMargin.right, rowMargin.top, rowMargin.bottom),
                padding = new RectOffset(styles.PxInt(6f), styles.PxInt(4f), styles.PxInt(4f), styles.PxInt(4f))
            };
            _diagnosisText = new GUIStyle(styles.Label)
            {
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true,
                margin = new RectOffset(buttonMargin.left, buttonMargin.right, buttonMargin.top, buttonMargin.bottom),
                padding = new RectOffset()
            };
            _squareButton = new GUIStyle(styles.SecondaryButton) { padding = new RectOffset() };
        }

        private string FormatRow(NotificationItem item)
        {
            string mark = item.IsRead ? string.Empty : "● ";
            if (_ignoreList != null && _ignoreList.IsIgnored(item))
            {
                mark = Texts.Get("notification.ignored_mark") + " ";
            }

            string title = UiControls.OneLine(item.Title);
            string text = string.IsNullOrEmpty(item.Body) ? title : $"{title} — {UiControls.OneLine(item.Body)}";
            return $"{mark}{GetAppName(item.App)} · {DateTimeInput.FormatTime(item.ArrivedAt)}  {text}";
        }

        private void OnChanged(NotificationItem item)
        {
            _isDirty = true;
        }

        private void OnIgnoreChanged()
        {
            _isDirty = true;
        }

        #endregion
    }
}
