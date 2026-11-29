using DesktopSchedule.Core.Platform;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// 에디터·비지원 환경용 오버레이. 아무것도 하지 않는다.
    /// </summary>
    public sealed class NullDesktopOverlay : IDesktopOverlay
    {
        #region Properties

        public bool IsSupported
        {
            get { return false; }
        }

        #endregion

        #region Public API

        public void Apply()
        {
        }

        public void SetTopMost(bool isTopMost)
        {
        }

        public void SetClickThrough(bool isClickThrough)
        {
        }

        #endregion
    }
}
