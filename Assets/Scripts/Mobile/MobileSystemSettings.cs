using System;
using Cocoa.Lib.Util;
using UnityEngine;

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 휴대폰 설정 앱의 이 앱 알림 화면을 열고, 뒤로 가기로 앱을 뒤로 보냅니다. 소리·진동·잠금 화면 표시·방해 금지 예외는 앱이 아니라 휴대폰이 정하므로 그 화면으로 보냅니다.
    /// </summary>
    /// <remarks>
    /// 안드로이드 8 이상은 앱 알림 설정(ACTION_APP_NOTIFICATION_SETTINGS), 그 아래는 앱 정보 화면을 엽니다. 아이폰은 이 앱 설정(UIApplicationOpenSettingsURLString)을 엽니다.
    /// 에디터에서는 아무것도 하지 않고 false 입니다.
    /// </remarks>
    public static class MobileSystemSettings
    {
        #region Public API

        /// <summary>알림 설정 화면을 열었으면 true.</summary>
        public static bool OpenNotificationSettings()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaClass version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    string package = activity.Call<string>("getPackageName");
                    AndroidJavaObject intent;
                    if (version.GetStatic<int>("SDK_INT") >= 26)
                    {
                        intent = new AndroidJavaObject("android.content.Intent", "android.settings.APP_NOTIFICATION_SETTINGS");
                        intent.Call<AndroidJavaObject>("putExtra", "android.provider.extra.APP_PACKAGE", package);
                    }
                    else
                    {
                        using (AndroidJavaClass uri = new AndroidJavaClass("android.net.Uri"))
                        using (AndroidJavaObject data = uri.CallStatic<AndroidJavaObject>("parse", "package:" + package))
                        {
                            intent = new AndroidJavaObject("android.content.Intent", "android.settings.APPLICATION_DETAILS_SETTINGS", data);
                        }
                    }

                    using (intent)
                    {
                        intent.Call<AndroidJavaObject>("addFlags", 0x10000000);
                        activity.Call("startActivity", intent);
                    }
                }

                return true;
            }
            catch (Exception e)
            {
                Log.Error($"[Mobile] 알림 설정 화면을 열지 못했다: {e.Message}");
                return false;
            }
#elif UNITY_IOS && !UNITY_EDITOR
            Application.OpenURL("app-settings:");
            return true;
#else
            return false;
#endif
        }

        /// <summary>휴대폰이 다크 모드인지(안드로이드 Configuration.uiMode 의 야간 모드). 다른 곳에서는 false.</summary>
        public static bool IsSystemDark()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaObject resources = activity.Call<AndroidJavaObject>("getResources"))
                using (AndroidJavaObject configuration = resources.Call<AndroidJavaObject>("getConfiguration"))
                {
                    const int UiModeNightMask = 0x30;
                    const int UiModeNightYes = 0x20;
                    int uiMode = configuration.Get<int>("uiMode");
                    return (uiMode & UiModeNightMask) == UiModeNightYes;
                }
            }
            catch (Exception e)
            {
                Log.Error($"[Mobile] 다크 모드를 읽지 못했다: {e.Message}");
                return false;
            }
#else
            return false;
#endif
        }

        /// <summary>앱을 끄지 않고 뒤로 보냅니다(첫 화면에서 뒤로 가기). 안드로이드만, 다른 곳에서는 아무것도 하지 않습니다.</summary>
        public static void MoveToBack()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    activity.Call<bool>("moveTaskToBack", true);
                }
            }
            catch (Exception e)
            {
                Log.Error($"[Mobile] 앱을 뒤로 보내지 못했다: {e.Message}");
            }
#endif
        }

        #endregion
    }
}
