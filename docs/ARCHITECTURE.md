# 아키텍처

앱 이름은 Neko Schedule(예전 Desktop Schedule). 화면·파일·폴더 이름은 Core `AppIdentity`, 제품·회사(`Cocoa`, 예전 `DefaultCompany`)·패키지 이름(안드로이드 `personal.cocoa.neko_schedule`, 아이폰 `personal.cocoa.nekoschedule`)은 에디터 `ProjectIdentity` 가 맞춘다. 예전 자리(DefaultCompany·Desktop-Schedule-Management)의 저장 폴더·문서 폴더·PlayerPrefs·자동 실행 값은 PC 앱이 처음 켜질 때 `App/LegacyDataMigration` 이 옮긴다. 코드 네임스페이스(`DesktopSchedule.*`), 암호화에 쓰는 문자열, .ics UID 앞부분(`desktop-schedule-`)은 바꾸지 않는다(바꾸면 저장된 파일을 못 열거나 보낸 일정을 못 알아봄).

캐릭터가 Windows 바탕화면 위에 떠서 일정·알람·안 읽은 알림(Slack, PC 카카오톡 등)을 알려주는 앱의 전체 구조. 같은 프로젝트에서 일정 보기·공유용 모바일 앱(안드로이드·아이폰, 캐릭터는 돌아다니지 않음)을 함께 빌드하고, PC와 휴대폰은 서버 없이 사용자 본인의 구글 드라이브로 일정을 주고받는다(2장 '모바일 연동'). 세부 결정은 만들면서 확정하고 이 문서를 갱신한다.

## 0. 설계 원칙

- **사용 행동은 자동으로 기록하지 않는다.** 키보드·마우스 입력 여부, 자리 비움, 앞에 띄운 앱·창 제목, 집중 시간처럼 "언제 무엇을 얼마나 했나" 를 앱이 스스로 날짜별로 남기는 기능은 만들지 않는다. 회사 PC 에서 쓸 때 근태·업무 평가 자료처럼 읽힐 수 있기 때문이다. 로컬 파일이라도 남기지 않는다.
  - 지금의 순간 판단은 괜찮다: 자리 비움 감지(`CharacterDirector`)는 캐릭터를 재우는 데만 쓰고 저장하지 않는다. 집중 타이머는 진행 중인 상태만 들고 기록을 남기지 않는다.
  - 새 기능이 이런 기록을 필요로 하면 기능을 바꾸거나 빼는 쪽으로 정한다(예: 집중 통계는 이 원칙 때문에 만들지 않기로 함).
- 사용자가 직접 쓴 것(일정·할 일·메모·설정)만 저장하고, 백업·내보내기도 그것만 다룬다.
  - 업무 모드(출퇴근 시간·휴식 시간대)는 사용자가 정한 시각만 보고 계산한다. 실제 출퇴근·휴식 여부를 감지하거나 남기지 않는다. 할 일의 완료 시각·메모는 사용자가 직접 남긴 할 일의 일부라 저장한다. 사용자가 고른 대로 끝낸 할 일은 지우지 않고 '하루' 탭에서 끝낸 날에 보인다(작업 내용을 돌아보는 용도, 사용자가 언제든 지울 수 있음). 그 위에 날짜별 완료 수·연속 기록·보고서 같은 통계는 만들지 않는다.
- 비밀 모드에서는 앱 데이터(SaveManager.Default 의 모든 키)와 백업 파일을 비밀번호에서 유도한 키로 암호화한다. 비밀번호와 키는 파일에 남기지 않고, 확인값(PBKDF2 결과의 해시)만 둔다.
- 외부 AI(할 일 정리)에는 사용자가 단추를 누를 때 입력 칸의 글만 보낸다. API 키는 따로 암호화해 두고 설정 파일·로그에 남기지 않는다.

## 1. 어셈블리 구성

```
ArtSource/                       Unity 가 가져가지 않는 원본 (PixelLab 원본, 시트 생성 스크립트)
└─ Character/Neko/
Assets/
├─ Art/
│  └─ Character/Neko/            부품 시트 (Neko_parts.png + .json → Neko_parts.asset), 타임라인 (Neko_timeline.asset)
├─ Localization/
│  ├─ UI.csv                     화면 글 원본 (key, ko, en, ja, zh-Hans, zh-Hant, es, fr, de, it, pt-BR, ru, vi, th, id)
│  └─ LocalizationSettings, Locales/, Tables/   UI.csv 에서 자동 생성 (손으로 고치지 않음)
├─ Scripts/
│  ├─ Core/              DesktopSchedule.Core              순수 C# (noEngineReferences)
│  ├─ Data/              DesktopSchedule.Data              일정·메모 저장소 (CocoaLib Save), 구글 캘린더 올리기·드라이브 동기화 (CocoaLib Network + UniTask)
│  ├─ Platform.Windows/  DesktopSchedule.Platform.Windows  자리 비움 감지, 전역 단축키, 창 앞으로 가져오기, 알림 수집 (wpndatabase)
│  ├─ Character/         DesktopSchedule.Character         캐릭터 상태·애니메이션
│  ├─ UI/                DesktopSchedule.UI                하늘색 테마, 우클릭 메뉴, 일정·메모·집중 창, 설정 창, 말풍선, 빠른 입력창 (IMGUI, PC 전용)
│  ├─ App/               DesktopSchedule.App               컴포지션 루트 (부트스트랩, 현지화·설정·소리 연결, PC 전용)
│  ├─ Mobile.UI/         DesktopSchedule.Mobile.UI         모바일 화면 (UGUI 를 코드로 생성, OS 글꼴, Safe Area)
│  ├─ Mobile/            DesktopSchedule.Mobile            모바일 컴포지션 루트 (부트, 현지화, 저장소 조립, 드라이브 동기화 실행, 로컬 알림 예약)
│  └─ Editor/            DesktopSchedule.Editor            UI.csv → String Table 동기화, 모바일 빌드 메뉴·점검, 안드로이드 매니페스트·위젯 리소스 넣기 (에디터 전용)
└─ Tests/
   └─ EditMode/          DesktopSchedule.Tests.EditMode    Core 단위 테스트
```

의존 방향 (화살표 = 참조):

```
App ──► Data ─────────────┐
 │  ──► Platform.Windows ─┤   (알림 수집 코드가 생기면 다시 참조)
 │  ──► Character ────────┼──► Core
 │  ──► UI ───────────────┘
 ├────► CocoaLib (Data, Character, UI도 필요 시 참조)
 ├────► CocoaLib.Desktop (바탕화면 창, UI도 히트 테스터 때문에 참조)
 └────► CocoaLib.Localization + Unity.Localization (문자열 조회)
Editor ──► Core, Unity.Localization.Editor
Tests.EditMode ──► Core

(계획) 모바일 연동
App ─────► Sync ──► Data ──► Core
Mobile ──► Data, Mobile.UI (뒤에 Sync, Character 그림·짧은 반응) ──► Core
Mobile.UI ──► Core
```

- **Core**는 아무것도 참조하지 않는다. 도메인 모델과 인터페이스(계약)만 둔다. UnityEngine도 참조하지 않으므로 EditMode 테스트로 전부 검증 가능하다.
- 바탕화면 창(투명, 항상 위, 클릭 통과, 끌기, 위치 기억, 트레이, 자동 실행)은 CocoaLib `Desktop` 모듈을 쓴다. 우리 쪽에는 창 제어 코드를 두지 않는다.
- **Character / UI / Data / Platform.Windows**는 서로 참조하지 않는다. 서로 알아야 할 일은 Core 모델 + CocoaLib `EventBus` 메시지로 주고받는다.
- **App**만 구현체를 알고 조립한다. 씬에 배치된 부트스트랩 하나가 모든 서비스를 생성·연결한다.
- 모든 asmdef는 `autoReferenced: false`. Assembly-CSharp에 코드를 두지 않는다.
- PC 전용 어셈블리(UI, App, Platform.Windows)는 asmdef 플랫폼을 Editor·WindowsStandalone64 로 제한하고, Mobile·Mobile.UI 는 Android·iOS·Editor 로 제한한다. Core·Data·Sync·Character 는 양쪽에서 쓰므로 Windows 전용 API 를 넣지 않는다.

## 2. 모듈별 책임

