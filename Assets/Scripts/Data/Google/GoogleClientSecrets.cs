using System;
using System.IO;
using Cocoa.Lib.Util;
using UnityEngine;

namespace DesktopSchedule.Data.Google
{
    /// <summary>
    /// Google Cloud 에서 받은 데스크톱 OAuth 클라이언트 정보(client_id, client_secret).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 저장소에 올리지 않도록 빌드에 넣지 않고, Google Cloud 콘솔에서 내려받은 JSON 파일을 그대로 persistentDataPath 에 둡니다.
    /// 파일 이름은 FileName(google_client.json) 입니다. 내용은 {"installed":{"client_id":..., "client_secret":...}} 형식입니다.
    /// </para>
    /// <para>
    /// 데스크톱 앱의 client_secret 은 구글도 비밀로 보지 않지만(앱에 들어가는 값), 저장소에 공개할 이유는 없으므로 파일로 뺍니다.
    /// </para>
    /// </remarks>
    public sealed class GoogleClientSecrets
    {
        #region Nested Types

        [Serializable]
        private sealed class FileRoot
        {
            public Installed installed;
        }

        [Serializable]
        private sealed class Installed
        {
            public string client_id;
            public string client_secret;
        }

        #endregion

        #region Constants

        public const string FileName = "google_client.json";

        #endregion

        #region Properties

        public string ClientId { get; }

        public string ClientSecret { get; }

        /// <summary>파일을 둘 경로. 없을 때 안내 메시지에 씁니다.</summary>
        public static string FilePath
        {
            get { return Path.Combine(Application.persistentDataPath, FileName); }
        }

        #endregion

        #region Initialization

        public GoogleClientSecrets(string clientId, string clientSecret)
        {
            ClientId = clientId;
            ClientSecret = clientSecret;
        }

        #endregion

        #region Public API

        /// <summary>persistentDataPath 의 google_client.json 을 읽습니다. 없거나 형식이 맞지 않으면 false.</summary>
        public static bool TryLoad(out GoogleClientSecrets secrets)
        {
            secrets = null;
            string path = FilePath;
            if (File.Exists(path) == false)
            {
                Log.Error($"[Google] OAuth 클라이언트 파일이 없다. Google Cloud 에서 받은 JSON 을 여기에 두세요: {path}");
                return false;
            }

            try
            {
                if (TryParse(File.ReadAllText(path), out secrets, out string problem) == false)
                {
                    Log.Error($"[Google] {FileName} 을 쓸 수 없다({problem}). 클라이언트 유형이 '데스크톱 앱'인지 확인하세요.");
                    return false;
                }

                return true;
            }
            catch (Exception e)
            {
                Log.Error($"[Google] {FileName} 을 읽지 못했다: {e.Message}");
                return false;
            }
        }

        /// <summary>파일이 있으면 로그 없이 읽어 봅니다(설정 화면 상태 글용).</summary>
        public static bool TryPeek(out GoogleClientSecrets secrets)
        {
            secrets = null;
            try
            {
                return File.Exists(FilePath) && TryParse(File.ReadAllText(FilePath), out secrets, out _);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Google Cloud 에서 내려받은 JSON 글을 읽습니다. 데스크톱 앱 유형({"installed":{client_id, client_secret}})만 받습니다.
        /// problem 은 안 될 때의 이유: "not_json"(JSON 이 아님), "not_desktop"(웹·iOS 등 다른 유형이거나 값이 빔).
        /// </summary>
        public static bool TryParse(string json, out GoogleClientSecrets secrets, out string problem)
        {
            secrets = null;
            FileRoot root;
            try
            {
                root = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<FileRoot>(json);
            }
            catch (Exception)
            {
                problem = "not_json";
                return false;
            }

            if (root == null)
            {
                problem = "not_json";
                return false;
            }

            if (root.installed == null || string.IsNullOrEmpty(root.installed.client_id) || string.IsNullOrEmpty(root.installed.client_secret))
            {
                problem = "not_desktop";
                return false;
            }

            problem = null;
            secrets = new GoogleClientSecrets(root.installed.client_id.Trim(), root.installed.client_secret.Trim());
            return true;
        }

        #endregion
    }
}
