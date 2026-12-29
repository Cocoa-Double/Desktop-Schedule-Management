using System;
using System.Collections.Generic;
using System.IO;
using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.Core.Notification;
using DesktopSchedule.Platform.Windows;
using DesktopSchedule.UI.Bubble;
using DesktopSchedule.UI.Dashboard;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// Windows 알림 센터에서 메시지 알림(슬랙·카카오톡·기타)을 모아 캐릭터와 말풍선으로 알립니다. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 몇 초마다 WpnDatabaseNotificationSource 로 새 알림을 가져와 NotificationInbox 에 넣고, 알림 센터에서 사라진 것은 읽음으로 바꿉니다(SyncRead).
    /// 새 알림이 오면 캐릭터가 notify 를 재생하고 말풍선(보낸 사람·내용 또는 개수)을 띄웁니다. 안 읽은 알림이 남아 있으면 정한 간격마다 notify_poke 로 재촉합니다.
    /// </para>
    /// <para>
    /// 켠 직후 처음 가져온 알림(이미 알림 센터에 있던 것)은 하나씩 알리지 않고 "자리 비운 사이 n개"로 한 번만 알립니다.
    /// 설정에서 고르지 않은 앱의 알림은 목록에는 남기되 바로 읽음으로 두어, 알리거나 재촉하지 않습니다.
    /// 집중 중 조용히를 켜면 집중 단계 동안은 모아 두었다가, 집중이 끝날 때 한 번에 알립니다.
    /// </para>
    /// <para>
    /// 카카오톡처럼 Windows 알림 대신 자체 팝업·작업 표시줄 깜빡임으로 알리는 메신저는 창 신호(WindowSignalWatcher)로 받습니다.
    /// 어느 신호를 어느 메신저로 볼지는 MessengerSignalRules(데이터 폴더의 messenger_signals.json 으로 덮어쓸 수 있음)가 정하고,
    /// WindowSignalTracker 가 같은 메시지의 Windows 알림과 겹치지 않게 '새 메시지' 알림으로 바꿉니다. 그 메신저 창을 앞으로 가져오면 그 알림들은 읽음이 됩니다.
    /// 메신저가 업데이트되어 안 잡히면 docs/MESSENGER_SIGNALS.md 를 따릅니다.
    /// </para>
    /// <para>
    /// 사용자가 '이 대화 무시'로 고른 알림(NotificationIgnoreList, 앱 + 제목)은 꺼 둔 앱처럼 목록에만 읽음으로 남깁니다. 목록은 설정이 저장하고 불러옵니다.
    /// 안 읽은 알림이 있는 앱은 캐릭터 머리 위 동그라미(BubblePresenter.HeadBadges)로 띄웁니다. 누르면 그 앱만 고른 알림 탭, 오른쪽 단추는 그 앱 모두 읽음입니다.
    /// 발표·방해 금지 중과 수집을 끈 동안은 동그라미를 감춥니다.
    /// </para>
    /// <para>
    /// 앱 아이콘은 이 PC 에 설치된 앱에서 받습니다(AppIconCache, 알림의 앱 식별자 또는 켜져 있는 실행 파일). 저장소에 로고 파일을 넣지 않습니다.
    /// 알림을 보냈거나 이 앱과 함께 켜진 적이 있는 메신저만 '본 앱'(SeenApps)으로 두어 설정 줄을 보입니다. 30초마다 아직 못 본 메신저의 실행 파일 이름(NotificationApps.ProcessNames)이 켜져 있는지만 봅니다.
    /// 본 앱은 앱 키만 설정에 남기고, 언제·얼마나 켜졌는지는 남기지 않습니다(사용 기록을 남기지 않는 원칙).
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class NotificationController : MonoBehaviour
    {
        #region Constants

        //== 같은 알림 묶음을 재촉하는 최대 횟수
        private const int MaxPokes = 2;

        //== 아직 못 본 메신저가 켜져 있는지 보는 간격(초)
        private const float ProcessScanSeconds = 30f;

        #endregion

        #region Constants

        //== 읽음 표시 저장 키와, 읽음이 바뀐 뒤 몰아서 저장할 간격
        private const string ReadSaveKey = "notification_read";
        private const float ReadSaveDelaySeconds = 2f;

        private const float BubbleSeconds = 8f;

        //== 진단을 누르면 메신저 창 신호를 기록하는 시간과 파일(데이터 폴더)
        private const int SignalCaptureSeconds = 60;
        private const string SignalCaptureFileName = "messenger_signals.txt";
        private const int BodyMaxLength = 80;

        #endregion

        #region Fields

        [Tooltip("알림 저장소를 읽는 간격(초).")]
        [Min(1f)]
        [SerializeField]
        private float _pollSeconds = 3f;

        [SerializeField]
        private BubblePresenter _bubbles;

        [Tooltip("알림 반응을 재생할 캐릭터.")]
        [SerializeField]
        private CharacterDirector _director;

        [Tooltip("집중 중 조용히에 쓰는 타이머.")]
        [SerializeField]
        private FocusController _focus;

        [Tooltip("말풍선을 누르면 알림 탭을 엽니다.")]
        [SerializeField]
        private DashboardBinder _dashboard;

        [Tooltip("알림 소리를 낼 곳. 비우면 소리 없음.")]
        [SerializeField]
        private AppAudio _audio;

        private WpnDatabaseNotificationSource _source;
        private NotificationInbox _inbox;

        //== 자체 알림을 쓰는 메신저의 창 신호
        private WindowSignalWatcher _signalWatcher;
        private readonly WindowSignalTracker _signalTracker = new WindowSignalTracker();
        private List<MessengerSignalRule> _signalRules;
        private readonly List<string> _signalRuleErrors = new List<string>();
        private readonly List<WindowSignal> _signalBuffer = new List<WindowSignal>();
        private readonly List<NotificationItem> _signalItems = new List<NotificationItem>();
        private readonly List<NotificationItem> _readBuffer = new List<NotificationItem>();

        private bool _isEnabled = true;
        private bool _isPaused;
        private bool _isSlackWatched = true;
        private bool _isKakaoTalkWatched = true;
        private bool _isEtcWatched;

        //== 슬랙·카카오톡 말고 끈 메신저. 처음에는 모두 켬
        private readonly HashSet<NotificationApp> _mutedApps = new HashSet<NotificationApp>();
        private float _pokeMinutes = 10f;

        //== 켠 뒤(또는 다시 켠 뒤) 첫 수집인지. 이미 있던 알림을 하나씩 알리지 않는다
        private bool _isCatchingUp = true;
        private float _nextPollTime;
        private float _nextPokeTime = float.MaxValue;

        //== 읽음이 바뀌어 저장할 것이 있는지, 언제 저장할지
        private bool _isReadDirty;
        private float _readSaveTime;
        private int _quietCount;

        //== 새 알림 뒤로 재촉한 횟수. MaxPokes 에 닿으면 새 알림이 올 때까지 재촉하지 않는다
        private int _pokesSinceArrival;

        //== 지난 확인 때 발표·방해 금지 중이었는지(끝나는 순간을 잡는다)
        private bool _wasSystemQuiet;

        private readonly List<NotificationItem> _arrived = new List<NotificationItem>();

        //== 사용자가 고른 무시할 알림(앱 + 제목). 설정이 불러오고 저장한다(Awake 전에 설정이 넣을 수 있게 바로 만든다)
        private readonly NotificationIgnoreList _ignoreList = new NotificationIgnoreList();

        //== 머리 위 동그라미. 안 읽은 수가 바뀌면 다음 Update 에서 한 번만 다시 센다
        private NotificationHeadBadgesView _headBadges;
        private readonly List<HeadBadge> _headBadgeBuffer = new List<HeadBadge>();
        private bool _isHeadBadgesDirty = true;

        //== 설치된 앱에서 받은 아이콘, 알림을 보냈거나 함께 켜진 적 있는 메신저(기타 포함)
        private readonly AppIconCache _icons = new AppIconCache();
        private readonly HashSet<NotificationApp> _seenApps = new HashSet<NotificationApp>();
        private float _nextProcessScanTime;

        #endregion

        #region Events

        /// <summary>안 읽은 알림 수가 바뀌었을 수 있습니다(새 알림, 읽음).</summary>
        public event Action UnreadChanged;

        /// <summary>알림 탭에서 '이 앱 알림 끄기'를 눌렀습니다. 설정이 그 앱을 끄고 저장합니다.</summary>
        public event Action<NotificationApp> AppMuteRequested;

        /// <summary>처음 본 메신저(알림을 보냈거나 함께 켜짐). 설정이 앱 키를 저장하고 그 줄을 보입니다. 기타는 Etc.</summary>
        public event Action<NotificationApp> AppSeen;

        #endregion

        #region Properties

        /// <summary>모은 알림. Awake 이후부터 쓸 수 있습니다.</summary>
        public NotificationInbox Inbox
        {
            get { return _inbox; }
        }

        /// <summary>이 PC 에서 알림 저장소를 읽을 수 있는지.</summary>
        public bool IsAvailable
        {
            get { return _source != null && _source.IsAvailable; }
        }

        /// <summary>알림 수집을 켤지. 끄면 수집과 재촉을 멈추고, 다시 켜면 그 사이 온 것은 한 번에 알립니다.</summary>
        public bool IsEnabled
        {
            get { return _isEnabled; }
            set
            {
                if (_isEnabled == value)
                {
                    return;
                }

                _isEnabled = value;
                _isCatchingUp = true;
                _nextPollTime = 0f;
                ResetPoke();
            }
        }

        /// <summary>
        /// 휴식 모드 동안 잠시 멈출지. 설정(IsEnabled)은 그대로 두고 수집과 재촉만 멈추며, 풀면 그 사이 온 것을 한 번에 알립니다.
        /// </summary>
        public bool IsPaused
        {
            get { return _isPaused; }
            set
            {
                if (_isPaused == value)
                {
                    return;
                }

                _isPaused = value;
                _isCatchingUp = true;
                _nextPollTime = 0f;
                ResetPoke();
            }
        }

        public bool IsSlackWatched
        {
            get { return _isSlackWatched; }
            set { _isSlackWatched = value; }
        }

        public bool IsKakaoTalkWatched
        {
            get { return _isKakaoTalkWatched; }
            set { _isKakaoTalkWatched = value; }
        }

        public bool IsEtcWatched
        {
            get { return _isEtcWatched; }
            set { _isEtcWatched = value; }
        }

        /// <summary>말풍선에 보낸 사람과 내용을 보일지. 끄면 "새 메시지 왔어" 만 보입니다.</summary>
        public bool IsContentShown { get; set; } = true;

        /// <summary>집중 단계 동안 알리지 않고 모아 둘지.</summary>
        public bool IsQuietInFocus { get; set; } = true;

        /// <summary>안 읽은 알림 재촉 간격(분). 0 이면 재촉하지 않습니다.</summary>
        public float PokeMinutes
        {
            get { return _pokeMinutes; }
            set
            {
                _pokeMinutes = Mathf.Max(0f, value);
                ResetPoke();
            }
        }

        /// <summary>안 읽은 알림이 있는 앱을 캐릭터 머리 위에 동그라미로 띄울지.</summary>
        public bool IsHeadBadgesShown { get; set; } = true;

        /// <summary>설치된 앱에서 받은 메신저 아이콘.</summary>
        public AppIconCache Icons
        {
            get { return _icons; }
        }

        /// <summary>본 메신저가 하나라도 있는지.</summary>
        public bool HasSeenAnyApp
        {
            get { return _seenApps.Count > 0; }
        }

        /// <summary>무시할 알림 목록(앱 + 제목). 설정이 불러오고, Changed 때 저장합니다.</summary>
        public NotificationIgnoreList IgnoreList
        {
            get { return _ignoreList; }
        }

        /// <summary>안 읽은 알림 수.</summary>
        public int UnreadCount
        {
            get { return _inbox != null ? _inbox.GetUnreadCount() : 0; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            _source = new WpnDatabaseNotificationSource();
            _inbox = new NotificationInbox();
            _signalRules = LoadSignalRules();
            _signalWatcher = new WindowSignalWatcher();

            //== 지난 실행에서 읽은 알림은 다시 켜도 읽음으로 보이게 한다
            LoadResult<NotificationReadState> loaded = SaveManager.Default.Load<NotificationReadState>(ReadSaveKey);
            if (loaded.IsSuccess && loaded.Value != null)
            {
                _inbox.RestoreRead(loaded.Value);
            }

            _inbox.NotificationAdded += OnAdded;
            _inbox.NotificationRead += OnRead;
            _inbox.NotificationRemoved += OnRemoved;
            UiAppIcons.Provider = GetIcon;
        }

        private void OnApplicationQuit()
        {
            SaveReadState();
        }

        private void Start()
        {
            if (_focus != null && _focus.Timer != null)
            {
                _focus.Timer.PhaseFinished += OnFocusPhaseFinished;
            }

            if (_source.IsAvailable == false)
            {
                Log.Warning($"[Notification] 알림 저장소를 읽을 수 없어 알림 수집을 하지 않는다: {_source.DatabasePath}");
            }

            _headBadges = _bubbles != null ? _bubbles.HeadBadges : null;
            if (_headBadges != null)
            {
                _headBadges.Clicked += OnHeadBadgeClicked;
                _headBadges.ReadRequested += OnHeadBadgeReadRequested;
            }
        }

        private void OnDestroy()
        {
            SaveReadState();
            if (_inbox != null)
            {
                _inbox.NotificationAdded -= OnAdded;
                _inbox.NotificationRead -= OnRead;
                _inbox.NotificationRemoved -= OnRemoved;
            }

            if (_headBadges != null)
            {
                _headBadges.Clicked -= OnHeadBadgeClicked;
                _headBadges.ReadRequested -= OnHeadBadgeReadRequested;
            }

            if (_focus != null && _focus.Timer != null)
            {
                _focus.Timer.PhaseFinished -= OnFocusPhaseFinished;
            }

            _source?.Dispose();
            _signalWatcher?.Dispose();
            if (UiAppIcons.Provider == (Func<NotificationApp, Texture>)GetIcon)
            {
                UiAppIcons.Provider = null;
            }

            _icons.Dispose();
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            if (_isReadDirty && Time.unscaledTime >= _readSaveTime)
            {
                SaveReadState();
            }

            UpdateHeadBadges();
            _icons.Tick();

            if (_isEnabled == false || _isPaused)
            {
                return;
            }

            float now = Time.unscaledTime;
            ScanProcesses(now);
            if (_source.IsAvailable && now >= _nextPollTime)
            {
                _nextPollTime = now + _pollSeconds;
                Poll();
            }

            PumpSignals();

            if (now >= _nextPokeTime)
            {
                Poke();
            }

            CheckQuietEnded();
        }

        #endregion

        #region Public API

        /// <summary>
        /// '알림이 안 와요?' 진단 글. 켜 둔 메신저마다 Windows 알림 센터에 알림을 보내고 있는지 보고, 카카오톡이 안 보이면 까닭을 짐작해 알려 줍니다.
        /// </summary>
        /// <remarks>앱 목록과 개수만 읽고 알림 내용은 읽지 않습니다. 결과는 저장하지 않습니다.</remarks>
        public string Diagnose()
        {
            List<NotificationSourceSummary> sources = new List<NotificationSourceSummary>();
            bool isRead = _source != null && _source.CollectSummary(sources);
            if (isRead == false)
            {
                System.Text.StringBuilder unavailable = new System.Text.StringBuilder(Texts.Get("notification.diag.unavailable"));
                AppendSignalDiagnosis(unavailable);
                return unavailable.ToString();
            }

            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            NotificationDiagnosisKind kakao = NotificationDiagnosis.Diagnose(true, sources, NotificationApp.KakaoTalk, out int kakaoCount);
            switch (kakao)
            {
                case NotificationDiagnosisKind.NeverRegistered:
                    builder.Append(Texts.Get("notification.diag.kakao_never"));
                    break;
                case NotificationDiagnosisKind.NoToasts:
                    builder.Append(Texts.Get("notification.diag.kakao_none"));
                    break;
                default:
                    builder.Append(Texts.Format("notification.diag.kakao_ok", kakaoCount));
                    break;
            }

            //== 그 밖에 알림을 보내고 있는 메신저 요약
            builder.Append('\n');
            builder.Append(Texts.Get("notification.diag.sources"));
            bool hasAny = false;
            for (int i = 0; i < NotificationApps.All.Count; i++)
            {
                NotificationApp app = NotificationApps.All[i].App;
                if (NotificationDiagnosis.Diagnose(true, sources, app, out int count) == NotificationDiagnosisKind.Ok)
                {
                    builder.Append(hasAny ? ", " : " ");
                    builder.Append(GetAppName(app)).Append(' ').Append(count);
                    hasAny = true;
                }
            }

            if (hasAny == false)
            {
                builder.Append(' ').Append(Texts.Get("notification.diag.sources_none"));
            }

            AppendSignalDiagnosis(builder);
            return builder.ToString();
        }

        /// <summary>메신저(텔레그램, 라인 등)를 모을지. 슬랙·카카오톡·기타는 각자의 속성을 쓴다.</summary>
        public void SetAppWatched(NotificationApp app, bool isWatched)
        {
            if (isWatched)
            {
                _mutedApps.Remove(app);
            }
            else
            {
                _mutedApps.Add(app);
            }
        }

        public void MarkAllRead()
        {
            _inbox.MarkAllRead();
        }

        /// <summary>그 메신저를 본 적이 있는지(알림을 보냈거나 이 앱과 함께 켜짐). 기타·미분류는 Etc 로 묻습니다.</summary>
        public bool IsAppSeen(NotificationApp app)
        {
            return _seenApps.Contains(SeenKey(app));
        }

        /// <summary>저장해 둔 본 메신저를 넣습니다(AppSeen 은 부르지 않음).</summary>
        public void SetSeenApps(IEnumerable<NotificationApp> apps)
        {
            if (apps == null)
            {
                return;
            }

            foreach (NotificationApp app in apps)
            {
                _seenApps.Add(SeenKey(app));
            }
        }

        /// <summary>그 앱 알림을 모두 읽음으로 합니다. 기타(Etc)는 목록에 없는 앱 전부, null 이면 모든 알림.</summary>
        public void MarkAppRead(NotificationApp? app)
        {
            if (app.HasValue == false)
            {
                _inbox.MarkAllRead();
                return;
            }

            if (app.Value != NotificationApp.Etc)
            {
                _inbox.MarkAllRead(app.Value);
                return;
            }

            _readBuffer.Clear();
            IReadOnlyList<NotificationItem> items = _inbox.Items;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].IsRead == false && NotificationApps.IsMessenger(items[i].App) == false)
                {
                    _readBuffer.Add(items[i]);
                }
            }

            for (int i = 0; i < _readBuffer.Count; i++)
            {
                _inbox.MarkRead(_readBuffer[i].Id);
            }

            _readBuffer.Clear();
        }

        /// <summary>이 알림과 같은 앱·제목(보낸 사람·대화방)의 알림을 앞으로 무시하고, 지금 안 읽은 것도 읽음으로 합니다. 제목이 없으면 하지 않습니다.</summary>
        public bool Ignore(NotificationItem item)
        {
            if (_ignoreList.Add(item) == false)
            {
                return false;
            }

            _readBuffer.Clear();
            IReadOnlyList<NotificationItem> items = _inbox.Items;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].IsRead == false && _ignoreList.IsIgnored(items[i]))
                {
                    _readBuffer.Add(items[i]);
                }
            }

            for (int i = 0; i < _readBuffer.Count; i++)
            {
                _inbox.MarkRead(_readBuffer[i].Id);
            }

            _readBuffer.Clear();
            return true;
        }

        /// <summary>이 알림과 같은 앱·제목의 무시를 풉니다(이미 읽음이 된 알림은 그대로).</summary>
        public bool Unignore(NotificationItem item)
        {
            return _ignoreList.Remove(item);
        }

        public bool IsIgnored(NotificationItem item)
        {
            return _ignoreList.IsIgnored(item);
        }

        /// <summary>그 앱 알림을 끕니다(설정에 저장은 AppMuteRequested 를 받은 설정이 함). 지금 안 읽은 그 앱 알림도 읽음으로 합니다.</summary>
        public void MuteApp(NotificationApp app)
        {
            AppMuteRequested?.Invoke(app);
            MarkAppRead(NotificationApps.IsMessenger(app) ? app : NotificationApp.Etc);
        }

        /// <summary>알림 이름(슬랙, 카카오톡, 기타).</summary>
        public static string GetAppName(NotificationApp app)
        {
            return NotificationTab.GetAppName(app);
        }

        #endregion

        #region Private Helpers - Poll

        private void Poll()
        {
            _arrived.Clear();
            _inbox.Pull(_source);
            _inbox.SyncRead(_source);

            if (_isCatchingUp)
            {
                _isCatchingUp = false;
                int waiting = _arrived.Count;
                _arrived.Clear();
                if (waiting > 0)
                {
                    Announce(Texts.Format("bubble.notify.away", waiting), Texts.Get("bubble.notify.title"), false);
                }

                return;
            }

            AnnounceNew();
        }

        //== 새로 들어온 알림을 알린다(조용히 할 때면 모아 둔다)
        private void AnnounceNew()
        {
            if (_arrived.Count == 0)
            {
                return;
            }

            if (IsQuietNow())
            {
                _quietCount += _arrived.Count;
                _arrived.Clear();
                return;
            }

            AnnounceArrived();
            _arrived.Clear();
        }

        #endregion

        #region Private Helpers - Window Signals

        //== 창 신호를 메신저 알림으로 바꿔 넣고, 메신저 창을 앞으로 가져왔으면 그 메신저의 창 신호 알림을 읽음으로 한다
        private void PumpSignals()
        {
            if (_signalWatcher == null || _signalWatcher.IsAvailable == false)
            {
                return;
            }

            _signalBuffer.Clear();
            _signalWatcher.Drain(_signalBuffer);
            DateTime now = DateTime.Now;
            for (int i = 0; i < _signalBuffer.Count; i++)
            {
                WindowSignal signal = _signalBuffer[i];
                if (signal.Type == WindowSignalType.Foreground)
                {
                    if (TryGetSignalApp(signal.ProcessName, out NotificationApp shown))
                    {
                        MarkSeen(shown);
                        MarkSignalItemsRead(shown);
                    }

                    continue;
                }

                MessengerSignalKind kind = signal.Type == WindowSignalType.Flash ? MessengerSignalKind.Flash : MessengerSignalKind.Popup;
                if (MessengerSignalRules.TryMatch(_signalRules, signal.ProcessName, kind, signal.ClassName, signal.Width, signal.Height, signal.IsToolPopup, out NotificationApp app))
                {
                    MarkSeen(app);
                    _signalTracker.OnSignal(app, signal.ProcessName, now);
                }
            }

            _signalBuffer.Clear();
            _signalItems.Clear();
            if (_signalTracker.Flush(now, _signalItems) == 0)
            {
                return;
            }

            //== 켠 직후 알림 저장소를 아직 읽기 전이면(첫 수집이 이미 있던 알림을 묶어 알림) 그 뒤로 미루지 않고 버린다
            if (_isCatchingUp && _source.IsAvailable)
            {
                _signalItems.Clear();
                return;
            }

            _arrived.Clear();
            _inbox.AddRange(_signalItems);
            _signalItems.Clear();
            AnnounceNew();
        }

        //== 규칙에 나오는 프로세스면 그 메신저
        private bool TryGetSignalApp(string processName, out NotificationApp app)
        {
            for (int i = 0; i < _signalRules.Count; i++)
            {
                if (string.Equals(_signalRules[i].ProcessName, processName, StringComparison.OrdinalIgnoreCase))
                {
                    app = _signalRules[i].App;
                    return true;
                }
            }

            app = NotificationApp.Default;
            return false;
        }

        private void MarkSignalItemsRead(NotificationApp app)
        {
            _readBuffer.Clear();
            _inbox.GetItems(app, _readBuffer, true);
            for (int i = 0; i < _readBuffer.Count; i++)
            {
                if (WindowSignalTracker.IsSignalItem(_readBuffer[i]))
                {
                    _inbox.MarkRead(_readBuffer[i].Id);
                }
            }

            _readBuffer.Clear();
        }

        //== 기본 규칙 + 데이터 폴더의 messenger_signals.json(있으면)
        private List<MessengerSignalRule> LoadSignalRules()
        {
            string path = Path.Combine(Application.persistentDataPath, MessengerSignalRules.OverrideFileName);
            string json = null;
            try
            {
                if (File.Exists(path))
                {
                    json = File.ReadAllText(path);
                }
            }
            catch (Exception exception)
            {
                _signalRuleErrors.Add(exception.Message);
            }

            List<MessengerSignalRule> rules = MessengerSignalRules.ParseOverrides(json, _signalRuleErrors);
            for (int i = 0; i < _signalRuleErrors.Count; i++)
            {
                Log.Warning($"[Notification] {MessengerSignalRules.OverrideFileName}: {_signalRuleErrors[i]}");
            }

            return rules;
        }

        //== 진단 글 끝에 창 신호 상태를 붙이고, 60초 동안 메신저 창 신호를 기록하기 시작한다(사용자가 진단을 눌렀을 때만)
        private void AppendSignalDiagnosis(System.Text.StringBuilder builder)
        {
            builder.Append("\n\n");
            if (_signalWatcher == null || _signalWatcher.IsAvailable == false)
            {
                builder.Append(Texts.Get("notification.diag.signal_off"));
                return;
            }

            string path = Path.Combine(Application.persistentDataPath, SignalCaptureFileName);
            if (_signalWatcher.IsCapturing || _signalWatcher.StartCapture(SignalCaptureSeconds, path, IsSignalProcess))
            {
                builder.Append(Texts.Format("notification.diag.signal_capture", SignalCaptureSeconds, path));
            }

            if (_signalRuleErrors.Count > 0)
            {
                builder.Append('\n').Append(Texts.Format("notification.diag.signal_rule_error", MessengerSignalRules.OverrideFileName, _signalRuleErrors[0]));
            }
        }

        private bool IsSignalProcess(string processName)
        {
            return MessengerSignalRules.IsWatchedProcess(_signalRules, processName);
        }

        private void AnnounceArrived()
        {
            if (_arrived.Count == 1)
            {
                NotificationItem item = _arrived[0];
                string appName = GetAppName(item.App);
                if (IsContentShown && AppLock.IsLocked == false)
                {
                    string title = string.IsNullOrEmpty(item.Title) ? appName : $"{appName} · {item.Title}";
                    Announce(Shorten(item.Body), title, false);
                }
                else
                {
                    Announce(Texts.Get("bubble.notify.hidden"), appName, false);
                }

                return;
            }

            NotificationApp app = _arrived[0].App;
            bool isSameApp = true;
            for (int i = 1; i < _arrived.Count; i++)
            {
                isSameApp &= _arrived[i].App == app;
            }

            Announce(Texts.Format("bubble.notify.many", _arrived.Count), isSameApp ? GetAppName(app) : Texts.Get("bubble.notify.title"), false);
        }

        private void Poke()
        {
            int unread = UnreadCount;
            if (unread == 0 || _pokeMinutes <= 0f)
            {
                _nextPokeTime = float.MaxValue;
                return;
            }

            if (IsQuietNow())
            {
                //== 집중 중이면 집중이 끝날 때 알리므로 재촉은 미룬다
                _nextPokeTime = Time.unscaledTime + _pokeMinutes * 60f;
                return;
            }

            //== 같은 알림 묶음은 최대 MaxPokes 번만 재촉한다(새 알림이 오면 다시 센다). 재촉하는 존재가 되지 않게
            if (_pokesSinceArrival >= MaxPokes)
            {
                _nextPokeTime = float.MaxValue;
                return;
            }

            Announce(Texts.Format("bubble.notify.poke", unread), Texts.Get("bubble.notify.title"), true);
        }

        //== 말풍선 + 캐릭터 반응. 재촉 시계는 알릴 때마다 처음부터 다시 잰다
        private void Announce(string body, string title, bool isPoke)
        {
            _pokesSinceArrival = isPoke ? _pokesSinceArrival + 1 : 0;

            if (_bubbles != null)
            {
                Action open = _dashboard != null && _dashboard.IsReady ? new Action(_dashboard.OpenNotifications) : null;
                _bubbles.Say(title, body, open, open != null ? Texts.Get("bubble.hint.notification") : null, BubbleSeconds);
            }

            //== 자는 중이거나 들려 있으면 동작은 없어도 소리는 난다
            bool isReacting = _director != null && _director.PlayNotify(isPoke);
            if (_audio != null)
            {
                _audio.PlayNotify(isPoke, isReacting);
            }

            ResetPoke();
        }

        private void ResetPoke()
        {
            _nextPokeTime = _isEnabled && _isPaused == false && _pokeMinutes > 0f && UnreadCount > 0 ? Time.unscaledTime + _pokeMinutes * 60f : float.MaxValue;
        }

        private bool IsQuietNow()
        {
            return QuietMode.IsQuiet || (IsQuietInFocus && _focus != null && _focus.Timer != null && _focus.Timer.Phase == FocusPhase.Focus);
        }

        private static string Shorten(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return Texts.Get("bubble.notify.hidden");
            }

            text = text.Replace('\n', ' ');
            return text.Length > BodyMaxLength ? text.Substring(0, BodyMaxLength) + "…" : text;
        }

        #endregion

        #region Private Helpers - Events

        //== 고르지 않은 앱은 목록에만 남기고 바로 읽음으로 둔다
        private void OnAdded(NotificationItem item)
        {
            //== 꺼 두었거나 이미 읽은 알림이어도 그 앱은 이 PC 에 있다
            MarkSeen(item.App);
            _icons.OfferAppId(item.App, item.SourceAppId);

            //== 지난 실행에서 이미 읽은 알림
            if (item.IsRead)
            {
                return;
            }

            //== 꺼 둔 앱과 무시하기로 한 대화
            if (IsWatched(item.App) == false || _ignoreList.IsIgnored(item))
            {
                item.MarkRead();
                MarkReadDirty();
                return;
            }

            if (WindowSignalTracker.IsSignalItem(item) == false)
            {
                _signalTracker.OnToast(item.App, item.ArrivedAt);
            }

            _arrived.Add(item);
            _isHeadBadgesDirty = true;
            UnreadChanged?.Invoke();
        }

        private void OnRemoved(NotificationItem item)
        {
            _isHeadBadgesDirty = true;
        }

        private void OnRead(NotificationItem item)
        {
            MarkReadDirty();
            _isHeadBadgesDirty = true;
            if (UnreadCount == 0)
            {
                _nextPokeTime = float.MaxValue;
            }

            UnreadChanged?.Invoke();
        }

        //== 읽음이 몰려서 바뀌어도(모두 읽음, 동기화) 한 번만 저장하도록 잠깐 미룬다
        private void MarkReadDirty()
        {
            if (_isReadDirty == false)
            {
                _isReadDirty = true;
                _readSaveTime = Time.unscaledTime + ReadSaveDelaySeconds;
            }
        }

        private void SaveReadState()
        {
            if (_isReadDirty == false || _inbox == null)
            {
                return;
            }

            _isReadDirty = false;
            SaveResult result = SaveManager.Default.Save(ReadSaveKey, _inbox.CaptureRead());
            if (result.IsSuccess == false)
            {
                Log.Warning($"[Notification] 읽음 표시 저장 실패({result.Status}).");
            }
        }

        //== 발표·방해 금지가 끝나면 그사이 모아 둔 알림을 한 번에 알린다(집중 중이면 집중이 끝날 때 알림)
        private void CheckQuietEnded()
        {
            bool isSystemQuiet = QuietMode.IsQuiet;
            bool wasSystemQuiet = _wasSystemQuiet;
            _wasSystemQuiet = isSystemQuiet;
            if (wasSystemQuiet == false || isSystemQuiet || _quietCount == 0 || IsQuietNow())
            {
                return;
            }

            int count = _quietCount;
            _quietCount = 0;
            if (UnreadCount > 0)
            {
                Announce(Texts.Format("bubble.quiet.missed", count), Texts.Get("bubble.notify.title"), false);
            }
        }

        private void OnFocusPhaseFinished(FocusPhase phase, bool isCompleted)
        {
            if (phase != FocusPhase.Focus || _quietCount == 0)
            {
                return;
            }

            int count = _quietCount;
            _quietCount = 0;
            if (UnreadCount > 0)
            {
                Announce(Texts.Format("bubble.notify.focus_done", count), Texts.Get("bubble.notify.title"), false);
            }
        }

        private Texture GetIcon(NotificationApp app)
        {
            return _icons.Get(app);
        }

        private static NotificationApp SeenKey(NotificationApp app)
        {
            return NotificationApps.IsMessenger(app) ? app : NotificationApp.Etc;
        }

        private void MarkSeen(NotificationApp app)
        {
            NotificationApp key = SeenKey(app);
            if (_seenApps.Add(key))
            {
                AppSeen?.Invoke(key);
            }
        }

        //== 아직 못 봤거나 아이콘이 없는 메신저가 지금 켜져 있으면 본 것으로 두고 그 실행 파일에서 아이콘을 받는다. 켜져 있는지만 보고 남기지 않는다
        private void ScanProcesses(float now)
        {
            if (now < _nextProcessScanTime || WindowsAppIcons.IsAvailable == false)
            {
                return;
            }

            _nextProcessScanTime = now + ProcessScanSeconds;
            for (int i = 0; i < NotificationApps.All.Count; i++)
            {
                NotificationApps.Info info = NotificationApps.All[i];
                if (_seenApps.Contains(info.App) && _icons.Has(info.App))
                {
                    continue;
                }

                if (WindowsAppIcons.TryFindRunning(info.ProcessNames, out string path))
                {
                    MarkSeen(info.App);
                    _icons.OfferFile(info.App, path);
                }
            }
        }

        //== 머리 위 동그라미: 감출지 정하고, 안 읽은 수가 바뀌었으면 다시 센다
        private void UpdateHeadBadges()
        {
            if (_headBadges == null)
            {
                return;
            }

            _headBadges.IsHidden = IsHeadBadgesShown == false || _isEnabled == false || QuietMode.IsQuiet;
            if (_isHeadBadgesDirty == false)
            {
                return;
            }

            _isHeadBadgesDirty = false;
            HeadBadgeLayout.Collect(_inbox.Items, _headBadgeBuffer);
            _headBadges.SetBadges(_headBadgeBuffer);
        }

        private void OnHeadBadgeClicked(NotificationApp? app)
        {
            if (_dashboard != null && _dashboard.IsReady)
            {
                _dashboard.OpenNotifications(app);
            }
        }

        private void OnHeadBadgeReadRequested(NotificationApp? app)
        {
            MarkAppRead(app);
        }

        private bool IsWatched(NotificationApp app)
        {
            switch (app)
            {
                case NotificationApp.Slack:
                    return _isSlackWatched;
                case NotificationApp.KakaoTalk:
                    return _isKakaoTalkWatched;
                case NotificationApp.Default:
                case NotificationApp.Etc:
                    return _isEtcWatched;
                default:
                    return _mutedApps.Contains(app) == false;
            }
        }

        #endregion
    }
}
