# 아키텍처

캐릭터가 Windows 바탕화면 위에 떠서 일정·알람·안 읽은 알림(Slack, PC 카카오톡 등)을 알려주는 앱의 전체 구조. 세부 결정은 만들면서 확정하고 이 문서를 갱신한다.

## 1. 어셈블리 구성

```
ArtSource/                       Unity 가 가져가지 않는 원본 (PixelLab 원본, 시트 생성 스크립트)
└─ Character/Neko/
Assets/
├─ Art/
│  └─ Character/Neko/            부품 시트 (Neko_parts.png + .json → Neko_parts.asset), 타임라인 (Neko_timeline.asset)
├─ Scripts/
│  ├─ Core/              DesktopSchedule.Core              순수 C# (noEngineReferences)
│  ├─ Data/              DesktopSchedule.Data              저장소 구현 (CocoaLib Save)
│  ├─ Platform.Windows/  DesktopSchedule.Platform.Windows  Win32 오버레이, 알림 수집
│  ├─ Character/         DesktopSchedule.Character         캐릭터 상태·애니메이션
│  ├─ UI/                DesktopSchedule.UI                캘린더·알림 목록 UI
│  └─ App/               DesktopSchedule.App               컴포지션 루트 (부트스트랩)
└─ Tests/
   └─ EditMode/          DesktopSchedule.Tests.EditMode    Core 단위 테스트
```

의존 방향 (화살표 = 참조):

```
App ──► Data ─────────────┐
 │  ──► Platform.Windows ─┤
 │  ──► Character ────────┼──► Core
 │  ──► UI ───────────────┘
 └────► CocoaLib (Data, Character, UI도 필요 시 참조)
Tests.EditMode ──► Core
```

- **Core**는 아무것도 참조하지 않는다. 도메인 모델과 인터페이스(계약)만 둔다. UnityEngine도 참조하지 않으므로 EditMode 테스트로 전부 검증 가능하다.
- **Character / UI / Data / Platform.Windows**는 서로 참조하지 않는다. 서로 알아야 할 일은 Core 모델 + CocoaLib `EventBus` 메시지로 주고받는다.
- **App**만 구현체를 알고 조립한다. 씬에 배치된 부트스트랩 하나가 모든 서비스를 생성·연결한다.
- 모든 asmdef는 `autoReferenced: false`. Assembly-CSharp에 코드를 두지 않는다.

## 2. 모듈별 책임

### Core
| 영역 | 타입 | 설명 |
|---|---|---|
| Common | `IClock`, `SystemClock` | 현재 시각 주입 (테스트에서 시간 고정) |
| Notification | `NotificationItem`, `NotificationApp`, `INotificationSource` | 플랫폼과 무관한 알림 모델, 폴링 수집 계약 |
| Schedule | `ScheduleEntry`, `IScheduleRepository` | 일정 모델, 저장소 계약 |
| Platform | `IDesktopOverlay` | 투명·최상위·클릭 통과 창 제어 계약 |
| Interaction | `ContextMenuItem` | 우클릭 메뉴 항목 모델 (표시 글자, 선택 표시, 구분선, 실행할 일) |
| Notification | `NotificationInbox` | 중복 제거, 최신순 정렬, 앱별 안 읽은 수, 용량 제한(읽은 것부터 밀어냄) |
| Notification | `NotificationAppResolver` | 원본 앱 식별자(AUMID 등) 키워드 포함 검사로 `NotificationApp` 분류 |
| Schedule | `AlarmPlanner` | 다음 알람 시각·지연 계산, 도래 알람 수집. 울린 알람은 (Id, 시각)으로 기억, 꺼져 있던 동안 지난 알람은 유예 10분 이내만 울림 |

### Data
- `JsonScheduleRepository : IScheduleRepository` — CocoaLib `SaveManager` + `FileSaveStorage`로 로컬 JSON 저장.
- 추후 모바일 연동 시 Google Drive appDataFolder 동기화 구현을 같은 인터페이스 뒤에 추가한다.

### Platform.Windows
- `WindowsDesktopOverlay : IDesktopOverlay` — user32 (`SetWindowLong`, `SetWindowPos`, `GetCursorPos`) + dwmapi (`DwmExtendFrameIntoClientArea`).
- `NullDesktopOverlay` — 에디터·비지원 환경용. 아무것도 하지 않는다.
- 알림 수집 구현 (프로토타입으로 결정):
  - A안 `UserNotificationListener` (WinRT): 패키지 ID가 필요해 Unity에서 직접 호출이 어렵다 → 별도 .NET 헬퍼 프로세스 + IPC.
  - B안 `wpndatabase.db` (SQLite) 읽기 전용: ID 불필요, 비공식 포맷.
