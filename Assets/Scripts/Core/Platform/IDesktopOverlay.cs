namespace DesktopSchedule.Core.Platform
{
    /// <summary>
    /// 데스크톱 오버레이 창 제어. 투명 배경, 항상 위, 클릭 통과를 담당한다.
    /// </summary>
    /// <remarks>
    /// Windows 구현은 user32/dwmapi P/Invoke를 쓰고, 에디터에서는 아무것도 하지 않는 구현으로 대체한다.
    /// </remarks>
    public interface IDesktopOverlay
    {
        bool IsSupported { get; }

        //== 테두리 제거 + 배경 투명화
        void Apply();

        void SetTopMost(bool isTopMost);

        //== true면 마우스 입력이 뒤의 창으로 통과한다. 캐릭터/UI 위에 커서가 있을 때만 false로 바꾼다
        void SetClickThrough(bool isClickThrough);
    }
}
