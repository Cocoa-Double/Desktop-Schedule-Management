"""Neko 아이들 부품 시트 생성.

PixelLab 에서 뽑은 Idle(south-west, 92x92, 8프레임) GIF 를 받아 꼬리 끝을 정리하고,
CocoaLib 타임라인에서 합성할 부품 시트를 애니메이션 묶음(RESOURCES)마다 Neko_<묶음>.png/json(Aseprite JSON Array)으로 만든다.
Unity 의 Neko_parts.asset 이 Neko_idle.json 을 첫 원본, 나머지를 추가 원본으로 한 시트에 합친다.

사용법:  python build_neko_idle.py <Idle GIF> <부품 시트 출력 폴더> [<미리보기 폴더>] [--walk <Walk GIF>] [--hang <Hang GIF>] [--alarm <Alarm GIF>] [--touch-head <TouchHead GIF>] [--touch-body <TouchBody GIF>] [--touch-tail <TouchTail GIF>] [--doze <Doze GIF>] [--stretch <Stretch GIF>] [--notify <Notify GIF>] [--notify-poke <NotifyPoke GIF>] [--groom-paw <GroomPaw GIF>] [--ear-flick <EarFlick GIF>] [--yawn <YawnStand GIF>] [--eye-rub <EyeRub GIF>] [--nod-off <NodOff GIF>] [--hair-fix <HairFix GIF>] [--hang-sleep <HangSleep GIF>]
예:      python build_neko_idle.py PixelLab/Idle_v3_idle_breathing_south-west.gif ../../../Assets/Art/Character/Neko/Parts . --walk PixelLab/Idle_v3_walking_south-west.gif --hang PixelLab/Hang_south-west.gif --alarm PixelLab/Alarm_south-west.gif --touch-head PixelLab/TouchHead_south-west.gif --touch-body PixelLab/TouchBody_south-west.gif --touch-tail PixelLab/TouchTail_south-west.gif --doze PixelLab/Doze_south-west.gif --stretch PixelLab/Stretch_south-west.gif --notify PixelLab/Notify_south-west.gif --notify-poke PixelLab/NotifyPoke_south-west.gif --groom-paw PixelLab/GroomPaw_south-west.gif --ear-flick PixelLab/EarFlick_south-west.gif --yawn PixelLab/YawnStand_south-west.gif --eye-rub PixelLab/EyeRub_south-west.gif --nod-off PixelLab/NodOff_south-west.gif --hair-fix PixelLab/HairFix_south-west.gif --hang-sleep PixelLab/HangSleep_south-west.gif
필요:    pip install pillow numpy

부품 시트 내용:
  idle_breath_00~07  꼬리만 정리한 숨쉬기(깜빡임 없음, 200ms)
  eye_half, eye_closed  눈만 담긴 오버레이(머리 높이 0 기준)
  슬라이스 "eyes"  프레임마다 눈 기준점. 숨쉬기 3~5번째 프레임은 머리가 2px 위에 있다. 타임라인에서 alignSocket = eyes 로 맞춰 겹친다.
  walk_base_00~07  걷기 8프레임(200ms). --walk 를 줄 때만
  hang_lift_00~04  들려 올라가기(원본 3~7번째 프레임). --hang 을 줄 때만
  hang_swing_00~08 대롱대롱 반복(원본 8~16번째 프레임, 17번째는 8번째와 거의 같아 이음매로 뺌)
  태그 hang_drop   hang_lift 를 거꾸로 재생하는 내려놓기(프레임은 공유)
  걷기·매달림 프레임 중 원본에 입이 빠진 프레임(hang_swing_01)은 idle 과 같은 입 한 점을 채운다
  alarm_body_00~23 알림 반응(원본 2~25번째 프레임, 프레임마다 길이가 다름: ALARM_MS, 합계 3270ms): 깜짝 놀라 꼬리털이 부풂 → 좌우로 둘러봄 → 안심하고 몸을 정돈. 마지막이 서 있는 자세라 idle 로 이어진다
                   고개를 돌리는 프레임은 얼굴 위치를 믿을 수 없어 입 채우기를 하지 않는다
  touch_head_body_00~15 머리 쓰다듬기 반응(원본 2~17번째 프레임). 타임라인 이름 touch_head 와 겹치지 않게 _body 를 붙인다: 귀가 눌렸다 올라옴 → 눈을 내리깔고 → 기분 좋게 눈 감음 → 꼬리 살랑
  touch_body_body_00~15 가슴(몸 앞) 클릭 반응(원본 2~17번째 프레임): 움찔 → 팔로 가리고 경계 → 눈 감고 한숨 → 원래대로
  touch_tail_body_00~19 꼬리 클릭 반응(원본 2~21번째 프레임, 길이는 TOUCH_TAIL_MS): 꼬리를 피함 → 손을 뻗어 꼬리를 잡아 앞으로 → 쥐고 뾰로통하게 흘김 → 놓아줌
  scribble_in, scribble_a~d  꼬리 클릭 때 머리 위 왼쪽에 뜨는 작은 골뱅이(짜증) 오버레이. 작게 나타나 90도씩 돌며 위아래로 들썩이다 작게 사라진다. 위치가 그림에 들어 있어 기준점 맞춤 없이 겹친다
  doze_start_body_00~11 잠들기(원본 2~13번째 프레임, 길이는 DOZE_START_MS): 하품 → 천천히 무릎 꿇고 앉음 → 앞으로 숙여 식빵 자세(손은 소매 속, 꼬리는 몸에 감음)
  doze_body_00~07  식빵 자세로 자기 반복(원본 14~21번째 프레임, 300ms). 숨 쉬는 정도로만 움직인다. 입이 빠진 프레임이 있으면 DOZE_MOUTH 로 채운다
  태그 doze_rise    doze_start_body 를 거꾸로 재생하는 일어나기(식빵 자세 → 서서 하품, 프레임은 공유)
  stretch_body_00~19 서서 기지개(원본 2~21번째 프레임, 길이는 STRETCH_MS): 팔을 올려 깍지 → 눈 감고 버팀 → 팔 내림 → 원래 자세
  notify_body_00~15 메시지 1차 안내(원본 2~17번째 프레임, NOTIFY_MS): 귀 쫑긋 → 오른손으로 가슴 섶에서 작은 흰 종이를 꺼내 얼굴 앞에 들어 보임(질린 지토메) → 다시 넣음
  notify_poke_body_00~19 메시지 2차 재촉(원본 2~21번째 프레임, 150ms): 오른손을 가슴 섶에 넣어 종이를 꺼냄 → 보는 사람 쪽으로 콕콕 내밂 → 다시 넣음.
                   종이를 들고 있는 동안의 눈은 1차의 질린 지토메 눈으로 덮어 표정을 맞춘다(NOTIFY_POKE_EYES, --notify 가 함께 있어야 한다)
  groom_paw_body_00~19 딴짓 손 그루밍(원본 2~21번째 프레임, 200ms): 손등을 고양이처럼 핥고 그 손으로 볼과 귀 앞을 한 번 닦고 내림.
                   원본을 그대로 쓰지 않고 머리카락 자글거림 고정(stabilize_hair) → 입 보강(GROOM_PAW_MOUTH) → 거의 멈춘 꼬리를 idle 꼬리로 교체(swap_idle_tail)
  ear_flick_body_00~11 딴짓 귀 파닥(길이는 EAR_FLICK, 합계 900ms): 몸은 그대로 귀만 옆으로 눕혔다 세우기를 빠르게 두 번.
                   원본 프레임 순서·길이를 바꿔 쓰고, 목 아래는 idle 0번 몸, 꼬리는 idle 꼬리를 동작 길이에 맞춰 한 바퀴(idle_body_with_tail)
  yawn_small_body_00~22 딴짓 작은 하품(길이는 YAWN, 합계 2910ms): 서서 손으로 입을 가리고 고개를 젖혀 길게 하품하고, 손을 내린 뒤 졸린 눈.
                   원본 41프레임에서 구간별로 골라 길이를 줄였고, 마지막은 idle 0번 프레임. 몸·꼬리는 원본 그대로
  tear             하품 끝 졸린 눈에 겹치는 눈물 한 방울 오버레이(머리 높이 0 기준, alignSocket=eyes). 겹치는 구간은 YAWN_TEAR_MS
  eye_rub_body_00~19 딴짓 눈 비비기(길이는 EYE_RUB, 합계 2460ms): 오른손을 동그랗게 말아 가까운 쪽 눈을 비비고 내린 뒤 졸린 눈.
                   원본 41프레임에서 골라 쓰고, 손을 댄 채 멈춘 구간은 한 장 걸러 130ms 로 넘겨 비비적거리게 했다. 마지막은 idle 0번 프레임. 몸·꼬리는 원본 그대로
  nod_off_body_00~34 딴짓 서서 졸기(길이는 NOD_OFF, 합계 4600ms): 꾸벅꾸벅 졸며 꼬리가 처지고, 머리가 툭 떨어지자 화들짝 깨어 꼬리가 부풀었다 가라앉는다.
                   원본 41프레임에서 골라 줄였고 입이 빠진 두 프레임은 NOD_OFF_MOUTH 로 보강. 몸·꼬리는 원본 그대로
  bubble_00~06     졸음 방울(170ms씩, 태그 bubble 반복). 입 앞에서 방울 두 개가 엇갈려 떠오르며 커지다 톡 터진다. alignSocket=eyes
  wake_bubble, wake_pop  머리가 툭 떨어질 때 부푸는 큰 방울, 깰 때 그 방울이 터진 자리. alignSocket=eyes
  shock            화들짝 깰 때 머리 앞쪽 위 움찔 선 세 개(남회색). alignSocket=eyes
  hair_fix_body_00~39 딴짓 머리 넘기기(원본 2~41번째 프레임, 200ms, 합계 8000ms): 오른손을 볼로 올려 얼굴 옆 머리를 귀 뒤로 넘기고 내린 뒤 은근히 만족한 표정.
                   머리카락 자글거림만 고정(stabilize_hair), 박자·몸·꼬리는 원본 그대로
  hang_sleep_body_00~13 잠든 채 허리를 잡혀 들림(원본 9~22번째 프레임, 200ms, 합계 2800ms, 태그 반복): 허리에서 반으로 접혀 머리·팔·다리가 축 늘어진 채 살짝 흔들린다.
                   원본 40프레임 중 서 있다 접히는 앞뒤 구간을 빼고, 흔들림 한 바퀴(끝 다음 칸이 첫 칸과 거의 같음)만 쓴다. 머리카락 자글거림은 접힌 머리 높이로 고정.
                   grab 은 목덜미가 아니라 허리(HANG_SLEEP_GRAB), eyes 기준점은 쓰지 않는다
  hang_zzz_1~3     잠든 채 들림의 Zzz(z 하나 → 둘 → 셋). 늘어진 머리 위에서 왼쪽 위로 올라간다. 위치가 그림에 들어 있어 기준점 맞춤 없이 겹친다
  tick_a, tick_b   종이를 내밀 때 종이 왼쪽에 뜨는 짧은 선 세 줄(재촉 표시). 번갈아 쓴다
  zzz_1~3          잠자기 머리 위 Zzz 오버레이(z 하나 → 둘 → 셋). 위치가 그림에 들어 있어 기준점 맞춤 없이 겹친다
  blush_1, blush_2 볼 터치 오버레이(연함, 조금 진함). 눈 오버레이처럼 eyes 기준점으로 맞춰 겹친다
  mark_in, mark_up, mark  느낌표 오버레이(작게 → 크게 튀어 오름 → 자리 잡음). 위치가 그림에 들어 있어 기준점 맞춤 없이 겹친다
  눈 기준점은 걷기·매달림 프레임마다 idle 얼굴과 맞춰 위치(좌우·위아래)를 자동으로 찾는다
  슬라이스 "grab"  목덜미(드래그할 때 커서를 붙일 점). 눈 기준점과 같은 만큼 따라 움직인다
  슬라이스 "pivot"  발 밑 (x=57, y=130, 프레임 위에서부터). 모든 프레임 공통
프레임 크기는 132x136(원본 66x68 의 2배). 걷기·매달림에서 발이 기준선 아래로, 들려 올라갈 때 귀가 위로 조금 나가므로 위아래에 여유를 두고,
누워 자는 자세가 옆으로 길어 왼쪽에 2칸(132 기준 4px) 여유를 둔다. 피벗은 위에서 130 번째 줄. 처음에는 128x136(피벗 x=53)이었다.
아래 주석의 "128" 은 이 확대 캔버스를 뜻한다(가로는 132).
미리보기는 타임라인 idle / walk 와 같은 결과를 흉내 내서 Neko_idle_preview.gif, Neko_walk_preview.gif 로 저장한다.
"""
import json
import os
import sys
import numpy as np
from PIL import Image, ImageSequence

