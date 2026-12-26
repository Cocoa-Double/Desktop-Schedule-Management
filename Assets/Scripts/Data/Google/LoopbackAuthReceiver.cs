using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;

namespace DesktopSchedule.Data.Google
{
    /// <summary>
    /// 구글 로그인 뒤 브라우저가 돌아오는 주소(http://127.0.0.1:포트/)를 PC 안에서만 열어 두고, 인증 코드를 받습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 데스크톱 앱용 OAuth 의 루프백 방식입니다. 127.0.0.1 의 빈 포트에 잠깐만 열고, 코드를 받거나 시간이 지나면 닫습니다. 외부에서는 접속할 수 없습니다.
    /// HttpListener 대신 TcpListener 로 요청 첫 줄만 읽어, 런타임마다 다른 HttpListener 지원 여부에 기대지 않습니다.
    /// </para>
    /// <para>
    /// 브라우저는 미리 연결만 열어 두거나 favicon 을 따로 요청하기도 하므로, code 나 error 가 담긴 요청이 올 때까지 연결을 계속 받습니다.
    /// 한 번 쓰고 버립니다(Dispose).
    /// </para>
    /// </remarks>
    public sealed class LoopbackAuthReceiver : IAuthRedirectReceiver
    {
        #region Nested Types

        /// <summary>돌아온 요청의 결과.</summary>
        public readonly struct Callback
        {
            public readonly string Code;
            public readonly string State;
            public readonly string Error;

            public Callback(string code, string state, string error)
            {
                Code = code;
                State = state;
                Error = error;
            }

            public bool HasCode
            {
                get { return string.IsNullOrEmpty(Code) == false; }
            }
        }

        #endregion

        #region Constants

        private const int MaxRequestBytes = 8192;

        //== 연결 하나가 요청 첫 줄을 보낼 때까지 기다리는 시간
        private const int ReadTimeoutSeconds = 5;

        private const string DoneHtml = "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Desktop Schedule</title></head>"
            + "<body style=\"font-family:sans-serif;text-align:center;margin-top:20%\"><h2>구글 로그인이 끝났어요.</h2><p>이 창을 닫고 앱으로 돌아가세요.</p></body></html>";

        private const string FailHtml = "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Desktop Schedule</title></head>"
            + "<body style=\"font-family:sans-serif;text-align:center;margin-top:20%\"><h2>구글 로그인을 마치지 못했어요.</h2><p>앱에서 다시 시도하세요.</p></body></html>";

        #endregion

        #region Fields

        private readonly TcpListener _listener;
        private bool _isDisposed;

        #endregion

        #region Properties

        /// <summary>구글 인증 요청의 redirect_uri 에 넣을 주소. 예: http://127.0.0.1:53124/</summary>
        public string RedirectUri { get; }

        #endregion

        #region Initialization

        /// <summary>127.0.0.1 의 빈 포트를 열어 둡니다.</summary>
        public LoopbackAuthReceiver()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            RedirectUri = $"http://127.0.0.1:{port}/";
        }

        #endregion

        #region Public API