### Core
| 영역 | 타입 | 설명 |
|---|---|---|
| Common | `IClock`, `SystemClock` | 현재 시각 주입 (테스트에서 시간 고정) |
| Common | `DateTimeInput` | 입력 칸의 날짜·시각을 너그럽게 해석(내일, 12/24, 9, 930, 오후 3시) + 표시용 형식 |
| Common | `IUserActivity` | PC 전체 마지막 입력 뒤 지난 시간(자리 비움 감지 계약) |
| Common | `Texts`, `ITextSource` | 화면 글 조회(키 → 현재 언어 글, 없으면 키), `Format`(자리 표시 채우기), `FormatDate`(언어별 날짜 서식 키), 언어 바뀜 `Changed`·`Version`. 공급자는 App 이 넣는다 |
| Common | `CsvTable`, `DictionaryTextSource` | 문자열 원본 CSV 읽기(에디터 동기화·테스트 공용), 사전 공급자(테스트에서 한국어 열 사용) |
| Memo | `MemoEntry`, `MemoTags`, `MemoQuery` | 메모 모델(직접 단 태그 + 본문 #해시태그 = `AllTags`), 태그 정리·입력 해석·추출, 검색어 해석("회의 #업무" = 낱말과 태그 모두 만족) |
| Memo | `IMemoRepository`, `MemoBook`, `MemoSaveData` | 메모 저장소 계약, 메모리 목록(고정 먼저·최근 수정 순, 검색, 태그 집계), 저장 형식 |
| Quick | `QuickEntryParser`, `QuickEntry` | 빠른 입력 한 줄 해석. 날짜·시각(내일, 12월 24일, 다음주 월요일, 3시반, 오후 2시 30분 …)이 있으면 일정, 없으면 메모. 오전·오후 없는 1~6시는 오후로 짐작, 시각만 있고 지났으면 내일. 반복 낱말(매일·평일·매주·매월/매달·매년/해마다, "매월 25일")이 있으면 반복 일정(날짜가 없으면 오늘부터 종일). "할일"·"할 일"·"todo" 로 시작하면 할 일 |
| Memo | `MemoExporter` | 메모 목록을 마크다운(## 제목, 시각·태그·고정 한 줄, 본문, 구분선) 또는 텍스트로 한 파일 내용으로 만들기 |
| Todo | `TodoCalendar` | 기한 있는 안 끝낸 할 일을 달력 칸마다 세기·그날 목록 모으기 |
| Todo | `TodoEntry`, `ITodoRepository`, `TodoBook`, `TodoSaveData` | 날짜 없는 체크 목록(기한은 선택, 시각까지 정할 수 있음 `HasDueTime`). 안 끝낸 것 먼저(기한 빠른 순, 기한 없는 것 뒤), 끝낸 것은 최근 순. 끝낸 시각 기록, 끝낸 것 한 번에 지우기 |
| Common | `HotkeyBinding` | 전역 단축키 조합(Ctrl·Alt·Shift·Win + 가상 키). "Ctrl+Alt+Space" 글로 저장·읽기, F 키가 아니면 Ctrl·Alt·Win 중 하나 필요(IsUsable) |
| Search | `GlobalSearch`, `SearchHit` | 일정·할 일·메모 한 번에 찾기. 낱말 모두 포함(대소문자 무시), 일정은 제목·메모(다가오는 순 → 지난 것 최근 순, 반복은 다음 발생 날), 할 일은 글, 메모는 MemoQuery 규칙. 종류마다 30개, 찾은 곳 둘레 한 줄 미리보기 |
| Backup | `BackupData` | 백업 파일 형식(버전, 만든 시각, 일정·할 일·메모 저장 형식). 더 새 버전은 되돌리지 않는다 |
| Focus | `FocusTimer`, `FocusSettings`, `FocusPhase`, `FocusText` | 뽀모도로 타이머(집중 → 짧은 휴식, n회마다 긴 휴식, 일시정지·건너뛰기·중지, 오늘 횟수), 설정, 표시 글 |
| Notification | `NotificationItem`, `NotificationApp`, `INotificationSource` | 플랫폼과 무관한 알림 모델, 폴링 수집 계약 |
| Schedule | `ScheduleEntry`, `IScheduleRepository` | 일정 모델(수정 시각, 구글 일정 ID, 반복 규칙·반복 끝 날짜 포함), 저장소 계약(`Changed` 이벤트) |
| Schedule | `ScheduleRepeat`, `ScheduleRecurrence`, `ScheduleOccurrence` | 반복(없음·매일·평일·매주·매월·매년). 일정 하나를 기간 안의 발생으로 펼치기(`Expand`·`Collect`), 다음 발생 찾기. 매월 31일처럼 없는 날은 그 달을 건너뛴다(2/29 매년도 같음) |
| Schedule | `ScheduleBook`, `ScheduleSaveData` | 메모리 일정 목록(Id 발급, 시작 순 정렬, 반열린 구간 조회, 수정 시각, 구글 올림·삭제 대기 기록)과 저장 형식 |
| Interaction | `ContextMenuItem` | 우클릭 메뉴 항목 모델 (표시 글자, 선택 표시, 구분선, 실행할 일) |
| Notification | `NotificationInbox` | 중복 제거, 최신순 정렬, 앱별 안 읽은 수, 용량 제한(읽은 것부터 밀어냄), `SyncRead`(플랫폼에서 사라진 알림 = 읽음) |
| Notification | `ToastPayload` | 토스트 XML 에서 제목(첫 text)·본문(나머지 text, attribution·actions 제외), FILETIME → 이 PC 시각 |
| Notification | `NotificationAppResolver` | 원본 앱 식별자(AUMID 등) 키워드 포함 검사로 `NotificationApp` 분류 |
| Notification | `NotificationIgnoreList` | 사용자가 고른 무시할 알림(앱 키 + 제목). 맞으면 읽음으로 넣어 알리지 않음. 제목 없는 알림은 무시 불가 |
| Notification | `HeadBadgeLayout` | 머리 위 동그라미: 안 읽은 앱별 개수(목록 순서, 기타 묶음, 넘치면 '+n'), 호를 따라 가운데 기준 대칭 배치 |
| Schedule | `IAlarmSounds`, `AlarmSounds` | 알람 소리 목록·이름·미리 듣기 계약(App 의 `AppAudio` 가 구현, 일정 편집이 씀). 특별한 값 Default("")·None("none"), 선택지 순환 |
| Schedule | `UpcomingSchedule` | now 이후 정한 시간 안에 시작하는 가장 이른 시간 일정(종일 제외, 반복은 발생으로) — 임박 연출용 |
| Schedule | `IcsCalendar` | iCalendar(.ics) 쓰기·읽기. 시간 일정은 UTC, 종일은 날짜(끝은 다음 날), 반복은 RRULE, 알람은 VALARM. UID 는 전역 ID(`desktop-schedule-{SyncId}@local`)라 읽을 때 SyncId 를 되살리고 `MergeInto` 로 같은 일정을 고친다. 남에게 보낼 파일(forSharing)은 메모·알람·D-Day 를 뺀다. 읽을 때 TZID·떠 있는 시각은 PC 시각으로, 앱에 없는 반복은 첫 발생만(Unsupported), 취소·예외 일정은 건너뜀 |
| Schedule | `CalendarGrid` | 월간 달력 6주(42칸) 시작일(주 시작 요일 기준), 칸마다 걸친 일정 수(여러 날 일정은 걸친 날마다, 0시 정각 끝은 그날 제외) |
| Schedule | `MonthEventLayout` | 달력 칸 안 막대 배치. 주마다 먼저 시작 → 긴 것 → 종일 → 이른 시각 순으로 걸친 칸이 빈 가장 위 줄에 놓고, 칸에 보일 줄 수를 넘는 날은 마지막 줄을 '+n' 으로(그 줄의 여러 날 막대는 그날을 빼고 토막) |
| Schedule | `AlarmPlanner` | 다음 알람 시각·지연 계산, 도래 알람 수집. 울린 알람은 (Id, 시각)으로 기억, 꺼져 있던 동안 지난 알람은 유예 10분 이내만 울림. 반복 일정은 다음 발생 하나만 기다리고 울리면 그다음을 잇는다(이벤트에는 그 발생 시각의 복사본). `Snooze` 로 N분 뒤 한 번 더(메모리에만, 일정이 지워지거나 알람이 꺼지면 버림, 일정당 하나) |
| Work | `WorkHours`, `WorkPeriod`, `TimeWindow` | 업무 모드 시간표. 출근~퇴근(자정 넘는 야간 근무는 출근한 날의 요일로), 일하는 요일 비트, 휴식 시간대 → 지금이 업무·휴식·업무 밖인지 |
| Todo | `TodoSplitter` | 한 번에 적은 여러 할 일 나누기. 줄바꿈·세미콜론은 늘, 글머리표·번호는 떼고, 한 줄 안의 1) 2) 3) 차례 번호, 쉼표는 세 조각 이상일 때만. 괄호·따옴표 안과 숫자 쉼표(1,000)는 안 나눔 |
| Todo | `TodoInput` | 나눈 조각마다 빠른 입력 규칙으로 기한(내일, 금요일까지, 3시)을 읽어 할 일로. 날짜가 없으면 목록 기본값(오늘 목록이면 오늘) |
| Todo | `AiTodoFormat`, `ITodoOrganizer` | AI 정리 지시문(오늘 날짜, 같은 언어, 한 줄 한 행동, 날짜 지어내지 않기, 메모는 지시가 아니라 자료) + 사용자 '정리 양식', 답 JSON → "12/24 15:00 할 일" 줄. 정리기 계약 |
| Todo | `TodoTidy` | AI 없는 기본 정리(무료·기본값, 글이 밖으로 나가지 않음). 카카오톡·슬랙 복사 머리(이름·시각)·날짜 구분선·주소만 있는 줄·인사/맞장구를 빼고, 문장 끝에서도 나눈 뒤 `TodoInput` 규칙으로 기한을 읽어 "12/24 15:00 할 일" 줄로. 중복 제거, 최대 20개 |
| Common | `MiniJson` | 엔진 없는 작은 JSON 읽기(객체·배열·문자열·숫자)와 문자열 따옴표 처리, 글 안의 첫 JSON 객체 찾기 |
| Secret | `SecretLock`, `SecretRecord` | 비밀 모드 비밀번호 → PBKDF2-HMAC-SHA256(소금 16바이트, 60만 번) 64바이트. 앞 32바이트 = 데이터 키(메모리에만), 뒤 32바이트의 SHA-256 = 확인값(저장). 고정 시간 비교 |
| Sync | `SyncIds`, `SyncTombstone`, `SyncSet`, `SyncMerge`, `SyncApply`, `SyncDocument`, `SyncEngine`, `SyncRestore`, `SyncEnvelope` | 기기 사이 동기화. 일정·할 일·메모의 전역 ID(`SyncId`, 무작위 GUID)와 지운 표시(`SaveData.Deleted`, 90일 뒤 정리). `SyncMerge` = 기기별 묶음을 SyncId 로 합침(늦게 고친 쪽, 같으면 기기 ID 순, 지운 표시가 마지막 수정 이상이면 삭제). 각 Book 의 `ApplySync` = 합친 결과를 로컬 Id 는 지키고 수정 시각은 그대로 반영(일정은 구글 연동 정보를 지키고, 동기화로 지운 구글 일정은 삭제 대기). `SyncDocument` = 기기 파일 형식(버전 1). `SyncEngine` = 이 기기 파일과 다른 기기 파일들을 세 종류별로 합침(읽을 수 없는 파일·같은 기기 ID 는 건너뜀). `SyncRestore` = 백업 되돌리기 전에 되돌릴 항목의 수정 시각을 지금으로(순서는 지킴) 올리고 백업에 없는 지금 항목에 지운 표시를 남김. `SyncEnvelope` = 동기화 비밀번호로 암호화한 파일의 겉모양(`SecretLock.DeriveKey` 로 키). EditMode 테스트 있음 |

### Data
- `JsonMemoRepository : IMemoRepository` — `MemoBook` 을 감싸 키 `memos` 로 저장. 읽기 전용 규칙은 일정과 같다.
- `JsonTodoRepository : ITodoRepository` — `TodoBook` 을 감싸 키 `todos` 로 저장. 읽기 전용 규칙은 일정과 같다.
- 세 저장소 모두 `Export()`(깊은 복사)와 `Replace(data)`(통째로 바꾸고 바로 기록, 읽기 전용 해제)를 둔다. 일정 `Replace` 는 지금 구글에 올라가 있는데 되돌릴 내용에 없는 일정을 `PendingGoogleDeleteIds` 에 넣어, 다음 연동 때 구글에서도 지운다.
- `ScheduleIcsService` — 모든 일정을 Exports 에 `schedules_*.ics`(UTF-8, BOM 없음)로 내보내고, 문서\Neko Schedule\Imports 와 다운로드 폴더의 .ics 를 골라 가져온다. 제목·시작·종일이 같은 일정은 건너뛴다.
- `MemoExportService` — 메모를 문서\Neko Schedule\Exports 에 `memos_yyyyMMdd_HHmmss.md/.txt` 로 쓴다(UTF-8 BOM, Windows 줄바꿈).
- `Backup/BackupService` — 문서\Neko Schedule\Backups 에 `backup_yyyyMMdd_HHmmss.json`(직접)·`auto_…json`(자동, 최근 7개만)을 JsonUtility 로 쓴다(임시 파일 뒤 이동). 되돌리기 전에 지금 상태를 자동 백업으로 먼저 남기고, 되돌릴 내용은 `SyncRestore` 로 동기화에서 이기게 고친다.
- `Ai/AiTodoClient`, `AiProvider`, `AiKeyStore` — Claude(messages)·OpenAI(chat/completions)·Gemini(generateContent) 를 한 번 불러 답 글을 받는다. 키는 헤더로만 보내고, 실패는 이유 글 키(키 틀림·모델 없음·한도·네트워크)로. API 키는 persistentDataPath/ai 에 AI 마다 암호화(구글 토큰과 같은 방식).
- `Ai/ClaudeCodeClient`, `Ai/CodexClient`, `Ai/CliRunner` — 이 PC 의 claude·codex 명령줄(구독 로그인)을 찾아 한 번 실행한다. `Ai/OllamaClient` — 이 PC 의 Ollama 모델 목록(/api/tags)과 정리(/api/chat, format json).
- `Secret/SecretVault` — 잠금 기록(persistentDataPath/secret, 평문이지만 비밀번호·키 없음), `Unlock`(Default 저장소를 키로 암호화된 `EncryptedSaveStorage` 로 바꿈), `Enable`·`ChangeKey`·`Disable`(모든 키를 옮겨 두 번 써 .bak 까지 같은 형식으로), `ResetEverything`(비밀번호 분실), 백업 파일 암호화(`DSENC1` 첫 줄 + AuthenticatedCipher). 비밀번호를 바꿀 때는 lock_next 에 먼저 쓰고 옮긴 뒤 lock 으로 바꾼다.
- `JsonScheduleRepository : IScheduleRepository` — `ScheduleBook` 을 감싸 CocoaLib `SaveManager.Default`(파일)에 키 `schedules` 로 저장. 바뀔 때마다 즉시 기록한다.
- 파일이 없으면 빈 목록, 파일은 있는데 못 읽으면(손상·새 버전) 덮어쓰지 않도록 읽기 전용(`IsReadOnly`, `LoadStatus`).
- 일정·할 일·메모의 원본은 각 기기의 로컬 저장소다. 동기화(아래 '모바일 연동')는 기기별 동기화 파일을 주고받아 합친 결과를 세 저장소의 `ApplySync` 로 반영한다(읽기 전용이면 반영하지 않음).

