using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Common;
using UnityEngine;

namespace DesktopSchedule.Data.Ai
{
    /// <summary>
    /// 이 PC 에 설치된 Claude Code(claude CLI)를 비대화 모드(claude -p)로 한 번 불러 답 글을 받습니다. 따로 API 키 없이 사용자의 Claude 구독으로 동작합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 실행: <c>claude -p --output-format json --max-turns 1 --permission-mode dontAsk</c>. 지시문과 정리할 글은 명령줄이 아니라 표준 입력(UTF-8)으로 보냅니다
    /// (줄바꿈·따옴표가 명령줄에서 깨지지 않게, 길이 제한도 없게). 답은 JSON 의 result, 실패는 is_error 로 압니다.
    /// </para>
    /// <para>
    /// 구독으로 돌도록 ANTHROPIC_API_KEY 환경 변수는 지우고 실행합니다(있으면 Claude Code 가 구독 대신 그 키로 결제함). --bare 도 쓰지 않습니다(bare 는 구독 로그인을 쓰지 않음).
    /// 프로젝트 폴더의 훅·MCP·CLAUDE.md 를 읽지 않도록 앱 전용 빈 폴더(temporaryCachePath/claude-run)에서 실행하고, 도구는 dontAsk 로 승인 없이는 쓰지 못하게 합니다.
    /// </para>
    /// <para>
    /// 찾는 곳(Windows): PATH 의 claude.exe·claude.cmd, %USERPROFILE%\.local\bin\claude.exe(설치 프로그램), %APPDATA%\npm\claude.cmd(npm). .cmd 는 cmd.exe 로 실행합니다.
    /// 다른 OS 와 에디터 밖 플랫폼에서는 찾지 않습니다.
    /// </para>
    /// </remarks>
    public static class ClaudeCodeClient
    {
        #region Constants

        private const int TimeoutMilliseconds = 120_000;
        private const string Arguments = "-p --output-format json --max-turns 1 --permission-mode dontAsk";

        #endregion

        #region Public API

        /// <summary>claude 실행 파일 경로. 없으면 null.</summary>
        public static string FindExecutable()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            string path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            string[] folders = path.Split(Path.PathSeparator);
            for (int i = 0; i < folders.Length; i++)
            {
                string found = FindIn(folders[i].Trim().Trim('"'));
                if (found != null)
                {
                    return found;
                }
            }

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string[] known =
            {
                Path.Combine(home, ".local", "bin", "claude.exe"),
                Path.Combine(appData, "npm", "claude.cmd")
            };

            for (int i = 0; i < known.Length; i++)
            {
                if (File.Exists(known[i]))
                {
                    return known[i];
                }
            }
#endif
            return null;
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
            return await UniTask.RunOnThreadPool(() => Run(executable, workingDirectory, prompt, cancellationToken), true, cancellationToken);
        }

        #endregion

        #region Private Helpers

        private static string FindIn(string folder)
        {
            if (string.IsNullOrEmpty(folder))
            {
                return null;
            }

            try
            {
                string exe = Path.Combine(folder, "claude.exe");
                if (File.Exists(exe))
                {
                    return exe;
                }

                string cmd = Path.Combine(folder, "claude.cmd");
                return File.Exists(cmd) ? cmd : null;
            }
            catch (ArgumentException)
            {
                //== PATH 에 잘못된 글자가 든 항목
                return null;
            }
        }

        private static string Run(string executable, string workingDirectory, string prompt, CancellationToken cancellationToken)
        {
            ProcessStartInfo info = new ProcessStartInfo
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = workingDirectory,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            if (executable.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase))
            {
                info.FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
                info.Arguments = "/d /s /c \"\"" + executable + "\" " + Arguments + "\"";
            }
            else
            {
                info.FileName = executable;
                info.Arguments = Arguments;
            }

            //== 구독 대신 API 결제로 넘어가지 않게
            info.EnvironmentVariables.Remove("ANTHROPIC_API_KEY");

            Process process;
            try
            {
                process = Process.Start(info);
            }
            catch (Exception)
            {
                throw new AiTodoException("ai.error.cc_missing");
            }

            if (process == null)
            {
                throw new AiTodoException("ai.error.cc_missing");
            }

            using (process)
            {
                System.Threading.Tasks.Task<string> output = process.StandardOutput.ReadToEndAsync();
                System.Threading.Tasks.Task<string> error = process.StandardError.ReadToEndAsync();

                byte[] bytes = new UTF8Encoding(false).GetBytes(prompt);
                process.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                process.StandardInput.BaseStream.Flush();
                process.StandardInput.Close();

                int waited = 0;
                while (process.WaitForExit(200) == false)
                {
                    waited += 200;
                    if (cancellationToken.IsCancellationRequested || waited >= TimeoutMilliseconds)
                    {
                        TryKill(process);
                        cancellationToken.ThrowIfCancellationRequested();
                        throw new AiTodoException("ai.error.timeout");
                    }
                }

                process.WaitForExit();
                return ReadResult(output.Result, error.Result, process.ExitCode);
            }
        }

        //== {"result": "...", "is_error": false, ...}. 로그인 안 됨·한도 같은 실패도 result 에 글로 온다
        private static string ReadResult(string stdout, string stderr, int exitCode)
        {
            if (MiniJson.TryParseEmbeddedObject(stdout, out var root))
            {
                string result = MiniJson.Get(root, "result") as string;
                bool isError = MiniJson.Get(root, "is_error") is bool flag && flag;
                if (isError == false && exitCode == 0 && string.IsNullOrEmpty(result) == false)
                {
                    return result;
                }

                throw new AiTodoException(ReasonFor(result + "\n" + stderr), "claude -p 실패");
            }

            throw new AiTodoException(ReasonFor(stdout + "\n" + stderr), $"claude -p 종료 코드 {exitCode}");
        }

        private static string ReasonFor(string message)
        {
            string text = (message ?? string.Empty).ToLowerInvariant();
            if (text.Contains("login") || text.Contains("log in") || text.Contains("authenticat") || text.Contains("oauth") || text.Contains("credential"))
            {
                return "ai.error.cc_login";
            }

            if (text.Contains("limit") || text.Contains("credit") || text.Contains("quota") || text.Contains("rate"))
            {
                return "ai.error.limit";
            }

            return "ai.error.server";
        }

        private static void TryKill(Process process)
        {
            try
            {
                if (process.HasExited == false)
                {
                    process.Kill();
                }
            }
            catch (Exception)
            {
                //== 이미 끝났거나 끌 수 없음
            }
        }

        #endregion
    }
}
