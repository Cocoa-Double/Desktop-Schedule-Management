using System.Collections.Generic;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 플랫폼 알림 수집 소스. 폴링 방식으로 지정 ID 이후의 알림만 가져온다.
    /// </summary>
    /// <remarks>
    /// WinRT 리스너(별도 헬퍼 프로세스 + IPC)와 wpndatabase 직접 읽기 중 어느 쪽을 택하더라도 이 계약 뒤에 숨긴다.
    /// </remarks>
    public interface INotificationSource
    {
        //== 현재 환경에서 수집이 가능한지 (에디터, 권한 없음 등은 false)
        bool IsAvailable { get; }

        /// <summary>
        /// sinceId보다 큰 ID의 알림을 results에 추가하고 추가한 개수를 반환한다.
        /// </summary>
        int Fetch(long sinceId, List<NotificationItem> results);

        /// <summary>
        /// fromId 이상인 알림 중 아직 플랫폼에 남아 있는(알림 센터에서 지우지 않은) 것의 ID 를 results 에 채운다.
        /// 확인할 수 없으면 false 를 돌려주고, 그때는 읽음 동기화를 하지 않는다.
        /// </summary>
        bool CollectActiveIds(long fromId, ICollection<long> results);
    }
}