ARGS = list(sys.argv[1:])


def pop_option(name):
    if name in ARGS:
        k = ARGS.index(name)
        value = ARGS[k + 1]
        del ARGS[k:k + 2]
        return value
    return None


WALK_SRC = pop_option("--walk")
HANG_SRC = pop_option("--hang")
ALARM_SRC = pop_option("--alarm")
TOUCH_HEAD_SRC = pop_option("--touch-head")
#== 머리 쓰다듬기 원본에서 쓸 프레임. 0 은 기본 자세라 뺀다
TOUCH_HEAD = range(1, 17)
TOUCH_BODY_SRC = pop_option("--touch-body")
#== 가슴 클릭 원본에서 쓸 프레임. 0 은 기본 자세라 뺀다
TOUCH_BODY = range(1, 17)
DOZE_SRC = pop_option("--doze")
#== 잠자기(식빵 자세) 원본에서 쓸 프레임. 0 은 기본 자세라 뺀다. 1~12 잠들기, 13~20 자는 반복(20 과 13 이 이어진다)
DOZE_START = range(1, 13)
DOZE_LOOP = range(13, 21)
#== 잠들기 프레임별 길이(ms). 하품은 느리게, 웅크리며 자리 잡는 끝은 조금 느리게. 합계 2800ms
DOZE_START_MS = [300, 300] + [200] * 7 + [250, 250, 300]
DOZE_LOOP_MS = 300
#== 원본에서 입이 빠진 자는 프레임(원본 좌표). 지금 원본은 모두 입이 있어 비어 있다
DOZE_MOUTH = {}
#== 잠자기 Zzz (시작 ms, 끝 ms, 프레임). 반복 한 바퀴(2400ms)에 맞춰 z 가 하나씩 늘었다가 사라진다
DOZE_ZZZ = [(0, 500, "zzz_1"), (500, 1000, "zzz_2"), (1000, 1800, "zzz_3")]
STRETCH_SRC = pop_option("--stretch")
#== 기지개 원본에서 쓸 프레임. 0 은 기본 자세라 뺀다
STRETCH = range(1, 21)
#== 기지개 프레임별 길이(ms). 팔을 올려 버티는 구간만 조금 머문다. 합계 3150ms
STRETCH_MS = ([150, 150]          # 기본 자세, 눈 반쯤 (원본 1~2)
              + [150] * 4         # 팔이 올라감 (3~6)
              + [200] * 6         # 팔을 위로 깍지 끼고 눈 감고 버팀 (7~12)
              + [150] * 3         # 팔을 내림 (13~15)
              + [120] * 5)        # 원래 자세로 (16~20)
#== 깨어나기에서 일어나는 구간(잠들기 역재생) 프레임별 길이(ms), doze_start_body_11 → 00 순서. 잠들기보다 빠르게, 합계 2100ms.
#== 프레임은 잠들기와 공유하므로 시트가 아니라 doze_end 타임라인의 프레임 블록 길이로 준다
DOZE_RISE_MS = [220, 200, 180] + [150] * 7 + [220, 230]
NOTIFY_SRC = pop_option("--notify")
NOTIFY_POKE_SRC = pop_option("--notify-poke")
#== 메시지 1차 안내: 원본 1~16. 종이를 들어 보이는 구간(7~13)만 조금 머문다. 합계 2750ms
NOTIFY = range(1, 17)
NOTIFY_MS = [150] * 6 + [200] * 7 + [150] * 3
#== 메시지 2차 재촉: 원본 1~20, 150ms. 합계 3000ms
NOTIFY_POKE = range(1, 21)
NOTIFY_POKE_MS = 150
#== 2차 원본에서 지울 픽셀 {프레임: [(x, y), ...]} → 같은 자리를 다음 프레임 픽셀로 덮는다. 지금 원본은 지울 것이 없다
NOTIFY_POKE_ERASE = {}
#== 2차 표정을 1차와 맞춘다: 종이를 들고 있는 원본 프레임(7~16)의 눈을 1차 원본 10번째 프레임의 질린 지토메 눈으로 덮는다.
#== 눈 영역(1차 원본 좌표 x 32~46, y 36~40)을 2차 얼굴 위치에 맞춰 (dx, dy) 만큼 옮겨 붙인다
NOTIFY_POKE_EYES = {"frames": range(7, 17), "src": 10, "box": (32, 36, 47, 41), "offset": (-1, 0)}
#== 2차 효과 (시작 ms, 끝 ms, 프레임). 종이를 내미는 박자(원본 7, 11, 14번째)에 짧은 선
NOTIFY_POKE_FX = [(t, t + 150, "tick_" + "ab"[k % 2]) for k, t in enumerate((900, 1500, 1950))]
TOUCH_TAIL_SRC = pop_option("--touch-tail")
#== 꼬리 클릭 원본에서 쓸 프레임. 0 은 기본 자세라 뺀다
TOUCH_TAIL = range(1, 21)
#== 꼬리 클릭 프레임별 길이(ms). 합계 3240ms
TOUCH_TAIL_MS = ([120, 120, 150]                  # 꼬리를 피하고 귀가 눕음 (원본 1~3)
                 + [100, 150, 150]                # 손을 뻗음. 4 는 꼬리 끝만 손에 보여 짧게 지나간다 (4~6)
                 + [150] * 3                      # 꼬리를 잡아 앞으로 (7~9)
                 + [200] * 6                      # 쥐고 뾰로통하게 흘김 (10~15)
                 + [150] * 3                      # 놓아줌, 꼬리가 뒤로 (16~18)
                 + [150, 200])                    # 원래 자세 (19~20)
#== 알림 원본에서 쓸 프레임. 0 은 기본 자세라 뺀다
ALARM = range(1, 25)
#== 알림 프레임별 길이(ms). 놀람은 빠르게, 둘러보기는 보통, 눈 감고 한숨 쉬는 순간만 조금 머문다. 합계 3270ms
ALARM_MS = ([100, 100, 120, 150, 150]          # 놀람, 꼬리털 부풂 (원본 1~5)
            + [150] * 6                         # 좌우로 둘러봄 (6~11)
            + [120]                             # 앞으로 돌아옴 (12)
            + [120, 120, 150, 200, 200]         # 손을 가슴에, 눈 감고 한숨 (13~17)
            + [120] * 7)                        # 눈 뜨고 옷 정돈, 손 내림 (18~24)
GROOM_PAW_SRC = pop_option("--groom-paw")
#== 손 그루밍(딴짓): 원본 1~20, 200ms. 합계 4000ms. 0 은 기본 자세라 뺀다
GROOM_PAW = range(1, 21)
GROOM_PAW_MS = 200
#== 손 그루밍 입 보강 {원본 프레임: [(x, y, 색)]}. 원본에서 입이 빠지거나 튀는 프레임에 입을 다시 찍는다. 색이 맨살이면 그 자리를 지운다.
#== 입 위치는 정수리 실루엣이 아니라 눈 위치를 기준으로 잡았다(머리카락만 출렁이는 구간이 있어 실루엣 기준이면 입이 튄다)
GROOM_PAW_MOUTH = {
    3: [(34, 42, "af4562")],
    5: [(35, 42, "7c224a")],                                    # 핥기 직전, 손등 바로 위 어두운 입
    6: [(34, 42, "7c224a")],
    11: [(36, 41, "fcd7bb")],                                   # 핥은 직후 11~13 은 눈 위치가 같아 입도 (35,42). 11 은 그 자리를 손이 가려 원본 입만 지움
    12: [(33, 42, "fcd7bb"), (35, 42, "af4562")],               # 손 옆에 붙은 원본 입은 지우고 13 과 같은 자리에
    14: [(35, 42, "af4562")],
    17: [(35, 43, "7c224a"), (36, 43, "af4562")],               # 16 과 같은 2px 입
    18: [(35, 43, "af4562")],                                   # 손이 내려오는 17~20 은 입이 (35~36,43) → (35,42) 로 한 칸씩만 움직이게
    19: [(34, 42, "fcd7bb"), (35, 42, "af4562")],
}
EAR_FLICK_SRC = pop_option("--ear-flick")
#== 귀 파닥(딴짓): 원본은 귀를 한 번 눕혀(2~8) 오래 버티다 세우는(9~10) 그림이라, 프레임 순서와 길이를 바꿔 빠르게 두 번 파닥이게 한다.
#== (원본 프레임, ms). None 은 idle 0번 프레임 머리로 끝내 idle 로 그대로 이어지게 한 것. 합계 900ms
EAR_FLICK = [(1, 60), (2, 60), (4, 120), (9, 60), (10, 60),      # 귀를 눕혔다 세움
             (1, 60), (2, 60), (4, 100), (9, 60), (10, 60),      # 한 번 더
             (12, 100), (None, 100)]                             # 자리 잡기 → idle 머리
