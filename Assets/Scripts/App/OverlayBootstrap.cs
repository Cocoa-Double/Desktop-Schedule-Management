using Cocoa.Lib.Util;
using DesktopSchedule.Core.Platform;
using DesktopSchedule.Platform.Windows;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 시작 시 플레이어 창을 투명 오버레이로 전환한다. 씬에 하나 배치한다.
    /// </summary>
    /// <remarks>
    /// 4단계 검증용 최소 구성. 클릭 통과 자동 토글은 5단계에서 추가하고, 이후 AppBootstrap으로 흡수한다.
    /// </remarks>
    public sealed class OverlayBootstrap : MonoBehaviour
    {
        #region Fields

        [SerializeField]
        private Camera _targetCamera;

        [SerializeField]
        private bool _isTopMost = true;

        //== 4단계 확인용. 켜면 창 전체가 클릭 통과되어 뒤의 창을 조작할 수 있다
        [SerializeField]
        private bool _isClickThrough;

        private IDesktopOverlay _overlay;

        #endregion

        #region Properties

        public IDesktopOverlay Overlay
        {
            get { return _overlay; }
        }

        #endregion

        #region Unity Events

        private void Awake()
        {
            Application.runInBackground = true;
            PrepareCamera();
        }

        private void Start()
        {
            _overlay = DesktopOverlayFactory.Create();
            if (_overlay.IsSupported == false)
            {
                Log.Info("[Overlay] 지원하지 않는 환경이라 창 전환을 건너뛴다 (에디터 등).");
                return;
            }

            _overlay.Apply();
            _overlay.SetTopMost(_isTopMost);
            _overlay.SetClickThrough(_isClickThrough);
            Log.Info("[Overlay] 투명 오버레이 적용 완료.");
        }

        #endregion

        #region Private Helpers

        //== 배경을 알파 0 단색으로. 이 알파가 창 투명도가 된다
        private void PrepareCamera()
        {
            Camera targetCamera = _targetCamera != null ? _targetCamera : Camera.main;
            if (targetCamera == null)
            {
                Log.Warning("[Overlay] 대상 카메라가 없다.");
                return;
            }

            targetCamera.clearFlags = CameraClearFlags.SolidColor;
            targetCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            targetCamera.allowHDR = false;
        }

        #endregion
    }
}
