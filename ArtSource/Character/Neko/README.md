# Neko 캐릭터 원본 리소스

데스크톱 캐릭터 Neko의 원본과 시트 생성 스크립트. Unity가 가져가지 않도록 `Assets` 밖에 둔다.
게임에서 쓰는 결과물은 `Assets/Art/Character/Neko/`에 있다.

- `Parts/Neko_<묶음>.png` / `.json` 15쌍 → `Neko_parts.asset`: 타임라인 재료 시트 (아래 "부품 시트"). 한 장에 모든 프레임을 넣지 않고 애니메이션 묶음마다 PNG·JSON 을 따로 두며, 시트 에셋이 첫 원본(`Neko_idle.json`)과 추가 원본(나머지 14개)으로 한 시트에 합친다
- `Neko_timeline.asset`: 타임라인. 구운 결과를 `Neko_parts` 시트에 애니메이션으로 넣는다 (텍스처 `Neko_timeline_0.png`)
  - `idle`: 숨쉬기 3바퀴 4800ms 반복, 386ms 에 눈 깜빡임
  - `walk`: 걷기 3바퀴 4800ms 반복, 1000ms 와 3700ms 에 눈 깜빡임
  - `hang_start`: 들려 올라가기 1000ms, 한 번 (마지막 프레임 유지)
  - `hang`: 대롱대롱 2바퀴 3600ms 반복, 2500ms 에 눈 깜빡임
  - `hang_end`: 내려놓기 1000ms, 한 번 (`hang_start` 역재생, 서 있는 자세로 끝남)
  - `hang_sleep`: 잠든 채 허리를 잡혀 들림 2800ms, 반복. 허리에서 반으로 접혀 머리·팔·다리·꼬리가 축 늘어진 채 살짝 흔들리고, 늘어진 머리 위로 Zzz 가 왼쪽 위로 올라간다. 자는 중(휴식 모드·집중 휴식)에 들면 깨어 있는 매달림 대신 이걸 쓰고(`CharacterDirector` 인스펙터 `Sleep Hang Clip`), doze 와 시작·끝 연출 없이 바로 바뀐다. 잡는 점(`grab`)은 목덜미가 아니라 허리
  - `hang_end_left`: 왼쪽으로 흔들린 채 내려놓기 950ms, 한 번. 흔들림 `hang_swing_04 → 06 → 07`(가운데로 돌아옴) → 들림 `hang_lift_02 → 01 → 00`(서 있는 자세). 새 그림 없이 기존 프레임을 이어 붙였고, 흔들림 칸 3장·들림 칸 2장은 150ms, 마지막은 200ms. `swing_05` 는 몸이 가장 왼쪽이라 넣으면 한 번 더 왼쪽으로 갔다 와서 뺐다. 흔들림 칸 3~5 에서 놓으면 코드(`HangDropPlanner`)가 이 클립을 쓴다
  - `alarm`: 알림 반응 3270ms, 한 번. 깜짝 놀라 꼬리털이 부풂 → 좌우로 둘러봄 → 안심하고 몸을 정돈. 100~900ms 에 느낌표가 톡 튀어나왔다 사라짐
  - `touch_head`: 머리 쓰다듬기 반응 3200ms, 한 번. 수줍지만 티 안 내는 표정, 600~2800ms 에 볼 터치 (연함 → 조금 진함 → 연함)
  - `touch_body`: 가슴(몸 앞) 클릭 반응 3200ms, 한 번. 움찔하며 0~800ms 에 느낌표 → 팔로 가리고 경계하며 600~2400ms 에 볼 터치 → 눈 감고 한숨 → 원래대로
  - `touch_tail`: 꼬리 클릭 반응 3240ms, 한 번. 꼬리를 피함 → 손을 뻗어 꼬리를 잡아 앞으로 → 쥐고 뾰로통하게 흘김 → 놓아줌. 흘기는 동안(1240~2440ms) 머리 위 왼쪽에 작은 골뱅이가 돌며 들썩임
  - `doze_start`: 잠들기 2800ms, 한 번. 하품 → 천천히 무릎 꿇고 앉음 → 앞으로 숙여 고양이 식빵 자세. 끝나면 `doze` 로 넘긴다
  - `doze`: 식빵 자세로 자기 2400ms 반복. 숨 쉬는 정도로만 움직이고, 머리 위에 z 가 하나씩 늘어 0~1800ms 에 Zzz, 나머지는 비움
  - `doze_end`: 깨어나기 5250ms, 한 번. 잠들기 프레임을 거꾸로 이어 식빵 자세에서 서서 하품까지 일어나고(2100ms, 잠들기보다 빠르게), 이어서 서서 기지개(`stretch_body`, 3150ms). 끝 자세가 기본 자세라 Idle 로 이어진다
  - `notify`: 메시지 1차 안내 2750ms, 한 번. 귀 쫑긋 → 오른손으로 가슴 섶에서 작은 흰 종이를 꺼내 얼굴 앞에 들어 보임(눈은 뜬 채 윗눈꺼풀이 내려온 질린 지토메) → 다시 넣음. 효과 없음
  - `notify_poke`: 메시지 2차 재촉 3000ms, 한 번. 오른손을 가슴 섶에 넣어 종이를 꺼내 1차와 같은 질린 지토메로 보는 사람 쪽에 콕콕 내밂. 900·1500·1950ms 에 종이 왼쪽 짧은 선(150ms). 효과음은 내미는 박자(900, 1500, 1950ms)에 맞추면 된다
  - `groom_paw`: 딴짓 손 그루밍 4000ms, 한 번. 오른손을 천천히 입으로 올려 손등을 고양이처럼 핥고, 그 손으로 볼과 귀 앞을 한 번 닦고 내림. 무심한 표정, 꼬리는 idle 처럼 살랑(2바퀴). 효과 없음. 끝나면 코드가 Idle 로 돌린다. 효과음은 핥는 구간(1200~2000ms)에 맞추면 된다
  - `ear_flick`: 딴짓 귀 파닥 900ms, 한 번. 몸은 그대로 귀만 옆으로 눕혔다 세우기를 빠르게 두 번(0~360, 360~800ms), 꼬리는 그동안 idle 꼬리를 한 바퀴 휙 돌린다. 효과 없음. 끝 그림이 idle 첫 프레임이라 Idle 로 그대로 이어진다
  - `yawn_small`: 딴짓 작은 하품 2910ms, 한 번. 서서 오른손으로 입을 가리고(0~370ms) 고개를 숙였다 젖히며 하품(370~1240ms), 하품 절정(1240~1990ms, 그중 1440~1790ms 가 가장 크게), 손을 내린 뒤(1990~2290ms) 졸린 눈에 눈물 한 방울(2290~2790ms, `tear` 오버레이), idle 머리로 끝(2790~2910ms). 졸림 계열이라 밤에 가중치가 올라간다. 효과음은 하품 절정(1240ms)에 맞추면 된다
  - `eye_rub`: 딴짓 눈 비비기 2460ms, 한 번. 오른손을 동그랗게 말아 천천히 올리고(0~550ms) 가까운 쪽 눈을 비비적거린 뒤(550~1590ms) 손을 내리고(1590~2040ms) 졸린 눈(2040~2340ms), idle 머리로 끝. 졸림 계열이라 밤에 가중치가 올라간다. 눈물은 하품과 구분되게 넣지 않았다. 효과음은 비비는 구간(550ms)에 맞추면 된다
  - `nod_off`: 딴짓 서서 졸기 4600ms, 한 번. 눈이 감기고(0~460ms) 꾸벅꾸벅 졸며 꼬리가 축 처진다(460~2710ms, 910ms 부터 입 앞에 졸음 방울 `bubble` 이 떠오름). 머리가 툭 떨어질 때 큰 방울이 부풀고(2710~2860ms, `wake_bubble`), 화들짝 깨는 순간 방울이 팡 터지며 움찔 선(2860ms~, `wake_pop` 150ms, `shock` 330ms), 꼬리가 부푼 채 아무 일 없다는 듯 정색하다 꼬리가 가라앉으며(3190~4110ms) idle 로. 알람 느낌표와 겹치지 않게 느낌표는 쓰지 않았다. 졸림 계열이라 밤에 가중치가 올라간다. 효과음은 방울이 터지는 2860ms 에 맞추면 된다
  - `hair_fix`: 딴짓 머리 넘기기 5300ms, 한 번. 오른손을 들어(600~1400ms 쯤) 볼 옆 머리 한 가닥을 귀 뒤로 넘기고(~3000ms) 손을 내리며 눈을 감고 만족한 표정, 치켜뜬 눈으로 선 뒤 깜빡이듯 눈을 감았다 뜨며 idle 로. 원본(2026-12-22 다시 뽑음, 200ms)은 그대로이고 꼬리와 끝의 깜빡임만 붙였다. 효과음은 머리를 넘기는 구간에 맞추면 된다

