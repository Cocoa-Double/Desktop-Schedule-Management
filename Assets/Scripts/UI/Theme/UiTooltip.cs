using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 기호(◢, +n, ↻ 등)에 커서를 잠시 올리면 작은 설명을 띄웁니다. IMGUI 의 GUI.tooltip 대신 쓰는 가벼운 툴팁입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 그리는 쪽은 기호를 그린 자리에서 Register(사각형, 글)를 부르고, 창(또는 화면)의 OnGUI 맨 끝에서 Draw 를 부릅니다.
    /// 둘 다 같은 좌표계(같은 GUI.Window 안 등)에서 불러야 합니다. 같은 글에 DelaySeconds 동안 머물러야 보입니다.
    /// </para>
    /// <para>
    /// 한 프레임에 한 곳만 기억합니다(나중에 등록한 것이 이김). Repaint 이벤트에서만 판정해 컨트롤 수에 영향을 주지 않습니다.
    /// </para>
    /// </remarks>
    public static class UiTooltip
    {
        #region Constants

        private const float DelaySeconds = 0.4f;

        //== 이보다 길면 줄을 바꾼다(UI 크기 1배 기준)
        private const float MaxWidth = 300f;

        #endregion

        #region Static Fields

        private static string _hoverText;
        private static float _hoverSince;
        private static string _frameText;
        private static int _frame = -1;
        private static GUIStyle _style;
        private static GUIStyle _styleSource;

        #endregion

        #region Public API

        /// <summary>커서가 rect 위에 있으면 이번 프레임의 툴팁 후보로 둡니다.</summary>
        public static void Register(Rect rect, string text)
        {
            Event current = Event.current;
            if (current == null || current.type != EventType.Repaint || string.IsNullOrEmpty(text) || rect.Contains(current.mousePosition) == false)
            {
                return;
            }

            if (_frame != Time.frameCount)
            {
                _frame = Time.frameCount;
            }

            _frameText = text;
        }

        /// <summary>머문 시간이 차면 커서 옆에 툴팁을 그립니다. OnGUI 맨 끝(Register 와 같은 좌표계)에서 부릅니다.</summary>
        public static void Draw(UiStyles styles)
        {
            Draw(styles, new Rect(0f, 0f, float.MaxValue, float.MaxValue));
        }

        /// <summary>
        /// 머문 시간이 차면 커서 오른쪽 위에 툴팁을 그립니다(아래로는 열지 않음). 긴 글은 줄을 바꾸고(여러 줄 글은 '\n'), bounds 밖으로 나가면 안쪽으로 당깁니다.
        /// </summary>
        /// <param name="bounds">툴팁이 머물 영역(보통 창 크기, Register 와 같은 좌표계).</param>
        public static void Draw(UiStyles styles, Rect bounds)
        {
            Event current = Event.current;
            if (current == null || current.type != EventType.Repaint)
            {
                return;
            }

            string text = _frame == Time.frameCount ? _frameText : null;
            _frameText = null;
            if (text != _hoverText)
            {
                _hoverText = text;
                _hoverSince = Time.unscaledTime;
            }

            if (string.IsNullOrEmpty(text) || Time.unscaledTime - _hoverSince < DelaySeconds)
            {
                return;
            }

            EnsureStyle(styles);
            GUIContent content = UiControls.TempContent(text);
            float maxWidth = Mathf.Min(styles.Px(MaxWidth), bounds.width - styles.Px(8f));
            Vector2 size = _style.CalcSize(content);
            if (size.x > maxWidth)
            {
                _style.wordWrap = true;
                size = new Vector2(maxWidth, _style.CalcHeight(content, maxWidth));
            }
            else
            {
                _style.wordWrap = false;
            }

            //== 커서 오른쪽 위. 고양이 커서가 커서 아래를 따라다니므로 아래로는 열지 않는다.
            //== 오른쪽이 창 밖이면 왼쪽으로, 위가 창 밖이면 창 맨 위에 붙인다
            Vector2 mouse = current.mousePosition;
            float margin = styles.Px(4f);
            float x = mouse.x + styles.Px(12f);
            float y = mouse.y - styles.Px(8f) - size.y;
            if (x + size.x > bounds.xMax - margin)
            {
                x = Mathf.Max(bounds.x + margin, bounds.xMax - margin - size.x);
            }

            if (y < bounds.y + margin)
            {
                y = bounds.y + margin;
            }

            Rect rect = new Rect(x, y, size.x, size.y);
            _style.Draw(rect, content, false, false, false, false);
        }

        #endregion

        #region Private Helpers

        private static void EnsureStyle(UiStyles styles)
        {
            if (_styleSource == styles.MenuPanel)
            {
                return;
            }

            _styleSource = styles.MenuPanel;
            _style = new GUIStyle(styles.MenuPanel)
            {
                font = styles.SmallLabel.font,
                fontSize = styles.SmallLabel.fontSize,
                wordWrap = false,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(styles.PxInt(8f), styles.PxInt(8f), styles.PxInt(4f), styles.PxInt(4f))
            };
            _style.normal.textColor = UiTheme.Ink;
        }

        #endregion
    }
}
