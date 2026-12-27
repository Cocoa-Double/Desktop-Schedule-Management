using System;
using System.IO;
using Cocoa.Lib.Util;
using UnityEngine;

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 휴대폰에서 일정 .ics 를 공유 시트로 보내고, 다른 앱에서 '열기'·'공유'로 받은 .ics 글을 꺼냅니다. 안드로이드만 합니다(Plugins/Android/IcsShare.java).
    /// </summary>
    /// <remarks>
    /// <para>매니페스트 항목(받기 intent-filter, 파일 제공자)은 빌드 때 AndroidManifestPatcher 가 넣습니다.</para>
    /// <para>아이폰은 하지 않습니다(보내기는 false, 받기는 늘 null). 에디터에서는 보낼 파일을 persistentDataPath/ics_out 에 쓰고 성공으로 봅니다(흐름 확인용).</para>
    /// </remarks>
    public static class MobileIcsShare
    {
        #region Constants

#if UNITY_ANDROID && !UNITY_EDITOR
        private const string JavaClass = "personal.cocoa.nekoschedule.IcsShare";
#endif

        #endregion

        #region Properties

        /// <summary>이 기기에서 보내기를 할 수 있는지(안드로이드·에디터).</summary>
        public static bool IsSupported
        {
#if UNITY_IOS && !UNITY_EDITOR
            get { return false; }
#else
            get { return true; }
#endif
        }

        #endregion

        #region Public API

        /// <summary>파일을 만들고 공유 시트를 엽니다. 실패하면 false.</summary>
        /// <param name="fileName">확장자 없는 파일 이름.</param>
        public static bool Share(string fileName, string icsText, string chooserTitle)
        {
            string file = fileName + ".ics";
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaClass share = new AndroidJavaClass(JavaClass))
                {
                    return share.CallStatic<bool>("share", activity, file, icsText, chooserTitle);
                }
#elif UNITY_EDITOR
                string folder = Path.Combine(Application.persistentDataPath, "ics_out");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, file);
                File.WriteAllText(path, icsText);
                Log.Info($"[Mobile] 에디터라 공유 시트 대신 파일로 썼다: {path}");
                return true;
#else
                return false;
#endif
            }
            catch (Exception e)
            {
                Log.Error($"[Mobile] .ics 를 공유하지 못했다: {e.Message}");
                return false;
            }
        }

        /// <summary>앱을 연 인텐트에 받은 .ics 가 있으면 그 글을 꺼냅니다(한 번만). 없으면 null.</summary>
        public static string TakeIncoming()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaClass share = new AndroidJavaClass(JavaClass))
                {
                    return share.CallStatic<string>("takeIncoming", activity);
                }
            }
            catch (Exception e)
            {
                Log.Error($"[Mobile] 받은 .ics 를 읽지 못했다: {e.Message}");
                return null;
            }
#else
            return null;
#endif
        }

        #endregion
    }
}
