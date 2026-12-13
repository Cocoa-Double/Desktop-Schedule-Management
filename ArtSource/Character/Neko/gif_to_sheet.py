"""GIF 를 스프라이트 시트 PNG + Aseprite JSON(Array) 으로 바꾼다. CocoaLib SpriteSheetImporter 로 바로 가져올 수 있다.

사용법:  python gif_to_sheet.py <GIF> <태그 이름> [--names a,b,c] [--cols N] [--once]
  --names  프레임 이름(쉼표 구분). 없으면 "<태그>_00" 식으로 붙인다.
  --cols   한 줄에 놓을 프레임 수. 기본 8.
  --once   반복하지 않는 애니메이션으로 표시(repeat 1).
출력:    GIF 와 같은 폴더에 같은 이름의 .png / .json
필요:    pip install pillow
"""
import json
import os
import sys

from PIL import Image, ImageSequence

PAD = 1


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 1

    src, tag = argv[1], argv[2]
    names = None
    cols = 8
    once = False
    i = 3
    while i < len(argv):
        if argv[i] == "--names":
            names = argv[i + 1].split(",")
            i += 2
        elif argv[i] == "--cols":
            cols = int(argv[i + 1])
            i += 2
        elif argv[i] == "--once":
            once = True
            i += 1
        else:
            raise SystemExit(f"알 수 없는 인자: {argv[i]}")

    gif = Image.open(src)
    frames = [(f.convert("RGBA"), f.info.get("duration", 100) or 100) for f in ImageSequence.Iterator(gif)]
    w, h = frames[0][0].size
    if names is not None and len(names) != len(frames):
        raise SystemExit(f"프레임 {len(frames)}장인데 이름이 {len(names)}개입니다.")

    cols = max(1, min(cols, len(frames)))
    rows = (len(frames) + cols - 1) // cols
    sw, sh = cols * (w + PAD) + PAD, rows * (h + PAD) + PAD
    sheet = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
    base = os.path.splitext(src)[0]
    out_png, out_json = base + ".png", base + ".json"

    entries = []
    for k, (img, ms) in enumerate(frames):
        x = PAD + (k % cols) * (w + PAD)
        y = PAD + (k // cols) * (h + PAD)
        sheet.paste(img, (x, y))
        name = names[k] if names else f"{tag}_{k:02d}"
        entries.append({"filename": name, "frame": {"x": x, "y": y, "w": w, "h": h}, "rotated": False, "trimmed": False,
                        "spriteSourceSize": {"x": 0, "y": 0, "w": w, "h": h}, "sourceSize": {"w": w, "h": h}, "duration": ms})
    sheet.save(out_png)

    t = {"name": tag, "from": 0, "to": len(frames) - 1, "direction": "forward", "color": "#000000ff"}
    if once:
        t["repeat"] = "1"
    doc = {"frames": entries, "meta": {"app": "gif_to_sheet (Aseprite JSON Array 호환)", "version": "1.3",
                                       "image": os.path.basename(out_png), "format": "RGBA8888", "size": {"w": sw, "h": sh},
                                       "scale": "1", "frameTags": [t], "layers": [], "slices": []}}
    with open(out_json, "w", encoding="utf-8") as fp:
        json.dump(doc, fp, ensure_ascii=False, indent=1)
    print(f"{out_png} ({sw}x{sh}, {len(frames)} frames)")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
