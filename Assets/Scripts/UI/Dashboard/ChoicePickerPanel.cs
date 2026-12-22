using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 드롭다운 칸 아래에 펼치는 선택지 목록(알람, 반복 등). 하나를 누르면 반영하고 닫힌다.
    /// </summary>
    /// <remarks>
    /// 편집 칸이 스크롤 영역 안에 있어 떠 있는 창 대신 칸 바로 아래에 펼친다(날짜·시각 고르기와 같은 방식).
    /// 열기·닫기는 줄 수가 바뀌므로 DeferredActions 로 다음 Layout 에 반영한다.
    /// </remarks>
    public sealed class ChoicePickerPanel
    {
        #region Fields

        private readonly DeferredActions _deferred = new DeferredActions();
        private bool _isOpen;
        private int _selected;

        private GUIStyle _source;
        private GUIStyle _box;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _isOpen; }
        }

        /// <summary>마지막으로 고른 번호.</summary>
        public int Selected
        {
            get { return _selected; }
        }

        #endregion

        #region Public API

        /// <summary>드롭다운 칸을 그린다(fieldStyle 은 날짜 칸과 같은 모양을 넘김). 누르면 목록을 열거나 닫는다. 눌렸으면 true(다른 고르기를 닫을 때 씀).</summary>
        public bool DrawField(UiStyles styles, GUIStyle fieldStyle, string[] options, int current, params GUILayoutOption[] layout)
        {
            string text = options != null && current >= 0 && current < options.Length ? options[current] : string.Empty;
            if (UiControls.LayoutDropdownButton(text, fieldStyle, styles, layout) == false)
            {
                return false;
            }

            Toggle(current);
            return true;
        }

        public void Toggle(int current)
        {
            if (_isOpen)
            {
                Close();
                return;
            }

            _deferred.Add(() =>
            {
                _isOpen = true;
                _selected = current;
            });
        }

        public void Close()
        {
            _deferred.Add(() => _isOpen = false);
        }

        /// <summary>펼쳐져 있으면 목록을 그린다. 하나를 골랐으면 true(Selected 를 읽는다).</summary>
        public bool Draw(UiStyles styles, string[] options)
        {
            _deferred.RunOnLayout();
            if (_isOpen == false || options == null)
            {
                return false;
            }

            EnsureStyles(styles);
            bool picked = false;
            float itemHeight = styles.Px(28f);
            GUILayout.BeginVertical(_box);
            for (int i = 0; i < options.Length; i++)
            {
                GUIStyle style = i == _selected ? styles.DropdownItemSelected : styles.DropdownItem;
                if (UiControls.LayoutButton(options[i], style, GUILayout.ExpandWidth(true), GUILayout.Height(itemHeight)))
                {
                    _selected = i;
                    picked = true;
                    Close();
                }
            }

            GUILayout.EndVertical();
            return picked;
        }

        #endregion

        #region Private Helpers

        private void EnsureStyles(UiStyles styles)
        {
            if (_source == styles.DropdownList)
            {
                return;
            }

            _source = styles.DropdownList;
            _box = new GUIStyle(styles.DropdownList)
            {
                margin = new RectOffset(styles.TextField.margin.left, styles.TextField.margin.right, styles.PxInt(2f), styles.PxInt(6f))
            };
        }

        #endregion
    }
}
