"""Aquarium curiosities: jellyfish bells, a comb jelly, river plants and roots, river fish.

Jelly bells are drawn upright, rim along the bottom row, in three pulse frames:
`<id>` relaxed (widest, flattest), `<id>_1` half-closed and `<id>_2` contracted (narrow,
tall, the rim pinched in). Tentacles, oral arms, the comb jelly's cilia and the electric
eel are drawn in code; garden eels too. Fish face RIGHT like the other aquarium sprites.

Run:  python3 sprites_aquarium_curios.py [preview.png]
"""
from __future__ import annotations

import math
import random

from pix import Canvas, bayer, hash2, rstep, write_sprite
from sprites_aquarium import oval, outline, poly

OUT: list[tuple[str, Canvas]] = []


def save(cv: Canvas, sid: str) -> None:
    write_sprite(cv, sid)
    OUT.append((sid, cv))


# ---------------------------------------------------------------------- jelly bells
# (rx share of half-width, ry share of half-width, rim pinch) per pulse frame
FRAMES = ((0.97, 0.50, 0.0), (0.86, 0.64, 0.08), (0.74, 0.80, 0.2))


def bell(w: int, frame: int, scallop: int = 0):
    """Yields (x, y, edge, u, t) for every pixel of the bell: u -1..1 across, t 0 apex..1 rim."""
    fx, fy, pinch = FRAMES[frame]
    h = int(math.ceil(FRAMES[2][1] * w / 2)) + 2
    cx = (w - 1) / 2
    rx = fx * w / 2
    ry = fy * w / 2
    rim = h - 1
    top = rim - ry

    def half(y: int) -> float:
        if y < top or y > rim:
            return -1.0
        t = (y - top) / max(1.0, ry)
        k = 1 - (1 - t) ** 2
        hw = rx * math.sqrt(max(0.0, k))
        return hw * (1 - pinch * t ** 3)

    pts = {}
    for y in range(h):
        hw = half(y)
        if hw <= 0:
            continue
        for x in range(w):
            u = (x - cx) / hw
            if abs(u) > 1:
                continue
            if scallop and y >= rim - 1:
                # a lobed margin: notches between the lobes
                if math.cos(u * math.pi * scallop / 2) < -0.6:
                    continue
            pts[(x, y)] = (u, (y - top) / max(1.0, ry))
    out = []
    for (x, y), (u, t) in pts.items():
        edge = any((x + dx, y + dy) not in pts for dx, dy in ((1, 0), (-1, 0), (0, -1)))
        out.append((x, y, edge, u, t))
    return h, out


def jelly(sid: str, w: int, ramp: list[str], rim: str, decorate=None, scallop: int = 0) -> None:
    """Three pulse frames of a translucent bell. ramp: dark..light; rim: the glassy edge."""
    for f in range(3):
        h, pts = bell(w, f, scallop)
        cv = Canvas(w, h)
        for x, y, edge, u, t in pts:
            # glassy: brighter at the dome top and edges, a darker band of subumbrella below
            v = 2.0 + (1 - t) * 1.2 - abs(u) * 0.4 + (0.7 if t > 0.72 else 0) * -1
            if u < -0.2 and t < 0.45:
                v += 0.9                                     # light from the upper left
            cv.set(x, y, rim if edge else rstep(ramp, v + bayer(x, y) * 0.5))
        if decorate:
            decorate(cv, w, h, f, {(x, y): (u, t) for x, y, _, u, t in pts})
        save(cv, sid if f == 0 else f"{sid}_{f}")


def radial(cv, pts, k: float, width: float, color: str, t0: float = 0.15) -> None:
    for (x, y), (u, t) in pts.items():
        if t < t0:
            continue
        a = math.asin(max(-1.0, min(1.0, u)))
        if (a * k / math.pi) % 1 < width:
            cv.set(x, y, color)