## 폴더

| 경로 | 내용 |
|---|---|
| `PixelLab/Rotations_8dir.gif` / `.png` / `.json` | PixelLab 캐릭터 8방향 회전 (64x64). 시트 프레임 이름 `rot_s, rot_se, rot_e, rot_ne, rot_n, rot_nw, rot_w, rot_sw` |
| `PixelLab/Idle_v3_idle_breathing_south-west.gif` / `.png` / `.json` | PixelLab 아이들 원본 (92x92, 8프레임, 200ms). 손대지 않은 상태 그대로 시트로 바꾼 것 (태그 `idle_breath_raw`) |
| `PixelLab/Idle_v3_walking_south-west.gif` / `.png` / `.json` | PixelLab 걷기 원본 (92x92, 8프레임, 200ms, 제자리걸음). 시트 태그 `walk_raw` |
| `PixelLab/Hang_south-west.gif` / `.png` / `.json` | PixelLab 매달림 원본 (92x92, 17프레임, 200ms). 0~2 서 있음, 3~7 들려 올라감, 8~16 흔들림. 시트 태그 `hang_raw` |
| `PixelLab/Alarm_south-west.gif` / `.png` / `.json` | PixelLab 알림 반응 원본 (92x92, 25프레임, 200ms). 0 기본 자세, 1~5 놀람, 6~11 둘러봄, 12~24 정돈(마지막은 기본 자세). 시트 태그 `alarm_raw` |
| `PixelLab/TouchHead_south-west.gif` | PixelLab 머리 쓰다듬기 반응 원본 (92x92, 17프레임, 200ms). 0 기본 자세, 1~3 귀가 눌림, 4~8 눈을 내리깖, 9~13 눈 감고 꼬리 살랑, 14~16 원래대로 |
| `PixelLab/TouchBody_south-west.gif` | PixelLab 가슴 클릭 반응 원본 (92x92, 17프레임, 200ms). 0 기본 자세, 1~2 움찔, 3~11 팔로 가리고 경계, 12~13 눈 감고 한숨, 14~16 원래대로 |
| `PixelLab/TouchTail_south-west.gif` | PixelLab 꼬리 클릭 반응 원본 (92x92, 21프레임, 200ms). 0 기본 자세, 1~3 꼬리를 피함, 4~9 꼬리를 잡아 앞으로, 10~15 쥐고 흘김, 16~20 놓아주고 원래대로 |
| `PixelLab/Doze_south-west.gif` | PixelLab 잠자기 원본 (92x92, 21프레임, 200ms). 고양이 식빵 자세. 0 기본 자세, 1~12 하품하고 무릎 꿇고 앉아 앞으로 숙여 식빵 자세, 13~20 식빵 자세로 자기 (20 다음 13 으로 이어 반복) |
| `PixelLab/Stretch_south-west.gif` | PixelLab 서서 기지개 원본 (92x92, 21프레임, 200ms). 0 기본 자세, 3~6 팔이 올라감, 7~12 깍지 끼고 눈 감고 버팀, 13~15 팔을 내림, 16~20 원래 자세 |
| `PixelLab/Notify_south-west.gif` | PixelLab 메시지 1차 안내 원본 (92x92, 17프레임, 200ms). 0 기본 자세, 1~2 귀 쫑긋, 3~6 오른손으로 가슴 섶에서 종이를 꺼냄, 7~13 질린 지토메로 종이를 들어 보임, 14~16 다시 넣음(14~15 짧게 눈 깜빡임) |
| `PixelLab/NotifyPoke_south-west.gif` | PixelLab 메시지 2차 재촉 원본 (92x92, 21프레임, 200ms). 0 기본 자세, 1~5 가슴 섶에서 종이를 꺼냄, 6~16 콕콕 내밂(7, 11, 14 에 가장 멀리 내밂), 17~20 다시 넣음. 원본 눈은 평소처럼 떠 있어, 빌드 때 7~16 의 눈을 1차 원본 10번째 프레임의 지토메 눈으로 덮는다 |
| `PixelLab/GroomPaw_south-west.gif` | PixelLab 딴짓 손 그루밍 원본 (92x92, 21프레임, 200ms, Custom 모드). 0 기본 자세, 1~4 오른손을 입으로 올림, 5~10 손등을 핥음(7~10 혀), 11~17 손으로 볼과 귀 앞을 닦음, 18~20 손을 내림(20 은 손이 다 내려오기 직전). 원본은 머리카락이 프레임마다 자글거리고 입이 군데군데 빠지며 꼬리가 거의 멈춰 있어, 빌드 때 고친다 |
| `PixelLab/EarFlick_south-west.gif` | PixelLab 딴짓 귀 파닥 원본 (92x92, 17프레임, 200ms, Custom 모드). 0 기본 자세, 1~2 귀가 옆으로 눕음, 3~8 눕힌 채 버팀, 9~10 귀가 섬, 11~16 그대로. 파닥임이 한 번뿐이고 오래 버텨, 빌드 때 순서·길이를 바꿔 두 번 파닥이게 한다 |
| `PixelLab/YawnStand_south-west.gif` | PixelLab 딴짓 작은 하품 원본 (92x92, 41프레임, 200ms, Custom 모드). 0~3 기본 자세, 4~6 손을 입으로, 7~17 입을 가리고 고개를 숙임, 18~23 고개를 젖힘, 24~31 하품 절정, 32~34 손을 내림, 35~40 졸린 눈. 8.2초라 빌드 때 구간별로 골라 2.9초로 줄인다 |
| `PixelLab/EyeRub_south-west.gif` | PixelLab 딴짓 눈 비비기 원본 (92x92, 41프레임, 200ms, Custom 모드). 0~3 기본 자세, 4~7 손을 눈으로, 8~31 손을 댄 채 거의 멈춤, 32~34 손을 내림, 35~40 졸린 눈. 빌드 때 골라 2.5초로 줄이고, 멈춘 구간은 한 장 걸러 넘겨 비비적거리게 한다 |
| `PixelLab/NodOff_south-west.gif` | PixelLab 딴짓 서서 졸기 원본 (92x92, 41프레임, 200ms, Custom 모드). 0~3 기본 자세, 4~6 눈이 감김, 7~21 꾸벅꾸벅(9 부터 꼬리가 처짐), 22 머리가 툭, 23~24 화들짝(귀가 서고 꼬리가 솟음), 25~29 꼬리가 부푼 채 정색, 30~33 꼬리가 가라앉음, 34~40 기본 자세. 꼬리 처짐·부풂은 프롬프트로 그리게 했다. 빌드 때 골라 4.6초로 줄인다 |
| `PixelLab/HairFix_south-west.gif` | PixelLab 딴짓 머리 넘기기 원본 (92x92, 25프레임, 200ms, Custom 모드, Keep first frame 켬, 2026-12-22 다시 뽑음). 0~2 기본 자세, 3~6 오른손을 올림, 7~15 볼 옆 머리 한 가닥을 귀 뒤로 넘김(머리는 거의 그대로), 16~17 손을 내리며 눈 감고 만족, 18~24 눈을 치켜뜬 채 선 자세. 꼬리는 펴진 채 거의 멈춰 있다. 처음 판(41프레임)은 넘기는 동안 앞머리·뒷머리가 통째로 밀려 머리통이 떨어져 움직이는 것처럼 보여 버렸다 |
| `PixelLab/HangSleep_south-west.gif` | PixelLab 잠든 채 허리를 잡혀 들림 원본 (92x92, 40프레임, 200ms, Custom 모드, Keep first frame 끔). 0~7 서 있다 허리에서 접힘, 8~32 접혀 늘어진 채 살짝 흔들림, 33~39 다시 섬. 빌드 때 흔들림 한 바퀴(8~21, 22 가 8 과 거의 같아 이어짐)만 쓴다 |
| `PixelLab/WakeLowStretch_south-west.gif` | 쓰지 않는 보관본. 식빵 자세에서 시작하는 깨어나기를 뽑으려다 서 있는 자세에서 시작해 버린 결과. 6~10번째의 바닥에 손을 뻗는 고양이 기지개는 나중에 쓸 수 있다 |
| `Parts/Neko_<묶음>.png` / `.json` | 부품 시트 원본, 애니메이션 묶음별 16쌍 (Assets 의 `Parts/` 와 같은 파일) |
| `Neko_idle_preview.gif`, `Neko_walk_preview.gif`, `Neko_hang_preview.gif`, `Neko_alarm_preview.gif`, `Neko_touch_head_preview.gif`, `Neko_touch_body_preview.gif`, `Neko_touch_tail_preview.gif`, `Neko_doze_preview.gif`, `Neko_doze_end_preview.gif`, `Neko_notify_preview.gif`, `Neko_notify_poke_preview.gif`, `Neko_groom_paw_preview.gif`, `Neko_ear_flick_preview.gif`, `Neko_yawn_small_preview.gif`, `Neko_eye_rub_preview.gif`, `Neko_nod_off_preview.gif`, `Neko_hair_fix_preview.gif`, `Neko_hang_sleep_preview.gif` | 타임라인 `idle`, `walk`, `hang_start`→`hang`→`hang_end`, `alarm`→`idle`, `touch_head`→`idle`, `touch_body`→`idle`, `touch_tail`→`idle`, `idle`→`doze_start`→`doze`×2, `doze`→`doze_end`→`idle`, `notify`→`idle`, `notify_poke`→`idle`, `groom_paw`→`idle`, `idle`→`ear_flick`→`idle`, `idle`→`yawn_small`→`idle`, `idle`→`eye_rub`→`idle`, `idle`→`nod_off`→`idle`, `hair_fix`→`idle`, `hang_sleep`×2 결과 미리보기 |
| `build_neko_idle.py` | 꼬리 정리 + 딴짓 원본 후처리 + 부품 시트 생성 + 미리보기 |
| `gif_to_sheet.py` | 아무 GIF 나 시트 PNG + Aseprite JSON 으로 변환 (PixelLab 결과물을 툴에 넣을 때) |

