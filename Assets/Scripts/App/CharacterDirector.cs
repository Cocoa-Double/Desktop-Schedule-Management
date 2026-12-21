using System;
using DesktopSchedule.Character;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Interaction;
using DesktopSchedule.Platform.Windows;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 캐릭터 반응을 한곳에서 정합니다. 드래그·알람·클릭·쉬는 시간·자리 비움이 서로 끊지 않도록 우선순위를 둡니다. 캐릭터 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>드래그 중(가장 우선): 매달려 있습니다. 클릭 반응은 버리고, 알람은 내려놓은 뒤 이어서 재생합니다.</item>
    /// <item>자는 중에 들면: 깨지 않고 잠든 채 들려 갑니다. 시트에 Sleep Hang Clip 이 있으면 그것을, 없으면 졸기 그림을 그대로 둡니다. 내려놓아도 그대로 잡니다.
    /// 작업 표시줄에 붙이기가 켜져 있으면 떨어지는 동안은 잠든 채 매달린 그림 그대로 두고, 바닥에 닿은 뒤 졸기 그림으로 바꿉니다.</item>
    /// <item>알람: 쉬는 중이어도 일어나 알리고(doze_end → 알람), 끝나면 하던 상태로 돌아갑니다. 쉬는 중이었으면 doze_start 를 거쳐 다시 눕습니다.</item>
    /// <item>쉬는 중(집중 타이머 휴식, 자리 비움, 휴식 모드): 엎드려 좁니다. 클릭해도 깨지 않습니다. 눕고 일어날 때는 늘 doze_start·doze_end 를 거쳐 그림이 툭 바뀌지 않게 합니다.</item>
    /// <item>메시지 알림(notify, notify_poke): 서 있을 때만 합니다. 쉬는 중·드래그 중·알람 중이면 하지 않고 말풍선만 뜹니다.</item>
    /// <item>일정 임박(imminent): 메시지 알림과 같은 규칙. 시트에 애니메이션이 없으면 아무것도 하지 않습니다.</item>
    /// <item>클릭 반응: 서 있을 때만 합니다.</item>
    /// </list>
    /// <para>
    /// 자리 비움: PC 전체 입력이 Away Minutes 동안 없으면 졸기 시작하고, 마우스나 키보드를 다시 쓰면 일어납니다. 0 이면 끕니다.
    /// 반응할 애니메이션 이름은 인스펙터에서 바꿀 수 있습니다. Doze 동작에 doze(반복), Alarm 동작에 alarm(한 번)을 연결해 두어야 합니다.
    /// </para>
    /// </remarks>
    [RequireComponent(typeof(CharacterAnimator))]
    [DisallowMultipleComponent]
    public sealed class CharacterDirector : MonoBehaviour
    {
        #region Constants

        //== 입력이 이보다 최근이면 돌아온 것으로 본다
        private const double ReturnThresholdSeconds = 1.0;

        //== 자리 비움을 확인하는 간격
        private const float AwayCheckIntervalSeconds = 1f;

        #endregion

        #region Fields

        [Tooltip("끌기를 시작할 때 한 번 재생하고 Hang 으로 넘어갈 애니메이션.")]
        [SerializeField]
        private string _hangStartClip = "hang_start";

        [Tooltip("내려놓을 때 한 번 재생할 애니메이션. 놓은 순간의 매달림 프레임에 맞는 칸부터 시작합니다.")]
        [SerializeField]
        private string _hangEndClip = "hang_end";

        [Tooltip("왼쪽으로 흔들린 자세에서 내려놓을 때 쓸 애니메이션. 시트에 없으면 Hang End Clip 의 가까운 칸부터 재생합니다.")]
        [SerializeField]
        private string _hangEndLeftClip = "hang_end_left";

        [Tooltip("쉬기 시작할 때 한 번 재생하고 Doze 로 넘어갈 애니메이션.")]
        [SerializeField]
        private string _sleepStartClip = "doze_start";

        [Tooltip("쉬기가 끝날 때 한 번 재생하고 Idle 로 넘어갈 애니메이션.")]
        [SerializeField]
        private string _wakeClip = "doze_end";

        [Tooltip("자는 중에 들어 올렸을 때 반복할 애니메이션(잠든 채 매달림). 시트에 없으면 졸기 그림을 그대로 둡니다.")]
        [SerializeField]
        private string _sleepHangClip = "hang_sleep";

        [Tooltip("메시지 알림이 왔을 때 한 번 재생할 애니메이션.")]
        [SerializeField]
        private string _notifyClip = "notify";

        [Tooltip("안 읽은 알림을 재촉할 때 한 번 재생할 애니메이션.")]
        [SerializeField]
        private string _notifyPokeClip = "notify_poke";

        [Tooltip("일정이 곧 시작할 때 한 번 재생할 애니메이션.")]
        [SerializeField]
        private string _imminentClip = "imminent";

        [Tooltip("PC 입력이 이 시간(분) 동안 없으면 졸기 시작합니다. 0 이면 끕니다.")]
        [SerializeField]
        private float _awayMinutes = 5f;

        private CharacterAnimator _character;
        private CharacterPlacement _placement;
        private IUserActivity _activity;
        private float _nextAwayCheckTime;

        private bool _isDragging;
        private bool _isFocusResting;
        private bool _isAway;
        private bool _isModeResting;
        private bool _hasPendingAlarm;

        //== 마지막으로 보여 준 쉬는 상태. 바뀔 때만 일어나기·눕기 연출을 한다
        private bool _isShowingRest;

        //== 잠든 채 들고 있는지(깨어 있는 매달림을 쓰지 않음)
        private bool _isCarriedAsleep;

        //== 잠든 채 놓아 작업 표시줄로 떨어지는 중인지. 바닥에 닿으면 졸기 그림으로 바꾼다
        private bool _isLandingAsleep;

        #endregion

        #region Properties

        /// <summary>쉬는 중인지(집중 휴식, 자리 비움, 휴식 모드).</summary>
        public bool IsResting
        {
            get { return _isFocusResting || _isAway || _isModeResting; }
        }

        public bool IsDragging
        {
            get { return _isDragging; }
        }

        public CharacterAnimator Character
        {
            get { return _character; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            _character = GetComponent<CharacterAnimator>();
            _placement = GetComponent<CharacterPlacement>();
            _activity = new WindowsUserActivity();
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            if (_awayMinutes <= 0f || Time.unscaledTime < _nextAwayCheckTime)
            {
                return;
            }

            _nextAwayCheckTime = Time.unscaledTime + AwayCheckIntervalSeconds;
            TimeSpan idle = _activity.IdleTime;
            if (_isAway == false && idle.TotalMinutes >= _awayMinutes)
            {
                _isAway = true;
                RefreshRest();
            }
            else if (_isAway && idle.TotalSeconds < ReturnThresholdSeconds)
            {
                _isAway = false;
                RefreshRest();
            }
        }

        //== 떨어지기는 CharacterPlacement 가 같은 놓기 이벤트에서 시작하므로, 순서와 상관없이 프레임 끝에 바닥에 닿았는지 본다
        private void LateUpdate()
        {
            if (_isLandingAsleep == false || _isDragging || (_placement != null && _placement.IsFalling))
            {
                return;
            }

            _isLandingAsleep = false;

            //== 떨어지는 사이 알람·일어나기 등으로 다른 그림이 되었으면 그대로 둔다
            if (_character.CurrentClipName == _sleepHangClip)
            {
                _character.Play(CharacterMotion.Doze);
            }
        }

        #endregion

        #region Public API

        public void BeginDrag()
        {
            _isDragging = true;
            _isLandingAsleep = false;

            //== 들어 올리면 사용자가 돌아온 것이므로 자리 비움은 끝낸다. 집중 휴식은 내려놓은 뒤 다시 눕는다
            _isAway = false;

            //== 휴식 모드·집중 휴식으로 누워 자는 중이면 깨우지 않고 잠든 채 든다
            _isCarriedAsleep = IsResting && _isShowingRest;
            if (_isCarriedAsleep)
            {
                if (_character.HasClip(_sleepHangClip))
                {
                    _character.PlayClip(_sleepHangClip);
                }
                else if (IsLyingClip(_character.CurrentClipName) == false)
                {
                    //== 잠든 그림이 아니면(알람 뒤 등) 잠든 그림으로. 눕는 중이면 그대로 둔다
                    _character.Play(CharacterMotion.Doze);
                }

                return;
            }

            _character.PlayClipThen(_hangStartClip, CharacterMotion.Hang);
        }

        public void EndDrag()
        {
            _isDragging = false;
            bool wasCarriedAsleep = _isCarriedAsleep;
            _isCarriedAsleep = false;
            bool isResting = IsResting;
            bool hasAlarm = _hasPendingAlarm;
            _hasPendingAlarm = false;
            _character.RestMotion = isResting ? CharacterMotion.Doze : CharacterMotion.Idle;
            _isShowingRest = isResting;

            if (wasCarriedAsleep)
            {
                EndSleepingDrag(isResting, hasAlarm);
                return;
            }

            //== 놓은 순간 보이던 매달림 프레임과 이어지는 칸부터 내려놓는다(왼쪽으로 흔들렸으면 왼쪽용)
            HangDrop drop = HangDropPlanner.Choose(GetHangPhase(), _character.CurrentClipTime, _character.HasClip(_hangEndLeftClip));
            string clip = drop.IsLeft ? _hangEndLeftClip : _hangEndClip;
            string lieDown = isResting ? _sleepStartClip : null;
            if (hasAlarm)
            {
                //== 알람 뒤 쉬는 중이면 doze_start 를 거쳐 눕는다
                _character.PlaySequence(_character.RestMotion, drop.StartSeconds, clip, AlarmClip, lieDown);
            }
            else
            {
                //== 들려 있는 동안 쉬기 시작했으면 내려놓은 뒤 doze_start 를 거쳐 눕는다
                _character.PlaySequence(_character.RestMotion, drop.StartSeconds, clip, lieDown);
            }
        }

        /// <summary>클릭 반응. 서 있을 때만 재생합니다. 재생했으면 true.</summary>
        public bool PlayTouch(string clipName)
        {
            if (_isDragging || IsResting)
            {
                return false;
            }

            if (string.IsNullOrEmpty(clipName) == false && _character.SpriteAnimator.HasAnimation(clipName))
            {
                return _character.PlayClipThen(clipName, CharacterMotion.Idle);
            }

            return _character.Play(CharacterMotion.Interact);
        }

        /// <summary>메시지 알림 반응. 서 있을 때만 재생하며, 재생했으면 true.</summary>
        /// <param name="isPoke">안 읽은 알림 재촉이면 true(notify_poke), 새 알림이면 false(notify).</param>
        public bool PlayNotify(bool isPoke)
        {
            return PlayCue(isPoke ? _notifyPokeClip : _notifyClip);
        }

        /// <summary>일정 임박 반응. 서 있을 때만 재생하며, 재생했으면 true.</summary>
        public bool PlayImminent()
        {
            return PlayCue(_imminentClip);
        }

        /// <summary>일정 알람. 드래그 중이면 내려놓은 뒤 재생합니다.</summary>
        public void PlayAlarm()
        {
            if (_isDragging)
            {
                _hasPendingAlarm = true;
                return;
            }

            //== 자고 있으면 doze_end 로 일어나 알리고, 끝나면 doze_start 로 다시 눕는다
            if (_isShowingRest)
            {
                _character.PlaySequence(CharacterMotion.Doze, 0f, _wakeClip, AlarmClip, _sleepStartClip);
                return;
            }

            _character.Play(CharacterMotion.Alarm);
        }

        /// <summary>집중 타이머 휴식 상태. 휴식이 시작되면 눕고, 끝나면 일어납니다.</summary>
        public void SetFocusResting(bool isResting)
        {
            if (_isFocusResting == isResting)
            {
                return;
            }

            _isFocusResting = isResting;
            RefreshRest();
        }

        /// <summary>휴식 모드(WorkModeController). 켜지면 눕고, 꺼지면 일어납니다.</summary>
        public void SetModeResting(bool isResting)
        {
            if (_isModeResting == isResting)
            {
                return;
            }

            _isModeResting = isResting;
            RefreshRest();
        }

        #endregion

        #region Private Helpers

        private string AlarmClip
        {
            get { return _character.GetMotionClip(CharacterMotion.Alarm); }
        }

        //== 누워 있거나 눕는 중인 그림인지(잠든 채 들 때 그대로 둘지)
        private bool IsLyingClip(string clip)
        {
            return string.IsNullOrEmpty(clip) == false
                && (clip == _character.GetMotionClip(CharacterMotion.Doze) || clip == _sleepStartClip || clip == _sleepHangClip);
        }

        //== 잠든 채 들었다 놓을 때. 계속 쉬면 잠든 그림 그대로, 그사이 쉬기가 끝났으면 doze_end 로 일어난다
        private void EndSleepingDrag(bool isResting, bool hasAlarm)
        {
            string current = _character.CurrentClipName;
            bool isHangingAsleep = string.IsNullOrEmpty(current) == false && current == _sleepHangClip;

            if (hasAlarm)
            {
                _character.PlaySequence(_character.RestMotion, 0f, _wakeClip, AlarmClip, isResting ? _sleepStartClip : null);
            }
            else if (isResting == false)
            {
                _character.PlayClipThen(_wakeClip, CharacterMotion.Idle);
            }
            else if (isHangingAsleep)
            {
                if (_placement != null && _placement.IsTaskbarAttached)
                {
                    //== 작업 표시줄로 떨어지는 동안은 매달린 그림 그대로, 바닥에 닿으면 LateUpdate 에서 잠든 그림으로
                    _isLandingAsleep = true;
                }
                else
                {
                    //== 놓은 자리가 바닥이면 바로 잠든 그림으로
                    _character.Play(CharacterMotion.Doze);
                }
            }
        }

        private HangPhase GetHangPhase()
        {
            string current = _character.CurrentClipName;
            if (string.IsNullOrEmpty(current))
            {
                return HangPhase.None;
            }

            if (current == _hangStartClip)
            {
                return HangPhase.Lifting;
            }

            return current == _character.GetMotionClip(CharacterMotion.Hang) ? HangPhase.Swinging : HangPhase.None;
        }

        //== 서 있을 때만 하는 짧은 연출. 알람 그림은 끊지 않는다
        private bool PlayCue(string clip)
        {
            if (_isDragging || IsResting || string.IsNullOrEmpty(clip) || _character.SpriteAnimator.HasAnimation(clip) == false)
            {
                return false;
            }

            //== 알람이 우선이다. 알람 그림이 재생 중이면 끊지 않는다
            if (_character.CurrentClipName == _character.GetMotionClip(CharacterMotion.Alarm))
            {
                return false;
            }

            return _character.PlayClipThen(clip, CharacterMotion.Idle);
        }

        private void RefreshRest()
        {
            bool isResting = IsResting;
            _character.RestMotion = isResting ? CharacterMotion.Doze : CharacterMotion.Idle;

            //== 들고 있는 동안은 연출하지 않는다. 내려놓을 때 EndDrag 가 맞춘다
            if (_isDragging || isResting == _isShowingRest)
            {
                return;
            }

            _isShowingRest = isResting;
            if (isResting)
            {
                _character.PlayClipThen(_sleepStartClip, CharacterMotion.Doze);
            }
            else
            {
                _character.PlayClipThen(_wakeClip, CharacterMotion.Idle);
            }
        }

        #endregion
    }
}
