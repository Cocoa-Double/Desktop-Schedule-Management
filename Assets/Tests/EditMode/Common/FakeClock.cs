using System;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Tests.Common
{
    //== 테스트용 시계. Now를 직접 지정하거나 Advance로 진행한다
    internal sealed class FakeClock : IClock
    {
        #region Properties

        public DateTime Now { get; set; }

        #endregion

        #region Initialization

        public FakeClock(DateTime now)
        {
            Now = now;
        }

        #endregion

        #region Public API

        public void Advance(TimeSpan delta)
        {
            Now = Now + delta;
        }

        #endregion
    }
}
