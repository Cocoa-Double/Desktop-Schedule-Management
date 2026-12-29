using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 칩(필터·태그) 단추나 [안내 글] [단추] 들을 가로로 놓다가 maxWidth 를 넘으면 다음 줄로 넘기는 GUILayout 흐름 줄.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>UiFlowRow flow = UiFlowRow.Begin(width);</c> → <c>flow.Button(...)</c> 여러 번 → <c>flow.End();</c> 순서로 씁니다.
    /// 줄을 나누는 기준이 글 너비와 maxWidth 뿐이라 Layout·Repaint 이벤트가 같은 줄 수를 씁니다.
    /// </para>
    /// <para>
    /// 칩 하나가 maxWidth 보다 길면(공백 없는 긴 태그 등) 그 줄 너비로 줄여 칩 안에서 글을 자릅니다(칩 모양은 잘라 내기 모양).
    /// </para>
    /// </remarks>
    public struct UiFlowRow
    {
        #region Fields

        private readonly float _maxWidth;
        private float _lineWidth;

        #endregion

        #region Initialization

        private UiFlowRow(float maxWidth)
        {
            _maxWidth = maxWidth;
            _lineWidth = 0f;
        }

        #endregion

        #region Public API

        /// <summary>흐름 줄을 엽니다. maxWidth 는 칩들이 차지할 수 있는 너비(바깥 여백 포함).</summary>
        public static UiFlowRow Begin(float maxWidth)
        {
            GUILayout.BeginHorizontal();
            return new UiFlowRow(maxWidth);
        }

        /// <summary>칩 단추 하나. 이 줄에 들어가지 않으면 다음 줄로 넘깁니다. height 가 0 보다 크면 그 높이로 그립니다. 눌렸으면 true.</summary>
        public bool Button(string label, GUIStyle style, float height = 0f)
        {
            float width = Mathf.Max(1f, Mathf.Min(UiControls.TextWidth(style, label), _maxWidth - style.margin.horizontal));
            Place(width + style.margin.horizontal);
            return height > 0f
                ? UiControls.LayoutButton(label, style, GUILayout.Width(width), GUILayout.Height(height))
                : UiControls.LayoutButton(label, style, GUILayout.Width(width));
        }

        /// <summary>
        /// 글 하나([안내 글] [단추] [단추] 줄의 안내 글). 글 너비만큼 자리를 잡고, 줄 너비보다 길면 줄 너비로 줄입니다.
        /// 줄바꿈 모양이면 줄어든 너비에서 여러 줄로 늘어나고(높이는 글에 맞춤, height 이상), 아니면 칸 안에서 잘립니다.
        /// </summary>
        public void Label(string text, GUIStyle style, float height)
        {
            //== 한 줄 너비를 그대로 주면 반올림 때문에 마지막 낱말이 다음 줄로 넘어갈 수 있어 1px 여유를 둔다
            float width = Mathf.Max(1f, Mathf.Min(Mathf.Ceil(UiControls.TextWidth(style, text)) + 1f, _maxWidth - style.margin.horizontal));
            Place(width + style.margin.horizontal);
            if (style.wordWrap)
            {
                UiControls.WrappedLabel(text, style, width, height);
                return;
            }

            GUILayout.Label(text, style, GUILayout.Width(width), GUILayout.Height(height));
        }

        /// <summary>흐름 줄을 닫습니다(마지막 줄은 왼쪽 정렬).</summary>
        public void End()
        {
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        #endregion

        #region Private Helpers

        //== outerWidth(바깥 여백 포함)가 이 줄에 들어가지 않으면 다음 줄을 연다
        private void Place(float outerWidth)
        {
            if (_lineWidth > 0f && _lineWidth + outerWidth > _maxWidth)
            {
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                _lineWidth = 0f;
            }

            _lineWidth += outerWidth;
        }

        #endregion
    }
}