#== 원본은 1 번부터 입이 한 톤 어두운 색(88394b)이라 idle 입 색으로 맞춘다
EAR_FLICK_MOUTH = {"from": "88394b", "to": "af4562", "box": (34, 41, 37, 44)}
YAWN_SRC = pop_option("--yawn")
#== 작은 하품(딴짓): 원본은 41프레임 x 200ms = 8.2초라, 구간마다 프레임을 골라 길이를 줄인다. (원본 프레임, ms). None 은 idle 0번 프레임. 합계 2910ms
YAWN = [(2, 100), (4, 90), (5, 90), (6, 90),                       # 손을 입으로
        (7, 90), (9, 90), (11, 90), (13, 90), (15, 90), (17, 90),  # 입을 가리고 고개를 숙이며 하품 시작
        (18, 110), (20, 110), (22, 110),                           # 고개를 젖힘
        (24, 200), (27, 350), (30, 200),                           # 하품 절정. 여기만 길게
        (32, 100), (33, 100), (34, 100),                           # 손을 내림
        (35, 150), (37, 150), (39, 200),                           # 졸린 눈(눈물 오버레이 구간)
        (None, 120)]                                               # idle 머리로 끝
#== 눈물 오버레이를 겹치는 구간(ms): 졸린 눈 세 장 동안. 타임라인 yawn_small 의 tear 블록과 같게
YAWN_TEAR_MS = (2290, 2790)
EYE_RUB_SRC = pop_option("--eye-rub")
#== 눈 비비기(딴짓): 원본은 41프레임 x 200ms = 8.2초이고 손을 얼굴에 댄 채(7~31) 거의 멈춰 있어, 그 구간에서 미세하게 다른 프레임을 한 장 걸러 넘겨 비비적거리게 한다.
#== (원본 프레임, ms). None 은 idle 0번 프레임. 합계 2460ms
EYE_RUB = [(3, 100), (4, 110), (5, 110), (6, 110), (7, 120),                       # 손을 눈으로
           (9, 130), (11, 130), (13, 130), (15, 130), (17, 130), (19, 130), (21, 130), (23, 130),  # 비비기
           (31, 110), (32, 110), (33, 110), (34, 120),                              # 손을 내림
           (35, 150), (37, 150),                                                    # 졸린 눈
           (None, 120)]                                                             # idle 머리로 끝
NOD_OFF_SRC = pop_option("--nod-off")
#== 서서 졸기(딴짓): 원본 41프레임 x 200ms = 8.2초를 줄인다. 꼬리가 처졌다 깨며 부푸는 것은 원본 그림 그대로. (원본 프레임, ms). None 은 idle 0번 프레임. 합계 4600ms
NOD_OFF = ([(3, 100), (4, 120), (5, 120), (6, 120)]                 # 눈이 감김
           + [(i, 150) for i in range(7, 22)]                        # 꾸벅꾸벅 졸기, 꼬리가 처짐(졸음 방울)
           + [(22, 150), (23, 150), (24, 80), (25, 100)]             # 머리 툭 → 화들짝(방울 팡, 움찔 선)
           + [(i, 120) for i in range(26, 30)]                       # 꼬리 부푼 채 정색
           + [(i, 110) for i in range(30, 34)]                       # 꼬리가 가라앉음
           + [(34, 120), (36, 120), (38, 150), (None, 100)])         # 마무리 → idle 머리
#== 입 보강 {원본 프레임: [(x, y, 색)]}: 눈이 감기기 시작하는 6 과 머리가 툭 떨어지는 22 에 입이 빠져 있다. 22 는 머리가 내려간 만큼 졸 때 입(2px)을 내림
NOD_OFF_MOUTH = {6: [(35, 42, "af4562")], 22: [(34, 46, "af4562"), (35, 46, "af4562")]}
#== 연출 구간(ms, 타임라인 nod_off 와 같게): 졸음 방울(bubble 반복), 큰 방울, 팡 터짐, 움찔 선
NOD_OFF_BUBBLE_MS = (910, 2710)
NOD_OFF_FX = [(2710, 2860, "wake_bubble"), (2860, 3010, "wake_pop"), (2860, 3190, "shock")]
HAIR_FIX_SRC = pop_option("--hair-fix")
#== 머리 넘기기(딴짓): (원본 프레임, ms, 눈). 원본 25프레임은 그대로(200ms) 쓴다. 끝에서 원본은 눈을 치켜뜬 채라 idle 눈과 이어지지 않아,
#== 마지막 프레임에서 깜빡임처럼 눈을 감았다가(반쯤 → 감음) idle 0번에서 반쯤 → 뜬 눈으로 돌아온다. 프레임 None 은 idle 0번, 눈 None 은 그 그림 그대로
HAIR_FIX = ([(i, 200, None) for i in range(25)]
            + [(24, 60, "half"), (24, 90, "closed"), (None, 90, "closed"), (None, 60, "half")])
#== 꼬리: 원본은 꼬리가 펴진 채 멈춰 있어 idle 꼬리 8장을 동작 전체 길이에 HAIR_FIX_TAIL_CYCLES 바퀴 돌린다(0 에서 시작해 7 로 끝나 idle 로 이어짐)
HAIR_FIX_TAIL_CYCLES = 3
#== 꼬리 칸 아래(y 70~)도 덮기 시작할 x(발 오른쪽). 원본 꼬리 끝이 idle 꼬리 칸 밖에 남지 않게
HAIR_FIX_TAIL_FLOOR_X0 = 56
#== 눈을 바꿀 곳(원본 92 좌표, x0, y0, x1, y1): 먼 눈, 가까운 눈. 원본 끝 눈은 idle 보다 윗꺼풀이 한 줄 높아 한 줄 위까지 덮는다
HAIR_FIX_EYE_BOXES = [(31, 35, 36, 42), (38, 35, 46, 42)]
HANG_SLEEP_SRC = pop_option("--hang-sleep")
#== 잠든 채 허리를 잡혀 들림(반복): 원본 0~6 은 서 있다 접히고 33~39 는 다시 서는 구간이라 뺀다. 8~21 이 흔들림 한 바퀴(22 가 8 과 거의 같아 이어진다)
HANG_SLEEP = range(8, 22)
HANG_SLEEP_MS = 200
#== 허리를 잡는 점(132x136 시트 기준). 접힌 등 위쪽, 원본 (50, 44)
HANG_SLEEP_GRAB = (76, 64)
#== 머리카락 자글거림 고정 범위(원본 행): 접힌 머리의 정수리 실루엣 행과 머리카락을 고칠 아래 끝
HANG_SLEEP_CROWN = (38, 50)
HANG_SLEEP_HEAD_Y1 = 64
#== 매달림 원본에서 쓸 프레임(0 부터). 0~2 는 서 있는 그림이라 뺀다
HANG_LIFT = range(2, 7)
HANG_SWING = range(7, 16)
SRC = ARGS[0] if len(ARGS) > 0 else "PixelLab/Idle_v3_idle_breathing_south-west.gif"
PARTS_OUT = ARGS[1] if len(ARGS) > 1 else "out"
PREVIEW_DIR = ARGS[2] if len(ARGS) > 2 else None

#== 타임라인 깜빡임 순서(시작부터 ms): 반감음 60 → 감음 90 → 반감음 50
BLINK = [(0, 60, "eye_half"), (60, 150, "eye_closed"), (150, 200, "eye_half")]
IDLE_BLINKS = [386]
WALK_BLINKS = [1000, 3700]
HANG_BLINKS = [2500]
#== 머리 쓰다듬기 볼 터치 (시작 ms, 끝 ms, 프레임). 눈을 내리까는 순간부터 번졌다가 꼬리를 흔들 때 옅어진다
TOUCH_HEAD_BLUSH = [(600, 1000, "blush_1"), (1000, 2400, "blush_2"), (2400, 2800, "blush_1")]
#== 가슴 클릭: 움찔하는 순간 느낌표, 팔로 가리는 동안 볼 터치
TOUCH_BODY_OVERLAYS = [(0, 60, "mark_in"), (60, 140, "mark_up"), (140, 800, "mark"),
                       (600, 1000, "blush_1"), (1000, 2000, "blush_2"), (2000, 2400, "blush_1")]
#== 꼬리 클릭 골뱅이: 꼬리를 쥐고 흘기는 동안(1240~2440ms)만 떠서 0.2초마다 90도씩 돌며 위아래로 들썩이고, 놓아주기 전에 사라진다
def scribble_track(start, end, step=200):
    track = [(start, start + 80, "scribble_in")]
    t, k = start + 80, 0
    while t < end - 80:
        track.append((t, min(t + step, end - 80), "scribble_" + "abcd"[k % 4]))
        t += step
        k += 1
    track.append((end - 80, end, "scribble_in"))
    return track


TOUCH_TAIL_FX = scribble_track(1240, 2440)
#== 알림 느낌표 (시작 ms, 끝 ms, 프레임). 놀라는 순간에 톡 튀어나와 둘러보기 전에 사라진다
ALARM_MARK = [(100, 160, "mark_in"), (160, 240, "mark_up"), (240, 900, "mark")]
#== 원본(92) 프레임별 머리 세로 위치. 3~5번째 프레임은 1px(128 기준 2px) 위
HEAD_DY = [0, 0, 0, -1, -1, -1, 0, 0]
#== 처음 128 캔버스 기준 가까운 쪽 눈 왼쪽 위(머리 높이 0 기준). 실제 값은 아래 SHIFT_X 를 더한 것
EYES_ANCHOR_128 = (50, 50)
#== 처음 128 캔버스 기준 목덜미 옷깃 뒤(머리 높이 0 기준)
GRAB_ANCHOR_128 = (72, 74)
#== 원본에서 자를 높이와 결과 프레임 크기
CROP_H = 68
#== 원본(92)에서 잘라 쓰는 가로 범위. 누워 자는 자세가 옆으로 길어(원본 12~77) 처음의 64칸(14~77)에서 왼쪽으로 2칸 넓혔다
CROP_X0, CROP_W = 12, 66
FRAME_W, FRAME_H = CROP_W * 2, CROP_H * 2
#== 처음(원본 14 부터 자름) 대비 캔버스 안에서 그림이 오른쪽으로 옮겨진 픽셀 수. 캔버스 기준 좌표 상수에 더한다
SHIFT_X = (14 - CROP_X0) * 2
EYES_ANCHOR = (EYES_ANCHOR_128[0] + SHIFT_X, EYES_ANCHOR_128[1])
GRAB_ANCHOR = (GRAB_ANCHOR_128[0] + SHIFT_X, GRAB_ANCHOR_128[1])
CROP_Y0 = 12
#== 발 밑: 원본 77 행 경계 → 프레임 위에서부터
PIVOT_Y = (77 - CROP_Y0) * 2
OL = np.array([0, 2, 27, 255], np.uint8)
STRAY = {(91, 48, 95), (50, 26, 78), (104, 86, 131)}

frames = [np.array(f.convert("RGBA")) for f in ImageSequence.Iterator(Image.open(SRC))]
H, W = frames[0].shape[:2]
TAIL_X0, TAIL_Y0, TAIL_Y1 = 57, 46, 64     # 꼬리 끝 정리 범위(몸과 손은 건드리지 않음)


def opaque(a):
    return a[:, :, 3] > 0


