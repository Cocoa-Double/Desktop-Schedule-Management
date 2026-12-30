# Neko Schedule 코드 가이드(하네스)

코드를 고치거나 더하기 전에 **매번** 이 문서를 먼저 읽는다. 대화가 압축된 뒤에도 같은 구조·같은 도우미로 작업하기 위한 기준이다.
UI 모양(색 토큰, 설정 화면 구조, 모바일 크기)은 `docs/UI_GUIDE.md`, 메신저 알림(Windows 알림·카카오톡 같은 자체 알림 메신저의 창 신호, 메신저 업데이트 대응)은 `docs/MESSENGER_SIGNALS.md`, 기능별 결정은 `docs/ARCHITECTURE.md` 를 따른다.

## 0. 작업 순서

1. 이 문서 → (화면이면) `UI_GUIDE.md`(특히 6장 글 길이·배치 사양) → 고칠 파일을 **새로 읽는다**(압축 전 기억의 코드로 고치지 않는다).
2. 만들려는 기능이 아래 2장 도우미에 있는지 먼저 찾는다. 있으면 그것을 쓴다. 비슷한 코드를 복사하지 않는다.
3. 같은 일을 두 곳 이상에서 하게 되면 3장 규칙에 맞는 어셈블리에 도우미를 만들고, **이 문서 2장에 적는다**.
4. 끝나면 5장의 점검(컴파일, 중복, 죽은 코드)을 돌린다.

## 1. 어셈블리 지도와 코드 둘 곳

| 어셈블리 | 폴더 | 플랫폼 | 참조 | 둘 것 |
|---|---|---|---|---|
| DesktopSchedule.Core | Scripts/Core | 모두 | 없음(UnityEngine 도 안 씀) | 규칙·데이터 모델·글 만들기. 데스크톱과 모바일이 같은 결과를 내야 하는 것 |
| DesktopSchedule.Shared | Scripts/Shared | 모두 | Core, CocoaLib, CocoaLib.Localization, Unity.Localization, UniTask | UnityEngine 타입이 필요한데 데스크톱·모바일이 같이 쓰는 것(문자열 공급자, 색·글꼴) |
| DesktopSchedule.Data | Scripts/Data | 모두 | Core, CocoaLib(.Network), UniTask | 저장소(JSON), 구글·드라이브·AI 통신, 암호화 |
| DesktopSchedule.Character | Scripts/Character | 모두 | Core, CocoaLib, InputSystem | 캐릭터 애니메이션·몸 영역 |
| DesktopSchedule.Platform.Windows | Scripts/Platform.Windows | Windows·에디터 | Core | P/Invoke, 레지스트리, 알림 DB. 본문은 `#if UNITY_STANDALONE_WIN && !UNITY_EDITOR` |
| DesktopSchedule.UI | Scripts/UI | Windows·에디터 | Core, Shared, CocoaLib.Desktop | 데스크톱 IMGUI 화면 |
| DesktopSchedule.App | Scripts/App | Windows·에디터 | 위 전부 | 데스크톱 조립·컨트롤러(MonoBehaviour) |
| DesktopSchedule.Mobile.UI | Scripts/Mobile.UI | Android·iOS·에디터 | Core, Shared, UnityEngine.UI | 모바일 UGUI 화면(코드로 만듦) |
| DesktopSchedule.Mobile | Scripts/Mobile | Android·iOS·에디터 | Core, Shared, Data, Mobile.UI | 모바일 조립, 알림, 위젯·안드로이드 호출 |
| DesktopSchedule.Editor | Scripts/Editor | 에디터 | Core, Unity.Localization.Editor | 빌드 메뉴, 문자열 동기화, 매니페스트 |

