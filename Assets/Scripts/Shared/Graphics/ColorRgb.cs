using UnityEngine;

namespace DesktopSchedule.Shared.Graphics
{
    /// <summary>
    /// 0xRRGGBB 정수를 색으로. 테마 팔레트(UiTheme, MobileTheme)와 일정 색(ScheduleColors.Rgb)이 씁니다.
    /// </summary>
    public static class ColorRgb
    {
        #region Public Methods

        /// <summary>0xRRGGBB → 불투명한 Color.</summary>
        public static Color From(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        #endregion
    }
}
