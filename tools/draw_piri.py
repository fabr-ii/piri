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
}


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


def draw_standing(legs=0, blink=False, lantern_swing=0, bob_tail=0, mood="normal"):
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
        lx = {0: (0, 0), 1: (-1, 1), 2: (1, -1)}[legs]
        for fx, lift in ((15 + lx[0], 0 if legs != 1 else 1), (22 + lx[1], 0 if legs != 2 else 1)):
            cv.shape(colored(ellipse(fx + 1, 37 - lift, 2.2, 1.4), "B"), None)

    # Hinterer Arm (links, kleine Pfote am Bauch)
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
        if mood in ("drink", "vibe1", "vibe2"):
            # fröhliche Augen ^ ^
            cx = int(ex)
            for dx, dy in ((-2, 21), (-1, 20), (0, 19), (1, 20), (2, 21)):
                cv.set(cx + dx, dy, "e")
        elif mood == "thirsty":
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
            ox = 1 if mood in ("look_up", "look_side") else 0
            oy = -1 if mood == "look_up" else 0
            eye = ellipse(ex + ox, 19.5 + oy, 2.6, 3.2, lambda nx, ny: "e" if ny > 0.55 else "E")
            cv.shape(eye, None, outline=False)

    if mood == "held":
        cv.shape({(20, 24): "K", (21, 24): "K", (20, 25): "T", (21, 25): "T"}, None)   # kleiner "Oh!"-Mund
    if mood == "thirsty":
        cv.shape({(20, 24): "T", (20, 25): "T", (21, 25): "T"}, None)          # Zunge raus
        cv.shape({(30, 9): "D", (30, 10): "D", (29, 10): "D", (31, 10): "D", (30, 11): "D"}, None)  # Schweißtropfen
    if mood in ("vibe1", "vibe2"):
        ny = 2 if mood == "vibe1" else 4                                      # Musiknote hüpft
        note = {(34, ny + y): "Y" for y in range(5)} | {(35, ny): "Y", (36, ny + 1): "Y"} | {(32, ny + 4): "Y", (33, ny + 4): "Y", (33, ny + 5): "Y", (32, ny + 5): "Y"}
        cv.shape(note, None)

    # Mütze: Kegel, der nach hinten (links) umkippt
    cap = {}
    for p in polygon([(10, 12), (30, 12), (26, 6), (19, 3), (11, 3), (5, 5), (3, 8), (8, 7)]):
        x, y = p
        cap[p] = "h" if (y <= 5 and x >= 14) else ("c" if (x + y) % 7 == 0 or y >= 11 else "C")
    cv.shape(cap, None)
    rim = {}
    for x in range(9, 32):
        rim[(x, 11)] = "W"
        rim[(x, 12)] = "w" if x < 13 else "W"
        rim[(x, 13)] = "w"
    cv.shape(rim, None)
    # Mond-Bommel
    moon = {p: ("y" if p[0] <= 2 else "Y") for p in ellipse(3, 8, 2.4, 2.4)}
    for p in ellipse(4.3, 7, 1.6, 1.6):
        moon.pop(p, None)
    cv.shape(moon, None)

    # Vorderer Arm (rechts) hält die Laterne
    hx, hy = 31 + lantern_swing, 27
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

    # Mütze rutscht über das Kissen
    cap = {p: ("c" if (p[0] + p[1]) % 7 == 0 else "C") for p in polygon([(5, 21), (20, 20), (16, 15), (9, 13), (3, 15), (1, 19)])}
    cv.shape(cap, None)
    cv.shape({(x, 20 + (1 if x < 8 else 0)): "W" for x in range(4, 21)} | {(x, 21 + (1 if x < 8 else 0)): "w" for x in range(4, 21)}, None)
    moon = {p: "Y" for p in ellipse(2, 13, 2, 2)}
    for p in ellipse(3, 12, 1.3, 1.3):
        moon.pop(p, None)
    cv.shape(moon, None)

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


FRAMES = {
    "idle": draw_standing(),
    "idle2": draw_standing(bob_tail=1),
    "walk1": draw_standing(legs=1, lantern_swing=1),
    "walk2": draw_standing(legs=2, lantern_swing=0, bob_tail=1),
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
}

if __name__ == "__main__":
    out = [f"# Piri-Sprite {W}x{H}. Erzeugt von tools/draw_piri.py, nicht von Hand bearbeiten.", "[palette]"]
    out += [f"{k} {v}" for k, v in PAL.items()]
    for name, cv in FRAMES.items():
        out.append(f"[{name}]")
        out += cv.rows()
    open(sys.argv[1], "w", newline="\n").write("\n".join(out) + "\n")
