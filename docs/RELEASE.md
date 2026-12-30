# 릴리즈 배포 순서(하네스)

GitHub Releases 로 배포할 때 이 순서를 따른다. 버전은 [유의적 버전](https://semver.org/lang/ko/)(`주.부.수`)으로 붙인다: 저장 파일을 못 읽게 되는 변경은 주, 기능 추가는 부, 고침만 있으면 수.

## 1. 준비

1. `CHANGELOG.md` 맨 위 `## [Unreleased]` 를 `## [버전] - 날짜` 로 바꾸고, 그 사이 바뀐 것을 사용자 눈으로 적는다(코드 이름 말고 화면에서 보이는 것).
2. Unity **Edit › Project Settings › Player › Version** 을 그 버전으로(`1.0.0` 처럼 세 자리). ProjectSettings 가 바뀌므로 함께 커밋한다.
3. 저장소에 비밀이 없는지 본다: `google_client.json`, `Assets/Resources/google_mobile.json`, `*.keystore`, `*.jks`, `keystore.properties` 는 `.gitignore` 에 있다. `git status` 에 보이면 안 된다.
4. **공개 APK 에는 내 구글 클라이언트를 넣지 않는다**: `Assets/Resources/google_mobile.json` 을 잠시 다른 곳으로 옮기고 빌드한다. 넣고 빌드하면 받은 사람도 내 구글 프로젝트로 로그인하게 된다(100명 제한, 내 프로젝트 할당량). 공개 APK 사용자는 자기 클라이언트를 만들어 PC 의 QR 로 넘긴다(GOOGLE_SETUP.md). 묶기 메뉴가 이 파일을 보면 APK 를 뺄지 묻는다.
5. EditMode 테스트(Window › General › Test Runner)를 모두 통과시킨다.

### 안드로이드 릴리즈 서명 키(처음 한 번)

디버그 키 APK 는 PC 마다 키가 달라 업데이트가 덮어 설치되지 않는다. 공개 APK 는 릴리즈 키로 서명한다.

1. 키 저장소를 **저장소 밖**에 만든다(JDK 의 keytool, Unity 의 OpenJDK 에도 있음).
   ```powershell
   & "C:\Program Files\Unity\Hub\Editor\6000.3.19f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe" -genkeypair -v -keystore "D:\Personal Project\keys\neko-release.keystore" -alias neko -keyalg RSA -keysize 2048 -validity 10000
   ```
2. 저장소 맨 위에 `keystore.properties` 를 만든다(`.gitignore` 에 있음).
   ```properties
   storeFile=../keys/neko-release.keystore
   storePassword=…
   keyAlias=neko
   keyPassword=…
   ```
3. 키 저장소와 비밀번호는 따로 백업한다. 잃어버리면 같은 앱으로 업데이트할 수 없다.

빌드 메뉴가 안드로이드를 빌드하는 동안만 이 값을 Player Settings 에 넣고 끝나면 되돌린다(`ReleaseKeystore`, ProjectSettings 에 남지 않음). 콘솔에 "릴리즈 키(neko)로 서명한다"가 보이면 된 것이다.

## 2. 빌드와 묶기

1. **Tools › Neko Schedule › PC·안드로이드 모두 빌드** (안드로이드를 안 낼 거면 PC 만 빌드해도 된다).
2. **Tools › Neko Schedule › 릴리즈 묶기 (zip)** → `Builds/Release/` 에
   - `NekoSchedule-v버전-win64.zip` — 압축을 풀면 `Neko Schedule/` 폴더. 배포하면 안 되는 폴더(`*_DoNotShip`, `*_ButDontShipItWithYourGame`)·`.pdb` 는 빠지고 `LICENSE`·`THIRD_PARTY_NOTICES.md`·`README.md` 가 들어간다.
   - `NekoSchedule-v버전-android(-debug).apk` — APK 가 있을 때. 마지막 안드로이드 빌드가 디버그 키 서명이었으면 이름에 `-debug`.
   - `SHA256SUMS.txt`
3. **글꼴 라이선스**: Pretendard(OFL 1.1)를 함께 배포하므로 `THIRD_PARTY_NOTICES.md`(OFL 전문)를 빼면 안 된다. 묶기 메뉴는 이 파일이 없으면 멈춘다.

## 3. 직접 확인(깨끗한 상태에서)

zip 을 새 폴더에 풀고:
- 실행 → 고양이가 뜨고, 처음 안내가 나온다.
- 일정 하나 만들고 1~2분 뒤 알람 → 말풍선·소리.
- 메신저 알림 하나 받기 → 머리 위 아이콘과 개수, 알림 탭.
- 설정 › 소리·알람 › 메신저 알림에 받은 메신저 줄만 보이는지.
- 끄고 다시 켜서 일정이 남아 있는지.
- 작업 관리자에서 메모리가 계속 늘지 않는지(몇 분 켜 두기).

## 4. 태그와 릴리즈

```powershell
cd "D:\Personal Project\Desktop-Schedule-Management"
git tag -a v1.0.0 -m "Neko Schedule v1.0.0"
git push origin v1.0.0
gh release create v1.0.0 Builds/Release/NekoSchedule-v1.0.0-win64.zip Builds/Release/SHA256SUMS.txt --title "Neko Schedule v1.0.0" --notes-file docs/release-notes/v1.0.0.md
```

- APK 를 함께 올리려면 파일을 더한다. 디버그 서명이면 릴리즈 노트에 '시험판·디버그 서명'을 밝힌다(`--prerelease` 를 붙인 별도 릴리즈로 내도 된다). 노트에 "휴대폰 동기화는 PC 설정의 QR 로 내 구글 클라이언트를 넘겨야 한다(GOOGLE_SETUP.md 4단계)"를 둔다.
- 릴리즈 노트는 `docs/release-notes/v버전.md` 로 남긴다(CHANGELOG 의 그 버전 부분 + 설치 안내).
- 코드 서명을 하지 않았으므로 SmartScreen 경고가 난다는 안내를 노트에 둔다.

## 5. 지킬 것

- 메신저 로고·아이콘 파일을 저장소·zip 에 넣지 않는다(아이콘은 실행 중에 설치된 앱에서 읽음, THIRD_PARTY_NOTICES).
- 새 글꼴·라이브러리·그림·소리를 더하면 `THIRD_PARTY_NOTICES.md` 에 라이선스를 더한다. 녹음이나 남의 소리 파일은 라이선스를 확인하고 넣는다(GPL 녹음은 쓰지 않기로 함).
- 빌드에 OAuth 비밀·서버 키를 넣지 않는다(CLAUDE.md).
