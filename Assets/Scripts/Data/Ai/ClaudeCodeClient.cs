using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Common;
using UnityEngine;

namespace DesktopSchedule.Data.Ai
{
    /// <summary>
    /// 이 PC 에 설치된 Claude Code(claude CLI)를 비대화 모드(claude -p)로 한 번 불러 답 글을 받습니다. 따로 API 키 없이 사용자의 Claude 구독(Pro·Max)으로 동작합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 실행: <c>claude -p --output-format json --max-turns 1 --permission-mode dontAsk --strict-mcp-config --disallowedTools "*"</c>(도구·MCP 없이 글만 답함). 지시문과 정리할 글은 표준 입력으로 보냅니다(CliRunner). 답은 JSON 의 result, 실패는 is_error 로 압니다.
    /// </para>
    /// <para>
    /// 구독으로 돌도록 ANTHROPIC_API_KEY 환경 변수는 지우고 실행합니다(있으면 Claude Code 가 구독 대신 그 키로 결제함). --bare 도 쓰지 않습니다(bare 는 구독 로그인을 쓰지 않음).
    /// 프로젝트 폴더의 훅·MCP·CLAUDE.md 를 읽지 않도록 앱 전용 빈 폴더(temporaryCachePath/claude-run)에서 실행하고, 도구는 dontAsk 로 승인 없이는 쓰지 못하게 합니다.
    /// </para>
    /// <para>
    /// 찾는 곳(Windows): PATH 의 claude.exe·claude.cmd, %USERPROFILE%\.local\bin\claude.exe(설치 프로그램), %APPDATA%\npm\claude.cmd(npm).
    /// </para>
    /// </remarks>
    public static class ClaudeCodeClient
    {
        #region Constants

        private const int TimeoutMilliseconds = 120_000;
        //== 도구·MCP 서버를 모두 빼서(--disallowedTools "*", --strict-mcp-config) 정리할 글에 섞인 지시로 사용자가 허용해 둔 도구가 실행되지 않게 한다
        private const string Arguments = "-p --output-format json --max-turns 1 --permission-mode dontAsk --strict-mcp-config --disallowedTools \"*\"";
        private static readonly string[] RemovedVariables = { "ANTHROPIC_API_KEY" };

        #endregion

        #region Public API

        /// <summary>claude 실행 파일 경로. 없으면 null.</summary>
        public static string FindExecutable()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            string home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
            string appData = System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData);
            return CliRunner.FindExecutable("claude", Path.Combine(home, ".local", "bin", "claude.exe"), Path.Combine(appData, "npm", "claude.cmd"));
#else
            return null;
#endif
        }

        /// <summary>지시문과 글을 보내 답 글을 받습니다. 실패하면 AiTodoException(이유 글 키).</summary>
        public static async UniTask<string> CompleteAsync(string instruction, string input, CancellationToken cancellationToken)
        {
            string executable = FindExecutable();
            if (executable == null)
            {
                throw new AiTodoException("ai.error.cc_missing");
            }

            string workingDirectory = Path.Combine(Application.temporaryCachePath, "claude-run");
            Directory.CreateDirectory(workingDirectory);
            string prompt = instruction + "\n\n<notes>\n" + input + "\n</notes>";
            CliResult result = await UniTask.RunOnThreadPool(
                () => CliRunner.Run(executable, Arguments, workingDirectory, prompt, RemovedVariables, TimeoutMilliseconds, "ai.error.cc_missing", cancellationToken),
                true, cancellationToken);
            return ReadResult(result);
        }

        #endregion

        #region Private Helpers

        //== {"result": "...", "is_error": false, ...}. 로그인 안 됨·한도 같은 실패도 result 에 글로 온다
        private static string ReadResult(CliResult run)
        {
            if (MiniJson.TryParseEmbeddedObject(run.Output, out var root))
            {
                string result = MiniJson.Get(root, "result") as string;
                bool isError = MiniJson.Get(root, "is_error") is bool flag && flag;
                if (isError == false && run.ExitCode == 0 && string.IsNullOrEmpty(result) == false)
                {
                    return result;
                }

                throw new AiTodoException(CliRunner.ReasonFor(result + "\n" + run.Error, "ai.error.cc_login"), "claude -p 실패");
            }

            throw new AiTodoException(CliRunner.ReasonFor(run.Output + "\n" + run.Error, "ai.error.cc_login"), $"claude -p 종료 코드 {run.ExitCode}");
        }

        #endregion
    }
}
