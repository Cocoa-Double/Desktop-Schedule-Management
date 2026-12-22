namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 화면에서 나는 소리의 종류. 화면은 종류만 알리고(UiControls.Play), 어떤 소리를 낼지는 앱(AppAudio)이 정합니다.
    /// </summary>
    /// <remarks>
    /// 씬(AppAudio 의 Ui Sounds)에 숫자로 저장되므로 있던 값은 바꾸지 말고 새 종류는 뒤에 더합니다.
    /// </remarks>
    public enum UiSound
    {
        //== 기본 단추
        Click = 0,

        ToggleOn = 1,

        ToggleOff = 2,

        //== 창·드롭다운 열기
        Open = 3,

        //== 창 닫기
        Close = 4,

        //== 할 일을 끝냄
        Done = 5,

        //== 일정·할 일·메모를 지움
        Delete = 6,

        //== 입력 오류, 저장 실패
        Error = 7
    }
}
