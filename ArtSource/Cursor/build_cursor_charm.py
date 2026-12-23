"""커서 키링(발바닥 참) 시트 만들기.

PixelLab 에서 뽑은 8방향 회전 GIF(64x64, 0번 = 정면, 순서대로 한 바퀴)를
모든 칸이 같은 자리(고리 꼭대기)를 갖도록 공통 영역으로 잘라 가로 한 줄 시트로 붙인다.
사용법: python build_cursor_charm.py <원본 GIF> <출력 PNG>
출력 칸 크기와 고리 꼭대기 위치(칸 왼쪽 위 기준)를 출력한다. CursorCharm 인스펙터의 값과 맞아야 한다.
"""
import sys
import numpy as np
from PIL import Image


def main():
    src, out = sys.argv[1:3]
    im = Image.open(src)
    frames = []
    for i in range(im.n_frames):
        im.seek(i)
        frames.append(im.convert("RGBA"))

    #== 모든 칸에 공통인 영역으로 자른다(칸마다 자르면 고리 위치가 흔들린다)
    boxes = [f.getbbox() for f in frames]
    x0 = min(b[0] for b in boxes)
    y0 = min(b[1] for b in boxes)
    x1 = max(b[2] for b in boxes)
    y1 = max(b[3] for b in boxes)
    w, h = x1 - x0, y1 - y0

    #== 고리 꼭대기: 정면 칸 맨 윗줄 불투명 칸들의 가운데(칸 경계 좌표)
    a = np.array(frames[0])[..., 3] > 0
    top = np.where(a.any(axis=1))[0][0]
    xs = np.where(a[top])[0]
    ring_x = (xs.min() + xs.max() + 1) / 2 - x0
    ring_y = top - y0

    sheet = Image.new("RGBA", (w * len(frames), h))
    for i, f in enumerate(frames):
        sheet.paste(f.crop((x0, y0, x1, y1)), (i * w, 0))
    sheet.save(out)
    print(f"frames={len(frames)} cell={w}x{h} ring=({ring_x}, {ring_y})")


if __name__ == "__main__":
    main()
