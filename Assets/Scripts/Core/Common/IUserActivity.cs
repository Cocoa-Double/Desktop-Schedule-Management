using System;

namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 사용자가 PC 를 마지막으로 만진 뒤 지난 시간. 자리 비움을 알아챌 때 쓴다.
    /// </summary>
    /// <remarks>
    /// 이 앱 창만이 아니라 PC 전체의 마우스·키보드 입력 기준이다. 알 수 없는 환경에서는 늘 0(방금 만짐)을 돌려준다.
    /// </remarks>
    public interface IUserActivity
    {
        TimeSpan IdleTime { get; }
    }
}
