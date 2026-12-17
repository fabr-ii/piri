"""Erzeugt ein Vorschaubild aller Frames: python tools/sprite_preview.py <sprite.txt> <out.png>"""
import sys
from PIL import Image

pal, frames, cur = {}, {}, None
for l in open(sys.argv[1]).read().split("\n"):
    if not l or l.startswith("#"):
        continue
    if l.startswith("["):
        cur = l[1:-1]; frames.setdefault(cur, []); continue
    if cur == "palette":
        k, v = l.split(" ", 1)
        if v == "transparent":
            pal[k] = None
        else:
            h = v[1:]
            a = int(h[:2], 16) if len(h) == 8 else 255
            h = h[-6:]
            pal[k] = (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)
    else:
        frames[cur].append(l)

S = 8
names = [n for n in frames if n != "palette"]
fw, fh = len(frames[names[0]][0]), len(frames[names[0]])
img = Image.new("RGBA", (len(names) * (fw * S + 16) + 16, fh * S + 32), (34, 38, 52, 255))
for i, n in enumerate(names):
    for y, row in enumerate(frames[n]):
        for x, c in enumerate(row):
            if pal[c]:
                x0, y0 = 16 + i * (fw * S + 16) + x * S, 16 + y * S
                tile = Image.new("RGBA", (S, S), pal[c])
                img.alpha_composite(tile, (x0, y0))
img.convert("RGB").save(sys.argv[2])
