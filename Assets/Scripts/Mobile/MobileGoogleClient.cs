using System;
using Cocoa.Lib.Util;
using DesktopSchedule.Data.Google;
using UnityEngine;

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 모바일 구글 로그인에 쓸 OAuth 클라이언트 정보와 응답 수신기를 고릅니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 기기: Resources/google_mobile.json 의 client_id(구글 클라우드의 iOS 유형 클라이언트, 비밀 키 없음)와 그 ID 로 만든 딥링크 스킴.
    /// 클라이언트 ID 는 비밀이 아니지만 개인 프로젝트 값이라 저장소에는 올리지 않습니다(.gitignore). 비밀 키는 빌드에 넣지 않습니다.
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
            TextAsset asset = Resources.Load<TextAsset>(ResourceName);
            if (asset == null)
            {
                Log.Error($"[Google] Resources/{ResourceName}.json 이 없어 모바일 구글 로그인을 할 수 없다. {{\"client_id\": \"…apps.googleusercontent.com\"}} 형식으로 넣을 것.");
                return false;
            }

            FileRoot root;
            try
            {
                root = JsonUtility.FromJson<FileRoot>(asset.text);
            }
            catch (Exception e)
            {
                Log.Error($"[Google] {ResourceName}.json 을 읽지 못했다: {e.Message}");
                return false;
            }

            string scheme = root != null ? DeepLinkAuthReceiver.SchemeFor(root.client_id) : null;
            if (scheme == null)
            {
                Log.Error($"[Google] {ResourceName}.json 의 client_id 가 '…apps.googleusercontent.com' 형식이 아니다.");
                return false;
            }

            secrets = new GoogleClientSecrets(root.client_id, string.Empty);
            receiverFactory = () => new DeepLinkAuthReceiver(scheme);
            return true;
#endif
        }

        #endregion
    }
}
