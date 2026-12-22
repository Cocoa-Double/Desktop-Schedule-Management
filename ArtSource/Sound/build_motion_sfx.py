"""애니메이션(몸짓) 효과음 합성. 음색은 build_sfx.py 를 그대로 쓰고, 동작 박자(초)에 맞춰 늘어놓는다.

사용: python ArtSource/Sound/build_motion_sfx.py [출력 폴더]
필요: pip install numpy scipy
파일 이름은 motion_<애니메이션>_<번호>.wav. 한 애니메이션에 여럿이면 앱이 랜덤으로 고른다.
앞의 빈 시간은 잘라 내고 출력에 delay 로 적는다. 이 값을 씬의 AppAudio > Character Sounds 의 Delay 에 넣는다.
"""
import os
import sys

import numpy as np
from scipy.signal import butter, sosfilt

import build_sfx as B
from build_sfx import SR, T, attack, band, bent, drop, low, mix, noise

_seed = [1000]


def seed():
    _seed[0] += 1
    return _seed[0]


def norm(x, db):
    """체감 크기를 db 로 맞춘다(한 소리 안의 조각끼리 균형)"""
    return x * 10 ** ((db - B.loudness(x)) / 20)


def soft_noise(n, lo, hi):
    """거칠지 않은 마찰음 재료. 높은 쪽을 두 번 깎아 바닥을 쓰는 듯한 까슬한 느낌을 없앤다"""
    return low(low(band(noise(n, seed()), lo, hi, 1), hi, 2), hi * 1.3, 2)


def cloth(sec, lumps=3, lo=220, hi=1100, db=-42):
    """옷자락 스침"""
    t = T(sec); r = np.random.default_rng(seed())
    env = sum(r.uniform(.6, 1) * np.exp(-((t - c) / (sec * .16)) ** 2) for c in np.linspace(sec * .25, sec * .75, lumps))
    return norm(soft_noise(len(t), lo, hi) * env * np.sin(np.pi * t / sec) ** .5, db)


def paper(sec=.22, db=-41):
    """종이 사락: 까슬한 고음을 뺀 얇은 종이"""
    t = T(sec); r = np.random.default_rng(seed()); n = np.zeros(len(t))
    for _ in range(int(sec * 110)):
        i = r.integers(0, len(t) - 400); k = np.arange(400) / SR
        n[i:i+400] += r.standard_normal(400) * (1 - np.exp(-k / .0006)) * np.exp(-k / r.uniform(.0015, .004)) * r.uniform(.5, 1)
    return norm(low(low(band(n, 500, 2400, 1), 2400, 2), 3000, 2) * np.sin(np.pi * np.clip(t / sec, 0, 1)) ** .8, db)


def step(note=55, db=-36):
    """맨발에 가까운 말랑한 발소리"""
    t = T(.09)
    return norm(attack(.8 * np.sin(2 * np.pi * B.midi(note) * t * (1 - .8 * t)) * np.exp(-t / .018) + .5 * band(noise(len(t), seed()), 250, 1300) * np.exp(-t / .010), .003), db)


def swish(sec, up=True, db=-40):
    """휙"""
    t = T(sec); u = t / sec
    a, b = soft_noise(len(t), 250, 700), soft_noise(len(t), 500, 1500)
    m = u if up else 1 - u
    return norm((a * (1 - m) + b * m) * np.sin(np.pi * u) ** 1.5, db)


def lick(db=-38):
    """할짝: 혀가 닿았다 떨어지는 짧고 젖은 소리"""
    t = T(.12); u = t / .12
    a, b = soft_noise(len(t), 500, 1100), soft_noise(len(t), 900, 2000)
    return norm((a * (1 - u) + b * u) * np.sin(np.pi * u ** .7) ** 2, db)


def rub(sec, rate, db=-44, lo=220, hi=1000):
    """비비적: 왔다 갔다 하는 부드러운 마찰"""
    t = T(sec)
    return norm(soft_noise(len(t), lo, hi) * np.abs(np.sin(np.pi * rate * t)) ** 1.4 * np.sin(np.pi * t / sec) ** .6, db)


def pop(db=-28):
    """방울 팡"""
    t = T(.07)
    return norm(attack(drop(420, 1300, .07, .014, .010) + .35 * band(noise(len(t), seed()), 900, 4000) * np.exp(-t / .006), .001), db)


def D(f0, f1, db=-32, sec=.12, decay=.03, bend=.012): return norm(drop(f0, f1, sec, decay, bend), db)


def BN(n, st=-2, db=-32, sec=.3, decay=.06, bend=.018): return norm(bent(n, st, sec, decay, bend, seed=seed()), db)


def glide(notes, sec, db=-34):  # == 길게 미끄러지는 둥근 소리
    t = T(sec); f = np.interp(t / sec, np.linspace(0, 1, len(notes)), [B.midi(n) for n in notes]); p = B.phase(low(np.r_[np.full(3000, f[0]), f], 14, 1)[3000:])
    return norm((np.sin(p) + .15 * np.sin(2 * p)) * np.sin(np.pi * (t / sec) ** .7) ** 1.2, db)


STEPS = [.75, 1.5, 2.35, 3.1, 3.95, 4.7]


