using System.Collections.Generic;
using Cocoa.Lib.Desktop;
using DesktopSchedule.Character;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 캐릭터가 바탕화면 어디에 서 있는지 정합니다. 작업 표시줄에 붙이기(떨어지기), 위치 초기화, 크기 배율, 걸어 다닐 범위. 캐릭터 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 작업 표시줄에 붙이기를 켜면, 끌어서 놓았을 때 그 모니터의 작업 영역 바닥(작업 표시줄 위)으로 떨어집니다. 끄면 놓은 자리에 그대로 섭니다(그 높이가 바닥).
    /// 위치 초기화는 지금 출력 중인 모니터의 오른쪽 아래 구석, 작업 표시줄 위로 옮깁니다.
    /// </para>
    /// <para>
    /// 발이 닿는 점은 오브젝트 위치(스프라이트 피벗)입니다. 부품 시트가 모든 프레임의 피벗을 발 밑에 두므로, 그림마다 크기나 아래 끝이 달라도(걷기·졸기는 발보다 아래로 내려가는 칸이 있음) 바닥이 흔들리지 않습니다.
    /// 걸어 다닐 범위에 쓰는 반 너비만 서 있는 그림(Idle)일 때 잽니다.
    /// 모니터 정보가 없으면(에디터 등) 카메라 화면 아래쪽을 바닥으로 씁니다. 자리를 옮긴 뒤에는 DesktopWindow 에 저장해 다음 실행에 복원됩니다.
    /// </para>
    /// <para>
    /// 창 배치(Overlay 크기 적용, 기억한 위치 복원)가 끝나면 DesktopWindow.LayoutCompleted 가 옵니다. 그때 붙이기가 켜져 있으면 바닥에 세우고 저장합니다.
    /// 처음 적용, 모니터 배치 변경, 창 설정 변경 모두 같은 이벤트로 옵니다. 이 컴포넌트가 늦게 시작해 이미 배치가 끝났으면(IsLayoutReady) 바로 한 번 세웁니다.
    /// 위치 초기화를 미룬 경우(다른 모니터로 옮길 때)도 그 배치가 끝난 뒤에 합니다.
    /// </para>
    /// </remarks>
    [RequireComponent(typeof(SpriteRenderer))]
    [RequireComponent(typeof(CharacterAnimator))]
    [DisallowMultipleComponent]
    public sealed class CharacterPlacement : MonoBehaviour
    {
        #region Fields

        [Tooltip("떨어질 때 중력(초당 화면 픽셀²).")]
        [SerializeField]
        private float _gravityPixels = 5000f;

        [Tooltip("위치 초기화 때 화면 오른쪽 끝과의 여백(화면 픽셀).")]
        [SerializeField]
        private float _cornerMarginPixels = 24f;

        private SpriteRenderer _renderer;
        private CharacterAnimator _character;
        private DesktopWindow _window;

        private Vector3 _baseScale;
        private float _scale = 1f;
        private bool _isTaskbarAttached = true;

        //== 크기 1배당 반 너비(월드). 재기 전에는 NaN
        private float _halfWidthPerScale = float.NaN;

        private bool _isFalling;
        private float _fallSpeed;
        private bool _isDragging;

        //== 창 배치가 끝나면 위치 초기화를 할지(다른 모니터로 옮길 때)
        private bool _isResetPending;

        #endregion

        #region Properties

        /// <summary>켜면 놓았을 때 작업 표시줄 위로 떨어집니다. 켜는 순간에도 바닥으로 떨어집니다.</summary>
        public bool IsTaskbarAttached
        {
            get { return _isTaskbarAttached; }
            set
            {
                if (_isTaskbarAttached == value)
                {
                    return;
                }

                _isTaskbarAttached = value;
                if (value)
                {
                    StartFall();
                }
                else
                {
                    _isFalling = false;
                }
            }
        }

        /// <summary>씬에 놓은 크기 기준 배율.</summary>
        public float Scale
        {
            get { return _scale; }
        }

        public bool IsFalling
        {
            get { return _isFalling; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _character = GetComponent<CharacterAnimator>();
            _baseScale = transform.localScale;
        }

        private void Start()
        {
            _window = DesktopWindow.Current;
            if (_window == null)
            {
                //== 창이 없으면(Desktop Pet 설정 없음) 기다릴 배치도 없으므로 바로 세운다
                OnLayoutCompleted();
                return;
            }

            _window.DragStarted += OnDragStarted;
            _window.DragEnded += OnDragEnded;
            _window.LayoutCompleted += OnLayoutCompleted;

            //== 이미 배치가 끝난 뒤에 시작했으면 이벤트가 다시 오지 않으므로 바로 한 번 세운다
            if (_window.IsLayoutReady)
            {
                OnLayoutCompleted();
            }
        }

        private void OnDestroy()
        {
            if (_window != null)
            {
                _window.DragStarted -= OnDragStarted;
                _window.DragEnded -= OnDragEnded;
                _window.LayoutCompleted -= OnLayoutCompleted;
            }
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            if (_isFalling && _isDragging == false)
            {
                UpdateFall();
            }
        }

        private void LateUpdate()
        {
            MeasureBody();
        }

        #endregion

        #region Public API

        /// <summary>크기 배율을 바꿉니다. 피벗이 발이라 발 높이는 그대로입니다.</summary>
        /// <param name="save">자리를 DesktopWindow 에 저장할지. 시작할 때는 창이 기억한 자리를 복원하기 전이라 저장하지 않습니다.</param>
        public void SetScale(float scale, bool save = true)
        {
            scale = Mathf.Max(0.1f, scale);
            if (Mathf.Approximately(scale, _scale) && transform.localScale == _baseScale * scale)
            {
                return;
            }

            _scale = scale;
            transform.localScale = _baseScale * scale;
            ClampInsideX();

            if (_isTaskbarAttached)
            {
                SnapToFloor();
            }

            if (save)
            {
                Save();
            }
        }

        /// <summary>지금 출력 중인 모니터의 오른쪽 아래 구석(작업 표시줄 위)으로 옮깁니다.</summary>
        public void ResetPosition()
        {
            _isFalling = false;
            Rect area = GetOutputArea();
            float halfWidth = HalfWidth();
            float margin = _cornerMarginPixels * WorldPerPixel();

            Vector3 position = transform.position;
            position.x = Mathf.Max(area.xMin + halfWidth, area.xMax - halfWidth - margin);
            position.y = area.yMin;
            transform.position = position;
            Save();
        }

        /// <summary>
        /// 창이 다른 모니터로 옮겨 간 뒤(배치가 끝나 카메라가 맞춰진 뒤) 초기화합니다. 지금 배치 중이 아니면(배치가 이미 끝났거나 창이 없음) 바로 합니다.
        /// </summary>
        public void ResetPositionLater()
        {
            if (_window != null && _window.IsLayoutReady == false)
            {
                _isResetPending = true;
                return;
            }

            ResetPosition();
        }

        /// <summary>걸어 다닐 수 있는 가로 범위(월드). 캐릭터 가운데가 이 안에 있어야 몸이 화면 밖으로 나가지 않습니다.</summary>
        public bool TryGetWalkRange(out float minX, out float maxX)
        {
            Rect area = GetCurrentArea();
            float halfWidth = HalfWidth();
            minX = area.xMin + halfWidth;
            maxX = area.xMax - halfWidth;
            return maxX > minX;
        }

        /// <summary>화면 픽셀 하나가 월드에서 얼마인지.</summary>
        public float WorldPerPixel()
        {
            Camera camera = GetCamera();
            if (camera == null)
            {
                return 0.01f;
            }

            float z = transform.position.z;
            Vector3 a = DesktopSpace.ScreenToWorld(Vector2.zero, z, camera);
            Vector3 b = DesktopSpace.ScreenToWorld(new Vector2(0f, 100f), z, camera);
            return Mathf.Abs(b.y - a.y) / 100f;
        }

        /// <summary>지금 자리를 DesktopWindow 에 기록하고 저장합니다.</summary>
        public void Save()
        {
            if (_window != null)
            {
                _window.SaveNow();
            }
        }

        #endregion

        #region Private Helpers - Events

        private void OnDragStarted(Transform target)
        {
            if (IsMine(target))
            {
                _isDragging = true;
                _isFalling = false;
            }
        }

        private void OnDragEnded(Transform target)
        {
            if (IsMine(target) == false)
            {
                return;
            }

            _isDragging = false;
            if (_isTaskbarAttached)
            {
                StartFall();
            }
        }

        private bool IsMine(Transform target)
        {
            return target != null && (target == transform || transform.IsChildOf(target));
        }

        #endregion

        #region Private Helpers - Layout

        //== 창 배치(Overlay 크기 적용, 기억한 위치 복원)가 끝났다. 미룬 초기화가 있으면 하고, 아니면 붙이기가 켜져 있을 때 바닥에 세운다
        private void OnLayoutCompleted()
        {
            if (_isResetPending)
            {
                _isResetPending = false;
                ResetPosition();
                return;
            }

            if (_isTaskbarAttached == false || _isDragging)
            {
                return;
            }

            SnapToFloor();
            Save();
        }

        #endregion

        #region Private Helpers - Floor

        private void StartFall()
        {
            if (_isDragging)
            {
                return;
            }

            float target = GetFloorY();
            if (transform.position.y <= target)
            {
                //== 작업 표시줄 위에 놓았거나 이미 바닥이면 바로 세운다
                SnapToFloor();
                Save();
                return;
            }

            _isFalling = true;
            _fallSpeed = 0f;
        }

        private void UpdateFall()
        {
            float gravity = _gravityPixels * WorldPerPixel();
            _fallSpeed += gravity * Time.unscaledDeltaTime;
            Vector3 position = transform.position;
            position.y -= _fallSpeed * Time.unscaledDeltaTime;

            float target = GetFloorY();
            if (position.y <= target)
            {
                position.y = target;
                _isFalling = false;
            }

            transform.position = position;
            if (_isFalling == false)
            {
                Save();
            }
        }

        private void SnapToFloor()
        {
            _isFalling = false;
            Vector3 position = transform.position;
            position.y = GetFloorY();
            transform.position = position;
            ClampInsideX();
        }

        private void ClampInsideX()
        {
            if (TryGetWalkRange(out float minX, out float maxX) == false)
            {
                return;
            }

            Vector3 position = transform.position;
            position.x = Mathf.Clamp(position.x, minX, maxX);
            transform.position = position;
        }

        //== 캐릭터가 있는 모니터의 작업 영역 바닥(작업 표시줄 위)
        private float GetFloorY()
        {
            return GetCurrentArea().yMin;
        }

        //== 캐릭터가 있는 모니터의 작업 영역(월드). 모니터 정보가 없으면 카메라 화면
        private Rect GetCurrentArea()
        {
            Camera camera = GetCamera();
            if (DesktopSpace.Monitors.Count > 0 && DesktopSpace.TryGetMonitorAtWorld(transform.position, out DesktopMonitor monitor, camera))
            {
                return DesktopSpace.GetWorkAreaWorld(monitor, transform.position.z, camera);
            }

            return GetScreenArea(camera);
        }

        //== 설정의 출력 모니터 작업 영역. 모니터를 하나 고르지 않았으면 주 모니터
        private Rect GetOutputArea()
        {
            Camera camera = GetCamera();
            IReadOnlyList<DesktopMonitor> monitors = DesktopSpace.Monitors;
            if (monitors.Count == 0)
            {
                return GetScreenArea(camera);
            }

            int index = 0;
            if (_window != null && _window.Settings.overlayArea == DesktopOverlayArea.MonitorByIndex)
            {
                index = Mathf.Clamp(_window.Settings.overlayMonitorIndex, 0, monitors.Count - 1);
            }

            return DesktopSpace.GetWorkAreaWorld(monitors[index], transform.position.z, camera);
        }

        private Rect GetScreenArea(Camera camera)
        {
            float z = transform.position.z;
            Vector3 min = DesktopSpace.ScreenToWorld(Vector2.zero, z, camera);
            Vector3 max = DesktopSpace.ScreenToWorld(new Vector2(Screen.width, Screen.height), z, camera);
            return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
        }

        private Camera GetCamera()
        {
            if (_window != null && _window.TargetCamera != null)
            {
                return _window.TargetCamera;
            }

            return Camera.main;
        }

        #endregion

        #region Private Helpers - Body

        //== 서 있는 그림일 때만 너비를 잰다. 매달림 등 다른 그림은 크기가 달라 걸을 범위가 흔들린다
        private void MeasureBody()
        {
            if (_isDragging || _renderer.sprite == null || _character.CurrentClipName != _character.GetMotionClip(CharacterMotion.Idle))
            {
                return;
            }

            float scaleX = Mathf.Abs(transform.lossyScale.x);
            if (scaleX < 0.0001f)
            {
                return;
            }

            _halfWidthPerScale = _renderer.bounds.extents.x / scaleX;
        }

        private float HalfWidth()
        {
            if (float.IsNaN(_halfWidthPerScale))
            {
                return _renderer.sprite != null ? _renderer.bounds.extents.x : 0f;
            }

            return _halfWidthPerScale * Mathf.Abs(transform.lossyScale.x);
        }

        #endregion
    }
}
