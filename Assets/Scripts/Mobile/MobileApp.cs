using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Google;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Quick;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Search;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Data;
using DesktopSchedule.Data.Google;
using DesktopSchedule.Data.Sync;
using DesktopSchedule.Mobile.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 모바일 앱을 조립합니다(컴포지션 루트). 일정·할 일·메모 저장소와 드라이브 동기화를 만들고, 아래 탭(하루·달력·할 일·메모장·찾기)과 일정·메모 고치기, 설정 화면을 그리고, 바뀌면 다시 그립니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 저장소는 데스크톱과 같은 JSON 저장소(앱 저장 공간 persistentDataPath)입니다. PC 내용은 드라이브 동기화(DriveSyncRunner)로 들어옵니다:
    /// 자동 동기화는 늘 켜 두고(로그인 전이면 '로그인 필요'만 남김) 앱을 다시 열 때 몇 초 뒤 맞춥니다. 처음 로그인은 설정의 [지금 동기화]로 합니다.
    /// </para>
    /// <para>
    /// 홈 위젯(MobileWidget)은 알림을 다시 예약할 때 함께 고치고, 앱 아이콘 바로가기(새 일정·새 할 일·새 메모, MobileShortcuts)로 열리면 그 화면을 엽니다.
    /// 일정 고치기의 [보내기]는 공유 시트로 .ics 를 보내고, 다른 앱에서 .ics 를 이 앱으로 열면 돌아올 때(포커스) 일정에 넣고 아래 알림으로 알립니다(안드로이드, MobileIcsShare).
    /// </para>
    /// <para>
    /// 자정을 넘기면(앱을 켜 둔 채이거나 다시 열었을 때) 오늘을 보고 있었다면 새 오늘로 옮깁니다. 화면은 세로로 고정합니다.
    /// 씬에는 아무것도 두지 않고 MobileBoot 가 이 컴포넌트를 만듭니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class MobileApp : MonoBehaviour
    {
        #region Constants

        private const float DateCheckSeconds = 5f;

        /// <summary>설정 창이 열려 있을 때 동기화 상태 글을 다시 읽는 간격.</summary>
        private const float StatusRefreshSeconds = 0.5f;

        /// <summary>옆으로 밀어 넘기기로 보는 최소 거리(인치)와 최대 시간.</summary>
        private const float SwipeInches = 0.45f;
        private const float SwipeMaxSeconds = 0.6f;

        /// <summary>손을 뗀 뒤 이만큼 지나면 화면을 30fps 로 그린다(배터리). 다시 만지면 바로 60fps.</summary>
        private const float IdleRenderSeconds = 2f;
        private const int IdleRenderInterval = 2;

        //== 연달아 바뀌어도(동기화로 여러 개) 한 번만 다시 예약하도록 잠깐 모은다
        private const float AlarmRescheduleDelay = 1f;

        //== 설정 화면의 알람 켜기(PlayerPrefs, 1 = 켜짐). 처음에는 둘 다 켜짐
        private const string AlarmEnabledKey = "mobile.alarm.enabled";
        private const string TodoAlarmEnabledKey = "mobile.alarm.todo";
        private const string UiSizeKey = "mobile.ui.size";
        private const string ThemeModeKey = "mobile.ui.theme";

        //== 화면 모드: 시스템 설정을 따름·밝게·어둡게
        private const int ThemeSystem = 0;
        private const int ThemeLight = 1;
        private const int ThemeDark = 2;

        /// <summary>글자 크기 설정(작게·보통·크게)의 화면 배율.</summary>
        private static readonly float[] UiScales = { 0.9f, 1f, 1.15f };

        //== 한 줄 입력으로 넣은 시간 일정의 알람(데스크톱 빠른 입력과 같음)
        private const int QuickAlarmMinutes = 10;

        private const int TabDay = 0;
        private const int TabMonth = 1;
        private const int TabTodo = 2;
        private const int TabMemo = 3;
        private const int TabSearch = 4;
        private const int TabCount = 5;

        #endregion

        #region Fields

        private IClock _clock;
        private JsonScheduleRepository _schedules;
        private JsonTodoRepository _todos;
        private JsonMemoRepository _memos;
        private readonly DayAgenda _agenda = new DayAgenda();
        private readonly DayAgenda _monthAgenda = new DayAgenda();
        private DateTime _monthSelected;
        private DayScreen _dayScreen;
        private SettingsScreen _settingsScreen;
        private MonthScreen _monthScreen;
        private TodoScreen _todoScreen;
        private MemoScreen _memoScreen;
        private SearchScreen _searchScreen;
        private MemoEditScreen _memoEditScreen;
        private readonly List<SearchHit> _hits = new List<SearchHit>();
        private ScheduleEditScreen _editScreen;
        private MobileToast _toast;
        private Canvas _canvas;
        private MobileTodoSheet _todoSheet;
        private TabBar _tabBar;
        private DateTime _month;
        private DriveSyncRunner _sync;
        private SyncPasswordStore _syncPasswords;
        private CancellationTokenSource _lifetime;
        private DateTime _day;
        private DateTime _today;
        private float _nextDateCheckAt;
        private bool _isDirty;
        private bool _scrollToTop = true;
        private readonly MobileAlarmNotifier _notifier = new MobileAlarmNotifier();
        private readonly MobileWidget _widget = new MobileWidget();
        private float _rescheduleAt = -1f;
        private float _nextStatusAt;
        private Vector2 _swipeStart;
        private float _swipeStartedAt;
        private bool _isSwipeTracking;
        private float _lastActiveAt;
        private bool _needsGlyphWarm = true;
        private readonly HashSet<char> _warmedGlyphs = new HashSet<char>();
        private readonly StringBuilder _glyphBuffer = new StringBuilder();

        #endregion

        #region Initialization

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;

            _clock = SystemClock.Default;
            _lifetime = new CancellationTokenSource();
            _schedules = new JsonScheduleRepository(_clock);
            _todos = new JsonTodoRepository(_clock);
            _memos = new JsonMemoRepository(_clock);
            _today = _clock.Now.Date;
            _day = _today;
            _month = new DateTime(_today.Year, _today.Month, 1);
            _monthSelected = _today;

            MobileTheme.SetDark(ResolveDark());
            EnsureCamera();
            MobileUi.EnsureEventSystem();
            _syncPasswords = new SyncPasswordStore();
            BuildUi();
            _sync = new DriveSyncRunner(_schedules, _todos, _memos, _clock, _lifetime.Token, CreateSyncService);
            _sync.SetEnabled(true, false);
            SelectTab(TabDay);

            _schedules.Changed += MarkDirty;
            Font.textureRebuilt += OnFontTextureRebuilt;
            _todos.Changed += MarkDirty;
            _memos.Changed += MarkDirty;
            Texts.Changed += OnTextsChanged;
            _isDirty = true;
            _rescheduleAt = 0f;
            MobileShortcuts.Apply();

            //== PC 설정의 QR(설정 링크)로 앱이 열리면 구글 클라이언트 ID 를 받는다. 꺼져 있다가 링크로 켜지면 absoluteURL 로 들어온다
            Application.deepLinkActivated += OnDeepLink;
            if (string.IsNullOrEmpty(Application.absoluteURL) == false)
            {
                OnDeepLink(Application.absoluteURL);
            }

            Log.Info("[Mobile] 앱을 시작했다.");
        }

        /// <summary>
        /// 화면(Canvas 와 모든 화면·판)을 만듭니다. 처음 시작할 때와, 밝게·어둡게가 바뀌어 새 색으로 다시 칠할 때(RebuildUi) 부릅니다.
        /// </summary>
        private void BuildUi()
        {
            ApplyLanguageFonts();
            Canvas canvas = MobileUi.CreateCanvas("MobileCanvas");
            DontDestroyOnLoad(canvas.gameObject);
            _canvas = canvas;
            MobileUi.CreateSafeAreaBleed(canvas.transform);
            MobileUi.SetUiScale(UiScales[UiSizeIndex]);
            RectTransform safe = MobileUi.CreateRect("SafeArea", canvas.transform);
            MobileUi.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            //== 탭 화면은 아래 탭 줄 위를 채우고, 고치기·설정 화면은 탭 줄까지 덮는다
            RectTransform pages = MobileUi.CreateRect("Pages", safe);
            MobileUi.Stretch(pages);
            pages.offsetMin = new Vector2(0f, MobileTheme.TabBarHeight);
            _tabBar = new TabBar(safe, TabCount);
            _tabBar.Selected += OnTabTapped;
            _tabBar.SetIcon(TabDay, MobileIcon.Day);
            _tabBar.SetIcon(TabMonth, MobileIcon.Month);
            _tabBar.SetIcon(TabTodo, MobileIcon.Todo);
            _tabBar.SetIcon(TabMemo, MobileIcon.Memo);
            _tabBar.SetIcon(TabSearch, MobileIcon.Search);

            _dayScreen = new DayScreen(pages);
            _dayScreen.DayMoved += OnDayMoved;
            _dayScreen.TodayRequested += OnTodayRequested;
            _dayScreen.TodoToggled += OnTodoToggled;
            _dayScreen.TodoOpened += OnTodoOpened;
            _dayScreen.SettingsRequested += OpenSettings;
            _dayScreen.ScheduleOpened += OnScheduleOpened;
            _dayScreen.NewScheduleRequested += OnNewSchedule;
            _dayScreen.QuickSubmitted += OnQuickSubmitted;

            _monthScreen = new MonthScreen(pages);
            _monthScreen.MonthMoved += OnMonthMoved;
            _monthScreen.TodayRequested += OnMonthTodayRequested;
            _monthScreen.SettingsRequested += OpenSettings;
            _monthScreen.DaySelected += OnMonthDaySelected;
            _monthScreen.ScheduleOpened += OnScheduleOpened;
            _monthScreen.NewScheduleRequested += day => _editScreen.Open(null, day);

            _todoScreen = new TodoScreen(pages);
            _todoScreen.TodoToggled += OnTodoToggled;
            _todoScreen.TodoOpened += OnTodoOpened;
            _todoScreen.AddRequested += OnTodoAdded;
            _todoScreen.ArchiveRequested += OnArchiveDone;

            _memoScreen = new MemoScreen(pages);
            _memoScreen.MemoOpened += OnMemoOpened;
            _memoScreen.NewMemoRequested += OnNewMemo;
            _memoScreen.QueryChanged += OnQueryChanged;

            _searchScreen = new SearchScreen(pages);
            _searchScreen.HitOpened += OnHitOpened;
            _searchScreen.QueryChanged += OnQueryChanged;

            _editScreen = new ScheduleEditScreen(safe);
            _editScreen.SaveRequested += OnScheduleSaved;
            _editScreen.DeleteRequested += OnScheduleDeleted;
            if (MobileIcsShare.IsSupported)
            {
                _editScreen.SendRequested += OnScheduleSend;
            }

            _memoEditScreen = new MemoEditScreen(safe);
            _memoEditScreen.SaveRequested += OnMemoSaved;
            _memoEditScreen.DeleteRequested += OnMemoDeleted;

            _settingsScreen = new SettingsScreen(safe);
            _settingsScreen.BackRequested += CloseSettings;
            _settingsScreen.SyncRequested += OnSyncRequested;
            _settingsScreen.LoginCancelRequested += OnLoginCancelRequested;
            _settingsScreen.PasswordChanged += OnSyncPasswordChanged;
            _settingsScreen.ClientIdChanged += OnClientIdChanged;
            _settingsScreen.AlarmEnabledChanged += OnAlarmEnabledChanged;
            _settingsScreen.TodoAlarmEnabledChanged += OnTodoAlarmEnabledChanged;
            _settingsScreen.NotificationSettingsRequested += OnNotificationSettingsRequested;
            _settingsScreen.LanguageSelected += OnLanguageSelected;
            _settingsScreen.SizeSelected += OnUiSizeSelected;
            _settingsScreen.ThemeSelected += OnThemeSelected;

            _todoSheet = new MobileTodoSheet(safe);
            _todoSheet.SaveRequested += OnTodoSaved;
            _todoSheet.DeleteRequested += OnTodoDeleted;
            _toast = new MobileToast(safe);
        }

        /// <summary>
        /// 밝게·어둡게가 바뀌면 화면을 모두 지우고 새 색으로 다시 만듭니다. 보던 탭·날짜·고른 달과 설정 창은 그대로 돌려 놓습니다(데이터는 그대로).
        /// </summary>
        private void RebuildUi()
        {
            int tab = _tabBar.SelectedIndex;
            bool wasSettingsOpen = _settingsScreen.IsOpen;
            _canvas.gameObject.SetActive(false);
            Destroy(_canvas.gameObject);
            MobileSheet.ForgetAll();
            BuildUi();
            Camera main = Camera.main;
            if (main != null)
            {
                main.backgroundColor = MobileTheme.Panel;
            }

            SelectTab(tab);
            if (wasSettingsOpen)
            {
                OpenSettings();
            }

            ResetGlyphWarm();
            _isDirty = true;
        }

        //== 화면 모드(시스템·밝게·어둡게)에 따라 어두운 색을 쓸지
        private static bool ResolveDark()
        {
            switch (ThemeModeIndex)
            {
                case ThemeLight:
                    return false;
                case ThemeDark:
                    return true;
                default:
                    return MobileSystemSettings.IsSystemDark();
            }
        }

        //== 지금 정한 모드로 색이 바뀌어야 하면 화면을 다시 만든다(설정을 바꿨거나, 시스템 모드에서 휴대폰 다크 모드가 바뀌었을 때)
        private void ApplyThemeIfChanged()
        {
            bool isDark = ResolveDark();
            if (isDark == MobileTheme.IsDark)
            {
                return;
            }

            MobileTheme.SetDark(isDark);
            RebuildUi();
        }

        private void OnThemeSelected(int index)
        {
            SavePref(ThemeModeKey, index);
            ApplyThemeIfChanged();
        }

        private static int ThemeModeIndex
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(ThemeModeKey, ThemeSystem), ThemeSystem, ThemeDark); }
        }

        private void OnDestroy()
        {
            if (_schedules != null)
            {
                _schedules.Changed -= MarkDirty;
                Font.textureRebuilt -= OnFontTextureRebuilt;
            }

            if (_todos != null)
            {
                _todos.Changed -= MarkDirty;
            }

            if (_memos != null)
            {
                _memos.Changed -= MarkDirty;
            }

            Texts.Changed -= OnTextsChanged;
            Application.deepLinkActivated -= OnDeepLink;
            if (_lifetime != null)
            {
                _lifetime.Cancel();
                _lifetime.Dispose();
                _lifetime = null;
            }

            _sync?.Dispose();
            _sync = null;
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            if (Time.unscaledTime >= _nextDateCheckAt)
            {
                _nextDateCheckAt = Time.unscaledTime + DateCheckSeconds;
                CheckDateRollover();
                //== 시스템 설정을 따를 때는 휴대폰 다크 모드가 바뀌었는지도 본다
                if (ThemeModeIndex == ThemeSystem)
                {
                    ApplyThemeIfChanged();
                }
            }

            _sync?.Tick(Time.unscaledTime);
            _toast?.Tick(Time.unscaledTime);
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                HandleBack();
            }

            TrackSwipe();
            MobileSheet.TickAll(Time.unscaledTime);
            UpdateRenderRate();

            //== 상태 글은 0.5초마다(매 프레임 글을 만들면 쓰레기가 쌓인다)
            if (_settingsScreen.IsOpen && Time.unscaledTime >= _nextStatusAt)
            {
                _nextStatusAt = Time.unscaledTime + StatusRefreshSeconds;
                _settingsScreen.SetLoginWaiting(DeepLinkAuthReceiver.IsWaiting);
                _settingsScreen.SetStatus(DescribeSync());
            }

            if (_isDirty)
            {
                _isDirty = false;
                Refresh();
            }

            if (_rescheduleAt >= 0f && Time.unscaledTime >= _rescheduleAt)
            {
                RescheduleAlarms();
            }
        }

        //== 다시 열었을 때 날짜가 바뀌었을 수 있다
        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && _settingsScreen != null)
            {
                ApplyThemeIfChanged();
                HandleShortcut();
                ImportIncomingIcs();
                CheckDateRollover();
                _sync?.SyncSoon();
                RequestReschedule();
            }
        }

        //== 내려갈 때 바로 예약해 둔다(바뀐 뒤 모으는 중이었어도 놓치지 않게)
        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused && _schedules != null)
            {
                RescheduleAlarms();
            }
        }

        #endregion

        #region Private Helpers

        //== 보이는 탭만 다시 그린다(다른 탭은 고를 때 그림)
        private void Refresh()
        {
            WarmGlyphs();
            _tabBar.SetLabel(TabDay, Texts.Get("dashboard.tab.day"));
            _tabBar.SetLabel(TabMonth, Texts.Get("schedule.view.month"));
            _tabBar.SetLabel(TabTodo, Texts.Get("dashboard.tab.todo"));
            _tabBar.SetLabel(TabMemo, Texts.Get("dashboard.tab.memo"));
            _tabBar.SetLabel(TabSearch, Texts.Get("dashboard.tab.search"));
            switch (_tabBar.SelectedIndex)
            {
                case TabMemo:
                    _memoScreen.Show(_memos.Search(_memoScreen.Query), _memos.GetAll().Count > 0);
                    break;
                case TabSearch:
                    GlobalSearch.Run(_searchScreen.Query, _schedules.GetAll(), _todos.GetAll(), _memos.GetAll(), _clock.Now, _hits);
                    _searchScreen.Show(_hits);
                    break;
                case TabMonth:
                    _monthAgenda.Build(_schedules.GetAll(), _todos.GetAll(), _monthSelected, _clock.Now.Date);
                    _monthScreen.Show(_month, _monthSelected, _clock.Now.Date, _schedules.GetAll(), _monthAgenda);
                    break;
                case TabTodo:
                    _todoScreen.Show(_todos.GetAll());
                    break;
                default:
                    _agenda.Build(_schedules.GetAll(), _todos.GetAll(), _day, _clock.Now.Date);
                    _dayScreen.Show(_agenda, _scrollToTop);
                    _scrollToTop = false;
                    break;
            }
        }

        private void SelectTab(int index)
        {
            _tabBar.Select(index);
            _dayScreen.IsVisible = index == TabDay;
            _monthScreen.IsVisible = index == TabMonth;
            _todoScreen.IsVisible = index == TabTodo;
            _memoScreen.IsVisible = index == TabMemo;
            _searchScreen.IsVisible = index == TabSearch;
            _isDirty = true;
        }

        //== 지금 탭을 한 번 더 누르면: 하루·달력은 오늘로, 할 일·메모는 맨 위로
        private void OnTabTapped(int index)
        {
            if (index != _tabBar.SelectedIndex)
            {
                SelectTab(index);
                return;
            }

            switch (index)
            {
                case TabDay:
                    OnTodayRequested();
                    break;
                case TabMonth:
                    OnMonthTodayRequested();
                    break;
                case TabTodo:
                    _todoScreen.ScrollToTop();
                    break;
                case TabMemo:
                    _memoScreen.ScrollToTop();
                    break;
            }
        }

        private void OnMonthTodayRequested()
        {
            DateTime today = _clock.Now.Date;
            _month = new DateTime(today.Year, today.Month, 1);
            _monthSelected = today;
            _isDirty = true;
        }

        /// <summary>
        /// 하루·달력 화면을 옆으로 밀면 다음·이전 날(달)로 넘깁니다. 머리줄·입력 줄·탭 줄에서 시작한 손짓, 판이나 고치기 화면이 떠 있을 때는 넘기지 않습니다.
        /// 목록의 줄을 밀어도 끌기가 시작되면 그 줄의 누름은 취소되므로 줄이 열리지 않습니다.
        /// </summary>
        private void TrackSwipe()
        {
            if (Input.touchCount != 1)
            {
                _isSwipeTracking = false;
                return;
            }

            Touch touch = Input.GetTouch(0);
            switch (touch.phase)
            {
                case TouchPhase.Began:
                    _swipeStart = touch.position;
                    _swipeStartedAt = Time.unscaledTime;
                    _isSwipeTracking = CanSwipeFrom(touch.position);
                    break;
                case TouchPhase.Ended:
                    if (_isSwipeTracking == false)
                    {
                        break;
                    }

                    _isSwipeTracking = false;
                    Vector2 delta = touch.position - _swipeStart;
                    float minDistance = Screen.dpi > 0f ? Screen.dpi * SwipeInches : Screen.width * 0.15f;
                    bool isHorizontal = Mathf.Abs(delta.x) >= minDistance && Mathf.Abs(delta.x) > Mathf.Abs(delta.y) * 2f;
                    if (isHorizontal && Time.unscaledTime - _swipeStartedAt <= SwipeMaxSeconds)
                    {
                        int step = delta.x < 0f ? 1 : -1;
                        if (_tabBar.SelectedIndex == TabDay)
                        {
                            OnDayMoved(step);
                        }
                        else
                        {
                            OnMonthMoved(step);
                        }
                    }

                    break;
                case TouchPhase.Canceled:
                    _isSwipeTracking = false;
                    break;
            }
        }

        /// <summary>
        /// 만지는 동안과 그 뒤 잠깐은 매 프레임 그리고, 가만히 있으면 두 프레임에 한 번 그립니다(Update 는 그대로 60번 돌아 시각·알림은 늦지 않음).
        /// 키보드가 떠 있거나 판이 올라오는 중에도 매 프레임 그립니다.
        /// </summary>
        private void UpdateRenderRate()
        {
            float now = Time.unscaledTime;
            if (Input.touchCount > 0 || Input.anyKey || Input.GetMouseButton(0) || TouchScreenKeyboard.visible || _isDirty)
            {
                _lastActiveAt = now;
            }

            int interval = now - _lastActiveAt < IdleRenderSeconds ? 1 : IdleRenderInterval;
            if (OnDemandRendering.renderFrameInterval != interval)
            {
                OnDemandRendering.renderFrameInterval = interval;
            }
        }

        private bool CanSwipeFrom(Vector2 position)
        {
            int tab = _tabBar.SelectedIndex;
            if ((tab != TabDay && tab != TabMonth) || MobileSheet.IsAnyOpen || _editScreen.IsOpen || _memoEditScreen.IsOpen || _settingsScreen.IsOpen)
            {
                return false;
            }

            float scale = MobileUi.RootCanvas != null ? MobileUi.RootCanvas.scaleFactor : 1f;
            Rect safe = Screen.safeArea;
            float bottom = safe.yMin + (MobileTheme.TabBarHeight + (tab == TabDay ? MobileTheme.InputBarHeight : 0f)) * scale;
            float top = safe.yMax - MobileTheme.HeaderHeight * scale;
            return position.y > bottom && position.y < top;
        }

        //== 달을 옮기면 그 달에 오늘이 있으면 오늘, 없으면 1일을 고른다
        private void OnMonthMoved(int months)
        {
            _month = _month.AddMonths(months);
            DateTime today = _clock.Now.Date;
            _monthSelected = today.Year == _month.Year && today.Month == _month.Month ? today : _month;
            _isDirty = true;
        }

        //== 고른 날의 일정을 아래 목록에 보인다. 다른 달 날짜를 누르면 그 달로 옮긴다
        private void OnMonthDaySelected(DateTime day)
        {
            _monthSelected = day.Date;
            _month = new DateTime(day.Year, day.Month, 1);
            _isDirty = true;
        }

        private void OnScheduleOpened(long id, DateTime startAt)
        {
            if (_schedules.TryGet(id, out ScheduleEntry entry))
            {
                _editScreen.Open(entry, startAt.Date);
            }
        }

        private void OnNewSchedule()
        {
            _editScreen.Open(null, _day);
        }

        private void OnScheduleSaved(ScheduleEntry entry)
        {
            FinishSave(_editScreen, _schedules.Upsert(entry) > 0, "schedule.error.save");
        }

        private void OnScheduleDeleted(long id)
        {
            _schedules.Remove(id);
            FinishDelete(_editScreen);
        }

        //== 저장소가 받았으면 고치기 화면을 닫고 '저장했어요', 거절했으면 화면의 단추 줄 위에 오류
        private void FinishSave(MobileEditScreen screen, bool isSaved, string errorKey)
        {
            if (isSaved == false)
            {
                screen.ShowError(Texts.Get(errorKey));
                return;
            }

            screen.Close();
            _toast.Show(Texts.Get("mobile.toast.saved"));
        }

        private void FinishDelete(MobileEditScreen screen)
        {
            screen.Close();
            _toast.Show(Texts.Get("mobile.toast.deleted"));
        }

        //== 메모장·찾기의 검색 줄이 바뀌면 그 목록만 다시 그린다(검색 줄은 그대로 둠)
        private void OnQueryChanged(string text)
        {
            _isDirty = true;
        }

        private void OnMemoOpened(long id)
        {
            if (_memos.TryGet(id, out MemoEntry memo))
            {
                _memoEditScreen.Open(memo);
            }
        }

        private void OnNewMemo()
        {
            _memoEditScreen.Open(null);
        }

        private void OnMemoSaved(MemoEntry memo)
        {
            FinishSave(_memoEditScreen, _memos.Upsert(memo) > 0, "memo.error.save");
        }

        private void OnMemoDeleted(long id)
        {
            _memos.Remove(id);
            FinishDelete(_memoEditScreen);
        }

        //== 찾기 결과를 누르면 그 종류의 화면으로: 일정은 고치기, 할 일은 할 일 탭(휴대폰엔 할 일 고치기 화면이 없음), 메모는 고치기
        private void OnHitOpened(SearchHit hit)
        {
            switch (hit.Kind)
            {
                case SearchKind.Schedule:
                    OnScheduleOpened(hit.Id, hit.Date ?? _clock.Now.Date);
                    break;
                case SearchKind.Todo:
                    OnTodoOpened(hit.Id);
                    break;
                case SearchKind.Memo:
                    OnMemoOpened(hit.Id);
                    break;
            }
        }

        //== 저장된 일정을 남에게 보낼 .ics(메모·알람 없음)로 만들어 공유 시트를 연다
        private void OnScheduleSend(long id)
        {
            if (_schedules.TryGet(id, out ScheduleEntry entry) == false)
            {
                return;
            }

            ScheduleEntry[] entries = { entry };
            DateTime now = _clock.Now;
            string text = IcsCalendar.Export(entries, now, true);
            if (MobileIcsShare.Share(ScheduleIcsService.SharingFileName(entries, now), text, Texts.Get("mobile.ics.chooser")) == false)
            {
                _toast.Show(Texts.Get("mobile.ics.share_failed"));
            }
        }

        //== 카톡·메일·파일 앱에서 .ics 를 이 앱으로 열었으면 일정에 넣는다(이 앱이 보낸 같은 일정은 고침)
        private void ImportIncomingIcs()
        {
            string text = MobileIcsShare.TakeIncoming();
            if (text == null)
            {
                return;
            }

            if (ScheduleIcsService.TryImportText(text, "shared", _schedules, out ScheduleIcsService.ImportSummary summary) == false)
            {
                _toast.Show(Texts.Get("mobile.ics.failed"));
                return;
            }

            string message;
            if (summary.Added == 0 && summary.Updated == 0)
            {
                message = Texts.Get(summary.Duplicates > 0 ? "mobile.ics.nothing_new" : "mobile.ics.empty");
            }
            else
            {
                message = Texts.Format("mobile.ics.imported", summary.Added);
                if (summary.Updated > 0)
                {
                    message += " " + Texts.Format("mobile.ics.updated", summary.Updated);
                }
            }

            _toast.Show(message);
        }

        //== 날짜·시각이 있으면 일정(시간 일정은 10분 전 알람), 아니면 그날 할 일("할일" 로 시작해도 할 일)
        private void OnQuickSubmitted(string text)
        {
            DateTime now = _clock.Now;
            QuickEntry parsed = QuickEntryParser.Parse(text, now);
            if (parsed.IsSchedule)
            {
                ScheduleEntry schedule = new ScheduleEntry
                {
                    Title = parsed.Title,
                    StartAt = parsed.StartAt,
                    EndAt = parsed.EndAt,
                    IsAllDay = parsed.IsAllDay,
                    Repeat = parsed.Repeat,
                    AlarmMinutesBefore = parsed.IsAllDay ? -1 : QuickAlarmMinutes
                };
                if (_schedules.Upsert(schedule) > 0 && schedule.StartAt.Date != _day)
                {
                    //== 다른 날 일정이면 그날로 옮겨 넣은 것을 보여 준다
                    _day = schedule.StartAt.Date;
                    _scrollToTop = true;
                }

                return;
            }

            DateTime? due = _day == now.Date ? (DateTime?)null : _day;
            _todos.Upsert(TodoInput.CreateOne(parsed.IsTodo ? parsed.TodoText : text, now, due));
        }

        private void OnTodoAdded(string text)
        {
            _todos.Upsert(TodoInput.CreateOne(text, _clock.Now, null));
        }

        private void OnArchiveDone()
        {
            int count = _todos.ArchiveDone();
            if (count > 0)
            {
                _toast.Show(Texts.Format("mobile.toast.archived", count));
            }
        }

        private void MarkDirty()
        {
            _isDirty = true;
            _needsGlyphWarm = true;
            RequestReschedule();
        }

        private void RequestReschedule()
        {
            if (_rescheduleAt < 0f)
            {
                _rescheduleAt = Time.unscaledTime + AlarmRescheduleDelay;
            }
        }

        private void RescheduleAlarms()
        {
            _rescheduleAt = -1f;
            try
            {
                _notifier.Reschedule(_schedules.GetAll(), _todos.GetAll(), _clock.Now, IsAlarmEnabled, IsTodoAlarmEnabled);
            }
            catch (Exception e)
            {
                Log.Warning($"[Mobile] 알림을 예약하지 못했다: {e.Message}");
            }

            //== 홈 위젯도 같은 때(내용·언어가 바뀔 때, 열 때, 내릴 때) 고친다
            try
            {
                _widget.Publish(_schedules.GetAll(), _todos.GetAll(), _clock.Now.Date);
            }
            catch (Exception e)
            {
                Log.Warning($"[Mobile] 위젯 글을 만들지 못했다: {e.Message}");
            }
        }

        //== 앱 아이콘 바로가기로 열렸으면 그 화면을 연다
        private void HandleShortcut()
        {
            string action = MobileShortcuts.TakeAction();
            if (action == null)
            {
                return;
            }

            _editScreen.Close();
            _memoEditScreen.Close();
            switch (action)
            {
                case MobileShortcuts.NewSchedule:
                    SelectTab(TabDay);
                    _editScreen.Open(null, _day);
                    break;
                case MobileShortcuts.NewTodo:
                    SelectTab(TabTodo);
                    _todoScreen.FocusInput();
                    break;
                case MobileShortcuts.NewMemo:
                    SelectTab(TabMemo);
                    _memoEditScreen.Open(null);
                    break;
            }
        }

        private void CheckDateRollover()
        {
            DateTime today = _clock.Now.Date;
            if (today == _today)
            {
                return;
            }

            if (_day == _today)
            {
                _day = today;
                _scrollToTop = true;
            }

            _today = today;
            _isDirty = true;
        }

        private void OnDayMoved(int days)
        {
            _day = _day.AddDays(days);
            _scrollToTop = true;
            _isDirty = true;
        }

        private void OnTodayRequested()
        {
            _day = _clock.Now.Date;
            _scrollToTop = true;
            _isDirty = true;
        }

        private void OnTodoOpened(long id)
        {
            if (_todos.TryGet(id, out TodoEntry todo))
            {
                _todoSheet.Open(todo);
            }
        }

        private void OnTodoSaved(TodoEntry todo)
        {
            if (_todos.Upsert(todo) <= 0)
            {
                _toast.Show(Texts.Get("todo.error.save"));
                return;
            }

            _toast.Show(Texts.Get("mobile.toast.saved"));
        }

        private void OnTodoDeleted(long id)
        {
            _todos.Remove(id);
            _toast.Show(Texts.Get("mobile.toast.deleted"));
        }

        private void OnTodoToggled(long id)
        {
            if (_todos.TryGet(id, out TodoEntry todo) == false)
            {
                return;
            }

            TodoEntry copy = todo.Clone();
            copy.IsDone = todo.IsDone == false;
            _todos.Upsert(copy);
        }

        private void OnTextsChanged()
        {
            ApplyLanguageFonts();
            ResetGlyphWarm();
            _isDirty = true;
            RequestReschedule();
            MobileShortcuts.Apply();
            if (_settingsScreen.IsOpen)
            {
                _settingsScreen.Rebuild();
            }
        }

        private static int UiSizeIndex
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(UiSizeKey, 1), 0, UiScales.Length - 1); }
        }

        //== 화면 배율이 바뀌면 글이 다른 픽셀 크기로 그려지므로 글자판을 다시 채운다
        private void OnUiSizeSelected(int index)
        {
            SavePref(UiSizeKey, index);
            MobileUi.SetUiScale(UiScales[UiSizeIndex]);
            ResetGlyphWarm();
            _isDirty = true;
        }

        private static bool IsAlarmEnabled
        {
            get { return PlayerPrefs.GetInt(AlarmEnabledKey, 1) != 0; }
        }

        private static bool IsTodoAlarmEnabled
        {
            get { return PlayerPrefs.GetInt(TodoAlarmEnabledKey, 1) != 0; }
        }

        private void OnAlarmEnabledChanged(bool isEnabled)
        {
            SavePref(AlarmEnabledKey, isEnabled ? 1 : 0);
            RequestReschedule();
        }

        private void OnTodoAlarmEnabledChanged(bool isEnabled)
        {
            SavePref(TodoAlarmEnabledKey, isEnabled ? 1 : 0);
            RequestReschedule();
        }

        private void OnNotificationSettingsRequested()
        {
            if (MobileSystemSettings.OpenNotificationSettings() == false)
            {
                _toast.Show(Texts.Get("mobile.settings.notification_system.failed"));
            }
        }

        //== 바뀐 언어는 Texts 변경 알림(OnTextsChanged)으로 화면에 퍼진다
        private void OnLanguageSelected(string code)
        {
            MobileLocalization localization = GetComponent<MobileLocalization>();
            if (localization != null)
            {
                localization.SetLanguage(code);
            }
        }

        private void OpenSettings()
        {
            MobileLocalization localization = GetComponent<MobileLocalization>();
            _settingsScreen.SetAlarmOptions(IsAlarmEnabled, IsTodoAlarmEnabled);
            _settingsScreen.SetSizeIndex(UiSizeIndex);
            _settingsScreen.SetThemeIndex(ThemeModeIndex);
            _settingsScreen.SetLanguages(localization != null ? localization.AvailableCodes : null, Texts.LanguageCode);
            _settingsScreen.SetPassword(_syncPasswords.GetPassword());
            _settingsScreen.SetClientId(MobileGoogleClient.UserClientId, MobileGoogleClient.HasBuiltInClient);
            _settingsScreen.SetLoginWaiting(DeepLinkAuthReceiver.IsWaiting);
            _settingsScreen.SetStatus(DescribeSync());
            _settingsScreen.Open();
        }

        /// <summary>
        /// 안드로이드 뒤로 가기. 위에 뜬 것부터 닫습니다: 고르기 판 → 일정·메모 고치기 → 설정 → (하루 탭이 아니면) 하루 탭 → 앱을 뒤로 보냄.
        /// 고치기 화면은 머리줄 ◀ 와 같이 바꾼 것이 있으면 저장하지 않고 나갈지 묻습니다.
        /// </summary>
        private void HandleBack()
        {
            if (MobileSheet.CloseTopmost())
            {
                return;
            }

            if (_editScreen.IsOpen)
            {
                _editScreen.RequestClose();
                return;
            }

            if (_memoEditScreen.IsOpen)
            {
                _memoEditScreen.RequestClose();
                return;
            }

            if (_settingsScreen.IsOpen)
            {
                CloseSettings();
                return;
            }

            if (_tabBar.SelectedIndex != TabDay)
            {
                SelectTab(TabDay);
                return;
            }

            MobileSystemSettings.MoveToBack();
        }

        /// <summary>
        /// 저장된 일정·할 일·메모 글의 처음 보는 글자를 글꼴 글자판에 미리 넣습니다. 화면을 만드는 중에 글자판이 커지면 화면 글이 모두 한 번 깜빡이므로 그보다 먼저 합니다.
        /// </summary>
        private void WarmGlyphs()
        {
            if (_needsGlyphWarm == false)
            {
                return;
            }

            _needsGlyphWarm = false;
            _glyphBuffer.Clear();
            IReadOnlyList<ScheduleEntry> schedules = _schedules.GetAll();
            for (int i = 0; i < schedules.Count; i++)
            {
                CollectGlyphs(schedules[i].Title);
                CollectGlyphs(schedules[i].Location);
            }

            IReadOnlyList<TodoEntry> todos = _todos.GetAll();
            for (int i = 0; i < todos.Count; i++)
            {
                CollectGlyphs(todos[i].Text);
            }

            IReadOnlyList<MemoEntry> memos = _memos.GetAll();
            for (int i = 0; i < memos.Count; i++)
            {
                CollectGlyphs(memos[i].Text);
            }

            if (_glyphBuffer.Length > 0)
            {
                MobileUi.WarmGlyphs(_glyphBuffer.ToString());
            }
        }

        //== 글자판을 다시 만들었으면 미리 넣은 글자가 빠졌을 수 있으니 다음에 다시 넣는다
        private void OnFontTextureRebuilt(Font font)
        {
            if (font != MobileUi.Font && font != MobileUi.BoldFont)
            {
                return;
            }

            Log.Info($"[Mobile] 글꼴 글자판을 다시 만들었다: {font.name}");
            ResetGlyphWarm();
        }

        private void CollectGlyphs(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c) == false && char.IsSurrogate(c) == false && _warmedGlyphs.Add(c))
                {
                    _glyphBuffer.Append(c);
                }
            }
        }

        //== 미리 넣은 글자를 잊고 다음 Refresh 에 다시 넣는다(언어·글자 크기·글자판이 바뀌었을 때)
        private void ResetGlyphWarm()
        {
            _warmedGlyphs.Clear();
            _needsGlyphWarm = true;
        }

        //== 지금 언어의 글꼴을 새로 만드는 글에 쓴다
        private static void ApplyLanguageFonts()
        {
            MobileUi.Font = MobileTheme.GetFont(Texts.LanguageCode);
            MobileUi.BoldFont = MobileTheme.GetBoldFont(Texts.LanguageCode);
        }

        //== 설정 값을 바로 저장한다(앱이 꺼져도 남게)
        private static void SavePref(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }

        private void CloseSettings()
        {
            _settingsScreen.Close();
        }

        //== 로그인이 없으면 브라우저로 구글 로그인부터 한다
        private void OnSyncRequested()
        {
            _sync.SyncNow();
        }

        private void OnLoginCancelRequested()
        {
            DeepLinkAuthReceiver.CancelWaiting();
            _toast.Show(Texts.Get("mobile.sync.login_canceled"));
        }

        //== 데스크톱과 같은 값이어야 서로 읽힌다. 바꾸면 30초 뒤 새 비밀번호로 다시 올린다
        private void OnSyncPasswordChanged(string password)
        {
            _syncPasswords.SetPassword(password);
            _sync.OnSyncPasswordChanged();
        }

        //== 데스크톱 문구 중 PC 파일(google_client.json)을 말하는 것은 휴대폰 문구로 바꾼다
        private string DescribeSync()
        {
            if (DeepLinkAuthReceiver.IsWaiting)
            {
                return Texts.Get("mobile.sync.waiting_login");
            }

            string status = _sync.DescribeStatus();
            if (status == Texts.Get("sync.status.no_client"))
            {
                return Texts.Get("mobile.sync.no_client");
            }

            return status == Texts.Get("sync.status.login_failed") ? Texts.Get("mobile.sync.login_failed") : status;
        }

        private void OnDeepLink(string url)
        {
            if (GoogleClientSetup.TryParseSetupLink(url, out _))
            {
                ApplyClientId(url);
            }
        }

        private void OnClientIdChanged(string text)
        {
            ApplyClientId(text);
        }

        //== 클라이언트 ID(또는 설정 링크·JSON)를 저장한다. 바뀌면 예전 클라이언트의 로그인을 지우고 다음 동기화 때 새 클라이언트로 다시 만든다
        private void ApplyClientId(string text)
        {
            string previous = MobileGoogleClient.UserClientId;
            if (MobileGoogleClient.TrySaveUserClientId(text, out string clientId) == false)
            {
                _toast.Show(Texts.Get("mobile.google_client.invalid"));
                return;
            }

            if (previous != clientId)
            {
                GoogleSignIn.Forget();
                _sync.ResetService();
                _toast.Show(Texts.Get(clientId != null ? "mobile.google_client.saved" : "mobile.google_client.cleared"));
                Log.Info(clientId != null ? "[Google] 휴대폰 구글 클라이언트 ID 를 넣었다." : "[Google] 휴대폰 구글 클라이언트 ID 를 지웠다.");
            }

            if (_settingsScreen != null && _settingsScreen.IsOpen)
            {
                _settingsScreen.SetClientId(MobileGoogleClient.UserClientId, MobileGoogleClient.HasBuiltInClient);
            }
        }

        private DriveSyncService CreateSyncService()
        {
            if (MobileGoogleClient.TryCreate(out GoogleClientSecrets secrets, out Func<IAuthRedirectReceiver> receiverFactory) == false)
            {
                return null;
            }

            return new DriveSyncService(_schedules, _todos, _memos, secrets, _clock, receiverFactory);
        }

        //== 오버레이 Canvas 만 있으면 화면 밖이 지워지지 않으므로 배경색 카메라를 둔다
        private static void EnsureCamera()
        {
            if (Camera.main != null)
            {
                return;
            }

            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            Camera camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = MobileTheme.Panel;
            camera.orthographic = true;
            camera.cullingMask = 0;
            DontDestroyOnLoad(go);
        }

        #endregion
    }
}