### 구글 캘린더 (Data/Google)
- 사용자가 우클릭 메뉴 '구글 캘린더에 올리기'를 눌렀을 때만 로컬 일정을 구글 기본 캘린더에 올린다(한쪽 방향, 로컬이 기준). 구글에서 받아 오지는 않는다.
- 대상은 `ScheduleEntry.NeedsGooglePush`(올린 적 없음 → POST 추가, 올린 뒤 고침 → PUT 수정, 구글에서 지워졌으면 다시 추가). 올린 뒤 `MarkGooglePushed(id, 구글 ID, 올릴 때의 수정 시각)` 으로 기록해, 올리는 사이에 고친 일정은 다음에 다시 올린다.
- 구글에 올린 일정을 로컬에서 지우면 구글 일정 ID 가 `PendingGoogleDeleteIds` 에 쌓이고, 다음 연동 때 DELETE 뒤 `MarkGoogleDeleted` 로 뺀다. 구글에 이미 없으면(404·410) 지운 것으로 본다.
- 이벤트 JSON 은 Core `GoogleEventBody` 가 만든다(시간 일정은 PC 시간대 오프셋, 종일 일정은 다음 날을 끝으로, 알람은 팝업 하나 또는 기본 알림 끔). EditMode 테스트 있음.
- 반복 일정은 `recurrence` 에 RRULE 하나(FREQ=DAILY / WEEKLY;BYDAY=MO..FR / WEEKLY / MONTHLY / YEARLY, 끝 날짜는 UNTIL — 종일은 날짜, 시간 일정은 그날 끝을 UTC 로). 구글은 반복하는 시간 일정에 시간대 이름을 요구하므로, 처음 한 번 `GET /calendars/{id}` 로 캘린더 `timeZone` 을 받아 start·end 에 넣는다(못 받으면 UTC).
- 통신은 CocoaLib `NetworkClient`(재시도, 401 이면 토큰 갱신 후 재요청). 추가(POST)는 중복을 막으려고 재시도하지 않는다.
- 인증은 `GoogleAuthProvider`(구글 토큰은 JWT 가 아니라 expires_in 으로 만료를 잰다). 로그인은 데스크톱 OAuth 루프백: 브라우저로 동의 화면 → 127.0.0.1 임시 포트(`LoopbackAuthReceiver`)로 코드 수신 → PKCE 로 토큰 교환. 범위는 `calendar.events`, 드라이브 동기화는 `drive.appdata` 를 더한다(`include_granted_scopes`). 토큰 응답의 허락받은 범위를 함께 저장해(`HasScope`) 없는 범위가 필요할 때만 다시 로그인한다.
- 리프레시 토큰은 `GoogleTokenStore` 가 persistentDataPath/google 에 `ProtectedStringStore` 로 저장(Windows DPAPI·안드로이드 Keystore 로 감싼 뒤 CocoaLib `EncryptedSaveStorage` 파일. 예전 방식 값은 읽을 때 옮김). 비밀번호를 잊어 비밀 모드를 초기화하면 토큰·동기화 비밀번호·AI 키도 지운다. 사용자 프로젝트가 테스트 상태면 7일마다 만료되므로(GOOGLE_SETUP.md 는 프로덕션 게시를 안내), 만료되면 다음 연동 때 다시 로그인한다.
- OAuth 클라이언트는 사용자가 자기 Google Cloud 프로젝트에 만든다(BYO, 개발자 공용 클라이언트 없음). 데스크톱 클라이언트 JSON 은 설정 › 데이터·보안 › 구글 연결 [파일 고르기](`GoogleConnectionSettings`, `WindowsFileDialog`)가 검사(`GoogleClientSecrets.TryParse`: installed 유형만) 뒤 persistentDataPath/google_client.json 에 복사한다. 저장소·빌드에는 넣지 않는다.
- 클라이언트를 바꾸면 `AppBootstrap.ResetGoogleClient` 가 토큰을 지우고(`GoogleSignIn.Forget`) 캘린더 푸셔·공유 캘린더·드라이브 동기화의 서비스를 버린다(돌고 있으면 끝난 뒤). 서비스는 쓸 때 다시 만들므로 앱을 다시 켤 필요가 없다. 클라이언트가 없으면 동기화 결과는 `DriveSyncResult.Kind.NoClient`.
- 진입점은 `AppBootstrap.PushToGoogle`, 결과는 `GooglePushCompleted`(추가·수정·삭제·실패 수). 결과는 말풍선으로 알린다.
- 공유 캘린더: 일정마다 '공유' 스위치(`ScheduleEntry.IsShared`, 동기화됨)를 켠 일정만 앱이 만든 '공유 캘린더'에 올린다. 같은 `GoogleCalendarPusher` 를 `GoogleCalendarTarget.Shared` 로 쓰고, 범위는 이 앱이 만든 캘린더만 다루는 `calendar.app.created`. 공유 캘린더 ID 는 `SharedCalendarStore`(persistentDataPath/share, 평문, 동기화 안 함). 구글에서 캘린더를 지웠으면 새로 만들고 다시 올린다.
- 공유 캘린더 일정 ID(`SharedEventId`·`SharedSyncedTicks`)는 구글 일정 ID 처럼 올린 기기의 기록이라 `ApplySync` 에서 이 기기 값을 지킨다. 공유를 끄면(`NeedsSharedRemove`) 공유 캘린더에서 지우고, 일정을 지우면 `PendingSharedDeleteIds` 로 지운다. 공유 캘린더 일정에는 메모·알람을 넣지 않고 링크만 설명에 둔다(`GoogleEventBody` isShared).
- 공유 캘린더는 PC 한 대가 올린다(`App/SharedCalendarRunner`). 처음에는 캐릭터 우클릭 '공유 캘린더에 올리기'·'공유 캘린더에 초대하기'로 로그인하고 만든다. 그 뒤로는 일정이 바뀔 때(휴대폰에서 바꿔 동기화로 들어온 것 포함) 30초 모아 브라우저 없이 올린다. 휴대폰은 스위치만 바꾼다.
- 초대는 앱이 하지 않는다(사람을 넣는 ACL 은 `calendar.acls` 민감 권한이 필요). '초대하기'는 그 캘린더의 구글 캘린더 웹 설정 화면(`/calendar/r/settings/calendar/<base64 캘린더 ID>`)을 열고, 사용자가 '특정 사용자와 공유'에서 넣는다. 구글 계정이 없는 사람에게는 .ics(24-2).

### 드라이브 동기화 (Data/Sync)
- `DriveSyncService` — 한 번 맞추기: appDataFolder 파일 목록 → 수정 시각(modifiedTime)이 바뀐 다른 기기 파일만 받기 → `SyncEngine` 으로 합치기 → 세 저장소 `ApplySync` → 이 PC 파일(`device-<기기 ID>.json`) 올리기(지난번과 같으면 건너뜀, 없어졌으면 새로 만듦). 결과는 `DriveSyncResult`(기기 수, 바뀐 수, 올렸는지, 읽지 못한 파일 수, 또는 로그인 필요·로그인 실패·Drive API 꺼짐·잠김·읽기 전용·오류).
- `DriveAppDataClient` — Drive API v3: 목록(`spaces=appDataFolder`), 받기(`alt=media`), 만들기(multipart, 재시도 안 함), 고치기(PATCH, `uploadType=media`). CocoaLib `HttpVerb` 에 PATCH 가 없어 `DriveTransport` 가 `X-HTTP-Method-Override` 머리글을 실제 메서드로 바꿔 보낸다.
- `SyncDeviceStore` — 기기 ID(무작위 GUID)를 persistentDataPath/sync 에 평문으로 한 번 만든다(비밀 모드로 잠겨도 읽히게 앱 데이터와 따로).
- 비밀번호 두 가지: 비밀 모드 비밀번호는 기기마다 따로 정하고 그 기기 안 데이터만 잠근다(PC·휴대폰이 달라도 됨). 드라이브 파일은 따로 정하는 **동기화 비밀번호**로 암호화한다(`SyncPasswordStore` 에 구글 토큰처럼 PC 에 묶어 암호화 저장, `SyncCipher` = PBKDF2 600,000회를 스레드 풀에서 + AuthenticatedCipher, 겉모양은 Core `SyncEnvelope`: `DSSYNC1`·소금·반복 횟수·암호문). 소금이 파일에 있으므로 같은 동기화 비밀번호를 넣은 기기는 어느 기기 파일이든 연다. 다르면 읽지 못한 파일로 센다.
- 동기화 비밀번호가 없으면 평문으로 올린다. 단 비밀 모드면 기기 안 데이터를 평문으로 내보내지 않도록 맞추지 않는다(`NeedsSyncPassword`). 비밀 모드는 잠금을 푼 동안만 맞춘다.
- 언제 돌릴지는 `DriveSyncRunner`(Data/Sync, 데스크톱·모바일 공용): 시작 5초 뒤·10분마다·이 기기에서 바꾼 뒤 30초, '지금 맞추기'. 자동은 브라우저를 열지 않는다. 데스크톱은 설정 '자동 동기화' 스위치로 켜고, 모바일은 늘 켜 두고 앱을 다시 열 때(`SyncSoon`)도 맞춘다. 서비스는 만들 함수를 받아(데스크톱: google_client.json, 모바일: `MobileGoogleClient`) 만든다.
- 로그인 응답 받기는 `IAuthRedirectReceiver`: 데스크톱 `LoopbackAuthReceiver`(127.0.0.1), 모바일 `DeepLinkAuthReceiver`(Mobile). 모바일 클라이언트는 구글 클라우드의 iOS 유형(비밀 키 없음, `client_secret` 을 보내지 않음, PKCE)이다. 클라이언트 ID 는 `MobileGoogleClient` 가 이 순서로 고른다.
  1. 사용자가 넣은 ID(persistentDataPath/google_mobile.json): PC 설정의 QR 이 여는 설정 링크 `personal.cocoa.nekoschedule://setup?client_id=…`(MobileApp 이 `Application.deepLinkActivated`·`absoluteURL` 로 받음) 또는 휴대폰 설정 › 데이터·보안 › 구글 클라이언트 칸. 응답 스킴은 번들 ID 스킴 `personal.cocoa.nekoschedule:/oauth2redirect`(그래서 iOS 클라이언트의 번들 ID 가 `personal.cocoa.nekoschedule` 이어야 함). 바뀌면 토큰을 지우고 `DriveSyncRunner.ResetService`.
  2. 빌드에 넣은 `Assets/Resources/google_mobile.json`(개인·지인용 빌드만, 저장소에 올리지 않음): 응답 스킴은 ID 를 뒤집은 `com.googleusercontent.apps.<ID>:/oauth2redirect`.
  스킴·설정 링크 규칙은 Core `GoogleClientSetup`(EditMode 테스트 있음). 에디터에서는 데스크톱 클라이언트와 루프백으로 확인한다. 안드로이드는 빌드 때 `Editor/AndroidManifestPatcher` 가 번들 ID 스킴의 intent-filter 를 늘 넣고, 빌드에 넣은 클라이언트가 있으면 그 뒤집은 스킴도 넣는다(사용자 지정 매니페스트 없음). iOS 는 URL scheme 에 같은 스킴을 직접 넣는다.
  - 설정 링크는 공개 값(클라이언트 ID)만 담는다. 링크로 들어온 값도 형식(`…apps.googleusercontent.com`)을 검사하고, 바뀌면 화면 아래 알림으로 알린다.

### 모바일 연동

폰에서 처음 돌려 보는 순서(구글 클라우드 설정, 빌드 메뉴, 확인 목록)는 `docs/MOBILE_SETUP.md`.

- 목표: 휴대폰에서 일정 보기·추가·알람·할 일 체크·공유. 개발자 서버는 두지 않는다(운영비 0원). 자세한 비교와 근거는 Claude 문서 'Neko Schedule 모바일 확장과 서버 비용 최소화 방안'.
- 동기화 파일(Core `SyncDocument`): 기기마다 `device-<기기 ID>.json` 하나만 쓰고, 다른 기기 파일은 읽기만 한다(쓰기 충돌 없음). 기기 ID 는 설치 때 만드는 무작위 값이며 기기·사용자 이름을 넣지 않는다. 내용은 그 기기가 가진 일정·할 일·메모 전체와 지운 표시(전역 ID, 지운 시각)뿐이다.
- 전역 항목 ID: 지금의 `long` ID 는 기기마다 겹칠 수 있으므로 일정·할 일·메모에 GUID `SyncId` 를 더한다. 화면·저장소 안에서는 기존 `long` ID 를 그대로 쓴다.
- 병합(Core `SyncMerge` → 각 Book `ApplySync`, EditMode 테스트): 전역 ID 별로 모아 `UpdatedTicks` 가 늦은 쪽(같으면 기기 ID 순), 지운 표시가 마지막 수정 이상이면 삭제, 지운 표시는 90일 뒤 정리. 반영할 때 수정 시각을 올리지 않는다(올리면 기기끼리 끝없이 주고받음). 합친 뒤 알람 재계산.
- 백업 되돌리기는 옛 수정 시각을 되살리므로 그대로면 다른 기기의 더 새 내용이 다시 들어온다. 그래서 되돌릴 때 `SyncRestore` 로 수정 시각을 지금으로 올리고, 백업에 없는 항목에는 지운 표시를 남긴다.
- 길은 하나:
  - 구글 드라이브 appDataFolder(`drive.appdata`, 민감하지 않은 권한). PC 는 저장 뒤 30초 모아 올리고 10분마다 받는다. 폰은 앱을 열 때·저장할 때·OS 백그라운드 작업 때.
  - 같은 Wi‑Fi 직접 연결은 하지 않는다(25번에서 뺌). 회사 PC 는 유선·사내망이고 폰은 다른 망인 경우가 많고, 같은 와이파이여도 기기끼리 막거나(AP 격리) 방화벽·관리 정책이 막는다. 되는 곳(집)은 드라이브 동기화로 충분하다.
