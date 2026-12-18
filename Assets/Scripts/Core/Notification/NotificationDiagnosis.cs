using System.Collections.Generic;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>특정 메신저 알림이 왜 안 잡히는지 짐작한 결과.</summary>
    public enum NotificationDiagnosisKind
    {
        //== 알림 저장소를 읽을 수 없다
        Unavailable,

        //== 그 앱이 Windows 알림 앱으로 등록된 적이 없다(자체 팝업만 쓰는 중일 가능성)
        NeverRegistered,

        //== 등록은 됐지만 지금 알림 센터에 그 앱 알림이 없다(Windows 설정에서 꺼졌거나, 지웠거나, 앱이 보내지 않음)
        NoToasts,

        //== 읽을 수 있는 알림이 있다
        Ok
    }

    /// <summary>
    /// 알림 저장소의 앱 목록으로 한 메신저의 수집 상태를 짐작한다.
    /// </summary>
    public static class NotificationDiagnosis
    {
        /// <param name="isAvailable">저장소를 읽을 수 있는지.</param>
        /// <param name="sources">등록된 앱과 토스트 수.</param>
        /// <param name="app">살펴볼 메신저.</param>
        /// <param name="toastCount">그 메신저의 지금 토스트 수 합.</param>
        public static NotificationDiagnosisKind Diagnose(bool isAvailable, IReadOnlyList<NotificationSourceSummary> sources, NotificationApp app, out int toastCount)
        {
            toastCount = 0;
            if (isAvailable == false || sources == null)
            {
                return NotificationDiagnosisKind.Unavailable;
            }

            bool isRegistered = false;
            for (int i = 0; i < sources.Count; i++)
            {
                if (sources[i].App == app)
                {
                    isRegistered = true;
                    toastCount += sources[i].ToastCount;
                }
            }

            if (isRegistered == false)
            {
                return NotificationDiagnosisKind.NeverRegistered;
            }

            return toastCount > 0 ? NotificationDiagnosisKind.Ok : NotificationDiagnosisKind.NoToasts;
        }
    }
}
