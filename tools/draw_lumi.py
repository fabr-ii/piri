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
    "A": "#E8434F",   # Augen rot
    "a": "#7A1626",   # Augen dunkel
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
            for y in range(13, 26 - (1 if x in (10, 30) else 0)):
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
    # lange, offene Haare hinter dem Rücken (bis zur Hüfte)
    back = {}
    for p in polygon([(11, 14), (29, 14), (31, 31), (28, 33), (24, 32), (20, 33), (16, 32), (12, 33), (9, 31)]):
        back[p] = "h" if p[0] < 14 or p[1] > 30 else "H"
    cv.shape(back, None)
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
    """Lumi schläft bäuchlings auf ihrem aufgeschlagenen Zauberbuch, die Füße wippen in der Luft."""
    cv = Canvas()
    # Zauberbuch: Einband + zwei gewölbte Seiten + Lesezeichen
    cover = {(x, y): "n" for x in range(2, 38) for y in range(34, 38)}
    cv.shape(cover, None)
    pages = {}
    for x in range(3, 37):
        bulge = 1 if x in (3, 36) else 0                 # Seiten wölben sich zur Mitte
        top = 31 + bulge + (1 if x in (19, 20) else 0)   # Falz in der Mitte
        for y in range(top, 35):
            pages[(x, y)] = "T" if y == 34 else ("Q" if y == top else "O")
    cv.shape(pages, None)
    for x in range(6, 17, 2):                            # Textzeilen
        cv.set(x, 33, "h")
    for x in range(23, 34, 2):
        cv.set(x, 33, "h")
    cv.shape({(29, y): "R" for y in range(35, 39)}, None, outline=False)   # rotes Lesezeichen
    # Stab liegt quer hinter dem Buch, Kristall glimmt
    cv.shape(colored(thick_line(22, 29, 38, 27, 0.6), "L"), None)
    cv.shape({p: "G" for p in ellipse(37, 26, 1.6, 1.9)}, None)
    # Beine angewinkelt nach oben, Füße wippen (breath = andere Stellung)
    for fx, lift in ((29, 0), (32, 1 - breath)):        # Füße wippen abwechselnd
        top_y = 23 - lift - (breath if fx == 29 else 0)
        cv.shape(colored(thick_line(fx - 1, 29, fx, top_y + 1, 0.9), "n"), None)
        cv.shape(colored(ellipse(fx + 0.5, top_y, 1.4, 1.0), "l"), None)
    # Körper bäuchlings unter dem Umhang
    cv.shape(ellipse(24, 29, 8, 3.6, cloak), None)
    cv.shape({(x, 32): "T" for x in range(18, 31)}, None, outline=False)
    # lange Haare fallen über den Rücken
    flow = {p: ("h" if p[1] >= 27 else "H") for p in polygon([(18, 22), (24, 24), (29, 27), (27, 29), (22, 28), (18, 27)])}
    cv.shape(flow, None)
    # Arme unter dem Kopf verschränkt
    cv.shape(colored(ellipse(16, 30, 5, 1.6), "N"), None)
    cv.shape({p: "F" for p in ellipse(12, 30, 1.4, 1.1)} | {p: "F" for p in ellipse(19, 30.5, 1.4, 1.1)}, None)
    # Kopf liegt mit der Wange auf den Armen
    cv.shape({p: "F" for p in polygon([(7, 26), (1, 21), (8, 23)])}, None)
    cv.shape(ellipse(14, 25, 7.5, 6, lambda nx, ny: "f" if ny > 0.7 else "F"), None)
    hair = {}
    for p in ellipse(14, 21.5, 8.5, 5.5):
        if p[1] <= 23:
            hair[p] = "j" if (p[1] <= 18 and 11 <= p[0] <= 17) else ("h" if p[0] < 9 else "H")
    for x in range(7, 22):
        for y in range(22, 24 if x % 4 in (0, 1) else 23):
            hair[(x, y)] = "H"
    for x in range(20, 23):
        for y in range(21, 28):
            hair[(x, y)] = "h"
    cv.shape(hair, None)
    cv.shape({(18, 16): "Y", (17, 17): "Y", (18, 17): "Y", (19, 17): "Y", (18, 18): "y"}, None)
    for ex in (11, 17):                                  # geschlossene Augen
        cv.set(ex - 1, 25, "K"); cv.set(ex, 26, "K"); cv.set(ex + 1, 26, "K"); cv.set(ex + 2, 25, "K")
    cv.set(9, 27, "P"); cv.set(18, 27, "P")
    cv.set(13, 28, "R")
    # Schlafblase an der Nase, wird größer/kleiner
    r = 1.2 + breath * 0.8
    bubble = {p: "D" for p in ellipse(5, 28 - breath, r, r)}
    cv.shape(bubble, None, outline=False)
    cv.set(int(5 - r / 2), int(27 - breath), "E")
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
        json.dump({"scale": 3, "showClock": True, "clockX": 20.5, "clockY": 31,
                   "eyes": ["#E8434F", "#7A1626"], "umbrellaX": 8, "umbrellaY": 25}, f, indent=2)
    print("ok")
