"""Neko 아이들 스프라이트 시트 생성.

PixelLab 에서 뽑은 Idle(south-west, 92x92, 8프레임) GIF 를 받아
꼬리 끝 정리, 눈 깜빡임 변형, 64x64 잘라 2배(128x128) 시트 + Aseprite JSON(CocoaLib SpriteSheetImporter 용)을 만든다.

사용법:  python build_neko_idle.py <Idle GIF> <출력 폴더> [<부품 시트 출력 폴더>]
예:      python build_neko_idle.py PixelLab/Idle_v3_idle_breathing_south-west.gif ../../../Assets/Art/Character/Neko
필요:    pip install pillow numpy

세 번째 인자를 주면 블렌딩용 부품 시트(Neko_parts.png/json)도 만든다:
  idle_breath_00~07  꼬리만 정리한 숨쉬기(깜빡임 없음)
  eye_half, eye_closed  눈만 담긴 오버레이(머리 높이 0 기준)
  슬라이스 "eyes"  프레임마다 눈 기준점. 숨쉬기 3~5번째 프레임은 머리가 2px 위에 있다. 오버레이는 이 기준점을 맞춰 겹친다.
"""
import json
import os
import sys
import numpy as np
from PIL import Image, ImageSequence

SRC = sys.argv[1] if len(sys.argv) > 1 else "PixelLab/Idle_v3_idle_breathing_south-west.gif"
OUT = sys.argv[2] if len(sys.argv) > 2 else "out"
PARTS_OUT = sys.argv[3] if len(sys.argv) > 3 else None
#== 원본(92) 프레임별 머리 세로 위치. 3~5번째 프레임은 1px(128 기준 2px) 위
HEAD_DY = [0, 0, 0, -1, -1, -1, 0, 0]
#== 128 캔버스에서 가까운 쪽 눈 왼쪽 위(머리 높이 0 기준)
EYES_ANCHOR = (50, 48)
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


def skin_like(p):
    r, g, b = int(p[0]), int(p[1]), int(p[2])
    return r > 200 and b < 215


def eye_pixels(a, x0, x1, y0, y1):
    m = np.zeros(a.shape[:2], bool)
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            if a[y, x, 3] and not skin_like(a[y, x]):
                m[y, x] = True
    return m


def face_skin(a):
    from collections import Counter
    c = Counter(tuple(int(v) for v in a[y, x]) for y in range(39, 44) for x in range(35, 39) if skin_like(a[y, x]))
    return np.array(c.most_common(1)[0][0], np.uint8)


EYES = {"far": (33, 35, 35, 42), "near": (38, 44, 35, 42)}


SKIN = np.array([252, 215, 187, 255], np.uint8)


def eyes(o, state):
    """64x64 얼굴 좌표 기준 눈 감기. 가까운 눈 x25~30, 23~26행 / 먼 눈 x18~20, 23~25행."""
    o = o.copy()
    if state == "closed":
        o[23:27, 25:31] = SKIN
        o[25, 25:30] = OL
        o[24, 30] = OL
        o[23, 19:21] = SKIN
        o[24:26, 18:21] = SKIN
        o[24, 18:21] = OL
    elif state == "half":
        o[23, 26:30] = SKIN
        o[24, 25:31] = OL
        o[23, 19:21] = SKIN
        o[24, 18:21] = OL
    return o


def blink(a, state):
    """깜빡임을 넣는 2번째 프레임의 얼굴은 (+14, +14) 위치에 있다."""
    a = a.copy()
    a[14:78, 14:78] = eyes(a[14:78, 14:78], state)
    return a


