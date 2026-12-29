using System;
using System.Globalization;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.UI.Theme;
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
        private Vector2 _scroll;
        private string _focusMinutes;
        private string _shortBreakMinutes;
        private string _longBreakMinutes;
        private string _longBreakEvery;
        private bool _autoStartBreak;
        private bool _autoStartFocus;
        private string _messageKey;

        //== 설정 줄 모양: 이름 글·작은 안내·진행 막대 칸. 바깥 여백은 입력 칸(TextField)과 같게 둔다. 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _formSource;
        private GUIStyle _formLabel;
        private GUIStyle _formMessage;
        private GUIStyle _barCell;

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

        /// <param name="contentWidth">탭 안쪽 너비. 설정을 펼치면 창 높이를 넘을 수 있어 다른 탭처럼 세로 스크롤 안에 이 너비로 그립니다.</param>
        public void Draw(UiStyles styles, float contentWidth)
        {
            _deferred.RunOnLayout();
            EnsureFormStyles(styles);
            float listWidth = UiControls.ListWidth(contentWidth, styles);
            _scroll = UiControls.BeginVerticalScroll(_scroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(listWidth));

            FocusPhase phase = _timer.Phase;
            string phaseLabel = phase == FocusPhase.Idle
                ? Texts.Format("focus.idle_next", FocusText.GetPhaseLabel(_timer.NextPhase))
                : FocusText.GetPhaseLabel(phase) + (_timer.IsPaused ? " · " + Texts.Get("focus.paused") : string.Empty);
            GUILayout.Label(phaseLabel, styles.Title);

            TimeSpan shown = phase == FocusPhase.Idle ? _timer.Settings.GetDuration(_timer.NextPhase) : _timer.Remaining;
            GUILayout.Label(FocusText.FormatRemaining(shown), styles.BigLabel, GUILayout.Height(styles.BigLabel.fontSize * 1.6f));

            //== 막대 좌우 끝을 아래 단추들의 바깥 끝(좌우 여백 4)에 맞춘다
            Rect bar = GUILayoutUtility.GetRect(GUIContent.none, _barCell, GUILayout.ExpandWidth(true), GUILayout.Height(styles.Px(10f)));
            UiControls.Progress(bar, _timer.Progress);
            GUILayout.Space(styles.Px(10f));

            DrawControls(styles, phase);

            GUILayout.Space(styles.Px(6f));
            GUILayout.Label(Texts.Format("focus.completed_today", _timer.CompletedToday), styles.MutedLabel);
            GUILayout.Space(styles.Px(10f));

            GUILayout.BeginHorizontal();
            if (UiControls.LayoutButton(Texts.Get(_isSettingsOpen ? "focus.settings_close" : "focus.settings_open"), styles.SmallButton, GUILayout.ExpandWidth(false)))
            {
                _deferred.Add(ToggleSettings);
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            if (_isSettingsOpen)
            {
                DrawSettings(styles, listWidth);
            }

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
        }

        #endregion

        #region Private Helpers - Draw

        //== 버튼 수가 상태에 따라 달라도 같은 이벤트 안에서 바뀌지 않도록 누른 동작은 미룬다
        private void DrawControls(UiStyles styles, FocusPhase phase)
        {
            float height = styles.Px(38f);
            GUILayout.BeginHorizontal();
            if (phase == FocusPhase.Idle)
            {
                if (UiControls.LayoutButton(Texts.Format("focus.start", FocusText.GetPhaseLabel(_timer.NextPhase)), styles.Button, GUILayout.Height(height)))
                {
                    _deferred.Add(_timer.StartNext);
                }

                if (_timer.NextPhase != FocusPhase.Focus && UiControls.LayoutButton(Texts.Get("focus.skip_break"), styles.SecondaryButton, GUILayout.Height(height)))
                {
                    _deferred.Add(() => _timer.Start(FocusPhase.Focus));
                }
            }
            else
            {
                if (UiControls.LayoutButton(Texts.Get(_timer.IsPaused ? "focus.resume" : "focus.pause"), styles.Button, GUILayout.Height(height)))
                {
                    _deferred.Add(_timer.TogglePause);
                }

                if (UiControls.LayoutButton(Texts.Get("focus.skip"), styles.SecondaryButton, GUILayout.Height(height)))
                {
                    _deferred.Add(_timer.Skip);
                }

                if (UiControls.LayoutButton(Texts.Get("focus.stop"), styles.SecondaryButton, GUILayout.Height(height)))
                {
                    _deferred.Add(_stop);
                }
            }

            GUILayout.EndHorizontal();
        }

        private void DrawSettings(UiStyles styles, float width)
        {
            _focusMinutes = NumberField(styles, Texts.Get("focus.setting.focus_minutes"), _focusMinutes);
            _shortBreakMinutes = NumberField(styles, Texts.Get("focus.setting.short_break_minutes"), _shortBreakMinutes);
            _longBreakMinutes = NumberField(styles, Texts.Get("focus.setting.long_break_minutes"), _longBreakMinutes);
            _longBreakEvery = NumberField(styles, Texts.Get("focus.setting.long_break_every"), _longBreakEvery);
            _autoStartBreak = SwitchField(styles, Texts.Get("focus.setting.auto_start_break"), _autoStartBreak);
            _autoStartFocus = SwitchField(styles, Texts.Get("focus.setting.auto_start_focus"), _autoStartFocus);

            //== [설정 저장] 저장했어요… — 안내 글을 단추와 같은 높이로 그려 단추 글과 한 줄에 선다.
            //== 안내 글은 단추 옆 남은 너비에서 줄을 바꾸고, 길어지면 높이가 글에 맞춰 늘어난다(고정 높이로 두면 두 줄째가 넘쳤음)
            float buttonHeight = styles.Px(34f);
            string saveLabel = Texts.Get("focus.settings_save");
            float messageWidth = width - UiControls.TextWidth(styles.Button, saveLabel) - styles.Button.margin.horizontal - _formMessage.margin.horizontal;
            GUILayout.BeginHorizontal();
            if (UiControls.LayoutButton(saveLabel, styles.Button, GUILayout.ExpandWidth(false), GUILayout.Height(buttonHeight)))
            {
                _deferred.Add(SaveSettings);
            }

            UiControls.WrappedLabel(_messageKey != null ? Texts.Get(_messageKey) : string.Empty, _formMessage, Mathf.Max(styles.Px(40f), messageWidth), buttonHeight);
            GUILayout.EndHorizontal();
        }

        //== 이름 ······ [숫자 칸]. 이름과 칸을 같은 높이·바깥 여백으로 그려 이름 글이 칸 글과 한 줄에 선다
        private string NumberField(UiStyles styles, string label, string value)
        {
            float h = styles.Px(UiControls.FieldHeight);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _formLabel, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(h));
            string text = GUILayout.TextField(value ?? string.Empty, 3, styles.TextField, GUILayout.Width(styles.Px(64f)), GUILayout.Height(h));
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

        //== 이름 ······ (스위치). 숫자 칸 줄과 같은 높이로, 스위치 칸 오른쪽 끝을 숫자 칸 오른쪽 끝에 맞춘다
        private bool SwitchField(UiStyles styles, string label, bool value)
        {
            float h = styles.Px(UiControls.FieldHeight);
            float switchWidth = styles.Px(64f);
            float switchHeight = styles.Px(UiControls.SwitchHeight);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _formLabel, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(h));
            Rect cell = GUILayoutUtility.GetRect(GUIContent.none, styles.TextField, GUILayout.Width(switchWidth), GUILayout.Height(h));
            Rect rect = new Rect(cell.x, Mathf.Round(cell.y + (cell.height - switchHeight) * 0.5f), switchWidth, switchHeight);
            bool result = UiControls.Switch(rect, value, styles);
            GUILayout.EndHorizontal();
            return result;
        }

        private void EnsureFormStyles(UiStyles styles)
        {
            if (_formSource == styles.TextField)
            {
                return;
            }

            _formSource = styles.TextField;
            RectOffset fieldMargin = styles.TextField.margin;
            _formLabel = styles.FormLabel;
            _formMessage = styles.CreateFormText(styles.SmallLabel, true);
            _barCell = new GUIStyle { margin = new RectOffset(fieldMargin.left, fieldMargin.right, 0, 0) };
        }

        #endregion

        #region Private Helpers - Settings

        private void ToggleSettings()
        {
            _isSettingsOpen = _isSettingsOpen == false;
            _messageKey = null;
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
            _messageKey = "focus.settings_saved";
        }

        private static int ParseOr(string text, int fallback)
        {
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : fallback;
        }

        #endregion
    }
}
