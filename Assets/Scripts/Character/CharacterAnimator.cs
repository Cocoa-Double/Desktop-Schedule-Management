using System;
using System.Collections.Generic;
using Cocoa.Lib.SpriteAnimation;
using Cocoa.Lib.Util;
using UnityEngine;

namespace DesktopSchedule.Character
{
    /// <summary>
    /// 캐릭터 동작(CharacterMotion)을 스프라이트 시트 애니메이션으로 재생합니다. CocoaLib SpriteSheetAnimator 와 같은 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// 동작마다 재생할 애니메이션과 반복 여부를 인스펙터에서 연결합니다. 애니메이션 이름은 같은 오브젝트의 시트에서 드롭다운으로 고릅니다.
    /// 반복하지 않는 동작(클릭 반응 등)은 끝까지 재생되면 RestMotion(기본 Idle, 쉬는 중이면 Doze)으로 돌아갑니다. 다른 재생에 끊긴 경우에는 돌아가지 않습니다.
    /// 시작·끝 연출이 따로 있는 동작(매달림의 hang_start → hang 등)은 PlayClipThen 으로 한 번 재생할 애니메이션 뒤에 이어 갈 동작을 정합니다.
    /// 여러 연출을 잇달아 재생할 때(doze_end → alarm → doze_start → Doze 등)는 PlaySequence 를 씁니다. 중간에 다른 재생이 끼면 남은 순서는 버립니다.
    /// </remarks>
    [RequireComponent(typeof(SpriteSheetAnimator))]
    [DisallowMultipleComponent]
    public sealed class CharacterAnimator : MonoBehaviour
    {
        #region Nested Types

        [Serializable]
        private sealed class MotionBinding
        {
            [SerializeField]
            private CharacterMotion _motion;

            [SpriteAnimationName]
            [SerializeField]
            private string _clip;

            [SerializeField]
            private bool _isLoop = true;

            public CharacterMotion Motion
            {
                get { return _motion; }
            }

            public string Clip
            {
                get { return _clip; }
            }

            public bool IsLoop
            {
                get { return _isLoop; }
            }

            //== 인스펙터에서 + 로 추가할 때 Unity 가 부른다. 필드 기본값(반복 켬)이 적용되게 둔다
            public MotionBinding()
            {
            }

            public MotionBinding(CharacterMotion motion, bool isLoop)
            {
                _motion = motion;
                _clip = string.Empty;
                _isLoop = isLoop;
            }
        }

        #endregion

        #region Fields

        [Tooltip("동작마다 재생할 애니메이션. 비워 둔 동작은 재생하지 않습니다.")]
        [SerializeField]
        private List<MotionBinding> _bindings = new List<MotionBinding>();

        [Tooltip("시작할 때 Idle 을 재생할지. 애니메이터의 Initial Animation 보다 우선합니다.")]
        [SerializeField]
        private bool _isPlayIdleOnStart = true;

        [Tooltip("시트 그림이 화면 오른쪽을 보고 있는지. Neko 는 남서쪽(왼쪽)을 보므로 끕니다.")]
        [SerializeField]
        private bool _isArtFacingRight;

        private SpriteRenderer _renderer;

        private SpriteSheetAnimator _animator;

        private CharacterMotion _currentMotion = CharacterMotion.Idle;

        //== 반복하지 않는 재생이 끝나면 다음 동작으로 넘어가는 콜백. 재생마다 델리게이트를 만들지 않도록 한 번만 만든다
        private Action _onOneShotCompleted;

        //== 지금 한 번 재생 중인 애니메이션이 끝나면 넘어갈 동작. 보통 RestMotion, PlayClipThen 으로 바꾼다
        private CharacterMotion _nextMotion = CharacterMotion.Idle;

        //== 한 번 재생하는 동작이 끝나면 돌아갈 기본 동작
        private CharacterMotion _restMotion = CharacterMotion.Idle;

        //== PlaySequence 로 지금 것 뒤에 이어 재생할 애니메이션들. 다른 재생이 끼면 비운다
        private readonly Queue<string> _queuedClips = new Queue<string>();

        #endregion

        #region Properties

