"""Erzeugt die Skin-Vorlage aus Piris Sprite.

python tools/make_skin_template.py src/Piri.Core/Sprites/piri.txt src/Piri/SkinTemplate
  -> skin-vorlage.png   (160x280, 4x7 Felder à 40x40, Piri als Beispiel zum Übermalen;
                         Zeilen 5-7 sind freiwillig, ein 160x160-Bild mit 4x4 Feldern geht weiter)
  -> skin-leer.png      (160x280, komplett durchsichtig)
  -> skin-anleitung.png (große Ansicht mit Raster und Beschriftung)
"""
import os, sys
from PIL import Image, ImageDraw, ImageFont

FRAMES = ["idle", "idle2", "walk1", "walk2", "blink", "thirsty", "thirsty2", "drink",
          "vibe1", "vibe2", "held", "held2", "look_side", "look_up", "sleep", "sleep2",
          "walk3", "walk4", "yawn", "rub", "stretch", "stretch2", "scratch1", "scratch2",
          "look_back", "lantern1", "lantern2", "sleepy"]
HELP = ["Stehen", "Stehen 2 (Atmen)", "Laufen 1", "Laufen 2", "Blinzeln", "Durst", "Durst 2", "Trinken",
        "Musik 1", "Musik 2", "Hochgehoben", "Hochgehoben 2", "Schaut zur Maus", "Schaut hoch", "Schlafen", "Schlafen 2",
        "Laufen 3", "Laufen 4", "Gähnen", "Augen reiben", "Strecken", "Strecken 2", "Kopf kratzen", "Kopf kratzen 2",
        "Schaut nach hinten", "Laterne", "Laterne 2", "Müde"]
ROWS = len(FRAMES) // 4
CELL = 40

pal, frames, cur = {}, {}, None
for l in open(sys.argv[1]).read().split("\n"):
    if not l or l.startswith("#"):
        continue
    if l.startswith("["):
        cur = l[1:-1]; frames.setdefault(cur, []); continue
    if cur == "palette":
        k, v = l.split(" ", 1)
        if v == "transparent":
            pal[k] = (0, 0, 0, 0)
        else:
            h = v[1:]; a = int(h[:2], 16) if len(h) == 8 else 255; h = h[-6:]
            pal[k] = (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)
    else:
        frames[cur].append(l)

out = sys.argv[2]
os.makedirs(out, exist_ok=True)

sheet = Image.new("RGBA", (CELL * 4, CELL * ROWS), (0, 0, 0, 0))
for i, name in enumerate(FRAMES):
    ox, oy = i % 4 * CELL, i // 4 * CELL
    for y, row in enumerate(frames[f"cap/{name}"]):
        for x, c in enumerate(row):
            sheet.putpixel((ox + x, oy + y), pal[c])
sheet.save(os.path.join(out, "skin-vorlage.png"))
Image.new("RGBA", (CELL * 4, CELL * ROWS), (0, 0, 0, 0)).save(os.path.join(out, "skin-leer.png"))

# Anleitung: 6-fach vergrößert, Raster, Beschriftung, Uhr-Markierung
S, PAD, LABEL = 6, 20, 26
W = CELL * 4 * S + PAD * 2
H = (CELL * S + LABEL) * ROWS + PAD * 2 + 90
guide = Image.new("RGBA", (W, H), (34, 38, 52, 255))
d = ImageDraw.Draw(guide)
try:
    font = ImageFont.truetype("DejaVuSans-Bold.ttf", 15)
    small = ImageFont.truetype("DejaVuSans.ttf", 13)
except OSError:
    font = small = ImageFont.load_default()
d.text((PAD, 8), "Piri Skin-Vorlage: 4 x 7 Felder, je 40 x 40 Pixel (Bild 160 x 280). Figur schaut nach RECHTS.", fill=(230, 220, 250), font=small)
d.text((PAD, 26), "Durchsichtiger Hintergrund. Füße unten im Feld. Gelbes Kreuz = Bauch-Uhr (abschaltbar in skin.json).", fill=(230, 220, 250), font=small)
d.text((PAD, 44), "Felder 17-28 sind freiwillig: ein Bild mit nur 4 x 4 Feldern (160 x 160) geht auch, dann nimmt Piri ähnliche Bilder.", fill=(230, 220, 250), font=small)
big = sheet.resize((CELL * 4 * S, CELL * ROWS * S), Image.NEAREST)
for i, (name, text) in enumerate(zip(FRAMES, HELP)):
    col, row = i % 4, i // 4
    x0 = PAD + col * CELL * S
    y0 = PAD + 70 + row * (CELL * S + LABEL)
    cell = big.crop((col * CELL * S, row * CELL * S, (col + 1) * CELL * S, (row + 1) * CELL * S))
    # Schachbrett = durchsichtig
    for cy in range(0, CELL * S, 12):
        for cx in range(0, CELL * S, 12):
            shade = (52, 56, 72, 255) if (cx // 12 + cy // 12) % 2 else (44, 48, 64, 255)
            d.rectangle([x0 + cx, y0 + cy, x0 + cx + 11, y0 + cy + 11], fill=shade)
    guide.alpha_composite(cell, (x0, y0))
    d.rectangle([x0, y0, x0 + CELL * S - 1, y0 + CELL * S - 1], outline=(127, 255, 224, 255), width=2)
    d.text((x0 + 6, y0 + CELL * S + 4), f"{i + 1}. {text}", fill=(255, 226, 122), font=font)
    if name not in ("sleep", "sleep2"):
        cx, cy = x0 + 20 * S + S // 2, y0 + 32 * S
        d.line([cx - 8, cy, cx + 8, cy], fill=(255, 226, 122), width=2)
        d.line([cx, cy - 8, cx, cy + 8], fill=(255, 226, 122), width=2)
guide.convert("RGB").save(os.path.join(out, "skin-anleitung.png"))
print("ok")
