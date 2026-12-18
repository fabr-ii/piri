"""Zeichnet den Skin "Funke" – einen eigenen, kleinen, pummeligen Drachen, der fliegt.

python tools/draw_funke.py <ausgabe-ordner>   -> skin.png (160x280, alle 28 Felder) + skin.json ("flying": true)

Funke: mintgrün, pfirsichfarbener Bauch, korallrosa Flügel, kleine Hörner, schläft auf einem Haufen Goldmünzen.
Beim "Laufen" fliegt er (Felder 3, 4, 17, 18 = Flügelschlag oben/Mitte/unten/Mitte).
"""
import json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from draw_piri import Canvas, ellipse, polygon, thick_line, colored, W, H
from PIL import Image

PAL = {
    ".": None,
    "K": "#1C1220",   # Kontur
    "O": "#4FC59A",   # Körper mint
    "o": "#2E8F6E",   # Körper Schatten
    "U": "#8BE8C2",   # Körper Licht
    "B": "#FFD9B3",   # Bauch pfirsich
    "b": "#F0B98C",   # Bauch Streifen
    "V": "#FF8A9A",   # Flügelhaut korallrosa
    "v": "#D9607A",   # Flügelhaut Schatten
    "X": "#9E3F5A",   # Flügelknochen
    "C": "#F3E6C4",   # Hörner / Zähnchen
    "c": "#CDBE98",   # Hörner Schatten
    "S": "#FFF8EC",   # Augen weiß
    "I": "#7B4DB8",   # Iris lila
    "E": "#FFFFFF",   # Glanzpunkt
    "P": "#FF6F8E",   # Bäckchen / Zunge
    "G": "#FFD54A",   # Gold
    "g": "#C9962A",   # Gold Schatten
    "Y": "#FFF3B0",   # Gold Glanz / Flamme hell
    "F": "#FF6A2B",   # Flamme
    "M": "#B8B4C8",   # Rauch
    "D": "#8FD3FF",   # Wasser / Tropfen
    "Q": "#E8F6FF",   # Glas
    "N": "#FFE27A",   # Musiknote
}


def rgba(c):
    if c is None:
        return (0, 0, 0, 0)
    h = c[1:]
    a = int(h[:2], 16) if len(h) == 8 else 255
    h = h[-6:]
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def body_shade(nx, ny):
    if nx > 0.45 and ny < 0.2:
        return "U"
    if ny > 0.55 or nx < -0.65:
        return "o"
    return "O"


# ---------- Flügel ----------
# Nah (links hinten) und fern (rechts hinten). Pose: fold, up, mid, down, spread
NEAR = {
    "fold":   [(14, 24), (7, 19), (5, 23), (7, 28), (12, 30)],
    "up":     [(14, 25), (9, 6), (4, 8), (2, 15), (5, 22), (10, 26)],
    "mid":    [(14, 25), (2, 16), (0, 21), (3, 26), (9, 29)],
    "down":   [(14, 26), (4, 29), (3, 35), (8, 36), (12, 31)],
    "spread": [(14, 24), (5, 8), (0, 11), (0, 19), (4, 24), (10, 27)],
}
FAR = {
    "fold":   [(26, 24), (31, 20), (33, 24), (29, 28)],
    "up":     [(26, 24), (31, 7), (35, 9), (36, 16), (31, 23)],
    "mid":    [(26, 24), (36, 17), (38, 21), (33, 26)],
    "down":   [(26, 25), (35, 29), (35, 34), (30, 30)],
    "spread": [(26, 23), (34, 7), (39, 10), (39, 17), (32, 23)],
}


def wing(cv, pts, far=False):
    cells = {}
    poly = polygon(pts)
    root = pts[0]
    for p in poly:
        cells[p] = "v" if far else ("V" if (p[0] + p[1]) % 5 else "v")
    cv.shape(cells, None)
    # Knochen vom Ansatz zu den Spitzen
    for tip in pts[1:-1]:
        for p in thick_line(root[0], root[1], tip[0], tip[1], 0.5):
            if p in poly:
                cv.set(*p, "X")


def tail(cv, bob=0, sleeping=False):
    if sleeping:
        return
    t = thick_line(14, 34, 8, 36, 1.3) | thick_line(8, 36, 4, 32 + bob, 1.0)
    cv.shape(colored(t, "O"), None)
    tip = polygon([(4, 33 + bob), (1, 29 + bob), (5, 27 + bob), (6, 31 + bob)])   # Pfeilspitze
    cv.shape(colored(tip, "o"), None)