- 데스크톱 UI 와 모바일 UI 가 같은 **글**을 만들면 Core 로(예: `ScheduleText`, `DurationText`). 같은 **Unity 동작**이면 Shared 로.
- 씬에 붙은 MonoBehaviour(예: `AppLocalization`, `*HitTester`, `SecretGate`, `CharacterMenuPresenter`)는 코드에서 안 불려도 쓰이는 것이다. 클래스 이름·파일 이름을 바꾸지 않는다(씬 참조가 끊김). 공통 부분은 부모 클래스로 뺀다.
- 새 asmdef 를 만들면 참조하는 쪽 asmdef 의 references 에 이름을 더하고, 폴더·asmdef 의 .meta 도 만든다.

## 2. 공통 도우미 목록(새로 쓰기 전에 여기서 찾는다)

### 2.1 Core (데스크톱·모바일 공통, UnityEngine 없음)

| 이름 | 파일 | 쓰임 |
|---|---|---|
| `Texts.Get/Format/FormatDate` | Core/Common/Texts.cs | 모든 화면 글. 키는 Assets/Localization/UI.csv. 글을 캐시하면 `Texts.Version` 으로 무효화 |
| `DateTimeInput` | Core/Common/DateTimeInput.cs | 날짜·시각 입력 해석(TryParseDate/Time), FormatDate/FormatTime |
| `DurationText.FormatRemaining(span, isUsingDays)` | Core/Common/DurationText.cs | 남은 시간 'n분', 'n시간 m분'(isUsingDays 면 하루 넘으면 'n일') |
| `DurationText.FormatLead(minutes)` / `FormatHoursMinutes(minutes)` | 〃 | 알람 미리 울림 간격, 분 → 시간·분 |
| `ScheduleText.TitleOf(entry)` / `TitleOr(title)` | Core/Schedule/ScheduleText.cs | 빈 제목이면 '제목 없음'. `string.IsNullOrEmpty(x.Title) ? Texts.Get("schedule.untitled") : x.Title` 를 새로 쓰지 않는다 |
| `ScheduleText.FormatDDay(date, today)` | 〃 | 'D-Day', 'D-3', 'D+2' |
| `ScheduleText.FormatWhen(label, occurrence)` | 〃 | 하루 목록 시각 글('15:00', '종일', '~ 12:00', '20:00 ~'). label 은 `DayAgenda.TimeLabelOf` |
| `ScheduleText.FormatAlarmMoment(alarmAt, now)` | 〃 | '12월 28일 (월) 08:50에 울려요 · 11시간 뒤' |
| `ScheduleText.ToOpenableUrl(text)` | 〃 | 링크 칸 글 → 열 수 있는 주소(아니면 null) |
| `DayAgenda` | Core/Schedule/DayAgenda.cs | 하루 화면 내용(일정·할 일·한 일) 모으기 |
| `MiniJson.Parse/Get/Quote/AppendQuoted` | Core/Common/MiniJson.cs | JSON 읽기·쓰기. 문자열 이스케이프는 `AppendQuoted` 하나만 쓴다 |
| `OAuthRedirectQuery.TryParse(url, out code, out state, out error)` | Core/Google/OAuthRedirectQuery.cs | OAuth 리디렉트 주소의 code/state/error 읽기(PC 루프백·폰 딥링크 공통) |
| `GoogleClientSetup` | Core/Google/GoogleClientSetup.cs | 구글 클라이언트 ID 검사·찾기(`ExtractClientId`: ID·JSON·글), 앱 스킴(`AppScheme`)·응답 주소(`RedirectUriFor`, `IsRedirect`), 뒤집은 스킴, QR 설정 링크(`BuildSetupLink`/`TryParseSetupLink`). 스킴 규칙을 따로 쓰지 않는다 |
| `GoogleClientSecrets.TryParse/TryPeek` · `GoogleSignIn.Forget` | Data/Google | 데스크톱 클라이언트 JSON 검사(installed 유형만), 조용히 읽기(로그 없음, 설정 화면용), 저장한 로그인 지우기(CocoaLib.Network 를 참조하지 않는 App·Mobile 용) |
| `GoogleConnectionSettings` | App | 설정 › 구글 연결 줄의 동작(파일 고르기, 휴대폰 클라이언트 ID, QR, 복사). 클라이언트가 바뀌면 `AppBootstrap.ResetGoogleClient` |
| `QrTexture.Create(text)` | App | QR 텍스처(점 필터, 위아래 맞춤). 라이브러리는 App/ThirdParty/QrCodeGenerator(MIT, THIRD_PARTY_NOTICES) |
| `WindowsFileDialog.TryOpen(title, filter, out path)` | Platform.Windows | Windows 파일 열기 창(comdlg32). Windows 밖에서는 `IsAvailable` false |
| `SettingsPage.Picture(label, desc, getTexture, size)` | UI/Settings | 설정에 그림 한 장(QR 등)을 보이는 줄 |
| `ReleaseKeystore` | Editor | 안드로이드 빌드 동안만 keystore.properties 의 릴리즈 키를 넣고 되돌림. 마지막 APK 서명 여부(`WasLastApkSigned`) |
| `SyncEntries` | Core/Sync/SyncEntries.cs | Book(일정·할 일·메모) 목록 공통 처리: Prepare(널 정리·90일 지난 지운 표시 정리·SyncId 채우기·NextId), IndexOf, ClaimId, Store, RemoveAt/AddTombstone, ApplySync. `SyncApply.Access<T>` 에 `SetSyncId` 를 꼭 넣는다. 새 Book 도 이것을 쓴다 |
| `NotificationIgnoreList` | Core/Notification | 무시할 알림(앱 키 + 제목). 알림을 '무시'로 거를 때는 이것만 쓴다(IsIgnored). 저장은 설정(AppSettings.NotifyIgnoreRules) |
| `HeadBadgeLayout` / `NotificationHeadBadgesView` | Core/Notification, UI/Bubble | 머리 위 알림 동그라미의 개수 모으기·호 배치(순수 계산)와 그리기. 동그라미 수·간격을 바꿀 때는 Core 쪽과 테스트를 같이 |
| `UiAppIcons` / `AppIconCache` / `WindowsAppIcons` | UI/Theme, App, Platform.Windows | 메신저 아이콘. 그릴 때는 `UiAppIcons.Draw/Layout/Get` 만 쓴다(없으면 글자 배지). 로고 파일을 저장소에 넣지 않고 설치된 앱에서 받는다 |
| `NotificationController.IsAppSeen` | App | 본 메신저만 설정 줄을 보일 때(`SettingsPage.When`). 실행 파일 이름은 `NotificationApps.ProcessNames` |
| `UiBadge.DrawRound` | UI/Theme | 동그라미·알약 배지(Surface 테두리). 바탕화면 위에 떠 있는 배지는 이것으로 |
| `MessengerSignalRules` / `WindowSignalTracker` | Core/Notification | 자체 알림 메신저의 창 신호 → 메신저, Windows 알림과 합치기. 규칙 고치는 법은 docs/MESSENGER_SIGNALS.md |
| `LanguageNames.GetNativeName(code)` | Core/Common/LanguageNames.cs | 언어 고르기 목록 이름 |

