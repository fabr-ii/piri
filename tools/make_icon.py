"""Baut das App-/Tray-Icon aus Piris Pixelart.

python tools/make_icon.py src/Piri.Core/Sprites/piri.txt src/Piri/piri.ico [vorschau.png]

Große Größen zeigen den ganzen Piri, kleine (16/24/32) nur den Kopf mit Mütze,
damit man im Tray noch was erkennt. Skaliert wird nur mit ganzen Faktoren (scharfe Pixel).
"""
import sys
from PIL import Image

FRAME = "cap/idle"


def load(path):
    pal, frames, cur = {}, {}, None
    for l in open(path).read().split("\n"):
        if not l or l.startswith("#"):
            continue
        if l.startswith("["):
            cur = l[1:-1]; frames.setdefault(cur, []); continue
        if cur == "palette":
            k, v = l.split(" ", 1)
            if v == "transparent":
                pal[k] = (0, 0, 0, 0)
            else:
                h = v[1:]
                a = int(h[:2], 16) if len(h) == 8 else 255
                h = h[-6:]
                pal[k] = (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)
        else:
            frames[cur].append(l)
    rows = frames[FRAME]
    img = Image.new("RGBA", (len(rows[0]), len(rows)))
    for y, row in enumerate(rows):
        for x, c in enumerate(row):
            img.putpixel((x, y), pal[c])
    return img


def fit(src, size):
    """Ganzzahlig hochskalieren und mittig in ein size×size-Bild setzen."""
    w, h = src.size
    k = max(1, size // max(w, h))
    big = src.resize((w * k, h * k), Image.NEAREST)
    if big.width > size or big.height > size:
        big = src.resize((size, size), Image.NEAREST)
    out = Image.new("RGBA", (size, size))
    out.alpha_composite(big, ((size - big.width) // 2, (size - big.height) // 2))
    return out


def square(img, box):
    crop = img.crop(box)
    side = max(crop.size)
    sq = Image.new("RGBA", (side, side))
    sq.alpha_composite(crop, ((side - crop.width) // 2, side - crop.height))
    return sq


def main():
    img = load(sys.argv[1])
    l, t, r, b = img.getbbox()
    body = square(img, (l, t, r, b))
    head_h = int(sys.argv[4]) if len(sys.argv) > 4 else 24
    head = square(img, (l, t, r, t + head_h))
    head = head.crop(head.getbbox())
    head = square(head, (0, 0, head.width, head.height))

    sizes = [16, 24, 32, 48, 64, 128, 256]
    images = [fit(head if s <= 32 else body, s) for s in sizes]
    images[-1].save(sys.argv[2], format="ICO", sizes=[(s, s) for s in sizes],
                    append_images=images[:-1])
    if len(sys.argv) > 3:
        sheet = Image.new("RGBA", (sum(sizes) + 10 * len(sizes) + 10, 276), (40, 44, 60, 255))
        x = 10
        for s, im in zip(sizes, images):
            sheet.alpha_composite(im, (x, 10)); x += s + 10
        sheet.save(sys.argv[3])


main()