- 암호화: 비밀 모드 비밀번호는 PC·폰이 각자 정한다. 드라이브 파일은 모든 기기에 같게 넣는 동기화 비밀번호로 암호화한다(위 '드라이브 동기화'). 폰도 같은 `SyncEnvelope` 형식을 쓴다.
- 공유: 고른 일정만 앱 전용 구글 캘린더('공유 캘린더')에 올리고(지금 `GoogleEventBody` 재사용) 구글 캘린더 공유로 초대한다. 구글 계정이 없는 상대에게는 .ics(`IcsCalendar`)를 보낸다. 할 일·메모는 공유하지 않는다.
- 모바일 화면: UGUI 를 코드로 만든다(`MobileUi` 도우미, 프리팹 없음 — 에디터 없이 고칠 수 있게). 기준 해상도 1080×1920(`CanvasScaler`, 가로세로 0.5), 색은 데스크톱 `UiTheme` 값(`MobileTheme`). 모양은 데스크톱 `UiStyles` 규칙을 3배로(`MobileSkin` 이 둥근 9-slice 스프라이트·체크 상자를 코드로 만듦). 글꼴은 한국어·라틴·키릴·베트남 문자 언어는 앱에 넣은 Pretendard(Resources/Fonts, SIL OFL, 굵은 글은 SemiBold), 일본어·중국어·태국어는 OS 글꼴. 날짜·시각·목록 고르기는 아래에서 올라오는 판(`MobileDatePicker`·`MobileTimePicker`·`MobileChoicePicker`). 화면 틀은 아래 탭 줄(선 그림 + 작은 이름, `MobileSkin.Icon`)과 가운데 제목 머리줄(양쪽 단추 수와 상관없이 가운데), 하루 화면에는 떠 있는 [＋ 새 일정]. 일정 고치기는 데스크톱 일정 탭과 같은 구성(왼쪽 이름 열, 켜기/끄기는 `MobileSwitch`, 색상·음력·반복·D-Day·장소·링크, 아래 고정 [저장]). 달력은 그 달에 걸친 주만 작은 칸과 일정 색 점으로 보이고, 아래 판에 고른 날의 일정 목록을 보인다(`MonthScreen`). 시안 비교는 디자인 캔버스 'Neko Schedule 모바일 UI 고르기'(1-B, 2-A, 3-B 를 골랐다). 노치는 `SafeAreaFitter`. 위젯은 네이티브(Swift WidgetKit, Kotlin Glance)로 따로.
- 모바일 화면 다시 그리기: 하루·달력 아래 목록·할 일 목록은 줄을 지우지 않고 다시 쓴다(`RowPool` + `ScheduleRowView`·`TodoRowView`, 글·색만 바꿈). 일정 고치기는 제목·메모 칸을 한 번만 만들고 그 사이 줄만 다시 만들며, 설정은 스위치를 눌러도 다시 만들지 않는다. 새로 만든 단추는 색을 바로 맞추고(서서히 바뀌는 동안 눌린 판이 비치지 않게), 투명 단추의 눌림은 진한 반투명 판(`PressOverlay`)으로 보인다. 처음 보는 글자 때문에 그리는 도중 글꼴 글자판이 커지면 모든 글이 깜빡이므로, 저장된 일정·할 일·메모 글자를 그리기 전에 글자판에 넣는다(`MobileUi.WarmGlyphs`). 안드로이드 뒤로 가기는 고르기 판 → 고치기 → 설정 → 하루 탭 → 앱을 뒤로 보냄 순으로 닫는다. 일정·메모 고치기는 열 때와 바뀐 것이 있으면 저장하지 않고 나갈지 묻는다(`MobileConfirmSheet`). 할 일은 줄의 네모 쪽을 누르면 체크, 글 쪽을 누르면 고치기 판(`MobileTodoSheet`: 글·기한 날짜·시각·삭제)을 연다. 노치·제스처 띠는 머리줄·탭 줄 색으로 칠한다(`MobileUi.CreateSafeAreaBleed`). 하루·달력 화면은 옆으로 밀면 날짜·달이 넘어가고(머리줄·입력 줄·탭 줄에서 시작한 손짓과 판·고치기 화면이 떠 있을 때는 제외), 지금 탭을 다시 누르면 하루·달력은 오늘로, 할 일·메모는 맨 위로 간다. 가만히 있으면 2초 뒤부터 두 프레임에 한 번 그린다(`OnDemandRendering`, Update 는 그대로). 글자 크기 설정(작게·보통·크게)은 CanvasScaler 기준 해상도를 바꿔 화면 전체 배율로 적용한다(`MobileUi.SetUiScale`). 빈 목록과 하루 화면 맨 위 말풍선(오늘만, 다음 일정)에는 앱 아이콘과 같은 Neko 얼굴(`Resources/Mobile/NekoFace.png`)을 쓴다.
- 코드 기준: 어셈블리 지도, 다시 쓸 공통 도우미, 중복·죽은 코드·성능 규칙은 `docs/CODE_GUIDE.md`. 코드를 고치기 전에 먼저 읽는다.
- UI 기준: 색 토큰(채우기 Accent·글자 AccentText 구분), 설정 화면 구조(PC 와 모바일 같은 탭·묶음·카드), 모바일 컴포넌트·크기는 `docs/UI_GUIDE.md` 를 따른다. 새 화면·항목을 만들 때 먼저 읽는다.
- 화면 모드(다크 모드): 데스크톱·모바일 모두 설정에서 기기 설정·밝게·어둡게를 고른다(데스크톱 `AppSettings.ThemeMode`, 모바일 PlayerPrefs `mobile.ui.theme`). 색은 `UiTheme`·`MobileTheme` 의 팔레트(밝게·어둡게) 속성으로 읽고, 두 테마의 어두운 팔레트는 같은 값이다. 데스크톱은 `UiTheme.SetDark` 가 Version 을 올려 `UiStyles` 가 다음 OnGUI 에서 스타일을 새로 만들고, 모바일은 `MobileApp.RebuildUi` 가 Canvas 를 지우고 새 색으로 다시 만든다(보던 탭·날짜는 유지). 기기 설정은 Windows 앱 모드(`WindowsSystemTheme`, 레지스트리 AppsUseLightTheme 읽기만)와 안드로이드 야간 모드(`MobileSystemSettings.IsSystemDark`)를 몇 초마다·앱으로 돌아올 때 다시 읽는다. 안드로이드 홈 위젯은 아직 밝은 색 그대로다.
- 모바일 시작: 빌드에는 빈 씬 `Assets/Scenes/Mobile.unity` 하나만 넣는다(`Tools > Neko Schedule > PC·안드로이드 모두 빌드` 와 `모바일 > 안드로이드 빌드 (APK)`. PC 빌드는 빌드 설정의 켜진 씬에서 모바일 씬을 뺀 것, 결과는 `Builds/Windows`·`Builds/Android`. 빌드마다 먼저 씬·에셋 저장, 바깥에서 바뀐 파일 다시 읽기, 컴파일 중·오류면 멈춤, UI.csv 동기화를 하고, 대상마다 Addressables 내용을 다시 만든 뒤 빌드한다. 모두 빌드는 지금 대상이 아닌 쪽부터 만들어 끝나면 대상이 처음 것으로 돌아온다. 대상을 바꾼 뒤에는 `#if UNITY_ANDROID` 에디터 코드(매니페스트 패처·알림 패키지)가 다시 컴파일·로드될 때까지 기다렸다가 빌드한다(같은 호출에서 바로 빌드하면 매니페스트 항목이 빠짐)). 씬 이름이 Mobile 이면 `MobileBoot` 가 `MobileLocalization`·`MobileApp` 을 만든다. 하루 화면 내용은 Core `DayAgenda`(데스크톱 하루 탭과 같은 규칙, EditMode 테스트).
- 모바일 알람: Unity Mobile Notifications(통합 API `Unity.Notifications`)로 기기에서 직접 예약하고 푸시 서버는 쓰지 않는다. Core `AlarmSchedule` 이 앞으로 14일 안의 알람(반복 일정은 발생마다, 할 일은 `TodoAlarms`)을 이른 순으로 펼치고, `MobileAlarmNotifier` 가 예약을 모두 지운 뒤 최대 60개를 다시 예약한다(iOS 앱당 64개 한도에 여유). 다시 예약하는 때: 앱을 열 때, 일정·할 일이 바뀔 때(동기화로 바뀐 것 포함, 1초 모아서), 언어가 바뀔 때, 앱을 내릴 때. 오래 열지 않으면 14일 뒤·61번째부터는 울리지 않을 수 있다(백그라운드 작업은 나중에). 권한은 처음 예약할 때 묻는다(안드로이드 13+·iOS). 기기를 다시 켜면 패키지가 예약을 되살린다(NotificationsSettings 의 RescheduleOnDeviceRestart). 설정 화면에서 알람 받기·할 일 기한 알림을 끌 수 있고(PlayerPrefs), 소리·진동은 휴대폰 알림 설정 화면을 열어 정한다(`MobileSystemSettings`). 알림 글에는 제목과 시각만 넣는다. 에디터에서는 예약하지 않고 개수만 로그로 남긴다.
- 모바일 로그인: 비밀 키 없는 공개 클라이언트(PKCE). 앱 빌드에 OAuth 비밀·FCM 서버 키·서비스 계정 키를 넣지 않는다.
- 배포: 스토어 없이 릴리즈 빌드 직접 배포. 안드로이드는 서명한 APK, 아이폰은 애플 개발자 프로그램 Ad Hoc(등록 기기만). 구글 검증은 받지 않고 쓰는 사람을 OAuth 테스트 사용자로 등록한다.
- 모바일에서 하지 않는 것: 메신저 알림 수집, 자리 비움 수면·자동 잠금(OS 잠금과 생체 인증으로 대신), 위치 기반 알림, 바탕화면을 돌아다니는 캐릭터, 개발자 서버 푸시.

### Platform.Windows
- 창 제어(예전 `WindowsDesktopOverlay`, `NativeMethods`, `NullDesktopOverlay`, `DesktopOverlayFactory`, Core 의 `IDesktopOverlay`)는 CocoaLib `DesktopWindow` 로 바꾸고 지웠다.
- `WindowsUserActivity : IUserActivity` — `GetLastInputInfo` 로 PC 전체 마지막 입력 뒤 시간. Windows 가 아니면 늘 0.
- `GlobalHotkey` — `GetAsyncKeyState` 로 전역 단축키 감지(다른 앱 입력을 가로채지 않음). 조합을 눌렀다 다 뗀 순간 한 번. Ctrl·Alt·Shift·Win + 키, `HotkeyBinding` 으로 만들 수 있다.
- `WindowActivator` — 이 프로세스의 Unity 창(UnityWndClass)을 찾아 앞으로 가져온다. 포커스 훔치기 방지를 넘으려고 Alt 를 한 번 눌렀다 떼는 입력을 보낸 뒤 SetForegroundWindow. 에디터에서는 하지 않는다.
- 알림 수집은 B안으로 구현했다: `WpnDatabaseNotificationSource : INotificationSource`.
  - `%LocalAppData%\Microsoft\Windows\Notifications\wpndatabase.db`(SQLite, WAL)를 읽기 전용으로 연다. SQLite 는 Windows 내장 `winsqlite3.dll`(P/Invoke, 넣을 DLL 없음).
  - `Notification`(Type = 'toast', Id 증가) ⨝ `NotificationHandler.PrimaryId`(AUMID → `NotificationAppResolver`). Payload(XML)는 `ToastPayload` 로 해석.
  - 알림 센터에서 지운 알림은 표에서 사라지므로 `CollectActiveIds` 로 읽음을 맞춘다.
  - 비공개 형식이라 쿼리가 실패하면 오류를 한 번 남기고 수집을 끈다. Windows 에디터에서도 동작한다(그 밖의 플랫폼은 `IsAvailable` false).
  - Windows 알림을 쓰는 앱은 알림 DB 로 내용까지 잡는다. PC 카카오톡처럼 자체 팝업·작업 표시줄 깜빡임만 쓰는 메신저는 창 신호로 '새 메시지'만 잡는다(`WindowSignalWatcher` 셸 훅·WinEvent → `MessengerSignalRules` → `WindowSignalTracker`, 같은 메시지의 Windows 알림과 합침, 그 메신저 창이 앞으로 오면 읽음). 규칙·진단 기록·메신저 업데이트 대응은 `docs/MESSENGER_SIGNALS.md`.
  - 메신저 분류: `NotificationAppResolver` 가 AUMID 로 슬랙·카카오톡·팀즈·디스코드·텔레그램·라인·왓츠앱·카카오워크·네이버웍스·잔디·Claude(데스크톱 앱, 메신저는 아니지만 '그 외 앱'에 섞이지 않게 따로 켜고 끔)를 가린다. 'line'·'teams' 처럼 짧은 이름은 낱말 단위로만 맞춘다. 목록·이름 키·배지(첫 글자 + 색, 상표 로고는 쓰지 않음)는 `NotificationApps`.
  - 읽음 표시 저장: 받은 편지함은 실행마다 알림 저장소에서 다시 채우므로, 읽은 알림의 Id·도착 시각만 `NotificationReadState`(SaveManager `notification_read`)에 남겨 다시 켜도 읽음으로 보이게 한다. 지금 편지함에 있는 읽은 알림만 저장하고(최대 편지함 용량), 제목·내용·읽은 시각은 남기지 않는다. 읽음이 바뀌면 2초 뒤 몰아서, 끌 때 한 번 더 저장한다.
  - 무시할 알림: 알림 탭 줄 끝 […] → [이 대화 무시] 는 그 앱 + 제목(보낸 사람·대화방)을 `NotificationIgnoreList` 에 넣고, 지금 안 읽은 같은 대화도 읽음으로 한다. [이 앱 알림 끄기] 는 설정의 그 앱 줄을 끈다. 목록은 사용자가 고른 설정이라 `AppSettings.NotifyIgnoreRules` 에 저장한다(자동으로 쌓는 기록이 아님, 설정 > 메신저 알림 > 무시하는 대화에서 모두 풀기).
  - 앱 아이콘: 이 PC 에 설치된 앱에서 실행 중에 받는다(`Platform.Windows/WindowsAppIcons`: AUMID 면 셸 "shell:AppsFolder\{AUMID}", 경로면 그 파일 → IShellItemImageFactory → RGBA, `App/AppIconCache` 가 한 프레임에 하나씩 텍스처로, `UI/Theme/UiAppIcons` 로 그림). 저장소에 로고 파일을 넣지 않고 아이콘을 파일로 남기지 않는다. 없으면 글자 배지.
  - 본 메신저: 알림을 보냈거나(꺼 둔 앱·이미 읽은 알림 포함) 메신저 창 신호가 왔거나, 30초마다 아직 못 본 메신저의 실행 파일 이름(`NotificationApps.ProcessNames`)이 켜져 있으면 본 것으로 둔다. 앱 키만 `AppSettings.NotifySeenApps` 에 남기고(언제·얼마나는 남기지 않음) 본 메신저만 설정 줄을 보인다. 메신저 알림 설정은 '소리·알람' 탭에 있다.
  - 머리 위 동그라미: 안 읽은 알림이 있는 앱을 캐릭터 머리 위에 띄운다(`NotificationHeadBadgesView`, 말풍선 오브젝트에 실행 중에 붙임). 누르면 그 앱만 고른 알림 탭, 오른쪽 단추는 그 앱 모두 읽음. 말풍선이 떠 있는 동안·발표 중·수집 끔·캐릭터 숨김이면 감춘다. 설정 '머리 위에 알림 앱 표시'.
  - 진단(`CollectSummary`): 알림 앱으로 등록된 앱과 지금 남은 토스트 수만 읽는다(내용은 읽지 않고 저장하지 않음). 알림 탭의 '알림이 안 와요?' 가 카카오톡이 등록된 적 없음(자체 팝업) / 등록됐지만 알림 없음(Windows 설정에서 꺼짐 등) / 정상을 알려 준다.
  - A안 `UserNotificationListener`(WinRT)는 패키지 ID 가 필요해 별도 .NET 헬퍼 + IPC 가 필요하므로 보류.