### 2.2 Shared (UnityEngine 필요, 데스크톱·모바일 공통)

| 이름 | 파일 | 쓰임 |
|---|---|---|
| `LocalizationSource` (abstract MonoBehaviour) | Shared/Localization/LocalizationSource.cs | Localizer 시작 + Core Texts 연결. 데스크톱 `AppLocalization`, 모바일 `MobileLocalization` 이 이어받고 `FailureHint` 만 다르다 |
| `OsFonts.Get(code, size, primary, fallback)` | Shared/Graphics/OsFonts.cs | 언어별 OS 글꼴 만들기·캐시(`UiTheme.GetFont`, `MobileTheme` 이 씀) |
| `ColorRgb.From(0xRRGGBB)` | Shared/Graphics/ColorRgb.cs | 정수 → Color. 테마 팔레트와 `MobileUi.FromRgb` 가 씀 |

### 2.3 Data

| 이름 | 파일 | 쓰임 |
|---|---|---|
| `JsonRepositoryBase<TData>` | Data/JsonRepositoryBase.cs | SaveManager 로 저장하는 Book 저장소의 부모. 하위는 BookData/BookCount/LoadBook(필요하면 PrepareReplace)만 구현. 바꾸는 메서드는 `if (RejectIfReadOnly()) return ...;` 로 시작. LoadStatus/IsReadOnly/Changed/Reload/Export/Replace 는 상속 |
| `ProtectedStringStore` (internal) | Data/ProtectedStringStore.cs | 작은 비밀 글(토큰·키·비밀번호) 파일. 값은 운영체제 보호(`SecretProtection.Current`: Windows `DpapiSecretProtector`, 안드로이드 `AndroidKeystoreProtector`)로 감싼다. 바깥 키(appSecret + 사용자·PC 이름)는 공개 저장소라 비밀이 아니다. `new ProtectedStringStore(folder, appSecret)`. **이미 쓰는 저장소의 folder·appSecret·키 이름은 절대 바꾸지 않는다**(읽지 못하게 됨) |

