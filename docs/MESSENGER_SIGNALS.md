# 메신저 알림 받기(하네스)

메신저 알림을 고치거나, 메신저가 업데이트되어 알림이 안 잡힐 때 **먼저 이 문서를 읽는다**. 메신저마다 알리는 방식이 다르고, 업데이트로 바뀔 수 있다.

## 1. 두 가지 길

| 길 | 받는 것 | 코드 |
|---|---|---|
| Windows 알림(알림 센터) | 보낸 사람·내용까지 | `Platform.Windows/WpnDatabaseNotificationSource`(알림 DB 읽기) → `Core/Notification/NotificationAppResolver`(AUMID → 메신저) |
| 창 신호(자체 알림 메신저) | '새 메시지'만(내용은 알 수 없음) | `Platform.Windows/WindowSignalWatcher`(셸 훅·WinEvent) → `Core/Notification/MessengerSignalRules`(신호 → 메신저) → `Core/Notification/WindowSignalTracker`(합치기·중복 버리기) |

둘 다 `App/NotificationController` 가 `NotificationInbox` 에 넣는다.

- **창 신호 알림의 Id 는 음수다.** `NotificationInbox.SyncRead` 는 음수 Id 를 건드리지 않는다.
- **읽음 처리:** 그 메신저 창이 앞으로 오면(EVENT_SYSTEM_FOREGROUND) 그 메신저의 창 신호 알림이 읽음이 된다.
- **창 신호의 종류:**
  - **Flash:** 작업 표시줄 단추가 깜빡임(FlashWindowEx → `HSHELL_FLASH`).
  - **Popup:** 메신저 자체 알림 창이 새로 보임(EVENT_OBJECT_SHOW). 이렇게 보는 창은 최상위 창이면서 '항상 위'이고, 작업 표시줄에 안 보이는 도구 창이고, 주인 창이 없고, 작다(기본 640×360 이하).
- **합치기(WindowSignalTracker):**
  - 신호는 3초 붙잡는다.
  - 같은 메신저의 Windows 알림이 앞뒤 10초 안에 오면 버린다(두 길로 같은 메시지가 와도 하나만).
  - 같은 메신저 신호가 6초 안에 이어지면 하나로 친다.
- **에디터에서는 창 신호를 받지 않는다.** 도메인을 다시 읽을 때 훅 콜백이 사라지면 에디터가 멈출 수 있어서다. 확인은 Windows 빌드로 한다.

## 2. 메신저별 방식

| 메신저 | 기본 방식 | 창 신호 규칙(프로세스 / 신호) | 마지막 확인 |
|---|---|---|---|
| 슬랙 | Windows 알림 | - | 실제 동작 확인됨 |
| 카카오톡 | 자체 팝업 + 작업 표시줄 깜빡임(설정에 따라 Windows 알림) | `KakaoTalk.exe` / Flash, Popup | 2026-12 규칙 추가, 실제 기기 진단 기록 아직 없음 |
| 라인 | 자체 팝업 + 깜빡임(추정) | `LINE.exe` / Flash, Popup | 2026-12 추정, 확인 필요 |
| 카카오워크 | 깜빡임(추정) | `KakaoWork.exe` / Flash | 2026-12 추정, 확인 필요 |
| 팀즈, 디스코드, 텔레그램, 왓츠앱, 네이버웍스, 잔디 | Windows 알림 | - | AUMID 키워드만(NotificationAppResolver) |

메신저를 실제로 확인하면 '마지막 확인'을 날짜와 버전으로 고친다(예: `2027-01 카카오톡 4.2.1, 진단 기록으로 확인`).

## 3. 메신저가 업데이트되어 안 잡힐 때

1. **진단 기록 받기**
   - 알림 탭에서 [알림이 안 와요?]를 누른다. Windows 알림 진단 글과 함께 60초 동안 메신저 창 신호 기록이 시작된다. 기록은 규칙에 나오는 메신저 프로세스의 창만 남긴다.
   - 그 60초 안에 다른 사람에게 메시지를 하나 받는다. 이때 메신저 창은 내려 둔다. 창이 앞에 있으면 깜빡이지도, 팝업을 띄우지도 않는다.
   - 기록 파일: 데이터 폴더(`%USERPROFILE%\AppData\LocalLow\Cocoa\Neko Schedule`)의 `messenger_signals.txt`.
2. **기록 읽기**
   - 한 줄에 `시각, 신호(Flash/Show/Foreground), 프로세스, 클래스, 크기, 항상위, 도구창, 주인창` 이 적힌다.
   - **Flash 줄이 없으면:** 메신저가 깜빡이지 않는다. 메신저 설정의 '작업 표시줄 깜빡임'을 확인한다.
   - **Show 줄이 있는데 안 잡히면:** 그 줄의 크기·항상위·도구창·주인창을 1장의 Popup 조건과 비교한다.
     - 크기만 크면 규칙의 maxWidth·maxHeight 를 늘린다.
     - 다른 조건(도구창 아님 등)이 다르면 `MessengerSignalRules.TryMatch` 의 조건을 고쳐야 한다.
   - **프로세스 이름이 바뀌었으면:** 기록에 아무 줄도 없다. 작업 관리자 > 세부 정보에서 새 실행 파일 이름을 찾는다.
