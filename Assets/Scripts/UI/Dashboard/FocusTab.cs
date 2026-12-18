using System;
using System.Globalization;
using DesktopSchedule.Core.Focus;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 집중 탭. 남은 시간과 진행 막대, 시작·일시정지·건너뛰기·중지 버튼, 오늘 집중 횟수, 설정을 보여 줍니다.
    /// </summary>
    /// <remarks>
    /// 중지와 설정 저장은 앱이 넘긴 함수로 합니다(중지 때 캐릭터를 깨우고, 설정은 파일에 저장해야 하므로).
    /// 설정 칸은 숫자만 받고, 저장을 누르면 다음에 시작하는 단계부터 적용됩니다.
    /// </remarks>
    public sealed class FocusTab
    {
        #region Fields

        private readonly FocusTimer _timer;
        private readonly Action _stop;
        private readonly Action<FocusSettings> _saveSettings;
        private readonly DeferredActions _deferred = new DeferredActions();

        private bool _isSettingsOpen;
        private string _focusMinutes;
        private string _shortBreakMinutes;
        private string _longBreakMinutes;
        private string _longBreakEvery;
        private bool _autoStartBreak;
        private bool _autoStartFocus;
        private string _message;

        #endregion

        #region Initialization

        /// <param name="timer">집중 타이머.</param>
        /// <param name="stop">중지 함수. 휴식 중이면 캐릭터를 깨웁니다.</param>
        /// <param name="saveSettings">설정 저장 함수.</param>
        public FocusTab(FocusTimer timer, Action stop, Action<FocusSettings> saveSettings)
        {
            _timer = timer ?? throw new ArgumentNullException(nameof(timer));
            _stop = stop ?? new Action(_timer.Stop);
            _saveSettings = saveSettings ?? new Action<FocusSettings>(_timer.ApplySettings);
        }

        #endregion

        #region Public API

        public void Draw(DashboardStyles styles)
        {
            _deferred.RunOnLayout();

            FocusPhase phase = _timer.Phase;
            string phaseLabel = phase == FocusPhase.Idle ? $"대기 · 다음은 {FocusText.GetPhaseLabel(_timer.NextPhase)}" : FocusText.GetPhaseLabel(phase) + (_timer.IsPaused ? " · 일시정지" : string.Empty);
            GUILayout.Label(phaseLabel, styles.Title);

            TimeSpan shown = phase == FocusPhase.Idle ? _timer.Settings.GetDuration(_timer.NextPhase) : _timer.Remaining;
            GUILayout.Label(FocusText.FormatRemaining(shown), styles.BigLabel, GUILayout.Height(styles.BigLabel.fontSize * 1.6f));

            Rect bar = GUILayoutUtility.GetRect(10f, 10f, GUILayout.ExpandWidth(true));
            DashboardStyles.DrawProgress(bar, _timer.Progress);
            GUILayout.Space(8f);

            DrawControls(styles, phase);

            GUILayout.Space(6f);
            GUILayout.Label($"오늘 집중 {_timer.CompletedToday}회", styles.MutedLabel);
            GUILayout.Space(10f);

            if (GUILayout.Button(_isSettingsOpen ? "설정 닫기" : "설정", styles.SmallButton, GUILayout.Width(80f)))
            {
                _deferred.Add(ToggleSettings);
            }

            if (_isSettingsOpen)
            {
                DrawSettings(styles);
            }
        }

        #endregion

        #region Private Helpers - Draw

        //== 버튼 수가 상태에 따라 달라도 같은 이벤트 안에서 바뀌지 않도록 누른 동작은 미룬다
        private void DrawControls(DashboardStyles styles, FocusPhase phase)
        {
            GUILayout.BeginHorizontal();
            if (phase == FocusPhase.Idle)
            {
                if (GUILayout.Button($"{FocusText.GetPhaseLabel(_timer.NextPhase)} 시작", styles.Button))
                {
                    _deferred.Add(_timer.StartNext);
                }

                if (_timer.NextPhase != FocusPhase.Focus && GUILayout.Button("휴식 없이 집중", styles.Button))
                {
                    _deferred.Add(() => _timer.Start(FocusPhase.Focus));
                }
            }
            else
            {
                if (GUILayout.Button(_timer.IsPaused ? "계속" : "일시정지", styles.Button))
                {
                    _deferred.Add(_timer.TogglePause);
                }

                if (GUILayout.Button("건너뛰기", styles.Button))
                {
                    _deferred.Add(_timer.Skip);
                }

                if (GUILayout.Button("중지", styles.Button))
                {
                    _deferred.Add(_stop);
                }
            }

            GUILayout.EndHorizontal();
        }

        private void DrawSettings(DashboardStyles styles)
        {
            _focusMinutes = NumberField(styles, "집중 (분)", _focusMinutes);
            _shortBreakMinutes = NumberField(styles, "짧은 휴식 (분)", _shortBreakMinutes);
            _longBreakMinutes = NumberField(styles, "긴 휴식 (분)", _longBreakMinutes);
            _longBreakEvery = NumberField(styles, "긴 휴식 간격 (집중 n회)", _longBreakEvery);
            _autoStartBreak = GUILayout.Toggle(_autoStartBreak, " 집중이 끝나면 휴식 바로 시작", styles.Toggle);
            _autoStartFocus = GUILayout.Toggle(_autoStartFocus, " 휴식이 끝나면 집중 바로 시작", styles.Toggle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("설정 저장", styles.Button, GUILayout.Width(100f)))
            {
                _deferred.Add(SaveSettings);
            }

            GUILayout.Label(_message ?? string.Empty, styles.MutedLabel);
            GUILayout.EndHorizontal();
        }

        private static string NumberField(DashboardStyles styles, string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, styles.Label, GUILayout.Width(170f));
            string text = GUILayout.TextField(value ?? string.Empty, 3, styles.TextField, GUILayout.Width(60f));
            GUILayout.EndHorizontal();

            //== 숫자만 남긴다
            System.Text.StringBuilder digits = new System.Text.StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsDigit(text[i]))
                {
                    digits.Append(text[i]);
                }
            }

            return digits.ToString();
        }

        #endregion

        #region Private Helpers - Settings

        private void ToggleSettings()
        {
            _isSettingsOpen = _isSettingsOpen == false;
            _message = null;
            if (_isSettingsOpen == false)
            {
                return;
            }

            FocusSettings settings = _timer.Settings;
            _focusMinutes = settings.FocusMinutes.ToString(CultureInfo.InvariantCulture);
            _shortBreakMinutes = settings.ShortBreakMinutes.ToString(CultureInfo.InvariantCulture);
            _longBreakMinutes = settings.LongBreakMinutes.ToString(CultureInfo.InvariantCulture);
            _longBreakEvery = settings.LongBreakEvery.ToString(CultureInfo.InvariantCulture);
            _autoStartBreak = settings.AutoStartBreak;
            _autoStartFocus = settings.AutoStartFocus;
        }

        private void SaveSettings()
        {
            FocusSettings settings = _timer.Settings.Clone();
            settings.FocusMinutes = ParseOr(_focusMinutes, settings.FocusMinutes);
            settings.ShortBreakMinutes = ParseOr(_shortBreakMinutes, settings.ShortBreakMinutes);
            settings.LongBreakMinutes = ParseOr(_longBreakMinutes, settings.LongBreakMinutes);
            settings.LongBreakEvery = ParseOr(_longBreakEvery, settings.LongBreakEvery);
            settings.AutoStartBreak = _autoStartBreak;
            settings.AutoStartFocus = _autoStartFocus;
            _saveSettings(settings);

            //== 범위를 벗어난 값은 타이머가 고치므로 고친 값을 다시 보여 준다
            _isSettingsOpen = false;
            ToggleSettings();
            _message = "저장했어요. 다음 단계부터 적용돼요.";
        }

        private static int ParseOr(string text, int fallback)
        {
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : fallback;
        }

        #endregion
    }
}
