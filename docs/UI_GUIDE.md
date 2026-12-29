# Neko Schedule UI 가이드

이 문서는 UI 를 만들거나 고칠 때 따르는 기준입니다. PC(IMGUI)와 모바일(UGUI, 코드로 만듦)이 같은 앱처럼 보이고, 같은 기능을 같은 자리에서 찾을 수 있게 하는 것이 목표입니다.
새 화면·항목을 추가할 때는 먼저 이 문서를 읽고, 기준을 바꿔야 하면 이 문서부터 고칩니다.

## 1. 원칙

- **PC 가 기준이다.** 모바일은 PC 의 구조(탭 이름·순서, 묶음 제목, 항목 이름·설명, 조작 종류)를 그대로 따르고, 화면 크기 때문에 꼭 필요한 것만 바꾼다.
- **같은 설정은 같은 이름·같은 탭·같은 묶음에 둔다.** 현지화 키도 같은 것을 쓴다(`settings.*`). 모바일에만 있는 항목은 키를 `mobile.settings.*` 로 둔다.
- **색은 테마에서만 가져온다.** PC 는 `UiTheme`, 모바일은 `MobileTheme`. 화면 코드에 색 값을 직접 쓰지 않는다(흰색·검정 포함). 밝게·어둡게 두 팔레트가 있으므로, 직접 쓴 색은 어두운 화면에서 깨진다.
- **글자로 쓰는 강조색은 `AccentText`.** `Accent` 는 채우는 색(단추·켜진 스위치·고른 칸)이다. 어두운 화면에서 `Accent` 글자는 바탕과 대비가 낮아 안 보인다. 묶음 제목, 고른 탭 글자, 링크, 강조 글은 모두 `AccentText` 를 쓴다.
- **대비:** 글자는 바탕과 4.5:1 이상, 테두리·아이콘은 3:1 이상. 새 색을 넣으면 두 팔레트 모두에서 잰다.

## 2. 색 토큰(두 테마 공통 이름)

| 토큰 | 쓰는 곳 | 밝게 | 어둡게 |
|---|---|---|---|
| Ink | 본문 글자 | #1F3A5F | #E3EDF7 |
| InkMuted | 설명·흐린 글자 | #4A6582 | #9DB3C9 |
| InkOnAccent | 강조색 위 글자 | #FFFFFF | #FFFFFF |
| Accent | 단추·켜진 스위치·고른 칸 **채우기** | PC #2B76C0 / 모바일 #2468AD | #2F7CC8 |
| AccentText | 강조 **글자**(묶음 제목·고른 탭·링크) | Accent 와 같음 | #7DB8EE |
| Error | 오류 글자, 삭제 글자 | #B53A36 | #F0827D |
| TitleBar | 창 제목줄·모바일 머리줄 | #8ACFF4 | #1A3550 |
| Panel | 창·화면 바탕 | #F4FAFF | #121B26 |
| Sidebar | 옆 탭 바탕·모바일 탭 바 | #E3F2FC | #0F1720 |
| Surface | 떠 있는 판(말풍선·펼친 목록·고른 옆 탭) | #FFFFFF | #1A2633 |
| Row / RowPressed / RowBorder | 설정 카드·목록 줄·보조 단추 | #DDEFFC / #B8DCF7 / #B9DDF5 | #1B2836 / #2A3D55 / #2C4058 |
| Field / FieldBorder | 입력 칸·펼침 단추 | #FFFFFF / #6A95BB | #0E151E / #5C7FA3 |
| Track | 꺼진 스위치 | #C9DCEB | #33475C |

## 3. 설정 화면

### 3.1 탭 순서(PC 와 모바일 같음)

1. **일반**: 시스템(회사에서 써요, 시작 시 실행, 종료를 누르면, 트레이에서 시작), 전역 단축키
2. **화면·글자**: 화면·글자(화면 모드, UI 크기, 글자 크기, 언어), 창(모니터, 항상 위, 커서 키링, 위치 초기화, 안내 다시 보기)
3. **소리·알람**: 볼륨, 효과음, 알람
4. **캐릭터**: 행동, 그래픽
5. **업무·할 일**, 6. **메신저 알림**, 7. **데이터·보안**(보안, 내 데이터는 어디에, 자리 비움, 백업, 기기 간 동기화, 캘린더 파일)

모바일은 휴대폰에 있는 항목만 보이고, 항목이 하나도 없는 탭은 뺀다. 지금 모바일 탭: **화면·글자**(화면 모드, 글자 크기, 언어) · **소리·알람**(알람 받기, 할 일 기한 알림, 휴대폰 알림 설정 열기) · **데이터·보안**(기기 간 동기화: 상태, 지금 동기화, 동기화 비밀번호).

### 3.2 생김새

PC 설정 창과 같은 구조로 만든다.

