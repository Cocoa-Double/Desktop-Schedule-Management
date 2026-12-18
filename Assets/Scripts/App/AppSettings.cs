using System;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 설정 창에서 바꾸는 앱 설정 중 이 앱이 직접 저장하는 것. 저장 직렬화를 위해 필드는 public 으로 둡니다.
    /// </summary>
    /// <remarks>
    /// 언어는 CocoaLib Localizer, 볼륨은 SoundManager, 모니터·시작 시 실행·항상 위·캐릭터 위치는 DesktopWindow 가 각자 저장하므로 여기 없습니다.
    /// </remarks>
    [Serializable]
    public sealed class AppSettings
    {
        #region Fields

        //== 켜면 걸어 다니고, 끄면 제자리 동작만
        public bool IsAmbientEnabled = true;

        //== 캐릭터 크기 배율(씬에 놓은 크기 기준)
        public float CharacterScale = 1f;

        //== UI 크기 배율
        public float UiScale = 1f;

        //== 켜면 놓았을 때 작업 표시줄 위로 떨어진다
        public bool IsTaskbarAttached = true;

        //== 다른 창을 쓰는 동안 소리 끄기
        public bool IsBackgroundMuted;

        #endregion
    }
}
