"""Zeichnet Piris Pixelart und schreibt sie als Text-Sprite (src/Piri.Core/Sprites/piri.txt).

Aufruf: python tools/draw_piri.py src/Piri.Core/Sprites/piri.txt
Jede Form bekommt automatisch eine dunkle Kontur; spätere Formen liegen über früheren.
"""
import math, sys

W, H = 40, 40
PAL = {
    ".": "transparent",
    "K": "#120E1C",   # Kontur
    "B": "#2B2442",   # Fell
    "b": "#1E1930",   # Fell Schatten
    "m": "#4A3F6B",   # Fell Licht (von der Laterne)
    "d": "#352C52",   # Bauch-Display
    "E": "#D8FFF5",   # Augen
    "e": "#7FFFE0",   # Augen-Glühen
    "C": "#2F8C8A",   # Mütze
    "c": "#1F6664",   # Mütze Schatten
    "h": "#55B8B2",   # Mütze Licht
    "W": "#F3E6C4",   # Mützenrand
    "w": "#CDBE98",   # Mützenrand Schatten
    "Y": "#FFE27A",   # Mond / Flamme
    "y": "#E0B84A",   # Mond Schatten
    "L": "#7A6440",   # Laterne Metall
    "G": "#FFF3B0",   # Laternenglas
    "g": "#40FFE27A", # Lichtschein (durchscheinend)
    "P": "#9C8BD6",   # Kissen
    "p": "#7464B0",   # Kissen Schatten
    "Q": "#C9BDF2",   # Kissen Licht
    "T": "#F49AC1",   # Zunge
    "D": "#8FD3FF",   # Wasser / Schweißtropfen
    "O": "#E8F6FF",   # Glas
    "R": "#D94A4A",   # Rot (Weihnachtsmütze)
    "r": "#A83232",   # Rot Schatten
    "S": "#F7F4EE",   # Weiß (Bommel, Fellrand)
    "s": "#C9C3B8",   # Weiß Schatten
    "Z": "#F2C14E",   # Gold (Krone)
    "z": "#B8892A",   # Gold Schatten
    "k": "#3A3A4C",   # Kopfhörer-Bügel
}

OUTFIT = "cap"   # wird unten für jedes Outfit gesetzt


class Canvas:
    def __init__(self):
        self.px = [["."] * W for _ in range(H)]

    def get(self, x, y):
        return self.px[y][x] if 0 <= x < W and 0 <= y < H else None

    def set(self, x, y, c):
        if 0 <= x < W and 0 <= y < H:
            self.px[y][x] = c

    def shape(self, cells, color, outline=True):
        """cells: dict (x,y)->Farbe oder set von (x,y)."""
        if not isinstance(cells, dict):
            cells = {p: color for p in cells}
        if outline:
            for (x, y) in cells:
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    n = (x + dx, y + dy)
                    if n not in cells:
                        self.set(*n, "K")
        for (x, y), c in cells.items():
            self.set(x, y, c)

    def rows(self):
        return ["".join(r) for r in self.px]


def ellipse(cx, cy, rx, ry, shade=None):
    """Gefüllte Ellipse; shade(nx, ny) -> Farbe oder None (nx, ny in -1..1)."""
    out = {}
    for y in range(math.floor(cy - ry), math.ceil(cy + ry) + 1):
        for x in range(math.floor(cx - rx), math.ceil(cx + rx) + 1):
            nx, ny = (x - cx) / rx, (y - cy) / ry
            if nx * nx + ny * ny <= 1.0:
                out[(x, y)] = shade(nx, ny) if shade else None
    return out


def polygon(pts):
    out = set()
    ys = [p[1] for p in pts]
    for y in range(min(ys), max(ys) + 1):
        xs = []
        for i in range(len(pts)):
            (x1, y1), (x2, y2) = pts[i], pts[(i + 1) % len(pts)]
            if (y1 <= y + 0.5 < y2) or (y2 <= y + 0.5 < y1):
                xs.append(x1 + (y + 0.5 - y1) * (x2 - x1) / (y2 - y1))
        xs.sort()
        for a, b in zip(xs[::2], xs[1::2]):
            for x in range(math.ceil(a - 0.5), math.floor(b - 0.5) + 1):
                out.add((x, y))
    return out