def feet(cv, pose="stand"):
    if pose == "stand":
        spots = ((15, 37, 0), (23, 37, 0))
    elif pose == "tiptoe":
        spots = ((15, 36, 0), (23, 36, 0))
    else:  # fliegen / hochgehoben: Füße baumeln
        spots = ((15, 38, 1), (23, 38, 1))
    for fx, fy, dangle in spots:
        cv.shape(colored(ellipse(fx + 1, fy, 2.2, 1.4 if not dangle else 1.6), "o"), None)
        for cx in (fx, fx + 2):
            cv.set(cx, fy + 1, "C")      # Krallen


def body(cv):
    cv.shape(ellipse(20, 30, 7.5, 6.8, body_shade), None)
    belly = {}
    for p in ellipse(20.5, 31.5, 4.8, 4.6):
        belly[p] = "b" if p[1] % 3 == 0 else "B"
    cv.shape(belly, None, outline=False)


def arms(cv, pose="rest"):
    if pose == "rest":
        cv.shape(colored(ellipse(14, 30, 1.6, 1.4), "o"), None)
        cv.shape(colored(ellipse(26.5, 29.5, 1.6, 1.4), "O"), None)
    elif pose == "flap":
        cv.shape(colored(ellipse(14, 28, 1.6, 1.4), "o"), None)
        cv.shape(colored(ellipse(27, 27.5, 1.6, 1.4), "O"), None)
    elif pose == "hold":   # hält etwas vor dem Bauch (Glas)
        cv.shape(colored(ellipse(18, 29, 1.5, 1.3), "U"), None)
        cv.shape(colored(ellipse(23, 29, 1.5, 1.3), "U"), None)


def head(cv, mood="normal", look=(0, 0), mouth=None):
    # Hörner und Stacheln (hinter dem Kopf)
    cv.shape({p: ("c" if p[0] < 15 else "C") for p in polygon([(14, 12), (11, 4), (17, 10)])}, None)
    cv.shape({p: ("c" if p[0] < 25 else "C") for p in polygon([(24, 10), (27, 3), (28, 11)])}, None)
    cv.shape(colored(polygon([(19, 10), (20, 6), (22, 10)]), "o"), None)
    # Kopf + Schnauze nach rechts
    cv.shape(ellipse(20.5, 17.5, 9.5, 7.6, body_shade), None)
    cv.shape(ellipse(28, 20.5, 4.2, 3.2, lambda nx, ny: "U" if ny < -0.2 else "O"), None)
    cv.set(30, 19, "K"); cv.set(31, 20, "K")      # Nasenlöcher
    cv.set(15, 21, "P"); cv.set(16, 21, "P")      # Bäckchen
    cv.set(23, 22, "P")

    ox, oy = look
    for ex in (17, 24):
        cx = ex + ox
        if mood in ("blink", "squeeze"):
            for dx, dy in ((-2, 17), (-1, 18), (0, 18), (1, 18), (2, 17)) if mood == "squeeze" else ((-1, 18), (0, 18), (1, 18)):
                cv.set(cx + dx, dy, "K")
        elif mood == "happy":
            for dx, dy in ((-2, 18), (-1, 17), (0, 16), (1, 17), (2, 18)):
                cv.set(cx + dx, dy, "K")
        elif mood in ("sleepy", "thirsty"):
            cv.shape({p: ("I" if p[1] >= 18 else "S") for p in ellipse(cx, 17.8, 2.2, 1.6)}, None)
            cv.set(cx + 1, 18, "K")
            for x in range(cx - 2, cx + 3):
                cv.set(x, 16, "K")          # schweres Lid
        elif mood == "rub" and ex == 17:
            pass                             # Pfote vor dem Auge
        elif mood == "rub":
            for dx, dy in ((-2, 17), (-1, 18), (0, 18), (1, 18), (2, 17)):
                cv.set(cx + dx, dy, "K")
        else:
            ry = 3.2 if mood == "held" else 2.7
            cv.shape({p: "S" for p in ellipse(cx, 17 + oy, 2.3, ry)}, None)
            cv.shape({p: "I" for p in ellipse(cx + 0.6 * (1 if ox >= 0 else -1), 17.6 + oy, 1.3, ry - 0.9)}, None, outline=False)
            cv.set(cx + (1 if ox >= 0 else 0), int(18 + oy), "K")    # Pupille
            cv.set(cx - 1 + (1 if ox > 0 else 0), int(16 + oy), "E")   # Glanz

    if mouth == "smile":
        for p in ((25, 23), (26, 23), (27, 22)):
            cv.set(*p, "K")
        cv.set(26, 24, "C")                 # Zähnchen
    elif mouth == "open":
        cv.shape({p: ("P" if p[1] >= 23 else "K") for p in ellipse(26.5, 22.5, 2.2, 1.8)}, None, outline=False)
        cv.set(25, 21, "C"); cv.set(28, 21, "C")
    elif mouth == "small":
        cv.shape({(26, 22): "K", (27, 22): "K", (26, 23): "P"}, None, outline=False)
    elif mouth == "tongue":
        cv.shape({(26, 23): "K", (27, 23): "K", (27, 24): "P", (28, 24): "P", (28, 25): "P"}, None, outline=False)
    elif mouth == "o":
        cv.shape({(26, 22): "K", (27, 22): "K", (26, 23): "K", (27, 23): "K"}, None, outline=False)


