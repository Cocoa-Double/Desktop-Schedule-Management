<div align="center">

<img src="ArtSource/Character/Neko/Icon/Neko_icon_256.png" width="128" alt="Neko Schedule 아이콘" />

# Neko Schedule

**바탕화면 위 고양이가 일정·할 일·메신저 알림을 챙겨 주는 Windows 앱**

[![최신 릴리즈](https://img.shields.io/github/v/release/Cocoa-Double/Desktop-Schedule-Management?label=%EB%B0%9B%EA%B8%B0&color=8ACFF4)](https://github.com/Cocoa-Double/Desktop-Schedule-Management/releases/latest)
![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-2B76C0)
![Unity 6](https://img.shields.io/badge/Unity-6000.3-1F3A5F)
[![MIT License](https://img.shields.io/badge/license-MIT-4A6582)](LICENSE)

<img src="ArtSource/Character/Neko/Neko_idle_preview.gif" height="140" alt="가만히 숨 쉬는 고양이" />
<img src="ArtSource/Character/Neko/Neko_notify_preview.gif" height="140" alt="알림을 알려 주는 고양이" />
<img src="ArtSource/Character/Neko/Neko_touch_head_preview.gif" height="140" alt="머리를 쓰다듬으면 좋아하는 고양이" />
<img src="ArtSource/Character/Neko/Neko_hang_preview.gif" height="140" alt="집어 들면 매달리는 고양이" />
<img src="ArtSource/Character/Neko/Neko_nod_off_preview.gif" height="140" alt="꾸벅꾸벅 조는 고양이" />

[English](#english) · [받기](#받기와-설치) · [기능](#할-수-있는-것) · [개인정보](#개인정보) · [소스에서-빌드](#소스에서-빌드)

</div>

---

## 할 수 있는 것

**🐾 바탕화면 고양이**
- 투명 창으로 바탕화면 위를 걷고, 졸고, 몸단장합니다. 누르면 반응하고 집어 들면 매달립니다.
- 한 번 누르면 오늘 다음 일정과 남은 할 일을, 머리를 두 번 누르거나 오른쪽 클릭하면 메뉴를 엽니다.
- 자리를 비우면 잠들고(기록은 남기지 않음), 퇴근 뒤와 쉬는 날에도 잡니다(업무 모드).

**📅 일정·할 일·메모**
- 일정과 알람(소리 고르기), 할 일(기한 알림, 끝낸 일은 그날 '하루' 탭에), 태그로 찾는 메모.
- 빠른 입력: 전역 단축키로 창을 열고 "내일 오후 3시 회의"처럼 적으면 일정이 됩니다(날짜 해석은 한국어).
- 집중 타이머, 전체 찾기, .ics 파일로 일정 보내기·받기.
- AI 할 일 정리(선택): 적어 둔 글을 할 일로 나눠 줍니다. 외부 AI(API 키) 또는 PC 에 설치된 Claude Code 를 씁니다.

**💬 메신저 알림 모으기**
- Windows 알림 센터에 들어오는 Slack·Teams·Discord·Telegram·LINE·WhatsApp·카카오워크·NAVER WORKS·잔디·Claude 알림을 모아 보여 줍니다.
- 자체 팝업을 쓰는 PC 카카오톡·LINE 은 창 신호(작업 표시줄 깜빡임·팝업)로 '새 메시지'를 알아챕니다.
- 안 읽은 알림이 있는 메신저를 고양이 머리 위에 아이콘과 개수로 띄웁니다. 아이콘은 PC 에 설치된 앱에서 읽어 옵니다.
- 대화방·보낸 사람 단위로 무시하기, 앱별로 끄기. 쓴 적 없는 메신저는 설정에 나오지 않습니다.

**🔒 그 밖에**
- 비밀 모드: 비밀번호로 앱 데이터와 백업을 암호화합니다. 토큰·키는 Windows DPAPI 로 한 번 더 감쌉니다.
- 백업과 되돌리기, 밝게·어둡게 테마, UI·글자 크기, 14개 언어.
- 구글 캘린더 올리기·기기 간 동기화(선택, [아래](#구글-연동-선택) 참고), 안드로이드 앱(시험판).

## 받기와 설치

1. [Releases](https://github.com/Cocoa-Double/Desktop-Schedule-Management/releases/latest)에서 `NekoSchedule-v버전-win64.zip` 을 받습니다.
2. 원하는 곳에 압축을 풀고 `Neko Schedule` 폴더의 **`Neko Schedule.exe`** 를 실행합니다. 설치 과정은 없습니다.
3. 처음 실행하면 Windows SmartScreen 이 "Windows의 PC 보호" 창을 띄울 수 있습니다. 코드 서명을 하지 않은 개인 프로젝트라서 그렇습니다. **추가 정보 → 실행**을 누르면 됩니다. 걱정되면 릴리즈의 `SHA256SUMS.txt` 와 받은 파일의 해시(`Get-FileHash 파일 -Algorithm SHA256`)를 비교해 보세요.

- **필요한 것**: Windows 10/11 64비트.
- **업데이트**: 앱을 끄고 새 zip 을 같은 자리에 덮어 풉니다. 일정·설정은 따로 저장돼 그대로 남습니다.
- **지우기**: 설정에서 '시작 시 실행'을 끄고 앱 폴더를 지웁니다. 데이터까지 지우려면 `%USERPROFILE%\AppData\LocalLow\Cocoa\Neko Schedule` 도 지웁니다.

### 메신저 알림이 안 올 때

- 메신저의 Windows 알림(배너)이 켜져 있어야 합니다. Windows 설정 › 시스템 › 알림에서 그 메신저를 켜 주세요.
- 알림 탭의 **[알림이 안 와요?]** 를 누르면 무엇이 막혔는지 알려 줍니다.
- 메신저가 업데이트돼 안 잡히면 [메신저 알림 문서](docs/MESSENGER_SIGNALS.md)를 봐 주세요.

## 개인정보

회사 PC 에 켜 둘 앱이라, 근태·업무 평가 자료처럼 읽힐 수 있는 것은 만들지 않는다는 원칙을 지킵니다.

- **사용 기록을 남기지 않습니다.** 입력 시간, 자리 비움, 보고 있던 창, 집중 시간 같은 것을 저장하지 않습니다.
- **메신저 알림 내용은 저장하지 않습니다.** Windows 알림 센터에서 읽기만 합니다. 설정에 남는 것은 '이 대화 무시'로 고른 보낸 사람·대화방 이름과, 본 적 있는 메신저 이름뿐입니다.
- **서버가 없습니다.** 일정·할 일·메모는 이 PC 에만 저장됩니다. 글이 PC 밖으로 나가는 것은 AI 정리에서 외부 AI 를 골랐을 때와, 구글 캘린더·드라이브 연동을 켰을 때(본인 구글 계정)뿐입니다.

## 구글 연동 (선택)

구글 캘린더 올리기와 기기 간 동기화는 **본인이 만든 Google Cloud OAuth 클라이언트**로 동작합니다. 개발자 서버나 공용 클라이언트가 없기 때문입니다.
처음 한 번 Google Cloud 콘솔에서 내 클라이언트를 만들고(10분쯤), 받은 JSON 을 **설정 › 데이터·보안 › 구글 연결 › [파일 고르기]** 로 넣으면 켜집니다. 휴대폰에는 같은 화면의 **QR** 을 카메라로 찍어 넘깁니다. 절차는 [구글 연동 켜기](docs/GOOGLE_SETUP.md)에 그림 없이도 따라 할 수 있게 적어 두었습니다.
쓰지 않아도 나머지 기능은 모두 됩니다.

## 안드로이드 앱 (시험판)

같은 프로젝트에서 일정 보기·할 일·메모용 안드로이드 앱을 함께 만듭니다. 구글 드라이브로 PC 와 일정을 주고받습니다.
아직 시험 단계입니다. 동기화하려면 PC 에서 만든 내 구글 클라이언트 ID 를 PC 설정의 QR 로 휴대폰에 넘깁니다([구글 연동 켜기](docs/GOOGLE_SETUP.md) 4단계). 파일 이름에 `-debug` 가 붙은 APK 는 디버그 키 서명이라 다음 버전이 덮어 설치되지 않을 수 있습니다. 직접 빌드는 [모바일 설정](docs/MOBILE_SETUP.md).

## 소스에서 빌드

- **Unity 6000.3.19f1** (Windows Build Support, 안드로이드는 Android Build Support).
- 이 저장소를 받아 Unity Hub 에서 엽니다. 패키지(`com.cocoa.lib`, UniTask)는 git 에서 자동으로 받습니다.
- `Tools > Neko Schedule > PC·안드로이드 모두 빌드` → 결과는 `Builds/` (저장소에 올리지 않음).
- 릴리즈 묶기와 배포 순서는 [docs/RELEASE.md](docs/RELEASE.md).

개발 문서: [구조](docs/ARCHITECTURE.md) · [구글 연동](docs/GOOGLE_SETUP.md) · [릴리즈 순서](docs/RELEASE.md) · [코드 가이드](docs/CODE_GUIDE.md) · [UI 가이드](docs/UI_GUIDE.md) · [메신저 알림](docs/MESSENGER_SIGNALS.md) · [모바일 설정](docs/MOBILE_SETUP.md) · [바뀐 것](CHANGELOG.md)

## 라이선스

코드는 [MIT License](LICENSE)입니다. 글꼴(Pretendard, SIL OFL 1.1)·라이브러리 고지와 그림·소리 출처는 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)에 있습니다.
메신저 이름·아이콘은 각 회사의 상표이며 이 앱은 그 회사들과 관계가 없습니다. 저장소에는 메신저 로고 파일이 없고, 아이콘은 사용자 PC 에 설치된 앱에서 읽어 화면에만 보입니다.

---

## English

**Neko Schedule** is a Windows desktop app: a pixel cat lives on your desktop and keeps track of your events, to-dos and messenger notifications.

- **Desktop cat**: walks, dozes and reacts to clicks on a transparent window. Click once for your next event and open to-dos.
- **Events, to-dos and notes**: alarms, due reminders, tagged notes, a focus timer, quick entry with a global hotkey, .ics import/export, optional AI to-do tidying.
- **Messenger notifications**: collects Slack, Teams, Discord, Telegram, LINE, WhatsApp, KakaoWork, NAVER WORKS, JANDI and Claude notifications from the Windows notification center, and detects KakaoTalk/LINE pop-ups. Apps with unread notifications float above the cat's head with their installed app icon and count. Ignore a chat or mute an app.
- **Privacy**: no usage history (input times, open windows, focus time) is recorded, notification contents are never stored, and there is no server. Optional Google Calendar/Drive features use your own OAuth client.
- **Install**: download `NekoSchedule-v<version>-win64.zip` from [Releases](https://github.com/Cocoa-Double/Desktop-Schedule-Management/releases/latest), unzip, run `Neko Schedule.exe` (Windows 10/11 64-bit). The build is not code-signed, so SmartScreen may warn: choose *More info → Run anyway*.
- **Languages**: 14 (Korean, English, Japanese, Chinese (Simplified, Traditional), Spanish, French, German, Italian, Portuguese, Russian, Vietnamese, Thai, Indonesian).
- **License**: MIT. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for the font and library notices. Messenger names and icons belong to their owners; no logo files are shipped.