def thick_line(x1, y1, x2, y2, r=1.0):
    out = set()
    steps = int(max(abs(x2 - x1), abs(y2 - y1)) * 3) + 1
    for i in range(steps + 1):
        t = i / steps
        px, py = x1 + (x2 - x1) * t, y1 + (y2 - y1) * t
        for y in range(math.floor(py - r), math.ceil(py + r) + 1):
            for x in range(math.floor(px - r), math.ceil(px + r) + 1):
                if (x - px) ** 2 + (y - py) ** 2 <= r * r:
                    out.add((x, y))
    return out


def fur(nx, ny):
    if nx > 0.45 and ny < 0.4:
        return "m"          # Licht von der Laterne (rechts)
    if ny > 0.55 or nx < -0.7:
        return "b"
    return "B"


def colored(cells, c):
    return {p: c for p in cells}


def draw_standing(legs=0, blink=False, lantern_swing=0, bob_tail=0, mood="normal", hat_bob=0, lantern_at=None, arm=None):
    """legs: 0 stehen, 1/2 Schritt (ein Fuß hoch), 3/4 Durchschwingen (ein Fuß weit hoch).
    lantern_at: (x, y) der Hand mit Laterne (sonst normal). arm: Pose der freien Pfote (rub/scratch1/scratch2/stretch)."""
    cv = Canvas()
    # Schwanz (hinter allem)
    tail = thick_line(14, 34, 7, 33, 1.0) | thick_line(7, 33, 4, 27 + bob_tail, 1.0)
    cv.shape(colored(tail, "B"), None)
    cv.shape(colored(ellipse(4, 25 + bob_tail, 1.7, 2.3), "b"), None)

    # Beine / Füße
    if mood == "held":
        # Beine baumeln nach unten und leicht auseinander
        for fx in (13, 25):
            cv.shape(colored(thick_line(fx + (2 if fx < 20 else -2), 34, fx, 37, 1.0), "B"), None)
            cv.shape(colored(ellipse(fx, 38, 1.8, 1.2), "B"), None)
    else:
        feet = {0: ((15, 0), (22, 0)), 1: ((14, 1), (23, 0)), 2: ((16, 0), (21, 1)),
                3: ((15, 2), (22, 0)), 4: ((15, 0), (22, 2)), 5: ((15, 1), (22, 1))}[legs]
        for fx, lift in feet:
            cv.shape(colored(ellipse(fx + 1, 37 - lift, 2.2, 1.4), "B"), None)

    # Hinterer Arm (links, kleine Pfote am Bauch)
    if arm is None:
        cv.shape(colored(thick_line(13, 27, 14, 31, 1.2), "b"), None)

    # Körper
    cv.shape(ellipse(20, 30, 7.5, 7, fur), None)
    # Bauch-Display (hier steht später die Uhrzeit)
    cv.shape(colored(ellipse(20, 31.5, 6, 3.4), "d"), None, outline=False)

    # Kopf
    cv.shape(ellipse(20, 19, 10.5, 8, fur), None)
    # Ohren (spitz, zur Seite)
    cv.shape(colored(polygon([(10, 21), (1, 15), (11, 15)]), "B") | colored(polygon([(4, 16), (10, 16), (9, 19)]), "b"), None)
    cv.shape(colored(polygon([(30, 21), (39, 15), (29, 15)]), "B") | colored(polygon([(36, 16), (30, 16), (31, 19)]), "m"), None)

    # Augen
    for ex in (15.5, 24.5):
        if mood in ("yawn", "stretch") or (mood == "rub" and ex > 20):
            # fest zugekniffen
            cx = int(ex)
            for dx, dy in ((-2, 19), (-1, 20), (0, 20), (1, 20), (2, 19)):
                cv.set(cx + dx, dy, "e")
        elif mood == "rub":
            pass   # Auge ist hinter der Pfote
        elif mood in ("drink", "vibe1", "vibe2", "scratch"):
            # fröhliche Augen ^ ^
            cx = int(ex)
            for dx, dy in ((-2, 21), (-1, 20), (0, 19), (1, 20), (2, 21)):
                cv.set(cx + dx, dy, "e")
        elif mood in ("thirsty", "sleepy"):
            # müde, halb geschlossene Augen
            eye = ellipse(ex, 20.5, 2.6, 2.0, lambda nx, ny: "e" if ny > 0.3 else "E")
            cv.shape(eye, None, outline=False)
            for x in range(int(ex) - 2, int(ex) + 3):
                cv.set(x, 19, "K")
        elif blink:
            for x in range(int(ex) - 2, int(ex) + 3):
                cv.set(x, 20, "e")
        elif mood == "held":
            # große, überraschte Augen
            eye = ellipse(ex, 19.5, 3.0, 3.6, lambda nx, ny: "e" if ny > 0.6 else "E")
            cv.shape(eye, None, outline=False)
        else:
            # look_up: Augen nach oben-vorne, look_side: nur nach vorne
            ox = 1 if mood in ("look_up", "look_side", "lantern") else (-1 if mood == "look_back" else 0)
            oy = -1 if mood == "look_up" else 0
            eye = ellipse(ex + ox, 19.5 + oy, 2.6, 3.2, lambda nx, ny: "e" if ny > 0.55 else "E")
            cv.shape(eye, None, outline=False)

    if mood == "held":
        cv.shape({(20, 24): "K", (21, 24): "K", (20, 25): "T", (21, 25): "T"}, None)   # kleiner "Oh!"-Mund
    if mood in ("yawn", "stretch"):
        if mood == "yawn":
            mouth = ellipse(20.5, 24.3, 2.4, 2.6, lambda nx, ny: "T" if ny > -0.45 and abs(nx) < 0.8 else "K")
        else:
            mouth = {(20, 24): "K", (21, 24): "K", (20, 25): "T", (21, 25): "T"}
        cv.shape(mouth, None, outline=False)
    if mood == "sleepy":
        cv.set(20, 24, "K"); cv.set(21, 24, "K")
    if mood == "thirsty":
        cv.shape({(20, 24): "T", (20, 25): "T", (21, 25): "T"}, None)          # Zunge raus
        cv.shape({(30, 9): "D", (30, 10): "D", (29, 10): "D", (31, 10): "D", (30, 11): "D"}, None)  # Schweißtropfen
    if mood in ("vibe1", "vibe2"):
        ny = 2 if mood == "vibe1" else 4                                      # Musiknote hüpft
        note = {(34, ny + y): "Y" for y in range(5)} | {(35, ny): "Y", (36, ny + 1): "Y"} | {(32, ny + 4): "Y", (33, ny + 4): "Y", (33, ny + 5): "Y", (32, ny + 5): "Y"}
        cv.shape(note, None)

    draw_hat_standing(cv, OUTFIT, hat_bob)

    # Freie Pfote (links), wenn sie etwas tut
    if arm == "rub":
        cv.shape(colored(thick_line(12, 28, 14, 22, 1.2), "m"), None)
        cv.shape(colored(ellipse(15.5, 20.5, 2.2, 2.0), "m"), None)          # reibt sich das Auge
    elif arm in ("scratch1", "scratch2"):
        py = 14 if arm == "scratch1" else 16
        cv.shape(colored(thick_line(12, 28, 9, py + 2, 1.2), "m"), None)
        cv.shape(colored(ellipse(9.5, py, 1.9, 1.7), "m"), None)            # kratzt sich unter der Mütze
    elif arm == "stretch":
        cv.shape(colored(thick_line(13, 27, 7, 24, 1.2), "m"), None)
        cv.shape(colored(ellipse(6.5, 23.5, 1.8, 1.6), "m"), None)          # Arm weit raus

    # Vorderer Arm (rechts) hält die Laterne
    hx, hy = lantern_at if lantern_at else (31 + lantern_swing, 27)
    cv.shape(colored(thick_line(25, 26, hx, hy, 1.4), "m"), None)
    cv.shape(colored(ellipse(hx + 0.5, hy + 0.5, 1.8, 1.6), "B"), None)

    if mood == "drink":
        # Glas Wasser statt Laterne, an den Mund gehoben
        glass = {}
        for y in range(hy - 6, hy + 1):
            glass[(hx - 2, y)] = "O"
            glass[(hx + 2, y)] = "O"
            for x in range(hx - 1, hx + 2):
                glass[(x, y)] = "D" if y >= hy - 4 else "O"
        for x in range(hx - 2, hx + 3):
            glass[(x, hy + 1)] = "O"
        cv.shape(glass, None)
        cv.shape(colored(ellipse(hx + 0.5, hy - 1, 1.6, 1.4), "B"), None)  # Pfote vorne am Glas
        return cv

    # Laterne: Bügel, Deckel, Glas mit Flamme, Boden
    lx0 = hx - 1
    cv.set(lx0 + 1, hy + 2, "L")
    body = {}
    for x in range(lx0 - 1, lx0 + 4):
        body[(x, hy + 3)] = "L"
        body[(x, hy + 9)] = "L"
    for y in range(hy + 4, hy + 9):
        body[(lx0 - 1, y)] = "L"
        body[(lx0 + 3, y)] = "L"
        for x in range(lx0, lx0 + 3):
            body[(x, y)] = "G"
    body[(lx0 + 1, hy + 5)] = "Y"
    body[(lx0 + 1, hy + 6)] = "Y"
    # Lichtschein drumherum
    for (x, y) in ellipse(lx0 + 1, hy + 6, 5.5, 5.5):
        if cv.get(x, y) == ".":
            cv.set(x, y, "g")
    cv.shape(body, None)
    return cv


