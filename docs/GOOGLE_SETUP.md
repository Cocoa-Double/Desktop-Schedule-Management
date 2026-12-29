# 구글 연동 켜기 (PC, 선택)

구글 캘린더 올리기와 기기 간 동기화는 **본인 Google Cloud 프로젝트의 OAuth 클라이언트**로 동작한다. 이 앱에는 개발자 서버도, 모두가 함께 쓰는 클라이언트도 없다(CLAUDE.md: 빌드에 OAuth 비밀을 넣지 않음).
쓰지 않으면 이 문서는 건너뛰어도 된다. 나머지 기능은 모두 된다.

## 1. Google Cloud 프로젝트 (한 번)

1. [Google Cloud 콘솔](https://console.cloud.google.com/)에서 프로젝트를 하나 만든다.
2. **API 및 서비스 › 라이브러리**에서 **Google Calendar API** 와 **Google Drive API** 를 사용 설정한다.
3. **OAuth 동의 화면**
   - 사용자 유형: 외부. 앱 이름은 아무거나(예: Neko Schedule).
   - **데이터 액세스(범위)** 에 아래를 더한다.
     - `https://www.googleapis.com/auth/calendar.events` — 구글 캘린더 올리기
     - `https://www.googleapis.com/auth/calendar.app.created` — 공유 캘린더(이 앱이 만든 캘린더만)
     - `https://www.googleapis.com/auth/drive.appdata` — 기기 간 동기화(드라이브 숨김 폴더, 내 드라이브 파일은 보지 않음)
   - **게시 상태는 '테스트'** 로 두고, **테스트 사용자**에 쓸 구글 계정을 넣는다(구글 검증을 받지 않으므로 테스트 사용자만 로그인할 수 있다).
4. **사용자 인증 정보 › 사용자 인증 정보 만들기 › OAuth 클라이언트 ID** → 애플리케이션 유형 **데스크톱 앱**.
5. 만든 클라이언트의 **JSON 다운로드**를 누른다. `{"installed":{"client_id":…, "client_secret":…}}` 모양의 파일이다.

## 2. 앱에 넣기

1. 받은 JSON 파일 이름을 `google_client.json` 으로 바꾼다.
2. 앱 데이터 폴더에 둔다: `%USERPROFILE%\AppData\LocalLow\Cocoa\Neko Schedule\google_client.json`
   (탐색기 주소 칸에 `%USERPROFILE%\AppData\LocalLow\Cocoa\Neko Schedule` 을 붙여 넣으면 바로 열린다.)
3. 앱을 다시 켜고 고양이 메뉴의 **구글 캘린더에 올리기**(또는 설정 › 데이터·보안 › 기기 간 동기화)를 누르면 로그인한다. 브라우저가 열리고, 테스트 앱이라는 경고가 나오면 **계속**을 누른다.

- 데스크톱 앱의 client_secret 은 구글도 비밀로 보지 않는 값이지만, 저장소·릴리즈에는 넣지 않는다(파일은 데이터 폴더에만).
- 로그인 토큰은 Windows DPAPI 로 감싸 저장한다. 비밀 모드를 초기화하면 함께 지워진다.

## 3. 휴대폰과 동기화하려면

휴대폰 앱은 같은 Cloud 프로젝트에 **iOS 유형** 클라이언트를 하나 더 만들어 빌드에 넣는다(비밀 키 없는 공개 클라이언트, PKCE). 순서는 [MOBILE_SETUP.md](MOBILE_SETUP.md).
릴리즈에 올라간 APK 는 작성자의 Cloud 프로젝트(테스트 모드)로 빌드돼 있어, 작성자가 테스트 사용자로 넣은 계정만 동기화할 수 있다.