- P/Invoke 호출부는 Windows 에서만 부르고, 다른 플랫폼에서는 아무것도 하지 않거나 false 를 돌려준다.

### Character
- 그림은 CocoaLib `SpriteSheetAnimator`(스프라이트 시트 애니메이션)로 그린다.
- 리소스: `Assets/Art/Character/Neko/` (132x136, 발 밑 피벗 x=57 y=130, Point 필터). 원본과 재생성 방법은 `ArtSource/Character/Neko/README.md`.
- 아이들: CocoaLib 타임라인(`Neko_timeline.asset`)이 숨쉬기(`idle_breath`)와 눈 오버레이(`eye_half`, `eye_closed`)를 `eyes` 기준점으로 맞춰 합성한 `idle`(4800ms 반복, 386ms 에 깜빡임)을 `Neko_parts` 시트에 구워 넣는다. Idle 동작에는 이 `idle` 하나만 연결한다.
- 걷기: 같은 타임라인의 `walk`(제자리걸음 `walk_base` 3바퀴 4800ms 반복, 1000ms·3700ms 에 깜빡임)를 Walk 동작에 연결한다. 그림은 왼쪽 방향이고 오른쪽은 flipX 로 뒤집는다. 바라보는 방향은 `CharacterAnimator.Face`/`IsFacingRight` 가 갖고 있어, 걷다가 돌아선 방향이 멈춘 뒤에도 유지되고 딴짓·알람·매달림 등 다른 애니메이션도 그 방향으로 뒤집어 그린다(피벗이 발이라 발 자리는 그대로).
- 매달림: 드래그를 시작하면 `hang_start`(들려 올라가기 1000ms, 한 번)를 재생하고 이어서 `hang`(대롱대롱 3600ms 반복, 2500ms 에 깜빡임)으로 넘긴다. 내려놓으면 `hang_end`(`hang_start` 역재생 1000ms, 한 번) 뒤에 Idle 로 돌아간다. 놓은 순간 보이던 프레임에 맞춰 `hang_end` 의 시작 칸을 고르고(`HangDropPlanner`: 들림 k 칸 → 역순 칸, 흔들림 가운데·오른쪽 → 가까운 칸), 왼쪽으로 흔들린 자세(흔들림 3~5 칸)는 `hang_end_left` 로 내려놓는다. `hang_end_left` 가 아직 시트에 없으면 `hang_end` 의 살짝 왼쪽 칸(0.6초)부터 재생한다. 커서는 프레임마다 있는 `grab` 기준점(목덜미)에 맞춘다.
- 알림: 알람이 울리면 `alarm`(3270ms, 한 번)을 재생한다. 깜짝 놀라 꼬리털이 부풀고 좌우를 둘러본 뒤 안심하고 몸을 정돈하며, 놀라는 순간 느낌표가 잠깐 뜬다. 끝 자세가 서 있는 자세라 그대로 Idle 로 돌아간다.
- 일정 임박: `imminent`(소매에서 회중시계를 꺼내 보고 귀 쫑긋·꼬리 탁탁 → 넣고 정색, 한 번). 아직 제작 전(인계 문서 `claude/neko-idle-actions-handoff.md`). 시트에 없으면 재생하지 않는다.
- 메시지 알림: 슬랙·PC카카오톡에 안 읽은 메시지가 오면 `notify`(가슴 섶에서 작은 흰 종이를 꺼내 질린 표정으로 들어 보임 2750ms, 한 번)로 조용히 알리고, 일정 시간 확인하지 않으면 `notify_poke`(가슴 섶에서 종이를 꺼내 1차와 같은 질린 표정으로 콕콕 내밀며 재촉 3000ms, 한 번)를 일정 간격으로 재생한다. 재촉 효과음은 종이를 내미는 900·1500·1950ms 에 맞춘다. 기다리는 간격은 코드에서 정한다.
- 잠자기: 한동안 입력이 없으면 `doze_start`(하품하고 무릎 꿇고 앉아 고양이 식빵 자세 2800ms, 한 번) 뒤 `doze`(식빵 자세로 자기 2400ms 반복, Zzz 오버레이)로 넘긴다. 깨어날 때는 `doze_end`(잠들기를 거꾸로, 조금 빠르게 재생해 일어난 뒤 서서 기지개, 5250ms, 한 번)를 재생하고 Idle 로 돌아간다.
- 클릭 반응: 클릭한 부위(머리, 가슴, 꼬리)마다 다른 반응을 한 번 재생하고 Idle 로 돌아간다. 머리는 `touch_head`(수줍지만 티 안 내는 표정, 볼 터치 오버레이), 가슴은 `touch_body`(움찔해서 팔로 가리고 경계, 느낌표와 볼 터치 오버레이), 꼬리는 `touch_tail`(살짝 싫어하며 꼬리를 손으로 잡아 감춤, 흘기는 동안 작은 골뱅이 오버레이). 부위는 `CharacterBodyRegions` 의 프레임 픽셀 사각형으로 판정한다.
- `CharacterMotion`: `Idle`, `Walk`, `Hang`(드래그 중 매달림), `Alarm`, `Interact`(클릭 반응), `Doze`(졸기).
- `CharacterAnimator`: 동작마다 재생할 애니메이션과 반복 여부를 인스펙터에서 연결한다. 반복하지 않는 동작은 끝나면 `RestMotion`(기본 Idle, 쉬는 중이면 Doze)으로 돌아간다. `PlayClipThen(애니메이션, 다음 동작)` 은 시트의 애니메이션을 한 번 재생하고 끝나면 다음 동작으로 넘어간다(시작·끝 연출용, 애니메이션이 없으면 바로 다음 동작).
- `CharacterPointer`: 캐릭터 위 우클릭(Input System). CocoaLib 에 오른쪽 버튼 처리가 없어 여기서 다룬다. 판정은 `SpriteRenderer.bounds`.
- `CharacterBodyRegions`: 화면 좌표 → 부위(`CharacterPart`: Head, Body, Tail). 프레임 픽셀 사각형(왼쪽 위 원점, idle·walk 기준)으로 판정하고 위에 있는 부위가 먼저. flipX 반영, 선택 시 씬 뷰에 사각형 표시.
- 왼쪽 클릭과 끌기는 CocoaLib `DesktopDragHandle` 이 운영체제에서 직접 읽는다. 4px(배율 반영) 넘게 움직이면 끌기, 그 전에 놓으면 `Clicked`.
- UI 가림: 커서가 UI 오브젝트의 히트 테스터(일정 창, 설정 창, 말풍선, 메뉴 등) 위면 `CharacterDesktopController` 가 버튼이 떨어져 있을 때 `DesktopDragHandle`·`CharacterPointer` 를 끈다. 그래서 창을 끌어도 캐릭터가 따라오지 않고, 창을 눌러도 캐릭터 클릭 반응이 나오지 않는다.
- 반응 우선순위는 App 의 `CharacterDirector` 가 정한다(아래 App 참고).

### UI
- 캐릭터와 같은 투명 창 하나 안에 프리팹 없이 IMGUI 로 그린다. 모든 글은 `Texts.Get(키)`, 원본은 `Assets/Localization/UI.csv`.
- 테마(`UI/Theme`): 캐릭터의 하늘색·파란색에 맞춘 `UiTheme`(색, 언어별 Windows 글꼴), `UiTextures`(둥근 사각형 9-slice), `UiStyles`(모든 스타일·스킨 묶음, 언어·배율이 바뀌면 다시 만듦), `UiControls`(버튼 래퍼·ON/OFF 알약 스위치·슬라이더·진행 막대·제목 띠, 소리 낼 일이 생기면 `SoundRequested` 로 종류 `UiSound` 만 알림. 완료·지우기·오류는 결과가 정해진 곳에서 `Play`).
- UI 크기: `UiScale.Factor`(0.75~2.5). 글자가 흐려지지 않도록 GUI.matrix 대신 글꼴 크기와 사각형(`UiStyles.Px`)에 배율을 곱한다.
- 글자 크기: `UiScale.FontFactor`(작게 0.9 / 보통 1 / 크게 1.15). UI 크기 위에 글꼴 크기에만 곱한다(설정 > 일반, 첫 실행 안내 첫 쪽).
- 스크롤: 세로만(`UiControls.BeginVerticalScroll`). 가로 스크롤바는 스킨에서 숨기고, 목록 안은 `UiControls.ListWidth`(스크롤바 자리를 뺀 너비)로 맞추며 긴 줄은 잘라 보인다. 스크롤바는 옅은 하늘색 길에 하늘색 손잡이.
- 일정·할 일 창(대시보드)은 오른쪽 아래 모서리(◢)를 끌어 크기를 바꾸고, 그 크기(UI 크기 1배 기준)를 기억한다. 안의 내용은 창 너비를 따라 줄어들고 늘어난다.
- 글꼴: 한국어 맑은 고딕, 일본어 Yu Gothic UI, 간체 Microsoft YaHei UI, 번체 Microsoft JhengHei UI, 태국어 Leelawadee UI, 그 밖 Segoe UI. 앞 글꼴에 없는 글자는 뒤 글꼴로 채운다(언어 목록처럼 여러 문자가 섞인 글).
- 조합 입력(한글·일본어·중국어): IMGUI 입력 칸은 조합 중인 글자를 기존 입력 관리자에서 받으므로 Active Input Handling 을 **Both** 로 둔다(Input System 만이면 조합이 안 됨). `UiIme.Sync` 가 입력 칸에 커서가 있는 동안만 IME 를 켠다(`Input.imeCompositionMode`, `Keyboard.SetIMEEnabled`). IME 없이 치는 언어(영어·유럽어·러시아어·태국어 등)는 설정과 관계없이 입력된다.
- `ContextMenuView`: `ContextMenuItem` 목록을 받아 그리는 우클릭 메뉴.
- `DashboardView`(+ `DashboardHitTester`): 위 탭은 [하루] [일정] [할 일] [메모장], 집중·알림·찾기는 제목 띠 단추·메뉴로 여는 창. 제목 띠를 끌어 옮기고 위치를 기억한다. 열린 동안 창 사각형 위에서만 클릭을 받는다. ESC(입력 중이 아닐 때)로 닫는다.
  - `ScheduleTab`: 처음 화면은 달력(`ScheduleMonthView`). 휴대폰 달력처럼 날짜 칸 안에 일정 이름을 막대로 쌓는다(여러 날 일정은 주를 가로지르는 한 막대, 종일은 진한 막대, 시각 있는 일정은 옅은 막대, 기한인 안 끝낸 할 일은 ☐ 회색 막대, 넘치면 마지막 줄에 '+n', 창을 키우면 칸이 커져 더 보임). 일요일 빨강·토요일 파랑, 오늘은 파란 동그라미, 주 시작 요일·요일 이름은 현재 언어 문화권. 막대를 누르면 그 일정 고치기(할 일은 할 일 탭), 칸 빈 곳을 누르면 그날 목록. 하루 목록(◀ ▶ 하루씩, 반복 일정은 그날의 발생으로 펼쳐 ↻ 표시, [달력] 으로 돌아감), 추가·수정(제목, 날짜, 시작·끝, 종일, 알람 없음/정각/5·10·30분·1시간 전, 반복, 반복 끝, 메모). 알람·반복은 드롭다운(`ChoicePickerPanel`, 칸 아래에 목록을 펼침). 지우기는 하루 목록의 × 또는 고치기 화면의 [삭제] → 확인(반복 일정이면 모든 날짜가 지워진다고 알림). 반복 일정을 고치거나 지우면 반복 전체에 적용된다. 편집 중에는 머리줄을 숨기고, 제목 줄 오른쪽 × 로 저장 없이 닫으며, 편집 칸은 스크롤하고 메모 칸은 아래까지 늘어나며 [저장]·[삭제] 는 창 아래에 고정. 알람 칸 아래에 언제 울리는지와 남은 시간을 보이고, 하루 목록의 알림은 '알림 n분 뒤' 처럼 남은 시간으로(지났으면 생략). 일정 페이지를 떠나면(다른 탭, 일정 탭 다시 누름, 창 닫기 → `LeaveEditor`) 바뀐 편집 내용을 메모리에 임시 저장하고 보던 화면으로 돌아가며, 목록 위 안내 줄의 [이어 쓰기]·[버리기] 로 다룬다(앱을 끄면 사라짐). 드롭다운처럼 보이는 칸은 `UiControls.LayoutDropdownButton` 으로 ▾ 를 오른쪽 끝에 붙인다. 날짜·반복 끝은 눌러서 `DatePickerPanel`(칸 아래에 펼치는 작은 달력)로, 시작·끝 시각은 `TimePickerPanel`(시 00~23·5분 단위 분 칸, `TimeGrid`)로 마우스로 고른다. 시작을 옮기면 길이를 지켜 끝도 옮긴다. 머리줄의 '오늘' 단추는 이미 오늘(이번 달)을 보고 있으면 숨기되 자리는 비워 둔다.
  - `SearchTab`: 검색 칸 하나, 결과를 종류별(일정·할 일·메모) 머리글과 함께. 누르면 `DashboardView` 가 그 탭으로 옮겨 연다(일정은 그 날 목록 + 고치기, 할 일은 위 칸으로 가져와 고치기, 메모는 골라 열기). 우클릭 메뉴 '찾기'.
  - 할 일 ↔ 일정: 하루 목록 아래 '이날까지 할 일' 에서 ☐ 로 끝내거나 글을 눌러 할 일 탭에서 연다. 할 일 줄의 '일정으로' 는 그 글·기한(없으면 오늘)으로 종일 새 일정 입력을 연다(저장 전까지 만들지 않고 할 일은 그대로). 연결은 `DashboardView` 가 두 탭의 이벤트로 잇는다.
  - `TodayTab`('하루' 탭): 위에는 달력(`ScheduleMonthView` 를 끝낸 할 일도 보이게 만들어 씀. 칸마다 일정 막대, 빈 상자 할 일(그날 기한), 체크된 상자 한 일(그날 끝냄)), ◀ ▶ 로 달을 옮기고 칸이나 막대를 누르면 그날을 고른다. 아래에는 고른 날의 일정·할 일·한 일 목록(체크 상자로 끝냄/되돌림, 줄을 누르면 그 탭에서 열기). 고른 날이 오늘이면 다음 일정 카드, 집중, 안 읽은 메시지도 보이고, 오늘을 보던 중이면 자정이 지나도 오늘을 따라간다.
  - `TodoTab`: [오늘] [전체] 목록(오늘 = 기한이 오늘이거나 지난 안 끝낸 것 + 오늘 끝낸 것, 오늘 목록에서 넣으면 기한 오늘). 여러 줄 입력(Shift+Enter 줄바꿈, 붙여 넣기)을 `TodoInput` 으로 나눠 넣고, 둘 이상이면 어떻게 나뉘는지 미리 보인다. 기한 단추(달력 + 시각), 고치는 중에는 시작(기본 등록 시각, '시작 날짜 정하기'·'등록 시각으로'), ☐ 로 끝내면 그 줄 아래 메모 칸(끝낸 할 일을 누르면 메모 고치기), '정리'(기본 정리)·'AI 정리'(결과를 입력 칸에 다시 넣고 사용자가 확인 뒤 Enter. AI 가 실패하면 기본 정리 결과와 이유를 함께), '일정으로', '끝낸 n개 하루 탭으로 옮기기'(지우지 않고 `IsArchived` 로 할 일 목록에서만 치움. 다시 안 끝냄으로 바꾸면 풀림).
  - `MemoTab`('메모장' 탭): 검색 칸("회의 #업무"), 많이 쓴 태그 버튼(눌러서 검색에 넣고 빼기), 목록(고정 먼저, 남는 높이를 모두 씀), 구분선 아래 편집(본문, 태그 칸, 고정 스위치. 모든 줄의 왼쪽·오른쪽 끝을 목록 너비에 맞춤), 삭제 확인. 지금 목록(검색·태그로 거른 것)을 MD·TXT 로 내보내기 — `DashboardBinder` 가 `MemoExportService` 로 쓰고 말풍선으로 알림(누르면 폴더 열기).
  - `FocusTab`: 단계·남은 시간·진행 막대, 시작/일시정지/건너뛰기/중지, 오늘 집중 횟수, 설정(분, 긴 휴식 간격, 자동 시작).
  - `NotificationTab`: 모은 알림 최신순(안 읽은 것 ●·강조, 무시하는 대화는 [무시]), 전체 + 알림이 있는 메신저 + 기타 거르기(`SetFilter`: 머리 위 동그라미에서 앱을 골라 열기), 줄마다 앱 배지, 줄 끝 […] 로 [이 대화 무시]/[무시 풀기]·[이 앱 알림 끄기], '알림이 안 와요?' 진단. 한 줄에 다 안 보이는 알림은 커서를 0.35초 올려 두면 그 줄 바로 아래(공간이 없으면 위)에 전체 내용을 펼친다(커서를 따라다니지 않음), 누르면 읽음, 모두 읽음. 탭 이름에 안 읽은 수.
  - IMGUI 는 Layout 과 그 뒤 이벤트의 컨트롤 수가 같아야 하므로, 화면 구성을 바꾸는 동작은 `DeferredActions` 로 다음 Layout 에 적용한다.