def is_outline(p):
    return int(p[0]) + int(p[1]) + int(p[2]) < 120


def fix_tail(a, idx):
    a = a.copy()
    # 1) 꼬리 주변의 자주색 잡티 → 외곽선색
    for y in range(TAIL_Y0, TAIL_Y1):
        for x in range(TAIL_X0, W):
            if a[y, x, 3] and tuple(int(v) for v in a[y, x, :3]) in STRAY:
                a[y, x] = OL
    # 2) f6 의 뾰족하게 솟은 끝을 뭉툭하고 둥근 털끝으로
    if idx == 6:
        BLUE = np.array([79, 116, 166, 255], np.uint8)
        LIGHT = np.array([154, 176, 215, 255], np.uint8)
        a[46:50, 58:68] = 0
        a[49, 61:65] = OL
        a[50, 60] = OL
        a[50, 61] = LIGHT
        a[50, 62:65] = BLUE
        a[50, 65] = OL
        a[51, 65] = OL
    # 2-1) 1, 2번째 프레임: 부채꼴로 퍼진 털끝을 3번째 프레임처럼 오므린 둥근 끝으로
    C = {k: np.array(v + (255,), np.uint8) for k, v in {
        '0': (0, 2, 27), '1': (79, 116, 166), '3': (119, 164, 206), '5': (62, 101, 150), '6': (194, 217, 242),
        '7': (249, 253, 251), '8': (241, 240, 238), '9': (51, 75, 127), 'c': (175, 198, 230), 'd': (154, 176, 215), 'j': (130, 152, 197)}.items()}

    def paint(rows, y0, x0=56):
        for j, r in enumerate(rows):
            for i, ch in enumerate(r):
                if ch == ' ':
                    continue
                a[y0 + j, x0 + i] = 0 if ch == '.' else C[ch]

    if idx == 0:
        # 행: (x 시작, 문자열) — '.' 투명, ' ' 그대로
        for y, x0, r in ((52, 58, ".....0000...."),
                         (53, 58, "....031510..."),
                         (54, 58, "....061590..."),
                         (55, 58, "....06c190..."),
                         (56, 58, "....087c10..."),
                         (57, 68, ".")):
            paint([r], y, x0)
    if idx == 1:
        a[52, 63] = 0
        for y in range(54, 61):
            a[y, 68] = C['0']
            for x in (69, 70):
                a[y, x] = 0

    # 3) 외곽선이 끊긴 곳(밝은 꼬리 픽셀이 바로 투명과 맞닿음)을 닫는다
    if idx not in (2, 3, 4):
        return a
    op = opaque(a)
    for y in range(TAIL_Y0, TAIL_Y1):
        for x in range(65, W - 1):
            if op[y, x] and not is_outline(a[y, x]):
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if TAIL_X0 <= nx < W and TAIL_Y0 <= ny < TAIL_Y1 and not op[ny, nx]:
                        a[ny, nx] = OL
    return a


SKIN = np.array([252, 215, 187, 255], np.uint8)


def eyes(o, state):
    """64x64 얼굴 좌표 기준 눈 감기. 가까운 눈 x25~30, 23~26행 / 먼 눈 x18~20, 23~25행."""
    o = o.copy()
    #== 먼 눈 윗줄 왼쪽 끝(18, 23)의 흰자까지 덮는다(남으면 감은 눈 위에 점 하나가 떠 보임).
    #== 먼 눈 위 속눈썹(18~19, 22)도 지워 옆 앞머리 그늘 색(20, 22)으로 잇는다(남으면 감은 눈 위에 눈썹처럼 애매한 선이 뜸)
    if state in ("closed", "half"):
        o[22, 18:20] = o[22, 20]
    if state == "closed":
        o[23:27, 25:31] = SKIN
        o[25, 25:30] = OL
        o[24, 30] = OL
        o[23, 18:21] = SKIN
        o[24:26, 18:21] = SKIN
        o[24, 18:21] = OL
    elif state == "half":
        o[23, 26:30] = SKIN
        o[24, 25:31] = OL
        o[23, 18:21] = SKIN
        o[24, 18:21] = OL
    return o


def blink(a, state):
    """깜빡임을 넣는 2번째 프레임의 얼굴은 (+14, +14) 위치에 있다."""
    a = a.copy()
    a[14:78, 14:78] = eyes(a[14:78, 14:78], state)
    return a


def find_head_offset(frame, ref):
    """프레임의 눈 영역이 idle 2번째 프레임 얼굴과 가장 잘 맞는 이동(원본 픽셀, dx 오른쪽+, dy 아래+)."""
    a = ref[35:43, 30:47].astype(int)
    best = None
    for dy in range(-4, 5):
        for dx in range(-5, 6):
            b = frame[35 + dy:43 + dy, 30 + dx:47 + dx].astype(int)
            d = int((np.abs(a - b).sum(axis=2) > 30).sum())
            if best is None or d < best[2]:
                best = (dx, dy, d)
    return best[0], best[1]


#== 입: 원본(92) 좌표. idle 2번째 프레임의 입 한 점(35, 42)과 그 색
MOUTH_XY = (35, 42)
MOUTH_COLOR = (175, 69, 98, 255)
SKIN = (252, 215, 187, 255)


def fill_mouth(f, dx, dy):
    """머리 이동(dx, dy)만큼 옮긴 입 자리가 맨살이면(원본에서 입이 빠진 프레임) idle 과 같은 입 한 점을 찍는다."""
    x, y = MOUTH_XY[0] + dx, MOUTH_XY[1] + dy
    if tuple(f[y, x]) != SKIN:
        return f
    f = f.copy()
    f[y, x] = MOUTH_COLOR
    return f


#== 딴짓 원본 후처리 (원본 92 좌표) ------------------------------------------------------------
#== PixelLab 은 프레임마다 머리카락 질감을 새로 그려 머리가 자글자글 반짝인다. 머리카락·리본 색 픽셀만 0번 프레임 것으로 바꿔 질감을 고정한다
HAIR_COLORS = {"d3eaf6", "8298c5", "9ab0d7", "c2d9f2", "afc6e6", "6682b4", "768cbd", "42568a", "576297", "334b7f", "6675a5",
               "aeb6d8", "c8cfe3", "52558a", "685683", "50477a", "f9fdfb", "f1f0ee", "4f74a6", "3e6596", "92829e",
               "1c235d", "2a3870", "040525", "0c0f3c"}
#== 손·소매가 들어온 곳을 찾는 색(피부, 소매에만 쓰이는 색). 그 주변 HAIR_GUARD 칸은 머리카락을 바꾸지 않는다
SKIN_COLORS = {"fcd7bb", "f2867d", "fa9c90", "e87182", "fcb4a0", "d15669", "af4562", "88394b", "7c224a"}
SLEEVE_COLORS = {"7cb4d2", "77a4ce", "6797c3", "8edcea"}
OUTLINE_COLORS = {"00021b"}
HAIR_GUARD = 2
#== 머리 이동은 손이 가리지 않는 정수리 실루엣(y 10~31)으로 잰다. 머리카락을 바꾸는 범위는 y 46 위
CROWN_Y0, CROWN_Y1, HEAD_Y1 = 10, 32, 46
#== 꼬리 갈아 끼우기 범위: y 50 아래에서 몸 외곽선 오른쪽, 꼬리 뿌리가 몸에 붙는 59 줄부터는 한 칸 더 왼쪽(x 53)부터
IDLE_TAIL_Y0, IDLE_TAIL_Y1, IDLE_TAIL_ROOT_Y = 50, 70, 59
IDLE_TAIL_X0_UPPER, IDLE_TAIL_X0_LOWER = 54, 53


def color_mask(a, names):
    rgb = a[:, :, :3].astype(np.uint32)
    key = (rgb[:, :, 0] << 16) | (rgb[:, :, 1] << 8) | rgb[:, :, 2]
    return np.isin(key, [int(n, 16) for n in names]) & (a[:, :, 3] > 0)


def shift(a, dx, dy):
    """np.roll 과 달리 밀려 나간 쪽을 비운다."""
    out = np.zeros_like(a)
    h, w = a.shape[:2]
    ys, yd = (slice(0, h - dy), slice(dy, h)) if dy >= 0 else (slice(-dy, h), slice(0, h + dy))
    xs, xd = (slice(0, w - dx), slice(dx, w)) if dx >= 0 else (slice(-dx, w), slice(0, w + dx))
    out[yd, xd] = a[ys, xs]
    return out


def crown_offset(frame, ref, search=3, crown=None):
    """정수리 실루엣(알파)이 ref 와 가장 잘 맞는 이동. 색은 프레임마다 다시 그려져 믿을 수 없어 모양만 본다. crown 은 볼 행 범위(기본 서 있는 머리)"""
    y0, y1 = crown or (CROWN_Y0, CROWN_Y1)
    ra, fa = opaque(ref), opaque(frame)
    best = None
    for dy in range(-search, search + 1):
        for dx in range(-search, search + 1):
            err = int((shift(ra, dx, dy)[y0:y1] ^ fa[y0:y1]).sum())
            if best is None or err < best[0] or (err == best[0] and abs(dx) + abs(dy) < abs(best[1]) + abs(best[2])):
                best = (err, dx, dy)
    return best[1], best[2]


def stabilize_hair(frames, crown=None, head_y1=HEAD_Y1):
    """머리카락 자글거림 줄이기: 0번 프레임 머리카락을 프레임마다 머리 이동만큼 옮겨, 지금 픽셀과 옮긴 픽셀이 둘 다 머리카락 색인 곳만 바꾼다.
    외곽선·피부·손·소매·얼굴은 원본 그대로라 실루엣과 동작은 유지된다. 끝으로 앞뒤 프레임은 같은데 가운데만 다른 한 프레임짜리 반짝임을 앞뒤 색으로 맞춘다.
    crown(정수리 행 범위)·head_y1(고칠 아래 끝 행)은 기본이 서 있는 머리. 머리 높이가 다른 그림(접힌 몸 등)은 넘겨 준다."""
    ref = frames[0]
    out = [f.copy() for f in frames]
    offs, guards = [(0, 0)], [np.zeros(ref.shape[:2], bool)]
    for i in range(1, len(frames)):
        dx, dy = crown_offset(frames[i], ref, crown=crown)
        moved = shift(ref, dx, dy)
        arm = (color_mask(frames[i], SKIN_COLORS) ^ color_mask(moved, SKIN_COLORS)) | color_mask(frames[i], SLEEVE_COLORS) | color_mask(moved, SLEEVE_COLORS)
        guard = arm.copy()
        for gy in range(-HAIR_GUARD, HAIR_GUARD + 1):
            for gx in range(-HAIR_GUARD, HAIR_GUARD + 1):
                guard |= shift(arm, gx, gy)
        m = color_mask(frames[i], HAIR_COLORS) & color_mask(moved, HAIR_COLORS) & ~guard
        m[head_y1:] = False
        out[i][m] = moved[m]
        offs.append((dx, dy))
        guards.append(guard)
    stable = HAIR_COLORS | OUTLINE_COLORS
    for i in range(1, len(frames) - 1):
        prev = shift(out[i - 1], offs[i][0] - offs[i - 1][0], offs[i][1] - offs[i - 1][1])
        nxt = shift(out[i + 1], offs[i][0] - offs[i + 1][0], offs[i][1] - offs[i + 1][1])
        blip = (prev == nxt).all(axis=2) & opaque(prev) & (out[i] != prev).any(axis=2)
        blip &= color_mask(out[i], stable) & color_mask(prev, stable) & ~guards[i]
        blip[head_y1:] = False
        out[i][blip] = prev[blip]
    return out


