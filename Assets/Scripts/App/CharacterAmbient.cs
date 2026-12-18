using System;
using System.Collections.Generic;
using Cocoa.Lib.Desktop;
using DesktopSchedule.Character;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 아무 일도 없을 때 캐릭터가 스스로 움직입니다. 자율 행동을 켜면 가끔 걸어 다니고, 끄면 걷기 없이 제자리 딴짓(그루밍, 하품 등)만 합니다. 캐릭터 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 서 있는 그림(Idle)이 재생 중일 때만 움직입니다. 끌기·알람·클릭 반응·졸기 등 다른 반응이 시작되면 그쪽이 우선이고, 걷던 중이면 걷기를 멈춥니다.
    /// 걷기는 작업 영역 안에서만 하며, 끝에 닿으면 멈춥니다. 걷는 방향으로 몸을 돌리고(CharacterAnimator.Face), 멈춘 뒤에도 그 방향을 유지해
    /// 다른 애니메이션도 같은 쪽을 보고 그립니다. 그림이 원래 보는 방향은 CharacterAnimator 의 Is Art Facing Right 가 정합니다.
    /// </para>
    /// <para>
    /// 딴짓은 Idle Actions 목록에서 가중치로 고릅니다. 같은 딴짓은 연속으로 고르지 않고, 시트에 없는 애니메이션은 건너뜁니다(만든 것부터 바로 나옴).
    /// 밤(Night Hours)에는 졸림 표시(Is Sleepy)가 붙은 딴짓의 가중치를 Night Sleepy Multiplier 배로 올립니다.
    /// 커서가 캐릭터 가까이(Look Distance Pixels) 있으면 Look Chance 확률로 그쪽을 쳐다봅니다(look_left / look_right).
    /// look_left·look_right 는 그림 기준 방향이라, 뒤집혀 있으면 화면 방향과 반대 클립을 골라 화면에서 커서 쪽을 보게 합니다.
    /// </para>
    /// </remarks>
    [RequireComponent(typeof(CharacterAnimator))]
    [RequireComponent(typeof(CharacterDirector))]
    [RequireComponent(typeof(CharacterPlacement))]
    [DisallowMultipleComponent]
    public sealed class CharacterAmbient : MonoBehaviour
    {
        #region Nested Types

        [Serializable]
        public sealed class IdleAction
        {
            [Tooltip("재생할 애니메이션 이름(한 번 재생 후 Idle).")]
            public string Clip;

            [Tooltip("고를 확률의 비율. 0 이면 고르지 않습니다.")]
            [Min(0f)]
            public float Weight = 1f;

            [Tooltip("졸린 딴짓. 밤에는 가중치가 올라갑니다.")]
            public bool IsSleepy;

            public IdleAction()
            {
            }

            public IdleAction(string clip, float weight, bool isSleepy)
            {
                Clip = clip;
                Weight = weight;
                IsSleepy = isSleepy;
            }
        }

        #endregion

        #region Fields

        [Tooltip("가만히 있다가 다음 행동까지 기다릴 시간(초, 최소~최대).")]
        [SerializeField]
        private Vector2 _idleSeconds = new Vector2(12f, 40f);

        [Tooltip("행동할 때 걷기를 고를 확률(자율 행동이 켜졌을 때).")]
        [Range(0f, 1f)]
        [SerializeField]
        private float _walkChance = 0.4f;

        [Tooltip("한 번 걷는 시간(초, 최소~최대).")]
        [SerializeField]
        private Vector2 _walkSeconds = new Vector2(2f, 6f);

        [Tooltip("걷는 속도(초당 화면 픽셀, 크기 1배 기준).")]
        [SerializeField]
        private float _walkSpeedPixels = 60f;

        [Tooltip("제자리 딴짓 목록. 시트에 없는 이름은 건너뜁니다.")]
        [SerializeField]
        private List<IdleAction> _idleActions = new List<IdleAction>
        {
            new IdleAction("groom_paw", 1f, false),
            new IdleAction("groom_tail", 0.6f, false),
            new IdleAction("ear_flick", 2f, false),
            new IdleAction("shake_off", 1f, false),
            new IdleAction("yawn_small", 1f, true),
            new IdleAction("eye_rub", 1f, true),
            new IdleAction("nod_off", 0.5f, true),
            new IdleAction("sleeve_fix", 1f, false),
            new IdleAction("hair_fix", 1.5f, false)
        };

        [Tooltip("밤으로 볼 시각(시작 시, 끝 시). 22~6 이면 밤 10시부터 아침 6시 전까지.")]
        [SerializeField]
        private Vector2Int _nightHours = new Vector2Int(22, 6);

        [Tooltip("밤에 졸린 딴짓의 가중치에 곱할 값.")]
        [Min(1f)]
        [SerializeField]
        private float _nightSleepyMultiplier = 3f;

        [Tooltip("커서를 쳐다볼 애니메이션(화면 왼쪽, 오른쪽).")]
        [SerializeField]
        private string _lookLeftClip = "look_left";

        [SerializeField]
        private string _lookRightClip = "look_right";

        [Tooltip("커서가 캐릭터 가운데에서 이 거리(화면 픽셀) 안이면 쳐다볼 수 있습니다.")]
        [SerializeField]
        private float _lookDistancePixels = 320f;

        [Tooltip("커서가 가까울 때 딴짓 대신 쳐다볼 확률.")]
        [Range(0f, 1f)]
        [SerializeField]
        private float _lookChance = 0.5f;

        private CharacterAnimator _character;
        private CharacterDirector _director;
        private CharacterPlacement _placement;
        private SpriteRenderer _renderer;

        private bool _isWalkEnabled = true;
        private float _nextActionTime;
        private bool _isWalking;
        private float _walkEndTime;
        private float _direction = 1f;
        private string _lastClip;

        private readonly List<IdleAction> _candidates = new List<IdleAction>();

        #endregion

        #region Properties

        /// <summary>켜면 걷기도 하고, 끄면 제자리 딴짓만 합니다.</summary>
        public bool IsWalkEnabled
        {
            get { return _isWalkEnabled; }
            set
            {
                _isWalkEnabled = value;
                if (value == false && _isWalking)
                {
                    StopWalking(true);
                }
            }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            _character = GetComponent<CharacterAnimator>();
            _director = GetComponent<CharacterDirector>();
            _placement = GetComponent<CharacterPlacement>();
            _renderer = GetComponent<SpriteRenderer>();
        }

        private void Start()
        {
            ScheduleNext();
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            if (_isWalking)
            {
                UpdateWalk();
                return;
            }

            if (Time.unscaledTime < _nextActionTime)
            {
                return;
            }

            if (CanAct())
            {
                Act();
            }

            ScheduleNext();
        }

        #endregion

        #region Private Helpers - Choose

        private bool CanAct()
        {
            return _director.IsDragging == false
                && _director.IsResting == false
                && _placement.IsFalling == false
                && _character.CurrentClipName == _character.GetMotionClip(CharacterMotion.Idle);
        }

        private void Act()
        {
            if (TryLookAtCursor())
            {
                return;
            }

            bool canWalk = _isWalkEnabled && _character.HasMotion(CharacterMotion.Walk) && _placement.TryGetWalkRange(out _, out _);
            CollectCandidates();
            if (canWalk && (_candidates.Count == 0 || Random.value < _walkChance))
            {
                StartWalking();
                return;
            }

            IdleAction action = PickWeighted();
            if (action != null)
            {
                _lastClip = action.Clip;
                _character.PlayClipThen(action.Clip, CharacterMotion.Idle);
            }
        }

        //== 시트에 있고 가중치가 있는 딴짓. 바로 전 딴짓은 다른 후보가 있으면 뺀다
        private void CollectCandidates()
        {
            _candidates.Clear();
            for (int i = 0; i < _idleActions.Count; i++)
            {
                IdleAction action = _idleActions[i];
                if (action != null && action.Weight > 0f && string.IsNullOrEmpty(action.Clip) == false && _character.SpriteAnimator.HasAnimation(action.Clip))
                {
                    _candidates.Add(action);
                }
            }

            if (_candidates.Count > 1)
            {
                _candidates.RemoveAll(action => action.Clip == _lastClip);
            }
        }

        private IdleAction PickWeighted()
        {
            if (_candidates.Count == 0)
            {
                return null;
            }

            bool isNight = IsNight(DateTime.Now.Hour);
            float total = 0f;
            for (int i = 0; i < _candidates.Count; i++)
            {
                total += GetWeight(_candidates[i], isNight);
            }

            float pick = Random.value * total;
            for (int i = 0; i < _candidates.Count; i++)
            {
                pick -= GetWeight(_candidates[i], isNight);
                if (pick <= 0f)
                {
                    return _candidates[i];
                }
            }

            return _candidates[_candidates.Count - 1];
        }

        private float GetWeight(IdleAction action, bool isNight)
        {
            return isNight && action.IsSleepy ? action.Weight * _nightSleepyMultiplier : action.Weight;
        }

        private bool IsNight(int hour)
        {
            int start = _nightHours.x;
            int end = _nightHours.y;
            if (start == end)
            {
                return false;
            }

            //== 22~6 처럼 자정을 넘기는 구간
            return start < end ? hour >= start && hour < end : hour >= start || hour < end;
        }

        //== 커서가 가까우면 그쪽을 쳐다본다. 커서 위치는 운영체제에서 읽어 창 포커스와 관계없다
        private bool TryLookAtCursor()
        {
            if (Random.value >= _lookChance || DesktopSpace.TryGetCursor(out Vector2Int cursor) == false)
            {
                return false;
            }

            Camera camera = DesktopWindow.Current != null && DesktopWindow.Current.TargetCamera != null ? DesktopWindow.Current.TargetCamera : Camera.main;
            if (camera == null)
            {
                return false;
            }

            Vector2 cursorScreen = DesktopSpace.DesktopToScreen(cursor);
            Vector3 center = camera.WorldToScreenPoint(_renderer.bounds.center);
            if (Vector2.Distance(cursorScreen, center) > _lookDistancePixels)
            {
                return false;
            }

            //== 그림 기준 왼쪽 = 화면 왼쪽(뒤집히지 않았을 때) 또는 화면 오른쪽(뒤집혔을 때)
            bool isScreenLeft = cursorScreen.x < center.x;
            bool isArtLeft = isScreenLeft != _character.IsFlipped;
            string clip = isArtLeft ? _lookLeftClip : _lookRightClip;
            if (string.IsNullOrEmpty(clip) || _character.SpriteAnimator.HasAnimation(clip) == false)
            {
                return false;
            }

            _lastClip = clip;
            return _character.PlayClipThen(clip, CharacterMotion.Idle);
        }

        #endregion

        #region Private Helpers - Walk

        private void StartWalking()
        {
            _placement.TryGetWalkRange(out float minX, out float maxX);
            float x = transform.position.x;

            //== 남은 공간이 넓은 쪽으로 더 자주 간다
            float leftRoom = x - minX;
            float rightRoom = maxX - x;
            float rightChance = leftRoom + rightRoom > 0f ? rightRoom / (leftRoom + rightRoom) : 0.5f;
            _direction = Random.value < Mathf.Lerp(0.2f, 0.8f, rightChance) ? 1f : -1f;

            if (_character.Play(CharacterMotion.Walk) == false)
            {
                return;
            }

            _character.Face(_direction > 0f);
            _walkEndTime = Time.unscaledTime + Random.Range(_walkSeconds.x, _walkSeconds.y);
            _isWalking = true;
        }

        private void UpdateWalk()
        {
            //== 다른 반응(끌기, 알람, 클릭, 졸기)이 걷기 그림을 바꿨으면 그쪽에 맡긴다
            if (_character.CurrentClipName != _character.GetMotionClip(CharacterMotion.Walk) || _director.IsDragging || _director.IsResting)
            {
                StopWalking(false);
                return;
            }

            float speed = _walkSpeedPixels * _placement.WorldPerPixel() * _placement.Scale;
            Vector3 position = transform.position;
            position.x += _direction * speed * Time.unscaledDeltaTime;

            bool isAtEdge = false;
            if (_placement.TryGetWalkRange(out float minX, out float maxX))
            {
                isAtEdge = position.x <= minX || position.x >= maxX;
                position.x = Mathf.Clamp(position.x, minX, maxX);
            }

            transform.position = position;
            if (isAtEdge || Time.unscaledTime >= _walkEndTime)
            {
                StopWalking(true);
            }
        }

        private void StopWalking(bool playIdle)
        {
            //== 멈춰도 걷던 방향을 유지한다(다른 애니메이션도 이 방향으로 그림)
            _isWalking = false;
            if (playIdle && _character.CurrentClipName == _character.GetMotionClip(CharacterMotion.Walk))
            {
                _character.Play(_character.RestMotion);
            }

            _placement.Save();
            ScheduleNext();
        }

        private void ScheduleNext()
        {
            _nextActionTime = Time.unscaledTime + Random.Range(_idleSeconds.x, Mathf.Max(_idleSeconds.x, _idleSeconds.y));
        }

        #endregion
    }
}
