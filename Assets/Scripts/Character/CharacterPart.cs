namespace DesktopSchedule.Character
{
    /// <summary>
    /// 클릭 반응을 나누는 캐릭터 부위.
    /// </summary>
    public enum CharacterPart
    {
        /// <summary>어느 부위에도 들지 않음. 기본 클릭 반응(Interact)을 씁니다.</summary>
        None = 0,

        Head = 1,
        Body = 2,
        Tail = 3,
    }
}