### 2.4 데스크톱 UI (IMGUI)

| 이름 | 파일 | 쓰임 |
|---|---|---|
| `UiStyles.Get(size)` | UI/Theme/UiStyles.cs | 모든 스타일. 새 GUIStyle 을 OnGUI 마다 만들지 않는다. `FormLabel`, `FormHeader`, `CreateFormText(source, wordWrap)`(탭의 스타일 캐시에서만) |
| `UiStyles.Generation` | 〃 | 스타일을 새로 만들 때마다 오름. GUIStyle 을 키로 다른 스타일을 캐시하면 이 값이 바뀔 때 비운다 |
| `UiTheme` | UI/Theme/UiTheme.cs | 색 토큰(밝게·어둡게). 글자는 AccentText, 채우기는 Accent |
| `UiControls` | UI/Theme/UiControls.cs | 버튼(소리 포함)·체크·스위치·슬라이더·드롭다운. `TempContent(text)`(바로 쓰고 버림), `TextWidth`, `TextHeight`. **OnGUI 에서 `new GUIContent` 를 쓰지 않는다** |
| `UiControls.WrappedLabel(text, style, width, minHeight)` / `WrappedButton(...)` | UI/Theme/UiControls.cs | 길이가 정해지지 않은 여러 줄 글·단추. 높이를 글에 맞춘다. 줄바꿈 스타일에 GUILayout.MinHeight 를 주지 않는다(UI_GUIDE 6장) |
| `UiControls.OneLine` / `FitWidth` / `TitleBar(…, titleRight)`, `UiFlowRow`, `UiStyles.FormSmallLabel` | UI/Theme | 글 길이 사양(UI_GUIDE 6장)용: 한 줄 칸의 사용자 글, 언어별 단추 폭, 넘치면 다음 줄로 가는 칩·단추 줄, 단추 옆 한 줄 작은 글 |
| `UiModalWindow` | UI/Theme/UiModalWindow.cs | 가운데 뜨는 작은 창(종료 확인, 트레이 안내, 비밀번호). Place → Begin → 내용 → End, Contains, Button |
| `UiScreen` | UI/Theme/UiScreen.cs | 화면 좌표 → GUI 좌표(ToGui), Contains, ClampToScreen, 창 위치 저장·읽기(LoadRect/SavePosition) |
| `ComponentHitTester<TView>` | UI/ComponentHitTester.cs | 같은 오브젝트의 창 하나에 대해 클릭을 받을지 답하는 HitTester 부모 |
| `WeekdayHeader` | UI/Dashboard/WeekdayHeader.cs | 달력 요일 이름 줄(언어·주 시작 요일), 날짜 숫자 글 캐시 |
| `RowTextCache` | UI/Dashboard/RowTextCache.cs | 목록 줄 글 캐시. 목록을 다시 읽을 때 올리는 `_listVersion` 과 글에 쓰는 모든 입력(시간에 따라 바뀌면 초 단위)을 키로 Validate |
| `UiTooltip`, `UiBadge`, `UiEnterKey`, `UiIme`, `UiScale`, `UiTextures` | UI/Theme | 툴팁, 배지, Enter 규칙, IME, UI 배율, 둥근 텍스처 |

