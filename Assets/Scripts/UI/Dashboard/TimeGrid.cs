using System.Globalization;
using DesktopSchedule.Core.Common;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 마우스로 시각을 고르는 칸. 시(00~23, 6×4)와 분(5분 단위, 6×2)을 눌러서 고릅니다.
    /// </summary>
    /// <remarks>
    /// 칸 너비는 줄 너비를 똑같이 나눠 정해 숫자가 어긋나지 않게 합니다. 칸 수가 바뀌지 않으므로 값은 누른 이벤트에서 바로 바꿔도 됩니다.
    /// </remarks>
    public static class TimeGrid
    {
        #region Constants

        public const int MinuteStep = 5;
        private const int Columns = 6;

        #endregion

        #region Static Fields

        //== 칸 모양. 원본이 바뀌면(배율) 다시 만든다
        private static GUIStyle _source;
        private static GUIStyle _cell;
        private static GUIStyle _cellSelected;
        private static GUIStyle _caption;
        private static readonly string[] Numbers = CreateNumbers();

        #endregion

        #region Public API

        /// <summary>시·분 칸을 그립니다. 하나라도 눌렀으면 true, pickedMinute 는 분 칸을 눌렀을 때 true.</summary>
        public static bool Draw(UiStyles styles, ref int hour, ref int minute, out bool pickedMinute)
        {
            EnsureStyles(styles);
            pickedMinute = false;
            bool changed = false;
            float cellHeight = styles.Px(26f);

            GUILayout.Label(Texts.Get("picker.hour"), _caption);
            for (int row = 0; row < 4; row++)
            {
                Rect line = GUILayoutUtility.GetRect(0f, cellHeight, GUILayout.ExpandWidth(true));
                float width = line.width / Columns;
                for (int column = 0; column < Columns; column++)
                {
                    int value = row * Columns + column;
                    Rect cell = new Rect(line.x + width * column, line.y, width, cellHeight);
                    if (UiControls.Button(Inset(cell), Numbers[value], value == hour ? _cellSelected : _cell) && value != hour)
                    {
                        hour = value;
                        changed = true;
                    }
                }
            }

            GUILayout.Space(styles.Px(4f));
            GUILayout.Label(Texts.Get("picker.minute"), _caption);
            int snapped = minute / MinuteStep * MinuteStep;
            for (int row = 0; row < 2; row++)
            {
                Rect line = GUILayoutUtility.GetRect(0f, cellHeight, GUILayout.ExpandWidth(true));
                float width = line.width / Columns;
                for (int column = 0; column < Columns; column++)
                {
                    int value = (row * Columns + column) * MinuteStep;
                    Rect cell = new Rect(line.x + width * column, line.y, width, cellHeight);
                    if (UiControls.Button(Inset(cell), Numbers[value], value == snapped ? _cellSelected : _cell))
                    {
                        minute = value;
                        changed = true;
                        pickedMinute = true;
                    }
                }
            }

            return changed;
        }

        public static string Format(int hour, int minute)
        {
            return Numbers[Mathf.Clamp(hour, 0, 23)] + ":" + Numbers[Mathf.Clamp(minute, 0, 59)];
        }

        #endregion

        #region Private Helpers

        private static Rect Inset(Rect rect)
        {
            return new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f);
        }

        private static string[] CreateNumbers()
        {
            string[] numbers = new string[60];
            for (int i = 0; i < numbers.Length; i++)
            {
                numbers[i] = i.ToString("00", CultureInfo.InvariantCulture);
            }

            return numbers;
        }

        private static void EnsureStyles(UiStyles styles)
        {
            if (_source == styles.Row)
            {
                return;
            }

            _source = styles.Row;
            _cell = new GUIStyle(styles.Row) { alignment = TextAnchor.MiddleCenter, wordWrap = false, margin = new RectOffset(), padding = new RectOffset() };
            _cellSelected = new GUIStyle(styles.SelectedRow) { alignment = TextAnchor.MiddleCenter, wordWrap = false, margin = new RectOffset(), padding = new RectOffset() };
            _caption = new GUIStyle(styles.SmallLabel) { wordWrap = false };
        }

        #endregion
    }
}
