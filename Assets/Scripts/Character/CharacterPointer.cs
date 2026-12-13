using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DesktopSchedule.Character
{
    /// <summary>
    /// 캐릭터 위의 마우스 입력을 감지해 이벤트로 알립니다. 지금은 우클릭만 다루고, 클릭 반응과 드래그는 이어서 여기에 붙입니다.
    /// </summary>
    /// <remarks>
    /// 판정은 SpriteRenderer 의 사각 영역(bounds)으로 합니다. 스프라이트의 투명한 여백도 캐릭터로 칩니다.
    /// 화면 좌표는 Input System 기준(왼쪽 아래가 원점)입니다.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CharacterPointer : MonoBehaviour
    {
        #region Fields

        [Tooltip("화면 좌표를 월드 좌표로 바꿀 카메라. 비우면 Camera.main.")]
        [SerializeField]
        private Camera _camera;

        [Tooltip("판정에 쓸 렌더러. 비우면 같은 오브젝트의 SpriteRenderer.")]
        [SerializeField]
        private SpriteRenderer _hitRenderer;

        #endregion

        #region Events

        /// <summary>캐릭터 위에서 우클릭했습니다. 인자는 화면 좌표(왼쪽 아래 원점, 픽셀).</summary>
        public event Action<Vector2> RightClicked;

        #endregion

        #region Initialization

        private void Awake()
        {
            if (_hitRenderer == null)
            {
                _hitRenderer = GetComponent<SpriteRenderer>();
            }
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || mouse.rightButton.wasPressedThisFrame == false)
            {
                return;
            }

            Vector2 screenPosition = mouse.position.ReadValue();
            if (ContainsScreenPoint(screenPosition))
            {
                RightClicked?.Invoke(screenPosition);
            }
        }

        #endregion

        #region Public API

        /// <summary>화면 좌표(왼쪽 아래 원점)가 캐릭터 위인지. 클릭 통과 판정에도 씁니다.</summary>
        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            Camera targetCamera = _camera != null ? _camera : Camera.main;
            if (targetCamera == null || _hitRenderer == null || _hitRenderer.sprite == null || _hitRenderer.enabled == false)
            {
                return false;
            }

            Bounds bounds = _hitRenderer.bounds;
            Vector3 world = targetCamera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, 0f));

            //== 2D 판정이므로 깊이는 렌더러에 맞춘다
            world.z = bounds.center.z;
            return bounds.Contains(world);
        }

        #endregion
    }
}