### 2.5 모바일 UI (UGUI, 코드로 만듦)

| 이름 | 파일 | 쓰임 |
|---|---|---|
| `MobileScreen` (abstract) | Mobile.UI/MobileScreen.cs | 전체 화면 페이지 부모(Root·Panel 배경·Header). `CreateDateNavigation(...)` = [설정][◀] 제목 [▶][오늘] |
| `MobileSearchListScreen` | 〃 | 제목 + 검색 줄 + 목록(메모·검색 화면). Query, QueryChanged, ScrollToTop |
| `MobileEditScreen` (abstract) | Mobile.UI/MobileEditScreen.cs | 고치기 화면 부모: [◀]·제목, 목록, 아래 고정 단추 줄, 오류 띠, 저장 안 하고 나가기 확인. Open 처음과 끝에 BeginOpen/EndOpen, `Signature()` 로 바뀜 판단. CreateFooterButton/CreateSaveButton |
| `MobileDeleteGuard` | 〃 | 두 번 눌러야 지우기(4초 안). Press() 가 true 면 지운다 |
| `MobileUi` | Mobile.UI/MobileUi.cs | 만들기 함수 전부. 배치: `DockEdge`(위·아래 띠), `Place`(고정 크기), `AddRowLayout`/`AddColumnLayout`, `CreateEvenRow`(같은 너비 칸 줄), `CreateLabeledRow`(이름 열 + 내용), `CreateDropdownButton`, `CreateRemoveButton`, `SetFlexibleWidth`, `ResetScroll`, `HideLabel`, `CreateNekoFace`, `SetButtonColors`, `FromRgb`, `WarmGlyphs` |
| `MobileUi` 글 길이 도우미 | Mobile.UI/MobileUi.cs | `SetSingleLine`, `SetWrapped`, `SetMinHeight`, `FitHeightToContent`, `SetLabelFitted`, `SetHeaderTitle`, `MeasureWidth`, `PickFitting`, `MeasureLabelColumn`/`SetLabelWidth`(UI_GUIDE 6장) |
| `MobileRows` | Mobile.UI/MobileRows.cs | `RowPool<T>` + 줄 뷰(ScheduleRowView·TodoRowView·TextRowView·TwoLineRowView·EmptyStateView·NekoCardView). 목록은 지우고 새로 만들지 말고 RowPool 로 다시 쓴다. `ScheduleRowView.Bind(agenda, occurrence, today, onClick)` |
| `MobilePickers` | Mobile.UI/MobilePickers.cs | `MobileSheet`(아래에서 올라오는 판), Date/Time/Choice 고르기(`MobileChoicePicker.OpenKeys` 는 키를 받아 현지화), `MobileConfirmSheet` |
| `MobileTheme`, `MobileSkin` | Mobile.UI | 색 팔레트(`WeekdayColor` 포함), 둥근 스프라이트·아이콘(`MobileSkin.Icon`) |
| `MobileAndroid` | Mobile/MobileAndroid.cs | `#if UNITY_ANDROID && !UNITY_EDITOR`: GetActivity, CallStatic(javaClass, method, args) — 액티비티를 첫 인자로 넘기는 자바 정적 호출. 배열 하나를 넘길 때는 `new object[] { arr }` |

## 3. 중복을 없애는 규칙