def draw_hat_standing(cv, outfit, hat_bob=0):
    """Kopfbedeckung im Stehen. Kopf: Mitte x=20, Oberkante ca. y=11. hat_bob: Zipfel hängt beim Laufen nach."""
    if outfit in ("cap", "santa"):
        main, shade, light, rim, rim_s = ("C", "c", "h", "W", "w") if outfit == "cap" else ("R", "r", "R", "S", "s")
        cap = {}
        tip = hat_bob
        for p in polygon([(10, 12), (30, 12), (26, 6), (19, 3), (11, 3 + tip), (5, 5 + tip), (3, 8 + tip), (8, 7 + tip)]):
            x, y = p
            cap[p] = light if (y <= 5 and x >= 14) else (shade if (x + y) % 7 == 0 or y >= 11 else main)
        cv.shape(cap, None)
        rim_px = {}
        for x in range(9, 32):
            rim_px[(x, 11)] = rim
            rim_px[(x, 12)] = rim_s if x < 13 else rim
            rim_px[(x, 13)] = rim_s
        cv.shape(rim_px, None)
        if outfit == "cap":
            moon = {p: ("y" if p[0] <= 2 else "Y") for p in ellipse(3, 8 + tip, 2.4, 2.4)}
            for p in ellipse(4.3, 7 + tip, 1.6, 1.6):
                moon.pop(p, None)
            cv.shape(moon, None)
        else:
            cv.shape({p: ("s" if p[1] >= 9 + tip else "S") for p in ellipse(3, 8 + tip, 2.6, 2.6)}, None)
    elif outfit == "headphones":
        band = thick_line(9, 15, 12, 8, 1.0) | thick_line(12, 8, 20, 6, 1.0) | thick_line(20, 6, 28, 8, 1.0) | thick_line(28, 8, 31, 15, 1.0)
        cv.shape(colored(band, "k"), None)
        for cx in (8.5, 31.5):
            cv.shape({p: ("c" if p[1] >= 18 else "C") for p in ellipse(cx, 16.5, 2.6, 3.6)}, None)
            cv.set(int(cx), 15, "e")   # kleines Leuchten
    elif outfit == "crown":
        crown = {}
        for x in range(13, 28):
            for y in range(8, 12):
                crown[(x, y)] = "z" if y == 11 else "Z"
        for tx in (13, 20, 27):
            for y in range(4, 8):
                for x in range(tx - (7 - y) // 2, tx + (7 - y) // 2 + 1):
                    crown[(x, y)] = "Z"
        cv.shape(crown, None)
        cv.set(20, 9, "e"); cv.set(16, 9, "T"); cv.set(24, 9, "T")   # Edelsteine
    elif outfit == "party":
        cone = {}
        for p in polygon([(13, 13), (27, 13), (21, 1)]):
            x, y = p
            cone[p] = ("Y" if (y // 3) % 2 == 0 else "T")
        cv.shape(cone, None)
        cv.shape({p: "D" for p in ellipse(21, 1, 1.8, 1.8)}, None)
        cv.shape({(x, 13): "W" for x in range(12, 29)}, None)


def draw_hat_sleeping(cv, outfit):
    """Kopfbedeckung im Liegen. Kopf: Mitte (13, 26)."""
    if outfit in ("cap", "santa"):
        main, shade, rim, rim_s = ("C", "c", "W", "w") if outfit == "cap" else ("R", "r", "S", "s")
        cap = {p: (shade if (p[0] + p[1]) % 7 == 0 else main) for p in polygon([(5, 21), (20, 20), (16, 15), (9, 13), (3, 15), (1, 19)])}
        cv.shape(cap, None)
        cv.shape({(x, 20 + (1 if x < 8 else 0)): rim for x in range(4, 21)} | {(x, 21 + (1 if x < 8 else 0)): rim_s for x in range(4, 21)}, None)
        if outfit == "cap":
            moon = {p: "Y" for p in ellipse(2, 13, 2, 2)}
            for p in ellipse(3, 12, 1.3, 1.3):
                moon.pop(p, None)
            cv.shape(moon, None)
        else:
            cv.shape({p: "S" for p in ellipse(2, 13, 2.2, 2.2)}, None)
    elif outfit == "headphones":
        cv.shape(colored(thick_line(5, 24, 8, 19, 1.0) | thick_line(8, 19, 18, 19, 1.0) | thick_line(18, 19, 21, 24, 1.0), "k"), None)
        cv.shape({p: "C" for p in ellipse(5, 25, 2, 2.6)}, None)
    elif outfit == "crown":
        crown = {(x, y): ("z" if y == 20 else "Z") for x in range(8, 19) for y in range(18, 21)}
        for tx in (8, 13, 18):
            crown[(tx, 17)] = "Z"
            crown[(tx, 16)] = "Z"
        cv.shape(crown, None)
        cv.set(13, 19, "e")
    elif outfit == "party":
        cv.shape({p: ("Y" if (p[0] // 3) % 2 == 0 else "T") for p in polygon([(8, 20), (17, 20), (3, 13)])}, None)
        cv.shape({p: "D" for p in ellipse(3, 13, 1.5, 1.5)}, None)


def draw_sleeping(breath=0):
    cv = Canvas()
    # Kissen
    pillow = {}
    for p in ellipse(19, 35, 15, 4.2):
        x, y = p
        pillow[p] = "Q" if y <= 32 else ("p" if y >= 37 else "P")
    for x in (5, 33):  # Zipfel
        pillow[(x, 33)] = "P"
        pillow[(x, 37)] = "p"
    cv.shape(pillow, None)
    for x in range(10, 29, 6):
        cv.set(x, 35, "p")

    # Schwanz liegt über dem Kissenrand
    cv.shape(colored(thick_line(28, 32, 33, 31, 1.0) | thick_line(33, 31, 36, 28, 1.0), "B"), None)
    cv.shape(colored(ellipse(36, 27, 1.6, 1.8), "b"), None)

    # Körper (liegend, atmet)
    cv.shape(ellipse(23, 29 - breath, 8, 4.5 + breath, fur), None)
    cv.shape(colored(ellipse(23, 31, 4, 1.5), "d"), None, outline=False)

    # Kopf auf dem Kissen
    cv.shape(ellipse(13, 26, 9, 6.5, fur), None)
    cv.shape(colored(polygon([(5, 25), (1, 21), (8, 22)]), "B"), None)
    cv.shape(colored(polygon([(20, 22), (25, 19), (19, 20)]), "B"), None)
    # geschlossene Augen
    for ex in (9, 16):
        for x in range(ex - 1, ex + 2):
            cv.set(x, 27, "e")
        cv.set(ex - 2, 26, "e")
        cv.set(ex + 2, 26, "e")

    draw_hat_sleeping(cv, OUTFIT)

    # Laterne abgestellt, schwach
    body = {}
    for x in range(34, 39):
        body[(x, 31)] = "L"
        body[(x, 37)] = "L"
    for y in range(32, 37):
        body[(34, y)] = "L"
        body[(38, y)] = "L"
        for x in range(35, 38):
            body[(x, y)] = "G"
    body[(36, 34)] = "Y"
    cv.shape(body, None)
    cv.set(36, 30, "L")
    return cv


def build_frames():
    return {
        "idle": draw_standing(),
        "idle2": draw_standing(bob_tail=1),
        "walk1": draw_standing(legs=1, lantern_swing=1),
        "walk2": draw_standing(legs=3, lantern_swing=1, bob_tail=1, hat_bob=1),
        "blink": draw_standing(blink=True),
        "thirsty": draw_standing(mood="thirsty"),
        "thirsty2": draw_standing(mood="thirsty", bob_tail=1),
        "drink": draw_standing(mood="drink"),
        "vibe1": draw_standing(mood="vibe1", legs=1, bob_tail=1),
        "vibe2": draw_standing(mood="vibe2", legs=2),
        "held": draw_standing(mood="held", lantern_swing=1),
        "held2": draw_standing(mood="held", lantern_swing=0, bob_tail=1),
        "look_side": draw_standing(mood="look_side"),
        "look_up": draw_standing(mood="look_up"),
        "sleep": draw_sleeping(0),
        "sleep2": draw_sleeping(1),
        # ab hier: flüssigere Animationen (Laufen 3/4, Einschlafen/Aufwachen, Langeweile)
        "walk3": draw_standing(legs=2, lantern_swing=0),
        "walk4": draw_standing(legs=4, lantern_swing=0, bob_tail=1, hat_bob=1),
        "yawn": draw_standing(mood="yawn", hat_bob=1),
        "rub": draw_standing(mood="rub", arm="rub"),
        "stretch": draw_standing(mood="stretch", arm="stretch", lantern_at=(33, 23)),
        "stretch2": draw_standing(mood="stretch", arm="stretch", lantern_at=(34, 21), legs=5, bob_tail=-2),
        "scratch1": draw_standing(mood="scratch", arm="scratch1"),
        "scratch2": draw_standing(mood="scratch", arm="scratch2", bob_tail=1),
        "look_back": draw_standing(mood="look_back"),
        "lantern1": draw_standing(mood="lantern", lantern_at=(30, 21)),
        "lantern2": draw_standing(mood="lantern", lantern_at=(32, 20), bob_tail=1),
        "sleepy": draw_standing(mood="sleepy", hat_bob=1),
    }



OUTFITS = ["cap", "santa", "headphones", "crown", "party"]

if __name__ == "__main__":
    out = [f"# Piri-Sprite {W}x{H}. Erzeugt von tools/draw_piri.py, nicht von Hand bearbeiten.", "[palette]"]
    out += [f"{k} {v}" for k, v in PAL.items()]
    for outfit in OUTFITS:
        OUTFIT = outfit
        for name, cv in build_frames().items():
            out.append(f"[{outfit}/{name}]")
            out += cv.rows()
    open(sys.argv[1], "w", newline="\n").write("\n".join(out) + "\n")
