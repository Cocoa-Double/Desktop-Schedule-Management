using System;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Common;
using UnityEngine.Networking;

namespace DesktopSchedule.Data.Ai
{
    /// <summary>
    /// Claude·OpenAI·Gemini 의 글 생성 API 를 한 번 부르고 답 글을 돌려줍니다. 할 일 정리(AiTodoFormat)에 씁니다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Claude: POST https://api.anthropic.com/v1/messages (x-api-key, anthropic-version 2023-06-01). 답은 content[0].text.</item>
    /// <item>OpenAI: POST https://api.openai.com/v1/chat/completions (Authorization: Bearer). 답은 choices[0].message.content.</item>
    /// <item>Gemini: POST https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent (x-goog-api-key). 답은 candidates[0].content.parts[0].text.</item>
    /// </list>
    /// 사용자가 '정리' 를 누를 때만 부르며, 보내는 것은 지시문과 입력 칸의 글뿐입니다. 키는 주소에 넣지 않고 헤더로만 보냅니다.
    /// 실패하면 AiTodoException 에 이유 글 키를 담아 던집니다.
    /// </remarks>
    public static class AiTodoClient
    {
        #region Constants

        private const int TimeoutSeconds = 40;
        private const int MaxOutputTokens = 1500;

        public const string DefaultClaudeModel = "claude-haiku-5-5";
        public const string DefaultOpenAiModel = "chat-latest";
        public const string DefaultGeminiModel = "gemini-3.5-flash-lite";

        #endregion

        #region Public API

        public static string GetDefaultModel(AiProvider provider)
        {
            switch (provider)
            {
                case AiProvider.Claude:
                    return DefaultClaudeModel;
                case AiProvider.OpenAI:
                    return DefaultOpenAiModel;
                case AiProvider.Gemini:
                    return DefaultGeminiModel;
                default:
                    return string.Empty;
            }
        }

        /// <summary>지시문과 사용자 글을 보내 답 글을 받습니다.</summary>
        public static async UniTask<string> CompleteAsync(AiProvider provider, string apiKey, string model, string instruction, string input, CancellationToken cancellationToken)
        {
            if (provider == AiProvider.None || string.IsNullOrWhiteSpace(apiKey))
            {
                throw new AiTodoException("ai.error.no_key");
            }

            if (string.IsNullOrWhiteSpace(model))
            {
                model = GetDefaultModel(provider);
            }

            model = model.Trim();
            using (UnityWebRequest request = BuildRequest(provider, apiKey.Trim(), model, instruction, input))
            {
                request.timeout = TimeoutSeconds;
                UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                while (operation.isDone == false)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        request.Abort();
                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update);
                }

                long status = request.responseCode;
                string body = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
                if (request.result == UnityWebRequest.Result.ConnectionError)
                {
                    throw new AiTodoException("ai.error.network");
                }

                if (status == 401 || status == 403)
                {
                    throw new AiTodoException("ai.error.key");
                }

                if (status == 404 || (status == 400 && body.IndexOf("model", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    throw new AiTodoException("ai.error.model");
                }

                if (status == 429)
                {
                    throw new AiTodoException("ai.error.limit");
                }

                if (status < 200 || status >= 300)
                {
                    throw new AiTodoException("ai.error.server", $"HTTP {status}");
                }

                string text = ReadText(provider, body);
                if (string.IsNullOrEmpty(text))
                {
                    throw new AiTodoException("ai.error.reply");
                }

                return text;
            }
        }

        #endregion

        #region Private Helpers

        private static UnityWebRequest BuildRequest(AiProvider provider, string apiKey, string model, string instruction, string input)
        {
            string url;
            string json;
            switch (provider)
            {
                case AiProvider.Claude:
                    url = "https://api.anthropic.com/v1/messages";
                    json = "{\"model\":" + MiniJson.Quote(model)
                        + ",\"max_tokens\":" + MaxOutputTokens
                        + ",\"system\":" + MiniJson.Quote(instruction)
                        + ",\"messages\":[{\"role\":\"user\",\"content\":" + MiniJson.Quote(input) + "}]}";
                    break;
                case AiProvider.OpenAI:
                    url = "https://api.openai.com/v1/chat/completions";
                    json = "{\"model\":" + MiniJson.Quote(model)
                        + ",\"messages\":[{\"role\":\"system\",\"content\":" + MiniJson.Quote(instruction)
                        + "},{\"role\":\"user\",\"content\":" + MiniJson.Quote(input) + "}]}";
                    break;
                case AiProvider.Gemini:
                    url = "https://generativelanguage.googleapis.com/v1beta/models/" + UnityWebRequest.EscapeURL(model) + ":generateContent";
                    json = "{\"systemInstruction\":{\"parts\":[{\"text\":" + MiniJson.Quote(instruction) + "}]}"
                        + ",\"contents\":[{\"role\":\"user\",\"parts\":[{\"text\":" + MiniJson.Quote(input) + "}]}]}";
                    break;
                default:
                    throw new AiTodoException("ai.error.no_key");
            }

            UnityWebRequest request = new UnityWebRequest(url, "POST");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            switch (provider)
            {
                case AiProvider.Claude:
                    request.SetRequestHeader("x-api-key", apiKey);
                    request.SetRequestHeader("anthropic-version", "2023-06-01");
                    break;
                case AiProvider.OpenAI:
                    request.SetRequestHeader("Authorization", "Bearer " + apiKey);
                    break;
                case AiProvider.Gemini:
                    request.SetRequestHeader("x-goog-api-key", apiKey);
                    break;
            }

            return request;
        }

        private static string ReadText(AiProvider provider, string body)
        {
            if (MiniJson.TryParse(body, out object root) == false)
            {
                return null;
            }

            switch (provider)
            {
                case AiProvider.Claude:
                    return MiniJson.Get(root, "content", 0, "text") as string;
                case AiProvider.OpenAI:
                    return MiniJson.Get(root, "choices", 0, "message", "content") as string;
                case AiProvider.Gemini:
                    return MiniJson.Get(root, "candidates", 0, "content", "parts", 0, "text") as string;
                default:
                    return null;
            }
        }

        #endregion
    }

    /// <summary>AI 정리 실패. ReasonKey 는 사용자에게 보일 글 키입니다.</summary>
    public sealed class AiTodoException : Exception
    {
        public AiTodoException(string reasonKey, string detail = null) : base(detail ?? reasonKey)
        {
            ReasonKey = reasonKey;
        }

        public string ReasonKey { get; }
    }
}