## 부품 시트 다시 만들기

```
pip install pillow numpy
cd ArtSource/Character/Neko
python build_neko_idle.py PixelLab/Idle_v3_idle_breathing_south-west.gif ../../../Assets/Art/Character/Neko/Parts . --walk PixelLab/Idle_v3_walking_south-west.gif --hang PixelLab/Hang_south-west.gif --alarm PixelLab/Alarm_south-west.gif --touch-head PixelLab/TouchHead_south-west.gif --touch-body PixelLab/TouchBody_south-west.gif --touch-tail PixelLab/TouchTail_south-west.gif --doze PixelLab/Doze_south-west.gif --stretch PixelLab/Stretch_south-west.gif --notify PixelLab/Notify_south-west.gif --notify-poke PixelLab/NotifyPoke_south-west.gif --groom-paw PixelLab/GroomPaw_south-west.gif --ear-flick PixelLab/EarFlick_south-west.gif --yawn PixelLab/YawnStand_south-west.gif --eye-rub PixelLab/EyeRub_south-west.gif --nod-off PixelLab/NodOff_south-west.gif --hair-fix PixelLab/HairFix_south-west.gif --hang-sleep PixelLab/HangSleep_south-west.gif
cp ../../../Assets/Art/Character/Neko/Parts/Neko_*.png ../../../Assets/Art/Character/Neko/Parts/Neko_*.json Parts/
```

스크립트가 하는 일:
1. 꼬리 끝 정리: 1, 2번째 프레임의 퍼진 털끝을 오므리고, 7번째 프레임의 뾰족한 끝을 둥글게, 끊긴 외곽선과 자주색 잡티를 정리
2. 눈 오버레이 `eye_half`, `eye_closed` 생성 (2번째 프레임 얼굴 기준으로 눈만 남김)
3. 걷기·매달림 프레임을 뒤에 붙이고, 프레임마다 눈 영역을 idle 얼굴과 비교해 머리 위치(좌우·위아래)를 자동으로 찾아 `eyes`, `grab` 기준점을 옮김
4. 캐릭터 영역 66x68(원본 x 12~77, y 12~79)을 잘라 2배(132x136)로 키우고 1px 여백, 애니메이션 묶음(`RESOURCES`)마다 한 줄 8칸으로 따로 배치. 위아래로 여유를 둬서 들려 올라갈 때 귀, 걸을 때 앞발이 잘리지 않게 하고, 왼쪽에 여유를 둬서 누워 잘 때 귀가 잘리지 않게 한다
4-1. 딴짓(`groom_paw`) 원본 후처리, 원본 92 좌표에서 시트에 넣기 전에 한다
   - 머리카락 자글거림 고정 (`stabilize_hair`): PixelLab 이 프레임마다 머리카락 질감을 새로 그려 머리가 반짝이므로, 정수리 실루엣으로 머리 이동량을 재서 0번 프레임 머리카락을 그만큼 옮겨 덮는다. 머리카락·리본 색(`HAIR_COLORS`)끼리만 바꾸고 손·소매가 들어온 곳 주변(`HAIR_GUARD`)과 외곽선·얼굴은 원본 그대로. 끝으로 앞뒤 프레임은 같은데 한 프레임만 튀는 픽셀을 앞뒤 색으로 맞춘다
   - 입 보강 (`GROOM_PAW_MOUTH`): 입이 빠지거나 튀는 프레임에 입을 찍는다. 위치는 정수리 실루엣이 아니라 눈 위치 기준 (머리카락만 출렁이는 구간이 있어 실루엣 기준이면 입이 튄다)
   - 꼬리 교체 (`swap_idle_tail`): PixelLab 이 꼬리를 거의 멈춰 둬서, 꼬리 정리한 idle 꼬리 8장을 동작 전체에 2바퀴 돌려 갈아 끼운다(0 에서 시작해 7 에서 끝나 idle 로 이어짐). 발이 고정된 딴짓이면 다른 동작에도 그대로 쓸 수 있다
