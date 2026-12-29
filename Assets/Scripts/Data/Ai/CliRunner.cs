using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace DesktopSchedule.Data.Ai
{
    /// <summary>
    /// 이 PC 에 설치된 AI 명령줄 도구(Claude Code, Codex)를 찾고 한 번 실행합니다. ClaudeCodeClient·CodexClient 가 씁니다.
    /// </summary>
    /// <remarks>
    /// 찾기: PATH 의 이름.exe·이름.cmd, 다음 knownPaths 순서. Windows 와 Windows 에디터에서만 찾고, 다른 곳에서는 늘 null 입니다.
    /// 실행: .cmd 는 cmd.exe /d /s /c 로 감쌉니다. 정리할 글은 명령줄이 아니라 표준 입력(UTF-8)으로 보내 줄바꿈·따옴표가 깨지지 않게 합니다.
    /// 주어진 환경 변수(API 키 등)를 지우고 실행해, 구독 로그인 대신 API 결제로 넘어가지 않게 합니다. 제한 시간이 지나거나 취소되면 끕니다.
    /// 호출한 스레드를 막으므로 스레드 풀에서 부릅니다.
    /// </remarks>
    internal static class CliRunner
    {
        #region Public API

        public static string FindExecutable(string name, params string[] knownPaths)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            string path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            string[] folders = path.Split(Path.PathSeparator);
            for (int i = 0; i < folders.Length; i++)
            {
                //== 상대 경로(현재 폴더 기준)는 보지 않는다(작업 폴더에 같은 이름 실행 파일을 두어 바꿔치기하지 못하게)
                string folder = folders[i].Trim().Trim('"');
                if (folder.Length == 0 || Path.IsPathRooted(folder) == false)
                {
                    continue;
                }

                string found = FindIn(folder, name);
                if (found != null)
                {
                    return found;
                }
            }

            for (int i = 0; i < knownPaths.Length; i++)
            {
                if (string.IsNullOrEmpty(knownPaths[i]) == false && File.Exists(knownPaths[i]))
                {
                    return knownPaths[i];
                }
            }
#endif
            return null;
        }

        /// <summary>
        /// 실행하고 끝날 때까지 기다립니다. 시작하지 못하면 missingKey, 시간이 지나면 ai.error.timeout 으로 AiTodoException. 취소되면 OperationCanceledException.
        /// </summary>
        public static CliResult Run(string executable, string arguments, string workingDirectory, string standardInput, string[] removeVariables, int timeoutMilliseconds, string missingKey, CancellationToken cancellationToken)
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
                info.Arguments = "/d /s /c \"\"" + executable + "\" " + arguments + "\"";
            }
            else
            {
                info.FileName = executable;
                info.Arguments = arguments;
            }

            for (int i = 0; i < removeVariables.Length; i++)
            {
                info.EnvironmentVariables.Remove(removeVariables[i]);
            }

            Process process;
            try
            {
                process = Process.Start(info);
            }
            catch (Exception)
            {
                throw new AiTodoException(missingKey);
            }

            if (process == null)
            {
                throw new AiTodoException(missingKey);
            }

            using (process)
            {
                System.Threading.Tasks.Task<string> output = process.StandardOutput.ReadToEndAsync();
                System.Threading.Tasks.Task<string> error = process.StandardError.ReadToEndAsync();

                byte[] bytes = new UTF8Encoding(false).GetBytes(standardInput ?? string.Empty);
                process.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                process.StandardInput.BaseStream.Flush();
                process.StandardInput.Close();

                int waited = 0;
                while (process.WaitForExit(200) == false)
                {
                    waited += 200;
                    if (cancellationToken.IsCancellationRequested || waited >= timeoutMilliseconds)
                    {
                        TryKill(process);
                        cancellationToken.ThrowIfCancellationRequested();
                        throw new AiTodoException("ai.error.timeout");
                    }
                }

                process.WaitForExit();
                return new CliResult(process.ExitCode, output.Result, error.Result);
            }
        }

        /// <summary>실패 글로 이유를 짐작합니다: 로그인 → loginKey, 한도 → ai.error.limit, 그 밖 → ai.error.server.</summary>
        public static string ReasonFor(string message, string loginKey)
        {
            string text = (message ?? string.Empty).ToLowerInvariant();
            if (text.Contains("login") || text.Contains("log in") || text.Contains("sign in") || text.Contains("authenticat") || text.Contains("oauth") || text.Contains("credential") || text.Contains("unauthorized"))
            {
                return loginKey;
            }

            if (text.Contains("limit") || text.Contains("credit") || text.Contains("quota") || text.Contains("rate"))
            {
                return "ai.error.limit";
            }

            return "ai.error.server";
        }

        #endregion

        #region Private Helpers

        private static string FindIn(string folder, string name)
        {
            if (string.IsNullOrEmpty(folder))
            {
                return null;
            }

            try
            {
                string exe = Path.Combine(folder, name + ".exe");
                if (File.Exists(exe))
                {
                    return exe;
                }

                string cmd = Path.Combine(folder, name + ".cmd");
                return File.Exists(cmd) ? cmd : null;
            }
            catch (ArgumentException)
            {
                //== PATH 에 잘못된 글자가 든 항목
                return null;
            }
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

    /// <summary>명령줄 도구 한 번 실행한 결과.</summary>
    internal readonly struct CliResult
    {
        public CliResult(int exitCode, string output, string error)
        {
            ExitCode = exitCode;
            Output = output ?? string.Empty;
            Error = error ?? string.Empty;
        }

        public int ExitCode { get; }

        public string Output { get; }

        public string Error { get; }
    }
}
