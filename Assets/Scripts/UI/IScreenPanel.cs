using UnityEngine;

namespace DesktopSchedule.UI
{
    /// <summary>
    /// 투명 창 위에 IMGUI 로 그리는 패널. 열려 있는 동안 패널 위에서 클릭을 받도록 ScreenPanelHitTester 가 묻습니다.
    /// </summary>
    public interface IScreenPanel
    {
        bool IsOpen { get; }

        /// <summary>화면 좌표(왼쪽 아래 원점, 픽셀)가 패널 위인지.</summary>
        bool ContainsScreenPoint(Vector2 screenPosition);
    }
}
