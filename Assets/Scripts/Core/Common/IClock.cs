using System;

namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 현재 시각을 제공한다. 알람과 정렬 로직을 테스트에서 시간 고정으로 검증하기 위해 분리한다.
    /// </summary>
    public interface IClock
    {
        DateTime Now { get; }
    }
}