4-2. 딴짓(`ear_flick`) 원본 후처리: 머리카락 고정 → 한 톤 어두운 입 색을 idle 입 색으로(`EAR_FLICK_MOUTH`) → 원본 프레임 순서·길이를 `EAR_FLICK` 대로 바꿈(같은 프레임을 두 번 쓰고, 마지막은 idle 0번 머리) → 목 아래를 idle 0번 몸으로 덮고 꼬리는 동작 길이(900ms)에 맞춰 idle 꼬리 8장을 한 바퀴 (`idle_body_with_tail`). 1초 안팎의 짧은 딴짓은 이 방식으로 몸·꼬리가 앞뒤 idle 과 정확히 이어진다
4-3. 딴짓(`yawn_small`) 원본 후처리: 머리카락 고정 → 원본 41프레임에서 `YAWN` 대로 프레임을 골라 길이를 줄임(손 올리기·내리기는 짧게, 하품 절정은 길게, 마지막은 idle 0번 프레임). 하품하며 어깨와 꼬리가 같이 움직여 몸·꼬리는 원본 그대로 둔다. 눈물(`tear`)은 PixelLab 에 맡기지 않고 따로 그린 오버레이를 졸린 눈 구간(`YAWN_TEAR_MS`)에 `eyes` 기준점으로 겹친다
4-4. 딴짓(`eye_rub`) 원본 후처리: 머리카락 고정 → 원본 41프레임에서 `EYE_RUB` 대로 골라 줄임. 원본은 손을 눈에 댄 채 5초 가까이 멈춰 있어, 그 구간의 미세하게 다른 프레임을 한 장 걸러 130ms 로 넘겨 비비적거리게 했다. 몸·꼬리는 원본 그대로, 마지막은 idle 0번 프레임
4-5. 딴짓(`nod_off`) 원본 후처리: 머리카락 고정 → 입이 빠진 6, 22 에 입 보강(`NOD_OFF_MOUTH`, 22 는 머리가 내려간 만큼 졸 때 입을 내림) → `NOD_OFF` 대로 골라 줄임. 몸·꼬리는 원본 그대로. 연출 오버레이(졸음 방울 7장, 큰 방울, 팡, 움찔 선)는 스크립트가 그리고 `NOD_OFF_BUBBLE_MS`, `NOD_OFF_FX` 구간에 `eyes` 기준점으로 겹친다
4-6. 딴짓(`hair_fix`) 원본 후처리(`hair_fix_frames`): 원본 25프레임은 그림·박자 모두 그대로 쓴다(머리카락 고정도 하지 않음). 꼬리만 idle 꼬리 8장을 동작 전체 길이에 3바퀴(`HAIR_FIX_TAIL_CYCLES`) 돌려 갈아 끼우고(발 오른쪽 아래 원본 꼬리 끝도 덮음), 끝에서 치켜뜬 눈이 idle 눈과 이어지도록 원본 마지막 칸에 반쯤 감은 눈(60ms) → 감은 눈(90ms), idle 0번에 감은 눈(90ms) → 반쯤 감은 눈(60ms)을 덮는다(깜빡임과 같은 모양·박자). 원본 끝 눈은 idle 보다 윗꺼풀이 한 줄 높아 눈 칸(`HAIR_FIX_EYE_BOXES`)을 한 줄 위까지 잡는다
4-7. 잠든 채 들림(`hang_sleep`) 원본 후처리: 서 있다 접히고 다시 서는 앞뒤 구간을 빼고 흔들림 한 바퀴(`HANG_SLEEP`, 원본 8~21)만 고른 뒤 머리카락 자글거림 고정. 머리가 접혀 아래에 있어 정수리·머리카락 범위를 `HANG_SLEEP_CROWN`, `HANG_SLEEP_HEAD_Y1` 로 넘긴다. 얼굴로 머리 위치를 찾지 않고, `grab` 이 허리(`HANG_SLEEP_GRAB`, 132x136 기준 (76, 64))에 오도록 모든 칸에 같은 이동을 준다. Zzz(`hang_zzz_1~3`)는 늘어진 머리 위에서 왼쪽 위로 올라가게 스크립트가 그린다(오른쪽 위는 허리를 잡은 손 자리)
5. 묶음마다 Aseprite JSON(Array) 작성: 태그, 프레임 길이, `pivot`(발 밑 x=57, y=130), `eyes`, `grab` 기준점. 태그·기준점의 프레임 번호는 그 묶음 안의 번호
6. 미리보기 GIF: 타임라인 `idle`, `walk`, `hang_start`→`hang` 결과를 흉내 낸다 (깜빡임 시각은 스크립트의 `IDLE_BLINKS`, `WALK_BLINKS`, `HANG_BLINKS`)

Unity 에서 `Neko_parts.asset` 을 다시 가져오면 `Neko_timeline` 도 자동으로 다시 구워진다. 새 애니메이션 묶음을 더하면 `RESOURCES` 에 한 줄을 넣고, `Neko_parts.asset` 의 Bake Settings 추가 원본에 그 JSON 을 더한다.

PixelLab 에서 새로 받은 GIF 를 시트로만 바꿀 때:

```
python gif_to_sheet.py PixelLab/Jump_south-west.gif jump_raw
python gif_to_sheet.py PixelLab/Rotations_8dir.gif rotations --names rot_s,rot_se,rot_e,rot_ne,rot_n,rot_nw,rot_w,rot_sw
```

## 애니메이션 (Neko_parts 시트)