def smoke(cv, x, y, big=False):
    cv.shape({p: "M" for p in ellipse(x, y, 1.4 if not big else 2, 1.2 if not big else 1.8)}, None, outline=False)
    if big:
        cv.shape({p: "M" for p in ellipse(x + 2.5, y - 2, 1.2, 1.1)}, None, outline=False)


def flame(cv, size):
    """Kleine Flamme aus der Schnauze (spielt damit statt mit einer Laterne)."""
    x0 = 32
    pts = {}
    for p in ellipse(x0 + size, 20.5, 1.5 + size, 1.3 + size * 0.5):
        nx = (p[0] - x0) / (2 + size * 2)
        pts[p] = "Y" if nx < 0.35 else "F"
    cv.shape(pts, None, outline=False)


def note(cv, ny):
    cells = {(35, ny + y): "N" for y in range(5)} | {(36, ny): "N", (37, ny + 1): "N"} | \
            {(33, ny + 4): "N", (34, ny + 4): "N", (33, ny + 5): "N", (34, ny + 5): "N"}
    cv.shape(cells, None)


def draw(mood="normal", wings="fold", feet_pose="stand", arm="rest", look=(0, 0), mouth="smile", tail_bob=0,
         extra=None):
    cv = Canvas()
    wing(cv, FAR[wings], far=True)
    tail(cv, tail_bob)
    wing(cv, NEAR[wings])
    feet(cv, feet_pose)
    body(cv)
    if arm != "hold":
        arms(cv, arm)
    head(cv, mood, look, mouth)
    if arm == "rub":
        cv.shape(colored(thick_line(14, 29, 16, 20, 1.1), "U"), None)
        cv.shape(colored(ellipse(17, 18, 2.2, 1.9), "U"), None)
    if arm in ("scratch1", "scratch2"):
        y = 10 if arm == "scratch1" else 12
        cv.shape(colored(thick_line(14, 29, 12, y + 2, 1.1), "U"), None)
        cv.shape(colored(ellipse(12, y, 1.8, 1.6), "U"), None)
    if extra:
        extra(cv)
    return cv


def drink_glass(cv):
    hx, hy = 23, 27
    glass = {}
    for y in range(hy - 6, hy + 1):
        glass[(hx - 2, y)] = "Q"
        glass[(hx + 2, y)] = "Q"
        for x in range(hx - 1, hx + 2):
            glass[(x, y)] = "D" if y >= hy - 4 else "Q"
    for x in range(hx - 2, hx + 3):
        glass[(x, hy + 1)] = "Q"
    cv.shape(glass, None)
    arms(cv, "hold")


def thirsty_extras(cv):
    cv.shape({(32, 11): "D", (32, 12): "D", (31, 12): "D", (33, 12): "D", (32, 13): "D"}, None)


def draw_sleeping(breath=0):
    cv = Canvas()
    # Goldhaufen
    pile = {}
    for p in ellipse(20, 36, 17, 3.8):
        x, y = p
        pile[p] = "Y" if (x * 7 + y * 3) % 11 == 0 else ("g" if y >= 38 or (x + y) % 4 == 0 else "G")
    cv.shape(pile, None)
    for x, y in ((8, 33), (29, 33), (17, 32), (34, 35)):
        cv.shape({p: "G" for p in ellipse(x, y, 1.4, 1.0)}, None)
        cv.set(x, y, "Y")
    # Schwanz um den Körper gerollt
    cv.shape(colored(thick_line(30, 32, 35, 30, 1.2) | thick_line(35, 30, 36, 26, 1.0), "O"), None)
    cv.shape(colored(polygon([(35, 26), (37, 22), (38, 26), (36, 27)]), "o"), None)
    # Körper zusammengerollt
    cv.shape(ellipse(24, 29 - breath, 8.5, 4.6 + breath, body_shade), None)
    # Flügel als Decke darüber
    cv.shape({p: ("v" if (p[0] + p[1]) % 5 == 0 else "V") for p in polygon([(17, 27), (24, 22 - breath), (32, 24 - breath), (30, 28), (21, 29)])}, None)
    for p in thick_line(17, 27, 24, 22 - breath, 0.5) | thick_line(17, 27, 32, 24 - breath, 0.5):
        cv.set(*p, "X")
    # Kopf liegt vorne auf dem Gold
    cv.shape({p: ("c" if p[0] < 9 else "C") for p in polygon([(9, 23), (4, 18), (11, 21)])}, None)
    cv.shape({p: "C" for p in polygon([(15, 22), (17, 17), (18, 22)])}, None)
    cv.shape(ellipse(12, 27, 7, 5, body_shade), None)
    cv.shape(ellipse(5.5, 29, 3.2, 2.4, lambda nx, ny: "U" if ny < -0.2 else "O"), None)
    cv.set(3, 28, "K")
    for ex in (10, 15):                           # geschlossene Augen
        cv.set(ex - 1, 26, "K"); cv.set(ex, 27, "K"); cv.set(ex + 1, 26, "K")
    cv.set(12, 29, "P")
    # Rauchkringel aus der Nase
    smoke(cv, 2 - breath, 24 - breath * 2, big=bool(breath))
    return cv


