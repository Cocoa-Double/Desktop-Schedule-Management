namespace DesktopSchedule.Data.Ai
{
    /// <summary>할 일 정리 방식. 설정에 숫자로 저장되므로 숫자를 바꾸지 않습니다(설정 목록의 순서는 AiController 가 따로 정함).</summary>
    public enum AiProvider
    {
        //== 정리 단추를 쓰지 않음
        None = 0,

        //== API 키(사용량만큼 결제. Gemini 는 무료 한도 있음)
        Claude = 1,
        OpenAI = 2,
        Gemini = 3,

        //== 이 PC 의 Claude Code(claude -p). 키 없이 사용자의 Claude 구독으로
        ClaudeCode = 4,

        //== AI 없이 이 PC 안에서 하는 기본 정리(TodoTidy). 무료·설치 없음. 기본값
        Basic = 5,

        //== 이 PC 에서 도는 Ollama. 무료, 글이 밖으로 나가지 않음
        Ollama = 6,

        //== 이 PC 의 Codex(codex exec). 키 없이 사용자의 ChatGPT 구독으로
        Codex = 7
    }
}
