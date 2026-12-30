using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Notification;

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

        //== 글자 크기 0 작게, 1 보통, 2 크게(UI 크기와 따로 글자만)
        public int FontSize = 1;

        //== 화면 모드 0 시스템 설정(Windows 앱 모드)을 따름, 1 밝게, 2 어둡게
        public int ThemeMode;

        //== 종료를 눌렀을 때 0 묻기, 1 트레이로 보내기, 2 종료(TrayController.QuitAction)
        public int QuitAction;

        //== 시작할 때 캐릭터와 창을 숨기고 트레이 아이콘만 둔다
        public bool IsStartInTray;

        //== 처음 트레이로 보낼 때의 안내(아이콘을 누르면 다시 나옴)를 봤는지
        public bool HasSeenTrayHint;

        //== 켜면 놓았을 때 작업 표시줄 위로 떨어진다
        public bool IsTaskbarAttached = true;

        //== 다른 창을 쓰는 동안 소리 끄기
        public bool IsBackgroundMuted;

        //== 단추·완료·지우기·오류 소리
        public bool IsUiSound = true;

        //== 쓰다듬기·재촉할 때 캐릭터 소리
        public bool IsCharacterSound = true;

        //== 새 메시지 알림·집중 단계 끝 소리. 일정 알람은 이 값과 상관없이 울린다
        public bool IsNotifySound = true;

        //== Windows 알림 센터에서 메시지 알림 모으기
        public bool IsNotifyEnabled = true;

        public bool IsNotifySlack = true;

        public bool IsNotifyKakaoTalk = true;

        //== 메신저 목록에 없는 다른 앱
        public bool IsNotifyEtc;

        //== 끈 메신저(텔레그램, 라인 등) 키. NotificationApps.Info.Key. 슬랙·카카오톡은 위 값을 쓴다
        public List<string> NotifyMutedApps = new List<string>();

        //== 말풍선에 보낸 사람·내용 보이기
        public bool IsNotifyContentShown = true;

        //== 집중 단계 동안 모아 뒀다가 끝나면 알리기
        public bool IsNotifyQuietInFocus = true;

        //== 안 읽은 알림 재촉 간격(분). 0 이면 안 함
        public int NotifyPokeMinutes = 10;

        //== 안 읽은 알림이 있는 앱을 캐릭터 머리 위에 동그라미로 띄우기
        public bool IsNotifyHeadBadges = true;

        //== 휴대폰으로 넘길 구글 OAuth 클라이언트 ID(iOS 유형, 비밀 키 없는 공개 값). 설정 › 구글 연결에서 QR 로 보여 준다
        public string GoogleMobileClientId = string.Empty;

        //== 알림을 보냈거나 이 앱과 함께 켜진 적 있는 메신저 키(NotificationApps.Info.Key, 기타는 "etc"). 이 앱들만 설정 줄을 보인다. 언제·얼마나는 남기지 않는다
        public List<string> NotifySeenApps = new List<string>();

        //== 알림 탭에서 '이 대화 무시'로 고른 알림(앱 키 + 제목). 사용자가 고른 것만 들어가고, 설정에서 모두 풀 수 있다
        public List<NotificationIgnoreRule> NotifyIgnoreRules = new List<NotificationIgnoreRule>();

        //== 하루 한 번 자동 백업(문서\Desktop Schedule\Backups)
        public bool IsAutoBackup = true;

        //== 구글 드라이브 앱 전용 폴더로 다른 기기와 자동으로 맞추기. 처음에는 끔(구글 로그인이 필요)
        public bool IsDriveSync;

        //== 일정 임박 연출을 시작 몇 분 전부터 할지. 0 이면 끔
        public int ImminentMinutes = 10;

        //== 일정에서 '기본' 을 고른 알람의 소리 Id(AlarmTones 또는 SoundLibrary). "none" 이면 소리 없음
        public string AlarmSound = "alarm.chime";

        //== 켜면 알람을 확인할 때까지(최대 3분) 다시 울린다
        public bool IsAlarmRepeat;

        //== 첫 실행 안내를 끝까지 봤거나 건너뛰었는지
        public bool HasSeenOnboarding;

        //== 전역 단축키("Ctrl+Alt+Space" 형식, 빈 글이면 끔). HotkeyBinding.TryParse 로 읽는다
        public string QuickEntryHotkey = "Ctrl+Alt+Space";

        public string DashboardHotkey = "Ctrl+Alt+D";

        public string SearchHotkey = "Ctrl+Alt+F";

        //== 울리는 알람과 알람 말풍선을 닫는 단축키. 처음에는 없음(설정에서만 정함)
        public string AlarmDismissHotkey = "";

        //== 고양이를 한 번 누르면 '지금·다음' 요약 말풍선
        public bool IsGlanceOnClick = true;

        //== 마우스 커서에 발바닥 키링 매달기
        public bool IsCursorCharm = true;

        //== '회사에서 써요'. 켤 때 내용 숨김·재촉 끔·다른 창 쓸 때 소리 끔·걷기 끔을 한꺼번에 넣는다
        public bool IsWorkplace;

        //== PC 입력이 이 시간(분) 없으면 수면 + (비밀 모드면) 잠금. 0 이면 끔
        public int IdleSleepMinutes = 15;

        #endregion
    }
}