- **왼쪽 옆 탭**: Sidebar 바탕. 탭은 굵은 InkMuted 글자, 고른 탭은 Surface 판 + RowBorder 테두리 + AccentText 글자.
  - 모바일: 머리줄([◀] 설정) 아래 왼쪽에 너비 260 의 옆 탭 열을 두고, 오른쪽에 내용 스크롤. 탭 하나 높이 112, 글자 SectionSize(34) 굵게.
- **묶음 제목**: `▶ 이름`, 굵은 AccentText. 위 여백을 두어 묶음을 나눈다.
- **설정 카드(SettingRow)**: Row 바탕 + RowBorder 테두리 + 작은 반지름. 왼쪽에 이름(굵은 Ink)과 설명(작은 InkMuted, 줄바꿈), 오른쪽에 조작 하나.
  - 조작 종류: **스위치**(켜짐/꺼짐 글자가 든 알약), **펼침 단추**(Field 바탕 + FieldBorder 테두리 + 오른쪽 ▾ 아이콘, 누르면 고르기 판), **단추**(보조 단추: Row 계열, 강조 동작만 Accent), **입력 칸**(Field).
  - 모바일: 카드 안쪽 여백 24, 이름 BodySize(42) 굵게, 설명 SmallSize(36) InkMuted. 오른쪽 조작이 넓으면(펼침 단추) 카드 너비의 45% 까지. 카드 어디를 눌러도 그 조작이 동작한다(스위치는 바뀌고, 펼침은 열림).
- 상태 글(동기화 상태 등)은 카드 안 설명 자리에 둔다.

## 4. 공통 컴포넌트(모바일)

`MobileUi` 의 만들기 함수만 쓴다. 새 모양이 필요하면 `MobileUi`·`MobileRows` 에 함수를 추가하고 이 문서에 적는다. 전체 도우미 목록(화면 부모 클래스 `MobileScreen`·`MobileEditScreen`, 배치 함수 `DockEdge`·`CreateLabeledRow` 등, 데스크톱 `UiModalWindow`·`UiScreen`·`RowTextCache`)은 `docs/CODE_GUIDE.md` 2장.

| 컴포넌트 | 함수 | 비고 |
|---|---|---|
| 머리줄 | CreateHeader, CreateHeaderIconButton, CreateHeaderTitle | 좌우 단추 수가 다르면 buttonsPerSide 로 제목을 가운데에 |
| 목록 | CreateScrollList, RowPool | 다시 그릴 때 줄을 지우지 말고 RowPool 로 다시 씀 |
| 카드 | CreateCard | Row + RowBorder |
| 스위치 | CreateSwitch + MakeRowToggle | 줄 전체를 누를 수 있게 |
| 고르기 판 | MobileChoicePicker, MobileDatePicker, MobileTimePicker, MobileConfirmSheet | 아래에서 올라옴, 뒤로 가기로 닫힘 |
| 단추 색 | SetButtonColors(button, background, pressed[, border], radius) | 테두리 색을 직접 줄 때(고른 탭 Surface+RowBorder, 펼침 단추 Field+FieldBorder) |
| 설정 화면 | SettingsScreen | 옆 탭 260 + 카드. 고르는 조작(스위치·펼침·단추)은 카드 오른쪽, 글 입력·상태 글은 카드 아래 너비 전체. 카드 자체가 단추(Row/RowPressed)라 어디를 눌러도 동작 |
| 아이콘 | MobileSkin.Icon(MobileIcon) | 24 격자, 선 굵기 2, 둥근 끝. 글자(◀▶▼×)를 아이콘 대신 쓰지 않음. 설정 아이콘은 톱니바퀴 외곽선(이 8개 + 구멍)과 오른쪽 아래 렌치이고, 코드로 그리지 않고 그림 파일 `Resources/Mobile/SettingsIcon.png`(흰색 192px, 밉맵·압축 없음)을 쓴다(코드로 그리면 안드로이드에서 제대로 안 보였음). 그림을 고칠 때도 흰색 투명 PNG 로 |

## 5. 크기(모바일, 기준 해상도 1080×1920 픽셀)

머리줄 168, 탭 바 160, 줄 128, 여백 40(Padding)·16(Gap)·24(RowInset), 반지름 24(작게)·36, 선 3·4.
글자: 제목 50, 본문 42, 작은 글 36, 묶음 제목 34(굵게), 탭 이름 32.

## 6. 하지 말 것

- 화면 코드에서 `Color.white`·`new Color(...)` 로 바탕·글자 색 정하기(그림자·투명 판처럼 테마에 토큰이 있는 것은 토큰 사용).
- 강조 **글자**에 `Accent` 쓰기(→ `AccentText`).
- 모바일에만 다른 설정 구조 만들기(→ 3.1 의 탭·묶음에 맞춤).
- 다시 그릴 때마다 GameObject 를 지우고 만들기(→ RowPool, SetActive).
- `resizeTextForBestFit` (글자판을 다시 만들어 화면 전체가 깜빡임).
