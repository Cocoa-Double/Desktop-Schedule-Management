using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Notification;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Search;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 오늘·일정·할 일·메모를 한 창에서 보는 화면. 우클릭 메뉴나 단축키로 열고, 제목 띠를 끌어 옮깁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 프리팹 없이 IMGUI 로 그립니다. 모양은 UiStyles(하늘색 테마), 크기는 UiScale 배율을 따릅니다.
    /// 앱이 Bind 로 저장소와 타이머를 넘겨야 그립니다. 묶지 않은 탭은 "준비되지 않음"으로 보입니다.
    /// </para>
    /// <para>
    /// 창이 열린 동안 창 위에서만 클릭을 받도록 같은 오브젝트의 DashboardHitTester 가 판정합니다. 창 밖 클릭은 뒤의 바탕화면으로 갑니다.
    /// ESC 는 글을 입력하는 중이 아닐 때 창을 닫습니다. 창 위치는 다음 실행까지 기억합니다.
    /// </para>
    /// <para>
    /// 탭 줄은 [오늘][일정][할 일][메모] 넷입니다. 찾기와 메신저 알림은 제목 띠 오른쪽 단추([찾기], [알림 n])로, 집중은 오늘 탭의 집중 카드로 엽니다.
    /// 이 셋을 보는 동안에는 탭 줄에 고른 탭이 없고, 탭을 누르면 돌아갑니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class DashboardView : MonoBehaviour
    {
        #region Nested Types

        public enum Tab
        {
            Schedule = 0,
            Todo = 1,
            Memo = 2,
            Focus = 3,
            Notification = 4,
            Search = 5,
            Today = 6
        }

        #endregion

        #region Constants

        private const int WindowId = 0x5D5D;
        private const string PositionKeyX = "DesktopSchedule.Dashboard.X";
        private const string PositionKeyY = "DesktopSchedule.Dashboard.Y";
        private const string SizeKeyW = "DesktopSchedule.Dashboard.W";
        private const string SizeKeyH = "DesktopSchedule.Dashboard.H";

        //== 오른쪽 아래 모서리를 끌어 바꿀 수 있는 창 크기 범위(UI 크기 1배 기준)
        private static readonly Vector2 MinSize = new Vector2(420f, 460f);
        private const float GripSize = 18f;
        private const float TitleHeight = 34f;
        private const float Inset = 6f;

        //== 제목 띠 [알림 n] 에 보이는 가장 큰 수. 넘으면 '99+'
        private const int MaxTitleCount = 99;

        //== 우클릭 메뉴(-100)보다 아래, 다른 OnGUI 보다 위
        private const int GuiDepth = -50;

        //== 탭 줄에 보이는 탭과 글. 찾기·알림·집중은 제목 띠 단추와 오늘 탭에서 연다
        private static readonly Tab[] VisibleTabs = { Tab.Today, Tab.Schedule, Tab.Todo, Tab.Memo };
        private static readonly string[] TabKeys = { "dashboard.tab.day", "dashboard.tab.schedule", "dashboard.tab.todo", "dashboard.tab.memo" };

        #endregion

        #region Fields

        [Tooltip("글자 크기(UI 크기 1배 기준).")]
        [SerializeField]
        private int _fontSize = 14;

        [Tooltip("처음 창 크기(UI 크기 1배 기준, 픽셀). 오른쪽 아래 모서리를 끌어 바꾸면 그 크기를 기억합니다.")]
        [SerializeField]
        private Vector2 _size = new Vector2(500f, 580f);

        private UiStyles _styles;

        private bool _isOpen;
        private Tab _tab;
        private Rect _rect;
        private bool _hasRect;

        private TodayTab _todayTab;
        private ScheduleTab _scheduleTab;
        private TodoTab _todoTab;
        private MemoTab _memoTab;
        private SearchTab _searchTab;
        private FocusTab _focusTab;
        private NotificationTab _notificationTab;

        private readonly string[] _tabLabels = new string[TabKeys.Length];
        private int _tabLabelsVersion = -1;

        //== 제목 띠 단추([찾기], [알림 n])
        private GUIStyle _titleButton;
        private GUIStyle _titleButtonOn;
        private GUIStyle _titleButtonSource;

        private readonly DeferredActions _deferred = new DeferredActions();

        //== 크기 바꾸기(모서리 끌기)
        private bool _hasLoadedSize;
        private Vector2 _resizeStartMouse;
        private Vector2 _resizeStartSize;
        private GUIStyle _gripStyle;
        private GUIStyle _gripSource;

        #endregion

        #region Events

        /// <summary>메모 탭에서 내보내기를 눌렀습니다. 파일 쓰기는 앱(DashboardBinder)이 합니다.</summary>
        public event Action<IReadOnlyList<MemoEntry>, MemoExportFormat> MemoExportRequested;

        /// <summary>일정 편집의 [보내기]. 남에게 보낼 .ics 를 만들도록 App 이 받습니다.</summary>
        public event Action<ScheduleEntry> ScheduleSendRequested;

        /// <summary>창이 열리거나 닫혔습니다.</summary>
        public event Action<bool> OpenChanged;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _isOpen; }
        }

        #endregion

        #region Unity Events

        private void OnGUI()
        {
            if (_isOpen == false)
            {
                return;
            }

            GUI.depth = GuiDepth;
            _styles = UiStyles.Get(_fontSize);
            _styles.Begin();
            EnsureRect();

            Event current = Event.current;
            if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape && GUIUtility.keyboardControl == 0)
            {
                current.Use();
                Close();
                return;
            }

            _rect = GUI.Window(WindowId, _rect, DrawWindow, GUIContent.none, _styles.Window);
            _rect = UiScreen.ClampToScreen(_rect);
            UiIme.Sync();
        }

        private void OnDisable()
        {
            Close();
        }

        private void OnDestroy()
        {
            _scheduleTab?.Dispose();
            _todoTab?.Dispose();
            _memoTab?.Dispose();
            _searchTab?.Dispose();
            _notificationTab?.Dispose();
        }

        #endregion

        #region Public API

        /// <summary>저장소와 타이머를 묶습니다. 이미 묶었으면 새로 묶습니다. 넘기지 않은 것(null)의 탭은 비워 둡니다.</summary>
        /// <param name="stopFocus">집중 중지 함수(휴식 중이면 캐릭터를 깨움). null 이면 타이머의 Stop.</param>
        /// <param name="saveFocusSettings">집중 설정 저장 함수. null 이면 저장하지 않고 적용만.</param>
        /// <param name="notifications">모은 알림. null 이면 알림 탭을 비워 둡니다.</param>
        /// <param name="isNotificationAvailable">이 PC 에서 알림을 읽을 수 있는지.</param>
        /// <param name="isNotificationEnabled">설정에서 알림 수집을 켰는지.</param>
        /// <param name="alarmSounds">일정 편집의 알람 소리 고르기. null 이면 소리 줄을 숨깁니다.</param>
        public void Bind(IScheduleRepository schedules, ITodoRepository todos, IMemoRepository memos, FocusTimer focusTimer, Action stopFocus, Action<FocusSettings> saveFocusSettings,
            NotificationInbox notifications = null, Func<bool> isNotificationAvailable = null, Func<bool> isNotificationEnabled = null, IAlarmSounds alarmSounds = null)
        {
            _scheduleTab?.Dispose();
            _todoTab?.Dispose();
            _memoTab?.Dispose();
            _searchTab?.Dispose();
            _notificationTab?.Dispose();

            _scheduleTab = schedules != null ? new ScheduleTab(schedules, SystemClock.Default, alarmSounds, todos) : null;
            _todoTab = todos != null ? new TodoTab(todos, SystemClock.Default) : null;
            _memoTab = memos != null ? new MemoTab(memos) : null;
            _searchTab = new SearchTab(schedules, todos, memos, SystemClock.Default);
            if (_memoTab != null)
            {
                _memoTab.ExportRequested += (list, format) => MemoExportRequested?.Invoke(list, format);
            }

            if (_scheduleTab != null)
            {
                _scheduleTab.SendRequested += entry => ScheduleSendRequested?.Invoke(entry);
            }


            //== 할 일 ↔ 일정: 하루 목록의 할 일을 누르면 할 일 탭에서, 할 일의 '일정으로' 는 새 일정 입력으로
            if (_scheduleTab != null && _todoTab != null)
            {
                _scheduleTab.TodoOpened += OpenTodoById;
                _todoTab.ScheduleRequested += OpenScheduleFromTodo;
            }

            _searchTab.Opened += OpenSearchHit;
            _focusTab = focusTimer != null ? new FocusTab(focusTimer, stopFocus, saveFocusSettings) : null;
            _notificationTab = notifications != null ? new NotificationTab(notifications, isNotificationAvailable, isNotificationEnabled) : null;

            _todayTab = new TodayTab(schedules, todos, focusTimer, () => _notificationTab != null ? _notificationTab.UnreadCount : 0, SystemClock.Default);
            _todayTab.ScheduleOpened += (scheduleId, day) =>
            {
                _scheduleTab?.ShowEntry(scheduleId, day);
                Open(Tab.Schedule);
            };
            _todayTab.NewScheduleRequested += day =>
            {
                _scheduleTab?.BeginNewOn(day);
                Open(Tab.Schedule);
            };
            _todayTab.TodoOpened += todoId =>
            {
                _todoTab?.EditById(todoId);
                Open(Tab.Todo);
            };
            _todayTab.TodosOpened += () => Open(Tab.Todo);
            _todayTab.FocusOpened += () => Open(Tab.Focus);
            _todayTab.NotificationsOpened += () => Open(Tab.Notification);
        }

        /// <summary>할 일 탭의 'AI 정리'. null 이면 단추를 숨깁니다.</summary>
        public void SetTodoOrganizer(ITodoOrganizer organizer)
        {
            if (_todoTab != null)
            {
                _todoTab.Organizer = organizer;
            }
        }

        /// <summary>알림 탭의 '알림이 안 와요?' 진단. 결과 글을 돌려주는 함수.</summary>
        public void SetNotificationDiagnosis(Func<string> diagnose)
        {
            _notificationTab?.SetDiagnosis(diagnose);
        }

        /// <summary>알림 탭의 무시 단추(이 대화 무시·이 앱 알림 끄기). NotificationTab.SetIgnore 를 봅니다.</summary>
        public void SetNotificationIgnore(NotificationIgnoreList ignoreList, Action<NotificationItem> ignore, Action<NotificationApp> muteApp)
        {
            _notificationTab?.SetIgnore(ignoreList, ignore, muteApp);
        }

        /// <summary>알림 탭을 그 앱만 고른 채로 엽니다(null 이면 전체).</summary>
        public void OpenNotifications(NotificationApp? app)
        {
            _notificationTab?.SetFilter(app);
            Open(Tab.Notification);
        }

        public void Open(Tab tab)
        {
            _deferred.Add(() => _tab = tab);
            if (_isOpen)
            {
                return;
            }

            //== 열 때는 아직 OnGUI 밖이므로 바로 바꿔도 된다
            _tab = tab;
            _isOpen = true;
            OpenChanged?.Invoke(true);
            UiControls.Play(UiSound.Open);
        }

        /// <summary>새 일정 입력을 연 채로 창을 엽니다.</summary>
        public void OpenNewSchedule()
        {
            Open(Tab.Schedule);
            _scheduleTab?.BeginNew();
        }

        /// <summary>할 일 탭을 열고 입력 칸에 초점을 둡니다.</summary>
        public void OpenTodoInput()
        {
            Open(Tab.Todo);
            _todoTab?.FocusInput();
        }

        /// <summary>찾기 탭을 열고 검색 칸에 초점을 둡니다.</summary>
        public void OpenSearch()
        {
            Open(Tab.Search);
            _searchTab?.FocusInput();
        }

        /// <summary>새 메모 입력을 연 채로 창을 엽니다.</summary>
        public void OpenNewMemo()
        {
            Open(Tab.Memo);
            _memoTab?.BeginNew();
        }

        public void Toggle(Tab tab)
        {
            if (_isOpen && _tab == tab)
            {
                Close();
                return;
            }

            Open(tab);
        }

        public void Close()
        {
            if (_isOpen == false)
            {
                return;
            }

            _isOpen = false;
            _scheduleTab?.LeaveEditor();
            GUIUtility.keyboardControl = 0;
            UiIme.Disable();
            SavePosition();
            OpenChanged?.Invoke(false);
            UiControls.Play(UiSound.Close);
        }

        /// <summary>화면 좌표(왼쪽 아래 원점)가 열린 창 위인지. 클릭 통과 판정에 씁니다.</summary>
        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            if (_isOpen == false || _hasRect == false)
            {
                return false;
            }

            return UiScreen.Contains(_rect, screenPosition);
        }

        #endregion

        #region Private Helpers

        private void OpenTodoById(long id)
        {
            _todoTab.EditById(id);
            Open(Tab.Todo);
        }

        private void OpenScheduleFromTodo(TodoEntry todo)
        {
            _scheduleTab.BeginNewFrom(todo.OneLineText, todo.Due ?? SystemClock.Default.Now.Date, todo.DueTime);
            Open(Tab.Schedule);
        }

        //== 찾기 결과를 그 종류의 탭에서 연다. 찾기 탭 안에서 불리므로 탭 전환은 미룬다
        private void OpenSearchHit(SearchHit hit)
        {
            switch (hit.Kind)
            {
                case SearchKind.Schedule:
                    _scheduleTab?.ShowEntry(hit.Id, hit.Date ?? SystemClock.Default.Now);
                    Open(Tab.Schedule);
                    break;
                case SearchKind.Todo:
                    _todoTab?.EditById(hit.Id);
                    Open(Tab.Todo);
                    break;
                case SearchKind.Memo:
                    _memoTab?.SelectById(hit.Id);
                    Open(Tab.Memo);
                    break;
            }
        }

        private void DrawWindow(int id)
        {
            _deferred.RunOnLayout();
            UiStyles s = _styles;

            Rect titleRect = new Rect(s.Px(Inset), s.Px(Inset), _rect.width - s.Px(Inset * 2f), s.Px(TitleHeight));

            //== 제목 글은 오른쪽 단추([알림 n] [찾기]) 앞에서 자른다(글자 크기를 키운 좁은 창에서 단추 밑으로 겹쳤음)
            string notificationLabel = _notificationTab != null ? NotificationTitleLabel() : null;
            float titleButtonsLeft = MeasureTitleButtons(s, titleRect, notificationLabel);
            if (UiControls.TitleBar(titleRect, Texts.Get("app.title"), s, titleButtonsLeft))
            {
                _deferred.Add(Close);
            }

            DrawTitleButtons(s, titleRect, notificationLabel);

            GUILayout.BeginArea(new Rect(s.Px(14f), titleRect.yMax + s.Px(10f), _rect.width - s.Px(28f), _rect.height - titleRect.yMax - s.Px(22f)));
            bool isMouseDown = Event.current.type == EventType.MouseDown;
            Vector2 mouse = Event.current.mousePosition;
            int current = Array.IndexOf(VisibleTabs, _tab);
            int selected = GUILayout.Toolbar(current, GetTabLabels(), s.Tab, GUILayout.Height(s.Px(32f)));
            if (selected != current && selected >= 0)
            {
                UiControls.RaiseClicked();
                SwitchTab(VisibleTabs[selected]);
            }
            else if (_tab == Tab.Schedule && isMouseDown && Event.current.type == EventType.Used && GUILayoutUtility.GetLastRect().Contains(mouse))
            {
                //== 일정 탭을 다시 눌러도 편집을 닫고 보던 화면(달력·하루)으로
                _scheduleTab?.LeaveEditor();
            }

            GUILayout.Space(s.Px(8f));
            float contentWidth = _rect.width - s.Px(28f);

            switch (_tab)
            {
                case Tab.Schedule:
                    DrawOrPlaceholder(_scheduleTab != null, () => _scheduleTab.Draw(s, contentWidth));
                    break;
                case Tab.Todo:
                    DrawOrPlaceholder(_todoTab != null, () => _todoTab.Draw(s, contentWidth));
                    break;
                case Tab.Memo:
                    DrawOrPlaceholder(_memoTab != null, () => _memoTab.Draw(s, contentWidth));
                    break;
                case Tab.Focus:
                    DrawOrPlaceholder(_focusTab != null, () => _focusTab.Draw(s, contentWidth));
                    break;
                case Tab.Search:
                    DrawOrPlaceholder(_searchTab != null, () => _searchTab.Draw(s, contentWidth));
                    break;
                case Tab.Today:
                    DrawOrPlaceholder(_todayTab != null, () => _todayTab.Draw(s, contentWidth));
                    break;
                default:
                    DrawOrPlaceholder(_notificationTab != null, () => _notificationTab.Draw(s, contentWidth));
                    break;
            }

            GUILayout.EndArea();

            HandleResize(s);

            //== 제목 띠(오른쪽 단추들 제외)를 끌어 창을 옮긴다
            //== 기호에 커서를 올렸을 때의 설명(◢, +n, ↻ 등). 창 안 모든 것 위에 그린다
            UiTooltip.Draw(s, new Rect(0f, 0f, _rect.width, _rect.height));

            GUI.DragWindow(new Rect(0f, 0f, titleButtonsLeft, titleRect.yMax));
        }

        private string[] GetTabLabels()
        {
            if (_tabLabelsVersion != Texts.Version)
            {
                for (int i = 0; i < TabKeys.Length; i++)
                {
                    _tabLabels[i] = Texts.Get(TabKeys[i]);
                }

                _tabLabelsVersion = Texts.Version;
            }

            return _tabLabels;
        }

        private void SwitchTab(Tab next)
        {
            //== 일정 페이지를 떠나면 쓰던 일정은 임시 저장하고 편집을 닫는다
            if (_tab == Tab.Schedule && next != Tab.Schedule)
            {
                _scheduleTab?.LeaveEditor();
            }

            _deferred.Add(() => _tab = next);
        }

        //== 제목 띠 오른쪽 단추들([알림 n] [찾기])의 왼쪽 끝(끌기 영역·제목 글의 오른쪽 끝). DrawTitleButtons 와 같은 자리 계산
        private float MeasureTitleButtons(UiStyles s, Rect titleRect, string notificationLabel)
        {
            EnsureTitleButtonStyles(s);
            float gap = s.Px(4f);
            float x = titleRect.xMax - titleRect.height - gap;
            if (notificationLabel != null)
            {
                x -= UiControls.TextWidth(_tab == Tab.Notification ? _titleButtonOn : _titleButton, notificationLabel) + gap;
            }

            if (_searchTab != null)
            {
                x -= UiControls.TextWidth(_tab == Tab.Search ? _titleButtonOn : _titleButton, Texts.Get("dashboard.title.search"));
            }

            return x;
        }

        //== [알림] 또는 [알림 n]. 안 읽은 수가 많으면 99+ 로 줄여 단추가 끝없이 넓어지지 않게 한다
        private string NotificationTitleLabel()
        {
            int unread = _notificationTab.UnreadCount;
            if (unread <= 0)
            {
                return Texts.Get("dashboard.title.notifications");
            }

            return Texts.Format("dashboard.title.notifications_count", unread > MaxTitleCount ? MaxTitleCount.ToString(System.Globalization.CultureInfo.InvariantCulture) + "+" : unread.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        //== 제목 띠 오른쪽(닫기 왼쪽)에 [알림 n] [찾기]. notificationLabel 이 null 이면 알림 단추를 빼고 찾기를 오른쪽에 붙인다
        private void DrawTitleButtons(UiStyles s, Rect titleRect, string notificationLabel)
        {
            EnsureTitleButtonStyles(s);
            float h = titleRect.height - s.Px(8f);
            float y = titleRect.y + (titleRect.height - h) * 0.5f;
            float gap = s.Px(4f);
            float x = titleRect.xMax - titleRect.height - gap;

            if (notificationLabel != null)
            {
                string label = notificationLabel;
                GUIStyle style = _tab == Tab.Notification ? _titleButtonOn : _titleButton;
                float w = UiControls.TextWidth(style, label);
                x -= w;
                if (UiControls.Button(new Rect(x, y, w, h), label, style))
                {
                    SwitchTab(Tab.Notification);
                }

                x -= gap;
            }

            if (_searchTab != null)
            {
                string label = Texts.Get("dashboard.title.search");
                GUIStyle style = _tab == Tab.Search ? _titleButtonOn : _titleButton;
                float w = UiControls.TextWidth(style, label);
                x -= w;
                if (UiControls.Button(new Rect(x, y, w, h), label, style))
                {
                    SwitchTab(Tab.Search);
                    _searchTab.FocusInput();
                }
            }
        }

        private void EnsureTitleButtonStyles(UiStyles s)
        {
            if (_titleButtonSource == s.CloseButton)
            {
                return;
            }

            _titleButtonSource = s.CloseButton;
            _titleButton = new GUIStyle(s.CloseButton) { fontSize = s.FontSize, fontStyle = FontStyle.Normal, padding = new RectOffset(s.PxInt(10f), s.PxInt(10f), 0, 0) };
            _titleButtonOn = new GUIStyle(_titleButton) { fontStyle = FontStyle.Bold };
            _titleButtonOn.normal.background = _titleButton.hover.background;
        }

        private void DrawOrPlaceholder(bool isReady, Action draw)
        {
            if (isReady)
            {
                draw();
                return;
            }

            GUILayout.Label(Texts.Get("common.not_ready"), _styles.MutedLabel);
        }

        //== 오른쪽 아래 모서리(◢)를 끌어 창 크기를 바꾼다. 크기는 UI 크기 1배 기준으로 기억해 배율이 바뀌어도 비율이 맞다
        private void HandleResize(UiStyles s)
        {
            Rect grip = new Rect(_rect.width - s.Px(GripSize + 2f), _rect.height - s.Px(GripSize + 2f), s.Px(GripSize), s.Px(GripSize));
            int id = GUIUtility.GetControlID(FocusType.Passive);
            Event current = Event.current;
            switch (current.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (current.button == 0 && grip.Contains(current.mousePosition))
                    {
                        GUIUtility.hotControl = id;
                        _resizeStartMouse = GUIUtility.GUIToScreenPoint(current.mousePosition);
                        _resizeStartSize = _size;
                        current.Use();
                    }

                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        Vector2 delta = (GUIUtility.GUIToScreenPoint(current.mousePosition) - _resizeStartMouse) / Mathf.Max(0.01f, s.Scale);
                        _size = ClampSize(_resizeStartSize + delta, s.Scale);
                        current.Use();
                    }

                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = 0;
                        PlayerPrefs.SetFloat(SizeKeyW, _size.x);
                        PlayerPrefs.SetFloat(SizeKeyH, _size.y);
                        PlayerPrefs.Save();
                        current.Use();
                    }

                    break;
                case EventType.Repaint:
                    if (_gripSource != s.MutedLabel)
                    {
                        _gripSource = s.MutedLabel;
                        _gripStyle = new GUIStyle(s.MutedLabel) { alignment = TextAnchor.LowerRight, wordWrap = false, padding = new RectOffset(), margin = new RectOffset() };
                    }

                    _gripStyle.Draw(grip, UiControls.TempContent("◢"), false, false, false, false);
                    UiTooltip.Register(grip, Texts.Get("tooltip.resize"));
                    break;
            }
        }

        private static Vector2 ClampSize(Vector2 size, float scale)
        {
            float maxW = Screen.width / Mathf.Max(0.01f, scale);
            float maxH = Screen.height / Mathf.Max(0.01f, scale);
            return new Vector2(Mathf.Clamp(size.x, MinSize.x, Mathf.Max(MinSize.x, maxW)), Mathf.Clamp(size.y, MinSize.y, Mathf.Max(MinSize.y, maxH)));
        }

        //== 처음 열 때 저장된 위치, 없으면 화면 오른쪽 아래(작업 표시줄 위 여유). 배율이 바뀌면 크기만 바꾼다
        private void EnsureRect()
        {
            if (_hasLoadedSize == false)
            {
                _hasLoadedSize = true;
                _size = ClampSize(new Vector2(PlayerPrefs.GetFloat(SizeKeyW, _size.x), PlayerPrefs.GetFloat(SizeKeyH, _size.y)), _styles.Scale);
            }

            Vector2 size = _size * _styles.Scale;
            size.x = Mathf.Min(size.x, Screen.width);
            size.y = Mathf.Min(size.y, Screen.height);
            if (_hasRect)
            {
                _rect.size = size;
                return;
            }

            float defaultX = Screen.width - size.x - 40f;
            float defaultY = Screen.height - size.y - 120f;
            _rect = UiScreen.LoadRect(PositionKeyX, PositionKeyY, size, new Vector2(defaultX, defaultY));
            _hasRect = true;
        }

        private void SavePosition()
        {
            if (_hasRect == false)
            {
                return;
            }

            UiScreen.SavePosition(PositionKeyX, PositionKeyY, _rect.position);
        }

        #endregion
    }
}