FRAMES = {
    "idle": draw(),
    "idle2": draw(tail_bob=1, wings="fold"),
    "walk1": draw(wings="up", feet_pose="fly", arm="flap", tail_bob=1),
    "walk2": draw(wings="mid", feet_pose="fly", arm="flap"),
    "blink": draw(mood="blink"),
    "thirsty": draw(mood="thirsty", mouth="tongue", extra=thirsty_extras),
    "thirsty2": draw(mood="thirsty", mouth="tongue", tail_bob=1, extra=thirsty_extras),
    "drink": draw(mood="happy", arm="hold", mouth="small", extra=drink_glass),
    "vibe1": draw(mood="happy", tail_bob=1, extra=lambda cv: note(cv, 2)),
    "vibe2": draw(mood="happy", wings="mid", extra=lambda cv: note(cv, 4)),
    "held": draw(mood="held", wings="up", feet_pose="fly", arm="flap", mouth="o"),
    "held2": draw(mood="held", wings="down", feet_pose="fly", arm="flap", mouth="o", tail_bob=1),
    "look_side": draw(look=(1, 0)),
    "look_up": draw(look=(1, -1)),
    "sleep": draw_sleeping(0),
    "sleep2": draw_sleeping(1),
    "walk3": draw(wings="down", feet_pose="fly", arm="flap", tail_bob=-1),
    "walk4": draw(wings="mid", feet_pose="fly", arm="flap"),
    "yawn": draw(mood="squeeze", mouth="open", extra=lambda cv: smoke(cv, 33, 18)),
    "rub": draw(mood="rub", arm="rub", mouth="small"),
    "stretch": draw(mood="squeeze", wings="spread", mouth="small"),
    "stretch2": draw(mood="squeeze", wings="spread", feet_pose="tiptoe", mouth="open", tail_bob=-2),
    "scratch1": draw(mood="happy", arm="scratch1"),
    "scratch2": draw(mood="happy", arm="scratch2", tail_bob=1),
    "look_back": draw(look=(-1, 0)),
    "lantern1": draw(look=(1, 0), mouth="o", extra=lambda cv: flame(cv, 0)),
    "lantern2": draw(mood="happy", mouth="o", extra=lambda cv: flame(cv, 1)),
    "sleepy": draw(mood="sleepy", mouth="small", tail_bob=1),
}

ORDER = ["idle", "idle2", "walk1", "walk2", "blink", "thirsty", "thirsty2", "drink",
         "vibe1", "vibe2", "held", "held2", "look_side", "look_up", "sleep", "sleep2",
         "walk3", "walk4", "yawn", "rub", "stretch", "stretch2", "scratch1", "scratch2",
         "look_back", "lantern1", "lantern2", "sleepy"]

if __name__ == "__main__":
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    img = Image.new("RGBA", (W * 4, H * 7), (0, 0, 0, 0))
    for i, name in enumerate(ORDER):
        ox, oy = i % 4 * W, i // 4 * H
        for y, row in enumerate(FRAMES[name].rows()):
            for x, c in enumerate(row):
                img.putpixel((ox + x, oy + y), rgba(PAL[c]))
    img.save(os.path.join(out, "skin.png"))
    with open(os.path.join(out, "skin.json"), "w") as f:
        json.dump({"scale": 3, "showClock": True, "clockX": 20.5, "clockY": 31.5,
                   "eyes": ["#FFF8EC", "#7B4DB8"], "umbrellaX": 5, "umbrellaY": 30, "flying": True}, f, indent=2)
    print("ok")
