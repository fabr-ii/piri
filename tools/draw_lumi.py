"""Zeichnet den Skin "Lumi" – eine eigene, verschlafene Elfen-Magierin.

python tools/draw_lumi.py <ausgabe-ordner>   -> skin.png (160x160) + skin.json
"""
import json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from draw_piri import Canvas, ellipse, polygon, thick_line, colored, W, H
from PIL import Image

PAL = {
    ".": None,
    "K": "#1A1428",   # Kontur
    "F": "#F6DCCB",   # Haut
    "f": "#E2BBA6",   # Haut Schatten
    "H": "#F2F0F7",   # Haare weiß
    "h": "#C9C4D9",   # Haare Schatten (leicht lila)
    "j": "#FFFFFF",   # Haare Glanz
    "N": "#2B3570",   # Umhang nachtblau
    "n": "#1C2350",   # Umhang Schatten
    "M": "#4859A8",   # Umhang Licht
    "T": "#B9C6E8",   # Silbersaum
    "A": "#F2A541",   # Augen bernstein
    "a": "#8A4B12",   # Augen dunkel
    "E": "#FFFFFF",   # Glanzpunkt
    "P": "#F4B6A0",   # Kissen / Wangen
    "p": "#D98E78",   # Kissen Schatten
    "Q": "#FFD8C8",   # Kissen Licht
    "R": "#E5707E",   # Mund / Zunge
    "Y": "#FFE27A",   # Stern / Note
    "y": "#D9A93A",   # Stern Schatten
    "L": "#8A5A35",   # Holz
    "l": "#5E3B22",   # Holz dunkel / Stiefel
    "G": "#4FB4FF",   # Kristall blau
    "c": "#B8E4FF",   # Kristall Glanz
    "g": "#554FB4FF", # Kristall-Leuchten
    "D": "#8FD3FF",   # Wasser / Tropfen
    "O": "#E8F6FF",   # Glas
}


def rgba(c):
    if c is None:
        return (0, 0, 0, 0)
    h = c[1:]
    a = int(h[:2], 16) if len(h) == 8 else 255
    h = h[-6:]
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def cloak(nx, ny):
    if nx > 0.5:
        return "M"
    if nx < -0.55 or ny > 0.7:
        return "n"
    return "N"


def eyes(cv, mood, ox=0, oy=0):
    for ex in (16.5, 23.5):
        cx = int(ex) + ox
        if mood in ("blink", "sleep"):
            for x in range(cx - 1, cx + 2):
                cv.set(x, 20, "K")
        elif mood in ("vibe", "drink"):
            for dx, dy in ((-1, 20), (0, 19), (1, 20)):
                cv.set(cx + dx, dy, "K")
        elif mood == "thirsty":
            cv.shape({p: ("a" if p[1] >= 20 else "A") for p in ellipse(ex + ox, 20, 1.6, 1.4)}, None, outline=False)
            for x in range(cx - 2, cx + 2):
                cv.set(x, 19, "K")
        else:
            ry = 2.4 if mood == "held" else 1.9
            eye = ellipse(ex + ox, 19.5 + oy, 1.2, ry, lambda nx, ny: "a" if ny < -0.2 else "A")
            cv.shape(eye, None, outline=False)
            for x in range(cx - 1, cx + 2):          # Wimpernlinie
                cv.set(x + ox, int(17 + oy), "K")
            cv.set(cx + ox, int(19 + oy), "E")       # Glanzpunkt