| 이름 | 만드는 곳 | 반복 | 용도 |
|---|---|---|---|
| `idle_breath` | JSON 태그 | O | 깜빡임 없는 숨쉬기 (재료) |
| `eye_half`, `eye_closed` | JSON 태그 | X | 눈 오버레이 (재료) |
| `walk_base` | JSON 태그 | O | 깜빡임 없는 걷기 (재료) |
| `idle` | `Neko_timeline` 굽기 | O | 실제로 재생하는 아이들. CharacterAnimator 의 Idle 에 연결 |
| `walk` | `Neko_timeline` 굽기 | O | 실제로 재생하는 걷기. CharacterAnimator 의 Walk 에 연결 (왼쪽 방향, 오른쪽은 flipX) |
| `hang_lift`, `hang_swing` | JSON 태그 | X / O | 들려 올라가기, 대롱대롱 (재료) |
| `hang_drop` | JSON 태그 (reverse) | X | `hang_lift` 를 거꾸로 (재료) |
| `hang_start` | `Neko_timeline` 굽기 | X | 드래그 시작 때 한 번 |
| `hang` | `Neko_timeline` 굽기 | O | 드래그 중 반복. CharacterAnimator 의 Hang 에 연결 |
| `hang_end` | `Neko_timeline` 굽기 | X | 내려놓을 때 한 번 |
| `hang_end_left` | `Neko_timeline` 굽기 | X | 왼쪽으로 흔들린 채 놓았을 때 한 번 (기존 hang 프레임을 이어 붙임) |
| `alarm_body` | JSON 태그 | X | 알림 반응 몸 동작 (재료) |
| `mark_in`, `mark_up`, `mark` | JSON 태그 | X | 느낌표 오버레이 (재료) |
| `alarm` | `Neko_timeline` 굽기 | X | 알림이 오면 한 번. CharacterAnimator 의 Alarm 에 연결, 끝나면 Idle |
| `touch_head_body` | JSON 태그 | X | 머리 쓰다듬기 반응 몸 동작 (재료) |
| `touch_head` | `Neko_timeline` 굽기 | X | 머리를 클릭했을 때 한 번. 끝나면 Idle |
| `touch_body_body` | JSON 태그 | X | 가슴 클릭 반응 몸 동작 (재료) |
| `touch_body` | `Neko_timeline` 굽기 | X | 가슴(몸 앞)을 클릭했을 때 한 번. 끝나면 Idle |
| `touch_tail_body` | JSON 태그 | X | 꼬리 클릭 반응 몸 동작 (재료) |
| `touch_tail` | `Neko_timeline` 굽기 | X | 꼬리를 클릭했을 때 한 번. 끝나면 Idle |
| `scribble_in`, `scribble_a~d` | JSON 태그 | X | 골뱅이 오버레이 (재료) |
| `doze_start_body` | JSON 태그 | X | 잠들기 몸 동작 (재료) |
| `doze_body` | JSON 태그 | O | 식빵 자세로 자기 반복 (재료) |
| `zzz_1~3` | JSON 태그 | X | Zzz 오버레이 (재료) |
| `doze_start` | `Neko_timeline` 굽기 | X | 잠들 때 한 번. 끝나면 `doze` |
| `doze` | `Neko_timeline` 굽기 | O | 자는 동안 반복. CharacterAnimator 의 Doze 에 연결 |
| `doze_rise` | JSON 태그 (reverse) | X | `doze_start_body` 를 거꾸로 (재료). 잠들기와 같은 속도라 지금 `doze_end` 에서는 쓰지 않는다 |
| `stretch_body` | JSON 태그 | X | 서서 기지개 (재료) |
| `notify_body` | JSON 태그 | X | 메시지 1차 안내 몸 동작 (재료) |
| `notify_poke_body` | JSON 태그 | X | 메시지 2차 재촉 몸 동작 (재료) |
| `tick_a`, `tick_b` | JSON 태그 | X | 재촉 효과 오버레이 (재료) |
| `notify` | `Neko_timeline` 굽기 | X | 메시지가 왔을 때 한 번. 끝나면 Idle |
| `notify_poke` | `Neko_timeline` 굽기 | X | 확인하지 않으면 일정 간격으로 한 번씩. 끝나면 Idle |
| `doze_end` | `Neko_timeline` 굽기 | X | 깨어날 때 한 번. 끝나면 Idle |
| `blush_1`, `blush_2` | JSON 태그 | X | 볼 터치 오버레이 (재료) |
| `groom_paw_body` | JSON 태그 | X | 딴짓 손 그루밍 몸 동작 (재료) |
| `groom_paw` | `Neko_timeline` 굽기 | X | 서 있는 동안 딴짓으로 한 번(`CharacterAmbient`). 끝나면 Idle |
| `ear_flick_body` | JSON 태그 | X | 딴짓 귀 파닥 몸 동작 (재료) |
| `ear_flick` | `Neko_timeline` 굽기 | X | 서 있는 동안 딴짓으로 한 번. 끝나면 Idle |
| `yawn_small_body` | JSON 태그 | X | 딴짓 작은 하품 몸 동작 (재료) |
| `tear` | JSON 태그 | X | 하품 끝 눈물 오버레이 (재료) |
| `yawn_small` | `Neko_timeline` 굽기 | X | 서 있는 동안 딴짓으로 한 번(밤에 가중치 증가). 끝나면 Idle |
| `eye_rub_body` | JSON 태그 | X | 딴짓 눈 비비기 몸 동작 (재료) |
| `eye_rub` | `Neko_timeline` 굽기 | X | 서 있는 동안 딴짓으로 한 번(밤에 가중치 증가). 끝나면 Idle |
| `nod_off_body` | JSON 태그 | X | 딴짓 서서 졸기 몸 동작 (재료) |
| `bubble` | JSON 태그 | O | 졸음 방울 (재료, 170ms x 7장 반복) |
| `wake_bubble`, `wake_pop`, `shock` | JSON 태그 | X | 깰 때 큰 방울, 터진 방울, 움찔 선 (재료) |
| `nod_off` | `Neko_timeline` 굽기 | X | 서 있는 동안 딴짓으로 한 번(밤에 가중치 증가). 끝나면 Idle |
| `hair_fix_body` | JSON 태그 | X | 딴짓 머리 넘기기 몸 동작 (재료) |
| `hair_fix` | `Neko_timeline` 굽기 | X | 서 있는 동안 딴짓으로 한 번. 끝나면 Idle |
| `hang_sleep_body` | JSON 태그 | O | 잠든 채 들림 몸 동작 (재료) |
| `hang_sleep` | `Neko_timeline` 굽기 | O | 자는 중에 들려 있는 동안 반복 |

## 부품 시트 (Parts/Neko_<묶음>)

애니메이션 묶음마다 PNG·JSON 한 쌍. 같이 쓰는 애니메이션은 한 묶음으로 두고, 오버레이는 처음 쓰는 애니메이션 묶음에 넣는다. 시트 에셋에서는 프레임·태그 이름으로 찾으므로 어느 묶음에 있든 모든 타임라인에서 쓸 수 있다. 프레임·태그 이름은 묶음끼리 겹치면 안 된다(시트가 굽지 않고 알린다).

