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
    /// 클릭: Interact 동작을 재생합니다. 부위(머리, 가슴, 꼬리)별 반응은 판정 방법을 정한 뒤 여기서 나눕니다.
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

        private CharacterAnimator _character;
        private DesktopDragHandle _dragHandle;

        //== 이벤트를 단 창. DesktopWindow 는 씬마다 하나라 처음 찾은 것을 끝까지 쓴다
        private DesktopWindow _window;

        #endregion

        #region Initialization

        private void Awake()
        {
            _character = GetComponent<CharacterAnimator>();
            _dragHandle = GetComponent<DesktopDragHandle>();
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
            _character.Play(CharacterMotion.Interact);
        }

        #endregion
    }
}
