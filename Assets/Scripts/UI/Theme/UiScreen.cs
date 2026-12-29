using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 화면 좌표와 IMGUI 좌표를 오가는 일, 창을 화면 안에 두는 일, 창 위치를 저장·불러오는 일을 모은 도우미.
    /// </summary>
    /// <remarks>
    /// 화면 좌표(히트 테스터가 넘김)는 왼쪽 아래가 원점이고, IMGUI 좌표는 왼쪽 위가 원점입니다(둘 다 픽셀).
    /// </remarks>
    public static class UiScreen
    {
        #region Public API

        /// <summary>화면 좌표(왼쪽 아래 원점)를 IMGUI 좌표(왼쪽 위 원점)로 바꿉니다.</summary>
        public static Vector2 ToGui(Vector2 screenPosition)
        {
            return new Vector2(screenPosition.x, Screen.height - screenPosition.y);
        }

        /// <summary>IMGUI 사각형이 화면 좌표(왼쪽 아래 원점)의 점을 품는지.</summary>
        public static bool Contains(Rect guiRect, Vector2 screenPosition)
        {
            return guiRect.Contains(ToGui(screenPosition));
        }

        /// <summary>사각형을 화면 밖으로 나가지 않게 옮깁니다(크기는 그대로).</summary>
        public static Rect ClampToScreen(Rect rect)
        {
            rect.x = Mathf.Clamp(rect.x, 0f, Mathf.Max(0f, Screen.width - rect.width));
            rect.y = Mathf.Clamp(rect.y, 0f, Mathf.Max(0f, Screen.height - rect.height));
            return rect;
        }

        /// <summary>저장해 둔 창 위치로 size 크기의 사각형을 만들고 화면 안에 둡니다. 저장한 값이 없으면 defaultPosition.</summary>
        public static Rect LoadRect(string keyX, string keyY, Vector2 size, Vector2 defaultPosition)
        {
            float x = PlayerPrefs.GetFloat(keyX, defaultPosition.x);
            float y = PlayerPrefs.GetFloat(keyY, defaultPosition.y);
            return ClampToScreen(new Rect(x, y, size.x, size.y));
        }

        /// <summary>창 위치를 저장합니다(다음 실행에서 LoadRect 로 불러옴).</summary>
        public static void SavePosition(string keyX, string keyY, Vector2 position)
        {
            PlayerPrefs.SetFloat(keyX, position.x);
            PlayerPrefs.SetFloat(keyY, position.y);
            PlayerPrefs.Save();
        }

        #endregion
    }
}