| 리소스 | 프레임 | 쓰는 타임라인 |
|---|---|---|
| `Neko_idle` | `idle_breath_00~07`, `eye_half`, `eye_closed` | `idle` (눈 오버레이는 모든 타임라인) |
| `Neko_walk` | `walk_base_00~07` | `walk` |
| `Neko_hang` | `hang_lift_00~04`, `hang_swing_00~08` (태그 `hang_lift`, `hang_drop`, `hang_swing`) | `hang_start`, `hang`, `hang_end`, `hang_end_left` |
| `Neko_alarm` | `alarm_body_00~23`, `mark_in`, `mark_up`, `mark` | `alarm` |
| `Neko_touch_head` | `touch_head_body_00~15`, `blush_1`, `blush_2` | `touch_head` |
| `Neko_touch_body` | `touch_body_body_00~15` | `touch_body` |
| `Neko_touch_tail` | `touch_tail_body_00~19`, `scribble_in`, `scribble_a~d` | `touch_tail` |
| `Neko_doze` | `doze_start_body_00~11`, `doze_body_00~07`, `stretch_body_00~19`, `zzz_1~3` (태그 `doze_start_body`, `doze_rise`, `doze_body`, `stretch_body`) | `doze_start`, `doze`, `doze_end` |
| `Neko_notify` | `notify_body_00~15`, `notify_poke_body_00~19`, `tick_a`, `tick_b` | `notify`, `notify_poke` |
| `Neko_groom_paw` | `groom_paw_body_00~19` | `groom_paw` |
| `Neko_ear_flick` | `ear_flick_body_00~11` | `ear_flick` |
| `Neko_yawn_small` | `yawn_small_body_00~22`, `tear` | `yawn_small` |
| `Neko_eye_rub` | `eye_rub_body_00~19` | `eye_rub` |
| `Neko_nod_off` | `nod_off_body_00~34`, `bubble_00~06`, `wake_bubble`, `wake_pop`, `shock` | `nod_off` |
| `Neko_hair_fix` | `hair_fix_body_00~28` | `hair_fix` |
| `Neko_hang_sleep` | `hang_sleep_body_00~13`, `hang_zzz_1~3` | `hang_sleep` |

재료 태그 이름은 타임라인 이름과 겹치면 안 된다 (굽기가 겹치는 이름의 애니메이션을 덮어쓰지 않고 실패한다). 그래서 재료에는 `_base`, `_body` 같은 꼬리말을 붙인다.

CocoaLib 타임라인에서 아이들과 눈 깜빡임을 합성할 때 쓰는 재료.

| 프레임 | 내용 |
|---|---|
| `idle_breath_00~07` | 꼬리만 정리한 숨쉬기 (깜빡임 없음, 200ms) |
| `eye_half`, `eye_closed` | 눈 부분만 담긴 오버레이 (나머지는 투명). 머리 높이 0 기준. 먼 눈 윗줄 왼쪽 끝 흰자와 그 위 속눈썹 두 칸까지 덮어, 감았을 때 점이나 눈썹 같은 선이 남지 않는다 |
| `walk_base_00~07` | 걷기 (200ms, 양발 교대) |
| `hang_lift_00~04` | 들려 올라가기 (원본 3~7번째 프레임) |
| `hang_swing_00~08` | 대롱대롱 (원본 8~16번째 프레임. 17번째는 8번째와 거의 같아 이음매로 뺌). 원본에서 입이 빠진 `hang_swing_01` 은 idle 과 같은 입 한 점을 채움 |
| `alarm_body_00~23` | 알림 반응 (원본 2~25번째 프레임). 프레임마다 길이가 다름: 놀람 100~150ms, 둘러보기 150ms, 한숨 120~200ms, 정돈 120ms (스크립트의 `ALARM_MS`, 합계 3270ms). 고개를 돌리는 프레임은 얼굴 비교가 맞지 않아 `eyes` 기준점이 정확하지 않으므로 눈 오버레이를 겹치지 않는다 (원본에 눈 감기가 들어 있음) |
| `touch_head_body_00~15` | 머리 쓰다듬기 반응 (원본 2~17번째 프레임, 200ms) |
| `touch_body_body_00~15` | 가슴 클릭 반응 (원본 2~17번째 프레임, 200ms). 팔로 가리는 동안 얼굴이 앞으로 돌아 `eyes` 기준점이 오른쪽으로 8px 옮겨진다 |
| `touch_tail_body_00~19` | 꼬리 클릭 반응 (원본 2~21번째 프레임). 프레임마다 길이가 다름: 피함 120~150ms, 손 뻗기 100~150ms(원본 4번째는 꼬리 끝만 손에 보여 100ms 로 짧게), 잡아 끌기 150ms, 쥐고 흘김 200ms, 놓아줌 150~200ms (스크립트의 `TOUCH_TAIL_MS`, 합계 3240ms) |
| `scribble_in`, `scribble_a~d` | 골뱅이(짜증) 오버레이. 옅은 남회색 작은 소용돌이(8x7칸), 머리 위 왼쪽 (x 10~26, y 4~20). `a~d` 는 시계 방향 90도씩 돌린 모양이고 `b`, `d` 는 한 칸(2px) 아래. `scribble_in` 은 나타나고 사라질 때 쓰는 작은 모양. alignSocket 없음 |
| `doze_start_body_00~11` | 잠들기 (원본 2~13번째 프레임). 길이: 하품 300ms, 앉고 숙이기 200ms, 자리 잡기 250~300ms (스크립트의 `DOZE_START_MS`, 합계 2800ms) |
| `doze_body_00~07` | 식빵 자세로 자기 (원본 14~21번째 프레임, 300ms). 모든 프레임에 입이 있다. 프레임 크기 132x136 은 예전 옆으로 눕는 잠자기 때문에 넓힌 것으로, 그대로 둔다 |
| `notify_body_00~15` | 메시지 1차 안내 (원본 2~17번째 프레임). 길이: 150ms, 종이를 들어 보이는 7장만 200ms (스크립트의 `NOTIFY_MS`, 합계 2750ms). `notify_body_05` 는 종이가 입을 가려 입이 안 보이는 게 맞다 |
| `notify_poke_body_00~19` | 메시지 2차 재촉 (원본 2~21번째 프레임, 150ms, 합계 3000ms). 종이를 들고 있는 `notify_poke_body_06~15` 는 눈 영역(1차 원본 좌표 x 32~46, y 36~40)을 1차 원본 10번째 프레임의 질린 지토메 눈으로 덮고, 2차 얼굴이 1px 왼쪽이라 1px 옮겨 붙임 (`NOTIFY_POKE_EYES`). 원본에서 지울 픽셀이 생기면 `NOTIFY_POKE_ERASE` 에 적는다 |
| `tick_a`, `tick_b` | 재촉 표시. 종이 바로 왼쪽의 짧은 선 세 줄(위로 비스듬, 가로, 아래로 비스듬), 골뱅이와 같은 옅은 남회색. b 는 a 보다 2px 오른쪽 아래라 번갈아 쓰면 들썩인다. alignSocket 없음 |
| `stretch_body_00~19` | 서서 기지개 (원본 2~21번째 프레임). 길이: 팔 올리기 150ms, 버티기 200ms, 내리기 150ms, 원래 자세 120ms (스크립트의 `STRETCH_MS`, 합계 3150ms) |
| `zzz_1`, `zzz_2`, `zzz_3` | Zzz 오버레이. 골뱅이와 같은 옅은 남회색, 머리 오른쪽 위로 작은 z, 작은 z, 큰 z 가 비스듬히 올라간다(1, 2, 3개). alignSocket 없음 |
| `blush_1`, `blush_2` | 볼 터치 오버레이 (연함, 조금 진함). 가까운 쪽 눈 아래와 먼 쪽 볼에 몇 점, 맨살 위에만. alignSocket = `eyes` |
| `groom_paw_body_00~19` | 딴짓 손 그루밍 (원본 2~21번째 프레임, 200ms, 합계 4000ms). 머리카락 고정·입 보강·idle 꼬리 교체를 거친 그림 (위 4-1). 핥고 닦는 동안 원본에 눈 감기가 들어 있어 깜빡임 오버레이를 겹치지 않는다. 마지막 프레임은 손이 다 내려오기 직전이라 idle 로 넘어갈 때 손이 한 칸 내려온다 |
| `ear_flick_body_00~11` | 딴짓 귀 파닥 (원본 1, 2, 4, 9, 10 을 두 번 + 12 + idle 0번 머리). 길이 60~120ms (스크립트의 `EAR_FLICK`, 합계 900ms). 목 아래는 idle 0번 몸, 꼬리는 idle 꼬리 0→7 한 바퀴 (위 4-2) |
| `yawn_small_body_00~22` | 딴짓 작은 하품 (원본 41프레임 중 22장 + idle 0번). 길이 90~350ms (스크립트의 `YAWN`, 합계 2910ms). 몸·꼬리는 원본 그대로 (위 4-3) |
| `eye_rub_body_00~19` | 딴짓 눈 비비기 (원본 41프레임 중 19장 + idle 0번). 길이 100~150ms (스크립트의 `EYE_RUB`, 합계 2460ms). 몸·꼬리는 원본 그대로 (위 4-4) |
| `nod_off_body_00~34` | 딴짓 서서 졸기 (원본 41프레임 중 34장 + idle 0번). 길이 80~150ms (스크립트의 `NOD_OFF`, 합계 4600ms). 몸·꼬리는 원본 그대로 (위 4-5) |
| `bubble_00~06` | 졸음 방울 오버레이 7장(170ms씩). 입 앞에서 방울 두 개가 반 바퀴 엇갈려 왼쪽 위로 떠오르며 점 → 작은 방울 → 큰 방울로 커지다 톡 터진다. 옅은 하늘색 테두리 + 흰 하이라이트 |
| `wake_bubble`, `wake_pop` | 머리가 툭 떨어질 때 입 앞에서 부푸는 큰 방울(7칸), 깰 때 그 방울이 여덟 방향으로 터진 점 |
| `shock` | 화들짝 깰 때 머리 앞쪽 위 움찔 선 세 개(골뱅이와 같은 남회색). 방울·움찔 선 모두 머리 높이 0 기준이라 alignSocket=eyes 로 겹친다 |
| `hair_fix_body_00~28` | 딴짓 머리 넘기기 (원본 25프레임 200ms + 끝 깜빡임 4칸, 합계 5300ms). 원본 그대로에 idle 꼬리와 끝 깜빡임만 (위 4-6) |
| `hang_sleep_body_00~13` | 잠든 채 허리를 잡혀 들림 (원본 9~22번째 프레임, 200ms, 합계 2800ms, 반복). 흔들림 한 바퀴, 머리카락 고정 (위 4-7). `grab` 은 허리 (76, 64), `eyes` 는 쓰지 않음 |
| `hang_zzz_1~3` | 잠든 채 들림의 Zzz(z 하나 → 둘 → 셋). 늘어진 머리 위에서 왼쪽 위로. 위치가 그림에 들어 있어 alignSocket 없이 겹친다 |
| `tear` | 눈물 한 방울 오버레이. 가까운 쪽 눈 아래 바깥 모서리(원본 43, 41~42)에 밝은 빛 + 물방울 2칸. 머리 높이 0 기준이라 타임라인에서 alignSocket=eyes 로 겹친다 |
| `mark_in`, `mark_up`, `mark` | 느낌표 오버레이: 작게 → 길게 튀어 오름 → 자리 잡음. 얼굴 앞쪽 위 (x 8~18, y 18~44). 위치가 그림에 들어 있어 alignSocket 없이 겹친다 |

