using System;
using DesktopSchedule.Core.Notification;
using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 메신저 앱 아이콘을 그립니다. 앱이 넣어 준 아이콘(이 PC 에 설치된 앱에서 받은 것)이 있으면 그것을, 없으면 첫 글자 + 색 배지(UiBadge)를 그립니다.
    /// </summary>
    /// <remarks>
    /// UI 는 아이콘을 어디서 받는지 모릅니다. 앱이 Provider 를 넣어 줍니다(App 의 AppIconCache).
    /// 아이콘은 자르거나 테두리를 두르지 않고 원래 모양 그대로 칸 안에 맞춰 그립니다.
    /// </remarks>
    public static class UiAppIcons
    {
        #region Properties

        /// <summary>앱 아이콘을 돌려주는 함수. 없으면(null 반환) 글자 배지.</summary>
        public static Func<NotificationApp, Texture> Provider { get; set; }

        #endregion

        #region Public API

        public static Texture Get(NotificationApp app)
        {
            return Provider != null ? Provider(app) : null;
        }

        /// <summary>rect 에 아이콘(없으면 글자 배지)을 그립니다.</summary>
        public static void Draw(Rect rect, NotificationApp app, UiStyles styles)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            Texture icon = Get(app);
            if (icon != null)
            {
                GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit, true);
                return;
            }

            NotificationApps.Info info = NotificationApps.Get(app);
            UiBadge.Draw(rect, info.Initial, info.BadgeColor, styles);
        }

        /// <summary>GUILayout 흐름에 정사각 아이콘을 하나 놓습니다.</summary>
        public static void Layout(float size, NotificationApp app, UiStyles styles)
        {
            Rect rect = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
            Draw(rect, app, styles);
        }

        #endregion
    }
}
