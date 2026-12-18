using System;
using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// UI 크기 배율. 설정 창의 'UI 크기' 가 바꾸고, 모든 창·메뉴·말풍선이 글자와 크기에 곱합니다.
    /// 글자 크기(작게·보통·크게)는 FontFactor 로 따로 두어 글자만 키웁니다.
    /// </summary>
    /// <remarks>
    /// GUI.matrix 로 늘리면 글자가 흐려지므로, 배율에 맞춰 글꼴 크기와 사각형을 직접 키웁니다(UiStyles.Px).
    /// </remarks>
    public static class UiScale
    {
        #region Constants

        public const float Min = 0.75f;
        public const float Max = 2.5f;

        #endregion

        #region Static Fields

        private static float _factor = 1f;
        private static float _fontFactor = 1f;

        #endregion

        #region Events

        public static event Action Changed;

        #endregion

        #region Properties

        public static float Factor
        {
            get { return _factor; }
            set
            {
                float clamped = Mathf.Clamp(value, Min, Max);
                if (Mathf.Approximately(clamped, _factor))
                {
                    return;
                }

                _factor = clamped;
                Changed?.Invoke();
            }
        }

        /// <summary>글자만 키우는 배율(작게 0.9, 보통 1, 크게 1.15). Factor 위에 곱합니다.</summary>
        public static float FontFactor
        {
            get { return _fontFactor; }
            set
            {
                float clamped = Mathf.Clamp(value, 0.75f, 1.5f);
                if (Mathf.Approximately(clamped, _fontFactor))
                {
                    return;
                }

                _fontFactor = clamped;
                Changed?.Invoke();
            }
        }

        #endregion
    }
}