- P/Invoke 호출부는 `#if UNITY_STANDALONE_WIN && !UNITY_EDITOR`로 감싸고, 에디터에서는 Null 구현이 선택되도록 팩토리에서 분기한다.

### Character
- 그림은 CocoaLib `SpriteSheetAnimator`(스프라이트 시트 애니메이션)로 그린다.
- 리소스: `Assets/Art/Character/Neko/` (132x136, 발 밑 피벗 x=57 y=130, Point 필터). 원본과 재생성 방법은 `ArtSource/Character/Neko/README.md`.
- 아이들: CocoaLib 타임라인(`Neko_timeline.asset`)이 숨쉬기(`idle_breath`)와 눈 오버레이(`eye_half`, `eye_closed`)를 `eyes` 기준점으로 맞춰 합성한 `idle`(4800ms 반복, 386ms 에 깜빡임)을 `Neko_parts` 시트에 구워 넣는다. Idle 동작에는 이 `idle` 하나만 연결한다.
- 걷기: 같은 타임라인의 `walk`(제자리걸음 `walk_base` 3바퀴 4800ms 반복, 1000ms·3700ms 에 깜빡임)를 Walk 동작에 연결한다. 그림은 왼쪽 방향이고 오른쪽은 flipX 로 뒤집는다.
- 매달림: 드래그를 시작하면 `hang_start`(들려 올라가기 1000ms, 한 번)를 재생하고 이어서 `hang`(대롱대롱 3600ms 반복, 2500ms 에 깜빡임)으로 넘긴다. 내려놓으면 `hang_end`(`hang_start` 역재생 1000ms, 한 번) 뒤에 Idle 로 돌아간다. 커서는 프레임마다 있는 `grab` 기준점(목덜미)에 맞춘다.
- 알림: 알람이 울리면 `alarm`(3270ms, 한 번)을 재생한다. 깜짝 놀라 꼬리털이 부풀고 좌우를 둘러본 뒤 안심하고 몸을 정돈하며, 놀라는 순간 느낌표가 잠깐 뜬다. 끝 자세가 서 있는 자세라 그대로 Idle 로 돌아간다.
- 메시지 알림: 슬랙·PC카카오톡에 안 읽은 메시지가 오면 `notify`(가슴 섶에서 작은 흰 종이를 꺼내 질린 표정으로 들어 보임 2750ms, 한 번)로 조용히 알리고, 일정 시간 확인하지 않으면 `notify_poke`(가슴 섶에서 종이를 꺼내 1차와 같은 질린 표정으로 콕콕 내밀며 재촉 3000ms, 한 번)를 일정 간격으로 재생한다. 재촉 효과음은 종이를 내미는 900·1500·1950ms 에 맞춘다. 기다리는 간격은 코드에서 정한다.
- 잠자기: 한동안 입력이 없으면 `doze_start`(하품하고 무릎 꿇고 앉아 고양이 식빵 자세 2800ms, 한 번) 뒤 `doze`(식빵 자세로 자기 2400ms 반복, Zzz 오버레이)로 넘긴다. 깨어날 때는 `doze_end`(잠들기를 거꾸로, 조금 빠르게 재생해 일어난 뒤 서서 기지개, 5250ms, 한 번)를 재생하고 Idle 로 돌아간다.
- 클릭 반응: 클릭한 부위(머리, 가슴, 꼬리)마다 다른 반응을 한 번 재생하고 Idle 로 돌아간다. 머리는 `touch_head`(수줍지만 티 안 내는 표정, 볼 터치 오버레이), 가슴은 `touch_body`(움찔해서 팔로 가리고 경계, 느낌표와 볼 터치 오버레이), 꼬리는 `touch_tail`(살짝 싫어하며 꼬리를 손으로 잡아 감춤, 흘기는 동안 작은 골뱅이 오버레이). 부위 판정 방법은 아직 정하지 않았다. 툴이 시트 슬라이스를 기준점(점)으로만 가져와 사각형 영역이 남지 않으므로, 슬라이스만으로는 영역을 담을 수 없다.
- `CharacterMotion`: `Idle`, `Walk`, `Hang`(드래그 중 매달림), `Alarm`, `Interact`(클릭 반응), `Doze`(졸기).
- `CharacterAnimator`: 동작마다 재생할 애니메이션과 반복 여부를 인스펙터에서 연결한다. 반복하지 않는 동작은 끝나면 `Idle`로 돌아간다.
- `CharacterPointer`: 캐릭터 위 마우스 입력(Input System). 지금은 우클릭, 이어서 클릭 반응·드래그를 붙인다. 판정은 `SpriteRenderer.bounds`.
- 동작 전환 규칙(상태 머신)은 POCO로 분리할 예정. 프레임 구동은 얇은 MonoBehaviour.

