"""Vorschau: pro Outfit Stehen + Schlafen. python tools/outfit_preview.py <sprite.txt> <out.png>"""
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
            h = v[1:]; a = int(h[:2], 16) if len(h) == 8 else 255; h = h[-6:]
            pal[k] = (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)
    else:
        frames[cur].append(l)

names = [n for n in frames if n.endswith("/idle") or n.endswith("/sleep")]
S = 8
img = Image.new("RGBA", (len(names) * (40 * S + 16) + 16, 40 * S + 32), (34, 38, 52, 255))
for i, n in enumerate(names):
    for y, row in enumerate(frames[n]):
        for x, c in enumerate(row):
            if pal[c]:
                img.alpha_composite(Image.new("RGBA", (S, S), pal[c]), (16 + i * (40 * S + 16) + x * S, 16 + y * S))
img.convert("RGB").save(sys.argv[2])
