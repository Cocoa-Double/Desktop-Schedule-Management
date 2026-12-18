using System;
using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Focus;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 집중 타이머를 돌리고 캐릭터 반응을 붙입니다. 설정은 로컬에 저장합니다. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 매 프레임 FocusTimer.Tick 을 불러 끝난 단계를 마무리합니다. 메뉴와 화면은 Timer 로 상태를 읽고 Start·Pause·Skip 을 부르며, 중지는 이 컴포넌트의 Stop 을 부릅니다.
    /// </para>
    /// <para>
    /// 캐릭터 반응: 휴식이 시작되면 CharacterDirector 에 쉬는 중이라고 알려 엎드려 졸게 하고, 휴식이 끝나거나 중지하면 일어나게 합니다.
    /// 눕기·일어나기 애니메이션과 다른 반응과의 우선순위는 CharacterDirector 가 정합니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class FocusController : MonoBehaviour
    {
        #region Constants

        private const string SettingsSaveKey = "focus_settings";

        #endregion

        #region Fields

        [Tooltip("반응할 캐릭터. 비우면 반응하지 않습니다.")]
        [SerializeField]
        private CharacterDirector _director;

        private FocusTimer _timer;

        #endregion

        #region Events

        /// <summary>단계가 끝났습니다(두 번째 값: 끝까지 마쳤는지). 말풍선 등 다른 표시를 붙일 때 씁니다.</summary>
        public event Action<FocusPhase, bool> PhaseFinished;

        #endregion

        #region Properties

        /// <summary>집중 타이머. Awake 이후부터 쓸 수 있습니다.</summary>
        public FocusTimer Timer
        {
            get { return _timer; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            _timer = new FocusTimer(SystemClock.Default, LoadSettings());
            _timer.PhaseStarted += OnPhaseStarted;
            _timer.PhaseFinished += OnPhaseFinished;
        }

        private void OnDestroy()
        {
            if (_timer != null)
            {
                _timer.PhaseStarted -= OnPhaseStarted;
                _timer.PhaseFinished -= OnPhaseFinished;
            }
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            _timer.Tick();
        }

        #endregion

        #region Public API

        /// <summary>설정을 바꾸고 저장합니다. 다음에 시작하는 단계부터 적용됩니다.</summary>
        public void SaveSettings(FocusSettings settings)
        {
            _timer.ApplySettings(settings);
            SaveResult result = SaveManager.Default.Save(SettingsSaveKey, _timer.Settings);
            if (result.IsSuccess == false)
            {
                Log.Error($"[Focus] 설정 저장 실패({result.Status}).");
            }
        }

        /// <summary>타이머를 멈춥니다. 휴식 중이었으면 캐릭터를 깨웁니다. 메뉴·화면은 Timer.Stop 대신 이것을 부릅니다.</summary>
        public void Stop()
        {
            _timer.Stop();
            if (_director != null)
            {
                _director.SetFocusResting(false);
            }
        }

        #endregion

        #region Private Helpers

        private static FocusSettings LoadSettings()
        {
            LoadResult<FocusSettings> result = SaveManager.Default.Load<FocusSettings>(SettingsSaveKey);
            return result.IsSuccess ? result.Value : new FocusSettings();
        }

        private void OnPhaseStarted(FocusPhase phase)
        {
            Log.Info($"[Focus] {FocusText.GetPhaseLabel(phase)} 시작 ({FocusText.FormatRemaining(_timer.Remaining)}).");

            if (_director != null)
            {
                _director.SetFocusResting(phase == FocusPhase.ShortBreak || phase == FocusPhase.LongBreak);
            }
        }

        private void OnPhaseFinished(FocusPhase phase, bool isCompleted)
        {
            Log.Info($"[Focus] {FocusText.GetPhaseLabel(phase)} {(isCompleted ? "끝" : "건너뜀")}. 오늘 집중 {_timer.CompletedToday}회.");

            //== 휴식이 끝나면 일어난다. 다음 단계가 바로 휴식으로 시작되면 OnPhaseStarted 가 다시 눕힌다
            bool isBreak = phase == FocusPhase.ShortBreak || phase == FocusPhase.LongBreak;
            if (_director != null && isBreak)
            {
                _director.SetFocusResting(false);
            }

            PhaseFinished?.Invoke(phase, isCompleted);
        }

        #endregion
    }
}