### UI
- 캘린더(월/일 보기), 일정 편집, 알림 목록. 캐릭터와 같은 투명 창 하나 안에 표시한다.
- 화면 스택은 CocoaLib `UIStack`을 쓴다.
- `ContextMenuView`: `ContextMenuItem` 목록을 받아 그리는 우클릭 메뉴. 첫 버전은 IMGUI, 캘린더 UI를 만들 때 `UIStack` 기반으로 바꾼다.

### App
- `AppBootstrap` (씬 배치): 서비스 생성 → 의존성 주입 → 폴링·알람 타이머 시작.
- 폴링 주기·알람 타이머는 CocoaLib `Scheduler`, 종료 시 저장은 `AppLifecycle`에 연결한다.
- `CharacterMenuPresenter`: `CharacterPointer.RightClicked` → 메뉴 항목 구성(시트의 모든 애니메이션 + 종료) → `ContextMenuView.Open`.

## 3. 런타임 흐름

```
[알림]  INotificationSource.Fetch (주기 폴링)
          → NotificationInbox (중복 제거, 앱 분류)
          → EventBus: NotificationReceived
          → Character: Notify 반응 / UI: 목록 갱신

[일정]  UI 편집 → IScheduleRepository.Upsert
          → AlarmPlanner 재계산 → Scheduler 예약
          → 시각 도래 → EventBus: AlarmTriggered → Character: Alarm 반응

[창]    매 프레임 커서 위치 검사 (캐릭터/UI 영역 안인가?)
          → IDesktopOverlay.SetClickThrough(영역 밖)
```

## 4. 투명 오버레이 체크리스트

- Camera: Clear Flags = Solid Color, 배경 (0, 0, 0, 0).
- URP: HDR 끄기, 후처리 끄기 (알파 보존).
- Player Settings: Use DXGI flip model swapchain 끄기, Run In Background 켜기, Fullscreen Mode = Windowed, Force Single Instance 켜기.
- 카메라 배경·HDR은 `OverlayBootstrap`이 시작 시 강제로 맞춘다.
- 종료: 캐릭터 우클릭 메뉴에서 제공한다. 그 전까지는 작업 표시줄에서 닫는다. 작업 표시줄·Alt+Tab 숨김(`WS_EX_TOOLWINDOW`)은 우클릭 메뉴가 생긴 뒤 적용한다.
- 창 스타일: `WS_POPUP` + `WS_EX_LAYERED` (클릭 통과 시 `WS_EX_TRANSPARENT` 추가), `HWND_TOPMOST`.

## 5. 작업 순서 (출퇴근 1회 단위)

1. 구조 골격: asmdef, Core 계약, 이 문서 ✅
2. Core: `NotificationInbox`, `NotificationAppResolver` + EditMode 테스트 ✅
3. Core: `AlarmPlanner` + EditMode 테스트 ✅
4. Platform: `WindowsDesktopOverlay` 투명·최상위 — 코드 완료, 빌드 검증 대기
5. Platform: 클릭 통과 토글
6. Character: 스프라이트 표시 + Idle/Drag
   - 6-1. 동작 연결(`CharacterAnimator`) + 우클릭 메뉴(애니메이션 목록, 종료) — 코드 완료, 씬 구성·검증 대기
   - 6-2. 클릭 반응(`Interact`), 드래그 매달림(`Hang`)
7. Data: `JsonScheduleRepository`
8. App: `AppBootstrap` 조립
9. 알림 수집 프로토타입 (B안 먼저 검증 → 필요 시 A안)
10. UI: 캘린더 골격

## 6. 컨벤션

- 루트 네임스페이스 `DesktopSchedule`, 하위는 폴더 구조를 따른다 (`DesktopSchedule.Core.Notification`).
- Allman, private 필드 `_camelCase`, 설명 주석 `//==`, region 순서 Nested Types → Constants → Static → Fields → Events → Properties → Initialization → Public API → Private Helpers.
- ID는 `long`, 이벤트 이름은 과거형 (`NotificationReceived`, `AlarmTriggered`).