def moon_gonads(cv, w, h, f, pts):
    # four horseshoe gonads, seen from the side as three arcs across the dome
    cy = h - 1 - (FRAMES[f][1] * w / 2) * 0.45
    for cx, r in ((w * 0.3, w * 0.11), (w * 0.5, w * 0.13), (w * 0.7, w * 0.11)):
        for i in range(14):
            a = math.pi * (0.1 + i / 13 * 1.8)
            x, y = int(round(cx + math.cos(a) * r)), int(round(cy + math.sin(a) * r * 0.7))
            if (x, y) in pts:
                cv.set(x, y, "lavender" if i % 4 else "pinklight")
    for x in range(w):
        if (x, h - 1) in pts and x % 2 == 0:
            cv.set(x, h - 1, "frost")


def nettle_stripes(cv, w, h, f, pts):
    radial(cv, pts, 7, 0.3, "cinnamon")
    for (x, y), (u, t) in pts.items():
        if t > 0.85:
            cv.set(x, y, "sienna")


def lagoon_spots(cv, w, h, f, pts):
    rng = random.Random(5)
    for (x, y), (u, t) in sorted(pts.items()):
        if t < 0.8 and rng.random() < 0.14 and abs(u) < 0.85:
            cv.set(x, y, "ivory")


def flower_hat(cv, w, h, f, pts):
    radial(cv, pts, 8, 0.18, "wine", t0=0.25)
    tips = ["neonpink", "neongreen", "signalyellow", "neonpink", "neoncyan"]
    rng = random.Random(9)
    # short tentacles coiled up over the bell, each with a fluorescent tip
    for i in range(7):
        u = -0.85 + i * 0.28
        for (x, y), (pu, t) in pts.items():
            if abs(pu - u) < 0.08 and t > 0.4 and (y + i) % 3 == 0:
                cv.set(x, y, "umber")
        tx = int(round((w - 1) / 2 + u * w * FRAMES[f][0] / 2 * 0.9))
        ty = h - 1 - int(FRAMES[f][1] * w / 2 * (0.45 + rng.random() * 0.25))
        if (tx, ty) in pts:
            cv.set(tx, ty, tips[i % len(tips)])


def crystal_canals(cv, w, h, f, pts):
    radial(cv, pts, 11, 0.12, "white", t0=0.3)
    for x in range(w):
        if (x, h - 1) in pts and x % 3 == 1:
            cv.set(x, h - 1, "seafoam")


def lion_folds(cv, w, h, f, pts):
    radial(cv, pts, 8, 0.2, "maroon", t0=0.35)
    for (x, y), (u, t) in pts.items():
        if t < 0.3 and abs(u) < 0.4:
            cv.set(x, y, "salmon" if bayer(x, y) > 0.5 else "coral")


def comb_jelly() -> None:
    """A glassy sea gooseberry: the eight comb rows are drawn over it in code."""
    w, h = 11, 16
    cv = Canvas(w, h)
    cv.ellipse(5, 8, 4.8, 7.4, lambda x, y, dx, dy: "frost" if abs(dx) > 0.8 or dy < -0.85 else
               rstep(["mist", "ice", "frost"], 1.2 - dx * 0.8 + bayer(x, y) * 0.5))
    for y in range(4, 13):                                       # the gut, faintly pink
        cv.set(5, y, "pinklight" if y % 3 else "lavender")
    cv.set(4, 13, "lavender"); cv.set(6, 13, "lavender")
    save(cv, "aq_comb")


# ---------------------------------------------------------------------- river
LEAF = ["thicket", "emerald", "leafmid", "leaf", "leaflight", "applegreen"]


def sword_plant(sid: str, w: int, h: int, seed: int, leaves: int) -> None:
    """Amazon sword: a rosette of long lance-shaped leaves fanning up from the gravel."""
    cv = Canvas(w, h)
    rng = random.Random(seed)
    base = ((w - 1) / 2, h - 1)
    order = sorted(range(leaves), key=lambda i: abs(i - (leaves - 1) / 2), reverse=True)
    for i in order:
        a = math.pi / 2 + (i - (leaves - 1) / 2) / leaves * 2.2 + rng.uniform(-0.1, 0.1)
        length = h * rng.uniform(0.6, 0.95) * (1 - abs(math.cos(a)) * 0.25)
        bend = rng.uniform(-0.25, 0.25) - math.cos(a) * 0.5
        n = int(length)
        for k in range(n):
            s = k / n
            ang = a - bend * s * s * (1 if math.cos(a) > 0 else -1)
            x = base[0] + math.cos(a) * k * 0.6 + math.cos(ang) * k * 0.4
            y = base[1] - math.sin(a) * k * 0.65 - math.sin(ang) * k * 0.35
            half = 0.4 + math.sin(min(1.0, s * 1.15) * math.pi) * (2.6 if s > 0.15 else 0.6)
            nx, ny = -math.sin(ang), -math.cos(ang)
            for d in range(-int(half), int(half) + 1):
                px, py = int(round(x + nx * d)), int(round(y + ny * d))
                lit = 2.4 + s * 1.5 - (d / max(1, half)) * 0.9 + bayer(px, py) * 0.2
                cv.set(px, py, rstep(LEAF, lit))
            cv.set(int(round(x)), int(round(y)), rstep(LEAF, 3.6 + s))  # midrib
    save(cv, sid)