def hair_and_head(cv, mood, look=(0, 0)):
    # Ohren (spitz, waagerecht)
    cv.shape({p: "F" for p in polygon([(12, 20), (4, 15), (12, 17)])}, None)
    cv.shape({p: "F" for p in polygon([(28, 20), (36, 15), (28, 17)])}, None)
    # Kopf
    cv.shape(ellipse(20, 18, 8.5, 7.5, lambda nx, ny: "f" if ny > 0.75 else "F"), None)
    # Haare: Kappe + Pony + kurze Seitensträhnen (Bob)
    hair = {}
    for p in ellipse(20, 13.5, 10, 7.5):
        if p[1] <= 15:
            hair[p] = "j" if (p[1] <= 10 and 14 <= p[0] <= 22) else ("h" if p[0] <= 13 or p[1] >= 15 else "H")
    for x in range(12, 29):                      # Pony mit Zacken
        depth = 16 if x % 4 in (0, 1) else 15
        for y in range(14, depth + 1):
            hair[(x, y)] = "H"
    for side in (range(10, 13), range(28, 31)):   # Seitensträhnen bis zum Kinn
        for x in side:
            for y in range(13, 23 - (1 if x in (10, 30) else 0)):
                hair[(x, y)] = "h" if x < 20 else "H"
    cv.shape(hair, None)
    # Sternspange
    star = {(26, 9): "Y", (25, 10): "Y", (26, 10): "Y", (27, 10): "Y", (26, 11): "y", (24, 10): "y", (28, 10): "y"}
    cv.shape(star, None)
    eyes(cv, mood, *look)
    if mood not in ("sleep",):
        cv.set(14, 21, "P"); cv.set(15, 21, "P"); cv.set(25, 21, "P"); cv.set(26, 21, "P")   # Wangen
    if mood == "held":
        cv.shape({(20, 22): "R", (20, 23): "R"}, None, outline=False)
    elif mood == "thirsty":
        cv.shape({(20, 22): "R", (20, 23): "R", (21, 23): "R"}, None, outline=False)
    elif mood != "sleep":
        cv.set(20, 22, "R")


def staff(cv, x, top, bottom, glow=True):
    if glow:
        for (px, py) in ellipse(x, top - 1, 4.5, 4.5):
            if cv.get(px, py) == ".":
                cv.set(px, py, "g")
    cv.shape(colored(thick_line(x, top + 1, x, bottom, 0.6), "L"), None)
    gem = {p: "G" for p in ellipse(x, top - 1, 2.0, 2.4)}
    gem[(x - 1, top - 2)] = "c"
    cv.shape(gem, None)
    # kleine Holzgabel um den Stein
    cv.shape({(x - 2, top + 1): "L", (x + 2, top + 1): "L"}, None)


def draw_standing(mood="normal", legs=0, staff_dx=0, look=(0, 0), note=None):
    cv = Canvas()
    # Stab hinter dem Körper
    if mood != "drink":
        staff(cv, 31 + staff_dx, 13, 37)
    # Stiefel
    if mood == "held":
        for fx in (17, 23):
            cv.shape(colored(thick_line(fx, 34, fx + (-1 if fx < 20 else 1), 38, 0.9), "l"), None)
    else:
        off = {0: (0, 0), 1: (-1, 1), 2: (1, -1)}[legs]
        cv.shape(colored(ellipse(17 + off[0], 37 - (1 if legs == 1 else 0), 2, 1.3), "l"), None)
        cv.shape(colored(ellipse(23 + off[1], 37 - (1 if legs == 2 else 0), 2, 1.3), "l"), None)
    # Umhang (Glockenform) + Mondschließe
    body = {}
    for p in polygon([(15, 24), (25, 24), (29, 36), (11, 36)]):
        body[p] = "M" if p[0] >= 25 else ("n" if p[0] <= 14 or p[1] >= 35 else "N")
    for x in range(11, 30):
        if (x, 35) in body:
            body[(x, 35)] = "T"
    cv.shape(body, None)
    cv.shape({(20, 25): "Y", (21, 25): "Y", (20, 26): "y"}, None, outline=False)
    # hinterer Arm
    cv.shape(colored(thick_line(15, 26, 13, 30, 1.0), "n"), None)
    cv.shape(colored(ellipse(13, 31, 1.2, 1.1), "F"), None)
    # Kopf + Haare
    hair_and_head(cv, mood, look)
    # vorderer Arm hält Stab (bzw. Glas)
    hx = 30 + staff_dx
    cv.shape(colored(thick_line(25, 26, hx - 1, 28, 1.2), "N"), None)
    if mood == "drink":
        glass = {}
        for y in range(21, 28):
            glass[(hx - 2, y)] = "O"; glass[(hx + 1, y)] = "O"
            for x in range(hx - 1, hx + 1):
                glass[(x, y)] = "D" if y >= 23 else "O"
        cv.shape(glass, None)
    cv.shape(colored(ellipse(hx, 28, 1.4, 1.3), "F"), None)
    if mood == "thirsty":
        cv.shape({(29, 12): "D", (29, 13): "D", (28, 13): "D", (30, 13): "D", (29, 14): "D"}, None)
    if note is not None:
        ny = note
        cv.shape({(35, ny + y): "Y" for y in range(5)} | {(36, ny): "Y", (37, ny + 1): "Y"} |
                 {(33, ny + 4): "Y", (34, ny + 4): "Y", (33, ny + 5): "Y", (34, ny + 5): "Y"}, None)
    return cv


