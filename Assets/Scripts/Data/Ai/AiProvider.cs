namespace DesktopSchedule.Data.Ai
{
    /// <summary>할 일 정리에 쓸 AI. 설정에 숫자로 저장되므로 순서를 바꾸지 않습니다.</summary>
    public enum AiProvider
    {
        None = 0,
        Claude = 1,
        OpenAI = 2,
        Gemini = 3,

        //== 이 PC 의 Claude Code(claude -p). 키 없이 사용자의 Claude 구독으로
        ClaudeCode = 4
    }
}
