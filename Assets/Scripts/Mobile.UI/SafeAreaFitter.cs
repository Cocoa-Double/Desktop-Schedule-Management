using UnityEngine;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 붙은 RectTransform 을 화면의 안전 영역(Screen.safeArea)에 맞춥니다. 노치·홈 표시줄·둥근 모서리에 글이 가리지 않게 합니다.
    /// </summary>
    /// <remarks>안전 영역이나 화면 크기가 바뀌면(회전 등) 다시 맞춥니다. 부모는 화면 전체를 덮는 Canvas 여야 합니다.</remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        #region Fields

        private RectTransform _rect;
        private Rect _applied;
        private Vector2Int _screen;

        #endregion

        #region Unity Events

        private void Awake()
        {
            _rect = (RectTransform)transform;
            Apply();
        }

        private void Update()
        {
            if (Screen.safeArea != _applied || Screen.width != _screen.x || Screen.height != _screen.y)
            {
                Apply();
            }
        }

        #endregion

        #region Private Helpers

        private void Apply()
        {
            Rect area = Screen.safeArea;
            _applied = area;
            _screen = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Vector2 min = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            Vector2 max = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            _rect.anchorMin = min;
            _rect.anchorMax = max;
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }

        #endregion
    }
}
