using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 시각 칸 아래에 펼치는 시·분 고르기(TimeGrid). 시를 누르면 바로 반영되고, 분을 누르면 반영하고 닫힌다.
    /// </summary>
    /// <remarks>열기·닫기는 줄 수가 바뀌므로 DeferredActions 로 다음 Layout 에 반영한다.</remarks>
    public sealed class TimePickerPanel
    {
        #region Fields

        private readonly DeferredActions _deferred = new DeferredActions();
        private bool _isOpen;
        private int _hour = 9;
        private int _minute;

        private GUIStyle _source;
        private GUIStyle _box;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _isOpen; }
        }

        public TimeSpan Selected
        {
            get { return new TimeSpan(_hour, _minute, 0); }
        }

        #endregion

        #region Public API

        public void Toggle(TimeSpan time)
        {
            if (_isOpen)
            {
                Close();
                return;
            }

            _deferred.Add(() =>
            {
                _isOpen = true;
                _hour = Mathf.Clamp(time.Hours, 0, 23);
                _minute = Mathf.Clamp(time.Minutes, 0, 59);
            });
        }

        public void Close()
        {
            _deferred.Add(() => _isOpen = false);
        }

        /// <summary>펼쳐져 있으면 그린다. 값이 바뀌었으면 true(Selected 를 읽는다).</summary>
        public bool Draw(UiStyles styles)
        {
            _deferred.RunOnLayout();
            if (_isOpen == false)
            {
                return false;
            }

            EnsureStyles(styles);
            GUILayout.BeginVertical(_box);
            bool changed = TimeGrid.Draw(styles, ref _hour, ref _minute, out bool pickedMinute);
            if (pickedMinute)
            {
                Close();
            }

            GUILayout.Space(styles.Px(4f));
            if (UiControls.LayoutButton(Texts.Get("picker.close"), styles.SecondaryButton, GUILayout.Height(styles.Px(28f))))
            {
                Close();
            }

            GUILayout.EndVertical();
            return changed;
        }

        #endregion

        #region Private Helpers

        private void EnsureStyles(UiStyles styles)
        {
            if (_source == styles.PickerPanel)
            {
                return;
            }

            //== 흰 상자(시·분 칸이 바탕과 섞이지 않게), 좌우는 입력 칸과 같은 여백으로 칸 가장자리에 맞춘다
            _source = styles.PickerPanel;
            _box = new GUIStyle(styles.PickerPanel)
            {
                padding = new RectOffset(styles.PxInt(8f), styles.PxInt(8f), styles.PxInt(6f), styles.PxInt(8f)),
                margin = new RectOffset(styles.TextField.margin.left, styles.TextField.margin.right, styles.PxInt(4f), styles.PxInt(6f))
            };
        }

        #endregion
    }
}
