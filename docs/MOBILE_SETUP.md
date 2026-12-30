# 휴대폰 앱 설정·빌드·확인 순서

앱 이름은 Neko Schedule 이다(예전 이름 Desktop Schedule).

휴대폰 앱(23~25번)을 처음 폰에서 돌려 보기 위한 순서다. 구글 클라우드 설정은 한 번만 하면 되고, 그 뒤로는 빌드 메뉴 하나로 폰에 깐다. 지금은 안드로이드만 다룬다(아이폰은 애플 개발자 프로그램과 Xcode 설정이 따로 필요).

## 1. 구글 클라우드 (한 번)

구글 프로젝트·동의 화면·iOS 유형 클라이언트(번들 ID `personal.cocoa.nekoschedule`)는 [GOOGLE_SETUP.md](GOOGLE_SETUP.md) 1·2·4단계대로 만든다. 게시 상태는 꼭 **프로덕션**으로(테스트면 7일마다 로그인이 끊김).

클라이언트 ID 를 휴대폰에 넣는 길은 둘이다.

- **사용자 방식(공개 릴리즈)**: 빌드에는 아무것도 넣지 않는다. 휴대폰 앱이 PC 설정의 QR(설정 링크 `personal.cocoa.nekoschedule://setup?client_id=…`)이나 설정 › 데이터·보안 › 구글 클라이언트 칸에서 ID 를 받아 `persistentDataPath/google_mobile.json` 에 둔다. 로그인 응답은 번들 ID 스킴 `personal.cocoa.nekoschedule:/oauth2redirect` 로 받는다.
- **빌드에 넣기(개인·지인용)**: `Assets/Resources/google_mobile.json` 을 만든다. 저장소에 올라가지 않는다(`.gitignore`). 사용자가 넣은 ID 가 없을 때 이 값을 쓰고, 응답은 ID 를 뒤집은 스킴(`com.googleusercontent.apps.1234567890-abcdefg`)으로 받는다.

```json
{ "client_id": "1234567890-abcdefg.apps.googleusercontent.com" }
```

빌드할 때 `AndroidManifestPatcher` 가 번들 ID 스킴의 intent-filter 는 늘, 위 파일이 있으면 뒤집은 스킴도 매니페스트에 넣는다. 빌드 뒤 `MobileBuildMenu` 가 최종 매니페스트에 들어갔는지 확인한다.

## 2. 빌드하고 폰에 깔기

1. Unity Hub에서 이 Unity 버전(6000.3.19f1)에 **Android Build Support**(OpenJDK, Android SDK & NDK 포함)를 설치한다.
2. adb 로 깔 때만: 폰에서 **개발자 옵션 → USB 디버깅** 을 켜고 USB로 PC에 연결한다(폰에 뜨는 'USB 디버깅 허용'을 누름).
3. Unity 메뉴 **Tools > Neko Schedule > 모바일 > 빌드 설정 점검** 으로 고칠 것을 본다.
   - 제품 이름 `Neko Schedule`, 회사 이름 `Cocoa`, 안드로이드 패키지 이름 `personal.cocoa.neko_schedule`, 아이폰 번들 ID `personal.cocoa.nekoschedule` 로 맞춘다(에디터를 켤 때도 `ProjectIdentity` 가 맞춤). 이때 `ProjectSettings/ProjectSettings.asset` 이 바뀌므로 함께 커밋한다.
4. **모바일 > 안드로이드 빌드 (APK)** 를 누른다(PC 빌드도 함께 만들려면 **Tools > Neko Schedule > PC·안드로이드 모두 빌드**). 처음에는 빌드 대상을 안드로이드로 바꾸느라 오래 걸린다. 결과 APK는 `Builds/Android/` 에 남는다(저장소에 올라가지 않음). 폰에는 APK 를 옮겨 설치하거나 `adb install -r Builds/Android/DesktopSchedule.apk` 로 깐다.
5. 첫 실행에서 **알림 권한** 을 허용한다.

서명: 저장소 맨 위에 `keystore.properties` 가 있으면 그 릴리즈 키로, 없으면 Unity 디버그 키로 서명한다(만드는 법은 [RELEASE.md](RELEASE.md) 2단계). 다른 사람에게 나눠 준 뒤로는 업데이트도 같은 키로 서명해야 덮어 설치된다.

## 3. 확인할 것

PC에서 드라이브 동기화를 켜 두고, 동기화 비밀번호를 쓴다면 폰에도 같은 비밀번호를 넣는다.

- [ ] 앱 이름이 "Neko Schedule" 로 보인다.
- [ ] 하루 화면: 오늘 일정·할 일, ◀ ▶ 로 날짜 이동, 아래 빠른 입력("내일 3시 회의" → 일정 + 10분 전 알람, "보고서" → 할 일).
- [ ] 달력 탭, 할 일 탭(체크, 추가, 끝낸 것 하루 탭으로 옮기기).
- [ ] 설정 → [지금 동기화]: 브라우저로 구글 로그인 → 앱으로 돌아옴 → PC 일정이 들어옴. 폰에서 넣은 일정이 PC에 들어옴.
- [ ] 알림: 2~3분 뒤 일정(알람 0분)을 만들고 앱을 닫는다 → 그 시각에 울린다.
- [ ] 공유 스위치: 폰에서 일정의 공유를 켠다 → 동기화 뒤 PC가 공유 캘린더에 올린다(PC에서 공유 캘린더를 한 번 만들어 둔 상태).
- [ ] 일정 [보내기] → 공유 시트로 카톡 등에 .ics 를 보낸다. 받은 .ics 를 카톡에서 열어 이 앱을 고르면 일정에 들어온다(같은 일정이면 늘지 않고 고쳐짐).
- [ ] 메모장 탭(새 메모, #태그 검색, 고정, 삭제)과 찾기 탭(일정·할 일·메모를 한 번에).
- [ ] 홈 화면에 위젯을 놓는다 → 오늘 목록이 보이고, 누르면 앱이 열린다.
- [ ] 앱 아이콘을 길게 누른다 → 새 일정·새 할 일·새 메모 바로가기.

## 문제가 생기면

- **로그 보기**: 폰을 연결한 채 `adb logcat -s Unity NekoSchedule` (Android SDK의 platform-tools 에 adb 가 있다).
- **로그인 뒤 앱으로 돌아오지 않음, `redirect_uri` 오류**: iOS 클라이언트의 번들 ID 가 `personal.cocoa.nekoschedule` 와 정확히 같은지 본다. 빌드 콘솔에 "매니페스트에 앱 딥링크가 빠졌다" 오류가 있으면 빌드 캐시 문제다(메뉴가 한 번 다시 빌드함).
- **QR 을 찍어도 앱이 열리지 않음**: 휴대폰 기본 카메라나 구글 렌즈로 찍는다(일부 QR 앱은 앱 링크를 열지 않음). 안 되면 PC 의 [복사]로 ID 를 보내 휴대폰 설정에 붙여 넣는다.
- **'액세스 차단됨'·'앱이 확인되지 않음'**: 동의 화면의 테스트 사용자에 그 계정이 있는지, 프로덕션으로 게시했는지 본다. '확인되지 않은 앱'은 고급 › 이동으로 넘어간다(GOOGLE_SETUP.md 2-5).
- **알림이 안 옴**: 폰 설정에서 이 앱의 알림 권한과 '일정 알람' 채널이 켜져 있는지 본다. 배터리 절약 모드가 예약 알림을 늦추기도 한다.
- **위젯이 바뀌지 않음**: 위젯은 앱을 열거나 내릴 때 새 글을 받는다. 날짜만 바뀐 것은 30분 안에 넘어간다.
