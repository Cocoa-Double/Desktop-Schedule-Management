using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace DesktopSchedule.Data.Ai
{
    /// <summary>
    /// 이 PC 에 설치된 Codex(OpenAI codex CLI)를 비대화 모드(codex exec)로 한 번 불러 답 글을 받습니다. API 키 없이 사용자의 ChatGPT 구독 로그인으로 동작합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 실행: <c>codex exec --skip-git-repo-check --sandbox read-only --ephemeral --ignore-user-config --color never -o &lt;파일&gt; -</c>.
    /// 마지막 '-' 로 지시문과 글을 표준 입력에서 읽게 하고, 최종 답만 -o 파일로 받습니다(진행 로그와 섞이지 않게).
    /// codex exec 는 저장된 CLI 로그인(ChatGPT)을 그대로 씁니다. 구독 대신 API 키로 결제되지 않게 CODEX_API_KEY 는 지우고 실행합니다.
    /// </para>
    /// <para>
    /// 앱 전용 빈 폴더(temporaryCachePath/codex-run)에서 읽기 전용 샌드박스로 실행해 파일을 고치지 못하게 하고, 사용자 설정(MCP 서버 등)은 읽지 않으며 세션 기록도 남기지 않습니다.
    /// </para>
    /// <para>
    /// 찾는 곳(Windows): PATH 의 codex.exe·codex.cmd, %APPDATA%\npm\codex.cmd(npm 설치).
    /// </para>
    /// </remarks>
    public static class CodexClient
    {
        #region Constants

        private const int TimeoutMilliseconds = 120_000;
        private const string ReplyFileName = "reply.txt";
        private static readonly string[] RemovedVariables = { "CODEX_API_KEY" };

        #endregion

        #region Public API

        /// <summary>codex 실행 파일 경로. 없으면 null.</summary>
        public static string FindExecutable()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return CliRunner.FindExecutable("codex", Path.Combine(appData, "npm", "codex.cmd"));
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
                throw new AiTodoException("ai.error.codex_missing");
            }

            string workingDirectory = Path.Combine(Application.temporaryCachePath, "codex-run");
            Directory.CreateDirectory(workingDirectory);
            string replyPath = Path.Combine(workingDirectory, ReplyFileName);
            string arguments = "exec --skip-git-repo-check --sandbox read-only --ephemeral --ignore-user-config --color never -o \"" + replyPath + "\" -";
            string prompt = instruction + "\n\n<notes>\n" + input + "\n</notes>";

            return await UniTask.RunOnThreadPool(() =>
            {
                TryDelete(replyPath);
                try
                {
                    CliResult run = CliRunner.Run(executable, arguments, workingDirectory, prompt, RemovedVariables, TimeoutMilliseconds, "ai.error.codex_missing", cancellationToken);
                    string reply = File.Exists(replyPath) ? File.ReadAllText(replyPath) : string.Empty;
                    if (run.ExitCode == 0 && string.IsNullOrWhiteSpace(reply) == false)
                    {
                        return reply;
                    }

                    throw new AiTodoException(CliRunner.ReasonFor(run.Error + "\n" + run.Output, "ai.error.codex_login"), $"codex exec 종료 코드 {run.ExitCode}");
                }
                finally
                {
                    //== 정리한 글이 디스크에 남지 않게
                    TryDelete(replyPath);
                }
            }, true, cancellationToken);
        }

        #endregion

        #region Private Helpers

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
                //== 지울 수 없으면 다음 실행 때 다시 지운다
            }
        }

        #endregion
    }
}