- `SettingsView` + `SettingsPage`: 설정 창. 왼쪽 탭, 오른쪽 옵션 줄(묶음 제목, ON/OFF 스위치, 드롭다운, 슬라이더, 버튼, 단축키 입력 — 누르면 다음 조합을 받고 Esc 취소·Backspace 지우기, 거절되면 설명 자리에 이유 — 줄마다 작은 설명). 무엇을 바꾸는지는 App 이 줄마다 읽기·쓰기 함수로 넣는다. 드롭다운 목록은 다른 줄 위에 떠서 먼저 클릭을 받는다.
- `Onboarding/OnboardingView`(+ `OnboardingStep`): 첫 실행 안내 창. 화면 가운데, 쪽마다 제목·설명과 바로 바꿀 설정 줄(설정 창과 같은 `SettingsPage` 줄을 스위치·◀값▶·단추·단축키 보기로 그림, 쓸 수 없는 줄은 숨김). 건너뛰기·이전·다음·시작하기, Esc 는 건너뛰기. 끝나면 `Finished`. 줄 글은 너비를 정해 줄바꿈하고 줄 사이 간격을 둔다(가로 묶음 안 wordWrap 높이 오류 회피).
- `NotificationHeadBadgesView`: 머리 위 알림 동그라미(앱 짧은 이름 + 위에 개수 알약, 커서를 올리면 앱 이름·개수). 자리는 `HeadBadgeLayout`, 1개면 가운데·2개면 좌우 대칭·그 이상도 호를 따라 대칭. 대시보드 창보다 아래 깊이(-45).
- `SpeechBubbleView`: 캐릭터 머리 위 말풍선. 차례대로(최대 5개), 정한 시간 뒤 닫힘, 커서를 올리면 기다림, 누르면 그 알림의 동작. `BubbleMessage.WithAction` 으로 아래 줄에 작은 버튼(예: "5분 뒤")을 둘 수 있다. GUILayout 없이 직접 계산해 그린다.
- `QuickEntryView`: 화면 위쪽 가운데 한 줄 입력창. 열리면 바로 입력, Enter 저장, ESC 닫기, 저장 미리보기 한 줄.
- `IScreenPanel` + `ScreenPanelHitTester`: 같은 오브젝트의 열린 패널(말풍선, 빠른 입력창, 설정 창) 위에서 클릭을 받는다.
- `ContextMenuHitTester`: CocoaLib `DesktopHitTesterBehaviour`. 메뉴가 열린 동안 화면 어디든 Hit 이라 창이 클릭을 받는다(메뉴 항목 클릭, 바깥 클릭으로 닫기). 닫혀 있으면 판정에서 빠진다.

