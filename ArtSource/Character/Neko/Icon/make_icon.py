"""Neko 트레이·실행 파일 아이콘 만들기.

idle 0번 프레임에서 머리만 잘라 여러 크기를 한 .ico 에 담는다.
- 48 이상: 원본 도트를 정수 배로 키운다(48·64 는 1배, 96 은 2배, 128 은 3배, 256 은 6배).
- 40 이하: 얼굴 쪽으로 좁게 잘라 줄인 뒤 원본 팔레트 색으로 맞춰 흐릿한 중간색을 없앤다.
사용법: python make_icon.py <Idle GIF> <출력 .ico> <출력 256 PNG> [미리보기 폴더]
"""
import os
import sys
from PIL import Image
import numpy as np

HEAD_BOX = (26, 14, 63, 48)      # 귀 끝 ~ 목, 옆머리와 리본 포함 (37x34)
FACE_BOX = (28, 14, 61, 47)      # 작은 크기용: 옆머리 끝을 조금 덜어 얼굴을 키운다 (33x33)
LARGE = {48: 1, 64: 1, 96: 2, 128: 3, 256: 6}
SMALL = (16, 20, 24, 32, 40)
ORDER = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]


def load_frame(path):
    im = Image.open(path)
    im.seek(0)
    return im.convert("RGBA")


def scale_up(img, n, k):
    big = img.resize((img.width * k, img.height * k), Image.NEAREST)
    c = Image.new("RGBA", (n, n))
    c.paste(big, ((n - big.width) // 2, (n - big.height + 1) // 2))
    return c


def palette_of(img):
    a = np.array(img)
    px = a[a[..., 3] > 0][:, :3]
    return np.unique(px, axis=0).astype(np.float32)


def scale_down(img, n, pal):
    a = np.array(img).astype(np.float32) / 255
    a[..., :3] *= a[..., 3:4]                      # 프리멀티로 줄여 가장자리 번짐을 막는다
    s = n / max(img.size)
    w, h = max(1, round(img.width * s)), max(1, round(img.height * s))
    ch = [np.array(Image.fromarray((a[..., i] * 255).astype(np.uint8)).resize((w, h), Image.BOX)).astype(np.float32) for i in range(4)]
    b = np.stack(ch, -1) / 255
    al = b[..., 3]
    rgb = np.where(al[..., None] > 0, b[..., :3] / np.maximum(al[..., None], 1e-6), 0) * 255
    #== 원본 팔레트에서 가장 가까운 색으로 맞춘다. 줄이며 생긴 탁한 중간색이 사라져 도트 느낌이 산다
    d = ((rgb[..., None, :] - pal[None, None]) ** 2).sum(-1)
    rgb = pal[d.argmin(-1)]
    alpha = np.where(al >= 0.45, 255, 0)
    out = np.dstack([rgb, alpha]).astype(np.uint8)
    c = Image.new("RGBA", (n, n))
    c.paste(Image.fromarray(out, "RGBA"), ((n - w) // 2, (n - h + 1) // 2))
    return c


def build(src_path):
    f = load_frame(src_path)
    head = f.crop(HEAD_BOX)
    face = f.crop(FACE_BOX)
    pal = palette_of(head)
    sizes = {n: scale_up(head, n, k) for n, k in LARGE.items()}
    for n in SMALL:
        sizes[n] = scale_down(face, n, pal)
    return sizes


def main():
    src, ico_path, png_path = sys.argv[1:4]
    preview_dir = sys.argv[4] if len(sys.argv) > 4 else None
    sizes = build(src)
    sizes[256].save(ico_path, format="ICO", sizes=[(n, n) for n in ORDER],
                    append_images=[sizes[n] for n in ORDER if n != 256])
    sizes[256].save(png_path)
    if preview_dir:
        os.makedirs(preview_dir, exist_ok=True)
        for n in ORDER:
            sizes[n].save(os.path.join(preview_dir, f"icon_{n}.png"))


if __name__ == "__main__":
    main()