- 프레임 크기 132x136. 피벗은 위에서 130 번째 줄(발 밑)이다. 처음에는 128x136 이었고, 누워 자는 자세 때문에 왼쪽으로 4px 넓혔다(그림, 피벗, 기준점이 모두 4px 오른쪽으로 옮겨져 화면에서는 달라지지 않음).
- 슬라이스 `eyes`: 프레임마다 눈 기준점. 기본 (54, 50)이고 머리가 움직인 만큼 옮겨진다 (숨쉬기 3~5번째는 2px 위, 매달림은 좌우로 -2~+4px). 오버레이 프레임은 (54, 50).
- 슬라이스 `grab`: 목덜미 옷깃 뒤. 기본 (76, 74)이고 `eyes` 와 같은 만큼 옮겨진다. 드래그할 때 커서를 붙일 점. `hang_sleep_body` 만 허리 (76, 64).
- 타임라인에서 눈 블록의 alignSocket 을 `eyes` 로 두면 아래 레이어(숨쉬기) 프레임의 기준점에 맞춰 자동으로 옮겨진다 (3~5번째에서는 위로 2px).
- 0번째 프레임은 PixelLab 이 눈 주변을 조금 다르게 그려서 오버레이 가장자리가 1px 정도 어긋날 수 있다. 깜빡임은 0번째 프레임 구간(바퀴마다 0~200ms)만 피하면 된다.
- 피벗: 발 밑 (x=57, y=130).
- 리소스 크기: 묶음마다 가로 1065(한 줄 8칸, `RESOURCE_COLS`), 세로는 프레임 수에 따라 138~823. 모두 합쳐 366프레임, 16쌍. 한 장으로 합쳐 4096 한계에 가까워지던 것을 묶음별로 나눠, 시트 에셋이 JSON 마다 텍스처 한 장을 페이지로 쓴다. 나누면서 프레임 이름·그림·길이·기준점·태그는 한 장일 때와 같다.

## Unity 가져오기

1. `Assets/Art/Character/Neko/Parts/Neko_idle.json` 선택 → `Create > Cocoa > Lib > Sprite Sheet from JSON (Aseprite, TexturePacker)` 로 `Neko_parts.asset` 을 만들고, Bake Settings 의 추가 원본(Extra Sources)에 `Parts/` 의 나머지 JSON 14개를 위 표 순서대로 넣고 굽기 (한 장 `Neko_parts.json` 에서 옮겨 온 시트는 Import Source 만 `Parts/Neko_idle.json` 으로 바꾸고 추가 원본을 넣는다)
2. `Neko_parts.asset` 의 Bake Settings 에서 도트(Pixel Art) 켜기 (Point 필터, 압축 안 함), Pivot Mode = **원본 Sprite 설정 따르기**
3. `Create > Cocoa > Lib > Sprite Timeline` 으로 `Neko_timeline.asset` 을 만들고 Sheet = `Neko_parts`
4. 타임라인 `idle`: 반복 켬, 4800ms
   - 레이어 body: 애니메이션 블록 `idle_breath`, 0ms 부터 4800ms, 반복
   - 레이어 eyes: 프레임 블록 `eye_half` 386~446, `eye_closed` 446~536, `eye_half` 536~586, 모두 alignSocket = `eyes`
