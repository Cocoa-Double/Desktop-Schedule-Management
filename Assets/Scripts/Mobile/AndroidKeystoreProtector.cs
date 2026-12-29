using System;
using DesktopSchedule.Core.Common;
using UnityEngine;

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 안드로이드 Keystore(기기 밖으로 꺼낼 수 없는 AES-GCM 키)로 작은 비밀 글(구글 토큰·동기화 비밀번호)을 지킵니다.
    /// </summary>
    /// <remarks>
    /// 자바 쪽은 Plugins/Android/NekoSecureStore.java 입니다. 앱 데이터를 백업이나 루팅으로 꺼내도 이 기기의 키 없이는 열리지 않습니다.
    /// 휴대폰에서만 켜지고(앱 시작 때 SecretProtection.Current 에 넣음), 에디터에서는 데스크톱 보호기(DPAPI)를 씁니다. Scheme 을 바꾸면 저장된 값을 못 엽니다.
    /// </remarks>
    public sealed class AndroidKeystoreProtector : ISecretProtector
    {
        #region Constants

        private const string JavaClass = "personal.cocoa.nekoschedule.NekoSecureStore";

        #endregion

        #region Properties

        public string Scheme
        {
            get { return "aks1"; }
        }

        #endregion

        #region Initialization

#if UNITY_ANDROID && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install()
        {
            SecretProtection.Current = new AndroidKeystoreProtector();
        }
#endif

        #endregion

        #region Public API

        public string Protect(string plain)
        {
            return Call("encrypt", plain ?? string.Empty);
        }

        public string Unprotect(string payload)
        {
            return Call("decrypt", payload);
        }

        #endregion

        #region Private Helpers

        //== 자바 쪽은 글(UTF-8 원문 ↔ base64)을 주고받는다. 실패하면 null
        private static string Call(string method, string text)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass store = new AndroidJavaClass(JavaClass))
                {
                    return store.CallStatic<string>(method, text);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Mobile] 안드로이드 Keystore " + method + " 실패: " + exception.GetType().Name);
                return null;
            }
#else
            return null;
#endif
        }

        #endregion
    }
}
