using System;

namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 시스템 로컬 시각을 그대로 반환하는 기본 구현.
    /// </summary>
    public sealed class SystemClock : IClock
    {
        #region Static

        public static SystemClock Default { get; } = new SystemClock();

        #endregion

        #region Properties

        public DateTime Now
        {
            get { return DateTime.Now; }
        }

        #endregion
    }
}
