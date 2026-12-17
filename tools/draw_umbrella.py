"""Zeichnet Piris Regenschirm (Pixelart) für Regenwetter.

python tools/draw_umbrella.py src/Piri/Accessories/umbrella.png [vorschau.png]

Der Schirm wird schräg gehalten. Das untere Ende des Stiels (der "Griffpunkt") liegt im Bild bei
ANCHOR; in der App wird dieser Punkt auf Piris Schwanzspitze bzw. die Hand des Skins gesetzt.
"""
import math
import sys
from PIL import Image

W, H = 52, 40
ANCHOR = (12, 38)              # Griffpunkt im Bild (muss zu UmbrellaAnchor in MainWindow passen)
POLE = (9, -22)               # Stiel: vom Griff bis zur Mitte des Schirmrands
HALF, DOME = 16, 9.5           # halbe Breite und Höhe des Schirms

OUT = (0x12, 0x0E, 0x1C, 255)
PINK = (0xF4, 0x9A, 0xC1, 255)
LIGHT = (0xFF, 0xD1, 0xE6, 255)
SHADE = (0xC0, 0x6A, 0x98, 255)
POLE_C = (0xB0, 0x88, 0x50, 255)
GOLD = (0xFF, 0xE2, 0x7A, 255)

img = Image.new("RGBA", (W, H))
ax, ay = ANCHOR
cx, cy = ax + POLE[0], ay + POLE[1]          # Mitte des Schirmrands
plen = math.hypot(*POLE)
ux, uy = POLE[0] / plen, POLE[1] / plen       # Richtung "nach oben" entlang des Stiels
vx, vy = -uy, ux                              # quer dazu (entlang des Rands)


def local(px, py):
    """Bildpunkt → Schirm-Koordinaten (s quer, t nach oben)."""
    dx, dy = px + 0.5 - cx, py + 0.5 - cy
    return dx * vx + dy * vy, dx * ux + dy * uy


def inside(px, py):
    s, t = local(px, py)
    if t < -0.6 or (s / HALF) ** 2 + (t / DOME) ** 2 > 1:
        return False
    # gewellter Rand: kleine Bögen am unteren Rand ausschneiden
    for k in range(-3, 4):
        sc = k * HALF / 3.5
        if (s - sc) ** 2 + (t + 0.9) ** 2 < 2.2 ** 2 and t < 1.2 and abs(k) < 4:
            return False if (s - sc) ** 2 + (t + 0.9) ** 2 < 1.6 ** 2 else True
    return True


canopy = {(x, y) for x in range(W) for y in range(H) if inside(x, y)}

# Stiel zuerst (liegt hinter dem Schirm), mit kleinem Haken unten
steps = int(plen * 3)
for i in range(steps + 1):
    f = i / steps
    x, y = int(ax + POLE[0] * f), int(ay + POLE[1] * f)
    if (x, y) not in canopy:
        img.putpixel((x, y), POLE_C)
for (x, y) in [(ax - 1, ay), (ax - 2, ay - 1), (ax, ay)]:
    if 0 <= x < W and 0 <= y < H:
        img.putpixel((x, y), POLE_C)

for (x, y) in canopy:
    s, t = local(x, y)
    seg = int(math.floor((math.atan2(t, s) / math.pi) * 6))   # 6 Segmente von rechts nach links
    col = PINK if seg % 2 == 0 else LIGHT
    if t < 1.5:
        col = SHADE
    img.putpixel((x, y), col)

# Umriss
for (x, y) in list(canopy):
    for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
        if 0 <= nx < W and 0 <= ny < H and (nx, ny) not in canopy and img.getpixel((nx, ny))[3] == 0:
            img.putpixel((nx, ny), OUT)

# Spitze oben
tx, ty = cx + ux * (DOME + 2.2), cy + uy * (DOME + 2.2)
for (x, y) in [(int(tx), int(ty)), (int(tx), int(ty) + 1)]:
    img.putpixel((x, y), GOLD)

img.save(sys.argv[1])
print("Griffpunkt", ANCHOR)
if len(sys.argv) > 2:
    big = Image.new("RGBA", (W * 8, H * 8), (40, 44, 60, 255))
    big.alpha_composite(img.resize((W * 8, H * 8), Image.NEAREST))
    big.save(sys.argv[2])
