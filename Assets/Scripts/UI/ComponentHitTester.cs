using Cocoa.Lib.Desktop;
using UnityEngine;

namespace DesktopSchedule.UI
{
    /// <summary>
    /// 같은 오브젝트의 IMGUI 화면(TView) 하나가 열려 있는 동안 창이 클릭을 받게 하는 히트 테스터의 공통 바탕.
    /// </summary>
    /// <remarks>
    /// 화면 컴포넌트를 처음 쓸 때 한 번 찾아 둡니다. 하위 클래스는 열려 있는지(IsViewOpen)와 그 점을 받을지(IsViewHit)만 답합니다.
    /// 씬 컴포넌트로 붙는 하위 클래스(ContextMenuHitTester, DashboardHitTester)는 이름·파일을 바꾸지 않습니다(씬 참조가 깨짐).
    /// </remarks>
    public abstract class ComponentHitTester<TView> : DesktopHitTesterBehaviour where TView : Component
    {
        #region Fields

        private TView _view;

        #endregion

        #region Properties

        public override bool IsActive
        {
            get { return isActiveAndEnabled && View != null && IsViewOpen(View); }
        }

        /// <summary>같은 오브젝트의 화면 컴포넌트. 없으면 null.</summary>
        protected TView View
        {
            get
            {
                if (_view == null)
                {
                    _view = GetComponent<TView>();
                }

                return _view;
            }
        }

        #endregion

        #region Public API

        public override DesktopHitResult HitTest(Vector2 screenPoint)
        {
            return View != null && IsViewHit(View, screenPoint) ? DesktopHitResult.Hit : DesktopHitResult.Miss;
        }

        #endregion

        #region Protected Methods

        /// <summary>화면이 열려 있는지(닫혀 있으면 판정에서 빠짐).</summary>
        protected abstract bool IsViewOpen(TView view);

        /// <summary>화면 좌표(왼쪽 아래 원점, 픽셀)에서 클릭을 받을지.</summary>
        protected abstract bool IsViewHit(TView view, Vector2 screenPoint);

        #endregion
    }
}