        /// <summary>마지막으로 재생한 동작. 동작에 연결되지 않은 애니메이션을 PlayClip 으로 재생해도 바뀌지 않습니다.</summary>
        public CharacterMotion CurrentMotion
        {
            get { return _currentMotion; }
        }

        /// <summary>지금 재생 중인 애니메이션 이름. 없으면 빈 문자열.</summary>
        public string CurrentClipName
        {
            get { return SpriteAnimator.GetCurrentAnimationName(); }
        }

        /// <summary>지금 애니메이션이 시작된 뒤 흐른 시간(초). 반복이면 바퀴를 모두 더한 값. 재생이 없으면 0.</summary>
        public float CurrentClipTime
        {
            get { return SpriteAnimator.State != null ? SpriteAnimator.State.GetTime(0) : 0f; }
        }

        /// <summary>
        /// 한 번 재생하는 동작(클릭 반응, 알람 등)이 끝나면 돌아갈 기본 동작. 기본은 Idle 이고, 쉬는 동안은 Doze 로 둡니다.
        /// 바꿔도 지금 재생 중인 것은 그대로 두므로, 바로 바꿔 보이려면 따로 재생합니다.
        /// </summary>
        public CharacterMotion RestMotion
        {
            get { return _restMotion; }
            set { _restMotion = value; }
        }

        /// <summary>
        /// 캐릭터가 화면 오른쪽을 보고 있는지. 걸어서 방향을 틀면 바뀌고, 다른 애니메이션(딴짓, 알람, 매달림 등)도 이 방향으로 뒤집어 그립니다.
        /// </summary>
        public bool IsFacingRight
        {
            get { return Renderer != null && Renderer.flipX != _isArtFacingRight; }
        }

        /// <summary>지금 그림이 시트 원래 방향과 반대로(좌우 뒤집어) 그려지는지.</summary>
        public bool IsFlipped
        {
            get { return Renderer != null && Renderer.flipX; }
        }

        private SpriteRenderer Renderer
        {
            get
            {
                if (_renderer == null)
                {
                    _renderer = GetComponent<SpriteRenderer>();
                }

                return _renderer;
            }
        }

        /// <summary>그림을 그리는 CocoaLib 애니메이터.</summary>
        public SpriteSheetAnimator SpriteAnimator
        {
            get
            {
                if (_animator == null)
                {
                    _animator = GetComponent<SpriteSheetAnimator>();
                }

                return _animator;
            }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            _onOneShotCompleted = OnOneShotCompleted;
        }

        private void Start()
        {
            if (_isPlayIdleOnStart)
            {
                Play(CharacterMotion.Idle);
            }
        }

        //== 컴포넌트를 붙이면 모든 동작을 미리 채워 둔다. 클릭 반응만 한 번 재생, 나머지는 반복
        private void Reset()
        {
            _bindings = new List<MotionBinding>();
            foreach (CharacterMotion motion in Enum.GetValues(typeof(CharacterMotion)))
            {
                _bindings.Add(new MotionBinding(motion, motion != CharacterMotion.Interact));
            }
        }

        #endregion

        #region Public API

        /// <summary>
        /// 바라볼 방향을 정합니다. 애니메이션이 바뀌어도 유지됩니다. 피벗이 발이라 뒤집어도 발 자리는 그대로입니다.
        /// </summary>
        public void Face(bool isRight)
        {
            if (Renderer != null)
            {
                Renderer.flipX = isRight != _isArtFacingRight;
            }
        }

        /// <summary>동작을 재생합니다. 연결된 애니메이션이 없거나 시트에 없으면 false.</summary>
        public bool Play(CharacterMotion motion)
        {
            MotionBinding binding = FindBinding(motion);
            if (binding == null || string.IsNullOrEmpty(binding.Clip))
            {
                Log.Warning($"[Character] {motion} 동작에 연결된 애니메이션이 없다.");
                return false;
            }

            if (PlayInternal(binding.Clip, binding.IsLoop, _restMotion) == false)
            {
                return false;
            }

            _currentMotion = motion;
            return true;
        }

