using System;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;
#endif

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 앱 아이콘을 길게 누르면 나오는 바로가기(새 일정·새 할 일·새 메모)를 놓고, 그 바로가기로 앱이 열렸는지 꺼냅니다. 안드로이드만 합니다(Plugins/Android/NekoShortcuts.java).
    /// </summary>
    /// <remarks>
    /// 이름은 앱 언어로 넘기므로 언어가 바뀌면 다시 놓습니다(Apply). 바로가기로 연 동작은 한 번만 꺼내집니다(TakeAction). 에디터·아이폰에서는 아무것도 하지 않습니다.
    /// </remarks>
    public static class MobileShortcuts
    {
        #region Constants

        public const string NewSchedule = "NEW_SCHEDULE";
        public const string NewTodo = "NEW_TODO";
        public const string NewMemo = "NEW_MEMO";

#if UNITY_ANDROID && !UNITY_EDITOR
        private const string JavaClass = "personal.cocoa.nekoschedule.NekoShortcuts";
#endif

        #endregion

        #region Public API

        /// <summary>바로가기를 지금 언어 이름으로 놓습니다.</summary>
        public static void Apply()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                string[] ids = { NewSchedule, NewTodo, NewMemo };
                string[] labels = { Texts.Get("schedule.edit.new"), Texts.Get("mobile.shortcut.todo"), Texts.Get("memo.edit.new") };
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaClass shortcuts = new AndroidJavaClass(JavaClass))
                {
                    shortcuts.CallStatic("set", activity, ids, labels);
                }
            }
            catch (Exception e)
            {
                Log.Warning($"[Mobile] 바로가기를 놓지 못했다: {e.Message}");
            }
#endif
        }

        /// <summary>바로가기로 앱이 열렸으면 그 동작(NewSchedule 등)을 한 번 꺼냅니다. 아니면 null.</summary>
        public static string TakeAction()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaClass shortcuts = new AndroidJavaClass(JavaClass))
                {
                    return shortcuts.CallStatic<string>("takeAction", activity);
                }
            }
            catch (Exception e)
            {
                Log.Warning($"[Mobile] 바로가기 동작을 읽지 못했다: {e.Message}");
                return null;
            }
#else
            return null;
#endif
        }

        #endregion
    }
}
