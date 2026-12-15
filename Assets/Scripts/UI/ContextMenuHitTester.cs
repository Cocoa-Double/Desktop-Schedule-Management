using Cocoa.Lib.Desktop;
using UnityEngine;

namespace DesktopSchedule.UI
{
    /// <summary>
    /// 우클릭 메뉴가 열려 있는 동안 창이 클릭을 받게 합니다. ContextMenuView 와 같은 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// 창은 평소 캐릭터의 불투명 픽셀 위에서만 클릭을 받습니다(PixelAlphaHitTester). 메뉴는 IMGUI 로 그려 그 판정에 기대지 않고 여기서 직접 답합니다.
    /// 메뉴가 열려 있으면 화면 어디든 Hit 을 돌려줍니다. 메뉴 밖 클릭이 뒤 창으로 흘러가 버리면 메뉴가 닫히지 않기 때문입니다.
    /// 그래서 메뉴를 연 동안 바깥을 처음 누르면 그 클릭은 메뉴를 닫는 데만 쓰이고 뒤 창에는 가지 않습니다(일반 우클릭 메뉴와 같음).
    /// </remarks>
    [RequireComponent(typeof(ContextMenuView))]
    [DisallowMultipleComponent]
    public sealed class ContextMenuHitTester : DesktopHitTesterBehaviour
    {
        #region Fields

        private ContextMenuView _menuView;

        #endregion

        #region Properties

        public override bool IsActive
        {
            get { return isActiveAndEnabled && MenuView != null && MenuView.IsOpen; }
        }

        private ContextMenuView MenuView
        {
            get
            {
                if (_menuView == null)
                {
                    _menuView = GetComponent<ContextMenuView>();
                }

                return _menuView;
            }
        }

        #endregion

        #region Public API

        public override DesktopHitResult HitTest(Vector2 screenPoint)
        {
            return MenuView != null && MenuView.IsOpen ? DesktopHitResult.Hit : DesktopHitResult.Miss;
        }

        #endregion
    }
}
