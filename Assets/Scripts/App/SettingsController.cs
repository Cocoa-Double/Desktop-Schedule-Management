using System;
using System.Collections.Generic;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Notification;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Data.Backup;
using DesktopSchedule.Data.Sync;
using DesktopSchedule.Data.Secret;
using DesktopSchedule.Platform.Windows;
using DesktopSchedule.UI.Onboarding;
using DesktopSchedule.UI.Settings;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 설정 창의 옵션을 만들고, 바뀐 값을 각 기능에 적용·저장합니다. 트레이 메뉴 글도 현재 언어로 맞춥니다. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 옵션: 언어, 모니터, 시작 시 실행, 항상 위, 커서 키링, 위치 초기화, 안내 다시 보기(일반) · 자율 행동, 작업 표시줄에 붙이기, 캐릭터 크기(캐릭터) ·
    /// 일정 임박 연출(캐릭터) · 빠른 입력·일정 창·찾기 전역 단축키(단축키) · 알림 수집, 슬랙·카카오톡·그 외 앱, 내용 보이기, 집중 중 조용히, 다시 알려 주기(알림) · 볼륨, 백그라운드 음소거, 기본 알람 소리·미리 듣기, 확인할 때까지 울리기(소리) · UI 크기(화면) ·
    /// 자동 백업, 지금 백업, 되돌리기, 폴더 열기, 캘린더 파일 내보내기·가져오기(백업).
    /// 새 옵션은 BuildPages 에 줄을 더하고, 글은 Assets/Localization/UI.csv 에 키를 더합니다.
    /// </para>
    /// <para>
    /// 저장 위치는 옵션마다 다릅니다. 언어는 Localizer, 볼륨은 SoundManager, 모니터·시작 시 실행·항상 위는 DesktopWindow 가 저장하고,
    /// 나머지(AppSettings)는 SaveManager 의 "app_settings" 에 둡니다. UI 크기는 다른 화면이 그리기 전에 맞도록 Awake 에서 적용합니다.
    /// </para>
    /// <para>
    /// 첫 실행 안내(OnboardingView): AppSettings.HasSeenOnboarding 이 false 면 시작할 때 엽니다. 쪽마다 바로 바꿀 설정은 설정 창과 같은 함수로 만들고,
    /// 끝까지 보거나 건너뛰면 기록해 다시 띄우지 않습니다. 이 기록 하나 말고는 안내를 봤는지 남기지 않습니다.
    /// </para>
    /// </remarks>
    [DefaultExecutionOrder(-150)]
    [DisallowMultipleComponent]
    public sealed class SettingsController : MonoBehaviour
    {
        #region Constants

        private const string SaveKey = "app_settings";

        private static readonly float[] CharacterScales = { 0.5f, 0.75f, 1f, 1.25f, 1.5f, 1.75f, 2f, 2.5f, 3f };
        private static readonly float[] UiScales = { 0.75f, 1f, 1.25f, 1.5f, 1.75f, 2f, 2.5f };

        //== 종료를 눌렀을 때: 묻기·트레이로 보내기·종료 (TrayController.QuitAction 순서)
        private static readonly string[] QuitActionKeys = { "settings.quit_action.ask", "settings.quit_action.tray", "settings.quit_action.quit" };

        //== 글자 크기: 작게·보통·크게 (UiScale.FontFactor)
        private static readonly float[] FontFactors = { 0.9f, 1f, 1.15f };
        private static readonly string[] FontSizeKeys = { "settings.font_size.small", "settings.font_size.medium", "settings.font_size.large" };

        //== 화면 모드: 시스템 설정·밝게·어둡게 (AppSettings.ThemeMode)
        private static readonly string[] ThemeKeys = { "settings.theme.system", "settings.theme.light", "settings.theme.dark" };
        private const int ThemeSystem = 0;
        private const int ThemeDark = 2;

        //== 시스템 설정을 따를 때 Windows 앱 모드를 다시 읽는 간격(초)
        private const float ThemeCheckSeconds = 3f;
        private static readonly int[] PokeMinutes = { 0, 3, 5, 10, 15, 30 };
        private static readonly int[] ImminentMinutes = { 0, 5, 10, 15, 30 };

        //== 자리 비움 수면·잠금(분). 0 은 끔
        private static readonly int[] IdleSleepMinutes = { 0, 5, 10, 15, 30, 60 };

        #endregion

        #region Fields

        [SerializeField]
        private SettingsView _view;

        [SerializeField]
        private AppLocalization _localization;

        [SerializeField]
        private AppAudio _audio;

        [Tooltip("위치 초기화·작업 표시줄·크기를 적용할 캐릭터.")]
        [SerializeField]
        private CharacterPlacement _placement;

        [Tooltip("자율 행동을 적용할 캐릭터.")]
        [SerializeField]
        private CharacterAmbient _ambient;

        [Tooltip("알림 수집 설정을 적용할 곳.")]
        [SerializeField]
        private NotificationController _notifications;

        [Tooltip("일정 임박 연출을 적용할 곳.")]
        [SerializeField]
        private ImminentController _imminent;

        [Tooltip("알람 반복 설정을 적용할 곳.")]
        [SerializeField]
        private AlarmRinger _ringer;

        [Tooltip("단축키 탭의 조합을 적용할 곳.")]
        [SerializeField]
        private HotkeyController _hotkeys;

        [Tooltip("첫 실행 안내 창. 비우면 안내 없이 시작합니다.")]
        [SerializeField]
        private OnboardingView _onboarding;

        [Tooltip("백업 탭의 동작을 맡을 곳.")]
        [SerializeField]
        private BackupController _backup;

        [Tooltip("트레이로 보내기·종료 확인. 비우면 트레이 메뉴의 캐릭터 보이기와 종료 설정을 숨깁니다.")]
        [SerializeField]
        private TrayController _tray;

        [Tooltip("업무 모드·휴식 모드. 비우면 업무 탭과 트레이의 휴식하기를 숨깁니다.")]
        [SerializeField]
        private WorkModeController _workMode;

        [Tooltip("할 일 AI 정리. 비우면 AI 탭을 숨깁니다.")]
        [SerializeField]
        private AiController _ai;

        [Tooltip("비밀 모드(시작 비밀번호와 데이터 암호화). 비우면 보안 탭을 숨깁니다.")]
        [SerializeField]
        private SecretModeController _secret;

        [Tooltip("마우스 커서 키링. 비우면 일반 탭의 커서 키링 설정을 숨깁니다.")]
        [SerializeField]
        private CursorCharm _cursorCharm;

        private AppSettings _settings;
        private DesktopWindow _window;

        //== 드라이브 동기화를 켜고 끌 곳. 씬에서 찾는다
        private AppBootstrap _app;

        //== 설정 › 데이터·보안 › 구글 연결(클라이언트 파일 고르기, 휴대폰으로 ID 넘기기)
        private GoogleConnectionSettings _google;

        //== 동기화 비밀번호(암호화 파일)와 입력 칸에 보일 값. 입력 칸이 매 프레임 묻으므로 한 번 읽어 둔다
        private SyncPasswordStore _syncPasswords;
        private string _syncPassword;

        //== 드롭다운 글. 언어나 모니터 구성이 바뀔 때만 다시 만든다
        private readonly List<string> _languageCodes = new List<string>();
        private readonly List<string> _languageOptions = new List<string>();
        private readonly List<string> _monitorOptions = new List<string>();
        private readonly List<string> _characterScaleOptions = new List<string>();
        private readonly List<string> _uiScaleOptions = new List<string>();
        private readonly List<string> _fontSizeOptions = new List<string>();
        private readonly List<string> _themeOptions = new List<string>();
        private float _nextThemeCheckAt;
        private readonly List<string> _quitActionOptions = new List<string>();
        private readonly List<string> _pokeOptions = new List<string>();
        private readonly List<string> _imminentOptions = new List<string>();
        private readonly List<string> _idleSleepOptions = new List<string>();
        private readonly List<string> _alarmSoundOptions = new List<string>();
        private readonly List<string> _alarmSoundValues = new List<string>();
        private int _alarmSoundOptionsVersion = -1;
        private int _optionsVersion = -1;
        private int _monitorSignature = -1;

        #endregion

        #region Properties

        public AppSettings Settings
        {
            get { return _settings; }
        }

        /// <summary>처음 트레이로 보낼 때의 안내를 봤다고 기록하고 저장합니다.</summary>
        public void MarkTrayHintSeen()
        {
            if (_settings.HasSeenTrayHint)
            {
                return;
            }

            _settings.HasSeenTrayHint = true;
            Save();
        }

        /// <summary>종료를 눌렀을 때 할 일(TrayController.QuitAction 숫자). 바꾸면 저장합니다.</summary>
        public int QuitAction
        {
            get { return Mathf.Clamp(_settings.QuitAction, 0, QuitActionKeys.Length - 1); }
            set
            {
                _settings.QuitAction = Mathf.Clamp(value, 0, QuitActionKeys.Length - 1);
                Save();
            }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            _settings = Load();
            UiScale.Factor = _settings.UiScale;
            UiScale.FontFactor = FontFactors[Mathf.Clamp(_settings.FontSize, 0, FontFactors.Length - 1)];
            ApplyTheme();
        }

        //== 시스템 설정을 따를 때는 Windows 앱 모드가 바뀌었는지 가끔 본다(읽기만 하고 저장하지 않음)
        private void Update()
        {
            if (_settings == null || _settings.ThemeMode != ThemeSystem || Time.unscaledTime < _nextThemeCheckAt)
            {
                return;
            }

            _nextThemeCheckAt = Time.unscaledTime + ThemeCheckSeconds;
            ApplyTheme();
        }

        private void Start()
        {
            _window = DesktopWindow.Current;
            _app = FindAnyObjectByType<AppBootstrap>();
            _google = new GoogleConnectionSettings(_settings, () => _app, Save);
            ApplyAll();

            //== 무시할 알림은 설정이 들고 있다가 넣고, 알림 탭에서 바뀌면 저장한다. '이 앱 알림 끄기'도 여기서 설정을 바꾼다
            if (_notifications != null)
            {
                _notifications.IgnoreList.Load(_settings.NotifyIgnoreRules);
                _notifications.IgnoreList.Changed += OnIgnoreRulesChanged;
                _notifications.AppMuteRequested += OnAppMuteRequested;
                _notifications.SetSeenApps(LoadSeenApps());
                _notifications.AppSeen += OnAppSeen;
            }

            if (_view != null)
            {
                _view.SetPages(BuildPages());
            }

            if (_onboarding != null)
            {
                _onboarding.Finished += OnOnboardingFinished;
                if (_settings.HasSeenOnboarding == false)
                {
                    ShowOnboarding();
                }
            }

            Texts.Changed += RefreshTray;
            RefreshTray();
        }

        private void OnDestroy()
        {
            Texts.Changed -= RefreshTray;
            if (_onboarding != null)
            {
                _onboarding.Finished -= OnOnboardingFinished;
            }

            if (_notifications != null)
            {
                _notifications.IgnoreList.Changed -= OnIgnoreRulesChanged;
                _notifications.AppMuteRequested -= OnAppMuteRequested;
                _notifications.AppSeen -= OnAppSeen;
            }

            _google?.Dispose();
        }

        #endregion

        #region Public API

        /// <summary>설정 창을 엽니다. 바탕화면 창에 포커스를 가져옵니다.</summary>
        public void Open()
        {
            if (AppLock.BlockIfLocked())
            {
                return;
            }

            if (_view == null)
            {
                return;
            }

            _view.Open();
            DesktopWindow.Current?.Focus();
        }

        /// <summary>설정 창을 titleKey 탭으로 엽니다. 탭을 여섯으로 묶기 전의 키(AI, 업무, 보안 …)도 묶인 탭으로 엽니다.</summary>
        public void OpenPage(string titleKey)
        {
            if (_view == null || AppLock.BlockIfLocked())
            {
                return;
            }

            _view.OpenPage(MapPageKey(titleKey));
            DesktopWindow.Current?.Focus();
        }

        public void ResetCharacterPosition()
        {
            if (_placement != null)
            {
                _placement.ResetPosition();
            }
        }

        #endregion

        #region Private Helpers - Pages

        private IReadOnlyList<SettingsPage> BuildPages()
        {
            SettingsPage general = new SettingsPage("settings.tab.general")
                .Header("settings.section.system")
                .Toggle("settings.workplace", "settings.workplace.desc", () => _settings.IsWorkplace, SetWorkplace)
                .Toggle("settings.launch_on_startup", "settings.launch_on_startup.desc", () => _window != null && _window.Settings.launchOnStartup, value => _window?.SetLaunchOnStartup(value), () => _window != null && DesktopStartup.IsSupported)
                .Choice("settings.quit_action", "settings.quit_action.desc", () => Options(_quitActionOptions), () => QuitAction, index => QuitAction = index, () => _tray != null)
                .Toggle("settings.start_in_tray", "settings.start_in_tray.desc", () => _settings.IsStartInTray, SetStartInTray, () => _tray != null);

            SettingsPage character = new SettingsPage("settings.tab.character")
                .Header("settings.section.behavior")
                .Toggle("settings.ambient", "settings.ambient.desc", () => _settings.IsAmbientEnabled, SetAmbient, () => _ambient != null)
                .Toggle("settings.taskbar_attach", "settings.taskbar_attach.desc", () => _settings.IsTaskbarAttached, SetTaskbarAttached, () => _placement != null)
                .Toggle("settings.glance", "settings.glance.desc", () => _settings.IsGlanceOnClick, SetGlanceOnClick)
                .Header("settings.section.graphics")
                .Choice("settings.character_scale", null, () => Options(_characterScaleOptions), () => NearestIndex(CharacterScales, _settings.CharacterScale), SetCharacterScale, () => _placement != null)
                .Choice("settings.imminent", "settings.imminent.desc", () => Options(_imminentOptions), () => NearestIndex(ImminentMinutes, _settings.ImminentMinutes), SetImminent, () => _imminent != null);

            SettingsPage notification = new SettingsPage("settings.tab.notification")
                .Header("settings.section.messenger_notify")
                .Toggle("settings.notify_enabled", "settings.notify_enabled.desc", () => _settings.IsNotifyEnabled, value => SetNotify(() => _settings.IsNotifyEnabled = value), CanNotify)
                .Header("settings.section.messengers")
                .Note("settings.notify_none_seen", "settings.notify_none_seen.desc")
                .When(() => IsNotifySeen(null) == false)
                .Toggle("settings.notify_slack", "settings.notify_slack.desc", () => _settings.IsNotifySlack, value => SetNotify(() => _settings.IsNotifySlack = value), IsNotifyOn)
                .WithBadge(Badge(NotificationApp.Slack).Initial, Badge(NotificationApp.Slack).BadgeColor)
                .WithIcon(() => Icon(NotificationApp.Slack))
                .When(() => IsNotifySeen(NotificationApp.Slack))
                .Toggle("settings.notify_kakaotalk", "settings.notify_kakaotalk.desc", () => _settings.IsNotifyKakaoTalk, value => SetNotify(() => _settings.IsNotifyKakaoTalk = value), IsNotifyOn)
                .WithBadge(Badge(NotificationApp.KakaoTalk).Initial, Badge(NotificationApp.KakaoTalk).BadgeColor)
                .WithIcon(() => Icon(NotificationApp.KakaoTalk))
                .When(() => IsNotifySeen(NotificationApp.KakaoTalk));
            AddMessengerToggles(notification);
            notification
                .Toggle("settings.notify_etc", "settings.notify_etc.desc", () => _settings.IsNotifyEtc, value => SetNotify(() => _settings.IsNotifyEtc = value), IsNotifyOn)
                .WithBadge(Badge(NotificationApp.Etc).Initial, Badge(NotificationApp.Etc).BadgeColor)
                .When(() => IsNotifySeen(NotificationApp.Etc))
                .Header("settings.section.reaction")
                .Toggle("settings.notify_show_content", "settings.notify_show_content.desc", () => _settings.IsNotifyContentShown, value => SetNotify(() => _settings.IsNotifyContentShown = value), IsNotifyOn)
                .Toggle("settings.notify_quiet_focus", "settings.notify_quiet_focus.desc", () => _settings.IsNotifyQuietInFocus, value => SetNotify(() => _settings.IsNotifyQuietInFocus = value), IsNotifyOn)
                .Choice("settings.notify_poke", "settings.notify_poke.desc", () => Options(_pokeOptions), () => NearestIndex(PokeMinutes, _settings.NotifyPokeMinutes), index => SetNotify(() => _settings.NotifyPokeMinutes = PokeMinutes[Mathf.Clamp(index, 0, PokeMinutes.Length - 1)]), IsNotifyOn)
                .Toggle("settings.notify_head_badges", "settings.notify_head_badges.desc", () => _settings.IsNotifyHeadBadges, value => SetNotify(() => _settings.IsNotifyHeadBadges = value), IsNotifyOn)
                .Header("settings.section.ignore")
                .Button("settings.notify_ignored", null, "settings.notify_ignored.clear", ClearIgnoredNotifications, () => _notifications != null && _notifications.IgnoreList.Count > 0)
                .WithDescription(DescribeIgnoredNotifications);

            SettingsPage sound = new SettingsPage("settings.tab.sound")
                .Header("settings.section.volume")
                .Slider("settings.volume", "settings.volume.desc", 0f, 1f, () => _audio != null ? _audio.Volume : 1f, SetVolume, value => Texts.Format("settings.percent", Mathf.RoundToInt(value * 100f)), () => _audio != null)
                .Toggle("settings.background_mute", "settings.background_mute.desc", () => _settings.IsBackgroundMuted, SetBackgroundMuted, () => _audio != null)
                .Header("settings.section.effects")
                .Toggle("settings.ui_sound", "settings.ui_sound.desc", () => _settings.IsUiSound, value => SetSound(() => _settings.IsUiSound = value), () => _audio != null)
                .Toggle("settings.character_sound", "settings.character_sound.desc", () => _settings.IsCharacterSound, value => SetSound(() => _settings.IsCharacterSound = value), () => _audio != null)
                .Toggle("settings.notify_sound", "settings.notify_sound.desc", () => _settings.IsNotifySound, value => SetSound(() => _settings.IsNotifySound = value), () => _audio != null)
                .Header("settings.section.alarm")
                .Choice("settings.alarm_sound", "settings.alarm_sound.desc", GetAlarmSoundOptions, GetAlarmSoundIndex, SetAlarmSound, () => _audio != null)
                .Button("settings.alarm_preview", null, "settings.alarm_preview.button", () => _audio.Preview(_settings.AlarmSound), () => _audio != null)
                .Toggle("settings.alarm_repeat", "settings.alarm_repeat.desc", () => _settings.IsAlarmRepeat, SetAlarmRepeat, () => _ringer != null);

            SettingsPage display = new SettingsPage("settings.section.display")
                .Header("settings.section.display")
                .Choice("settings.theme", "settings.theme.desc", () => Options(_themeOptions), () => Mathf.Clamp(_settings.ThemeMode, 0, ThemeKeys.Length - 1), SetThemeMode)
                .Choice("settings.ui_scale", "settings.ui_scale.desc", () => Options(_uiScaleOptions), () => NearestIndex(UiScales, _settings.UiScale), SetUiScale)
                .Choice("settings.font_size", "settings.font_size.desc", () => Options(_fontSizeOptions), () => Mathf.Clamp(_settings.FontSize, 0, FontFactors.Length - 1), SetFontSize)
                .Choice("settings.language", null, () => Options(_languageOptions), GetLanguageIndex, SetLanguage, () => _localization != null && _languageCodes.Count > 0)
                .Header("settings.section.window")
                .Choice("settings.monitor", "settings.monitor.desc", () => Options(_monitorOptions), GetMonitorIndex, SetMonitor, CanChooseMonitor)
                .Toggle("settings.always_on_top", null, () => _window != null && _window.Settings.alwaysOnTop, value => _window?.SetAlwaysOnTop(value), () => _window != null)
                .Toggle("settings.cursor_charm", "settings.cursor_charm.desc", () => _settings.IsCursorCharm, SetCursorCharm, () => _cursorCharm != null)
                .Button("settings.reset_position", "settings.reset_position.desc", "settings.reset_position.button", ResetCharacterPosition, () => _placement != null)
                .Button("settings.onboarding", null, "settings.onboarding.button", ShowOnboarding, () => _onboarding != null);

            SettingsPage backup = new SettingsPage("settings.tab.backup")
                .Header("settings.section.backup")
                .Toggle("settings.auto_backup", "settings.auto_backup.desc", () => _settings.IsAutoBackup, SetAutoBackup, () => _backup != null)
                .Button("settings.backup_now", "settings.backup_now.desc", "settings.backup_now.button", () => _backup.CreateNow(), () => _backup != null)
                .Choice("settings.backup_pick", null, () => _backup != null ? _backup.Options : (IReadOnlyList<string>)Array.Empty<string>(), () => _backup != null ? _backup.SelectedIndex : 0, index => { if (_backup != null) { _backup.SelectedIndex = index; } }, () => _backup != null && _backup.HasBackups)
                .Button("settings.restore", "settings.restore.desc", "settings.restore.button", () => _backup.RestoreSelected(), () => _backup != null && _backup.HasBackups)
                .Button("settings.backup_folder", null, "settings.backup_folder.button", () => _backup.OpenFolder(), () => _backup != null)
                .Header("settings.section.google")
                .Button("settings.google_client", null, "settings.google_client.pick", () => _google.PickClientFile(), () => _google != null && _google.CanPickFile)
                .WithDescription(() => _google != null ? _google.DescribeClient() : null)
                .Button("settings.google_guide", "settings.google_guide.desc", "settings.google_guide.open", () => _google.OpenGuide(), () => _google != null)
                .Text("settings.google_mobile_client", null, () => _google != null ? _google.GetMobileClientText() : string.Empty, value => _google?.SetMobileClientText(value), false, () => _google != null)
                .WithDescription(() => _google != null ? _google.DescribeMobileClient() : null)
                .Button("settings.google_send_phone", "settings.google_send_phone.desc", "settings.google_send_phone.qr", () => _google.ToggleQr(), () => _google != null && _google.HasMobileClient)
                .Picture("settings.google_send_phone.qr_label", "settings.google_send_phone.qr_desc", () => _google != null ? _google.GetQr() : null, 200f)
                .When(() => _google != null && _google.IsQrShown && _google.HasMobileClient)
                .Button("settings.google_copy_id", "settings.google_copy_id.desc", "settings.google_copy_id.button", () => _google.CopyMobileClientId(), () => _google != null && _google.HasMobileClient)
                .Header("settings.section.sync")
                .Toggle("settings.drive_sync", "settings.drive_sync.desc", () => _settings.IsDriveSync, SetDriveSync, () => _app != null)
                .Button("settings.drive_sync_now", null, "settings.drive_sync_now.button", () => _app.SyncDriveNow(), () => _app != null && _app.DriveSync != null)
                .WithDescription(() => _app != null && _app.DriveSync != null ? _app.DriveSync.DescribeStatus() : null)
                .Text("settings.drive_sync_password", "settings.drive_sync_password.desc", GetSyncPassword, SetSyncPassword, true)
                .Header("settings.section.ics")
                .Button("settings.ics_export", "settings.ics_export.desc", "settings.ics_export.button", () => _backup.ExportIcs(), () => _backup != null)
                .Button("settings.ics_send_shared", "settings.ics_send_shared.desc", "settings.ics_send_shared.button", () => _backup.SendSharedIcs(), () => _backup != null)
                .Choice("settings.ics_pick", "settings.ics_pick.desc", () => _backup != null ? _backup.IcsOptions : (IReadOnlyList<string>)Array.Empty<string>(), () => _backup != null ? _backup.SelectedIcsIndex : 0, index => { if (_backup != null) { _backup.SelectedIcsIndex = index; } }, () => _backup != null)
                .Button("settings.ics_import", null, "settings.ics_import.button", () => _backup.ImportSelectedIcs(), () => _backup != null)
                .Button("settings.ics_folder", null, "settings.ics_folder.button", () => _backup.OpenImportFolder(), () => _backup != null);

            SettingsPage hotkey = new SettingsPage("settings.tab.hotkey")
                .Header("settings.section.hotkey")
                .Hotkey("settings.hotkey.quick_entry", "settings.hotkey.desc", () => GetHotkey(HotkeyController.Command.QuickEntry), binding => SetHotkey(HotkeyController.Command.QuickEntry, binding), () => _hotkeys != null)
                .Hotkey("settings.hotkey.dashboard", null, () => GetHotkey(HotkeyController.Command.Dashboard), binding => SetHotkey(HotkeyController.Command.Dashboard, binding), () => _hotkeys != null)
                .Hotkey("settings.hotkey.search", null, () => GetHotkey(HotkeyController.Command.Search), binding => SetHotkey(HotkeyController.Command.Search, binding), () => _hotkeys != null)
                .Hotkey("settings.hotkey.dismiss_alarm", "settings.hotkey.dismiss_alarm.desc", () => GetHotkey(HotkeyController.Command.DismissAlarm), binding => SetHotkey(HotkeyController.Command.DismissAlarm, binding), () => _hotkeys != null)
                .Button("settings.hotkey.reset", null, "settings.hotkey.reset.button", ResetHotkeys, () => _hotkeys != null);

            SettingsPage security = null;
            if (_secret != null)
            {
                //== 보안 아래에 데이터 위치와 자리 비움 수면·잠금
                security = _secret.BuildSettingsPage()
                    .Header("settings.section.data_where")
                    .Note("settings.data_where", "settings.data_where.desc")
                    .Note("settings.data_where.cloud", "settings.data_where.cloud.desc").When(IsBackupInCloudUnprotected)
                    .Button("settings.data_folder", null, "settings.open_folder.button", () => OpenFolder(Application.persistentDataPath))
                    .Button("settings.backup_folder", null, "settings.open_folder.button", () => OpenFolder(BackupService.GetDefaultFolder()))
                    .Header("settings.section.idle_lock")
                    .Choice("settings.idle_sleep", "settings.idle_sleep.desc", () => Options(_idleSleepOptions), () => NearestIndex(IdleSleepMinutes, _settings.IdleSleepMinutes), SetIdleSleep);
            }

            //== 탭 여섯(모바일과 같은 순서, docs/UI_GUIDE.md 3.1): 일반(시스템·단축키) · 화면·글자(화면 모드·UI 크기·글자 크기·언어, 창: 모니터·항상 위·커서 키링·위치 초기화·안내 다시 보기) · 소리·알람(메신저 알림 포함) · 캐릭터 · 업무·할 일(AI 정리) · 데이터·보안(백업)
            List<SettingsPage> pages = new List<SettingsPage>
            {
                SettingsPage.Combine("settings.tab.general", general, hotkey),
                display,
                SettingsPage.Combine("settings.tab.sound", sound, notification),
                character,
                SettingsPage.Combine("settings.tab.work_todo", _workMode != null ? _workMode.BuildSettingsPage() : null, _ai != null ? _ai.BuildSettingsPage() : null),
                SettingsPage.Combine("settings.tab.data_security", security, backup)
            };

            //== 업무 모드·AI 가 모두 없으면 빈 탭이 생기므로 뺀다
            pages.RemoveAll(page => page.Rows.Count == 0);
            return pages;
        }

        #endregion

        #region Private Helpers - Options

        private void RefreshOptions()
        {
            int signature = MonitorSignature();
            if (_optionsVersion == Texts.Version && _monitorSignature == signature)
            {
                return;
            }

            _optionsVersion = Texts.Version;
            _monitorSignature = signature;

            _languageCodes.Clear();
            _languageOptions.Clear();
            if (_localization != null)
            {
                IReadOnlyList<string> codes = _localization.AvailableCodes;
                for (int i = 0; i < codes.Count; i++)
                {
                    _languageCodes.Add(codes[i]);
                    _languageOptions.Add(AppLocalization.GetNativeName(codes[i]));
                }
            }

            _monitorOptions.Clear();
            IReadOnlyList<DesktopMonitor> monitors = DesktopSpace.Monitors;
            for (int i = 0; i < monitors.Count; i++)
            {
                DesktopMonitor monitor = monitors[i];
                string label = Texts.Format("settings.monitor.item", i + 1, monitor.Bounds.width, monitor.Bounds.height);
                _monitorOptions.Add(monitor.IsPrimary ? label + " · " + Texts.Get("settings.monitor.primary") : label);
            }

            if (_monitorOptions.Count == 0)
            {
                _monitorOptions.Add(Texts.Get("settings.monitor.none"));
            }

            FillScaleOptions(_characterScaleOptions, CharacterScales);
            FillScaleOptions(_uiScaleOptions, UiScales);

            FillKeyOptions(_fontSizeOptions, FontSizeKeys);
            FillKeyOptions(_themeOptions, ThemeKeys);
            FillKeyOptions(_quitActionOptions, QuitActionKeys);

            _imminentOptions.Clear();
            for (int i = 0; i < ImminentMinutes.Length; i++)
            {
                _imminentOptions.Add(ImminentMinutes[i] == 0 ? Texts.Get("settings.imminent.off") : Texts.Format("settings.imminent.item", ImminentMinutes[i]));
            }

            _idleSleepOptions.Clear();
            for (int i = 0; i < IdleSleepMinutes.Length; i++)
            {
                _idleSleepOptions.Add(IdleSleepMinutes[i] == 0 ? Texts.Get("settings.poke.off") : Texts.Format("duration.minutes", IdleSleepMinutes[i]));
            }

            _pokeOptions.Clear();
            for (int i = 0; i < PokeMinutes.Length; i++)
            {
                _pokeOptions.Add(PokeMinutes[i] == 0 ? Texts.Get("settings.poke.off") : Texts.Format("duration.minutes", PokeMinutes[i]));
            }
        }

        //== 현지화 키 목록을 지금 언어의 글로
        private static void FillKeyOptions(List<string> options, string[] keys)
        {
            options.Clear();
            for (int i = 0; i < keys.Length; i++)
            {
                options.Add(Texts.Get(keys[i]));
            }
        }

        private static void FillScaleOptions(List<string> options, float[] values)
        {
            options.Clear();
            for (int i = 0; i < values.Length; i++)
            {
                options.Add(Texts.Format("settings.scale_item", values[i]));
            }
        }

        private static int MonitorSignature()
        {
            IReadOnlyList<DesktopMonitor> monitors = DesktopSpace.Monitors;
            int hash = monitors.Count;
            for (int i = 0; i < monitors.Count; i++)
            {
                hash = hash * 31 + monitors[i].Bounds.GetHashCode();
            }

            return hash;
        }

        //== 설정 줄의 고르기 목록. 언어·모니터가 바뀌었으면 먼저 다시 채운다
        private IReadOnlyList<string> Options(List<string> options)
        {
            RefreshOptions();
            return options;
        }

        private void SetStartInTray(bool value)
        {
            _settings.IsStartInTray = value;
            Save();
        }

        private int GetLanguageIndex()
        {
            RefreshOptions();
            return _languageCodes.IndexOf(Texts.LanguageCode);
        }

        private int GetMonitorIndex()
        {
            if (_window == null || _window.Settings.overlayArea != DesktopOverlayArea.MonitorByIndex)
            {
                return 0;
            }

            return Mathf.Clamp(_window.Settings.overlayMonitorIndex, 0, Mathf.Max(0, DesktopSpace.Monitors.Count - 1));
        }

        private bool CanChooseMonitor()
        {
            return _window != null && _window.Settings.mode == DesktopWindowMode.Overlay && DesktopSpace.Monitors.Count > 0;
        }

        private static int NearestIndex(int[] values, int value)
        {
            int index = Array.IndexOf(values, value);
            return index >= 0 ? index : 0;
        }

        private static int NearestIndex(float[] values, float value)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++)
            {
                if (Mathf.Abs(values[i] - value) < Mathf.Abs(values[best] - value))
                {
                    best = i;
                }
            }

            return best;
        }

        #endregion

        #region Private Helpers - Apply

        private void ApplyAll()
        {
            if (_ambient != null)
            {
                _ambient.IsWalkEnabled = _settings.IsAmbientEnabled;
            }

            if (_placement != null)
            {
                _placement.IsTaskbarAttached = _settings.IsTaskbarAttached;
                _placement.SetScale(_settings.CharacterScale, false);
            }

            if (_audio != null)
            {
                _audio.IsBackgroundMuted = _settings.IsBackgroundMuted;
                _audio.DefaultAlarmSound = _settings.AlarmSound;
                ApplySounds();
            }

            if (_ringer != null)
            {
                _ringer.IsRepeatUntilConfirmed = _settings.IsAlarmRepeat;
            }

            if (_imminent != null)
            {
                _imminent.LeadMinutes = _settings.ImminentMinutes;
            }

            if (_secret != null)
            {
                _secret.IdleSleepMinutes = _settings.IdleSleepMinutes;
            }

            if (_cursorCharm != null)
            {
                _cursorCharm.IsShown = _settings.IsCursorCharm;
            }

            if (_app != null)
            {
                _app.SetDriveSyncEnabled(_settings.IsDriveSync, false);
            }

            BubblePresenter.IsGlanceEnabled = _settings.IsGlanceOnClick;
            ApplyHotkeys();
            UiScale.Factor = _settings.UiScale;
            ApplyNotify();
        }

        private bool CanNotify()
        {
            return _notifications != null && _notifications.IsAvailable;
        }

        private bool IsNotifyOn()
        {
            return CanNotify() && _settings.IsNotifyEnabled;
        }

        private void SetNotify(Action change)
        {
            change();
            ApplyNotify();
            Save();
        }

        //== 슬랙·카카오톡 말고 메신저마다 켜고 끄는 줄. 이름은 알림 탭과 같은 앱 이름을 쓴다
        private void AddMessengerToggles(SettingsPage page)
        {
            for (int i = 0; i < NotificationApps.All.Count; i++)
            {
                NotificationApps.Info info = NotificationApps.All[i];
                if (info.App == NotificationApp.Slack || info.App == NotificationApp.KakaoTalk)
                {
                    continue;
                }

                string key = info.Key;
                NotificationApp app = info.App;
                page.Toggle(info.NameKey, null, () => IsMessengerWatched(key), value => SetNotify(() => SetMessengerWatched(key, value)), IsNotifyOn)
                    .WithBadge(info.Initial, info.BadgeColor)
                    .WithIcon(() => Icon(app))
                    .When(() => IsNotifySeen(app));
            }
        }

        private static NotificationApps.Info Badge(NotificationApp app)
        {
            return NotificationApps.Get(app);
        }

        private Texture Icon(NotificationApp app)
        {
            return _notifications != null ? _notifications.Icons.Get(app) : null;
        }

        //== 그 메신저를 본 적이 있는지(null 이면 하나라도). 알림을 못 모으는 PC 면 줄이 의미 없으므로 본 것처럼 다 보인다(줄은 꺼진 채)
        private bool IsNotifySeen(NotificationApp? app)
        {
            if (_notifications == null || CanNotify() == false)
            {
                return true;
            }

            return app.HasValue ? _notifications.IsAppSeen(app.Value) : _notifications.HasSeenAnyApp;
        }

        private List<NotificationApp> LoadSeenApps()
        {
            List<NotificationApp> apps = new List<NotificationApp>();
            if (_settings.NotifySeenApps == null)
            {
                return apps;
            }

            for (int i = 0; i < _settings.NotifySeenApps.Count; i++)
            {
                NotificationApps.TryParse(_settings.NotifySeenApps[i], out NotificationApp app);
                apps.Add(app);
            }

            return apps;
        }

        private void OnAppSeen(NotificationApp app)
        {
            if (_settings.NotifySeenApps == null)
            {
                _settings.NotifySeenApps = new List<string>();
            }

            string key = NotificationApps.Get(app).Key;
            if (_settings.NotifySeenApps.Contains(key) == false)
            {
                _settings.NotifySeenApps.Add(key);
                Save();
            }
        }

        private bool IsMessengerWatched(string key)
        {
            return _settings.NotifyMutedApps == null || _settings.NotifyMutedApps.Contains(key) == false;
        }

        private void SetMessengerWatched(string key, bool isWatched)
        {
            if (_settings.NotifyMutedApps == null)
            {
                _settings.NotifyMutedApps = new List<string>();
            }

            _settings.NotifyMutedApps.Remove(key);
            if (isWatched == false)
            {
                _settings.NotifyMutedApps.Add(key);
            }
        }

        private void ApplyNotify()
        {
            if (_notifications == null)
            {
                return;
            }

            _notifications.IsSlackWatched = _settings.IsNotifySlack;
            _notifications.IsKakaoTalkWatched = _settings.IsNotifyKakaoTalk;
            _notifications.IsEtcWatched = _settings.IsNotifyEtc;
            for (int i = 0; i < NotificationApps.All.Count; i++)
            {
                NotificationApps.Info info = NotificationApps.All[i];
                if (info.App != NotificationApp.Slack && info.App != NotificationApp.KakaoTalk)
                {
                    _notifications.SetAppWatched(info.App, IsMessengerWatched(info.Key));
                }
            }
            _notifications.IsContentShown = _settings.IsNotifyContentShown;
            _notifications.IsQuietInFocus = _settings.IsNotifyQuietInFocus;
            _notifications.PokeMinutes = _settings.NotifyPokeMinutes;
            _notifications.IsHeadBadgesShown = _settings.IsNotifyHeadBadges;
            _notifications.IsEnabled = _settings.IsNotifyEnabled;
        }

        private void OnIgnoreRulesChanged()
        {
            _settings.NotifyIgnoreRules = _notifications.IgnoreList.Capture();
            Save();
        }

        //== 알림 탭의 '이 앱 알림 끄기': 그 앱의 설정 줄을 끈 것과 같다
        private void OnAppMuteRequested(NotificationApp app)
        {
            switch (app)
            {
                case NotificationApp.Slack:
                    SetNotify(() => _settings.IsNotifySlack = false);
                    break;
                case NotificationApp.KakaoTalk:
                    SetNotify(() => _settings.IsNotifyKakaoTalk = false);
                    break;
                case NotificationApp.Default:
                case NotificationApp.Etc:
                    SetNotify(() => _settings.IsNotifyEtc = false);
                    break;
                default:
                    string key = NotificationApps.Get(app).Key;
                    SetNotify(() => SetMessengerWatched(key, false));
                    break;
            }
        }

        private void ClearIgnoredNotifications()
        {
            _notifications?.IgnoreList.Clear();
        }

        //== "카카오톡 · 홍길동, 슬랙 · #일반 외 3개". 없으면 무시하는 법 안내
        private string DescribeIgnoredNotifications()
        {
            NotificationIgnoreList list = _notifications != null ? _notifications.IgnoreList : null;
            if (list == null || list.Count == 0)
            {
                return Texts.Get("settings.notify_ignored.none");
            }

            const int shown = 4;
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            for (int i = 0; i < list.Count && i < shown; i++)
            {
                NotificationIgnoreRule rule = list.Rules[i];
                NotificationApps.TryParse(rule.App, out NotificationApp app);
                if (builder.Length > 0)
                {
                    builder.Append(", ");
                }

                builder.Append(NotificationController.GetAppName(app)).Append(" · ").Append(UiControls.OneLine(rule.Title));
            }

            return list.Count > shown ? Texts.Format("settings.notify_ignored.list_more", builder.ToString(), list.Count - shown) : builder.ToString();
        }

        private void SetLanguage(int index)
        {
            if (_localization != null && index >= 0 && index < _languageCodes.Count)
            {
                _localization.SetLanguage(_languageCodes[index]);
            }
        }

        private void SetMonitor(int index)
        {
            if (_window == null || index < 0 || index >= DesktopSpace.Monitors.Count)
            {
                return;
            }

            _window.SetOverlayArea(DesktopOverlayArea.MonitorByIndex, index);

            //== 창이 새 모니터로 옮겨 카메라가 맞춰진 뒤에 캐릭터를 그 모니터 구석으로 옮긴다
            if (_placement != null)
            {
                _placement.ResetPositionLater();
            }
        }

        private void SetAmbient(bool value)
        {
            _settings.IsAmbientEnabled = value;
            if (_ambient != null)
            {
                _ambient.IsWalkEnabled = value;
            }

            Save();
        }

        private void SetCursorCharm(bool value)
        {
            _settings.IsCursorCharm = value;
            if (_cursorCharm != null)
            {
                _cursorCharm.IsShown = value;
            }

            Save();
        }

        private void SetGlanceOnClick(bool value)
        {
            _settings.IsGlanceOnClick = value;
            BubblePresenter.IsGlanceEnabled = value;
            Save();
        }

        private void SetTaskbarAttached(bool value)
        {
            _settings.IsTaskbarAttached = value;
            if (_placement != null)
            {
                _placement.IsTaskbarAttached = value;
            }

            Save();
        }

        private void SetCharacterScale(int index)
        {
            _settings.CharacterScale = CharacterScales[Mathf.Clamp(index, 0, CharacterScales.Length - 1)];
            if (_placement != null)
            {
                _placement.SetScale(_settings.CharacterScale);
            }

            Save();
        }

        //== 묶기 전 탭 키 → 지금 탭 키
        private static string MapPageKey(string titleKey)
        {
            switch (titleKey)
            {
                case "settings.tab.ai":
                case "settings.tab.work":
                    return "settings.tab.work_todo";
                case "settings.tab.secret":
                case "settings.tab.backup":
                    return "settings.tab.data_security";
                case "settings.tab.display":
                    return "settings.section.display";
                case "settings.tab.hotkey":
                    return "settings.tab.general";
                case "settings.tab.notification":
                    return "settings.tab.sound";
                default:
                    return titleKey;
            }
        }

        //== '회사에서 써요': 켜면 회사에서 쓰기 좋은 값으로 한꺼번에 바꾼다(끄더라도 되돌리지 않고, 각 값은 따로 바꿀 수 있다)
        private void SetWorkplace(bool value)
        {
            _settings.IsWorkplace = value;
            if (value)
            {
                _settings.IsNotifyContentShown = false;
                _settings.NotifyPokeMinutes = 0;
                _settings.IsBackgroundMuted = true;
                _settings.IsAmbientEnabled = false;
                ApplyAll();
            }

            Save();
        }

        //== 백업 폴더가 OneDrive 아래인데 비밀 모드가 꺼져 있으면 클라우드로 평문이 올라갈 수 있음을 알린다
        private static bool IsBackupInCloudUnprotected()
        {
            string folder = BackupService.GetDefaultFolder();
            return SecretVault.IsEnabled == false && string.IsNullOrEmpty(folder) == false && folder.IndexOf("OneDrive", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void OpenFolder(string folder)
        {
            try
            {
                System.IO.Directory.CreateDirectory(folder);
                Application.OpenURL(new Uri(folder).AbsoluteUri);
            }
            catch (Exception exception)
            {
                Log.Warning($"[Settings] 폴더를 열지 못했다: {exception.Message}");
            }
        }

        private void SetIdleSleep(int index)
        {
            _settings.IdleSleepMinutes = IdleSleepMinutes[Mathf.Clamp(index, 0, IdleSleepMinutes.Length - 1)];
            if (_secret != null)
            {
                _secret.IdleSleepMinutes = _settings.IdleSleepMinutes;
            }

            Save();
        }

        private void SetImminent(int index)
        {
            _settings.ImminentMinutes = ImminentMinutes[Mathf.Clamp(index, 0, ImminentMinutes.Length - 1)];
            if (_imminent != null)
            {
                _imminent.LeadMinutes = _settings.ImminentMinutes;
            }

            Save();
        }

        //== 기본 알람 소리 선택지: 소리들 + 없음. 이름은 언어가 바뀌면 다시 만든다
        private IReadOnlyList<string> GetAlarmSoundOptions()
        {
            if (_alarmSoundOptionsVersion == Texts.Version && _alarmSoundOptions.Count > 0)
            {
                return _alarmSoundOptions;
            }

            _alarmSoundOptionsVersion = Texts.Version;
            _alarmSoundOptions.Clear();
            _alarmSoundValues.Clear();
            if (_audio == null)
            {
                return _alarmSoundOptions;
            }

            for (int i = 0; i < _audio.Ids.Count; i++)
            {
                _alarmSoundValues.Add(_audio.Ids[i]);
            }

            _alarmSoundValues.Add(AlarmSounds.None);
            for (int i = 0; i < _alarmSoundValues.Count; i++)
            {
                _alarmSoundOptions.Add(_audio.GetLabel(_alarmSoundValues[i]));
            }

            return _alarmSoundOptions;
        }

        private int GetAlarmSoundIndex()
        {
            if (_alarmSoundValues.Count == 0)
            {
                GetAlarmSoundOptions();
            }

            return Mathf.Max(0, _alarmSoundValues.IndexOf(_settings.AlarmSound));
        }

        private void SetAlarmSound(int index)
        {
            if (index < 0 || index >= _alarmSoundValues.Count)
            {
                return;
            }

            _settings.AlarmSound = _alarmSoundValues[index];
            if (_audio != null)
            {
                _audio.DefaultAlarmSound = _settings.AlarmSound;
                _audio.Preview(_settings.AlarmSound);
            }

            Save();
        }

        private void SetAlarmRepeat(bool value)
        {
            _settings.IsAlarmRepeat = value;
            if (_ringer != null)
            {
                _ringer.IsRepeatUntilConfirmed = value;
            }

            Save();
        }

        /// <summary>첫 실행 안내를 처음 쪽부터 엽니다(설정의 '안내 다시 보기'). 설정 창은 닫습니다.</summary>
        public void ShowOnboarding()
        {
            if (_onboarding == null)
            {
                return;
            }

            _view?.Close();
            _onboarding.Open(BuildOnboardingSteps());
        }

        //== 첫 실행 안내 세 쪽: ① 인사·언어·회사에서 써요 ② 고양이 누르는 법·메신저 알림 ③ 한 줄로 적어 보기.
        //== 쪽마다 바로 바꿀 설정은 설정 창과 같은 읽기·쓰기 함수를 쓴다. 설명보다 직접 해 보게 하려고 마지막에 빠른 입력을 연다
        private IReadOnlyList<OnboardingStep> BuildOnboardingSteps()
        {
            SettingsPage welcome = new SettingsPage("onboarding.welcome.title")
                .Choice("settings.language", null, () => Options(_languageOptions), GetLanguageIndex, SetLanguage, () => _localization != null && _languageCodes.Count > 0)
                .Toggle("settings.workplace", "settings.workplace.desc", () => _settings.IsWorkplace, SetWorkplace)
                .Toggle("settings.launch_on_startup", null, () => _window != null && _window.Settings.launchOnStartup, value => _window?.SetLaunchOnStartup(value), () => _window != null && DesktopStartup.IsSupported);

            SettingsPage cat = new SettingsPage("onboarding.v2.cat.title")
                .Toggle("settings.notify_enabled", "settings.notify_enabled.desc", () => _settings.IsNotifyEnabled, value => SetNotify(() => _settings.IsNotifyEnabled = value), CanNotify);

            SettingsPage tryIt = new SettingsPage("onboarding.v2.try.title")
                .Hotkey("settings.hotkey.quick_entry", null, () => GetHotkey(HotkeyController.Command.QuickEntry), binding => SetHotkey(HotkeyController.Command.QuickEntry, binding), () => _hotkeys != null);

            return new[]
            {
                new OnboardingStep("onboarding.welcome.title", "onboarding.v2.welcome.body", welcome),
                new OnboardingStep("onboarding.v2.cat.title", "onboarding.v2.cat.body", cat),
                new OnboardingStep("onboarding.v2.try.title", "onboarding.v2.try.body", tryIt)
            };
        }

        private void OnOnboardingFinished()
        {
            if (_settings.HasSeenOnboarding)
            {
                return;
            }

            _settings.HasSeenOnboarding = true;
            Save();

            //== 처음 한 번은 끝나자마자 빠른 입력을 열어 바로 한 줄 적어 보게 한다
            QuickEntryController quickEntry = FindAnyObjectByType<QuickEntryController>();
            if (quickEntry != null)
            {
                quickEntry.Open();
            }
        }

        private HotkeyBinding GetHotkey(HotkeyController.Command command)
        {
            return _hotkeys != null ? _hotkeys.Get(command) : HotkeyBinding.None;
        }

        //== 받아들이지 못하면 이유 글 키
        private string SetHotkey(HotkeyController.Command command, HotkeyBinding binding)
        {
            string errorKey = _hotkeys.Set(command, binding);
            if (errorKey != null)
            {
                return errorKey;
            }

            string text = binding.ToString();
            switch (command)
            {
                case HotkeyController.Command.QuickEntry:
                    _settings.QuickEntryHotkey = text;
                    break;
                case HotkeyController.Command.Dashboard:
                    _settings.DashboardHotkey = text;
                    break;
                case HotkeyController.Command.Search:
                    _settings.SearchHotkey = text;
                    break;
                case HotkeyController.Command.DismissAlarm:
                    _settings.AlarmDismissHotkey = text;
                    break;
            }

            Save();
            return null;
        }

        private void ResetHotkeys()
        {
            AppSettings defaults = new AppSettings();
            _settings.QuickEntryHotkey = defaults.QuickEntryHotkey;
            _settings.DashboardHotkey = defaults.DashboardHotkey;
            _settings.SearchHotkey = defaults.SearchHotkey;
            _settings.AlarmDismissHotkey = defaults.AlarmDismissHotkey;
            ApplyHotkeys();
            Save();
        }

        //== 저장된 글을 단축키로. 겹치지 않게 먼저 모두 비운 뒤 넣고, 읽지 못하거나 겹치면 그 동작은 끈다
        private void ApplyHotkeys()
        {
            if (_hotkeys == null)
            {
                return;
            }

            _hotkeys.Set(HotkeyController.Command.QuickEntry, HotkeyBinding.None);
            _hotkeys.Set(HotkeyController.Command.Dashboard, HotkeyBinding.None);
            _hotkeys.Set(HotkeyController.Command.Search, HotkeyBinding.None);
            _hotkeys.Set(HotkeyController.Command.DismissAlarm, HotkeyBinding.None);
            ApplyHotkey(HotkeyController.Command.QuickEntry, _settings.QuickEntryHotkey);
            ApplyHotkey(HotkeyController.Command.Dashboard, _settings.DashboardHotkey);
            ApplyHotkey(HotkeyController.Command.Search, _settings.SearchHotkey);
            ApplyHotkey(HotkeyController.Command.DismissAlarm, _settings.AlarmDismissHotkey);
        }

        private void ApplyHotkey(HotkeyController.Command command, string text)
        {
            if (HotkeyBinding.TryParse(text, out HotkeyBinding binding) == false || _hotkeys.Set(command, binding) != null)
            {
                Log.Warning($"[Settings] 단축키 '{text}' 를 쓸 수 없어 {command} 단축키를 끈다.");
            }
        }

        private void SetAutoBackup(bool value)
        {
            _settings.IsAutoBackup = value;
            Save();
        }

        private string GetSyncPassword()
        {
            if (_syncPassword == null)
            {
                _syncPasswords = _syncPasswords ?? new SyncPasswordStore();
                _syncPassword = _syncPasswords.GetPassword();
            }

            return _syncPassword;
        }

        //== 기기마다 따로인 비밀 모드 비밀번호와 별개. 모든 기기에 같은 값을 넣어야 서로 읽힌다
        private void SetSyncPassword(string value)
        {
            _syncPasswords = _syncPasswords ?? new SyncPasswordStore();
            _syncPassword = value ?? string.Empty;
            _syncPasswords.SetPassword(_syncPassword);
            if (_app != null && _app.DriveSync != null)
            {
                _app.DriveSync.OnSyncPasswordChanged();
            }
        }

        //== 켤 때 바로 한 번 맞추며, 로그인이 없으면 브라우저로 로그인한다
        private void SetDriveSync(bool value)
        {
            _settings.IsDriveSync = value;
            Save();
            if (_app != null)
            {
                _app.SetDriveSyncEnabled(value, value);
            }
        }

        private void SetThemeMode(int index)
        {
            _settings.ThemeMode = Mathf.Clamp(index, 0, ThemeKeys.Length - 1);
            ApplyTheme();
            Save();
        }

        //== 화면 모드에 맞춰 밝은·어두운 팔레트를 고른다. 바뀌면 UiStyles 가 다음 OnGUI 에서 스타일을 새로 만든다
        private void ApplyTheme()
        {
            bool isDark = _settings.ThemeMode == ThemeSystem ? WindowsSystemTheme.IsAppsDark() : _settings.ThemeMode == ThemeDark;
            UiTheme.SetDark(isDark);
        }

        private void SetFontSize(int index)
        {
            _settings.FontSize = Mathf.Clamp(index, 0, FontFactors.Length - 1);
            UiScale.FontFactor = FontFactors[_settings.FontSize];
            Save();
        }

        private void SetUiScale(int index)
        {
            _settings.UiScale = UiScales[Mathf.Clamp(index, 0, UiScales.Length - 1)];
            UiScale.Factor = _settings.UiScale;
            Save();
        }

        private void SetVolume(float value)
        {
            if (_audio != null)
            {
                _audio.Volume = value;
            }
        }

        private void SetSound(Action change)
        {
            change();
            ApplySounds();
            Save();
        }

        private void ApplySounds()
        {
            if (_audio == null)
            {
                return;
            }

            _audio.IsUiSoundEnabled = _settings.IsUiSound;
            _audio.IsCharacterSoundEnabled = _settings.IsCharacterSound;
            _audio.IsNotifySoundEnabled = _settings.IsNotifySound;
        }

        private void SetBackgroundMuted(bool value)
        {
            _settings.IsBackgroundMuted = value;
            if (_audio != null)
            {
                _audio.IsBackgroundMuted = value;
            }

            Save();
        }

        #endregion

        #region Private Helpers - Tray, Save

        //== 트레이의 기본 항목 글을 현재 언어로 바꾸고, 설정·위치 초기화를 앱 항목으로 단다(라이브러리 기본 위치 초기화는 주 모니터 가운데라 숨긴다)
        private void RefreshTray()
        {
            if (_window == null || Texts.IsReady == false)
            {
                return;
            }

            DesktopTrayLabels labels = new DesktopTrayLabels();
            labels.alwaysOnTop = Texts.Get("tray.always_on_top");
            labels.showInTaskbar = Texts.Get("tray.show_in_taskbar");
            labels.clickThrough = Texts.Get("tray.click_through");
            labels.resetPosition = string.Empty;
            labels.opacity = Texts.Get("tray.opacity");
            labels.launchOnStartup = Texts.Get("tray.launch_on_startup");
            labels.quit = Texts.Get("menu.quit");
            _window.SetTrayLabels(labels);

            DesktopTray.ClearItems();
            if (_tray != null)
            {
                DesktopTray.AddItem(Texts.Get("tray.show_character"), _tray.ToggleHidden, () => _tray.IsHidden == false);
            }

            if (_workMode != null)
            {
                DesktopTray.AddItem(Texts.Get("menu.rest"), _workMode.ToggleRest, () => _workMode.IsResting);
            }

            DesktopTray.AddItem(Texts.Get("menu.settings"), Open);
            DesktopTray.AddItem(Texts.Get("settings.reset_position"), ResetCharacterPosition, null, () => _placement != null);
        }

        private static AppSettings Load()
        {
            LoadResult<AppSettings> result = SaveManager.Default.Load<AppSettings>(SaveKey);
            return result.IsSuccess && result.Value != null ? result.Value : new AppSettings();
        }

        private void Save()
        {
            SaveResult result = SaveManager.Default.Save(SaveKey, _settings);
            if (result.IsSuccess == false)
            {
                Log.Error($"[Settings] 설정 저장 실패({result.Status}).");
            }
        }

        #endregion
    }
}
