"""Neko 효과음 합성. 숫자를 고치고 다시 실행하면 Assets/Audio/Sfx 의 wav 가 다시 만들어진다(같은 숫자면 같은 소리).

사용: python ArtSource/Sound/build_sfx.py [출력 폴더]
필요: pip install numpy scipy
녹음이나 외부 음원 없이 모두 계산으로 만든 소리다.
"""
import os
import sys
import wave

import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
DEFAULT_OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Audio", "Sfx")


# ---------- 도구 ----------
def T(sec):
    return np.arange(int(sec * SR)) / SR


def midi(n):
    return 440.0 * 2 ** ((n - 69) / 12)


def mix(total, *parts):
    """parts: (시작 초, 소리)"""
    out = np.zeros(int(total * SR))
    for start, x in parts:
        i = int(start * SR)
        n = min(len(x), len(out) - i)
        out[i:i + n] += x[:n]
    return out


def phase(freq):
    return 2 * np.pi * np.cumsum(freq) / SR


def noise(n, seed):
    return np.random.default_rng(seed).standard_normal(n)


def band(x, lo, hi, order=2):
    return sosfilt(butter(order, [lo, hi], "band", fs=SR, output="sos"), x)


def low(x, hz, order=2):
    return sosfilt(butter(order, hz, "low", fs=SR, output="sos"), x)


def attack(x, sec):
    n = max(1, int(sec * SR))
    x = x.copy()
    x[:n] *= 0.5 - 0.5 * np.cos(np.linspace(0, np.pi, n))
    return x


# ---------- 음색 ----------
def drop(f0, f1, sec, decay, bend=0.03):
    """물방울: 음이 f0 → f1 로 미끄러지는 둥근 사인"""
    t = T(sec)
    f = f1 + (f0 - f1) * np.exp(-t / bend)
    p = phase(f)
    return attack((np.sin(p) + 0.12 * np.sin(2 * p)) * np.exp(-t / decay), 0.004)


def wood(note, sec, decay, knock=0.25, seed=1):
    """나무 건반: 마림바의 배음 비율(1 : 3.93 : 9.2)과 말렛이 닿는 짧은 소리"""
    t = T(sec)
    f = midi(note)
    x = np.sin(2 * np.pi * f * t) * np.exp(-t / decay)
    x += 0.22 * np.sin(2 * np.pi * f * 3.93 * t) * np.exp(-t / (decay * 0.28))
    if f * 9.2 < 12000:
        x += 0.05 * np.sin(2 * np.pi * f * 9.2 * t) * np.exp(-t / (decay * 0.1))
    x += knock * band(noise(len(t), seed), 500, 2200) * np.exp(-t / 0.006)
    return attack(x, 0.0015)


def puff(sec, lo, hi, decay, rise, seed):
    """바람 한 번: 창이 열리고 지워질 때 살짝 섞는다"""
    t = T(sec)
    return band(noise(len(t), seed), lo, hi) * (1 - np.exp(-t / rise)) * np.exp(-t / decay)


def bent(note, start, sec, decay, bend=0.018, body=0.12, knock=0.12, seed=70):
    """물방울처럼 미끄러지는 나무: 나무 배음을 여리게 얹고 start(반음)만큼 떨어진 곳에서 미끄러져 온다"""
    t = T(sec)
    f = midi(note) * 2 ** (start * np.exp(-t / bend) / 12)
    p = phase(f)
    x = np.sin(p) * np.exp(-t / decay) + body * np.sin(3.93 * p) * np.exp(-t / (decay * 0.25))
    x += knock * band(noise(len(t), seed), 400, 1800) * np.exp(-t / 0.006)
    return attack(x, 0.003)


# ---------- 고양이 목소리 ----------
def resonate(x, freq, bw):
    """울림 자리(포먼트)가 시간에 따라 움직이는 공명 필터"""
    out = np.zeros(len(x))
    y1 = y2 = 0.0
    r = np.exp(-np.pi * bw / SR)
    c = 2 * r * np.cos(2 * np.pi * freq / SR)
    g = (1 - r) * np.sqrt(1 - 2 * r * np.cos(4 * np.pi * freq / SR) + r * r)
    for i in range(len(x)):
        y = g[i] * x[i] + c[i] * y1 - r * r * y2
        y2, y1 = y1, y
        out[i] = y
    return out


def voice(sec, pitch, env, f1, f2, trill=0.0, breath=0.05, seed=60):
    """pitch, env, f1, f2: [(시각 0~1, 값)]. 성대 소리를 두 울림으로 거른다"""
    t = T(sec)
    u = t / sec
    curve = lambda pts: np.interp(u, *zip(*pts))
    wobble = 1 + 0.006 * np.sin(2 * np.pi * 7 * t)
    f = low(np.concatenate([np.full(2000, pitch[0][1]), curve(pitch)]), 30, 1)[2000:] * wobble
    p = phase(f)
    src = sum(np.where(f * k < 9000, np.sin(k * p) / k ** 1.25, 0) for k in range(1, 22))
    src = src + breath * noise(len(t), seed)
    if trill:  # == '므르르' 하는 앞부분의 떨림. 뒤로 갈수록 사라진다
        src = src * (1 - trill * np.clip(1 - u / 0.6, 0, 1) * (0.5 + 0.5 * np.cos(2 * np.pi * 27 * t)))
    y = resonate(src, curve(f1), 160) + 0.55 * resonate(src, curve(f2), 260) + 0.03 * src
    return y * low(np.concatenate([np.zeros(500), curve(env)]), 60, 1)[500:]