5. 타임라인 `walk`: 반복 켬, 4800ms
   - 레이어 body: 애니메이션 블록 `walk_base`, 0ms 부터 4800ms, 반복
   - 레이어 eyes: 1000ms 와 3700ms 에서 각각 `eye_half` 60 → `eye_closed` 90 → `eye_half` 50ms, 모두 alignSocket = `eyes`
6. 타임라인 `hang_start`: 반복 끔, 1000ms, 레이어 body 에 `hang_lift` (마지막 프레임 유지)
7. 타임라인 `hang`: 반복 켬, 3600ms, 레이어 body 에 `hang_swing` 반복, 레이어 eyes 는 2500ms 에 깜빡임
8. 타임라인 `hang_end`: 반복 끔, 1000ms, 레이어 body 에 `hang_drop` (마지막 프레임 유지)
9. 타임라인 `alarm`: 반복 끔, 3270ms, 레이어 body 에 `alarm_body` (마지막 프레임 유지), 레이어 mark 에 `mark_in` 100~160, `mark_up` 160~240, `mark` 240~900 (alignSocket 없음)
10. 타임라인 `touch_head`: 반복 끔, 3200ms, 레이어 body 에 `touch_head_body` (마지막 프레임 유지), 레이어 blush 에 `blush_1` 600~1000, `blush_2` 1000~2400, `blush_1` 2400~2800 (alignSocket = `eyes`)
11. 타임라인 `touch_body`: 반복 끔, 3200ms, 레이어 body 에 `touch_body_body` (마지막 프레임 유지), 레이어 blush 에 `blush_1` 600~1000, `blush_2` 1000~2000, `blush_1` 2000~2400 (alignSocket = `eyes`), 레이어 mark 에 `mark_in` 0~60, `mark_up` 60~140, `mark` 140~800 (alignSocket 없음)
12. 타임라인 `touch_tail`: 반복 끔, 3240ms, 레이어 body 에 `touch_tail_body` (마지막 프레임 유지), 레이어 scribble 에 `scribble_in` 1240~1320 → `scribble_a`~`d` 를 200ms 씩 차례로 → `scribble_in` 2360~2440 (alignSocket 없음)
13. 타임라인 `doze_start`: 반복 끔, 2800ms, 레이어 body 에 `doze_start_body` (마지막 프레임 유지)
14. 타임라인 `doze`: 반복 켬, 2400ms, 레이어 body 에 `doze_body` (반복), 레이어 zzz 에 `zzz_1` 0~500, `zzz_2` 500~1000, `zzz_3` 1000~1800 (alignSocket 없음)
15. 타임라인 `doze_end`: 반복 끔, 5250ms, 레이어 body 에 프레임 블록 `doze_start_body_11` → `00` 12개를 0~2100 에 이어 붙이고(길이는 스크립트의 `DOZE_RISE_MS`: 220, 200, 180, 150×7, 220, 230), `stretch_body` 2100~5250 (마지막 프레임 유지). 일어나는 구간은 잠들기와 프레임을 공유해 시트 길이를 바꿀 수 없어서 블록 길이로 속도를 따로 준다
16. 타임라인 `notify`: 반복 끔, 2750ms, 레이어 body 에 `notify_body` (마지막 프레임 유지)
17. 타임라인 `notify_poke`: 반복 끔, 3000ms, 레이어 body 에 `notify_poke_body` (마지막 프레임 유지), 레이어 tick 에 `tick_a` 900, `tick_b` 1500, `tick_a` 1950 (각 150ms) (alignSocket 없음)
18. 타임라인 `groom_paw`: 반복 끔, 4000ms, 레이어 body 에 `groom_paw_body` (마지막 프레임 유지)
19. 타임라인 `ear_flick`: 반복 끔, 900ms, 레이어 body 에 `ear_flick_body` (마지막 프레임 유지)
20. 타임라인 `yawn_small`: 반복 끔, 2910ms, 레이어 body 에 `yawn_small_body` (마지막 프레임 유지), 레이어 tear 에 프레임 `tear` 2290~2790ms (alignSocket `eyes`)
21. 타임라인 `eye_rub`: 반복 끔, 2460ms, 레이어 body 에 `eye_rub_body` (마지막 프레임 유지)
22. 타임라인 `nod_off`: 반복 끔, 4600ms. 레이어 body 에 `nod_off_body` (마지막 프레임 유지), 레이어 bubble 에 애니메이션 `bubble` 910~2710ms (반복, alignSocket `eyes`), 레이어 wake 에 프레임 `wake_bubble` 2710~2860ms·`wake_pop` 2860~3010ms, 레이어 shock 에 프레임 `shock` 2860~3190ms (모두 alignSocket `eyes`)
23. 타임라인 `hair_fix`: 반복 끔, 5300ms, 레이어 body 에 `hair_fix_body` (마지막 프레임 유지)
24. 타임라인 `hang_end_left`: 반복 끔, 950ms, 레이어 body 에 프레임 `hang_swing_04` 0~150ms, `hang_swing_06` 150~300ms, `hang_swing_07` 300~450ms, `hang_lift_02` 450~600ms, `hang_lift_01` 600~750ms, `hang_lift_00` 750~950ms (마지막 칸 유지)
25. 시트 `Neko_parts.asset` Bake Settings 추가 원본에 `Parts/Neko_hang_sleep.json` 을 더하고 다시 굽기
26. 타임라인 `hang_sleep`: 반복 켬, 2800ms, 레이어 body 에 `hang_sleep_body`(반복), 레이어 zzz 에 프레임 `hang_zzz_1` 0~500ms, `hang_zzz_2` 500~1000ms, `hang_zzz_3` 1000~1800ms
27. 굽기

## PixelLab 설정 (같은 캐릭터로 동작을 더 뽑을 때)

- Humanoid, Camera View = Low Top-Down, Sprite Size = 64px, 방향 = **South-West** (오른쪽은 flipX)
- 큰 동작(걷기, 점프, 손 흔들기, 몸 말고 자기, 허둥지둥)은 PixelLab, 미세한 움직임(숨쉬기, 깜빡임, 흔들림)은 후처리로 만든다.
- PixelLab은 눈 깜빡임을 넣지 않게 Negative description 에 `blinking, closed eyes`를 넣는다. 깜빡임은 이 스크립트 방식으로 넣는다.
- 동작 추가 화면의 **Custom** 모드에는 Negative 칸이 없다. 대신 More 에서 `Keep first frame (idle pose)` 를 켜고(첫 프레임 = idle), Subject 에 `cat girl with cat ears, light blue yukata and a fluffy white tail`, Starting pose 에 `standing upright in a relaxed neutral pose, arms down at her sides` 를 넣고, 막고 싶은 것은 프롬프트 끝에 문장으로 적는다 (`Ends in the exact same pose as the first frame, feet stay planted, no camera movement. Eyes stay open the whole time with no blinking.`)
- 손을 올리는 동작은 `elbow bent and kept close to her body`, `The arm never swings out to the side`, `Small, gentle movements` 를 넣지 않으면 팔을 옆으로 크게 휘두른다. 귀 뒤처럼 얼굴 옆을 만지게 하면 고개를 정면으로 돌려 얼굴이 무너지므로, 얼굴 앞(볼, 귀 앞)을 만지게 하고 `Her head and face keep facing the same south-west direction the whole time` 를 넣는다.
