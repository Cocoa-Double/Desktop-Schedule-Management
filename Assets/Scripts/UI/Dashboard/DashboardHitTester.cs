using Cocoa.Lib.Desktop;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 일정·메모·집중 창이 열려 있으면 창 위에서 클릭을 받게 합니다. DashboardView 와 같은 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// 창은 IMGUI 로 그려 PixelAlphaHitTester 가 알 수 없으므로 여기서 창 사각형으로 답합니다.
    /// 창 밖은 Miss 라서, 창을 연 채로도 뒤의 바탕화면을 그대로 쓸 수 있습니다.
    /// </remarks>
    [RequireComponent(typeof(DashboardView))]
    [DisallowMultipleComponent]
    public sealed class DashboardHitTester : DesktopHitTesterBehaviour
    {
        #region Fields

        private DashboardView _view;

        #endregion

        #region Properties

        public override bool IsActive
        {
            get { return isActiveAndEnabled && View != null && View.IsOpen; }
        }

        private DashboardView View
        {
            get
            {
                if (_view == null)
                {
                    _view = GetComponent<DashboardView>();
                }

                return _view;
            }
        }

        #endregion

        #region Public API

        public override DesktopHitResult HitTest(Vector2 screenPoint)
        {
            return View != null && View.ContainsScreenPoint(screenPoint) ? DesktopHitResult.Hit : DesktopHitResult.Miss;
        }

        #endregion
    }
}
