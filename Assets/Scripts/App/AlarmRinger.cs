using DesktopSchedule.Core.Schedule;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 알람 소리를 냅니다. 한 번 울리거나, 설정에 따라 확인할 때까지 RepeatSeconds 마다 다시 울립니다. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 일정의 AlarmSound 가 기본이면 설정의 기본 소리, '없음' 이면 소리 없이 말풍선·캐릭터만 합니다.
    /// 반복은 말풍선을 누르거나 "확인"·"N분 뒤" 를 누르면(BubblePresenter 가 Stop) 멈추고, 그러지 않아도 MaxRingSeconds 가 지나면 멈춥니다.
    /// 새 알람이 오면 울리던 것은 멈추고 새 알람으로 바꿉니다.
    /// </para>
    /// <para>
    /// 울리는 동안은 백그라운드 음소거를 풉니다(AppAudio.SetAlarmAudible).
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class AlarmRinger : MonoBehaviour
    {
        #region Constants

        public const float MaxRingSeconds = 180f;

        #endregion

        #region Fields

        [SerializeField]
        private AppBootstrap _app;

        [SerializeField]
        private AppAudio _audio;

        [Tooltip("확인할 때까지 울릴 때 다시 울리는 간격(초).")]
        [SerializeField]
        private float _repeatSeconds = 15f;

        private string _ringingId;
        private float _nextRingTime;
        private float _stopTime;
        private bool _isRinging;

        #endregion

        #region Properties

        /// <summary>켜면 확인할 때까지 다시 울립니다. 설정 창이 넣습니다.</summary>
        public bool IsRepeatUntilConfirmed { get; set; }

        /// <summary>지금 울리는 중인지(반복 대기 포함).</summary>
        public bool IsRinging
        {
            get { return _isRinging; }
        }

        #endregion

        #region Initialization

        private void OnEnable()
        {
            if (_app != null)
            {
                _app.AlarmTriggered += OnAlarm;
            }
        }

        private void OnDisable()
        {
            if (_app != null)
            {
                _app.AlarmTriggered -= OnAlarm;
            }

            Stop();
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            if (_isRinging == false)
            {
                return;
            }

            if (Time.unscaledTime >= _stopTime)
            {
                Stop();
                return;
            }

            if (IsRepeatUntilConfirmed && Time.unscaledTime >= _nextRingTime)
            {
                _audio.PlayAlarm(_ringingId);
                _nextRingTime = Time.unscaledTime + Mathf.Max(3f, _repeatSeconds);
            }
        }

        #endregion

        #region Public API

        /// <summary>울림을 멈춥니다(확인·다시 알림·말풍선 클릭).</summary>
        public void Stop()
        {
            if (_isRinging == false)
            {
                return;
            }

            _isRinging = false;
            if (_audio != null)
            {
                _audio.StopAlarm(_ringingId);
                _audio.SetAlarmAudible(false);
            }

            _ringingId = null;
        }

        #endregion

        #region Private Helpers

        private void OnAlarm(ScheduleEntry entry)
        {
            Stop();

            //== 발표·화면 공유·방해 금지 중에는 울리지 않는다(말풍선만 제목 없이 뜬다)
            if (_audio == null || entry == null || entry.IsAlarmSilent || QuietMode.IsQuiet)
            {
                return;
            }

            _audio.SetAlarmAudible(true);
            _ringingId = _audio.PlayAlarm(entry.AlarmSound);
            if (_ringingId == null)
            {
                _audio.SetAlarmAudible(false);
                return;
            }

            _isRinging = true;
            _nextRingTime = Time.unscaledTime + Mathf.Max(3f, _repeatSeconds);

            //== 한 번만 울릴 때도 소리가 끝날 때까지는 음소거를 풀어 둔다
            _stopTime = Time.unscaledTime + (IsRepeatUntilConfirmed ? MaxRingSeconds : 3f);
        }

        #endregion
    }
}