### App
- `AppBootstrap` (씬에 하나): `JsonScheduleRepository`·`JsonTodoRepository`·`JsonMemoRepository`·`BackupService`·`AlarmPlanner` 생성, 저장소 `Changed` 때 알람 재계산, 다음 알람 시각을 기억해 매 프레임 비교 → 시각이 되면 `Rebuild`(오래 지난 알람 거르기) 후 `CollectDue` → 캐릭터 `Alarm`. 다른 컴포넌트는 `Schedules`·`Todos`·`Memos`·`Backup` 으로 받는다. 드라이브 동기화(`DriveSyncRunner`)도 만들고 매 프레임 `Tick`, 설정이 `SetDriveSyncEnabled`·`SyncDriveNow` 로 다루며 결과는 `DriveSyncCompleted`('지금 맞추기'만 말풍선). 인스펙터 메뉴 '테스트 알람 일정 추가 (1분 뒤)'로 확인. 메시지 알림 폴링은 알림 수집 작업 때 붙인다.
- 폴링 주기·알람 타이머는 CocoaLib `Scheduler`, 종료 시 저장은 `AppLifecycle`에 연결한다.
- `AppLocalization`(씬에 하나, 가장 먼저): CocoaLib `Localizer` 를 미리 읽기 모드로 시작(테이블 "UI", 대체 언어 영어)하고 `Texts` 의 공급자가 된다. 시작 언어는 고른 언어(저장) → Windows 언어 → 영어. 준비 전에는 키가 보이므로 시작 인사 등은 `Texts.IsReady` 를 기다린다.
- `SettingsController` + `AppSettings`: 설정 창의 줄을 만들고 적용·저장한다. 언어(Localizer 저장), 모니터·시작 시 실행·항상 위(DesktopWindow 저장), 위치 초기화, 자율 행동, 일정 임박 연출, 작업 표시줄에 붙이기, 캐릭터 크기, UI 크기, 글자 크기, 백그라운드 음소거, 알림(수집·앱·내용·집중 중 조용히·재촉 간격), 자동 백업(SaveManager `app_settings`), 볼륨(SoundManager 저장). 트레이 메뉴 글을 현재 언어로 바꾸고 '설정'·'위치 초기화'를 단다(라이브러리 기본 위치 초기화는 주 모니터 가운데라 숨김). 첫 실행 안내: `HasSeenOnboarding` 이 false 면 시작할 때 5쪽(인사·언어 / 캐릭터 다루기 / 한 줄 입력·단축키 / 메시지 알림 / 시작 시 실행·자동 백업)을 열고, 끝내거나 건너뛰면 기록한다. 설정 > 일반의 '안내 다시 보기' 로 다시 연다.
- `AlarmRinger`: 알람 소리. 일정의 `AlarmSound`(빈 글 = 설정의 기본 소리, "none" = 소리 없음)를 `AppAudio` 로 한 번, 또는 설정 '확인할 때까지 울리기' 면 15초마다 최대 3분 다시 울린다. 말풍선 클릭·"확인"·"N분 뒤" 로 멈춘다(`BubblePresenter`). 울리는 동안은 백그라운드 음소거를 푼다.
- `ImminentController`: 15초마다 `UpcomingSchedule` 로 시작 N분 전(설정 `ImminentMinutes`, 기본 10, 0 이면 끔) 안의 시간 일정을 찾아, 들어올 때 한 번과 3분마다 캐릭터 `imminent`(시계 보며 안절부절)를 `CharacterDirector.PlayImminent` 로 재생한다. 말풍선은 없다(알람 몫). 쉬는 중 등으로 못 했으면 다음 확인 때 다시 시도.
- `BackupController`: 자동 백업이 켜져 있으면 시작할 때와 한 시간마다 마지막 자동 백업이 20시간보다 오래됐으면 만든다. 설정 '백업' 탭의 지금 백업·백업 고르기·되돌리기(5초 안에 두 번 눌러야 함)·폴더 열기를 맡고 결과를 말풍선으로 알린다(누르면 폴더 열기). 같은 백업 탭의 캘린더 파일(.ics) 내보내기·가져오기·가져오기 폴더 열기도 맡는다(`ScheduleIcsService`).
- `AppAudio`: CocoaLib `SoundManager` 로 전체 볼륨(Master), 백그라운드 음소거(포커스를 잃으면 AudioListener 볼륨 0, 저장값은 그대로), UI 소리(`UiControls.SoundRequested`, 종류 `UiSound` 마다 하나. 한 프레임에 여럿이면 결과 소리 하나만, 같은 소리는 최소 간격을 둠), 캐릭터 애니메이션마다 짝지은 소리들 중 하나를 랜덤으로(`Chance` 확률, `Delay` 로 동작에 맞춤, 반복 동작은 `RepeatSeconds` 바퀴마다 다시 고름, 애니메이션이 바뀌면 멈춤. 몸짓 소리는 `ArtSource/Sound/build_motion_sfx.py`), 새 메시지 알림과 집중 단계 끝 소리(겹치면 단계 끝만). 단추·고양이·알림 소리는 설정에서 따로 끄며 일정 알람에는 영향이 없다. 소리 파일은 `Assets/Audio/Sfx`, `ArtSource/Sound/build_sfx.py` 로 다시 만든다. 알람 소리(`IAlarmSounds`): 코드로 만든 기본 소리 `AlarmTones`(차임·삐삐삐·부드러운 종)에 인스펙터의 Alarm Library(CocoaLib `SoundLibrary`)의 SoundDefinition 을 더한 목록. 기본 소리는 설정 `AlarmSound`.
- `TrayController`(App 오브젝트): 트레이로 보내기. 캐릭터 오브젝트를 끄고 화면 UI(창·말풍선·메뉴·빠른 입력·안내와 그 히트 테스터)를 꺼 투명 창 전체를 클릭 통과로 만든다. 알람·알림 모으기·백업은 계속 돈다. 트레이 아이콘 왼쪽 클릭, 트레이 메뉴 '캐릭터 보이기', 단축키, 일정 알람(울리기 직전 `AppBootstrap.AlarmTriggering`)이면 다시 나온다. 트레이 아이콘이 없으면(등록 실패·꺼짐) 숨기지 않는다(에디터는 인스펙터 트레이 모의 메뉴로 되돌릴 수 있어 허용). 꺼진 패널은 `ScreenPanelHitTester` 판정에서 빠진다.
- 종료: 우클릭 메뉴의 종료는 `TrayController.RequestQuit` → 설정 '종료를 누르면'(`AppSettings.QuitAction`: 0 묻기, 1 트레이, 2 바로 종료)에 따라 `QuitPromptView`(트레이로 보내기 / 종료 / 취소, 다음부터 묻지 않기)를 띄우거나 바로 처리한다. 트레이 메뉴의 종료는 늘 바로 끝낸다. 우클릭 메뉴에 '트레이로 보내기' 도 있다.
- 트레이 툴팁: `TrayController` 가 몇 초마다 '앱 이름 / 24시간 안의 다음 일정(오늘이면 시각, 아니면 날짜와 시각) / 안 읽은 알림 수 / (숨김) 클릭하면 다시 보임' 을 만들어 바뀐 때만 `DesktopTray.Show(tooltip, IconPath)` 로 넣는다. Windows 툴팁은 127자까지라 `TrayTooltip.Compose`(Core) 가 가장 긴 줄부터 '…' 로 줄인다. DesktopWindow 가 트레이를 다시 띄우며 기본 문구로 돌려도 다음 확인 때 되돌린다. 툴팁은 지금 상태만 보일 뿐 아무것도 저장하지 않는다.
- 시작할 때 트레이로: 설정 `AppSettings.IsStartInTray` 가 켜져 있으면 트레이 아이콘이 뜨는 대로(`CanHide`) 숨긴다. 일정 시간(기본 10초) 안에 아이콘이 뜨지 않으면 되돌릴 길이 없으므로 숨기지 않고 보인다.
- 숨기기 연출과 첫 안내: `CharacterVanishEffect`(캐릭터 오브젝트)가 숨길 때 웅크렸다 작업 표시줄로 쏙 들어가고(세로 크기·투명도), 꺼낼 때 쏙 올라온다(시트 그림은 그대로). 처음 숨길 때는 `TrayHintView` 로 꺼내는 법(트레이 아이콘 한 번 클릭, 안 보이면 ^, 단축키, 알람이면 저절로)을 한 번 알리고 [숨기기] 를 눌러야 숨긴다(`AppSettings.HasSeenTrayHint`). 더블 클릭보다 쉬운 한 번 클릭을 그대로 쓴다. 시작할 때 트레이로는 연출 없이 숨긴다.
- `WorkModeController`(App 오브젝트) + `WorkModeSettings`("work_mode"): 설정 '업무' 탭(업무 모드, 출근·퇴근 30분 단위, 일하는 요일, 휴식 시간 1·2, 출근 인사, 퇴근 정리, 업무 시간 밖엔 쉬기). 5초마다 `WorkHours` 로 시간대를 보고, 업무 밖으로 넘어가면 퇴근 정리(내일 첫 일정, 오늘까지인 남은 할 일 + '내일로 넘기기'), 업무로 들어오면 `BubblePresenter.BriefToday(출근 인사)`. 앱을 켠 순간의 시간대로는 인사하지 않는다.
- 휴식 모드: 우클릭·트레이 메뉴 '휴식하기/깨우기'(수동) 또는 휴식 시간대·업무 밖(자동). 수동 상태는 다음 시간대가 바뀔 때까지. 휴식 중: `CharacterDirector.SetModeResting`(엎드려 졸기), `NotificationController.IsPaused`(수집·재촉 멈춤, 풀면 "자리 비운 사이 n개"), `AppBootstrap.IsAlarmHeld`(알람을 울리지 않고 모아 둠 → 깰 때 `TakeHeldAlarms` 로 말풍선 하나). 트레이 툴팁에 '휴식 중'.
- `AiController` + `AiSettings`("ai_settings", 키는 `AiKeyStore`): 설정 'AI' 탭. 방식 목록은 비용별: 무료(기본 정리 = 기본값, 내 PC 의 AI `OllamaClient`(127.0.0.1:11434, HttpClient), Gemini 무료 키) → 구독(Claude Pro/Max `ClaudeCodeClient` = `claude -p`, ChatGPT `CodexClient` = `codex exec`, 둘 다 `CliRunner` 로 빈 임시 폴더에서 표준 입력으로 실행하고 ANTHROPIC_API_KEY·CODEX_API_KEY 는 지워 API 결제로 새지 않게) → 종량제(Claude·GPT API 키) → 사용 안 함. 고른 방식에 필요한 줄만 보인다(설치 확인·안내·다시 찾기, 키(●)·모델, 정리 양식, 연결 확인). `ITodoOrganizer` 로 할 일 탭에 붙는다(`DashboardBinder` → `DashboardView.SetTodoOrganizer`).
- 비밀 모드: `SecretGate`(씬 맨 위 따로 된 오브젝트, 가장 먼저 Awake)가 잠금 기록이 있으면 App·UI·캐릭터 오브젝트를 꺼 둔 채 `SecretPasswordView` 로 비밀번호를 받고(키 유도는 작업 스레드, 세 번 넘게 틀리면 기다림 증가, '비밀번호를 잊었어요' 두 번 → 데이터 지우고 새로 시작), 맞으면 `SecretVault.Unlock` 뒤 다시 켠다. 잠금 화면 글은 현지화 전이라 Windows 언어로(한국어/영어). `SecretModeController`(App 오브젝트)가 설정 '보안' 탭(시작할 때 비밀번호 켜기·끄기, 비밀번호 바꾸기)을 맡고 백업 파일도 함께 다시 쓴다.
- `CharacterPlacement`(캐릭터 오브젝트): 작업 표시줄에 붙이기(놓으면 작업 영역 바닥으로 떨어짐, 끄면 놓은 자리), 위치 초기화(출력 모니터 오른쪽 아래, 작업 표시줄 위), 크기 배율(발 높이 유지), 걸을 범위. 발은 스프라이트 피벗(부품 시트가 모든 프레임 피벗을 발 밑에 둠). 옮긴 뒤 `DesktopWindow.SaveNow`. 창 배치가 끝나면(`DesktopWindow.LayoutCompleted`, 이미 끝났으면 `IsLayoutReady`) 붙이기가 켜져 있을 때 바닥에 세우고 저장한다. 처음 적용·모니터 배치 변경·창 설정 변경 모두 이 이벤트로 오며, 다른 모니터로 옮길 때의 위치 초기화도 그 배치가 끝난 뒤에 한다.
- `CharacterAmbient`(캐릭터 오브젝트): 서 있을 때 12~40초마다 스스로 움직인다. 자율 행동이 켜져 있으면 걷기(작업 영역 안, 걷는 방향으로 몸을 돌리고 멈춘 뒤에도 유지)도 하고, 꺼져 있으면 제자리 딴짓만. 딴짓은 `Idle Actions`(groom_paw, groom_tail, ear_flick, shake_off, yawn_small, eye_rub, nod_off, sleeve_fix, hair_fix)에서 가중치로 고르고 같은 것을 연속으로 고르지 않으며, 밤(22~6시)에는 졸린 딴짓 비중을 올린다. 커서가 가까우면 `look_left`/`look_right` 로 쳐다본다(그림 기준 방향이라 뒤집혀 있으면 반대 클립을 골라 화면에서 커서 쪽을 봄). 시트에 없는 애니메이션은 건너뛴다(제작 인계: 프로젝트 문서 `claude/neko-idle-actions-handoff.md`). 다른 반응이 시작되면 그쪽이 우선.
- `CharacterMenuPresenter`: `CharacterPointer.RightClicked` → 메뉴(빠른 입력, 일정 보기·추가, 할 일 보기, 찾기, 메모 보기·쓰기, 집중 시작 또는 남은 시간·일시정지·건너뛰기·중지, 구글 캘린더에 올리기, 설정, 애니메이션 목록(개발용, 에디터에서만), 종료) → `ContextMenuView.Open`. 연결한 것만 나온다. 끄는 중에는 열지 않고, 종료는 `DesktopWindow.Quit`(설정·위치 저장 후 종료).
- `NotificationController`: 3초마다 `WpnDatabaseNotificationSource` → `NotificationInbox.Pull`·`SyncRead`. 새 알림이면 캐릭터 `notify` + 말풍선(앱 · 보낸 사람, 내용 / 여러 개면 개수, 누르면 알림 탭). 안 읽은 알림이 남으면 설정 간격(기본 10분)마다 `notify_poke` + "아직 안 봤지?". 켠 직후 이미 있던 알림은 "자리 비운 사이 n개" 한 번. 고르지 않은 앱과 무시하는 대화(`IgnoreList`)는 목록에만 남기고 바로 읽음. 집중 중 조용히면 집중 단계 동안 모았다가 끝날 때 한 번. 안 읽은 수가 바뀌면 머리 위 동그라미(`BubblePresenter.HeadBadges`)를 다시 센다.
- `DashboardBinder`: `DashboardView` 에 저장소·타이머·받은 알림을 묶고 창 여는 함수를 모은다. 열 때 `DesktopWindow.Focus` 로 바로 입력할 수 있게 한다.
- `FocusController`: `FocusTimer` 를 매 프레임 `Tick`, 설정은 `SaveManager` 키 `focus_settings`. 휴식이 시작되면 디렉터에 쉬는 중을 알리고, 끝나거나 중지하면 깨운다.
- `BubblePresenter`: 말풍선 위치를 캐릭터 머리 위에 맞추고, 알람(제목·시작 시각·실제 남은 시간 또는 시작했음, 30초, 누르면 일정 창, "5분 뒤"·"10분 뒤" 다시 알림 → `AppBootstrap.Snooze`), 집중 끝·휴식 끝, 구글 연동 결과, 시작 때 오늘 일정 요약(반복 일정 포함, 남은 할 일 수)을 짧은 반말로 띄운다.
- `HotkeyController`: 전역 단축키를 한곳에서 받는다 — 빠른 입력(기본 Ctrl+Alt+Space), 일정 창 열기·닫기(기본 Ctrl+Alt+D), 찾기(기본 Ctrl+Alt+F). 조합은 `AppSettings` 에 "Ctrl+Alt+Space" 글로 저장하고 `SettingsController` 가 넣는다. 두 동작이 같은 조합이면 거절, 설정 창이 키를 받는 동안(`HotkeyCapture.IsActive`)은 멈춘다.
- `QuickEntryController`: 전역 단축키(HotkeyController) 또는 메뉴 '빠른 입력'으로 입력창을 열고 창을 앞으로 가져온다. 일정(시간 일정은 10분 전 알람, #태그는 일정 메모에, 반복 낱말은 반복 규칙으로)·할 일·메모로 저장하고 말풍선으로 알린다.
- `CharacterDirector`(캐릭터 오브젝트): 반응 우선순위. 드래그 중 > 알람 > 쉬는 중(집중 휴식·자리 비움, 엎드려 졸기, 클릭 무시) > 클릭 반응. 드래그 중 알람은 내려놓은 뒤 재생. 자리 비움은 PC 입력이 5분(설정) 없으면 졸고 입력이 오면 일어난다.
- `CharacterDesktopController`: `DesktopWindow.DragStarted`/`DragEnded` → 디렉터 `BeginDrag`/`EndDrag`, `DesktopDragHandle.Clicked` → Idle·Walk 중이면 누른 부위의 `touch_head`/`touch_body`/`touch_tail`, 그 밖에는 Interact 를 디렉터 `PlayTouch` 로. 커서는 `DesktopSpace.TryGetCursor`(운영체제 좌표)로 읽는다.
- 창: 씬의 CocoaLib `DesktopWindow`(Overlay 모드). 트레이 메뉴: 설정, 위치 초기화(앱 항목), 항상 위, 작업 표시줄에 표시, 클릭 통과, 불투명도, Windows 시작 시 실행, 종료(내장 항목, 글은 현재 언어).

## 3. 런타임 흐름

```
[알림]  NotificationController (3초 폴링) → WpnDatabaseNotificationSource.Fetch (wpndatabase.db, Id > LastId)
          → NotificationInbox (중복 제거, 앱 분류) → SyncRead (알림 센터에서 사라짐 = 읽음)
          → 새 알림: CharacterDirector.PlayNotify(notify) + 말풍선 / 안 읽음이 남으면 간격마다 notify_poke
          → NotificationTab 목록 갱신

[일정]  UI 편집 → IScheduleRepository.Upsert → 즉시 파일 저장 → Changed → AlarmPlanner.Rebuild·화면 갱신
        우클릭 메뉴 '구글 연동' → NeedsGooglePush 인 일정을 구글 캘린더에 추가·수정 → MarkGooglePushed, PendingGoogleDeleteIds 를 구글에서 삭제 → MarkGoogleDeleted
          → AlarmPlanner 재계산 → Scheduler 예약
          → 시각 도래 → EventBus: AlarmTriggered → Character: Alarm 반응

[창]    CocoaLib DesktopWindow: 커서가 움직이거나 0.15초마다(Overlay 는 최소 0.05초 간격) 히트 테스터에 묻는다
          → PixelAlphaHitTester(캐릭터 불투명 픽셀), ContextMenuHitTester(메뉴 열림), DashboardHitTester(창 위) 중 하나라도 Hit 이면 클릭을 받고, 아니면 클릭 통과
[입력]  캐릭터 누름 → DesktopDragHandle: 문턱 넘으면 끌기(DragStarted → hang_start → Hang, DragEnded → hang_end → Idle), 아니면 Clicked → 부위별 터치(머리·몸·꼬리) 또는 Interact
        캐릭터 우클릭 → CharacterPointer.RightClicked → CharacterMenuPresenter → ContextMenuView → DashboardBinder(창) / FocusController / AppBootstrap(구글)

[할 일] TodoTab·빠른 입력 → ITodoRepository.Upsert → 즉시 파일 저장 → Changed → 목록 갱신
[백업]  BackupController(시작·매시) → BackupService.TryCreate(auto) / 설정 '되돌리기' → 지금 상태 자동 백업 → SyncRestore(수정 시각 올리기·지운 표시) → 세 저장소 Replace → Changed → 알람·화면 갱신
[동기화] DriveSyncRunner(시작 5초·10분마다·변경 30초 뒤·'지금 맞추기') → DriveSyncService: 목록 → 바뀐 기기 파일 받기 → SyncEngine → 세 저장소 ApplySync → Changed → 알람·화면 갱신 → 이 PC 파일 올리기
[메모]  MemoTab 저장 → IMemoRepository.Upsert(태그 정리) → 즉시 파일 저장 → Changed → 목록·태그 버튼 갱신
[집중]  FocusController.Update → FocusTimer.Tick → 휴식 시작: CharacterDirector.SetFocusResting(true) → doze_start → Doze
                                              → 휴식 끝·중지: SetFocusResting(false) → doze_end → Idle
[자리]  CharacterDirector: IUserActivity.IdleTime ≥ 5분 → 졸기, 입력이 오면 일어나기
```

## 4. 투명 창 설정 (CocoaLib Desktop)

- 메인 씬(`SampleScene`) 구성
  - `DesktopWindow`: Overlay 모드, 끌기 대상 = `Neko_parts`
  - `Neko_parts`: `SpriteSheetAnimator`, `CharacterAnimator`(Idle·Walk·Hang·Doze 반복, Alarm·Interact(`touch_head`) 한 번), `DesktopDragHandle`, `CharacterPointer`, `CharacterBodyRegions`, `CharacterDirector`, `CharacterDesktopController`, `CharacterPlacement`, `CharacterAmbient`
  - `App`: `AppBootstrap`, `FocusController`(둘 다 캐릭터의 `CharacterDirector` 연결), `AppLocalization`, `SettingsController`, `AppAudio`, `NotificationController`
  - `UI`: `ContextMenuView`, `ContextMenuHitTester`, `DashboardView`, `DashboardHitTester`, `DashboardBinder`, `CharacterMenuPresenter`, `SpeechBubbleView`, `QuickEntryView`, `ScreenPanelHitTester`, `BubblePresenter`, `QuickEntryController`, `SettingsView`
- Input System: `Assets/Settings/InputSystem.inputsettings.asset`(프로젝트 설정으로 등록), Background Behavior = Ignore Focus. 창이 포커스를 잃어도 우클릭을 받기 위해서다.
- 씬 구성: `GameObject > Cocoa > Lib > Desktop Pet Setup` 으로 `DesktopWindow` 를 만들고 카메라를 투명 배경(Solid Color, 알파 0)·직교·HDR 끔으로 맞춘다. `DesktopWindow` 기본 설정의 모드는 `Overlay`, `Overlay Drag Target` 은 캐릭터.
- 프로젝트 설정: `Cocoa > Lib > Desktop > 프로젝트 설정 점검` 의 `필수 항목 고치기`. DXGI flip model 끔, Windowed, Run In Background, Graphics API D3D11 우선, 카메라 알파 0, URP HDR 끔을 점검한다(그래픽 API 변경은 확인 후 따로 고침).
- 에디터: 게임 뷰를 창으로 보는 모의 모드. 초록 테두리 = 클릭 받음, 회색 = 통과. 인스펙터에서 트레이 메뉴를 눌러 볼 수 있다.
- 종료: 트레이 메뉴 `종료` 또는 캐릭터 우클릭 메뉴 `종료`. 작업 표시줄 숨김은 트레이 아이콘이 있을 때만 적용된다.

## 5. 현지화

- 패키지: `com.unity.localization`(1.5.x) + CocoaLib `Localization` 모듈. Player Settings 의 Scripting Define Symbols(Standalone)에 `COCOALIB_LOCALIZATION_PRELOAD` 를 둔다(미리 읽기 모드, `Cocoa > Lib > Localization > 조회 모드` 메뉴와 같은 기호).
- 원본은 `Assets/Localization/UI.csv` 하나. 첫 줄 `key, ko, en, …`, 그 아래 키마다 한 줄. 저장하면 `LocalizationCsvSync`(에디터)가 Locale·Localization Settings·String Table Collection "UI" 를 만들고 키를 추가·수정·삭제한다. 손으로 돌리려면 `Tools > Neko Schedule > 문자열 동기화`.
- 새 글: CSV 에 키를 더하고 코드에서 `Texts.Get("키")` 또는 `Texts.Format("키", 값…)`. 자리 표시는 `{0}`, `{1}`(언어마다 순서를 바꿔도 된다). 날짜는 `format.*` 키에 .NET 서식(`/`, `:` 는 `'/'`, `':'` 로 감쌈)을 적고 `Texts.FormatDate`.
- 키 이름: `영역.항목`(예: `schedule.error.title`, `bubble.alarm.now`, `settings.ambient.desc`). 말풍선(`bubble.*`)은 캐릭터 말투(도도하고 졸린 반말)로 옮긴다.
- 한국어·영어·일본어·중국어(간체·번체)는 모든 키가 있어야 한다(`LocalizationCsvTests`). 나머지 언어의 빈 칸은 영어로 보인다.
- 테스트는 `KoreanTextsSetUp` 이 CSV 의 한국어 열을 `Texts` 에 넣고 돌린다.
- 빠른 입력·날짜 칸의 입력 해석(내일, 오후 3시 …)은 아직 한국어 낱말만 알아듣는다. 숫자 형식(12/24, 14:30)은 모든 언어에서 된다.

## 6. 작업 순서 (출퇴근 1회 단위)

1. 구조 골격: asmdef, Core 계약, 이 문서 ✅
2. Core: `NotificationInbox`, `NotificationAppResolver` + EditMode 테스트 ✅
3. Core: `AlarmPlanner` + EditMode 테스트 ✅
4. 창: 투명·최상위 — CocoaLib `DesktopWindow` 로 교체, 빌드 검증 대기
5. 창: 클릭 통과 — CocoaLib `PixelAlphaHitTester` + `ContextMenuHitTester`, 빌드 검증 대기
6. Character: 스프라이트 표시 + Idle/Drag
   - 6-1. 동작 연결(`CharacterAnimator`) + 우클릭 메뉴(애니메이션 목록, 종료) — 코드 완료, 씬 구성·검증 대기
   - 6-2. 클릭 반응(`Interact`), 드래그 매달림(`Hang`) — `CharacterDesktopController` + 부위별 반응(`CharacterBodyRegions`) 코드 완료, 씬 구성·검증 대기
7. Data: `JsonScheduleRepository` — 코드 완료(`ScheduleBook` EditMode 테스트 포함), 검증 대기
8. App: `AppBootstrap` 조립 — 일정 저장소 + 알람 → 캐릭터 `Alarm` 코드 완료, 씬 구성·검증 대기
9. 구글 캘린더 올리기(연동 메뉴, OAuth 로그인, 추가·수정·삭제) — 코드 완료(`GoogleEventBody` 테스트 포함), Google Cloud 설정·검증 대기
10. 메모 + 태그 검색 — 코드 완료(`MemoTests`), 검증 대기
11. 집중 타이머 — 코드 완료(`FocusTimerTests`), 검증 대기
12. UI: 일정·메모·집중 창(IMGUI 첫 버전) — 코드 완료(`DateTimeInputTests`), 한글 입력·사용성 검증 대기
13. 캐릭터 반응 우선순위·자리 비움 — `CharacterDirector` 코드 완료, 검증 대기
14. 말풍선(알람·집중·구글·오늘 요약) — 코드 완료, 검증 대기
15. 빠른 입력 + 전역 단축키 — 코드 완료(`QuickEntryParserTests`), 검증 대기
16. 현지화(14개 언어, CSV → String Table) — 코드·CSV 완료(`LocalizationCsvTests`), 패키지 설치·동기화·검증 대기
17. 하늘색 테마 + UI 크기 배율 — 코드 완료, 검증 대기
18. 설정 창(언어, 모니터, 시작 시 실행, 항상 위, 위치 초기화, 자율 행동, 캐릭터 크기, 작업 표시줄에 붙이기, 볼륨, 백그라운드 음소거, UI 크기) — 코드 완료, 검증 대기
19. 알림 수집 B안(wpndatabase) — 코드 완료(`ToastPayloadTests`, `NotificationInboxTests` SyncRead), 슬랙·카카오톡이 잡히는지 실제 PC 검증 대기
20. 슬랙·카카오톡이 Windows 알림을 안 쓰면 앱별 방식 — 창 신호(자체 팝업·작업 표시줄 깜빡임)로 코드 완료(`MessengerSignalTests`), 카카오톡 실제 PC 진단 기록 확인 대기(docs/MESSENGER_SIGNALS.md)
21. 모바일 연동 1 — Core 동기화 형식(`SyncId`, 지운 표시, `SyncMerge`, `ApplySync`, `SyncDocument`) + EditMode 테스트(`SyncMergeTests`, `SyncBookTests`) ✅
22. 모바일 연동 2 — PC 구글 드라이브 동기화(`drive.appdata`, 설정 스위치, 비밀 모드 암호화, 백업 되돌리기 보정) + EditMode 테스트(`SyncEngineTests`, `SyncRestoreTests`) ✅ — PC 두 대 사이 실제 검증은 남음
23. 모바일 연동 3 — 모바일 1차. 네 단계로 나눈다
    - 23-1 뼈대: 어셈블리 플랫폼 분리, Mobile·Mobile.UI, 모바일 씬·빌드 메뉴, 하루 화면(보기 + 할 일 끝내기), Core `DayAgenda` ✅
    - 23-2 모바일 구글 로그인(PKCE, 비밀 키 없음) + 드라이브 동기화(동기화 비밀번호 포함), 설정 화면, 여러 날 일정 시각 표시: PC 일정이 폰에 보임 — 코드 완료, 구글 클라이언트·딥링크 설정과 기기 확인 남음
    - 23-3 아래 탭(하루·달력·할 일), 월 달력(칸마다 일정 제목, 누르면 그날), 일정 쓰기·고치기·삭제(두 번 눌러 삭제), 할 일 화면(추가·끝내기·하루 탭으로 옮기기), 하루 화면 한 줄 입력(날짜·시각 있으면 일정, 없으면 그날 할 일) — 코드 완료, 확인 남음
    - 23-4 로컬 알림(Unity Mobile Notifications 2.4.3, `MobileAlarmNotifier` + Core `AlarmSchedule`) — 코드 완료, 기기 확인 남음
24. 모바일 연동 4 — 공유. 세 단계로 나눈다
    - 24-1 일정마다 공유 스위치(PC·휴대폰) + 공유 캘린더 올리기(`calendar.app.created`, 자동 30초) + 초대는 구글 캘린더 설정 열기 — 코드 완료, 확인 남음
    - 24-2 PC .ics 보내기·받기: 일정 편집 [보내기]·설정 '공유 일정 보내기' → 메모·알람 뺀 .ics 를 만들고 탐색기에서 골라 보여 줌(`App/IcsSender`, 카톡·메일에 끌어다 놓기). 가져오기 후보에 바탕화면·카카오톡 받은 파일 추가, 이 앱이 보낸 같은 일정(UID)은 새로 늘지 않고 고침 — 코드 완료, 확인 남음
    - 24-3 안드로이드 공유 시트: 일정 고치기 [보내기] → 메모·알람 뺀 .ics 를 앱 캐시에 쓰고 `ACTION_SEND` 공유 시트(`Plugins/Android/IcsShare.java`, 읽기 전용 `IcsFileProvider` — androidx 없이). 받기는 VIEW·SEND(text/calendar 등) intent-filter 로 이 앱을 고르면 포커스를 받을 때 `ScheduleIcsService.TryImportText` 로 넣고 아래 알림(`MobileToast`)으로 알린다. 매니페스트 항목은 빌드 때 `AndroidManifestPatcher` 가 넣는다. 아이폰은 하지 않음 — 코드 완료, 기기 확인 남음
25. 모바일 연동 5 — 폰 기능 채우기. 같은 Wi‑Fi 직접 연결은 뺐다(2장 '모바일 연동')
    - 25-1 폰 메모장·찾기 탭: 아래 탭을 하루·달력·할 일·메모장·찾기 다섯으로. 메모장은 검색 줄(`MemoQuery`, #태그)과 목록(고정 먼저), `MemoEditScreen` 에서 본문·태그·고정·삭제(두 번 누름). 찾기는 데스크톱과 같은 `GlobalSearch` 로 종류별 결과, 누르면 일정 고치기·할 일 탭·메모 고치기 — 코드 완료, 확인 남음
    - 25-2 안드로이드 홈 위젯과 바로가기: 위젯은 `Plugins/Android/NekoWidget.java`(RemoteViews, 의존성 없음)가 오늘 묶음을 그리고, C# `MobileWidget` 이 알림 다시 예약과 같은 때 7일 치 글(머리줄 + 일정·할 일 6줄, 제목만)을 넘긴다. 날짜가 바뀌면 30분마다 다시 그려 다음 날 묶음으로. receiver·레이아웃·크기 정보는 빌드 때 `AndroidManifestPatcher` 가 res 에 쓴다. 바로가기는 동적 바로가기(`NekoShortcuts.java`, 새 일정·새 할 일·새 메모, 앱 언어 이름)이고 그것으로 열리면 그 화면을 연다(`MobileShortcuts`) — 코드 완료, 기기 확인 남음

## 7. 컨벤션

- 루트 네임스페이스 `DesktopSchedule`, 하위는 폴더 구조를 따른다 (`DesktopSchedule.Core.Notification`).
- Allman, private 필드 `_camelCase`, 설명 주석 `//==`, region 순서 Nested Types → Constants → Static → Fields → Events → Properties → Initialization → Public API → Private Helpers.
- ID는 `long`, 이벤트 이름은 과거형 (`NotificationReceived`, `AlarmTriggered`).
