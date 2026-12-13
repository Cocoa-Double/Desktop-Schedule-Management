namespace DesktopSchedule.Character
{
    /// <summary>
    /// 캐릭터가 하는 동작입니다. 실제로 재생할 스프라이트 애니메이션은 CharacterAnimator 에서 동작마다 연결합니다.
    /// </summary>
    public enum CharacterMotion
    {
        //== 가만히 있기. 한 번만 재생하는 동작이 끝나면 돌아오는 기본 동작
        Idle = 0,

        //== 걷기
        Walk = 1,

        //== 드래그로 들려 있는 동안 매달림
        Hang = 2,

        //== 일정 알람
        Alarm = 3,

        //== 클릭 반응
        Interact = 4,

        //== 졸기
        Doze = 5
    }
}
