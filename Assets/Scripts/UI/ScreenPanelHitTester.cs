using System.Collections.Generic;
using Cocoa.Lib.Desktop;
using UnityEngine;

namespace DesktopSchedule.UI
{
    /// <summary>
    /// 같은 오브젝트의 IScreenPanel(말풍선, 빠른 입력창 등) 중 열린 것 위에서 클릭을 받게 합니다.
    /// </summary>
    /// <remarks>
    /// 패널마다 히트 테스터를 따로 두지 않도록 하나로 묶습니다. 열린 패널이 없으면 판정에서 빠집니다.
    /// 컴포넌트가 꺼진 패널(트레이로 숨김 등)은 열려 있어도 그리지 않으므로 판정에서 뺍니다.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class ScreenPanelHitTester : DesktopHitTesterBehaviour
    {
        #region Fields

        private readonly List<IScreenPanel> _panels = new List<IScreenPanel>();

        #endregion

        #region Properties

        public override bool IsActive
        {
            get
            {
                if (isActiveAndEnabled == false)
                {
                    return false;
                }

                CollectPanels();
                for (int i = 0; i < _panels.Count; i++)
                {
                    if (IsShown(_panels[i]))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        #endregion

        #region Public API

        public override DesktopHitResult HitTest(Vector2 screenPoint)
        {
            CollectPanels();
            for (int i = 0; i < _panels.Count; i++)
            {
                if (IsShown(_panels[i]) && _panels[i].ContainsScreenPoint(screenPoint))
                {
                    return DesktopHitResult.Hit;
                }
            }

            return DesktopHitResult.Miss;
        }

        #endregion

        #region Private Helpers

        //== 패널은 씬에 고정이라 처음 한 번만 모은다
        private void CollectPanels()
        {
            if (_panels.Count == 0)
            {
                GetComponents(_panels);
            }
        }

        //== 열려 있고 실제로 그리는 중인지(꺼진 컴포넌트는 OnGUI 가 돌지 않음)
        private static bool IsShown(IScreenPanel panel)
        {
            if (panel.IsOpen == false)
            {
                return false;
            }

            return !(panel is Behaviour behaviour) || behaviour.isActiveAndEnabled;
        }

        #endregion
    }
}