def hair_fix_frames(src, idle):
    """머리 넘기기 프레임 고르기. 눈이 정해진 칸은 눈 둘레로 잰 얼굴 이동만큼 옮긴 idle 의 반쯤·완전히 감은 눈을 눈 칸에만 덮는다(나머지는 그 그림 그대로).
    꼬리는 모든 칸에서 idle 꼬리로 갈아 끼운다(swap_idle_tail 과 같은 칸, 박자는 칸 길이를 따른다)."""
    face_ref = idle[1]
    tail_mask = np.zeros(face_ref.shape[:2], bool)
    tail_mask[IDLE_TAIL_Y0:IDLE_TAIL_ROOT_Y, IDLE_TAIL_X0_UPPER:] = True
    tail_mask[IDLE_TAIL_ROOT_Y:IDLE_TAIL_Y1, IDLE_TAIL_X0_LOWER:] = True
    tail_mask[IDLE_TAIL_Y1:, HAIR_FIX_TAIL_FLOOR_X0:] = True
    total = sum(ms for i, ms, eye in HAIR_FIX)
    last = HAIR_FIX_TAIL_CYCLES * 8 - 1
    out, t = [], 0
    for i, ms, eye in HAIR_FIX:
        f = (idle[0] if i is None else src[i]).copy()
        k = min(last, t * (last + 1) // total) % 8
        tail = np.roll(idle[k], -HEAD_DY[k], axis=0)
        f[tail_mask] = tail[tail_mask]
        t += ms
        if eye is not None:
            dx, dy = (0, 0) if i is None else find_head_offset(src[i], face_ref)
            face = shift(blink(face_ref, eye), dx, dy)
            for x0, y0, x1, y1 in HAIR_FIX_EYE_BOXES:
                box = np.zeros(f.shape[:2], bool)
                box[y0 + dy:y1 + dy, x0 + dx:x1 + dx] = True
                box &= opaque(face)
                f[box] = face[box]
        out.append(f)
    return out


def patch_pixels(frames, table):
    """{프레임: [(x, y, 색)]} 대로 픽셀을 찍는다. 맨살 위에만 찍고, 색이 맨살이면 그 자리를 지운다."""
    out = [f.copy() for f in frames]
    for i, pts in table.items():
        for x, y, hexcol in pts:
            c = tuple(bytes.fromhex(hexcol)) + (255,)
            if c != SKIN and tuple(out[i][y, x]) != SKIN:
                raise SystemExit("입 보강 자리가 맨살이 아님: 프레임 %d (%d, %d)" % (i, x, y))
            out[i][y, x] = c
    return out


def swap_idle_tail(frames, idle, cycles=2):
    """PixelLab 이 꼬리를 거의 멈춰 둔 동작에 idle(꼬리 정리한 숨쉬기) 꼬리를 갈아 끼운다.
    발과 하체가 idle 과 같은 자리인 동작이라 꼬리 뿌리도 같은 곳에 붙는다. idle 3~5 는 몸이 1px 올라가 있어 꼬리를 1px 내려 붙인다.
    전체 프레임 동안 idle 꼬리 8장을 cycles 바퀴 돌리고, 0 에서 시작해 7 에서 끝나 idle 0 으로 이어진다."""
    mask = np.zeros(frames[0].shape[:2], bool)
    mask[IDLE_TAIL_Y0:IDLE_TAIL_ROOT_Y, IDLE_TAIL_X0_UPPER:] = True
    mask[IDLE_TAIL_ROOT_Y:IDLE_TAIL_Y1, IDLE_TAIL_X0_LOWER:] = True
    last = cycles * 8 - 1
    out = []
    for i, f in enumerate(frames):
        t = round(i * last / (len(frames) - 1)) % 8
        tail = np.roll(idle[t], -HEAD_DY[t], axis=0)
        f = f.copy()
        f[mask] = tail[mask]
        out.append(f)
    return out


def idle_body_with_tail(frames, durations, idle):
    """짧은 딴짓용: 목 아래(y 46~)를 idle 0번 몸으로 덮고, 동작 전체 길이에 맞춰 idle 꼬리 8장을 한 바퀴 돌린다(0 에서 시작해 7 로 끝나 idle 로 이어짐)."""
    mask = np.zeros(frames[0].shape[:2], bool)
    mask[IDLE_TAIL_Y0:IDLE_TAIL_ROOT_Y, IDLE_TAIL_X0_UPPER:] = True
    mask[IDLE_TAIL_ROOT_Y:IDLE_TAIL_Y1, IDLE_TAIL_X0_LOWER:] = True
    total, t, out = sum(durations), 0, []
    for f, ms in zip(frames, durations):
        k = min(7, t * 8 // total)
        f = f.copy()
        f[HEAD_Y1:] = idle[0][HEAD_Y1:]
        tail = np.roll(idle[k], -HEAD_DY[k], axis=0)
        f[mask] = tail[mask]
        out.append(f)
        t += ms
    return out


def recolor(frames, rule):
    """rule["box"](x0, y0, x1, y1) 안의 rule["from"] 색을 rule["to"] 색으로."""
    x0, y0, x1, y1 = rule["box"]
    src, dst = tuple(bytes.fromhex(rule["from"])), tuple(bytes.fromhex(rule["to"])) + (255,)
    out = []
    for f in frames:
        f = f.copy()
        box = f[y0:y1, x0:x1]
        box[(box[:, :, :3] == src).all(axis=2) & (box[:, :, 3] > 0)] = dst
        out.append(f)
    return out


#== 볼 터치: 원본(92) 좌표와 색. 가까운 쪽 눈 아래(31~33, 41), 먼 쪽 볼(40, 41~42). 맨살 위에만 얹는다
BLUSH_LIGHT = (250, 178, 162, 255)
BLUSH_DEEP = (244, 142, 130, 255)
BLUSH_1 = {(31, 41): BLUSH_LIGHT, (32, 41): BLUSH_LIGHT, (33, 41): BLUSH_LIGHT, (40, 42): BLUSH_LIGHT}
BLUSH_2 = {(31, 41): BLUSH_DEEP, (32, 41): BLUSH_DEEP, (33, 41): BLUSH_DEEP, (32, 42): BLUSH_LIGHT, (33, 42): BLUSH_LIGHT,
           (40, 41): BLUSH_LIGHT, (40, 42): BLUSH_DEEP}


def blush(face, dots):
    """볼 터치만 담긴 128 오버레이. face(idle 2번째 프레임 원본)에서 맨살인 자리에만 찍는다."""
    ov = np.zeros((FRAME_H, FRAME_W, 4), np.uint8)
    for (x, y), c in dots.items():
        if tuple(face[y, x]) == SKIN:
            px, py = (x - CROP_X0) * 2, (y - CROP_Y0) * 2
            ov[py:py + 2, px:px + 2] = c
    return ov


#== 느낌표: 원본 1 칸 = 128 에서 2x2. '#' 외곽선, 'o' 흰색, 's' 하늘색 그늘
MARK_FULL = [".###.", "#ooo#", "#ooo#", "#oos#", ".#os#", ".#os#", "..##.", ".....", ".###.", "#ooo#", ".###."]
MARK_SMALL = [".###.", "#ooo#", "#oos#", ".###.", ".....", ".###.", ".###."]
MARK_TALL = [".###.", "#ooo#", "#ooo#", "#ooo#", "#oos#", ".#os#", ".#os#", "..##.", ".....", ".###.", "#ooo#", ".###."]
MARK_COLORS = {"#": (0, 2, 27, 255), "o": (255, 255, 255, 255), "s": (180, 205, 235, 255)}
#== 골뱅이: 작은 소용돌이 하나. 색은 외곽선보다 옅은 남회색. a~d 는 시계 방향으로 90도씩 돌린 모양이고 b, d 는 한 칸 아래라, 번갈아 보이면 빙글빙글 돌며 위아래로 들썩인다
SCRIBBLE = ["..####..", ".#....#.", "#..##..#", "#.#..#.#", "#..#..#.", ".#..##..", "..#....."]
SCRIBBLE_IN = [".##.", "#..#", "#.#.", ".#.."]
SCRIBBLE_COLOR = (88, 98, 148, 255)
#== 128 캔버스에서 골뱅이 왼쪽 위(머리 위 왼쪽, 머리카락과 겹치지 않는 자리)
SCRIBBLE_X, SCRIBBLE_Y = 6, 4


def scribble(rows, dx=0, dy=0):
    ov = np.zeros((FRAME_H, FRAME_W, 4), np.uint8)
    for r, line in enumerate(rows):
        for c, ch in enumerate(line):
            if ch == "#":
                y, x = SCRIBBLE_Y + dy + r * 2, SCRIBBLE_X + SHIFT_X + dx + c * 2
                ov[y:y + 2, x:x + 2] = SCRIBBLE_COLOR
    return ov


#== Zzz: 골뱅이와 같은 옅은 남회색. 누운 머리 오른쪽 위로 작은 z → 작은 z → 큰 z 가 비스듬히 올라간다(처음 128 캔버스 기준 위치)
Z_SMALL = ["####", "..#.", ".#..", "####"]
Z_BIG = ["#####", "...#.", "..#..", ".#...", "#####"]
ZZZ_POS = [(Z_SMALL, 40, 44), (Z_SMALL, 50, 32), (Z_BIG, 60, 16)]
#== 잠든 채 들림: 늘어진 머리(132 시트 기준 x 30~52, y 54~) 위에서 왼쪽 위로 올라간다. 오른쪽 위는 허리를 잡은 손 자리라 비운다
HANG_ZZZ_POS = [(Z_SMALL, 20, 44), (Z_SMALL, 10, 32), (Z_BIG, 0, 18)]


def zzz(count, pos=ZZZ_POS):
    ov = np.zeros((FRAME_H, FRAME_W, 4), np.uint8)
    for rows, x0, y0 in pos[:count]:
        for r, line in enumerate(rows):
            for c, ch in enumerate(line):
                if ch == "#":
                    y, x = y0 + r * 2, x0 + SHIFT_X + c * 2
                    ov[y:y + 2, x:x + 2] = SCRIBBLE_COLOR
    return ov


#== 재촉 표시: 종이 왼쪽에 위로 비스듬한 선, 가로선, 아래로 비스듬한 선. 골뱅이와 같은 옅은 남회색(처음 128 캔버스 기준 위치)
TICK = ["#...", ".#..", "....", "##..", "....", ".#..", "#..."]
#== 종이(얼굴 앞, 처음 128 캔버스 기준 x 12~36, y 48~68) 바로 왼쪽에 선
TICK_POS = {"a": (2, 50), "b": (4, 52)}


def fx_tick(key):
    ov = np.zeros((FRAME_H, FRAME_W, 4), np.uint8)
    x0, y0 = TICK_POS[key]
    for r, line in enumerate(TICK):
        for c, ch in enumerate(line):
            if ch == "#":
                y, x = y0 + r * 2, x0 + SHIFT_X + c * 2
                ov[y:y + 2, x:x + 2] = SCRIBBLE_COLOR
    return ov


#== 128 캔버스에서 느낌표 왼쪽 아래(얼굴 앞쪽 위, 놀라는 프레임의 머리와 겹치지 않는 자리)
MARK_X, MARK_BOTTOM = 4, 44


def mark(rows, lift=0):
    """느낌표만 담긴 128 오버레이. lift 는 위로 올리는 원본 칸 수."""
    ov = np.zeros((FRAME_H, FRAME_W, 4), np.uint8)
    top = MARK_BOTTOM - (len(rows) + lift) * 2
    for r, line in enumerate(rows):
        for c, ch in enumerate(line):
            if ch in MARK_COLORS:
                y, x = top + r * 2, MARK_X + SHIFT_X + c * 2
                ov[y:y + 2, x:x + 2] = MARK_COLORS[ch]
    return ov


#== 눈물: 원본(92) 좌표와 색. idle 2번째 프레임의 가까운 쪽 눈 아래 바깥 모서리에 한 방울(위 밝은 빛, 아래 물방울). alignSocket=eyes 로 겹친다
TEAR = [(43, 41, (226, 242, 252, 255)), (43, 42, (150, 196, 232, 255))]


def tear():
    ov = np.zeros((FRAME_H, FRAME_W, 4), np.uint8)
    for x, y, c in TEAR:
        sx, sy = (x - CROP_X0) * 2, (y - CROP_Y0) * 2
        ov[sy:sy + 2, sx:sx + 2] = c
    return ov


#== 졸음 방울·움찔 선: 원본(92) 칸 단위 그림. 머리 높이 0 기준이라 타임라인에서 alignSocket=eyes 로 겹친다
FX_COLORS = {"#": (140, 176, 214, 255), "h": (240, 248, 255, 255), "d": (196, 222, 244, 255), "l": SCRIBBLE_COLOR}
BUBBLE_SHAPES = {1: ["d"], 2: ["h#", "##"], 3: [".##.", "#h.#", "#..#", ".##."], 4: [".###.", "#h..#", "#...#", "#...#", ".###."],
                 "pop": ["d...d", ".....", "..d..", ".....", "d...d"]}
#== 한 방울의 길(이동 x, y, 크기): 입 앞에서 생겨 왼쪽 위로 떠오르며 커지다 톡 터짐. 두 방울이 반 바퀴 엇갈려 올라간다
BUBBLE_PATH = [(0, 0, 1), (0, -2, 2), (-1, -5, 3), (-1, -8, 3), (-2, -11, 4), (-2, -14, 4), (-3, -17, "pop")]
BUBBLE_ORIGIN = (24, 38)
BUBBLE_MS = 170
#== 머리가 툭 떨어질 때 입 앞에서 부푸는 큰 방울과, 화들짝 깰 때 그 방울이 터진 자리
BUBBLE_BIG = (["..###..", ".#h..#.", "#h....#", "#.....#", "#.....#", ".#...#.", "..###.."], (17, 30))
BUBBLE_POP = (["d...d...d", ".d.....d.", ".........", ".........", "dd.....dd", ".........", ".........", ".d.....d.", "d...d...d"], (16, 29))
#== 움찔 선: 머리 앞쪽 위로 짧은 선 세 개(골뱅이와 같은 남회색)
SHOCK = [(["l.", "l."], (27, 16)), (["l..", ".l.", "..l"], (21, 20)), (["ll"], (18, 26))]


def fx_draw(items):
    ov = np.zeros((FRAME_H, FRAME_W, 4), np.uint8)
    for rows, (x0, y0) in items:
        for r, line in enumerate(rows):
            for c, ch in enumerate(line):
                if ch in FX_COLORS:
                    sx, sy = (x0 + c - CROP_X0) * 2, (y0 + r - CROP_Y0) * 2
                    ov[sy:sy + 2, sx:sx + 2] = FX_COLORS[ch]
    return ov


def bubble(k):
    items = []
    n = len(BUBBLE_PATH)
    for phase, (ox, oy) in ((0, (0, 0)), (n // 2, (-3, 2))):
        dx, dy, size = BUBBLE_PATH[(k + phase) % n]
        rows = BUBBLE_SHAPES[size]
        items.append((rows, (BUBBLE_ORIGIN[0] + ox + dx - len(rows[0]) // 2, BUBBLE_ORIGIN[1] + oy + dy - len(rows) + 1)))
    return fx_draw(items)


#== 애니메이션 묶음별 리소스(Neko_<묶음>.png/json). 시트 한 장에 모든 프레임을 넣지 않고, CocoaLib 시트의 첫 원본(idle)과 추가 원본(나머지)으로 한 시트 에셋에 합친다.
#== 같이 쓰는 애니메이션은 한 묶음: 매달림(올라감·흔들림·내려옴), 졸기(시작·반복·일어나며 기지개), 알림(알림·재촉). 오버레이는 처음 쓰는 애니메이션 묶음에 넣는다
#== (묶음 이름, 프레임 이름 앞부분 목록). "_" 로 끝나면 앞부분이 같은 프레임, 아니면 이름이 같은 프레임
RESOURCES = [
    ("idle", ["idle_breath_", "eye_half", "eye_closed"]),
    ("walk", ["walk_base_"]),
    ("hang", ["hang_lift_", "hang_swing_"]),
    ("alarm", ["alarm_body_", "mark_in", "mark_up", "mark"]),
    ("touch_head", ["touch_head_body_", "blush_"]),
    ("touch_body", ["touch_body_body_"]),
    ("touch_tail", ["touch_tail_body_", "scribble_"]),
    ("doze", ["doze_start_body_", "doze_body_", "stretch_body_", "zzz_"]),
    ("notify", ["notify_body_", "notify_poke_body_", "tick_"]),
    ("groom_paw", ["groom_paw_body_"]),
    ("ear_flick", ["ear_flick_body_"]),
    ("yawn_small", ["yawn_small_body_", "tear"]),
    ("eye_rub", ["eye_rub_body_"]),
    ("nod_off", ["nod_off_body_", "bubble_", "wake_bubble", "wake_pop", "shock"]),
    ("hair_fix", ["hair_fix_body_"]),
    ("hang_sleep", ["hang_sleep_body_", "hang_zzz_"]),
]
#== 리소스 한 장의 한 줄 칸 수
RESOURCE_COLS = 8
#== 애니메이션 태그 (앞부분, 반복). 반대로 재생하는 태그는 REVERSE_TAGS
ANIM_TAGS = [("idle_breath", True), ("walk_base", True), ("hang_lift", False), ("hang_swing", True), ("alarm_body", False), ("touch_head_body", False),
             ("touch_body_body", False), ("touch_tail_body", False), ("doze_start_body", False), ("doze_body", True), ("stretch_body", False),
             ("notify_body", False), ("notify_poke_body", False), ("groom_paw_body", False), ("ear_flick_body", False), ("yawn_small_body", False),
             ("eye_rub_body", False), ("nod_off_body", False), ("bubble", True), ("hair_fix_body", False),
             ("hang_sleep_body", True)]
REVERSE_TAGS = {"hang_lift": "hang_drop", "doze_start_body": "doze_rise"}


def resource_of(name):
    for group, prefixes in RESOURCES:
        for p in prefixes:
            if name == p or (p.endswith("_") and name.startswith(p)):
                return group
    return None


def is_single_overlay(n):
    return n.startswith("mark") or n.startswith("eye_half") or n.startswith("eye_closed") or n.startswith("blush_") or n.startswith("scribble_") \
        or n.startswith("zzz_") or n.startswith("hang_zzz_") or n.startswith("tick_") or n in ("tear", "wake_bubble", "wake_pop", "shock")


def write_resource(group, items, feet_cx):
    """묶음 하나를 Neko_<묶음>.png/json(Aseprite JSON Array)으로. 태그·기준점(eyes, grab)·피벗 슬라이스는 이 리소스의 프레임 번호 기준."""
    CW, CH, PAD = FRAME_W, FRAME_H, 1
    cols = min(RESOURCE_COLS, len(items))
    rows = (len(items) + cols - 1) // cols
    SW, SH = cols * (CW + PAD) + PAD, rows * (CH + PAD) + PAD
    sheet = Image.new("RGBA", (SW, SH), (0, 0, 0, 0))
    jf, keys, grab_keys = [], [], []
    for i, (n, a, ms, dx, dy) in enumerate(items):
        x, y = PAD + (i % cols) * (CW + PAD), PAD + (i // cols) * (CH + PAD)
        sheet.paste(Image.fromarray(a), (x, y))
        jf.append({"filename": n, "frame": {"x": x, "y": y, "w": CW, "h": CH}, "rotated": False, "trimmed": False,
                   "spriteSourceSize": {"x": 0, "y": 0, "w": CW, "h": CH}, "sourceSize": {"w": CW, "h": CH}, "duration": ms})
        keys.append({"frame": i, "bounds": {"x": EYES_ANCHOR[0] + dx, "y": EYES_ANCHOR[1] + dy, "w": 1, "h": 1}, "pivot": {"x": 0, "y": 0}})
        grab_keys.append({"frame": i, "bounds": {"x": GRAB_ANCHOR[0] + dx, "y": GRAB_ANCHOR[1] + dy, "w": 1, "h": 1}, "pivot": {"x": 0, "y": 0}})
    image = "Neko_%s.png" % group
    sheet.save(os.path.join(PARTS_OUT, image))
    names = [n for n, a, ms, dx, dy in items]
    tags = []
    for tag, loop in ANIM_TAGS:
        idx = [k for k, n in enumerate(names) if n.startswith(tag + "_")]
        if idx:
            t = {"name": tag, "from": idx[0], "to": idx[-1], "direction": "forward", "color": "#000000ff"}
            if not loop:
                t["repeat"] = "1"
            tags.append(t)
            if tag in REVERSE_TAGS:
                tags.append({"name": REVERSE_TAGS[tag], "from": idx[0], "to": idx[-1], "direction": "reverse", "color": "#000000ff", "repeat": "1"})
    for k, n in enumerate(names):
        if is_single_overlay(n):
            tags.append({"name": n, "from": k, "to": k, "direction": "forward", "color": "#000000ff", "repeat": "1"})
    slices = [{"name": "pivot", "color": "#0000ffff", "keys": [{"frame": 0, "bounds": {"x": feet_cx, "y": PIVOT_Y - 1, "w": 1, "h": 1}, "pivot": {"x": 0, "y": 1}}]},
              {"name": "eyes", "color": "#ff00ffff", "keys": keys},
              {"name": "grab", "color": "#ff0000ff", "keys": grab_keys}]
    with open(os.path.join(PARTS_OUT, "Neko_%s.json" % group), "w", encoding="utf-8") as fp:
        json.dump({"frames": jf, "meta": {"app": "neko parts (Aseprite JSON Array 호환)", "version": "1.3", "image": image,
                                          "format": "RGBA8888", "size": {"w": SW, "h": SH}, "scale": "1", "frameTags": tags,
                                          "layers": [], "slices": slices}}, fp, ensure_ascii=False, indent=1)


def write_parts(fixed, to128, feet_cx, walk=None, hang=None, alarm=None, touch_head=None, touch_body=None, touch_tail=None, doze=None, stretch=None, notify=None, notify_poke=None, groom_paw=None, ear_flick=None, yawn=None, eye_rub=None, nod_off=None, hair_fix=None, hang_sleep=None):
    """블렌딩(타임라인) 도구용 부품 시트: 깜빡임 없는 숨쉬기 + 눈 오버레이 + (걷기) + 프레임별 눈 기준점."""
    os.makedirs(PARTS_OUT, exist_ok=True)
    base = to128(fixed[1])
    #== (이름, 그림, ms, 머리 dx, 머리 dy) — 128 기준 픽셀
    parts = [("idle_breath_%02d" % i, to128(f), 200, 0, HEAD_DY[i] * 2) for i, f in enumerate(fixed)]
    for st in ("half", "closed"):
        full = to128(blink(fixed[1], st))
        diff = np.any(full != base, axis=2)
        ov = np.zeros_like(full)
        ov[diff] = full[diff]
        parts.append(("eye_" + st, ov, 100, 0, 0))

    def add(prefix, frames, mouth=True, durations=None):
        for i, f in enumerate(frames):
            dx, dy = find_head_offset(f, fixed[1])
            ms = durations[i] if durations else 200
            parts.append(("%s_%02d" % (prefix, i), to128(fill_mouth(f, dx, dy) if mouth else f), ms, dx * 2, dy * 2))

    if walk:
        add("walk_base", walk)
    if hang:
        add("hang_lift", [hang[i] for i in HANG_LIFT])
        add("hang_swing", [hang[i] for i in HANG_SWING])
    if alarm:
        add("alarm_body", [alarm[i] for i in ALARM], mouth=False, durations=ALARM_MS)
        parts.append(("mark_in", mark(MARK_SMALL), 100, 0, 0))
        parts.append(("mark_up", mark(MARK_TALL, 1), 100, 0, 0))
        parts.append(("mark", mark(MARK_FULL), 100, 0, 0))
    if touch_head:
        add("touch_head_body", [touch_head[i] for i in TOUCH_HEAD], mouth=False)
        parts.append(("blush_1", blush(fixed[1], BLUSH_1), 100, 0, 0))
        parts.append(("blush_2", blush(fixed[1], BLUSH_2), 100, 0, 0))
    if touch_body:
        add("touch_body_body", [touch_body[i] for i in TOUCH_BODY], mouth=False)
    if touch_tail:
        add("touch_tail_body", [touch_tail[i] for i in TOUCH_TAIL], mouth=False, durations=TOUCH_TAIL_MS)
        parts.append(("scribble_in", scribble(SCRIBBLE_IN, 4, 6), 100, 0, 0))
        grid = np.array([list(line) for line in SCRIBBLE])
        for k, name in enumerate("abcd"):
            rows = ["".join(r) for r in np.rot90(grid, -k)]
            parts.append(("scribble_" + name, scribble(rows, 0, 2 if k % 2 else 0), 100, 0, 0))
    if doze:
        add("doze_start_body", [doze[i] for i in DOZE_START], mouth=False, durations=DOZE_START_MS)
        loop = []
        for i in DOZE_LOOP:
            f = doze[i]
            if i in DOZE_MOUTH:
                x, y = DOZE_MOUTH[i]
                if tuple(f[y, x]) == SKIN:
                    f = f.copy()
                    f[y, x] = MOUTH_COLOR
            loop.append(f)
        add("doze_body", loop, mouth=False, durations=[DOZE_LOOP_MS] * len(DOZE_LOOP))
        for k in (1, 2, 3):
            parts.append(("zzz_%d" % k, zzz(k), 100, 0, 0))
    if stretch:
        add("stretch_body", [stretch[i] for i in STRETCH], mouth=False, durations=STRETCH_MS)
    if notify:
        add("notify_body", [notify[i] for i in NOTIFY], mouth=False, durations=NOTIFY_MS)
    if notify_poke:
        poke = []
        for i in NOTIFY_POKE:
            f = notify_poke[i]
            if i in NOTIFY_POKE_ERASE:
                f = f.copy()
                for x, y in NOTIFY_POKE_ERASE[i]:
                    f[y, x] = notify_poke[i + 1][y, x]
            if notify and i in NOTIFY_POKE_EYES["frames"]:
                x0, y0, x1, y1 = NOTIFY_POKE_EYES["box"]
                dx, dy = NOTIFY_POKE_EYES["offset"]
                f = f.copy()
                f[y0 + dy:y1 + dy, x0 + dx:x1 + dx] = notify[NOTIFY_POKE_EYES["src"]][y0:y1, x0:x1]
            poke.append(f)
        add("notify_poke_body", poke, mouth=False, durations=[NOTIFY_POKE_MS] * len(poke))
        parts.append(("tick_a", fx_tick("a"), 100, 0, 0))
        parts.append(("tick_b", fx_tick("b"), 100, 0, 0))
    if groom_paw:
        add("groom_paw_body", [groom_paw[i] for i in GROOM_PAW], mouth=False, durations=[GROOM_PAW_MS] * len(GROOM_PAW))
    if ear_flick:
        add("ear_flick_body", ear_flick, mouth=False, durations=[ms for i, ms in EAR_FLICK])
    if yawn:
        add("yawn_small_body", yawn, mouth=False, durations=[ms for i, ms in YAWN])
        parts.append(("tear", tear(), 100, 0, 0))
    if eye_rub:
        add("eye_rub_body", eye_rub, mouth=False, durations=[ms for i, ms in EYE_RUB])
    if nod_off:
        add("nod_off_body", nod_off, mouth=False, durations=[ms for i, ms in NOD_OFF])
        for k in range(len(BUBBLE_PATH)):
            parts.append(("bubble_%02d" % k, bubble(k), BUBBLE_MS, 0, 0))
        parts.append(("wake_bubble", fx_draw([BUBBLE_BIG]), 100, 0, 0))
        parts.append(("wake_pop", fx_draw([BUBBLE_POP]), 100, 0, 0))
        parts.append(("shock", fx_draw(SHOCK), 100, 0, 0))
    if hair_fix:
        add("hair_fix_body", hair_fix, mouth=False, durations=[ms for i, ms, eye in HAIR_FIX])
    if hang_sleep:
        #== 접힌 몸이라 얼굴로 머리 위치를 찾지 않는다. grab 이 허리(HANG_SLEEP_GRAB)에 오도록 모든 칸에 같은 이동을 준다(eyes 도 같이 옮겨지지만 쓰지 않음)
        gdx, gdy = HANG_SLEEP_GRAB[0] - GRAB_ANCHOR[0], HANG_SLEEP_GRAB[1] - GRAB_ANCHOR[1]
        for i, f in enumerate(hang_sleep):
            parts.append(("hang_sleep_body_%02d" % i, to128(f), HANG_SLEEP_MS, gdx, gdy))
        for k in (1, 2, 3):
            parts.append(("hang_zzz_%d" % k, zzz(k, HANG_ZZZ_POS), 100, 0, 0))
    for group, prefixes in RESOURCES:
        items = [part for part in parts if resource_of(part[0]) == group]
        if items:
            write_resource(group, items, feet_cx)
    missing = [part[0] for part in parts if resource_of(part[0]) is None]
    if missing:
        raise SystemExit("리소스 묶음이 정해지지 않은 프레임: %s (RESOURCES 에 추가)" % ", ".join(missing))
    return parts


def write_preview(base, overlays, blink_starts, length_ms, path, extra=()):
    """타임라인 흉내: base(그림, dx, dy, ms)를 프레임 길이대로 반복하고 blink_starts 마다 BLINK 순서로 눈 오버레이를 eyes 기준점에 맞춰 겹친다."""
    blinks = [(s0 + a, s0 + b, n) for s0 in blink_starts for a, b, n in BLINK] + list(extra)
    starts, t = [], 0
    while t < length_ms:
        for k, item in enumerate(base):
            starts.append((t, k))
            t += item[3]
    cuts = sorted({t for t, k in starts if t < length_ms} | {length_ms} | {x for s0, e0, n in blinks for x in (s0, e0) if x < length_ms})
    ims, durs = [], []
    for t0, t1 in zip(cuts, cuts[1:]):
        k = [k for t, k in starts if t <= t0][-1]
        a, dx, dy, ms = base[k]
        a = a.copy()
        for s0, e0, name in blinks:
            if s0 <= t0 < e0:
                #== 느낌표는 기준점 맞춤 없이 그대로, 나머지는 eyes 기준점만큼 옮긴다
                ov = overlays[name] if name.startswith(("mark", "scribble_", "zzz_", "hang_zzz_", "tick_")) else np.roll(np.roll(overlays[name], dy, axis=0), dx, axis=1)
                m = ov[:, :, 3] > 0
                a[m] = ov[m]
        bg = Image.new("RGBA", (FRAME_W, FRAME_H), (150, 145, 155, 255))
        bg.alpha_composite(Image.fromarray(a))
        ims.append(bg.resize((FRAME_W * 3, FRAME_H * 3), Image.NEAREST).convert("P", palette=Image.ADAPTIVE))
        durs.append(t1 - t0)
    ims[0].save(path, save_all=True, append_images=ims[1:], duration=durs, loop=0)


if __name__ == "__main__":
    fixed = [fix_tail(f, i) for i, f in enumerate(frames)]

    #== 캐릭터를 66x68 로 잘라 2배 → 132x136. 위에서 130 번째 줄이 idle 의 발 밑(피벗)
    X0, Y0 = CROP_X0, CROP_Y0

    def to128(a):
        return np.array(Image.fromarray(a[Y0:Y0 + CROP_H, X0:X0 + CROP_W]).resize((FRAME_W, FRAME_H), Image.NEAREST))

    #== 발 중앙(원본 74~76행의 x 범위 33~47 → 중앙 40) → 128 기준
    feet_cx = round((40 - X0 + 0.5) * 2)
    load = lambda path: [np.array(f.convert("RGBA")) for f in ImageSequence.Iterator(Image.open(path))] if path else None
    walk, hang, alarm, touch_head, touch_body = load(WALK_SRC), load(HANG_SRC), load(ALARM_SRC), load(TOUCH_HEAD_SRC), load(TOUCH_BODY_SRC)
    touch_tail, doze, stretch = load(TOUCH_TAIL_SRC), load(DOZE_SRC), load(STRETCH_SRC)
    notify, notify_poke = load(NOTIFY_SRC), load(NOTIFY_POKE_SRC)
    groom_paw = load(GROOM_PAW_SRC)
    if groom_paw:
        #== 머리카락 자글거림 고정 → 입 보강 → 거의 멈춘 꼬리를 idle 꼬리로
        groom_paw = swap_idle_tail(patch_pixels(stabilize_hair(groom_paw), GROOM_PAW_MOUTH), fixed)
    ear_flick = load(EAR_FLICK_SRC)
    if ear_flick:
        #== 머리카락 자글거림 고정 → 입 색 맞춤 → 순서·길이 바꾸기 → 몸은 idle 0번, 꼬리는 idle 한 바퀴
        src = recolor(stabilize_hair(ear_flick), EAR_FLICK_MOUTH)
        seq = [fixed[0] if i is None else src[i] for i, ms in EAR_FLICK]
        ear_flick = idle_body_with_tail(seq, [ms for i, ms in EAR_FLICK], fixed)
    yawn = load(YAWN_SRC)
    if yawn:
        #== 머리카락 자글거림 고정 → 프레임 고르기·길이 줄이기. 하품하며 어깨·꼬리가 같이 움직여 몸과 꼬리는 원본 그대로
        src = stabilize_hair(yawn)
        yawn = [fixed[0] if i is None else src[i] for i, ms in YAWN]
    eye_rub = load(EYE_RUB_SRC)
    if eye_rub:
        #== 머리카락 자글거림 고정 → 프레임 고르기·길이 줄이기. 몸·꼬리는 원본 그대로
        src = stabilize_hair(eye_rub)
        eye_rub = [fixed[0] if i is None else src[i] for i, ms in EYE_RUB]
    nod_off = load(NOD_OFF_SRC)
    if nod_off:
        #== 머리카락 자글거림 고정 → 입 보강 → 프레임 고르기·길이 줄이기. 몸·꼬리는 원본 그대로(꼬리가 처졌다 부푸는 것도 원본 그림)
        src = patch_pixels(stabilize_hair(nod_off), NOD_OFF_MOUTH)
        nod_off = [fixed[0] if i is None else src[i] for i, ms in NOD_OFF]
    hair_fix = load(HAIR_FIX_SRC)
    if hair_fix:
        #== 원본 그대로 + idle 꼬리 + 끝에 눈 감았다 뜨기(hair_fix_frames)
        hair_fix = hair_fix_frames(hair_fix, fixed)
    hang_sleep = load(HANG_SLEEP_SRC)
    if hang_sleep:
        #== 흔들림 한 바퀴만 골라 머리카락 자글거림 고정(접힌 머리 높이 기준). 몸·팔·꼬리는 원본 그대로
        hang_sleep = stabilize_hair([hang_sleep[i] for i in HANG_SLEEP], crown=HANG_SLEEP_CROWN, head_y1=HANG_SLEEP_HEAD_Y1)
    parts = write_parts(fixed, to128, feet_cx, walk, hang, alarm, touch_head, touch_body, touch_tail, doze, stretch, notify, notify_poke, groom_paw, ear_flick, yawn, eye_rub, nod_off, hair_fix, hang_sleep)
    if PREVIEW_DIR:
        overlays = {n: a for n, a, ms, dx, dy in parts if n.startswith("eye_") or n.startswith("mark") or n.startswith("blush_") or n.startswith("scribble_") or n.startswith("zzz_") or n.startswith("hang_zzz_") or n.startswith("tick_") or n.startswith("bubble_") or n in ("tear", "shock", "wake_bubble", "wake_pop")}
        pick = lambda prefix: [(a, dx, dy, ms) for n, a, ms, dx, dy in parts if n.startswith(prefix)]
        write_preview(pick("idle_breath_"), overlays, IDLE_BLINKS, 4800, os.path.join(PREVIEW_DIR, "Neko_idle_preview.gif"))
        if walk:
            write_preview(pick("walk_base_"), overlays, WALK_BLINKS, 4800, os.path.join(PREVIEW_DIR, "Neko_walk_preview.gif"))
        if hang:
            lift = pick("hang_lift_")
            write_preview(lift + pick("hang_swing_") * 2 + lift[::-1], overlays, [1000 + b for b in HANG_BLINKS], 1000 + 3600 + 1000,
                          os.path.join(PREVIEW_DIR, "Neko_hang_preview.gif"))
        if alarm:
            #== 알림 뒤에 idle 1초를 붙여 이어지는 모습까지 본다
            write_preview(pick("alarm_body_") + pick("idle_breath_")[:5], overlays, [], sum(ALARM_MS) + 1000,
                          os.path.join(PREVIEW_DIR, "Neko_alarm_preview.gif"), ALARM_MARK)
        if touch_head:
            write_preview(pick("touch_head_body_") + pick("idle_breath_")[:5], overlays, [], 3200 + 1000,
                          os.path.join(PREVIEW_DIR, "Neko_touch_head_preview.gif"), TOUCH_HEAD_BLUSH)
        if touch_body:
            write_preview(pick("touch_body_body_") + pick("idle_breath_")[:5], overlays, [], 3200 + 1000,
                          os.path.join(PREVIEW_DIR, "Neko_touch_body_preview.gif"), TOUCH_BODY_OVERLAYS)
        if touch_tail:
            write_preview(pick("touch_tail_body_") + pick("idle_breath_")[:5], overlays, [], sum(TOUCH_TAIL_MS) + 1000,
                          os.path.join(PREVIEW_DIR, "Neko_touch_tail_preview.gif"), TOUCH_TAIL_FX)
        if doze:
            #== idle 1초 → 잠들기 → 자는 반복 2바퀴 (Zzz 는 반복이 시작될 때마다)
            start = sum(DOZE_START_MS) + 1000
            loop_ms = DOZE_LOOP_MS * len(DOZE_LOOP)
            fx = [(start + k * loop_ms + a, start + k * loop_ms + b, n) for k in range(2) for a, b, n in DOZE_ZZZ]
            write_preview(pick("idle_breath_")[:5] + pick("doze_start_body_") + pick("doze_body_") * 2, overlays, [], start + loop_ms * 2,
                          os.path.join(PREVIEW_DIR, "Neko_doze_preview.gif"), fx)
        if doze and stretch:
            #== 자는 반복 1바퀴 → 일어나기(잠들기 역재생, DOZE_RISE_MS) → 기지개 → idle 1초
            loop_ms = DOZE_LOOP_MS * len(DOZE_LOOP)
            fx = [(a, b, n) for a, b, n in DOZE_ZZZ]
            rise = [(a, dx, dy, ms) for (a, dx, dy, _), ms in zip(pick("doze_start_body_")[::-1], DOZE_RISE_MS)]
            seq = pick("doze_body_") + rise + pick("stretch_body_") + pick("idle_breath_")[:5]
            write_preview(seq, overlays, [], loop_ms + sum(DOZE_RISE_MS) + sum(STRETCH_MS) + 1000,
                          os.path.join(PREVIEW_DIR, "Neko_doze_end_preview.gif"), fx)
        if notify:
            write_preview(pick("notify_body_") + pick("idle_breath_")[:5], overlays, [], sum(NOTIFY_MS) + 1000,
                          os.path.join(PREVIEW_DIR, "Neko_notify_preview.gif"))
        if notify_poke:
            write_preview(pick("notify_poke_body_") + pick("idle_breath_")[:5], overlays, [], NOTIFY_POKE_MS * len(NOTIFY_POKE) + 1000,
                          os.path.join(PREVIEW_DIR, "Neko_notify_poke_preview.gif"), NOTIFY_POKE_FX)
        if groom_paw:
            write_preview(pick("groom_paw_body_") + pick("idle_breath_")[:5], overlays, [], GROOM_PAW_MS * len(GROOM_PAW) + 1000,
                          os.path.join(PREVIEW_DIR, "Neko_groom_paw_preview.gif"))
        if ear_flick:
            idle = pick("idle_breath_")
            write_preview(idle + pick("ear_flick_body_") + idle, overlays, [], 1600 + sum(ms for i, ms in EAR_FLICK) + 1600,
                          os.path.join(PREVIEW_DIR, "Neko_ear_flick_preview.gif"))
        if yawn:
            idle = pick("idle_breath_")
            write_preview(idle + pick("yawn_small_body_") + idle, overlays, [], 1600 + sum(ms for i, ms in YAWN) + 1600,
                          os.path.join(PREVIEW_DIR, "Neko_yawn_small_preview.gif"), [(1600 + YAWN_TEAR_MS[0], 1600 + YAWN_TEAR_MS[1], "tear")])
        if eye_rub:
            idle = pick("idle_breath_")
            write_preview(idle + pick("eye_rub_body_") + idle, overlays, [], 1600 + sum(ms for i, ms in EYE_RUB) + 1600,
                          os.path.join(PREVIEW_DIR, "Neko_eye_rub_preview.gif"))
        if nod_off:
            idle = pick("idle_breath_")
            b0, b1 = NOD_OFF_BUBBLE_MS
            fx = [(1600 + t, 1600 + min(t + BUBBLE_MS, b1), "bubble_%02d" % (k % len(BUBBLE_PATH))) for k, t in enumerate(range(b0, b1, BUBBLE_MS))]
            fx += [(1600 + a, 1600 + b, n) for a, b, n in NOD_OFF_FX]
            write_preview(idle + pick("nod_off_body_") + idle, overlays, [], 1600 + sum(ms for i, ms in NOD_OFF) + 1600,
                          os.path.join(PREVIEW_DIR, "Neko_nod_off_preview.gif"), fx)
        if hair_fix:
            write_preview(pick("hair_fix_body_") + pick("idle_breath_")[:5], overlays, [], sum(ms for i, ms, eye in HAIR_FIX) + 1000,
                          os.path.join(PREVIEW_DIR, "Neko_hair_fix_preview.gif"))
        if hang_sleep:
            #== 흔들림 두 바퀴, Zzz 는 바퀴마다 (타임라인 hang_sleep 과 같은 박자)
            loop_ms = HANG_SLEEP_MS * len(HANG_SLEEP)
            fx = [(k * loop_ms + a, k * loop_ms + b, "hang_" + n) for k in range(2) for a, b, n in DOZE_ZZZ]
            write_preview(pick("hang_sleep_body_") * 2, overlays, [], loop_ms * 2, os.path.join(PREVIEW_DIR, "Neko_hang_sleep_preview.gif"), fx)
        print("head offsets:", [(n, dx, dy) for n, a, ms, dx, dy in parts if dx or dy])
    print("parts:", PARTS_OUT, ", ".join("Neko_%s" % g for g, p in RESOURCES), "pivot:", feet_cx, PIVOT_Y)
