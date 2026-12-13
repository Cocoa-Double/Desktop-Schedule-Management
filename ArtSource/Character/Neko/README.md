# Neko 캐릭터 원본 리소스

데스크톱 캐릭터 Neko의 원본과 시트 생성 스크립트. Unity가 가져가지 않도록 `Assets` 밖에 둔다.
게임에서 쓰는 결과물은 `Assets/Art/Character/Neko/`에 있다.

## 폴더

| 경로 | 내용 |
|---|---|
| `PixelLab/Rotations_8dir.gif` / `.png` / `.json` | PixelLab 캐릭터 8방향 회전 (64x64). 시트 프레임 이름 `rot_s, rot_se, rot_e, rot_ne, rot_n, rot_nw, rot_w, rot_sw` |
| `PixelLab/Idle_v3_idle_breathing_south-west.gif` / `.png` / `.json` | PixelLab 아이들 원본 (92x92, 8프레임, 200ms). 손대지 않은 상태 그대로 시트로 바꾼 것 (태그 `idle_breath_raw`) |
| `Parts/Neko_parts.png` / `.json` | 블렌딩(타임라인)용 부품 시트. 아래 참고 |
| `Neko_idle_preview.gif` | 최종 결과 미리보기 (숨쉬기 2바퀴 + 깜빡임 1바퀴) |
| `build_neko_idle.py` | 후처리 + 최종 시트 + 부품 시트 생성 |
| `gif_to_sheet.py` | 아무 GIF 나 시트 PNG + Aseprite JSON 으로 변환 (PixelLab 결과물을 툴에 넣을 때) |

## 시트 다시 만들기

```
pip install pillow numpy
cd ArtSource/Character/Neko
python build_neko_idle.py PixelLab/Idle_v3_idle_breathing_south-west.gif ../../../Assets/Art/Character/Neko Parts
```

PixelLab 에서 새로 받은 GIF 를 시트로만 바꿀 때:

```
python gif_to_sheet.py PixelLab/Walk_south-west.gif walk
python gif_to_sheet.py PixelLab/Rotations_8dir.gif rotations --names rot_s,rot_se,rot_e,rot_ne,rot_n,rot_nw,rot_w,rot_sw
```

스크립트가 하는 일:
1. 꼬리 끝 정리: 1, 2번째 프레임의 퍼진 털끝을 오므리고, 7번째 프레임의 뾰족한 끝을 둥글게, 끊긴 외곽선과 자주색 잡티를 정리
2. 눈 깜빡임: 2번째 프레임을 반감음 50ms → 감음 90ms → 반감음 60ms 로 나눈 `idle_breath_blink` 생성
3. 캐릭터 영역 64x64 를 잘라 2배(128x128)로 키우고 1px 여백으로 시트 배치
4. Aseprite JSON(Array) 작성: 태그, 프레임 길이, `pivot`(발 밑 x=53, y=128), `bubble` 슬라이스

## 애니메이션

| 이름 | 프레임 | 반복 | 용도 |
|---|---|---|---|
| `idle_breath` | 8 (200ms) | O | 기본 숨쉬기 |
| `idle_breath_blink` | 10 | X | 숨쉬기 한 바퀴 + 눈 깜빡임(미리 합성한 버전). 타임라인 블렌딩 기능이 생기면 부품 시트로 대체 |

## 부품 시트 (Parts/Neko_parts)

CocoaLib 타임라인 블렌딩 기능에서 아이들과 눈 깜빡임을 합성할 때 쓰는 재료.

| 프레임 | 내용 |
|---|---|
| `idle_breath_00~07` | 꼬리만 정리한 숨쉬기 (깜빡임 없음, 200ms) |
| `eye_half`, `eye_closed` | 눈 부분만 담긴 오버레이 (나머지는 투명). 머리 높이 0 기준 |

- 슬라이스 `eyes`: 프레임마다 눈 기준점 (128 기준). 숨쉬기 0~2, 6~7번째는 (50, 48), 3~5번째는 머리가 2px 올라가서 (50, 46). 오버레이 프레임은 (50, 48).
- 오버레이를 숨쉬기 프레임에 겹칠 때 두 프레임의 `eyes` 기준점이 맞도록 옮기면 된다 (3~5번째에 겹칠 때는 위로 2px).
- 0번째 프레임은 PixelLab 이 눈 주변을 조금 다르게 그려서 오버레이 가장자리가 1px 정도 어긋날 수 있다. 깜빡임은 1~2, 6~7번째 프레임에 거는 것을 권장.
- 피벗은 최종 시트와 같다 (x=53, y=128).

## Unity 가져오기

1. `Assets/Art/Character/Neko/Neko.json` 선택 → `Create > Cocoa > Lib > Sprite Sheet from JSON (Aseprite, TexturePacker)`
2. 만들어진 `Neko.asset`의 Bake Settings 에서 Filter Mode = **Point**, Pivot Mode = **원본 Sprite 설정 따르기** 확인 후 다시 가져오기
3. 텍스처 압축은 None 권장 (도트 색 번짐 방지)

## PixelLab 설정 (같은 캐릭터로 동작을 더 뽑을 때)

- Humanoid, Camera View = Low Top-Down, Sprite Size = 64px, 방향 = **South-West** (오른쪽은 flipX)
- 큰 동작(걷기, 점프, 손 흔들기, 몸 말고 자기, 허둥지둥)은 PixelLab, 미세한 움직임(숨쉬기, 깜빡임, 흔들림)은 후처리로 만든다.
- PixelLab은 눈 깜빡임을 넣지 않게 Negative description 에 `blinking, closed eyes`를 넣는다. 깜빡임은 이 스크립트 방식으로 넣는다.
