# Neko 캐릭터 원본 리소스

데스크톱 캐릭터 Neko의 원본과 시트 생성 스크립트. Unity가 가져가지 않도록 `Assets` 밖에 둔다.
게임에서 쓰는 결과물은 `Assets/Art/Character/Neko/`에 있다.

- `Neko_parts.png` / `.json` → `Neko_parts.asset`: 타임라인 재료 시트 (아래 "부품 시트")
- `Neko_timeline.asset`: 타임라인. `idle` (숨쉬기 3바퀴 4800ms 반복, 2400ms 에 눈 깜빡임)을 구워 `Neko_parts` 시트에 애니메이션으로 넣는다 (텍스처 `Neko_timeline_0.png`)

## 폴더

| 경로 | 내용 |
|---|---|
| `PixelLab/Rotations_8dir.gif` / `.png` / `.json` | PixelLab 캐릭터 8방향 회전 (64x64). 시트 프레임 이름 `rot_s, rot_se, rot_e, rot_ne, rot_n, rot_nw, rot_w, rot_sw` |
| `PixelLab/Idle_v3_idle_breathing_south-west.gif` / `.png` / `.json` | PixelLab 아이들 원본 (92x92, 8프레임, 200ms). 손대지 않은 상태 그대로 시트로 바꾼 것 (태그 `idle_breath_raw`) |
| `Parts/Neko_parts.png` / `.json` | 부품 시트 원본 (Assets 쪽과 같은 파일) |
| `Neko_idle_preview.gif` | 타임라인 `idle` 결과 미리보기 (숨쉬기 3바퀴, 가운데에서 깜빡임) |
| `build_neko_idle.py` | 꼬리 정리 + 부품 시트 생성 + 미리보기 |
| `gif_to_sheet.py` | 아무 GIF 나 시트 PNG + Aseprite JSON 으로 변환 (PixelLab 결과물을 툴에 넣을 때) |

## 부품 시트 다시 만들기

```
pip install pillow numpy
cd ArtSource/Character/Neko
python build_neko_idle.py PixelLab/Idle_v3_idle_breathing_south-west.gif ../../../Assets/Art/Character/Neko Neko_idle_preview.gif
cp ../../../Assets/Art/Character/Neko/Neko_parts.* Parts/
```

스크립트가 하는 일:
1. 꼬리 끝 정리: 1, 2번째 프레임의 퍼진 털끝을 오므리고, 7번째 프레임의 뾰족한 끝을 둥글게, 끊긴 외곽선과 자주색 잡티를 정리
2. 눈 오버레이 `eye_half`, `eye_closed` 생성 (2번째 프레임 얼굴 기준으로 눈만 남김)
3. 캐릭터 영역 64x64 를 잘라 2배(128x128)로 키우고 1px 여백으로 시트 배치
4. Aseprite JSON(Array) 작성: 태그, 프레임 길이, `pivot`(발 밑 x=53, y=128), `eyes` 기준점

Unity 에서 `Neko_parts.asset` 을 다시 가져오면 `Neko_timeline` 도 자동으로 다시 구워진다.

PixelLab 에서 새로 받은 GIF 를 시트로만 바꿀 때:

```
python gif_to_sheet.py PixelLab/Walk_south-west.gif walk
python gif_to_sheet.py PixelLab/Rotations_8dir.gif rotations --names rot_s,rot_se,rot_e,rot_ne,rot_n,rot_nw,rot_w,rot_sw
```

## 애니메이션 (Neko_parts 시트)

| 이름 | 만드는 곳 | 반복 | 용도 |
|---|---|---|---|
| `idle_breath` | JSON 태그 | O | 깜빡임 없는 숨쉬기 (재료) |
| `eye_half`, `eye_closed` | JSON 태그 | X | 눈 오버레이 (재료) |
| `idle` | `Neko_timeline` 굽기 | O | 실제로 재생하는 아이들. CharacterAnimator 의 Idle 에 연결 |

## 부품 시트 (Parts/Neko_parts)

CocoaLib 타임라인에서 아이들과 눈 깜빡임을 합성할 때 쓰는 재료.

| 프레임 | 내용 |
|---|---|
| `idle_breath_00~07` | 꼬리만 정리한 숨쉬기 (깜빡임 없음, 200ms) |
| `eye_half`, `eye_closed` | 눈 부분만 담긴 오버레이 (나머지는 투명). 머리 높이 0 기준 |

- 슬라이스 `eyes`: 프레임마다 눈 기준점 (128 기준). 숨쉬기 0~2, 6~7번째는 (50, 48), 3~5번째는 머리가 2px 올라가서 (50, 46). 오버레이 프레임은 (50, 48).
- 타임라인에서 눈 블록의 alignSocket 을 `eyes` 로 두면 아래 레이어(숨쉬기) 프레임의 기준점에 맞춰 자동으로 옮겨진다 (3~5번째에서는 위로 2px).
- 0번째 프레임은 PixelLab 이 눈 주변을 조금 다르게 그려서 오버레이 가장자리가 1px 정도 어긋날 수 있다. 깜빡임은 0번째 프레임 구간(바퀴마다 0~200ms)만 피하면 된다.
- 피벗: 발 밑 (x=53, y=128).

## Unity 가져오기

1. `Assets/Art/Character/Neko/Neko_parts.json` 선택 → `Create > Cocoa > Lib > Sprite Sheet from JSON (Aseprite, TexturePacker)`
2. `Neko_parts.asset` 의 Bake Settings 에서 도트(Pixel Art) 켜기 (Point 필터, 압축 안 함), Pivot Mode = **원본 Sprite 설정 따르기**
3. `Create > Cocoa > Lib > Sprite Timeline` 으로 `Neko_timeline.asset` 을 만들고 Sheet = `Neko_parts`
4. 타임라인 `idle`: 반복 켬, 4800ms
   - 레이어 body: 애니메이션 블록 `idle_breath`, 0ms 부터 4800ms, 반복
   - 레이어 eyes: 프레임 블록 `eye_half` 2400~2450, `eye_closed` 2450~2540, `eye_half` 2540~2600, 모두 alignSocket = `eyes`
5. 굽기

## PixelLab 설정 (같은 캐릭터로 동작을 더 뽑을 때)

- Humanoid, Camera View = Low Top-Down, Sprite Size = 64px, 방향 = **South-West** (오른쪽은 flipX)
- 큰 동작(걷기, 점프, 손 흔들기, 몸 말고 자기, 허둥지둥)은 PixelLab, 미세한 움직임(숨쉬기, 깜빡임, 흔들림)은 후처리로 만든다.
- PixelLab은 눈 깜빡임을 넣지 않게 Negative description 에 `blinking, closed eyes`를 넣는다. 깜빡임은 이 스크립트 방식으로 넣는다.