def branch(cv: Canvas, x: float, y: float, ang: float, length: float, thick: float, rng, ramp, droop=0.0):
    path = []
    for k in range(int(length)):
        x += math.cos(ang); y -= math.sin(ang)
        path.append((x, y))
        ang += rng.uniform(-0.08, 0.08) - droop
        r = thick * (1 - k / length * 0.6)
        for dy in range(-int(r), int(r) + 1):
            for dx in range(-int(r), int(r) + 1):
                if dx * dx + dy * dy <= r * r + 0.5:
                    lit = 3.4 - (dy / max(1.0, r)) * 1.6 + (hash2(int(x + dx) // 2, int(y + dy), 3) - 0.5)
                    cv.set(int(round(x + dx)), int(round(y + dy)), rstep(ramp, lit + bayer(int(x + dx), int(y + dy)) * 0.5))
    return path


BARK = ["void", "trunkshadow", "bark", "barkmid", "sepia", "barklight"]


def driftwood() -> None:
    """A drowned tree limb lying across the riverbed with two stubs reaching up."""
    w, h = 140, 46
    cv = Canvas(w, h)
    rng = random.Random(14)
    limb = branch(cv, 2, h - 8, math.radians(10), 128, 4.2, rng, BARK, droop=0.002)
    for at, sa, sl in ((40, 72, 30), (84, 108, 24), (112, 60, 16)):
        sx, sy = limb[at]
        branch(cv, sx, sy - 2, math.radians(sa), sl, 2.2, rng, BARK)
    for _ in range(40):                                          # moss and biofilm
        x, y = rng.randrange(w), rng.randrange(h)
        if cv.get(x, y) and cv.get(x, y) not in ("void",):
            cv.set(x, y, rng.choice(["olive", "mossdark", "mossmid"]))
    outline(cv, lambda c: "void", sides=("l", "r", "b"))
    save(cv, "aq_driftwood")


def roots() -> None:
    """Roots of a flooded-forest tree hanging down from the surface."""
    w, h = 150, 96
    cv = Canvas(w, h)
    rng = random.Random(21)
    for i in range(9):
        x0 = 8 + i * 16 + rng.uniform(-5, 5)
        length = rng.uniform(h * 0.45, h * 0.98)
        x, y, ang = x0, -2.0, -math.pi / 2 + rng.uniform(-0.25, 0.25)
        thick = rng.uniform(1.4, 3.0)
        for k in range(int(length)):
            x += math.cos(ang); y -= math.sin(ang)
            ang += rng.uniform(-0.12, 0.12) + (-math.pi / 2 - ang) * 0.06
            r = thick * (1 - k / length * 0.85)
            for dx in range(-int(r + 0.5), int(r + 0.5) + 1):
                cv.set(int(round(x + dx)), int(round(y)), rstep(BARK, 2.8 + dx / max(1.0, r) * 1.2 + bayer(int(x + dx), int(y)) * 0.5))
            if k > 10 and rng.random() < 0.05:                    # rootlets
                rx, ry, ra = x, y, ang + rng.choice((-0.9, 0.9))
                for _ in range(rng.randrange(4, 10)):
                    rx += math.cos(ra); ry -= math.sin(ra); ra += (-math.pi / 2 - ra) * 0.15
                    cv.set(int(round(rx)), int(round(ry)), "bark")
    save(cv, "aq_roots")


def leaf_litter() -> None:
    w, h = 56, 9
    cv = Canvas(w, h)
    rng = random.Random(33)
    ramp = ["peat", "umber", "sienna", "cinnamon", "caramel", "ochre"]
    for _ in range(16):
        cx, cy = rng.uniform(4, w - 4), rng.uniform(3, h - 2)
        rx, ry = rng.uniform(2.5, 4.5), rng.uniform(1.0, 1.8)
        base = rng.uniform(1.5, 4.0)
        cv.ellipse(cx, cy, rx, ry, lambda x, y, dx, dy, b=base: rstep(ramp, b - dy * 0.8 + bayer(x, y) * 0.5))
        cv.hline(int(cx - rx + 1), int(round(cy)), int(rx * 2 - 1), ramp[max(0, int(base) - 1)])
    save(cv, "aq_leaf_litter")


def tetra(cv):
    """Cardinal tetra: a neon blue-green stripe over a red belly."""
    oval(cv, 3.5, 2, 3.2, 1.6, ["olive", "khaki", "hay"])
    for x in range(1, 7):
        cv.set(x, 1, "neoncyan" if x % 3 else "neonblue")
        cv.set(x, 2, "signalred" if x < 6 else "neonblue")
        if cv.get(x, 3):
            cv.set(x, 3, "crimson")
    cv.set(0, 1, "khaki"); cv.set(0, 3, "khaki"); cv.set(6, 1, "void")


def discus(cv):
    """Discus: a round disc, turquoise with wavy brown bars."""
    oval(cv, 6, 6, 5.5, 5.5, ["sienna", "cinnamon", "caramel", "apricot"])
    for y in range(12):
        for x in range(12):
            if cv.get(x, y) and math.sin(y * 1.3 + math.sin(x * 0.9) * 1.4) > 0.35:
                cv.set(x, y, "turquoise" if y < 6 else "teal")
    for y in range(3, 10):
        if cv.get(4, y):
            cv.set(4, y, "umber")
    cv.set(9, 5, "signalred"); cv.set(10, 5, "void")
    poly(cv, [(0, 4), (-1, 6), (0, 8), (1, 6)], "sienna")


def fish(sid: str, w: int, h: int, draw) -> None:
    cv = Canvas(w, h)
    draw(cv)
    save(cv, sid)


def river_rock(sid: str, w: int, h: int, seed: int) -> None:
    from sprites_aquarium import rock
    import sprites_aquarium
    rock(sid, w, h, seed, ["void", "peat", "umber", "soildark", "mud", "soil", "sepia"],
         flecks=("olive", "mossdark", "reed"), density=5)
    OUT.append(sprites_aquarium.OUT[-1])


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    jelly("aq_jelly_moon", 22, ["periwinkle", "horizon", "mist", "ice", "frost"], "frost", moon_gonads)
    jelly("aq_jelly_nettle", 24, ["sienna", "burntorange", "amber", "saffron", "apricot"], "apricot", nettle_stripes)
    jelly("aq_jelly_lagoon", 18, ["olive", "reed", "khaki", "hay", "cream"], "cream", lagoon_spots)
    jelly("aq_jelly_flower", 18, ["mauve", "lavender", "mist", "frost"], "frost", flower_hat)
    jelly("aq_jelly_crystal", 20, ["horizon", "mist", "ice", "frost", "white"], "white", crystal_canals)
    jelly("aq_jelly_lion", 30, ["oxblood", "maroon", "crimson", "coral", "salmon"], "salmon", lion_folds, scallop=8)
    comb_jelly()
    sword_plant("aq_sword_plant", 34, 44, 3, 11)
    sword_plant("aq_sword_small", 20, 26, 8, 7)
    driftwood(); roots(); leaf_litter()
    river_rock("aq_river_rock_big", 70, 30, 31)
    river_rock("aq_river_rock_small", 30, 14, 32)
    fish("aq_fish_tetra", 7, 4, tetra)
    fish("aq_fish_discus", 12, 12, discus)
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/aquarium_curios.png")
    sheet(items, out, scale=4, cols=6, bg=(20, 40, 70))
    print("wrote", len(items), "->", out)