3. **빌드 없이 바로 고치기**
   - 데이터 폴더에 `messenger_signals.json` 을 두고 앱을 다시 켠다.
   - `replace` 가 false 면 파일 규칙을 기본 규칙 앞에 더하고, true 면 기본 규칙을 버린다.
   - 잘못된 줄은 건너뛰고, 진단 글과 로그에 알린다.

   ```json
   {
     "replace": false,
     "rules": [
       { "app": "kakaotalk", "process": "KakaoTalk.exe", "kind": "flash" },
       { "app": "kakaotalk", "process": "KakaoTalk.exe", "kind": "popup", "class": "EVA_", "maxWidth": 700, "maxHeight": 400 }
     ]
   }
   ```

   - `app` 은 `NotificationApps` 의 키(kakaotalk, line, kakaowork, telegram …)다.
   - `kind` 는 flash 또는 popup 이다.
   - `class` 는 창 클래스에 들어 있어야 할 글로, 비우면 아무 클래스나 된다.
4. **코드에 반영하기**
   - 확인한 규칙을 `MessengerSignalRules.Defaults` 에 넣는다. 주석에 날짜·버전을 적는다.
   - `Tests/EditMode/Notification/MessengerSignalTests` 에 그 경우를 더한다.
   - 이 문서 2장의 '마지막 확인'을 고친다.

## 3.5 실행 파일 이름(본 메신저·아이콘)

설정에서 메신저 줄은 그 메신저를 본 적이 있어야 보인다. 알림이 오기 전에도 알아보도록, 30초마다 `NotificationApps` 의 `ProcessNames`(실행 파일 이름, .exe 없이) 중 켜져 있는 것을 찾고 그 실행 파일에서 아이콘도 받는다.
메신저가 실행 파일 이름을 바꾸면(예: 새 Teams 는 `ms-teams`) 작업 관리자 > 세부 정보에서 이름을 보고 `ProcessNames` 에 더한다. 이름이 틀려도 알림이 한 번 오면 그때 본 것으로 되고, 아이콘은 알림의 앱 식별자로 받는다.

## 4. 새 메신저 더하기

1. `NotificationApp` 에 값을 **뒤에** 붙인다(저장된 숫자라 순서를 바꾸지 않는다).
2. `NotificationApps.Messengers` 에 키·배지 글자·색·실행 파일 이름(ProcessNames)을 더한다. 아이콘은 설치된 앱에서 받으므로 그림 파일은 넣지 않는다.
3. UI.csv 에 `notification.app.{키}`·`notification.short.{키}` 를 14개 언어로 더한다.
4. Windows 알림을 쓰는 메신저면 `NotificationAppResolver.CreateDefault` 에 AUMID 키워드를 넣는다. 짧은 이름은 RegisterToken 으로 넣는다.
5. 자체 알림을 쓰는 메신저면 3장의 방법으로 진단 기록을 받아 `MessengerSignalRules` 에 규칙을 넣는다.
6. 설정의 메신저 켜기/끄기는 `NotificationApps.All` 을 따라 저절로 나온다(그 메신저를 본 뒤에만 보임).

## 5. 지킬 것

- **기록하지 않는다.** 창 신호는 받는 그때 쓰고 버린다. 어느 앱이 앞에 있었는지, 언제 무엇을 했는지 저장하지 않는다(CLAUDE.md, ARCHITECTURE §0).
  - 진단 기록은 사용자가 눌렀을 때만, 60초 동안, 규칙에 나오는 메신저 프로세스의 클래스·크기·신호 종류만 남긴다.
  - 창 제목·내용은 읽지 않는다.
  - 실행 파일 이름 확인(3.5)은 켜져 있는지만 그 순간 보고, 본 메신저의 앱 키만 남긴다(언제·얼마나는 남기지 않음).
- **창 신호로는 내용을 알 수 없다.** 말풍선·목록에는 '새 메시지'만 보인다. 내용이 필요하면 메신저를 Windows 알림 방식으로 쓰게 안내한다(진단 글).
- **훅 콜백은 정적 메서드에 `[AOT.MonoPInvokeCallback]` 을 붙인다(IL2CPP).** 대리자는 정적 필드에 잡아 둔다(가비지 수집 방지).
- **창 신호 코드는 `#if UNITY_STANDALONE_WIN && !UNITY_EDITOR` 안에 둔다.**
