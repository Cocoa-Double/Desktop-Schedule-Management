#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;
#endif

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 안드로이드 자바 호출 도우미: 지금 액티비티(UnityPlayer.currentActivity)와, 앱의 자바 도우미 클래스(personal.cocoa.nekoschedule.*) 정적 메서드를 액티비티를 첫 인자로 부르기.
    /// </summary>
    /// <remarks>
    /// 안드로이드 빌드(UNITY_ANDROID && !UNITY_EDITOR)에서만 내용이 있습니다. 부르는 쪽도 같은 #if 안에서 부르고, 자바 예외는 부르는 쪽이 잡습니다.
    /// args 에 배열 하나만 넘기면 params 배열 자체로 읽히므로(string[] 등), 배열 인자 하나를 넘길 때는 new object[] { array } 로 감쌉니다.
    /// </remarks>
    public static class MobileAndroid
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        #region Public API

        /// <summary>지금 액티비티. 다 쓰면 Dispose 합니다(using).</summary>
        public static AndroidJavaObject GetActivity()
        {
            using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                return player.GetStatic<AndroidJavaObject>("currentActivity");
            }
        }

        /// <summary>javaClass.method(activity, args...) 를 부릅니다.</summary>
        public static void CallStatic(string javaClass, string method, params object[] args)
        {
            using (AndroidJavaObject activity = GetActivity())
            using (AndroidJavaClass target = new AndroidJavaClass(javaClass))
            {
                target.CallStatic(method, WithActivity(activity, args));
            }
        }

        /// <summary>javaClass.method(activity, args...) 를 부르고 돌려준 값을 받습니다.</summary>
        public static T CallStatic<T>(string javaClass, string method, params object[] args)
        {
            using (AndroidJavaObject activity = GetActivity())
            using (AndroidJavaClass target = new AndroidJavaClass(javaClass))
            {
                return target.CallStatic<T>(method, WithActivity(activity, args));
            }
        }

        #endregion

        #region Private Helpers

        private static object[] WithActivity(AndroidJavaObject activity, object[] args)
        {
            object[] all = new object[args.Length + 1];
            all[0] = activity;
            Array.Copy(args, 0, all, 1, args.Length);
            return all;
        }

        #endregion
#endif
    }
}
