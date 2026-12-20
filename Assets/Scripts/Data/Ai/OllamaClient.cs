using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Data.Ai
{
    /// <summary>
    /// 이 PC 에서 도는 Ollama(무료 로컬 AI)에 할 일 정리를 맡깁니다. 키·가입·결제가 없고 글이 PC 밖으로 나가지 않습니다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>모델 목록: GET http://127.0.0.1:11434/api/tags → models[].name. 응답이 없으면 Ollama 가 꺼져 있거나 설치되지 않은 것.</item>
    /// <item>정리: POST /api/chat {model, messages:[system, user], stream:false, format:"json", options:{temperature:0}} → message.content.</item>
    /// </list>
    /// 이 PC(127.0.0.1)에만 연결합니다. 평문 HTTP 를 막는 플레이어 설정(Allow downloads over HTTP)에 걸리지 않도록 UnityWebRequest 대신 HttpClient 를 씁니다.
    /// 처음 부를 때 모델을 메모리에 올리느라 오래 걸릴 수 있어 정리 제한 시간을 넉넉히 둡니다.
    /// </remarks>
    public static class OllamaClient
    {
        #region Constants

        private const string BaseUrl = "http://127.0.0.1:11434";
        private static readonly TimeSpan ListTimeout = TimeSpan.FromSeconds(3);
        private static readonly TimeSpan ChatTimeout = TimeSpan.FromSeconds(180);

        #endregion

        #region Fields

        //== 시간 제한은 요청마다 CancellationTokenSource 로 건다
        private static readonly HttpClient Http = new HttpClient { Timeout = System.Threading.Timeout.InfiniteTimeSpan };

        #endregion

        #region Public API

        /// <summary>설치된 모델 이름들. Ollama 가 응답하지 않으면 null.</summary>
        public static async UniTask<List<string>> ListModelsAsync(CancellationToken cancellationToken)
        {
            string body;
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeout.CancelAfter(ListTimeout);
                try
                {
                    using (HttpResponseMessage response = await Http.GetAsync(BaseUrl + "/api/tags", timeout.Token))
                    {
                        if (response.IsSuccessStatusCode == false)
                        {
                            return null;
                        }

                        body = await response.Content.ReadAsStringAsync();
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested == false)
                {
                    //== 시간 초과: 응답 없음
                    return null;
                }
                catch (HttpRequestException)
                {
                    return null;
                }
            }

            List<string> names = new List<string>();
            if (MiniJson.TryParse(body, out object root) && MiniJson.Get(root, "models") is List<object> models)
            {
                for (int i = 0; i < models.Count; i++)
                {
                    if (MiniJson.Get(models[i], "name") is string name && string.IsNullOrWhiteSpace(name) == false)
                    {
                        names.Add(name);
                    }
                }
            }

            return names;
        }

        /// <summary>지시문과 글을 보내 답 글을 받습니다. 실패하면 AiTodoException(이유 글 키).</summary>
        public static async UniTask<string> CompleteAsync(string model, string instruction, string input, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(model))
            {
                throw new AiTodoException("ai.error.ollama_model");
            }

            string json = "{\"model\":" + MiniJson.Quote(model.Trim())
                + ",\"stream\":false,\"format\":\"json\",\"options\":{\"temperature\":0}"
                + ",\"messages\":[{\"role\":\"system\",\"content\":" + MiniJson.Quote(instruction)
                + "},{\"role\":\"user\",\"content\":" + MiniJson.Quote(input) + "}]}";

            string body;
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            using (StringContent content = new StringContent(json, Encoding.UTF8, "application/json"))
            {
                timeout.CancelAfter(ChatTimeout);
                try
                {
                    using (HttpResponseMessage response = await Http.PostAsync(BaseUrl + "/api/chat", content, timeout.Token))
                    {
                        int status = (int)response.StatusCode;
                        if (status == 404)
                        {
                            throw new AiTodoException("ai.error.ollama_model");
                        }

                        if (status < 200 || status >= 300)
                        {
                            throw new AiTodoException("ai.error.server", $"HTTP {status}");
                        }

                        body = await response.Content.ReadAsStringAsync();
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested == false)
                {
                    throw new AiTodoException("ai.error.timeout");
                }
                catch (HttpRequestException)
                {
                    throw new AiTodoException("ai.error.ollama_off");
                }
            }

            string text = MiniJson.TryParse(body, out object root) ? MiniJson.Get(root, "message", "content") as string : null;
            if (string.IsNullOrEmpty(text))
            {
                throw new AiTodoException("ai.error.reply");
            }

            return text;
        }

        #endregion
    }
}
