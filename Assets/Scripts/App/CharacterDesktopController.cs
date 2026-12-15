using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Character;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 바탕화면 입력(클릭, 끌기)을 캐릭터 동작으로 잇습니다. 캐릭터 오브젝트(CharacterAnimator, DesktopDragHandle 이 있는 곳)에 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 입력은 CocoaLib Desktop 이 운영체제에서 직접 읽습니다. DesktopDragHandle 이 캐릭터를 눌러 문턱 이상 움직이면 DesktopWindow 가 끌기를 시작하고,
    /// 그보다 적게 움직이고 놓으면 Clicked 를 보냅니다. 이 컴포넌트는 그 결과만 받아 동작을 고릅니다.
    /// </para>
    /// <para>
    /// 끌기: 시작하면 hang_start 를 한 번 재생하고 Hang(대롱대롱 반복)으로, 놓으면 hang_end 를 한 번 재생하고 Idle 로 넘어갑니다.
    /// 연출 애니메이션이 시트에 없으면 바로 다음 동작을 재생합니다.
    /// </para>
    /// <para>
    /// 클릭: 서 있는 자세(Idle, Walk)이고 CharacterBodyRegions 가 있으면 누른 부위의 터치 애니메이션(touch_head, touch_body, touch_tail)을 한 번 재생하고 Idle 로 돌아갑니다.
    /// 다른 자세이거나 부위 밖, 애니메이션이 없는 경우에는 Interact 동작을 재생합니다. 커서 위치는 운영체제에서 읽어 창 포커스와 관계없습니다.
    /// </para>
    /// </remarks>
    [RequireComponent(typeof(CharacterAnimator))]
    [RequireComponent(typeof(DesktopDragHandle))]
    [DisallowMultipleComponent]
    public sealed class CharacterDesktopController : MonoBehaviour
    {
        #region Fields

        [Tooltip("끌기를 시작할 때 한 번 재생할 애니메이션. 끝나면 Hang 동작으로 넘어갑니다.")]
        [SerializeField]
        private string _hangStartClip = "hang_start";

        [Tooltip("내려놓을 때 한 번 재생할 애니메이션. 끝나면 Idle 로 돌아갑니다.")]
        [SerializeField]
        private string _hangEndClip = "hang_end";

        [Tooltip("머리를 눌렀을 때 재생할 애니메이션.")]
        [SerializeField]
        private string _touchHeadClip = "touch_head";

        [Tooltip("몸(가슴)을 눌렀을 때 재생할 애니메이션.")]
        [SerializeField]
        private string _touchBodyClip = "touch_body";

        [Tooltip("꼬리를 눌렀을 때 재생할 애니메이션.")]
        [SerializeField]
        private string _touchTailClip = "touch_tail";

        private CharacterAnimator _character;
        private DesktopDragHandle _dragHandle;

        //== 없으면 부위 구분 없이 Interact
        private CharacterBodyRegions _regions;

        //== 이벤트를 단 창. DesktopWindow 는 씬마다 하나라 처음 찾은 것을 끝까지 쓴다
        private DesktopWindow _window;

        #endregion

        #region Initialization

        private void Awake()
        {
            _character = GetComponent<CharacterAnimator>();
            _dragHandle = GetComponent<DesktopDragHandle>();
            _regions = GetComponent<CharacterBodyRegions>();
        }

        private void OnEnable()
        {
            _dragHandle.Clicked += OnClicked;
            TrySubscribeWindow();
        }

        //== DesktopWindow 가 이 컴포넌트보다 늦게 초기화될 수 있어 Start 에서 한 번 더 찾는다
        private void Start()
        {
            if (TrySubscribeWindow() == false)
            {
                Log.Warning("[CharacterDesktop] 씬에 DesktopWindow 가 없어 끌기 연출을 끈다. GameObject > Cocoa > Lib > Desktop Pet Setup 으로 만들 수 있다.");
            }
        }

        private void OnDisable()
        {
            _dragHandle.Clicked -= OnClicked;
            UnsubscribeWindow();
        }

        #endregion

        #region Private Helpers

        private bool TrySubscribeWindow()
        {
            if (_window != null)
            {
                return true;
            }

            _window = DesktopWindow.Current;
            if (_window == null)
            {
                return false;
            }

            _window.DragStarted += OnDragStarted;
            _window.DragEnded += OnDragEnded;
            return true;
        }

        private void UnsubscribeWindow()
        {
            if (_window == null)
            {
                return;
            }

            _window.DragStarted -= OnDragStarted;
            _window.DragEnded -= OnDragEnded;
            _window = null;
        }

        //== Overlay 모드는 끄는 대상, 캐릭터 창 모드는 BeginDrag 에 넘긴 값이 온다. 둘 다 이 캐릭터의 드래그 핸들 대상이면 이 캐릭터다
        private bool IsMine(Transform target)
        {
            return target != null && (target == _dragHandle.Target || target == transform);
        }

        private void OnDragStarted(Transform target)
        {
            if (IsMine(target))
            {
                _character.PlayClipThen(_hangStartClip, CharacterMotion.Hang);
            }
        }

        private void OnDragEnded(Transform target)
        {
            if (IsMine(target))
            {
                _character.PlayClipThen(_hangEndClip, CharacterMotion.Idle);
            }
        }

        private void OnClicked()
        {
            string clip = GetTouchClip(GetClickedPart());
            //== PlayClipThen 은 애니메이션이 없으면 Idle 로 넘어가므로 미리 확인해 Interact 로 대신한다
            if (string.IsNullOrEmpty(clip) == false && _character.SpriteAnimator.HasAnimation(clip))
            {
                _character.PlayClipThen(clip, CharacterMotion.Idle);
                return;
            }

            _character.Play(CharacterMotion.Interact);
        }

        //== 부위 사각형은 서 있는 자세 기준이라 Idle, Walk 일 때만 판정한다
        private CharacterPart GetClickedPart()
        {
            if (_regions == null)
            {
                return CharacterPart.None;
            }

            CharacterMotion motion = _character.CurrentMotion;
            if (motion != CharacterMotion.Idle && motion != CharacterMotion.Walk)
            {
                return CharacterPart.None;
            }

            if (DesktopSpace.TryGetCursor(out Vector2Int cursor) == false)
            {
                return CharacterPart.None;
            }

            return _regions.GetPartAtScreen(DesktopSpace.DesktopToScreen(cursor));
        }

        private string GetTouchClip(CharacterPart part)
        {
            switch (part)
            {
                case CharacterPart.Head:
                    return _touchHeadClip;
                case CharacterPart.Body:
                    return _touchBodyClip;
                case CharacterPart.Tail:
                    return _touchTailClip;
                default:
                    return null;
            }
        }

        #endregion
    }
}