- 같은 코드가 **두 번째**로 필요해지면 그때 도우미로 뺀다. 3줄짜리 우연한 모양 비슷함은 억지로 묶지 않는다(읽기 어려워짐).
- 둘 곳: 글·규칙 → Core / Unity 동작이 데스크톱·모바일 공통 → Shared / 한쪽 UI 안 → 그 UI 의 Theme(데스크톱 `UiControls`·`UiStyles`·`UiScreen`, 모바일 `MobileUi`·`MobileRows`).
- 화면 여러 개가 같은 틀(창, 고치기 화면, 검색 목록)이면 부모 클래스(`UiModalWindow`, `MobileEditScreen`, `MobileSearchListScreen`)를 쓴다.
- 데스크톱과 모바일이 같은 글을 보여야 하면 반드시 Core 도우미를 거친다(한쪽만 고쳐 글이 달라지는 일을 막는다).
- 도우미를 만들면 2장 표에 한 줄 더한다. 표에 없는 도우미는 다음 작업에서 다시 복사된다.

## 4. 죽은 코드 규칙

- 지우기 전에 `grep -rnw 이름 Assets` 로 Scripts·Tests·Plugins(자바의 UnitySendMessage 대상)·씬까지 확인한다.
- 남길 것: Unity 메시지(Awake, OnGUI …), `[MenuItem]`·`[ContextMenu]`·`[RuntimeInitializeOnLoadMethod]`, 직렬화 필드, JSON DTO 필드, 인터페이스 구현(`GoogleAuthProvider.GetAccessToken` 등), 테스트가 쓰는 공개 API, `#if` 안에서만 쓰는 필드(GlobalHotkey 등).
- 기능을 빼면 그 기능만 쓰던 메서드·필드·글 키·설정도 같이 뺀다. 주석 처리로 남기지 않는다(git 에 있다).

## 5. 성능 규칙

- 데스크톱 IMGUI: OnGUI 는 한 프레임에 여러 번 불린다. 그 안에서
  - `new GUIContent`, 바뀌지 않은 값의 문자열 합치기·Texts.Format, LINQ, 리스트 새로 만들기를 하지 않는다(`UiControls.TempContent`, `RowTextCache`, 필드에 캐시).
  - 데이터 다시 모으기(반복 일정 펼치기, 정렬)는 저장소 `Changed` 이벤트·날짜 바뀜·1초 주기 같은 때에만(`TodayTab` 참고).
  - 글 폭 재기(CalcSize)는 스타일이 바뀔 때만.
- 모바일 UGUI:
  - 목록은 `RowPool` 로 다시 쓰고, 단추·칸은 한 번 만들어 보이기·숨기기로 바꾼다(지우고 새로 만들지 않음).
  - 같은 값이면 text·color·alpha 를 다시 넣지 않는다(Canvas 다시 그리기).
  - 캐시 키는 문자열 대신 값 구조체(`MobileSkin.RoundedKey` 참고).
  - `OnDemandRendering`(가만히 있으면 프레임을 낮춤)을 깨는 매 프레임 작업을 넣지 않는다.
- Core: 매 프레임 불리는 질의는 버퍼를 재사용한다(NotificationInbox, DayAgenda, UpcomingSchedule 처럼).

## 6. 지킬 것(CLAUDE.md 요약)

- 사용자 활동 자동 기록 금지(입력·자리 비움·앱·집중 시간 기록과 통계). 할 일 완료 시각만 예외.
- 플랫폼 코드는 `#if` 나 어댑터 뒤로. Core·Data·Character·Shared 에 Windows 전용 API 금지.
- 개발자 서버 없음(동기화는 사용자 구글 드라이브 appDataFolder). 빌드에 OAuth 비밀·서버 키 금지.
- 암호화 연관 데이터·키 문자열·저장 폴더 이름은 바꾸지 않는다.

## 7. 점검 도구

- 중복 찾기: `python Tools/Audit/clones.py 6`(그대로 같은 6줄 이상), `python Tools/Audit/clones.py 8 -i`(이름만 바꾼 복사본). 2026-12 정리 뒤 6줄 이상 중복은 6군데(모양만 같은 필드 선언·작은 가드)만 남았다. 새로 늘지 않게 한다.
- 죽은 코드 후보: `python Tools/Audit/dead.py`(휴리스틱, 지우기 전 4장대로 확인).
- 테스트: Unity Test Runner 의 EditMode(Assets/Tests/EditMode). Core 를 고치면 돌린다.
