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
    public sealed class DashboardHitTester : ComponentHitTester<DashboardView>
    {
        #region Protected Methods

        protected override bool IsViewOpen(DashboardView view)
        {
            return view.IsOpen;
        }

        protected override bool IsViewHit(DashboardView view, Vector2 screenPoint)
        {
            return view.ContainsScreenPoint(screenPoint);
        }

        #endregion
    }
}
