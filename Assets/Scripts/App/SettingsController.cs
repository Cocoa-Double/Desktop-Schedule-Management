using System.Collections.Generic;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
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
    /// 옵션: 언어, 모니터, 시작 시 실행, 항상 위, 위치 초기화(일반) · 자율 행동, 작업 표시줄에 붙이기, 캐릭터 크기(캐릭터) · 볼륨, 백그라운드 음소거(소리) · UI 크기(화면).
    /// 새 옵션은 BuildPages 에 줄을 더하고, 글은 Assets/Localization/UI.csv 에 키를 더합니다.
    /// </para>
    /// <para>
    /// 저장 위치는 옵션마다 다릅니다. 언어는 Localizer, 볼륨은 SoundManager, 모니터·시작 시 실행·항상 위는 DesktopWindow 가 저장하고,
    /// 나머지(AppSettings)는 SaveManager 의 "app_settings" 에 둡니다. UI 크기는 다른 화면이 그리기 전에 맞도록 Awake 에서 적용합니다.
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

        private AppSettings _settings;
        private DesktopWindow _window;

        //== 드롭다운 글. 언어나 모니터 구성이 바뀔 때만 다시 만든다
        private readonly List<string> _languageCodes = new List<string>();
        private readonly List<string> _languageOptions = new List<string>();
        private readonly List<string> _monitorOptions = new List<string>();
        private readonly List<string> _characterScaleOptions = new List<string>();
        private readonly List<string> _uiScaleOptions = new List<string>();
        private int _optionsVersion = -1;
        private int _monitorSignature = -1;

        #endregion

        #region Properties

        public AppSettings Settings
        {
            get { return _settings; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            _settings = Load();
            UiScale.Factor = _settings.UiScale;
        }

        private void Start()
        {
            _window = DesktopWindow.Current;
            ApplyAll();

            if (_view != null)
            {
                _view.SetPages(BuildPages());
            }

            Texts.Changed += RefreshTray;
            RefreshTray();
        }

        private void OnDestroy()
        {
            Texts.Changed -= RefreshTray;
        }

        #endregion

        #region Public API

        /// <summary>설정 창을 엽니다. 바탕화면 창에 포커스를 가져옵니다.</summary>
        public void Open()
        {
            if (_view == null)
            {
                return;
            }

            _view.Open();
            DesktopWindow.Current?.Focus();
        }

        public void Toggle()
        {
            if (_view == null)
            {
                return;
            }

            if (_view.IsOpen)
            {
                _view.Close();
                return;
            }

            Open();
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
                .Choice("settings.language", null, GetLanguageOptions, GetLanguageIndex, SetLanguage, () => _localization != null && _languageCodes.Count > 0)
                .Choice("settings.monitor", "settings.monitor.desc", GetMonitorOptions, GetMonitorIndex, SetMonitor, CanChooseMonitor)
                .Toggle("settings.launch_on_startup", "settings.launch_on_startup.desc", () => _window != null && _window.Settings.launchOnStartup, value => _window?.SetLaunchOnStartup(value), () => _window != null && DesktopStartup.IsSupported)
                .Header("settings.section.window")
                .Toggle("settings.always_on_top", null, () => _window != null && _window.Settings.alwaysOnTop, value => _window?.SetAlwaysOnTop(value), () => _window != null)
                .Button("settings.reset_position", "settings.reset_position.desc", "settings.reset_position.button", ResetCharacterPosition, () => _placement != null);

            SettingsPage character = new SettingsPage("settings.tab.character")
                .Header("settings.section.behavior")
                .Toggle("settings.ambient", "settings.ambient.desc", () => _settings.IsAmbientEnabled, SetAmbient, () => _ambient != null)
                .Toggle("settings.taskbar_attach", "settings.taskbar_attach.desc", () => _settings.IsTaskbarAttached, SetTaskbarAttached, () => _placement != null)
                .Header("settings.section.graphics")
                .Choice("settings.character_scale", null, GetCharacterScaleOptions, () => NearestIndex(CharacterScales, _settings.CharacterScale), SetCharacterScale, () => _placement != null);

            SettingsPage sound = new SettingsPage("settings.tab.sound")
                .Header("settings.section.volume")
                .Slider("settings.volume", "settings.volume.desc", 0f, 1f, () => _audio != null ? _audio.Volume : 1f, SetVolume, value => Texts.Format("settings.percent", Mathf.RoundToInt(value * 100f)), () => _audio != null)
                .Toggle("settings.background_mute", "settings.background_mute.desc", () => _settings.IsBackgroundMuted, SetBackgroundMuted, () => _audio != null);

            SettingsPage display = new SettingsPage("settings.tab.display")
                .Header("settings.section.graphics")
                .Choice("settings.ui_scale", "settings.ui_scale.desc", GetUiScaleOptions, () => NearestIndex(UiScales, _settings.UiScale), SetUiScale);

            return new[] { general, character, sound, display };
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

        private IReadOnlyList<string> GetLanguageOptions()
        {
            RefreshOptions();
            return _languageOptions;
        }

        private IReadOnlyList<string> GetMonitorOptions()
        {
            RefreshOptions();
            return _monitorOptions;
        }

        private IReadOnlyList<string> GetCharacterScaleOptions()
        {
            RefreshOptions();
            return _characterScaleOptions;
        }

        private IReadOnlyList<string> GetUiScaleOptions()
        {
            RefreshOptions();
            return _uiScaleOptions;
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
            }

            UiScale.Factor = _settings.UiScale;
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
