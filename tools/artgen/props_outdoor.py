"""Outdoor props: vegetation, street furniture, vehicles, rail, industrial, beach, farm."""
from __future__ import annotations

import math
import random

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, vnoise, write_prop
from shapes import box, cylinder, foliage, text, text_center, window

OUT: list[tuple[str, Canvas]] = []


def save(cv: Canvas, pid: str, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


SIL = lambda scale=1.0: {"mode": "silhouette", "scale": scale}
BLOB = lambda scale=1.0: {"mode": "blob", "scale": scale}
NONE = {"mode": "none"}


# ---------------------------------------------------------------- vegetation
def trunk(cv: Canvas, cx: int, base: int, top: int, w: int, r=None, roots: bool = True):
    r = r or RAMPS["bark"]
    for y in range(top, base):
        t = (base - y) / max(1, base - top)
        ww = max(2, int(round(w - t * (w - 2) * 0.5)))
        x0 = cx - ww // 2
        for xx in range(ww):
            i = 3 if xx == 0 else (2 if xx < ww - 1 else 1)
            if hash2(xx + cx, y, 3) < 0.12:
                i -= 1
            cv.set(x0 + xx, y, rstep(r, i))
    if roots:
        cv.set(cx - w // 2 - 1, base - 1, r[1])
        cv.set(cx + w // 2 + 1, base - 1, r[0])
        cv.set(cx - w // 2 - 2, base - 1, r[2])


def tree_linden(seed=1, pid="tree_oak"):
    cv = Canvas(46, 58)
    rng = random.Random(seed)
    trunk(cv, 23, 57, 30, 6)
    # branches peeking out
    cv.line(23, 38, 15, 30, "barkmid")
    cv.line(23, 36, 31, 28, "bark")
    blobs = [(16, 26, 10), (31, 25, 10), (23, 15, 12), (12, 18, 8), (34, 16, 8), (23, 30, 9), (27, 9, 7),
             (17, 9, 7)]
    foliage(cv, blobs, RAMPS["foliage"], seed, clump=3.0, sky_hi="leafbright")
    save(cv, pid, (23, 57), (19, 51, 8, 6), SIL(0.95), fadeBehind=True)


def tree_birch(seed=2, pid="tree_birch"):
    cv = Canvas(32, 58)
    r = RAMPS["birchbark"]
    for y in range(14, 58):
        for xx in range(-1, 2):
            c = r[4] if xx < 1 else r[2]
            if hash2(xx, y // 2, seed) < 0.16 and y % 5 in (0, 1):
                c = "ink" if xx < 1 else "graphite"
            cv.set(16 + xx, y, c)
    cv.line(16, 30, 9, 22, "fog")
    cv.line(16, 26, 23, 18, "ash")
    cv.set(15, 57, "ash"); cv.set(18, 57, "slate")
    blobs = [(10, 20, 7), (22, 18, 7), (16, 10, 8), (8, 11, 5), (24, 9, 5), (15, 25, 6), (20, 4, 4), (12, 3, 4)]
    foliage(cv, blobs, RAMPS["birch"], seed, clump=2.2, sky_hi="springleaf")
    # see-through gaps in the crown
    rng = random.Random(seed)
    for _ in range(14):
        x, y = rng.randrange(4, 28), rng.randrange(4, 28)
        if cv.get(x, y) and cv.get(x, y) not in r:
            cv.set(x, y, None)
    save(cv, pid, (16, 57), (13, 52, 6, 5), SIL(0.9), fadeBehind=True)


def tree_poplar(seed=3, pid="tree_poplar"):
    cv = Canvas(24, 66)
    trunk(cv, 12, 65, 50, 4)
    blobs = []
    for i in range(9):
        y = 52 - i * 5.5
        rad = 6 + math.sin(i / 8 * math.pi) * 3.5
        blobs.append((12 + (i % 2) * 1.5 - 0.7, y, rad))
    foliage(cv, blobs, RAMPS["poplar"], seed, clump=2.4, sky_hi="lichen")
    save(cv, pid, (12, 65), (9, 60, 6, 5), SIL(0.9), fadeBehind=True)


def tree_pine(seed=4, pid="tree_pine"):
    cv = Canvas(30, 56)
    trunk(cv, 15, 55, 40, 4)
    r = RAMPS["pine"]
    for tier in range(6):
        cy = 44 - tier * 7
        half = 13 - tier * 2
        for y in range(cy - 7, cy + 1):
            t = (y - (cy - 7)) / 7
            hw = int(half * t) + 1
            for x in range(15 - hw, 15 + hw + 1):
                u = (x - 15) / max(1, hw)
                v = 3.5 - u * 1.6 - (1.0 if y == cy else 0) + (hash2(x, y, seed) - 0.5) * 1.2
                if y >= cy - 1 and hash2(x, y, seed + 1) < 0.35:
                    continue
                cv.set(x, y, rstep(r, v))
    cv.set(15, 1, "pinelight")
    cv.outline(r[0])
    save(cv, pid, (15, 55), (12, 50, 6, 5), SIL(0.9), fadeBehind=True)


def bush(pid, seed, w, h, r=None, flowers=None):
    cv = Canvas(w, h)
    rng = random.Random(seed)
    blobs = []
    for i in range(5):
        blobs.append((rng.uniform(w * 0.3, w * 0.7), rng.uniform(h * 0.45, h * 0.62), rng.uniform(h * 0.28, h * 0.4)))
    blobs.sort(key=lambda b: b[1])
    foliage(cv, blobs, r or RAMPS["foliage"], seed, clump=2.2)
    if flowers:
        for _ in range(w):
            x, y = rng.randrange(w), rng.randrange(h)
            if cv.get(x, y) and cv.get(x, y) != (r or RAMPS["foliage"])[0]:
                cv.set(x, y, rng.choice(flowers))
    save(cv, pid, (w // 2, h - 1), (w // 2 - w // 4, h - 5, w // 2, 4), BLOB(1.0))


def weeds(pid, seed, dry=False):
    cv = Canvas(14, 10)
    rng = random.Random(seed)
    cols = ["reed", "drygrass", "hay", "khaki", "olive"] if dry else ["mossdark", "mossmid", "lawn", "meadow", "olive"]
    for _ in range(9):
        x = rng.randrange(2, 12)
        h = rng.randrange(4, 9)
        lean = rng.choice((-1, 0, 1))
        for k in range(h):
            cv.set(x + (lean if k > h // 2 else 0), 9 - k, cols[min(len(cols) - 1, k * len(cols) // h)])
    save(cv, pid, (7, 9), None, NONE)


def reeds(pid="reeds", seed=8):
    cv = Canvas(16, 22)
    rng = random.Random(seed)
    for _ in range(12):
        x = rng.randrange(2, 14)
        h = rng.randrange(10, 20)
        lean = rng.choice((-1, 1))
        for k in range(h):
            xx = x + (lean * k // 7)
            cv.set(xx, 21 - k, "reed" if k < h - 4 else "olive")
        if rng.random() < 0.6:  # cattail head
            xx = x + lean * (h - 1) // 7
            for k in range(3):
                cv.set(xx, 21 - h + k + 1, "sienna" if k else "cinnamon")
    save(cv, pid, (8, 21), None, NONE)


# ---------------------------------------------------------------- street furniture
def lamp_post(pid: str = "lamp_post", radius: int = 70, intensity: float = 1.15,
              color: tuple[float, float, float] = (1.0, 0.8, 0.5)):
    """Street lamp. lamp_post_bright is the same lamp with a wider, whiter pool (swapped in by story props)."""
    cv = Canvas(20, 50)
    # tapered concrete pole
    for y in range(10, 49):
        t = (y - 10) / 39
        w = 2 + int(t * 2)
        for xx in range(w):
            cv.set(7 + xx - (w - 2) // 2, y, ["fog", "cement", "concrete", "pavement"][min(3, xx)])
    cv.rect(5, 46, 7, 3, "pavement")
    cv.hline(5, 46, 7, "cement")
    # curved arm to the right
    pts = [(8, 11), (9, 9), (10, 8), (11, 7), (12, 7), (13, 7), (14, 7), (15, 8)]
    for (x, y) in pts:
        cv.set(x, y, "steel")
        cv.set(x, y + 1, "irondark")
    # lamp head
    cv.rect(13, 8, 6, 3, "lead")
    cv.hline(13, 8, 6, "steelight")
    cv.hline(14, 11, 4, "lamplight")
    cv.hline(14, 12, 4, "honey")
    cv.outline("graphite")
    save(cv, pid, (8, 48), (6, 45, 5, 4), SIL(0.7),
         emissive=True, emissiveHours=[18, 6],
         lights=[{"offset": [8, -36], "radius": radius, "color": list(color), "intensity": intensity,
                  "flicker": {"amp": 0.05, "speed": 2.4}, "nightOnly": True}])


def bench():
    """Park 'lavochka': painted slats on two cast-concrete side frames."""
    cv = Canvas(26, 18)
    # concrete side frames: thin backrest post, wide foot
    for x in (2, 20):
        cv.rect(x + 1, 0, 2, 8, "concrete")
        cv.vline(x + 1, 0, 8, "fog")
        cv.rect(x, 7, 4, 10, "cement")
        cv.vline(x, 7, 10, "fog")
        cv.vline(x + 3, 7, 10, "concrete")
        cv.hline(x, 16, 4, "pavement")
    # backrest slats (facing south)
    for y in (1, 4):
        cv.hline(1, y, 24, "leaflight")
        cv.hline(1, y + 1, 24, "leaf")
        cv.hline(1, y + 2, 24, "mossdark")
    # seat seen from above, then its front lip
    cv.hline(1, 8, 24, "leaf")
    cv.hline(1, 9, 24, "leaflight")
    cv.hline(1, 10, 24, "leaf")
    cv.hline(1, 11, 24, "leaflight")
    cv.hline(1, 12, 24, "mossdark")
    # shade under the seat between the frames
    for x in range(6, 20):
        cv.set(x, 13, "graphite")
    # chipped paint
    for (x, y) in ((7, 9), (15, 2), (18, 11), (11, 5)):
        cv.set(x, y, "woodlight")
    cv.outline("graphite")
    save(cv, "bench_concrete", (13, 17), (2, 10, 22, 7), BLOB(1.0))


def planter():
    cv = Canvas(18, 18)
    box(cv, 1, 4, 16, 6, 7, RAMPS["concrete"], top_i=5, front_i=3.5)
    # soil + weeds/flowers inside
    cv.rect(3, 5, 12, 4, "soildark")
    rng = random.Random(5)
    for _ in range(14):
        x, y = rng.randrange(3, 15), rng.randrange(0, 8)
        h = rng.randrange(2, 5)
        for k in range(h):
            cv.set(x, y + 8 - k - 3, rng.choice(["mossmid", "lawn", "leaf"]))
    for _ in range(5):
        cv.set(rng.randrange(3, 15), rng.randrange(1, 5), rng.choice(["coral", "signalyellow", "lavender"]))
    save(cv, "planter_concrete", (9, 17), (2, 10, 14, 7), BLOB(0.9))


def trash_urn():
    cv = Canvas(10, 14)
    cylinder(cv, 5, 2, 4, 2, 9, RAMPS["concrete"])
    cv.ellipse(5, 4, 3, 1.3, "soot")
    cv.set(4, 3, "paper")
    save(cv, "trash_urn", (5, 13), (2, 10, 6, 4), BLOB(0.6))


def notice_board(pid="sign_municipal", title="NOTICE"):
    cv = Canvas(22, 26)
    for x in (3, 18):
        cv.rect(x, 12, 2, 13, "irondark")
        cv.vline(x, 12, 13, "iron")
    cv.rect(1, 2, 20, 13, "slategreen")
    cv.frame(1, 2, 20, 13, "graphite")
    cv.hline(2, 3, 18, "verdigris")
    rng = random.Random(9)
    for (x, y, w, h, c) in ((3, 5, 6, 7, "paper"), (10, 4, 5, 5, "bone"), (10, 10, 8, 3, "poster"),
                            (16, 5, 3, 4, "cream")):
        cv.rect(x, y, w, h, c)
        for yy in range(y + 1, y + h - 1, 2):
            cv.hline(x + 1, yy, w - 2, "fog" if c != "poster" else "salmon")
    cv.rect(0, 0, 22, 2, "slate")
    cv.hline(0, 0, 22, "ash")
    cv.outline("soot")
    save(cv, pid, (11, 25), (3, 22, 17, 3), SIL(0.6))


def sign_metal():
    cv = Canvas(12, 24)
    cv.rect(5, 8, 2, 16, "iron")
    cv.vline(5, 8, 16, "steel")
    cv.ellipse(6, 5, 5, 5, "ivory")
    cv.ellipse(6, 5, 4, 4, "signalred")
    cv.rect(3, 4, 7, 2, "ivory")
    cv.outline("graphite")
    save(cv, "sign_metal", (6, 23), (4, 21, 4, 3), SIL(0.5))


def bus_stop():
    cv = Canvas(40, 36)
    # back panel (glass/metal) + roof slab + bench
    cv.rect(3, 6, 34, 20, "slateblue")
    for x in range(3, 37):
        for y in range(6, 26):
            cv.set(x, y, rstep(RAMPS["glass"], 4 - (y - 6) * 0.08 + ((x + y) % 11 == 3) * 1.5))
    for x in (3, 19, 36):
        cv.vline(x, 6, 28, "steel")
    cv.rect(1, 2, 38, 4, "fog")
    cv.hline(1, 2, 38, "silver")
    cv.hline(1, 5, 38, "concrete")
    cv.hline(1, 6, 38, "graphite")
    # poster
    cv.rect(22, 9, 10, 12, "poster")
    text(cv, 23, 11, "BUS", "ivory")
    cv.rect(23, 17, 8, 3, "salmon")
    # bench
    cv.rect(6, 24, 14, 3, "woodlight")
    cv.hline(6, 27, 14, "bark")
    cv.vline(7, 27, 6, "iron"); cv.vline(18, 27, 6, "iron")
    cv.outline("graphite")
    save(cv, "bus_stop", (20, 35), (3, 26, 34, 8), SIL(0.7), fadeBehind=True)


def phone_booth():
    cv = Canvas(14, 34)
    box(cv, 1, 2, 12, 3, 30, ["oxblood", "maroon", "crimson", "signalred", "coral"], top_i=3, front_i=2.5)
    for y in range(9, 26):
        for x in range(3, 11):
            cv.set(x, y, rstep(RAMPS["glass"], 4.2 - (y - 9) * 0.1 + ((x + y) % 9 == 2) * 1.5))
    cv.rect(5, 14, 4, 6, "graphite")
    cv.set(6, 15, "silver")
    text(cv, 3, 6, "TEL", "ivory")
    save(cv, "phone_booth", (7, 33), (1, 26, 12, 7), SIL(0.7))


def lada(pid, body):
    r = {"white": ["ashtray", "grout", "putty", "bone", "ivory", "white"],
         "red": ["oxblood", "brickdeep", "maroon", "crimson", "signalred", "coral"],
         "blue": ["abyss", "navy", "indigo", "denimmid", "periwinkle", "sky"],
         "green": ["thicket", "slategreen", "oxidized", "verdigris", "sage", "lichen"]}[body]
    cv = Canvas(44, 26)
    # lower body (side)
    for y in range(12, 21):
        for x in range(2, 42):
            i = 3.5 - (y - 12) * 0.25
            if y == 12:
                i = 4.5
            cv.set(x, y, rstep(r, i))
    # hood/trunk tops
    for y in range(9, 12):
        for x in range(2, 42):
            cv.set(x, y, rstep(r, 4.6 if y == 9 else 4.1))
    # cabin
    for y in range(2, 9):
        inset = max(0, 3 - y // 2)
        for x in range(10 + inset, 33 - inset):
            cv.set(x, y, rstep(r, 4.8 if y < 4 else 4.3))
    # windows band
    for x in range(12, 31):
        for y in range(4, 9):
            cv.set(x, y, rstep(RAMPS["glass"], 2.5 + ((x + y) % 7 == 1) * 2 + (y == 4) * 1))
    cv.vline(21, 4, 5, rstep(r, 3))
    # chrome bumpers, lights, trim line
    cv.vline(1, 11, 7, "chrome"); cv.vline(42, 11, 7, "chrome")
    cv.set(2, 12, "signalyellow"); cv.set(41, 12, "signalred"); cv.set(41, 13, "crimson")
    cv.hline(3, 15, 38, rstep(r, 2))
    cv.set(23, 14, "chrome"); cv.set(14, 14, "chrome")
    # wheels
    for wx in (10, 33):
        cv.ellipse(wx, 20, 4.2, 4.2, "tire")
        cv.ellipse(wx, 20, 2, 2, "steel")
        cv.set(wx - 1, 19, "chrome")
    cv.outline(r[0])
    save(cv, pid, (22, 24), (3, 12, 38, 12), SIL(0.9))


def kvass_barrel():
    cv = Canvas(30, 24)
    # tank on wheels, horizontal cylinder seen from the side
    for y in range(4, 17):
        v = (y - 4) / 12
        for x in range(4, 26):
            i = 5 - abs(v - 0.3) * 6
            cv.set(x, y, rstep(["burgundy", "maroon", "crimson", "signalyellow", "honey", "cream"], i if x % 7 else i - 1))
    for x in range(4, 26):
        pass
    text(cv, 7, 8, "KVAS", "ivory")
    cv.ellipse(6, 20, 3, 3, "tire"); cv.ellipse(24, 20, 3, 3, "tire")
    cv.set(15, 17, "chrome"); cv.set(15, 18, "chrome")
    cv.outline("oxblood")
    save(cv, "kvass_barrel", (15, 23), (4, 15, 22, 7), SIL(0.8))


def fence_concrete():
    """PO-2 concrete panel fence segment, 32 px wide (2 tiles)."""
    cv = Canvas(32, 30)
    for y in range(2, 28):
        for x in range(32):
            # rhombus relief pattern
            dx, dy = (x % 8) - 4, ((y - 2) % 8) - 4
            d = abs(dx) + abs(dy)
            c = "cement"
            if d == 3:
                c = "sidewalk" if dx + dy < 0 else "concrete"
            elif d < 3:
                c = "grout" if bayer(x, y) < 0.5 else "cement"
            cv.set(x, y, c)
    cv.hline(0, 1, 32, "fog")
    cv.hline(0, 2, 32, "silver")
    cv.rect(0, 26, 32, 2, "concrete")
    cv.hline(0, 28, 32, "pavement")
    for y in range(2, 28):
        cv.set(0, y, "fog"); cv.set(31, y, "pavement")
    # grime
    for y in range(18, 26):
        for x in range(32):
            if bayer(x, y) < (y - 18) / 14:
                cv.set(x, y, darker(cv.get(x, y)))
    save(cv, "fence_concrete", (16, 29), (0, 24, 32, 5), SIL(0.6))


def fence_metal():
    cv = Canvas(16, 12)
    cv.hline(0, 2, 16, "steelight"); cv.hline(0, 3, 16, "iron")
    cv.hline(0, 7, 16, "steel"); cv.hline(0, 8, 16, "irondark")
    for x in (1, 14):
        cv.rect(x, 1, 2, 11, "steel")
        cv.vline(x + 1, 1, 11, "irondark")
    save(cv, "rail_pipe", (8, 11), (0, 8, 16, 3), SIL(0.5))


def fence_wood():
    cv = Canvas(16, 16)
    for x in range(0, 16, 4):
        cv.rect(x, 2, 3, 13, "woodmid")
        cv.vline(x, 2, 13, "woodlight")
        cv.vline(x + 2, 2, 13, "barkmid")
        cv.set(x + 1, 1, "woodmid")
    cv.hline(0, 5, 16, "bark"); cv.hline(0, 11, 16, "bark")
    save(cv, "fence_section", (8, 15), (0, 12, 16, 3), SIL(0.5))


def monument():
    cv = Canvas(36, 64)
    # stepped pedestal
    box(cv, 2, 46, 32, 6, 10, RAMPS["warmconcrete"], top_i=6, front_i=4)
    box(cv, 7, 30, 22, 5, 16, ["graphite", "cinder", "slate", "gunsmoke", "ash", "stone", "stonelight"],
        top_i=5, front_i=3.5)
    cv.rect(10, 37, 16, 7, "brassdark")
    cv.hline(10, 37, 16, "brass")
    text(cv, 11, 38, "1945", "honey")
    # patinated bronze worker in a long coat, right arm raised
    pat = ["pinedark", "seagreen", "verdigris", "mint", "seafoam"]

    def shade(x, y, cx=18):
        return rstep(pat, 2.6 - (x - cx) * 0.28 + (0.6 if y < 12 else 0))
    # coat: shoulders, body, flared hem
    for y in range(10, 28):
        if y < 20:
            x0, x1 = 14, 21
        else:
            k = (y - 20) // 3
            x0, x1 = 13 - k, 22 + k
        for x in range(x0, x1 + 1):
            cv.set(x, y, shade(x, y))
        cv.set(x1, y, "seagreen")
    for y in range(12, 28):            # coat opening
        cv.set(18, y, "seagreen")
    cv.hline(14, 16, 8, "seagreen")    # belt
    # boots
    for x0 in (15, 19):
        cv.rect(x0, 28, 3, 2, "pinedark")
        cv.set(x0, 28, "seagreen")
    # head and neck
    cv.ellipse(18, 6, 2.6, 2.8, lambda x, y, dx, dy: rstep(pat, 3.2 - dx * 1.2 - max(0, dy) * 0.6))
    cv.hline(17, 9, 3, "seagreen")
    cv.hline(16, 3, 5, "seagreen")     # cap brim
    # raised right arm with fist
    for i in range(9):
        x, y = 21 + i * 0.5, 11 - i
        cv.set(int(x), int(y), "verdigris")
        cv.set(int(x) + 1, int(y), "seagreen")
    cv.rect(25, 0, 3, 3, "mint")
    cv.set(27, 1, "verdigris"); cv.set(27, 2, "seagreen")
    # left arm down, holding a cap
    for y in range(11, 20):
        cv.set(13, y, "mint" if y < 14 else "verdigris")
    cv.rect(12, 20, 3, 2, "verdigris")
    cv.outline("soot")
    save(cv, "monument", (18, 63), (3, 50, 30, 13), SIL(0.9), fadeBehind=True)


def playground():
    # carousel
    cv = Canvas(30, 20)
    cv.ellipse(15, 12, 13, 6, "graphite")
    cv.ellipse(15, 11, 13, 6, lambda x, y, dx, dy: rstep(RAMPS["red"], 4 - dy * 1.5 - dx * 0.5))
    cv.ellipse(15, 11, 3, 1.6, "steel")
    for a in range(4):
        ang = a * math.pi / 2 + 0.4
        x, y = 15 + math.cos(ang) * 9, 11 + math.sin(ang) * 4
        cv.vline(int(x), int(y) - 6, 6, "steel")
    for a in range(16):
        ang = a * math.pi / 8
        cv.set(int(15 + math.cos(ang) * 9), int(5 + math.sin(ang) * 4), "chrome")
    save(cv, "carousel", (15, 18), (3, 6, 24, 12), BLOB(1.0))
    # slide
    cv = Canvas(30, 30)
    cv.line(4, 12, 4, 28, "steel"); cv.line(9, 12, 9, 28, "steel")
    for y in range(14, 28, 3):
        cv.hline(4, y, 6, "chrome")
    cv.rect(3, 9, 8, 3, "signalyellow")
    for k in range(18):
        x, y = 10 + k, 10 + k * 17 // 18
        cv.set(x, y, "neonblue"); cv.set(x, y + 1, "crayon"); cv.set(x, y + 2, "indigo")
    cv.outline("graphite")
    save(cv, "slide", (15, 29), (3, 20, 26, 9), SIL(0.7))


def tire_planter():
    cv = Canvas(16, 11)
    cv.ellipse(8, 6, 7, 4, "tire")
    cv.ellipse(8, 5, 7, 4, lambda x, y, dx, dy: "signalyellow" if dy < 0.4 else "mustard")
    cv.ellipse(8, 5, 4, 2, "soildark")
    for x in (6, 8, 10):
        cv.set(x, 3, "lawn"); cv.set(x, 2, "meadow")
    cv.outline("graphite")
    save(cv, "tire_planter", (8, 10), (2, 5, 12, 5), BLOB(0.6))


def dumpster():
    cv = Canvas(24, 20)
    box(cv, 1, 3, 22, 5, 12, ["thicket", "slategreen", "oxidized", "verdigris", "sage"], top_i=3)
    cv.rect(2, 4, 20, 3, "soot")
    cv.set(5, 4, "paper"); cv.set(9, 5, "trashbag"); cv.set(15, 4, "poster")
    cv.ellipse(5, 18, 2, 1.5, "tire"); cv.ellipse(19, 18, 2, 1.5, "tire")
    save(cv, "dumpster", (12, 19), (1, 8, 22, 11), SIL(0.8))


def laundry_line():
    cv = Canvas(48, 30)
    for x in (2, 45):
        cv.vline(x, 4, 25, "steel")
        cv.vline(x + 1, 4, 25, "irondark")
        cv.hline(x - 2, 4, 6, "steel")
    rng = random.Random(3)
    for k in range(40):
        y = 6 + int(math.sin(k / 40 * math.pi) * 3)
        cv.set(4 + k, y, "fog")
    x = 7
    while x < 40:
        w = rng.randrange(4, 8)
        c = rng.choice(["ivory", "skymid", "coral", "mustard", "pinklight", "denimlight", "white"])
        h = rng.randrange(6, 11)
        y0 = 7 + int(math.sin((x - 4) / 40 * math.pi) * 3)
        cv.rect(x, y0, w, h, c)
        cv.vline(x + w - 1, y0, h, darker(c))
        cv.hline(x, y0 + h - 1, w, darker(c))
        x += w + rng.randrange(1, 4)
    save(cv, "laundry_line", (24, 29), None, SIL(0.6))


def power_pole():
    cv = Canvas(20, 64)
    for y in range(4, 63):
        cv.set(9, y, "cement"); cv.set(10, y, "concrete"); cv.set(8, y, "fog")
    cv.hline(2, 8, 16, "irondark"); cv.hline(2, 9, 16, "iron")
    for x in (3, 9, 16):
        cv.rect(x, 6, 2, 2, "bone")
    cv.outline("graphite")
    save(cv, "power_pole", (9, 62), (7, 59, 5, 4), SIL(0.6))


# ---------------------------------------------------------------- rail / station
def ticket_machine():
    cv = Canvas(14, 28)
    box(cv, 1, 2, 12, 3, 24, ["navy", "indigo", "slateblue", "periwinkle", "horizon"], top_i=3, front_i=2)
    cv.rect(3, 7, 8, 6, "windowdark")
    cv.rect(4, 8, 6, 4, "neoncyan")
    text(cv, 4, 8, "TKT", "abyss")
    for y in (15, 17):
        for x in (3, 6, 9):
            cv.set(x, y, "silver")
    cv.rect(4, 20, 6, 2, "soot")
    save(cv, "station_kiosk", (7, 27), (1, 20, 12, 7), SIL(0.7), emissive=True, emissiveHours=[0, 24],
         lights=[{"offset": [0, -16], "radius": 26, "color": [0.5, 0.85, 1.0], "intensity": 0.7, "nightOnly": True}])


def platform_canopy():
    """Long platform shelter roof on posts; walk under it (fades)."""
    cv = Canvas(96, 44)
    for x in (8, 47, 86):
        cv.rect(x, 12, 3, 31, "steel")
        cv.vline(x, 12, 31, "steelight")
        cv.vline(x + 2, 12, 31, "irondark")
    for y in range(0, 12):
        for x in range(96):
            v = 4.6 - y * 0.18 + (0.8 if x % 8 == 0 else 0)
            cv.set(x, y, rstep(RAMPS["roof_tin"], v))
    cv.hline(0, 12, 96, "graphite")
    cv.hline(0, 13, 96, "steeldark")
    for x in range(36, 60):
        cv.rect(x, 15, 1, 6, "navy")
    cv.rect(35, 15, 26, 7, "navy")
    cv.frame(35, 15, 26, 7, "steel")
    text_center(cv, 48, 16, "PLATFORM", "ivory")
    save(cv, "platform_canopy", (48, 43), None, SIL(0.6), fadeBehind=True)


def buffer_stop():
    cv = Canvas(18, 18)
    box(cv, 2, 4, 14, 3, 9, ["oxblood", "maroon", "crimson", "signalred", "coral"], top_i=3)
    for x in range(2, 16, 4):
        cv.rect(x, 8, 2, 4, "ivory")
    cv.rect(4, 13, 10, 3, "irondark")
    save(cv, "buffer_stop", (9, 17), (2, 9, 14, 8), SIL(0.8))


def signal_light():
    cv = Canvas(10, 36)
    cv.vline(4, 10, 25, "steel"); cv.vline(5, 10, 25, "irondark")
    cv.rect(1, 1, 8, 13, "soot")
    cv.frame(1, 1, 8, 13, "graphite")
    cv.ellipse(5, 4.5, 2, 2, "signalred")
    cv.ellipse(5, 10, 2, 2, "thicket")
    cv.set(4, 3, "salmon")
    save(cv, "signal_light", (5, 35), (3, 32, 4, 3), SIL(0.6), emissive=True,
         lights=[{"offset": [0, -31], "radius": 22, "color": [1.0, 0.3, 0.25], "intensity": 0.8, "nightOnly": True}])


# ---------------------------------------------------------------- industrial
def smokestack():
    cv = Canvas(26, 120)
    r = RAMPS["brick"]
    for y in range(4, 118):
        t = y / 118
        w = int(8 + t * 8)
        x0 = 13 - w // 2
        for xx in range(w):
            u = xx / max(1, w - 1)
            i = 4.4 - u * 2.6 + (hash2(xx, y // 3, 2) - 0.5) * 0.6
            if y % 3 == 2:
                i -= 0.8
            c = rstep(r, i)
            if 14 <= y <= 20 or 50 <= y <= 56:
                c = "ivory" if u < 0.5 else "linen"
                if y in (14, 50):
                    c = "silver"
            cv.set(x0 + xx, y, c)
    for y in range(4, 14):  # soot crown
        for x in range(26):
            c = cv.get(x, y)
            if c and bayer(x, y) < 0.7:
                cv.set(x, y, "soot")
    cv.ellipse(13, 4, 5, 1.6, "coal")
    cv.outline("brickdeep")
    save(cv, "smokestack_tall", (13, 119), (5, 112, 16, 7), SIL(0.85), fadeBehind=True)


def tank():
    cv = Canvas(34, 46)
    cylinder(cv, 17, 2, 14, 5, 34, RAMPS["metal"])
    for y in (16, 28):
        for x in range(4, 31):
            c = cv.get(x, y)
            if c:
                cv.set(x, y, darker(c))
    cv.rect(13, 18, 8, 8, "signalyellow")
    text(cv, 14, 20, "H2O", "soot")
    for x in (6, 28):
        cv.vline(x, 40, 5, "irondark")
    save(cv, "boiler_tank", (17, 45), (4, 34, 26, 11), SIL(0.9), fadeBehind=True)


def pipe_rack():
    cv = Canvas(48, 40)
    for x in (3, 44):
        cv.rect(x, 6, 2, 33, "irondark"); cv.vline(x, 6, 33, "iron")
    for i, (y, r) in enumerate(((6, RAMPS["yellow"]), (13, RAMPS["metal"]), (19, RAMPS["metal"]))):
        for x in range(0, 48):
            for k in range(5):
                cv.set(x, y + k, rstep(r, 5 - abs(k - 1.2) * 1.6))
        for x in range(4, 48, 12):
            cv.vline(x, y, 5, rstep(r, 1))
    cv.outline("soot")
    save(cv, "pipe_rack", (24, 39), (2, 35, 44, 4), SIL(0.7))


def gas_pipe_arch():
    """Yellow overground gas pipe lifting over a road: iconic."""
    cv = Canvas(64, 44)
    r = RAMPS["yellow"]
    def seg(x0, y0, x1, y1):
        n = max(abs(x1 - x0), abs(y1 - y0))
        for t in range(n + 1):
            x = x0 + (x1 - x0) * t // n
            y = y0 + (y1 - y0) * t // n
            for k in range(4):
                cv.set(x, y + k, rstep(r, 5 - abs(k - 1) * 1.5))
    seg(0, 30, 14, 30); seg(14, 30, 14, 4); seg(14, 4, 50, 4); seg(50, 4, 50, 30); seg(50, 30, 63, 30)
    for x in range(14, 18):
        for y in range(4, 34):
            cv.set(x, y, rstep(r, 5 - abs(x - 15) * 1.5))
    for x in range(50, 54):
        for y in range(4, 34):
            cv.set(x, y, rstep(r, 5 - abs(x - 51) * 1.5))
    for x in (6, 15, 52, 58):
        cv.vline(x, 34, 9, "iron"); cv.vline(x + 1, 34, 9, "irondark")
    cv.outline("golddark")
    save(cv, "gas_pipe_arch", (32, 43), None, SIL(0.7), fadeBehind=True)


def crane():
    cv = Canvas(64, 80)
    for x in (6, 56):
        for y in range(14, 79):
            cv.set(x, y, "signalyellow" if (y // 6) % 2 else "soot")
            cv.set(x + 1, y, "mustard" if (y // 6) % 2 else "graphite")
            cv.set(x + 2, y, "golddark")
    for y in range(8, 15):
        for x in range(2, 62):
            cv.set(x, y, rstep(RAMPS["yellow"], 4.5 - (y - 8) * 0.4 - (1 if x % 8 == 0 else 0)))
    for x in range(4, 60, 6):
        cv.line(x, 9, x + 3, 13, "golddark")
    cv.rect(26, 15, 10, 6, "graphite")
    cv.vline(31, 21, 26, "steel")
    cv.rect(28, 46, 7, 3, "irondark")
    cv.line(28, 49, 31, 53, "iron"); cv.line(34, 49, 31, 53, "iron")
    cv.outline("soot")
    save(cv, "loading_crane", (32, 79), None, SIL(0.6), fadeBehind=True)


def barrels():
    cv = Canvas(24, 22)
    for (cx, top, r) in ((7, 4, ["thicket", "slategreen", "oxidized", "verdigris", "sage"]),
                         (17, 5, RAMPS["red"]), (12, 8, RAMPS["metal"])):
        cylinder(cv, cx, top, 5, 2, 9, r, outline=False)
        cv.hline(cx - 4, top + 6, 9, r[0])
    cv.outline("soot")
    save(cv, "barrels", (12, 21), (2, 12, 20, 9), BLOB(1.0))


def tire_stack():
    cv = Canvas(18, 18)
    for k in range(4):
        y = 14 - k * 3
        cv.ellipse(9, y, 7, 3, "tire")
        cv.ellipse(9, y - 1, 7, 3, "rubber")
        cv.ellipse(9, y - 1, 3, 1.3, "coal")
    save(cv, "tire_stack", (9, 17), (2, 11, 14, 6), BLOB(0.8))


def crate(pid="crate", seed=1, w=16, h=16):
    cv = Canvas(w + 2, h + 2)
    r = RAMPS["wood"]
    top = h // 3
    def tt(x, y):
        return rstep(r, 6 - (1 if y % 4 == 3 else 0) - (hash2(x, y, seed) < 0.15))
    def ft(x, y):
        if x in (0, 1, w - 2, w - 1) or y in (0, h - top - 1):
            return r[3]
        if (x + y) % 9 == 0:
            return r[2]
        return rstep(r, 4.5 - (1 if y % 4 == 3 else 0))
    box(cv, 1, 1, w, top, h - top, r, top_tex=tt, front_tex=ft)
    cv.line(2, top + 2, w - 1, h - 1, r[3])
    save(cv, pid, ((w + 2) // 2, h + 1), (1, top + 1, w, h - top), BLOB(0.9))


def crate_stack():
    cv = Canvas(30, 30)
    a = Canvas(18, 18); b = Canvas(18, 18)
    for c in (a, b):
        r = RAMPS["wood"]
        box(c, 1, 1, 16, 5, 11, r, top_tex=lambda x, y: rstep(r, 6 - (y % 4 == 3)),
            front_tex=lambda x, y: r[3] if x in (0, 15) or y in (0, 10) else rstep(r, 4.5 - (y % 4 == 3)))
        c.line(2, 7, 15, 16, r[3])
    cv.blit(a, 0, 12); cv.blit(b, 12, 12); cv.blit(a, 6, 0)
    save(cv, "crate_stack", (15, 29), (1, 18, 28, 11), BLOB(1.1))


def pallet_cans():
    cv = Canvas(28, 20)
    cv.rect(1, 15, 26, 3, "woodmid"); cv.hline(1, 15, 26, "plank"); cv.hline(1, 18, 26, "bark")
    rng = random.Random(4)
    for row in range(3):
        for col in range(6):
            x = 3 + col * 4 + (2 if row % 2 else 0)
            y = 11 - row * 4
            if x > 23:
                continue
            c = rng.choice((RAMPS["red"], RAMPS["tin"], RAMPS["red"]))
            cylinder(cv, x, y, 2, 1, 3, c, outline=False)
    # shrink wrap sheen
    for y in range(2, 15):
        if y % 4 == 1:
            cv.hline(2, y, 24, "frost")
    save(cv, "can_pallet", (14, 19), (1, 8, 26, 11), BLOB(1.0))


def scrap_heap():
    cv = Canvas(34, 20)
    rng = random.Random(6)
    for _ in range(26):
        x, y = rng.randrange(4, 30), rng.randrange(6, 18)
        w, h = rng.randrange(3, 8), rng.randrange(2, 4)
        r = rng.choice((RAMPS["rust"], RAMPS["metal"], RAMPS["tin"]))
        ystack = max(0, int((1 - abs(x - 17) / 15) * 8))
        for yy in range(h):
            for xx in range(w):
                cv.set(x + xx, y + yy - ystack, rstep(r, 4 - yy - (xx == w - 1)))
    cv.outline("soot")
    save(cv, "scrap_heap", (17, 19), (4, 10, 26, 9), BLOB(1.1))


def tripod():
    cv = Canvas(14, 18)
    cv.line(7, 2, 2, 16, "iron"); cv.line(7, 2, 12, 16, "irondark"); cv.line(7, 2, 7, 17, "steel")
    for k in range(5):
        cv.hline(4, 4 + k, 7, "signalred" if k % 2 == 0 else "ivory")
    save(cv, "warning_tripod", (7, 17), None, BLOB(0.6))


def console():
    cv = Canvas(18, 22)
    box(cv, 1, 3, 16, 5, 13, ["graphite", "slategreen", "oxidized", "verdigris", "sage"], top_i=3)
    for x in (4, 8, 12):
        cv.set(x, 5, "signalred" if x == 4 else "neongreen")
    cv.rect(3, 10, 12, 4, "soot")
    cv.rect(4, 11, 4, 2, "neongreen")
    save(cv, "switch_console", (9, 21), (1, 8, 16, 13), SIL(0.7))


def transformer():
    cv = Canvas(30, 32)
    box(cv, 1, 4, 28, 8, 18, ["graphite", "steeldark", "lead", "iron", "steel", "steelight"], top_i=4)
    for x in range(4, 27, 3):
        cv.vline(x, 13, 14, "steeldark")
    cv.rect(10, 15, 10, 7, "signalyellow")
    cv.line(11, 20, 15, 16, "soot"); cv.line(15, 16, 14, 19, "soot"); cv.line(14, 19, 18, 17, "soot")
    for x in (6, 14, 22):
        cylinder(cv, x, 0, 2, 1, 4, ["umber", "sienna", "bone", "ivory"], outline=False)
    save(cv, "transformer", (15, 31), (1, 12, 28, 19), SIL(0.85))


def container(pid, color):
    r = {"blue": ["abyss", "navy", "indigo", "denimmid", "periwinkle", "horizon"],
         "rust": RAMPS["rust"], "green": ["thicket", "slategreen", "oxidized", "verdigris", "sage", "lichen"]}[color]
    cv = Canvas(66, 40)
    def ft(x, y):
        return rstep(r, 3.2 + (1 if x % 3 == 0 else 0) - (0.8 if x % 3 == 2 else 0) - (y > 20) * 0.4)
    box(cv, 1, 1, 64, 12, 26, r, top_i=4.5, front_tex=ft)
    for x in (2, 63):
        cv.vline(x, 13, 26, r[1])
    save(cv, pid, (33, 39), (1, 13, 64, 26), SIL(0.9), fadeBehind=True)


def forklift():
    cv = Canvas(30, 28)
    box(cv, 8, 8, 16, 5, 9, RAMPS["yellow"], top_i=4)
    cv.rect(10, 1, 12, 8, "soot")
    cv.frame(10, 1, 12, 8, "graphite")
    cv.vline(4, 2, 22, "iron"); cv.vline(6, 2, 22, "irondark")
    cv.hline(0, 23, 8, "steel"); cv.hline(0, 24, 8, "irondark")
    cv.ellipse(12, 24, 3, 3, "tire"); cv.ellipse(22, 24, 3, 3, "tire")
    cv.set(12, 24, "steel"); cv.set(22, 24, "steel")
    save(cv, "forklift", (15, 27), (2, 14, 26, 13), SIL(0.8))


# ---------------------------------------------------------------- beach / farm
def umbrella(pid="beach_umbrella", c1="signalred", c2="ivory"):
    cv = Canvas(30, 34)
    cv.vline(15, 8, 25, "steel")
    for y in range(0, 10):
        hw = int(14 * min(1, (y + 2) / 8))
        for x in range(15 - hw, 15 + hw + 1):
            seg = int(math.atan2(y - 10, x - 15) * 6) % 2
            c = c1 if seg else c2
            if y > 7:
                c = darker(c)
            cv.set(x, y, c)
    cv.outline("graphite")
    save(cv, pid, (15, 33), (13, 30, 4, 3), SIL(0.8))


def lounger():
    cv = Canvas(30, 14)
    for x in range(2, 28):
        cv.set(x, 6, "plank"); cv.set(x, 7, "woodlight"); cv.set(x, 8, "wood")
    for k in range(7):
        cv.hline(2 + k, 6 - k // 2 - 1, 3, "woodlight")
    for x in range(4, 26, 3):
        cv.set(x, 7, "navy")
    for x in (4, 25):
        cv.vline(x, 9, 4, "bark")
    save(cv, "lounger", (15, 13), (2, 6, 26, 7), BLOB(1.0))


def lifeguard():
    cv = Canvas(30, 54)
    for x in (5, 23):
        cv.line(x, 22, x + (2 if x < 15 else -2), 53, "woodmid")
    for y in range(26, 52, 6):
        cv.hline(7, y, 16, "bark")
    box(cv, 3, 6, 24, 6, 12, RAMPS["wood"], top_i=6)
    cv.rect(1, 0, 28, 6, "signalred")
    for x in range(1, 29, 4):
        cv.rect(x, 0, 2, 6, "ivory")
    text(cv, 7, 14, "SOS", "crimson")
    save(cv, "lifeguard_tower", (15, 53), (4, 48, 22, 5), SIL(0.8), fadeBehind=True)


def rowboat():
    cv = Canvas(40, 18)
    for y in range(2, 16):
        t = abs(y - 8) / 7
        hw = int(18 * (1 - t ** 3))
        for x in range(20 - hw, 20 + hw + 1):
            edge = abs(x - 20) >= hw - 1
            c = "ivory" if y < 5 else ("skydeep" if y > 10 else ("woodlight" if not edge else "bark"))
            if 4 < y < 12 and abs(x - 20) < hw - 2:
                c = "woodmid" if x % 4 else "barkmid"
            cv.set(x, y, c)
    cv.outline("graphite")
    save(cv, "rowboat", (20, 17), (4, 4, 32, 12), BLOB(1.2))


def haystack():
    cv = Canvas(30, 26)
    for y in range(2, 25):
        hw = int(13 * math.sin(min(1, (y + 4) / 26) * math.pi / 1.4))
        for x in range(15 - hw, 15 + hw + 1):
            u = (x - 15) / max(1, hw)
            v = 4.5 - u * 1.6 - (y > 20) * 1.0 + (hash2(x, y, 5) - 0.5) * 1.5
            cv.set(x, y, rstep(RAMPS["drygrass"], v))
    cv.outline("umber")
    save(cv, "haystack", (15, 25), (3, 16, 24, 9), SIL(0.8))


def tractor():
    cv = Canvas(44, 34)
    r = ["oxblood", "brickdeep", "maroon", "crimson", "signalred", "coral"]
    box(cv, 14, 12, 26, 4, 8, r, top_i=4)
    cv.rect(2, 2, 14, 20, "soot")
    for y in range(3, 15):
        for x in range(3, 15):
            cv.set(x, y, rstep(RAMPS["glass"], 3 + ((x + y) % 8 == 2) * 2))
    cv.rect(1, 0, 16, 3, r[3]); cv.hline(1, 0, 16, r[5])
    cv.ellipse(8, 25, 8, 8, "tire"); cv.ellipse(8, 25, 4, 4, "signalred"); cv.ellipse(8, 25, 1.5, 1.5, "graphite")
    cv.ellipse(34, 28, 5, 5, "tire"); cv.ellipse(34, 28, 2.5, 2.5, "signalred")
    cv.rect(38, 6, 2, 7, "graphite")
    save(cv, "tractor", (22, 33), (2, 18, 40, 15), SIL(0.9))


def well():
    cv = Canvas(22, 30)
    cylinder(cv, 11, 14, 9, 3, 10, RAMPS["coolconcrete"])
    cv.ellipse(11, 17, 7, 2, "abyss")
    for x in (3, 18):
        cv.vline(x, 4, 13, "barkmid")
    cv.rect(1, 1, 20, 4, "roofmid"); cv.hline(1, 1, 20, "rooflight")
    cv.hline(3, 8, 16, "bark")
    save(cv, "well", (11, 29), (2, 20, 18, 9), SIL(0.8))


def crops(pid, kind):
    cv = Canvas(16, 14)
    rng = random.Random(hash(pid) & 0xFFFF)
    if kind == "cabbage":
        for (cx, cy) in ((4, 5), (12, 5), (8, 10)):
            cv.ellipse(cx, cy, 3.5, 3, lambda x, y, dx, dy: rstep(["thicket", "jade", "mint", "seafoam", "frost"], 3 - dy * 1.4 - dx * 0.6))
    elif kind == "sunflower":
        for cx in (4, 11):
            cv.vline(cx, 4, 10, "mossmid")
            cv.set(cx + 1, 8, "lawn"); cv.set(cx - 1, 10, "lawn")
            cv.ellipse(cx, 3, 3, 3, "signalyellow")
            cv.ellipse(cx, 3, 1.4, 1.4, "sepia")
    else:  # corn
        for cx in (3, 8, 13):
            for k in range(13):
                cv.set(cx, 13 - k, "lawn" if k < 10 else "hay")
            cv.set(cx - 1, 8, "meadow"); cv.set(cx + 1, 6, "meadow"); cv.set(cx + 1, 5, "meadow")
    cv.outline(None, darken=2)
    save(cv, pid, (8, 13), None, NONE)


def scarecrow():
    cv = Canvas(20, 32)
    cv.vline(10, 8, 24, "barkmid")
    cv.hline(2, 12, 17, "bark")
    cv.rect(6, 11, 9, 10, "denimmid")
    cv.rect(6, 11, 9, 2, "plaidred")
    cv.ellipse(10, 6, 3, 3, "burlap")
    cv.rect(6, 1, 9, 3, "sepia"); cv.hline(4, 3, 13, "umber")
    cv.set(9, 6, "soot"); cv.set(11, 6, "soot")
    cv.set(2, 13, "hay"); cv.set(18, 13, "hay")
    cv.outline("trunkshadow")
    save(cv, "scarecrow", (10, 31), (8, 28, 5, 4), SIL(0.7))


def water_tower():
    cv = Canvas(36, 84)
    for x in (6, 28):
        cv.line(x, 30, x + (4 if x < 18 else -4), 83, "irondark")
    for y in range(36, 82, 9):
        cv.line(8, y, 28, y + 8, "iron")
        cv.line(28, y, 8, y + 8, "iron")
    cylinder(cv, 18, 4, 15, 4, 26, RAMPS["rust"])
    for y in range(4, 10):
        for x in range(3, 34):
            if cv.get(x, y):
                cv.set(x, y, rstep(RAMPS["tin"], 4 - (y - 4) * 0.5))
    save(cv, "water_tower", (18, 83), (8, 76, 20, 7), SIL(0.85), fadeBehind=True)


def generate():
    OUT.clear()
    tree_linden(); tree_birch(); tree_poplar(); tree_pine()
    tree_linden(21, "tree_linden_b"); tree_birch(22, "tree_birch_b")
    bush("bush_a", 31, 24, 18); bush("bush_b", 32, 18, 14)
    bush("bush_lilac", 33, 24, 20, flowers=["lavender", "violet", "mauve"])
    weeds("weed_clump", 41); weeds("weed_dry", 42, dry=True); reeds()
    lamp_post(); lamp_post("lamp_post_bright", radius=120, intensity=1.75, color=(1.0, 0.93, 0.78)); bench(); planter(); trash_urn(); notice_board(); sign_metal(); bus_stop(); phone_booth()
    lada("car_lada_white", "white"); lada("car_lada_red", "red"); lada("car_lada_blue", "blue")
    lada("car_lada_green", "green")
    kvass_barrel(); fence_concrete(); fence_metal(); fence_wood(); monument(); playground(); tire_planter()
    dumpster(); laundry_line(); power_pole()
    ticket_machine(); platform_canopy(); buffer_stop(); signal_light()
    smokestack(); tank(); pipe_rack(); gas_pipe_arch(); crane(); barrels(); tire_stack(); crate()
    crate_stack(); pallet_cans(); scrap_heap(); tripod(); console(); transformer()
    container("container_blue", "blue"); container("container_rust", "rust"); forklift()
    umbrella(); umbrella("beach_umbrella_b", "neonblue", "ivory"); lounger(); lifeguard(); rowboat()
    haystack(); tractor(); well(); crops("crop_cabbage", "cabbage"); crops("crop_sunflower", "sunflower")
    crops("crop_corn", "corn"); scarecrow(); water_tower()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/props.png")
    sheet(items, out, scale=3, cols=9)
    print("wrote", len(items), "->", out)
