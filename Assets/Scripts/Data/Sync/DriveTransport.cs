using System;
using System.Collections.Generic;
using System.Threading;
using Cocoa.Lib.Network;
using Cysharp.Threading.Tasks;
using UnityEngine.Networking;

namespace DesktopSchedule.Data.Sync
{
    /// <summary>
    /// 드라이브 요청용 전송. CocoaLib UnityWebRequestTransport 와 같지만, X-HTTP-Method-Override 머리글이 있으면 그 메서드(PATCH)로 보냅니다.
    /// </summary>
    /// <remarks>
    /// CocoaLib HttpVerb 에는 PATCH 가 없는데 드라이브 파일 내용 고치기는 PATCH 입니다. 그래서 POST 에 이 머리글을 달아 넘기고, 여기서 실제 메서드로 바꿉니다.
    /// 머리글 자체는 보내지 않습니다.
    /// </remarks>
    public sealed class DriveTransport : ITransport
    {
        #region Constants

        public const string MethodOverrideHeader = "X-HTTP-Method-Override";

        private const int DefaultTimeoutSeconds = 30;

        #endregion

        #region Public API

        public async UniTask<TransportResponse> SendAsync(TransportRequest request, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            using (UnityWebRequest unityRequest = Build(request))
            {
                try
                {
                    await unityRequest.SendWebRequest().WithCancellation(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception)
                {
                    //== 실패 종류는 아래에서 요청 상태로 판정한다
                }

                return Classify(unityRequest);
            }
        }

        #endregion

        #region Private Helpers

        private static UnityWebRequest Build(TransportRequest request)
        {
            string method = ToMethod(request.Verb);
            IReadOnlyList<KeyValuePair<string, string>> headers = request.Headers;
            if (headers != null)
            {
                for (int i = 0; i < headers.Count; i++)
                {
                    if (string.Equals(headers[i].Key, MethodOverrideHeader, StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(headers[i].Value) == false)
                    {
                        method = headers[i].Value;
                    }
                }
            }

            UnityWebRequest unityRequest = new UnityWebRequest(request.Url, method)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = request.TimeoutSeconds > 0 ? request.TimeoutSeconds : DefaultTimeoutSeconds
            };

            if (request.Body != null && request.Body.Length > 0)
            {
                unityRequest.uploadHandler = new UploadHandlerRaw(request.Body);
            }

            if (headers != null)
            {
                for (int i = 0; i < headers.Count; i++)
                {
                    if (string.Equals(headers[i].Key, MethodOverrideHeader, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    unityRequest.SetRequestHeader(headers[i].Key, headers[i].Value);
                }
            }

            return unityRequest;
        }

        private static TransportResponse Classify(UnityWebRequest unityRequest)
        {
            long code = unityRequest.responseCode;
            string body = unityRequest.downloadHandler != null ? unityRequest.downloadHandler.text : null;
            string error = unityRequest.error;
            switch (unityRequest.result)
            {
                case UnityWebRequest.Result.Success:
                    return new TransportResponse(TransportResult.Success, code, body, null);
                case UnityWebRequest.Result.ProtocolError:
                    return new TransportResponse(TransportResult.HttpError, code, body, error);
                case UnityWebRequest.Result.DataProcessingError:
                    return new TransportResponse(TransportResult.DataError, code, body, error);
                case UnityWebRequest.Result.ConnectionError:
                    bool isTimeout = string.IsNullOrEmpty(error) == false && error.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0;
                    return new TransportResponse(isTimeout ? TransportResult.Timeout : TransportResult.ConnectionError, code, body, error);
                default:
                    return new TransportResponse(TransportResult.ConnectionError, code, body, error);
            }
        }

        private static string ToMethod(HttpVerb verb)
        {
            switch (verb)
            {
                case HttpVerb.Post:
                    return UnityWebRequest.kHttpVerbPOST;
                case HttpVerb.Put:
                    return UnityWebRequest.kHttpVerbPUT;
                case HttpVerb.Delete:
                    return UnityWebRequest.kHttpVerbDELETE;
                default:
                    return UnityWebRequest.kHttpVerbGET;
            }
        }

        #endregion
    }
}