        /// <summary>
        /// 시트의 애니메이션을 이름으로 재생합니다. 반복 여부는 시트에서 애니메이션에 설정한 값을 따릅니다.
        /// 어떤 동작에 연결된 애니메이션이면 그 동작으로 재생한 것으로 칩니다.
        /// </summary>
        public bool PlayClip(string clipName)
        {
            MotionBinding binding = FindBindingByClip(clipName);
            if (binding != null)
            {
                return Play(binding.Motion);
            }

            SpriteClip clip = FindSheetClip(clipName);
            if (clip == null)
            {
                Log.Warning($"[Character] 시트에 '{clipName}' 애니메이션이 없다.");
                return false;
            }

            return PlayInternal(clip.name, clip.loop, _restMotion);
        }

        /// <summary>
        /// 시트의 애니메이션을 한 번 재생하고, 끝까지 재생되면 next 동작으로 넘어갑니다. 중간에 다른 재생에 끊기면 넘어가지 않습니다.
        /// </summary>
        /// <remarks>
        /// 시작·끝 연출이 따로 있는 동작에 씁니다. 예: 끌기 시작 때 hang_start 뒤 Hang, 놓을 때 hang_end 뒤 Idle.
        /// 애니메이션이 시트에 없으면 경고 없이 바로 next 를 재생합니다(연출이 아직 없는 시트에서도 동작이 이어지게).
        /// </remarks>
        /// <returns>애니메이션이나 next 중 하나라도 재생했으면 true.</returns>
        public bool PlayClipThen(string clipName, CharacterMotion next)
        {
            SpriteClip clip = FindSheetClip(clipName);
            if (clip == null)
            {
                return Play(next);
            }

            //== 반복 애니메이션은 끝나지 않으므로 이어 갈 수 없다. 한 번만 재생한다
            return PlayInternal(clip.name, false, next);
        }

        /// <summary>
        /// PlayClipThen 과 같되 startSeconds 지점부터 재생합니다. 앞 동작의 마지막 프레임과 이어지는 칸부터 시작할 때 씁니다.
        /// </summary>
        public bool PlayClipThen(string clipName, CharacterMotion next, float startSeconds)
        {
            SpriteClip clip = FindSheetClip(clipName);
            if (clip == null)
            {
                return Play(next);
            }

            if (PlayInternal(clip.name, false, next) == false)
            {
                return false;
            }

            if (startSeconds > 0f && SpriteAnimator.State != null)
            {
                SpriteAnimator.State.SetTime(0, startSeconds);
            }

            return true;
        }

        /// <summary>
        /// 애니메이션들을 차례로 한 번씩 재생하고, 모두 끝나면 next 동작으로 넘어갑니다. 첫 애니메이션은 startSeconds 지점부터 시작합니다.
        /// 시트에 없는 애니메이션은 건너뜁니다. 중간에 다른 재생에 끊기면 남은 순서는 버립니다.
        /// </summary>
        /// <returns>애니메이션이나 next 중 하나라도 재생했으면 true.</returns>
        public bool PlaySequence(CharacterMotion next, float startSeconds, params string[] clipNames)
        {
            int first = 0;
            while (first < clipNames.Length && FindSheetClip(clipNames[first]) == null)
            {
                first++;
            }

            if (first >= clipNames.Length)
            {
                _queuedClips.Clear();
                return Play(next);
            }

            //== 첫 애니메이션이 없어 건너뛰었으면 시작 지점은 쓰지 않는다(다른 애니메이션의 시간이므로)
            if (PlayClipThen(clipNames[first], next, first == 0 ? startSeconds : 0f) == false)
            {
                return false;
            }

            //== PlayClipThen 이 비운 뒤에 남은 것을 채운다
            for (int i = first + 1; i < clipNames.Length; i++)
            {
                if (string.IsNullOrEmpty(clipNames[i]) == false)
                {
                    _queuedClips.Enqueue(clipNames[i]);
                }
            }

            return true;
        }

        /// <summary>시트에 그 이름의 애니메이션이 있는지.</summary>
        public bool HasClip(string clipName)
        {
            return string.IsNullOrEmpty(clipName) == false && SpriteAnimator.HasAnimation(clipName);
        }

