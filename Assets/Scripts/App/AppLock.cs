using System;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 앱이 잠겨 있는지(자리를 비워 자동으로 잠갔거나 메뉴에서 잠갔을 때). 잠긴 동안은 창·빠른 입력·메뉴·설정을 열지 않고, 말풍선에 제목·내용을 보이지 않습니다.
    /// </summary>
    /// <remarks>
    /// 잠그고 푸는 일은 SecretModeController 가 합니다(비밀 모드 비밀번호로 확인). 다른 곳은 IsLocked 를 보고 열기를 막고, 막았으면 RequestUnlock 으로 잠금 화면을 다시 앞에 띄웁니다.
    /// 상태는 메모리에만 둡니다. 앱을 다시 켜면 비밀 모드의 시작 잠금(SecretGate)이 맡습니다.
    /// </remarks>
    public static class AppLock
    {
        #region Events

        /// <summary>잠긴 채로 무언가를 열려고 했습니다. 잠금 화면을 다시 띄웁니다.</summary>
        public static event Action UnlockRequested;

        #endregion

        #region Properties

        public static bool IsLocked { get; internal set; }

        #endregion

        #region Public API

        /// <summary>잠겨 있으면 잠금 화면을 앞으로 부르고 true. 여는 쪽은 true 면 열지 않습니다.</summary>
        public static bool BlockIfLocked()
        {
            if (IsLocked == false)
            {
                return false;
            }

            UnlockRequested?.Invoke();
            return true;
        }

        #endregion
    }
}
