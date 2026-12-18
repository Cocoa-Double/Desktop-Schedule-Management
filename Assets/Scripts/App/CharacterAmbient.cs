using System.Collections.Generic;
using DesktopSchedule.Character;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 아무 일도 없을 때 캐릭터가 스스로 움직입니다. 자율 행동을 켜면 가끔 걸어 다니고, 끄면 걷기 없이 제자리 동작(기지개 등)만 합니다. 캐릭터 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 서 있는 그림(Idle)이 재생 중일 때만 움직입니다. 끌기·알람·클릭 반응·졸기 등 다른 반응이 시작되면 그쪽이 우선이고, 걷던 중이면 걷기를 멈춥니다.
    /// 걷기는 작업 영역 안에서만 하며, 끝에 닿으면 멈춥니다. 걷는 방향에 맞춰 그림을 좌우로 뒤집고, 멈추면 원래대로 돌립니다.
    /// </para>
    /// <para>
    /// Neko 의 걷기 그림은 왼쪽을 보므로 Walk Clip Facing Right 는 꺼 둡니다(오른쪽으로 걸을 때 뒤집음). 제자리 동작은 Idle Clips 에 적은 애니메이션 중 시트에 있는 것만 고릅니다.
    /// </para>
    /// </remarks>
    [RequireComponent(typeof(CharacterAnimator))]
    [RequireComponent(typeof(CharacterDirector))]
    [RequireComponent(typeof(CharacterPlacement))]
    [DisallowMultipleComponent]
    public sealed class CharacterAmbient : MonoBehaviour
    {
        #region Fields

        [Tooltip("가만히 있다가 다음 행동까지 기다릴 시간(초, 최소~최대).")]
        [SerializeField]
        private Vector2 _idleSeconds = new Vector2(12f, 40f);

        [Tooltip("행동할 때 걷기를 고를 확률(자율 행동이 켜졌을 때).")]
        [Range(0f, 1f)]
        [SerializeField]
        private float _walkChance = 0.6f;

        [Tooltip("한 번 걷는 시간(초, 최소~최대).")]
        [SerializeField]
        private Vector2 _walkSeconds = new Vector2(2f, 6f);

        [Tooltip("걷는 속도(초당 화면 픽셀, 크기 1배 기준).")]
        [SerializeField]
        private float _walkSpeedPixels = 60f;

        [Tooltip("걷기 그림이 오른쪽을 보고 있는지. 왼쪽을 보면(Neko) 끕니다.")]
        [SerializeField]
        private bool _isWalkClipFacingRight;

        [Tooltip("제자리에서 가끔 재생할 애니메이션(한 번 재생 후 Idle).")]
        [SerializeField]
        private List<string> _idleClips = new List<string> { "stretch" };

        private CharacterAnimator _character;
        private CharacterDirector _director;
        private CharacterPlacement _placement;
        private SpriteRenderer _renderer;

        private bool _isWalkEnabled = true;
        private float _nextActionTime;
        private bool _isWalking;
        private float _walkEndTime;
        private float _direction = 1f;

        private readonly List<string> _availableClips = new List<string>();

        #endregion

        #region Properties

        /// <summary>켜면 걷기도 하고, 끄면 제자리 동작만 합니다.</summary>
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

        #region Private Helpers

        private bool CanAct()
        {
            return _director.IsDragging == false
                && _director.IsResting == false
                && _placement.IsFalling == false
                && _character.CurrentClipName == _character.GetMotionClip(CharacterMotion.Idle);
        }

        private void Act()
        {
            bool canWalk = _isWalkEnabled && _character.HasMotion(CharacterMotion.Walk) && _placement.TryGetWalkRange(out _, out _);
            CollectIdleClips();
            if (canWalk && (_availableClips.Count == 0 || Random.value < _walkChance))
            {
                StartWalking();
                return;
            }

            if (_availableClips.Count > 0)
            {
                _character.PlayClipThen(_availableClips[Random.Range(0, _availableClips.Count)], CharacterMotion.Idle);
            }
        }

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

            _renderer.flipX = (_direction < 0f) == _isWalkClipFacingRight;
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
            _isWalking = false;
            _renderer.flipX = false;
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

        private void CollectIdleClips()
        {
            _availableClips.Clear();
            for (int i = 0; i < _idleClips.Count; i++)
            {
                string clip = _idleClips[i];
                if (string.IsNullOrEmpty(clip) == false && _character.SpriteAnimator.HasAnimation(clip))
                {
                    _availableClips.Add(clip);
                }
            }
        }

        #endregion
    }
}