# ---------- 소리 목록 ----------
def sounds():
    """파일 이름: (체감 크기 dBFS, 길이 상한 초, 소리)"""
    chirp = voice(0.38, [(0, 330), (.45, 400), (.8, 640), (1, 700)], [(0, 0), (.08, .7), (.5, .8), (.75, 1), (1, 0)],
                  [(0, 450), (.5, 600), (1, 950)], [(0, 1300), (.5, 1700), (1, 2300)], trill=0.85, seed=61)
    meow = voice(0.55, [(0, 480), (.25, 690), (.55, 640), (1, 420)], [(0, 0), (.12, .6), (.35, 1), (.7, .7), (1, 0)],
                 [(0, 380), (.4, 1000), (.7, 850), (1, 420)], [(0, 2300), (.4, 1750), (1, 1000)], breath=0.07, seed=62)
    return {
        # == 물방울
        "ui_click": (-30, 0.08, drop(560, 820, 0.08, 0.016, 0.012)),
        "ui_toggle_on": (-28, 0.15, mix(0.15, (0, drop(480, 660, 0.08, 0.020, 0.012)), (0.052, drop(720, 990, 0.09, 0.026, 0.012)))),
        "ui_toggle_off": (-29, 0.15, mix(0.15, (0, drop(980, 820, 0.08, 0.020, 0.012)), (0.052, drop(640, 520, 0.09, 0.026, 0.012)))),
        "ui_done": (-26, 0.20, mix(0.20, (0, 0.8 * drop(590, 659, 0.1, 0.028, 0.008)), (0.050, 0.9 * drop(720, 784, 0.1, 0.030, 0.008)), (0.100, drop(960, 1047, 0.1, 0.045, 0.008)))),
        "ui_delete": (-28, 0.20, mix(0.20, (0, drop(620, 210, 0.20, 0.050, 0.035)), (0.02, 0.22 * puff(0.18, 500, 2200, 0.045, 0.012, 13)))),
        "notify": (-24, 0.60, mix(0.60, (0, drop(740, 784, 0.4, 0.09, 0.010)), (0.13, drop(1110, 1175, 0.45, 0.13, 0.010)), (0.26, 0.22 * drop(1110, 1175, 0.34, 0.10, 0.010)))),
        # == 물방울과 나무 사이
        "ui_open": (-29, 0.20, mix(0.20, (0, 0.75 * bent(67, -3, 0.14, 0.036, seed=74)), (0.055, bent(74, -3, 0.145, 0.045, seed=75)))),
        "ui_close": (-30, 0.18, mix(0.18, (0, 0.75 * bent(74, 2.5, 0.13, 0.034, seed=76)), (0.055, bent(67, 2.5, 0.125, 0.042, seed=77)))),
        "focus_end": (-27, 1.60, mix(1.0, (0, 0.8 * bent(72, -0.6, 0.8, 0.18, 0.012, 0.05, 0.03, 78)), (0.24, bent(79, -0.6, 0.76, 0.22, 0.012, 0.04, 0.03, 79)))),
        # == 나무 건반
        "ui_error": (-26, 0.20, mix(0.20, (0, wood(69, 0.1, 0.030, 0.5, 36)), (0.090, wood(68, 0.11, 0.040, 0.5, 37)))),
        # == 고양이
        "cat_chirp": (-25, 0.40, chirp),
        "cat_meow": (-25, 0.60, meow),
    }


# ---------- 마무리 ----------
def a_weight(x):
    """귀가 덜 듣는 낮은음을 덜어 내고 크기를 잰다(A 가중치)"""
    X = np.fft.rfft(x, len(x) + 4096)
    f = np.fft.rfftfreq(len(x) + 4096, 1 / SR)
    a = 12194 ** 2 * f ** 4 / ((f ** 2 + 20.6 ** 2) * np.sqrt((f ** 2 + 107.7 ** 2) * (f ** 2 + 737.9 ** 2)) * (f ** 2 + 12194 ** 2))
    return np.fft.irfft(X * a * 1.2589)[:len(x)]


def loudness(x):
    n = int(0.05 * SR)
    w = np.concatenate([a_weight(x) ** 2, np.zeros(n)])
    return 10 * np.log10(np.convolve(w, np.ones(n) / n, "valid").max() + 1e-12)


def finish(target, limit, x):
    x = x[:int(limit * SR)]
    x = sosfilt(butter(2, 70, "high", fs=SR, output="sos"), x)
    n = min(len(x) // 3, int(0.03 * SR))
    x[-n:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, n))
    x = x * 10 ** ((target - loudness(x)) / 20)
    return x * min(1, 0.5 / np.abs(x).max())  # == 최고점은 -6 dBFS 를 넘지 않는다


def write(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes((np.clip(x, -1, 1) * 32767).round().astype("<i2").tobytes())


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT
    for name, (target, limit, x) in sounds().items():
        y = finish(target, limit, x)
        write(os.path.join(out, f"{name}.wav"), y)
        print(f"{name:15}{len(y) / SR * 1000:6.0f}ms  loud {loudness(y):6.1f}")


if __name__ == "__main__":
    main()