def walk(f): return mix(4.8, *[(s, f(i)) for i, s in enumerate(STEPS)])


# == (이름, 난수 씨앗, 소리). 씨앗을 바꾸면 같은 종류의 조금 다른 소리가 나온다
SOUNDS = [
    ("motion_touch_body_3", 1087, lambda: mix(.8, (0, pop(-31)), (.12, cloth(.45, 2, db=-40)))),  # 움찔 옷자락
    ("motion_touch_tail_3", 1093, lambda: mix(1.1, (.05, swish(.28, True, -39)), (.45, cloth(.25, 1, db=-42)), (.8, BN(62, 3, -32)))),  # 꼬리 휙, 꼭
    ("motion_hang_start_3", 1041, lambda: mix(1., (.15, glide([62, 64, 74], .55, -32)))),  # 쭈욱
    ("motion_hang_1", 1043, lambda: mix(3.6, *[(s, cloth(.7, 1, db=-42)) for s in (.1, 1., 1.9, 2.8)])),  # 옷자락 흔들
    ("motion_notify_3", 1133, lambda: mix(1.2, (.72, paper(.2, -41)), (.96, D(620, 880, -32, .12, .035)))),  # 종이 뿅
    ("motion_notify_poke_2", 1136, lambda: mix(2.2, *[(s, mix(.14, (0, paper(.07, -44)), (.01, step(67, -34)))) for s in (.9, 1.5, 1.95)])),  # 종이 콕콕콕
    ("motion_notify_poke_4", 1145, lambda: mix(2.3, (.9, BN(72, -2, -31)), (1.5, BN(72, -2, -31)), (1.95, BN(76, -2, -30)))),  # 말랑 톡톡톡
    ("motion_alarm_2", 1071, lambda: mix(.6, (.1, D(620, 1050, -29, .12, .03)), (.18, D(900, 1320, -30, .12, .04)))),  # 느낌표 뿅
    ("motion_alarm_4", 1073, lambda: mix(2.6, (.1, pop(-30)), (.7, cloth(.35, 1, db=-43)), (1.6, cloth(.6, 2, db=-43)))),  # 움찔, 두리번
    ("motion_groom_paw_2", 1151, lambda: mix(3.5, (1.2, lick(-38)), (1.55, lick(-39)), (2.25, rub(1.1, 3.2, -45)))),  # 할짝, 쓱쓱
    ("motion_ear_flick_2", 1162, lambda: mix(.7, (.06, D(980, 820, -36, .06, .012)), (.42, D(1040, 880, -36, .06, .012)))),  # 말랑 띡띡
    ("motion_eye_rub_4", 1176, lambda: mix(1.7, *[(.58 + i * .26, D(*((760, 900) if i % 2 else (900, 760)), -37, .09, .022, .03)) for i in range(4)])),  # 말랑 뽀득
    ("motion_walk_3", 1019, lambda: walk(lambda i: D(*((430, 540) if i % 2 else (480, 610)), -37, .08, .016))),  # 말랑 퐁퐁
    ("motion_touch_head_1", 2201, lambda: mix(1., (.12, glide([64, 69, 72, 71], .55, -32)))),  # 몽글
    ("motion_notify_4", 2701, lambda: mix(1.6, (.74, paper(.22, -41)), (1., D(590, 700, -33, .1, .028)), (1.11, D(740, 880, -32, .14, .04)))),  # 사락, 퐁퐁
    ("motion_hang_sleep_1", 2801, lambda: mix(1.5, (0, D(500, 440, -39, .2, .06)), (.5, D(560, 494, -39, .2, .06)), (1., D(660, 587, -38, .2, .07)))),  # Zzz 말랑
    ("motion_hang_sleep_2", 3001, lambda: mix(2.7, (.1, glide([60, 64, 62], 1., -39)), (1.45, glide([62, 59, 60], 1.1, -40)))),  # 느린 몽글
    ("motion_nod_off_1", 3401, lambda: mix(3.6, (2.86, pop(-29)), (2.96, cloth(.35, 2, db=-41)))),  # 팡, 움찔
]


def finish(x):
    """앞뒤 빈 곳을 자르고 끝을 다듬는다. (소리, 앞에서 자른 초)"""
    a = np.abs(x)
    on = np.flatnonzero(a > a.max() * 0.004)
    s = max(0, on[0] - 60)
    s = int(round(s / SR, 2) * SR) if s > 441 else 0
    while s > on[0]:
        s -= 441
    y = sosfilt(butter(2, 70, "high", fs=SR, output="sos"), x[s:on[-1] + 200])
    n = min(int(0.02 * SR), len(y) // 4)
    y[-n:] *= np.linspace(1, 0, n)
    m = min(40, on[0] - s + 1)
    y[:m] *= np.linspace(0, 1, m)
    return y * min(1, 0.5 / np.abs(y).max()), s / SR


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else B.DEFAULT_OUT
    for name, start, make in SOUNDS:
        _seed[0] = start
        y, delay = finish(make())
        B.write(os.path.join(out, f"{name}.wav"), y)
        print(f"{name:24} delay {delay:4.2f}  length {len(y) / SR:4.2f}")


if __name__ == "__main__":
    main()