        /// <summary>code 나 error 가 담긴 요청이 올 때까지 기다립니다. 취소되면 OperationCanceledException.</summary>
        public async UniTask<Callback> WaitAsync(CancellationToken cancellationToken)
        {
            //== AcceptTcpClientAsync 는 취소 토큰을 받지 않으므로 취소되면 리스너를 닫아 대기를 끝낸다
            using (cancellationToken.Register(Dispose))
            {
                while (true)
                {
                    TcpClient client;
                    try
                    {
                        client = await _listener.AcceptTcpClientAsync();
                    }
                    catch (Exception) when (cancellationToken.IsCancellationRequested)
                    {
                        throw new OperationCanceledException(cancellationToken);
                    }

                    using (client)
                    {
                        string target = await ReadRequestTargetAsync(client, cancellationToken);
                        if (target == null)
                        {
                            continue;
                        }

                        if (TryParseCallback(target, out Callback callback))
                        {
                            await WriteResponseAsync(client, 200, callback.HasCode ? DoneHtml : FailHtml);
                            return callback;
                        }

                        await WriteResponseAsync(client, 404, string.Empty);
                    }
                }
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            try
            {
                _listener.Stop();
            }
            catch (Exception e)
            {
                Log.Warning($"[Google] 로그인 수신 포트를 닫다가 예외: {e.Message}");
            }
        }

        #endregion

        #region Private Helpers

        //== "GET /?code=...&state=... HTTP/1.1" 에서 경로 부분만 꺼낸다. 헤더 끝까지 읽지 못해도 첫 줄만 있으면 된다
        //== 연결만 열고 아무것도 보내지 않는 브라우저 연결이 있으므로, 잠시 기다려도 안 오면 닫고 null 을 돌려준다
        private static async UniTask<string> ReadRequestTargetAsync(TcpClient client, CancellationToken cancellationToken)
        {
            NetworkStream stream = client.GetStream();
            byte[] buffer = new byte[MaxRequestBytes];
            int total = 0;

            using (CancellationTokenSource readTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                readTimeout.CancelAfter(TimeSpan.FromSeconds(ReadTimeoutSeconds));

                //== 소켓 읽기가 취소 토큰을 무시하는 런타임이 있어, 시간이 지나면 연결을 닫아 읽기를 끝낸다
                using (readTimeout.Token.Register(client.Close))
                {
                    try
                    {
                        while (total < buffer.Length)
                        {
                            int read = await stream.ReadAsync(buffer, total, buffer.Length - total, readTimeout.Token);
                            if (read <= 0)
                            {
                                break;
                            }

                            total += read;
                            if (IndexOfLineEnd(buffer, total) >= 0)
                            {
                                break;
                            }
                        }
                    }
                    catch (Exception) when (cancellationToken.IsCancellationRequested == false)
                    {
                        return null;
                    }
                }
            }

            if (total == 0)
            {
                return null;
            }

            int lineEnd = IndexOfLineEnd(buffer, total);
            string firstLine = Encoding.ASCII.GetString(buffer, 0, lineEnd >= 0 ? lineEnd : total);
            string[] parts = firstLine.Split(' ');
            return parts.Length >= 2 ? parts[1] : string.Empty;
        }

        private static int IndexOfLineEnd(byte[] buffer, int length)
        {
            for (int i = 0; i < length - 1; i++)
            {
                if (buffer[i] == '\r' && buffer[i + 1] == '\n')
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool TryParseCallback(string target, out Callback callback)
        {
            callback = default;
            int queryStart = target.IndexOf('?');
            if (queryStart < 0)
            {
                return false;
            }

            string code = null;
            string state = null;
            string error = null;
            string[] pairs = target.Substring(queryStart + 1).Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                int equals = pairs[i].IndexOf('=');
                if (equals <= 0)
                {
                    continue;
                }

                string name = pairs[i].Substring(0, equals);
                string value = Uri.UnescapeDataString(pairs[i].Substring(equals + 1).Replace('+', ' '));
                switch (name)
                {
                    case "code":
                        code = value;
                        break;
                    case "state":
                        state = value;
                        break;
                    case "error":
                        error = value;
                        break;
                }
            }

            if (code == null && error == null)
            {
                return false;
            }

            callback = new Callback(code, state, error);
            return true;
        }

        private static async UniTask WriteResponseAsync(TcpClient client, int statusCode, string html)
        {
            try
            {
                byte[] body = Encoding.UTF8.GetBytes(html);
                string statusText = statusCode == 200 ? "OK" : "Not Found";
                string header = $"HTTP/1.1 {statusCode} {statusText}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n";
                byte[] headerBytes = Encoding.ASCII.GetBytes(header);

                NetworkStream stream = client.GetStream();
                await stream.WriteAsync(headerBytes, 0, headerBytes.Length);
                await stream.WriteAsync(body, 0, body.Length);
                await stream.FlushAsync();
            }
            catch (Exception e)
            {
                //== 브라우저가 먼저 닫아도 코드는 이미 받았으므로 무시한다
                Log.Warning($"[Google] 로그인 응답 페이지를 보내지 못했다: {e.Message}");
            }
        }

        #endregion
    }
}
