namespace DesktopSchedule.Data.Ai
{
    /// <summary>할 일 정리에 쓸 AI. 설정에 숫자로 저장되므로 순서를 바꾸지 않습니다.</summary>
    public enum AiProvider
    {
        None = 0,
        Claude = 1,
        OpenAI = 2,
        Gemini = 3
    }
}
