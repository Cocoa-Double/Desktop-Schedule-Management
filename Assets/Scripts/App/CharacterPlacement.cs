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
    /// 발 위치는 서 있는 그림(Idle)의 아래 끝으로 잽니다. 애니메이션마다 그림 크기가 달라도 바닥이 흔들리지 않게 Idle 일 때만 다시 잽니다.
    /// 그림의 아래 끝은 앞쪽 신발 밑창 외곽선 몇 칸뿐이라 그대로 세우면 떠 보입니다. 그래서 발 박힘(그림 픽셀)만큼 바닥 아래로 내려 세웁니다. 그림 픽셀 단위라 크기 배율을 바꿔도 같은 비율로 박힙니다.
    /// 모니터 정보가 없으면(에디터 등) 카메라 화면 아래쪽을 바닥으로 씁니다. 자리를 옮긴 뒤에는 DesktopWindow 에 저장해 다음 실행에 복원됩니다.
    /// </para>
    /// </remarks>
    [RequireComponent(typeof(SpriteRenderer))]
    [RequireComponent(typeof(CharacterAnimator))]
    [DisallowMultipleComponent]
    public sealed class CharacterPlacement : MonoBehaviour
    {
        #region Constants

        //== DesktopWindow 가 기억한 위치를 복원한 뒤에 바닥에 맞추도록 몇 프레임 기다린다
        private const int SettleFrames = 3;

        #endregion

        #region Fields

        [Tooltip("떨어질 때 중력(초당 화면 픽셀²).")]
        [SerializeField]
        private float _gravityPixels = 5000f;

        [Tooltip("위치 초기화 때 화면 오른쪽 끝과의 여백(화면 픽셀).")]
        [SerializeField]
        private float _cornerMarginPixels = 24f;

        [Tooltip("발을 바닥 아래로 얼마나 박아 세울지(스프라이트 그림 픽셀). 그림 아래 끝이 신발 외곽선뿐이라 0 이면 떠 보입니다. 플레이 중에 바꾸면 바로 바닥에 다시 맞춥니다.")]
        [Min(0f)]
        [SerializeField]
        private float _feetSinkPixels = 8f;

        private SpriteRenderer _renderer;
        private CharacterAnimator _character;
        private DesktopWindow _window;

        private Vector3 _baseScale;
        private float _scale = 1f;
        private bool _isTaskbarAttached = true;

        //== 크기 1배당 발까지 거리와 반 너비(월드). 재기 전에는 NaN
        private float _feetPerScale = float.NaN;
        private float _halfWidthPerScale = float.NaN;

        private bool _isFalling;
        private float _fallSpeed;
        private bool _isDragging;

        //== 남은 프레임이 0 이 되면 할 일. -1 이면 없음
        private int _snapFrames = -1;
        private int _resetFrames = -1;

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
            if (_window != null)
            {
                _window.DragStarted += OnDragStarted;
                _window.DragEnded += OnDragEnded;
                _window.DisplayChanged += OnLayoutChanged;
                _window.SettingsChanged += OnSettingsChanged;
            }

            _snapFrames = SettleFrames;
        }

        private void OnDestroy()
        {
            if (_window != null)
            {
                _window.DragStarted -= OnDragStarted;
                _window.DragEnded -= OnDragEnded;
                _window.DisplayChanged -= OnLayoutChanged;
                _window.SettingsChanged -= OnSettingsChanged;
            }
        }

        #endregion

        #region Unity Events

        private void OnValidate()
        {
            //== 플레이 중에 발 박힘을 바꾸면 다음 프레임에 바닥에 다시 맞춘다
            if (Application.isPlaying && _isTaskbarAttached)
            {
                _snapFrames = 0;
            }
        }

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

            if (_resetFrames >= 0 && _resetFrames-- == 0)
            {
                ResetPosition();
            }

            if (_snapFrames >= 0 && _snapFrames-- == 0 && _isTaskbarAttached && _isDragging == false)
            {
                SnapToFloor();
            }
        }

        #endregion

        #region Public API

        /// <summary>크기 배율을 바꿉니다. 발 높이는 그대로 둡니다.</summary>
        /// <param name="save">자리를 DesktopWindow 에 저장할지. 시작할 때는 창이 기억한 자리를 복원하기 전이라 저장하지 않습니다.</param>
        public void SetScale(float scale, bool save = true)
        {
            scale = Mathf.Max(0.1f, scale);
            if (Mathf.Approximately(scale, _scale) && transform.localScale == _baseScale * scale)
            {
                return;
            }

            float feet = transform.position.y - FeetOffset();
            _scale = scale;
            transform.localScale = _baseScale * scale;

            Vector3 position = transform.position;
            position.y = feet + FeetOffset();
            transform.position = position;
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
            position.y = area.yMin + FeetOffset();
            transform.position = position;
            Save();
        }

        /// <summary>창이 다른 모니터로 옮겨 간 뒤(카메라가 맞춰진 뒤) 초기화하도록 몇 프레임 미룹니다.</summary>
        public void ResetPositionLater()
        {
            _resetFrames = SettleFrames;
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

        private void OnLayoutChanged()
        {
            _snapFrames = SettleFrames;
        }

        private void OnSettingsChanged(DesktopWindowSettings settings)
        {
            _snapFrames = SettleFrames;
        }

        private bool IsMine(Transform target)
        {
            return target != null && (target == transform || transform.IsChildOf(target));
        }

        #endregion

        #region Private Helpers - Floor

        private void StartFall()
        {
            if (_isDragging)
            {
                return;
            }

            float target = GetFloorY() + FeetOffset();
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

            float target = GetFloorY() + FeetOffset();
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
            position.y = GetFloorY() + FeetOffset();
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

        //== 서 있는 그림일 때만 발 위치와 너비를 잰다. 매달림 등 다른 그림은 크기가 달라 바닥이 흔들린다
        private void MeasureBody()
        {
            if (_isDragging || _renderer.sprite == null || _character.CurrentClipName != _character.GetMotionClip(CharacterMotion.Idle))
            {
                return;
            }

            Bounds bounds = _renderer.bounds;
            float scaleY = Mathf.Abs(transform.lossyScale.y);
            float scaleX = Mathf.Abs(transform.lossyScale.x);
            if (scaleY < 0.0001f || scaleX < 0.0001f)
            {
                return;
            }

            _feetPerScale = (transform.position.y - bounds.min.y) / scaleY;
            _halfWidthPerScale = bounds.extents.x / scaleX;
        }

        //== 오브젝트 위치에서 바닥에 닿는 점까지 거리(월드). 그림 아래 끝에서 발 박힘만큼 올라간 곳이 바닥에 닿는다
        private float FeetOffset()
        {
            float bottom;
            if (float.IsNaN(_feetPerScale))
            {
                bottom = _renderer.sprite != null ? transform.position.y - _renderer.bounds.min.y : 0f;
            }
            else
            {
                bottom = _feetPerScale * Mathf.Abs(transform.lossyScale.y);
            }

            return bottom - FeetSink();
        }

        //== 발 박힘(그림 픽셀)을 월드 거리로. 크기 배율을 따라간다
        private float FeetSink()
        {
            if (_feetSinkPixels <= 0f || _renderer.sprite == null)
            {
                return 0f;
            }

            return _feetSinkPixels / _renderer.sprite.pixelsPerUnit * Mathf.Abs(transform.lossyScale.y);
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
