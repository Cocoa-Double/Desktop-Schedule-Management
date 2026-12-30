using System;
using System.IO;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Google;
using DesktopSchedule.Data.Google;
using UnityEngine;

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 모바일 구글 로그인에 쓸 OAuth 클라이언트 정보와 응답 수신기를 고릅니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 기기에서는 두 곳을 이 순서로 봅니다.
    /// 1) 사용자가 넣은 클라이언트 ID(persistentDataPath/google_mobile.json): PC 설정의 QR(설정 링크)이나 휴대폰 설정에 붙여 넣은 값.
    ///    로그인 응답은 늘 등록돼 있는 번들 ID 스킴(GoogleClientSetup.AppScheme)으로 받으므로, iOS 유형 클라이언트를 번들 ID 로 만들어야 합니다.
    /// 2) 빌드에 넣은 Resources/google_mobile.json(개인·지인용 빌드): 그 ID 를 뒤집은 스킴(빌드 때 매니페스트에 들어감).
    /// 공개 릴리즈는 2) 없이 빌드합니다(docs/RELEASE.md). 클라이언트 ID 는 비밀이 아니고, 비밀 키는 쓰지 않습니다(PKCE).
    /// </para>
    /// <para>
    /// 에디터: 딥링크를 받을 수 없으므로 데스크톱과 같은 google_client.json 과 127.0.0.1 루프백으로 로그인합니다(동기화 확인용).
    /// </para>
    /// </remarks>
    public static class MobileGoogleClient
    {
        #region Nested Types

        [Serializable]
        private sealed class FileRoot
        {
            public string client_id;
        }

        #endregion

        #region Constants

        public const string ResourceName = "google_mobile";
        public const string UserFileName = "google_mobile.json";

        #endregion

        #region Properties

        /// <summary>사용자가 넣은 클라이언트 ID(없으면 null).</summary>
        public static string UserClientId
        {
            get
            {
                try
                {
                    string path = UserFilePath;
                    return File.Exists(path) ? Parse(File.ReadAllText(path)) : null;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        /// <summary>빌드에 넣은 클라이언트가 있는지(개인·지인용 빌드).</summary>
        public static bool HasBuiltInClient
        {
            get { return BuiltInClientId != null; }
        }

        private static string UserFilePath
        {
            get { return Path.Combine(Application.persistentDataPath, UserFileName); }
        }

        private static string BuiltInClientId
        {
            get
            {
                TextAsset asset = Resources.Load<TextAsset>(ResourceName);
                return asset != null ? Parse(asset.text) : null;
            }
        }

        #endregion

        #region Public API

        /// <summary>클라이언트 정보와 수신기 만들기를 돌려줍니다. 준비되지 않았으면 false.</summary>
        public static bool TryCreate(out GoogleClientSecrets secrets, out Func<IAuthRedirectReceiver> receiverFactory)
        {
#if UNITY_EDITOR
            receiverFactory = null;
            return GoogleClientSecrets.TryLoad(out secrets);
#else
            secrets = null;
            receiverFactory = null;
            string userId = UserClientId;
            if (userId != null)
            {
                secrets = new GoogleClientSecrets(userId, string.Empty);
                receiverFactory = () => new DeepLinkAuthReceiver(GoogleClientSetup.AppScheme);
                return true;
            }

            string builtIn = BuiltInClientId;
            string scheme = GoogleClientSetup.ReversedClientScheme(builtIn);
            if (scheme == null)
            {
                Log.Warning("[Google] 구글 클라이언트 ID 가 없다. PC 설정의 QR 을 찍거나 설정 › 데이터·보안에 클라이언트 ID 를 넣어야 동기화할 수 있다.");
                return false;
            }

            secrets = new GoogleClientSecrets(builtIn, string.Empty);
            receiverFactory = () => new DeepLinkAuthReceiver(scheme);
            return true;
#endif
        }

        /// <summary>
        /// 글(클라이언트 ID, 설정 링크, 내려받은 JSON 등)에서 클라이언트 ID 를 찾아 저장합니다. 찾지 못하면 false.
        /// 빈 글이면 저장한 ID 를 지우고 true(빌드에 넣은 클라이언트가 있으면 그것으로 돌아감).
        /// </summary>
        public static bool TrySaveUserClientId(string text, out string clientId)
        {
            clientId = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                ClearUserClientId();
                return true;
            }

            if (GoogleClientSetup.TryParseSetupLink(text.Trim(), out string linked) == false)
            {
                linked = GoogleClientSetup.ExtractClientId(text);
            }

            if (linked == null)
            {
                return false;
            }

            try
            {
                File.WriteAllText(UserFilePath, JsonUtility.ToJson(new FileRoot { client_id = linked }));
            }
            catch (Exception e)
            {
                Log.Error($"[Google] {UserFileName} 을 쓰지 못했다: {e.Message}");
                return false;
            }

            clientId = linked;
            return true;
        }

        public static void ClearUserClientId()
        {
            try
            {
                if (File.Exists(UserFilePath))
                {
                    File.Delete(UserFilePath);
                }
            }
            catch (Exception e)
            {
                Log.Warning($"[Google] {UserFileName} 을 지우지 못했다: {e.Message}");
            }
        }

        #endregion

        #region Private Helpers

        private static string Parse(string json)
        {
            try
            {
                FileRoot root = JsonUtility.FromJson<FileRoot>(json);
                string clientId = root != null && root.client_id != null ? root.client_id.Trim() : null;
                return GoogleClientSetup.IsValidClientId(clientId) ? clientId : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        #endregion
    }
}
