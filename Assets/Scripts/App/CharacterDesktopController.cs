using System.Collections.Generic;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Character;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 바탕화면 입력(클릭, 끌기)을 캐릭터 동작으로 잇습니다. 캐릭터 오브젝트(CharacterAnimator, DesktopDragHandle 이 있는 곳)에 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 입력은 CocoaLib Desktop 이 운영체제에서 직접 읽습니다. DesktopDragHandle 이 캐릭터를 눌러 문턱 이상 움직이면 DesktopWindow 가 끌기를 시작하고,
    /// 그보다 적게 움직이고 놓으면 Clicked 를 보냅니다. 이 컴포넌트는 그 결과를 CharacterDirector 에 넘기고, 재생할지는 디렉터가 정합니다.
    /// </para>
    /// <para>
    /// 끌기: 디렉터가 hang_start → Hang, 놓으면 hang_end 를 재생합니다(애니메이션 이름은 CharacterDirector 에서 정함).
    /// </para>
    /// <para>
    /// 클릭: 서 있는 자세(Idle, Walk)이고 CharacterBodyRegions 가 있으면 누른 부위의 터치 애니메이션(touch_head, touch_body, touch_tail)을 고릅니다.
    /// 부위 밖이거나 애니메이션이 없으면 Interact 동작을 재생합니다. 쉬는 중이거나 드래그 중이면 반응하지 않습니다. 커서 위치는 운영체제에서 읽어 창 포커스와 관계없습니다.
    /// </para>
    /// <para>
    /// UI 가림: 일정·메모 창, 설정 창, 말풍선 같은 UI 가 캐릭터 위에 떠 있으면 그 위의 누름은 UI 몫입니다.
    /// DesktopDragHandle 은 캐릭터 경계만 보므로, 커서가 UI Root 의 히트 테스터 위에 있는 동안은 드래그 핸들과 우클릭(CharacterPointer)을 꺼서
    /// 창을 끌 때 캐릭터가 같이 끌리거나 클릭 반응이 나오지 않게 합니다. 누른 채로 켜고 끄면 판정이 엉키므로 버튼이 떨어져 있을 때만 바꿉니다.
    /// </para>
    /// </remarks>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(CharacterAnimator))]
    [RequireComponent(typeof(CharacterDirector))]
    [RequireComponent(typeof(DesktopDragHandle))]
    [DisallowMultipleComponent]
    public sealed class CharacterDesktopController : MonoBehaviour
    {
        #region Fields

        [Tooltip("머리를 눌렀을 때 재생할 애니메이션.")]
        [SerializeField]
        private string _touchHeadClip = "touch_head";

        [Tooltip("몸(가슴)을 눌렀을 때 재생할 애니메이션.")]
        [SerializeField]
        private string _touchBodyClip = "touch_body";

        [Tooltip("꼬리를 눌렀을 때 재생할 애니메이션.")]
        [SerializeField]
        private string _touchTailClip = "touch_tail";

        [Tooltip("UI 히트 테스터(일정 창, 설정 창, 말풍선 등)가 붙은 오브젝트. 그 위에서는 캐릭터를 끌거나 누를 수 없습니다. 비우면 가림 판정을 하지 않습니다.")]
        [SerializeField]
        private GameObject _uiRoot;

        private readonly List<DesktopHitTesterBehaviour> _uiTesters = new List<DesktopHitTesterBehaviour>();

        //== 같은 오브젝트에 없으면 null(우클릭 가림을 건너뜀)
        private CharacterPointer _pointer;

        private CharacterAnimator _character;
        private CharacterDirector _director;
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
            _director = GetComponent<CharacterDirector>();
            _dragHandle = GetComponent<DesktopDragHandle>();
            _regions = GetComponent<CharacterBodyRegions>();
            _pointer = GetComponent<CharacterPointer>();
            if (_uiRoot != null)
            {
                _uiRoot.GetComponents(_uiTesters);
            }
        }

        //== DesktopDragHandle.Update 보다 먼저 돌아야 같은 프레임의 누름을 막는다(DefaultExecutionOrder)
        private void Update()
        {
            if (_uiTesters.Count == 0)
            {
                return;
            }

            Mouse mouse = Mouse.current;
            bool isButtonDown = mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed);
            DesktopWindow window = DesktopWindow.Current;
            if (isButtonDown || _dragHandle.IsPressed || (window != null && window.IsDragging))
            {
                return;
            }

            bool isBlocked = IsCursorOverUi();
            if (_dragHandle.enabled == isBlocked)
            {
                _dragHandle.enabled = isBlocked == false;
            }

            if (_pointer != null && _pointer.enabled == isBlocked)
            {
                _pointer.enabled = isBlocked == false;
            }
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

        private bool IsCursorOverUi()
        {
            if (DesktopSpace.TryGetCursor(out Vector2Int cursor) == false)
            {
                return false;
            }

            Vector2 screenPoint = DesktopSpace.DesktopToScreen(cursor);
            for (int i = 0; i < _uiTesters.Count; i++)
            {
                DesktopHitTesterBehaviour tester = _uiTesters[i];
                if (tester != null && tester.IsActive && tester.HitTest(screenPoint) == DesktopHitResult.Hit)
                {
                    return true;
                }
            }

            return false;
        }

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
                _director.BeginDrag();
            }
        }

        private void OnDragEnded(Transform target)
        {
            if (IsMine(target))
            {
                _director.EndDrag();
            }
        }

        private void OnClicked()
        {
            //== 애니메이션이 없거나 부위 밖이면 디렉터가 Interact 로 대신한다. 쉬는 중·드래그 중이면 반응하지 않는다
            _director.PlayTouch(GetTouchClip(GetClickedPart()));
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
