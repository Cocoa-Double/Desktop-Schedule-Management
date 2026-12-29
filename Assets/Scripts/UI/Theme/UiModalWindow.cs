using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 화면 가운데에 띄우는 작은 창(종료 확인, 트레이 안내, 비밀번호 창)의 틀. 창 자리 잡기, 바탕 그리기, 안쪽 영역, 내용 높이 재기, 클릭 판정을 맡습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 화면마다 하나씩 만들어 두고 OnGUI 에서 Place → Begin → (내용) → End 순서로 부릅니다.
    /// 높이는 Place 에 넘긴 어림값과, 지난 그리기에서 실제로 잰 내용 높이 중 큰 쪽을 씁니다(글꼴·여백 때문에 어림이 모자라도 아래가 잘리지 않게).
    /// </para>
    /// <para>
    /// 상태(창 사각형, 잰 높이)만 들고 있는 보통 클래스라 직렬화되는 값이 없습니다. 글자 크기·창 너비 같은 설정은 화면 컴포넌트에 둡니다.
    /// </para>
    /// </remarks>
    public sealed class UiModalWindow
    {
        #region Constants

        /// <summary>창 안쪽 여백(UI 크기 1배 기준).</summary>
        public const float Padding = 20f;

        /// <summary>아래 단추 줄의 단추 높이(UI 크기 1배 기준).</summary>
        public const float ButtonHeight = 34f;

        #endregion

        #region Fields

        private Rect _rect;

        //== 지난 그리기에서 잰 내용 높이. 창 높이가 모자라 아래가 잘리지 않게 한다
        private float _contentHeight;

        #endregion

        #region Public API

        /// <summary>창 안 글 너비(어림용). 창 너비(baseWidth × 배율, 화면 너비까지)에서 좌우 여백을 뺀 값입니다.</summary>
        public static float InnerWidth(UiStyles styles, float baseWidth)
        {
            return WindowWidth(styles, baseWidth) - styles.Px(Padding) * 2f;
        }

        /// <summary>창을 화면 가운데에 둡니다. estimatedContentHeight 는 여백을 뺀 내용 높이 어림값입니다.</summary>
        public void Place(UiStyles styles, float baseWidth, float estimatedContentHeight)
        {
            float width = WindowWidth(styles, baseWidth);
            float padding = styles.Px(Padding);
            float height = padding * 2f + estimatedContentHeight;
            //== 글꼴·여백 때문에 어림이 모자라면 지난번 실제로 잰 높이를 쓴다
            height = Mathf.Max(height, _contentHeight + padding * 2f);
            height = Mathf.Min(height, Screen.height);
            _rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        }

        /// <summary>
        /// 창 바탕을 그리고 안쪽 영역(GUILayout 세로 묶음)을 엽니다. 글에 줄 너비를 돌려줍니다.
        /// </summary>
        /// <remarks>
        /// 글 너비는 바깥 여백(좌우 4)을 뺀 값입니다. 영역 너비 그대로 주면 오른쪽으로 여백만큼 넘쳐 가운데 제목이 단추 줄보다 오른쪽으로 밀립니다.
        /// </remarks>
        public float Begin(UiStyles styles)
        {
            if (Event.current.type == EventType.Repaint)
            {
                styles.Window.Draw(_rect, false, false, false, false);
            }

            float padding = styles.Px(Padding);
            Rect area = new Rect(_rect.x + padding, _rect.y + padding, _rect.width - padding * 2f, _rect.height - padding * 2f);
            GUILayout.BeginArea(area);
            GUILayout.BeginVertical();
            return area.width - styles.Label.margin.horizontal;
        }

        /// <summary>Begin 으로 연 영역을 닫고, 다음 Place 에 쓸 내용 높이를 잽니다.</summary>
        public void End()
        {
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint)
            {
                float measured = GUILayoutUtility.GetLastRect().yMax;
                if (Mathf.Abs(measured - _contentHeight) > 0.5f)
                {
                    _contentHeight = measured;
                }
            }

            GUILayout.EndArea();
        }

        /// <summary>화면 좌표(왼쪽 아래 원점, 픽셀)가 창 위인지. 열려 있는지는 부른 쪽이 따집니다.</summary>
        public bool Contains(Vector2 screenPosition)
        {
            return UiScreen.Contains(_rect, screenPosition);
        }

        /// <summary>아래 단추 줄의 단추 하나(높이 ButtonHeight). 눌렸으면 true.</summary>
        public static bool Button(string text, GUIStyle style, UiStyles styles)
        {
            return UiControls.LayoutButton(text, style, GUILayout.Height(styles.Px(ButtonHeight)));
        }

        #endregion

        #region Private Helpers

        private static float WindowWidth(UiStyles styles, float baseWidth)
        {
            return Mathf.Min(baseWidth * styles.Scale, Screen.width);
        }

        #endregion
    }
}