def write_parts(fixed, to128, feet_cx):
    """블렌딩(타임라인) 도구용 부품 시트: 깜빡임 없는 숨쉬기 + 눈 오버레이 + 프레임별 눈 기준점."""
    os.makedirs(PARTS_OUT, exist_ok=True)
    N, PAD, COLS = 128, 1, 5
    base = to128(fixed[1])
    parts = [("idle_breath_%02d" % i, to128(f), 200, HEAD_DY[i] * 2) for i, f in enumerate(fixed)]
    for st in ("half", "closed"):
        full = to128(blink(fixed[1], st))
        diff = np.any(full != base, axis=2)
        ov = np.zeros_like(full)
        ov[diff] = full[diff]
        parts.append(("eye_" + st, ov, 100, 0))
    rows = (len(parts) + COLS - 1) // COLS
    SW, SH = COLS * (N + PAD) + PAD, rows * (N + PAD) + PAD
    sheet = Image.new("RGBA", (SW, SH), (0, 0, 0, 0))
    jf, keys = [], []
    for i, (n, a, ms, dy) in enumerate(parts):
        x, y = PAD + (i % COLS) * (N + PAD), PAD + (i // COLS) * (N + PAD)
        sheet.paste(Image.fromarray(a), (x, y))
        jf.append({"filename": n, "frame": {"x": x, "y": y, "w": N, "h": N}, "rotated": False, "trimmed": False,
                   "spriteSourceSize": {"x": 0, "y": 0, "w": N, "h": N}, "sourceSize": {"w": N, "h": N}, "duration": ms})
        keys.append({"frame": i, "bounds": {"x": EYES_ANCHOR[0], "y": EYES_ANCHOR[1] + dy, "w": 1, "h": 1}, "pivot": {"x": 0, "y": 0}})
    sheet.save(os.path.join(PARTS_OUT, "Neko_parts.png"))
    tags = [{"name": "idle_breath", "from": 0, "to": 7, "direction": "forward", "color": "#000000ff"},
            {"name": "eye_half", "from": 8, "to": 8, "direction": "forward", "color": "#000000ff", "repeat": "1"},
            {"name": "eye_closed", "from": 9, "to": 9, "direction": "forward", "color": "#000000ff", "repeat": "1"}]
    slices = [{"name": "pivot", "color": "#0000ffff", "keys": [{"frame": 0, "bounds": {"x": feet_cx, "y": 127, "w": 1, "h": 1}, "pivot": {"x": 0, "y": 1}}]},
              {"name": "eyes", "color": "#ff00ffff", "keys": keys}]
    with open(os.path.join(PARTS_OUT, "Neko_parts.json"), "w", encoding="utf-8") as fp:
        json.dump({"frames": jf, "meta": {"app": "neko parts (Aseprite JSON Array 호환)", "version": "1.3", "image": "Neko_parts.png",
                                          "format": "RGBA8888", "size": {"w": SW, "h": SH}, "scale": "1", "frameTags": tags,
                                          "layers": [], "slices": slices}}, fp, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    fixed = [fix_tail(f, i) for i, f in enumerate(frames)]

    # 캐릭터를 64x64 로 잘라(발 밑 = 아래 끝) 2배 → 128
    X0, Y0 = 14, 13
    def to128(a):
        return np.array(Image.fromarray(a[Y0:Y0 + 64, X0:X0 + 64]).resize((128, 128), Image.NEAREST))

    breath = [(to128(f), 200) for f in fixed]
    # 깜빡임 버전: 숨쉬기 8프레임 중 2번째(200ms)를 반감음/감음/반감음으로 나눈다
    blink_seq = []
    for i, f in enumerate(fixed):
        if i == 1:
            blink_seq += [(to128(blink(f, "half")), 50), (to128(blink(f, "closed")), 90), (to128(blink(f, "half")), 60)]
        else:
            blink_seq.append((to128(f), 200))

    allf = [("idle_breath_%02d" % i, a, ms) for i, (a, ms) in enumerate(breath)]
    allf += [("idle_breath_blink_%02d" % i, a, ms) for i, (a, ms) in enumerate(blink_seq)]
    N, PAD, COLS = 128, 1, 6
    rows = (len(allf) + COLS - 1) // COLS
    SW, SH = COLS * (N + PAD) + PAD, rows * (N + PAD) + PAD
    sheet = Image.new("RGBA", (SW, SH), (0, 0, 0, 0))
    jf = []
    for i, (n, a, ms) in enumerate(allf):
        x, y = PAD + (i % COLS) * (N + PAD), PAD + (i // COLS) * (N + PAD)
        sheet.paste(Image.fromarray(a), (x, y))
        jf.append({"filename": n, "frame": {"x": x, "y": y, "w": N, "h": N}, "rotated": False, "trimmed": False,
                   "spriteSourceSize": {"x": 0, "y": 0, "w": N, "h": N}, "sourceSize": {"w": N, "h": N}, "duration": ms})
    sheet.save(os.path.join(OUT, "Neko.png"))

    # 발 중앙(원본 74~76행의 x 범위 33~47 → 중앙 40) → 128 기준
    feet_cx = round((40 - X0 + 0.5) * 2)
    nb = len(breath)
    tags = [{"name": "idle_breath", "from": 0, "to": nb - 1, "direction": "forward", "color": "#000000ff"},
            {"name": "idle_breath_blink", "from": nb, "to": len(allf) - 1, "direction": "forward", "color": "#000000ff", "repeat": "1"}]
    slices = [{"name": "pivot", "color": "#0000ffff", "keys": [{"frame": 0, "bounds": {"x": feet_cx, "y": 127, "w": 1, "h": 1}, "pivot": {"x": 0, "y": 1}}]},
              {"name": "bubble", "color": "#00ff00ff", "keys": [{"frame": 0, "bounds": {"x": 56, "y": 2, "w": 1, "h": 1}, "pivot": {"x": 0, "y": 0}}]}]
    json.dump({"frames": jf, "meta": {"app": "pixellab + post-process (Aseprite JSON Array 호환)", "version": "1.3", "image": "Neko.png",
                                      "format": "RGBA8888", "size": {"w": SW, "h": SH}, "scale": "1", "frameTags": tags, "layers": [], "slices": slices}},
              open(os.path.join(OUT, "Neko.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)

    # 미리보기: 숨쉬기 2바퀴 → 깜빡임 바퀴
    seq = breath + breath + blink_seq
    ims = []
    for a, ms in seq:
        bg = Image.new("RGBA", (N, N), (150, 145, 155, 255)); bg.alpha_composite(Image.fromarray(a))
        ims.append(bg.resize((N * 3, N * 3), Image.NEAREST).convert("P", palette=Image.ADAPTIVE))
    ims[0].save(os.path.join(OUT, "Neko_idle_preview.gif"), save_all=True, append_images=ims[1:], duration=[ms for _, ms in seq], loop=0)

    if PARTS_OUT:
        write_parts(fixed, to128, feet_cx)
    print(SW, SH, len(allf), feet_cx)
