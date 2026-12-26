using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Cocoa.Lib.Network;
using Cocoa.Lib.Save;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace DesktopSchedule.Data.Sync
{
    /// <summary>
    /// 사용자 구글 드라이브의 앱 전용 숨김 폴더(appDataFolder)에서 파일 목록 보기·받기·만들기·고치기를 합니다. Drive API v3.
    /// </summary>
    /// <remarks>
    /// <para>
    /// appDataFolder 는 이 OAuth 클라이언트만 보고 쓸 수 있는 곳이라 사용자의 다른 드라이브 파일과 섞이지 않고, 드라이브 화면에도 보이지 않습니다(용량만 차지).
    /// 범위는 drive.appdata 하나만 씁니다. 개발자 서버를 거치지 않고 이 PC 가 구글과 직접 주고받습니다.
    /// </para>
    /// <para>
    /// 파일 내용은 글 그대로 주고받습니다(비밀 모드면 이미 암호화된 글). 만들기는 시간 초과 뒤 다시 보내면 같은 파일이 둘 생길 수 있어 재시도하지 않습니다.
    /// </para>
    /// </remarks>
    public sealed class DriveAppDataClient : IDisposable
    {
        #region Nested Types

        /// <summary>목록의 파일 하나. modifiedTime 은 RFC 3339 글 그대로입니다(바뀌었는지 비교만 함).</summary>
        [Serializable]
        public sealed class DriveFile
        {
            public string id;
            public string name;
            public string modifiedTime;
        }

        [Serializable]
        private sealed class FileList
        {
            public DriveFile[] files;
            public string nextPageToken;
        }

        //== string 응답은 본문 그대로, 그 밖은 JsonUtility 로 읽는다
        private sealed class RawTextSerializer : ISaveSerializer
        {
            public string Serialize<T>(T value)
            {
                if (value is string text)
                {
                    return text;
                }

                return JsonUtility.ToJson(value);
            }

            public T Deserialize<T>(string raw)
            {
                if (string.IsNullOrEmpty(raw))
                {
                    return default;
                }

                if (typeof(T) == typeof(string))
                {
                    return (T)(object)raw;
                }

                return JsonUtility.FromJson<T>(raw);
            }
        }

        #endregion

        #region Constants

        private const string FilesUrl = "https://www.googleapis.com/drive/v3/files";
        private const string UploadUrl = "https://www.googleapis.com/upload/drive/v3/files";
        private const string ContentType = "text/plain; charset=UTF-8";
        private const int PageSize = 100;

        //== 목록을 끝없이 넘기지 않게 막는 한도(100 × 20 = 2000 파일)
        private const int MaxPages = 20;

        #endregion

        #region Fields

        private readonly NetworkClient _client;

        #endregion

        #region Initialization

        /// <param name="auth">drive.appdata 범위로 로그인한 토큰 공급자.</param>
        public DriveAppDataClient(IAuthProvider auth)
        {
            if (auth == null)
            {
                throw new ArgumentNullException(nameof(auth));
            }

            NetworkClientConfig config = new NetworkClientConfig();
            config.DefaultTimeoutSeconds = 30;
            _client = new NetworkClient(config, new DriveTransport(), new RawTextSerializer(), auth);
        }

        #endregion

        #region Public API

        /// <summary>이름이 namePrefix 로 시작하는 파일 목록. 실패하면 첫 실패 결과를 그대로 돌려줍니다.</summary>
        public async UniTask<NetworkResult<List<DriveFile>>> ListAsync(string namePrefix, CancellationToken cancellationToken)
        {
            List<DriveFile> files = new List<DriveFile>();
            string pageToken = null;
            for (int page = 0; page < MaxPages; page++)
            {
                string url = FilesUrl
                    + "?spaces=appDataFolder"
                    + "&pageSize=" + PageSize
                    + "&fields=" + Uri.EscapeDataString("nextPageToken,files(id,name,modifiedTime)")
                    + "&q=" + Uri.EscapeDataString("trashed = false");
                if (string.IsNullOrEmpty(pageToken) == false)
                {
                    url += "&pageToken=" + Uri.EscapeDataString(pageToken);
                }

                NetworkResult<FileList> result = await _client.SendAsync<FileList>(NetworkRequest.Get(url), cancellationToken);
                if (result.IsSuccess == false)
                {
                    return NetworkResult<List<DriveFile>>.Fail(result.Error);
                }

                if (result.Value != null && result.Value.files != null)
                {
                    for (int i = 0; i < result.Value.files.Length; i++)
                    {
                        DriveFile file = result.Value.files[i];
                        //== appDataFolder 에는 이 앱 파일만 있다. 이름 검색(contains)은 낱말 단위라 믿기 어려워 여기서 거른다
                        if (file != null && string.IsNullOrEmpty(file.id) == false && file.name != null && file.name.StartsWith(namePrefix, StringComparison.Ordinal))
                        {
                            files.Add(file);
                        }
                    }
                }

                pageToken = result.Value != null ? result.Value.nextPageToken : null;
                if (string.IsNullOrEmpty(pageToken))
                {
                    break;
                }
            }

            return NetworkResult<List<DriveFile>>.Success(files);
        }

        /// <summary>파일 내용을 글로 받습니다.</summary>
        public UniTask<NetworkResult<string>> DownloadAsync(string fileId, CancellationToken cancellationToken)
        {
            string url = FilesUrl + "/" + Uri.EscapeDataString(fileId) + "?alt=media";
            return _client.SendAsync<string>(NetworkRequest.Get(url), cancellationToken);
        }

        /// <summary>appDataFolder 에 새 파일을 만듭니다. 재시도하지 않습니다.</summary>
        public UniTask<NetworkResult<DriveFile>> CreateAsync(string name, string content, CancellationToken cancellationToken)
        {
            string boundary = "ds" + Guid.NewGuid().ToString("N");
            StringBuilder body = new StringBuilder(content.Length + 512);
            body.Append("--").Append(boundary).Append("\r\n");
            body.Append("Content-Type: application/json; charset=UTF-8\r\n\r\n");
            body.Append("{\"name\":\"").Append(EscapeJson(name)).Append("\",\"parents\":[\"appDataFolder\"],\"mimeType\":\"text/plain\"}\r\n");
            body.Append("--").Append(boundary).Append("\r\n");
            body.Append("Content-Type: ").Append(ContentType).Append("\r\n\r\n");
            body.Append(content).Append("\r\n");
            body.Append("--").Append(boundary).Append("--");

            string url = UploadUrl + "?uploadType=multipart&fields=" + Uri.EscapeDataString("id,name,modifiedTime");
            NetworkRequest request = NetworkRequest.Post(url, Encoding.UTF8.GetBytes(body.ToString()))
                .WithHeader("Content-Type", "multipart/related; boundary=" + boundary)
                .WithRetry(RetryPolicy.None);
            return _client.SendAsync<DriveFile>(request, cancellationToken);
        }

        /// <summary>파일 내용을 바꿉니다(PATCH). 없어진 파일이면 HTTP 404 입니다.</summary>
        public UniTask<NetworkResult<DriveFile>> UpdateAsync(string fileId, string content, CancellationToken cancellationToken)
        {
            string url = UploadUrl + "/" + Uri.EscapeDataString(fileId) + "?uploadType=media&fields=" + Uri.EscapeDataString("id,name,modifiedTime");
            NetworkRequest request = NetworkRequest.Post(url, Encoding.UTF8.GetBytes(content))
                .WithHeader("Content-Type", ContentType)
                .WithHeader(DriveTransport.MethodOverrideHeader, "PATCH");
            return _client.SendAsync<DriveFile>(request, cancellationToken);
        }

        public void Dispose()
        {
            _client.Dispose();
        }

        #endregion

        #region Private Helpers

        private static string EscapeJson(string text)
        {
            return text.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        #endregion
    }
}
