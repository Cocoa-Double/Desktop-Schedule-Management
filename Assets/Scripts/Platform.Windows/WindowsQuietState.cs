using System.Runtime.InteropServices;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// 지금 Windows 가 '방해하지 말 것' 상태인지 묻습니다. 발표(프레젠테이션 모드), 전체 화면 앱·게임, 방해 금지(집중 지원) 시간이면 true.
    /// </summary>
    /// <remarks>
    /// SHQueryUserNotificationState 를 씁니다. Windows 가 아니거나 물을 수 없으면 false 입니다.
    /// 판단은 그때그때 묻기만 하고 아무것도 저장하지 않습니다(사용 기록을 남기지 않는 원칙, docs/ARCHITECTURE.md §0).
    /// </remarks>
    public static class WindowsQuietState
    {
        #region Constants

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        //== QUERY_USER_NOTIFICATION_STATE
        private const int QunsBusy = 2;
        private const int QunsRunningD3DFullScreen = 3;
        private const int QunsPresentationMode = 4;
        private const int QunsQuietTime = 6;
#endif

        #endregion

        #region Public API

        /// <summary>발표·전체 화면·방해 금지 중인지.</summary>
        public static bool IsQuiet()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                if (SHQueryUserNotificationState(out int state) != 0)
                {
                    return false;
                }

                return state == QunsBusy || state == QunsRunningD3DFullScreen || state == QunsPresentationMode || state == QunsQuietTime;
            }
            catch (System.Exception)
            {
                return false;
            }
#else
            return false;
#endif
        }

        #endregion

        #region Native

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int state);
#endif

        #endregion
    }
}
