using System;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Core.Focus
{
    /// <summary>
    /// 집중 타이머(뽀모도로). 집중 → 휴식을 반복하고, 정해진 횟수마다 긴 휴식을 둔다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 타이머 스레드는 없다. 호출 측이 매 프레임(또는 자주) Tick 을 부르면 끝난 단계를 마무리한다.
    /// 끝 시각을 기준으로 재므로 PC 가 절전에 들어갔다 깨어나도 정확하다. 오래 잠들었다 깨면 그 단계를 한 번 끝내고,
    /// 다음 단계를 자동으로 시작하는 설정이면 깨어난 지금부터 시작한다(밀린 단계를 몰아서 끝내지 않는다).
    /// </para>
    /// <para>
    /// 집중을 끝까지 마치면 오늘 집중 횟수가 오른다. 건너뛴 집중은 세지 않는다. 날짜가 바뀌면 오늘 횟수는 0부터 다시 센다.
    /// 설정을 바꾸면 다음에 시작하는 단계부터 적용된다.
    /// </para>
    /// </remarks>
    public sealed class FocusTimer
    {
        #region Fields

        private readonly IClock _clock;
        private FocusSettings _settings;

        private FocusPhase _phase = FocusPhase.Idle;
        private FocusPhase _nextPhase = FocusPhase.Focus;

        private long _endTicks;
        private long _durationTicks;

        private bool _isPaused;
        private long _pausedRemainingTicks;

        //== 긴 휴식 이후로 마친 집중 수. 긴 휴식을 고르는 데 쓴다
        private int _streak;

        private int _completedToday;
        private DateTime _countDate;

        #endregion

        #region Events

        /// <summary>단계가 시작되었다.</summary>
        public event Action<FocusPhase> PhaseStarted;

        /// <summary>단계가 끝났다. 두 번째 값은 끝까지 마쳤는지(false 면 건너뜀).</summary>
        public event Action<FocusPhase, bool> PhaseFinished;

        /// <summary>일시정지 상태가 바뀌었다.</summary>
        public event Action<bool> PauseChanged;

        #endregion

        #region Properties

        public FocusPhase Phase
        {
            get { return _phase; }
        }

        /// <summary>멈춰 있을 때 다음에 시작할 단계. 돌고 있을 때는 지금 단계가 끝난 뒤의 단계.</summary>
        public FocusPhase NextPhase
        {
            get { return _phase == FocusPhase.Idle ? _nextPhase : GetFollowingPhase(_phase, _streak + (_phase == FocusPhase.Focus ? 1 : 0)); }
        }

        public bool IsRunning
        {
            get { return _phase != FocusPhase.Idle; }
        }

        public bool IsPaused
        {
            get { return _isPaused; }
        }

        public bool IsBreak
        {
            get { return _phase == FocusPhase.ShortBreak || _phase == FocusPhase.LongBreak; }
        }

        /// <summary>남은 시간. 멈춰 있으면 0.</summary>
        public TimeSpan Remaining
        {
            get
            {
                if (_phase == FocusPhase.Idle)
                {
                    return TimeSpan.Zero;
                }

                long remaining = _isPaused ? _pausedRemainingTicks : _endTicks - _clock.Now.Ticks;
                return TimeSpan.FromTicks(Math.Max(0, remaining));
            }
        }

        /// <summary>지금 단계의 진행률(0~1). 멈춰 있으면 0.</summary>
        public float Progress
        {
            get
            {
                if (_phase == FocusPhase.Idle || _durationTicks <= 0)
                {
                    return 0f;
                }

                double done = 1.0 - (double)Remaining.Ticks / _durationTicks;
                return (float)Math.Min(1.0, Math.Max(0.0, done));
            }
        }

        /// <summary>오늘 끝까지 마친 집중 수.</summary>
        public int CompletedToday
        {
            get
            {
                RollDate();
                return _completedToday;
            }
        }

        public FocusSettings Settings
        {
            get { return _settings; }
        }

        #endregion

        #region Initialization

        public FocusTimer(IClock clock, FocusSettings settings = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            ApplySettings(settings);
            _countDate = _clock.Now.Date;
        }

        #endregion

        #region Public API

        /// <summary>설정을 바꾼다. 범위를 벗어난 값은 고친다. 다음에 시작하는 단계부터 적용된다.</summary>
        public void ApplySettings(FocusSettings settings)
        {
            _settings = settings != null ? settings.Clone() : new FocusSettings();
            _settings.Clamp();
        }

        /// <summary>단계를 지금부터 시작한다. 돌고 있던 단계는 끝난 것으로 치지 않고 버린다. Idle 이면 Stop 과 같다.</summary>
        public void Start(FocusPhase phase)
        {
            if (phase == FocusPhase.Idle)
            {
                Stop();
                return;
            }

            _phase = phase;
            _durationTicks = _settings.GetDuration(phase).Ticks;
            _endTicks = _clock.Now.Ticks + _durationTicks;
            SetPaused(false);
            PhaseStarted?.Invoke(phase);
        }

        /// <summary>멈춰 있으면 다음 단계(NextPhase)를 시작한다. 돌고 있으면 아무것도 하지 않는다.</summary>
        public void StartNext()
        {
            if (_phase == FocusPhase.Idle)
            {
                Start(_nextPhase);
            }
        }

        public void Pause()
        {
            if (_phase == FocusPhase.Idle || _isPaused)
            {
                return;
            }

            _pausedRemainingTicks = Math.Max(0, _endTicks - _clock.Now.Ticks);
            SetPaused(true);
        }

        public void Resume()
        {
            if (_phase == FocusPhase.Idle || _isPaused == false)
            {
                return;
            }

            _endTicks = _clock.Now.Ticks + _pausedRemainingTicks;
            SetPaused(false);
        }

        public void TogglePause()
        {
            if (_isPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }

        /// <summary>지금 단계를 건너뛰고 다음으로 넘어간다. 건너뛴 집중은 세지 않는다.</summary>
        public void Skip()
        {
            if (_phase != FocusPhase.Idle)
            {
                Finish(false);
            }
        }

        /// <summary>타이머를 멈춘다. 다음 시작은 집중부터. 오늘 횟수는 그대로 둔다.</summary>
        public void Stop()
        {
            if (_phase == FocusPhase.Idle)
            {
                return;
            }

            _phase = FocusPhase.Idle;
            _nextPhase = FocusPhase.Focus;
            _durationTicks = 0;
            SetPaused(false);
        }

        /// <summary>끝날 시각이 지났으면 지금 단계를 마무리한다. 마무리했으면 true.</summary>
        public bool Tick()
        {
            if (_phase == FocusPhase.Idle || _isPaused || _clock.Now.Ticks < _endTicks)
            {
                return false;
            }

            Finish(true);
            return true;
        }

        #endregion

        #region Private Helpers

        private void Finish(bool isCompleted)
        {
            FocusPhase finished = _phase;
            if (finished == FocusPhase.Focus && isCompleted)
            {
                _streak++;
                RollDate();
                _completedToday++;
            }

            //== 건너뛴 집중도 휴식으로 넘어간다. 긴 휴식 여부는 마친 집중 수로만 정한다
            FocusPhase next = GetFollowingPhase(finished, _streak);
            if (finished == FocusPhase.LongBreak)
            {
                _streak = 0;
            }

            _phase = FocusPhase.Idle;
            _nextPhase = next;
            _durationTicks = 0;
            SetPaused(false);
            PhaseFinished?.Invoke(finished, isCompleted);

            //== 이벤트 안에서 다른 단계를 시작했으면 그대로 둔다
            if (_phase != FocusPhase.Idle)
            {
                return;
            }

            bool isNextBreak = next == FocusPhase.ShortBreak || next == FocusPhase.LongBreak;
            if ((isNextBreak && _settings.AutoStartBreak) || (next == FocusPhase.Focus && _settings.AutoStartFocus))
            {
                Start(next);
            }
        }

        private FocusPhase GetFollowingPhase(FocusPhase phase, int streak)
        {
            if (phase != FocusPhase.Focus)
            {
                return FocusPhase.Focus;
            }

            int every = _settings.LongBreakEvery;
            return every > 0 && streak > 0 && streak % every == 0 ? FocusPhase.LongBreak : FocusPhase.ShortBreak;
        }

        private void SetPaused(bool isPaused)
        {
            if (_isPaused == isPaused)
            {
                return;
            }

            _isPaused = isPaused;
            PauseChanged?.Invoke(isPaused);
        }

        private void RollDate()
        {
            DateTime today = _clock.Now.Date;
            if (today != _countDate)
            {
                _countDate = today;
                _completedToday = 0;
            }
        }

        #endregion
    }
}