def draw_sleeping(breath=0):
    cv = Canvas()
    pillow = {p: ("Q" if p[1] <= 32 else ("p" if p[1] >= 37 else "P")) for p in ellipse(19, 35, 15, 4.2)}
    cv.shape(pillow, None)
    # Stab liegt hinter dem Kissen
    cv.shape(colored(thick_line(24, 31, 38, 31, 0.6), "L"), None)
    cv.shape({p: "G" for p in ellipse(37, 29, 1.8, 2.0)}, None)
    # Körper unter dem Umhang
    cv.shape(ellipse(25, 30 - breath, 8, 4.5 + breath, cloak), None)
    # Kopf auf dem Kissen
    cv.shape({p: "F" for p in polygon([(5, 28), (0, 24), (6, 25)])}, None)
    cv.shape(ellipse(13, 26, 8, 6.5, lambda nx, ny: "f" if ny > 0.7 else "F"), None)
    hair = {}
    for p in ellipse(13, 22.5, 9, 5.5):
        if p[1] <= 24:
            hair[p] = "h" if p[0] < 10 else "H"
    for x in range(5, 22):
        for y in range(23, 25 if x % 4 in (0, 1) else 24):
            hair[(x, y)] = "H"
    for x in range(19, 23):
        for y in range(22, 30):
            hair[(x, y)] = "H"
    cv.shape(hair, None)
    cv.shape({(17, 18): "Y", (16, 19): "Y", (17, 19): "Y", (18, 19): "Y", (17, 20): "y"}, None)
    for ex in (9, 15):
        for x in range(ex - 1, ex + 2):
            cv.set(x, 27, "K")
    cv.set(8, 29, "P"); cv.set(16, 29, "P")
    return cv


FRAMES = [
    draw_standing(), draw_standing(staff_dx=0, legs=0), draw_standing(legs=1, staff_dx=1), draw_standing(legs=2),
    draw_standing("blink"), draw_standing("thirsty"), draw_standing("thirsty", staff_dx=1), draw_standing("drink"),
    draw_standing("vibe", legs=1, note=2), draw_standing("vibe", legs=2, note=4), draw_standing("held", staff_dx=1), draw_standing("held"),
    draw_standing(look=(1, 0)), draw_standing(look=(1, -1)), draw_sleeping(0), draw_sleeping(1),
]
# "Stehen 2": Atmen = Haarspange glitzert (kleiner Unterschied)
FRAMES[1].set(26, 8, "E")

if __name__ == "__main__":
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    img = Image.new("RGBA", (W * 4, H * 4), (0, 0, 0, 0))
    for i, cv in enumerate(FRAMES):
        ox, oy = i % 4 * W, i // 4 * H
        for y, row in enumerate(cv.rows()):
            for x, c in enumerate(row):
                img.putpixel((ox + x, oy + y), rgba(PAL[c]))
    img.save(os.path.join(out, "skin.png"))
    with open(os.path.join(out, "skin.json"), "w") as f:
        json.dump({"scale": 3, "showClock": True, "clockX": 20.5, "clockY": 31}, f, indent=2)
    print("ok")