        /// <summary>시트에 있는 애니메이션 이름을 시트 순서대로 채웁니다. result 는 먼저 비웁니다.</summary>
        public void GetClipNames(List<string> result)
        {
            result.Clear();
            SpriteSheetAsset sheet = SpriteAnimator.Sheet;
            if (sheet == null || sheet.Clips == null)
            {
                return;
            }

            List<SpriteClip> clips = sheet.Clips;
            for (int i = 0; i < clips.Count; i++)
            {
                SpriteClip clip = clips[i];
                if (clip != null && string.IsNullOrEmpty(clip.name) == false)
                {
                    result.Add(clip.name);
                }
            }
        }

        /// <summary>동작에 연결된 애니메이션 이름. 없으면 빈 문자열. 지금 그 동작의 그림이 재생 중인지 CurrentClipName 과 비교할 때 씁니다.</summary>
        public string GetMotionClip(CharacterMotion motion)
        {
            MotionBinding binding = FindBinding(motion);
            return binding != null && binding.Clip != null ? binding.Clip : string.Empty;
        }

        /// <summary>동작에 애니메이션이 연결되어 있는지.</summary>
        public bool HasMotion(CharacterMotion motion)
        {
            MotionBinding binding = FindBinding(motion);
            return binding != null && string.IsNullOrEmpty(binding.Clip) == false && SpriteAnimator.HasAnimation(binding.Clip);
        }

        #endregion

        #region Private Helpers

        private bool PlayInternal(string clipName, bool isLoop, CharacterMotion next)
        {
            if (SpriteAnimator.HasAnimation(clipName) == false)
            {
                Log.Warning($"[Character] 시트에 '{clipName}' 애니메이션이 없다.");
                return false;
            }

            //== 새 재생은 이어 가던 순서를 끊는다(순서를 이어 갈 때는 OnOneShotCompleted 가 꺼낸 뒤 부름)
            _queuedClips.Clear();
            SpriteAnimHandle handle = SpriteAnimator.Play(clipName, isLoop);
            if (isLoop == false)
            {
                //== Awake 전에(꺼진 상태에서) 불려도 콜백이 빠지지 않게 한다
                if (_onOneShotCompleted == null)
                {
                    _onOneShotCompleted = OnOneShotCompleted;
                }

                _nextMotion = next;
                handle.OnComplete(_onOneShotCompleted);
            }

            return true;
        }

        private void OnOneShotCompleted()
        {
            CharacterMotion next = _nextMotion;

            //== PlaySequence 의 다음 애니메이션. 남은 순서는 다시 채운다(PlayInternal 이 비우므로)
            while (_queuedClips.Count > 0)
            {
                string clip = _queuedClips.Dequeue();
                if (FindSheetClip(clip) == null)
                {
                    continue;
                }

                string[] rest = _queuedClips.ToArray();
                PlayInternal(clip, false, next);
                for (int i = 0; i < rest.Length; i++)
                {
                    _queuedClips.Enqueue(rest[i]);
                }

                return;
            }

            _nextMotion = _restMotion;
            if (HasMotion(next))
            {
                Play(next);
            }
            else if (next != _restMotion && HasMotion(_restMotion))
            {
                Play(_restMotion);
            }
            else if (next != CharacterMotion.Idle && HasMotion(CharacterMotion.Idle))
            {
                Play(CharacterMotion.Idle);
            }
        }

        private SpriteClip FindSheetClip(string clipName)
        {
            if (string.IsNullOrEmpty(clipName))
            {
                return null;
            }

            SpriteSheetAsset sheet = SpriteAnimator.Sheet;
            return sheet != null ? sheet.FindClip(clipName) : null;
        }

        private MotionBinding FindBinding(CharacterMotion motion)
        {
            for (int i = 0; i < _bindings.Count; i++)
            {
                MotionBinding binding = _bindings[i];
                if (binding != null && binding.Motion == motion)
                {
                    return binding;
                }
            }

            return null;
        }

        private MotionBinding FindBindingByClip(string clipName)
        {
            if (string.IsNullOrEmpty(clipName))
            {
                return null;
            }

            for (int i = 0; i < _bindings.Count; i++)
            {
                MotionBinding binding = _bindings[i];
                if (binding != null && string.Equals(binding.Clip, clipName, StringComparison.Ordinal))
                {
                    return binding;
                }
            }

            return null;
        }

        #endregion
    }
}
