"""The Town Aquarium (east end of the civic quarter): a grand two-storey exhibition hall.

A pale travertine entrance pavilion with a tall arched window into the whale hall,
a bronze whale-tail on the attic, long display tanks in both wings, porthole windows
upstairs and a glazed barrel-vault skylight over the hall. A night overlay
(`bld_aquarium_glow`) lights the sign and the tanks.

Called from buildings_civic.generate(); run that script to rebuild and preview.
"""
from __future__ import annotations

import math
import random

from buildings import Door, Spec, T, build
from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep
from shapes import text_center, text_width

AQUARIUM = Spec("bld_aquarium", w=21, d=7, floors=2, wall="plaster", wall_ramp=RAMPS["plaster_blue"], trim="ivory",
                roof="flat", ground_h=44, floor_h=40, bay=24, win_w=12, win_h=14,
                doors=[Door(10, "shop", canopy=False, lamp=False)], seed=53, grime=0.15, roof_props=False)
WATER = ["abyss", "navy", "deepwater", "harbor", "lagoon", "teal", "turquoise", "waterlight", "foam"]
TILE_BLUE = ["storm", "slateblue", "periwinkle", "horizon", "mist", "ice", "frost"]
TRAV = ["mortardark", "grout", "putty", "stucco", "plaster", "limewash", "ivory"]
BRONZE = ["thicket", "slategreen", "oxidized", "verdigris", "sage", "lichen"]
PAV = 58            # half-width of the entrance pavilion


# ---------------------------------------------------------------------- small pieces
def fish(cv: Canvas, x: int, y: int, body: str, fin: str, left: bool) -> None:
    """A 6x3 pixel fish: body, tail and an eye; faces left or right."""
    s = -1 if left else 1
    for dx in range(-2, 3):
        cv.set(x + dx * s, y, body)
    for dx in (-1, 0, 1):
        cv.set(x + dx * s, y - 1, body); cv.set(x + dx * s, y + 1, fin if dx else body)
    cv.set(x - 3 * s, y - 1, fin); cv.set(x - 3 * s, y + 1, fin); cv.set(x - 3 * s, y, fin)
    cv.set(x + 2 * s, y - 1, "abyss")


def tank(cv: Canvas, x0: int, y0: int, w: int, h: int, seed: int) -> None:
    """A big glazed display tank seen through the street window: light from above, weed, sand, fish."""
    rng = random.Random(seed)
    for y in range(y0, y0 + h):
        for x in range(x0, x0 + w):
            v = 6.6 - (y - y0) / h * 4.6 + (hash2(x // 3, y // 2, seed) - 0.5) * 0.6
            if (x * 2 + y) % 17 == 0 and y < y0 + h * 0.6:      # god rays
                v += 1.0
            cv.set(x, y, rstep(WATER, v + bayer(x, y) * 0.5))
    cv.hline(x0, y0, w, "foam")
    for x in range(x0, x0 + w):                                     # sand bed and pebbles
        sh = 2 + int(hash2(x // 4, 1, seed) * 2)
        for k in range(sh):
            cv.set(x, y0 + h - 1 - k, rstep(RAMPS["sand"], 3.5 + k * 0.5 + hash2(x, k, seed) * 1.2))
    for _ in range(w // 6):                                         # swaying weed
        wx = x0 + 2 + rng.randrange(w - 4)
        wh = rng.randrange(h // 3, h * 2 // 3)
        for k in range(wh):
            sx = wx + int(math.sin(k * 0.55 + wx) * 1.2)
            if x0 <= sx < x0 + w:
                cv.set(sx, y0 + h - 3 - k, "jade" if k % 3 else "emerald")
    for _ in range(max(2, w // 30)):                                # coral heads
        cx = x0 + 4 + rng.randrange(w - 8)
        for dx, dy in ((0, 0), (-1, -1), (1, -1), (0, -2), (-2, -2), (2, -3), (0, -3)):
            cv.set(cx + dx, y0 + h - 3 + dy, "coral" if dy % 2 else "salmon")
    palettes = (("signalyellow", "honey"), ("coral", "salmon"), ("white", "ice"), ("turquoise", "seafoam"))
    for i in range(w // 9):                                         # fish
        b, f = palettes[i % len(palettes)]
        fish(cv, x0 + 5 + rng.randrange(w - 10), y0 + 4 + rng.randrange(h - 12), b, f, rng.random() < 0.5)
    for _ in range(w // 5):                                         # bubbles
        bx = x0 + 1 + rng.randrange(w - 2)
        by = y0 + 2 + rng.randrange(h - 6)
        cv.set(bx, by, "foam"); cv.set(bx + 1, by - 3, "waterlight")


def shark_mark(cv: Canvas, x: int, y: int, body: str, belly: str) -> None:
    """A 13x6 side-on shark for banners (faces right)."""
    for dx in range(13):
        half = 2 if 2 < dx < 10 else 1
        for dy in range(-half, half + 1):
            cv.set(x + dx, y + dy, belly if dy > 0 and 3 < dx < 11 else body)
    for k in range(3):                                              # dorsal fin
        cv.set(x + 6 + k, y - 3 - (2 - k), body); cv.set(x + 6 + k, y - 3, body)
    cv.set(x + 6, y - 4, body); cv.set(x + 7, y - 4, body)
    for k in range(3):                                              # tail
        cv.set(x - 1 - k, y - 1 - k, body); cv.set(x - 1 - k, y + k, body)
    cv.set(x + 10, y - 1, "abyss")


def whale_mark(cv: Canvas, x: int, y: int, body: str, belly: str) -> None:
    """A 15x7 humpback for banners (faces right): rounded head, flipper, raised fluke."""
    for dx in range(15):
        half = 3 if 3 < dx < 12 else 2 if dx > 1 else 1
        for dy in range(-half + 1, half + 1):
            cv.set(x + dx, y + dy, belly if dy >= 2 and dx > 4 else body)
    cv.set(x + 8, y + 4, body); cv.set(x + 7, y + 5, body); cv.set(x + 9, y + 4, body)   # flipper
    for k in range(4):                                              # fluke flicked up
        cv.set(x - 1 - k, y - 1 - k // 2, body)
    cv.set(x - 4, y - 3, body); cv.set(x - 5, y - 3, body); cv.set(x - 3, y, body); cv.set(x - 4, y + 1, body)
    cv.set(x + 12, y - 1, "white")
    cv.set(x + 13, y - 3, "foam"); cv.set(x + 13, y - 5, "foam"); cv.set(x + 12, y - 6, "foam")   # spout


def octopus_mark(cv: Canvas, x: int, y: int, body: str, dark: str) -> None:
    """A 15x13 front-on octopus for the crest: domed mantle, eyes, curling arms."""
    cv.ellipse(x, y - 2, 5, 5, body)
    for dx in range(-4, 5):
        cv.set(x + dx, y + 3, dark if abs(dx) == 4 else body)
    cv.set(x - 2, y - 1, "white"); cv.set(x + 2, y - 1, "white")
    cv.set(x - 2, y, "abyss"); cv.set(x + 2, y, "abyss")
    cv.set(x - 2, y - 5, lighter(body)); cv.set(x - 1, y - 6, lighter(body))
    for i, a in enumerate((-1.0, -0.55, -0.15, 0.15, 0.55, 1.0)):
        px, py = x + a * 3, y + 3
        for k in range(7):
            px += math.sin(a * 1.4 + k * 0.5 * (1 if a > 0 else -1)) * 0.9 + a * 0.4
            py += 0.8
            cv.set(int(round(px)), int(round(py)), body if k < 5 else dark)


def porthole(cv: Canvas, cx: int, cy: int, r: int, seed: int) -> None:
    cv.ellipse(cx, cy, r + 2, r + 2, "brassdark")
    cv.ellipse(cx, cy, r + 1, r + 1, "brass")
    for y in range(cy - r, cy + r + 1):
        for x in range(cx - r, cx + r + 1):
            if (x - cx) ** 2 + (y - cy) ** 2 <= r * r:
                v = 6.0 - (y - cy + r) / (2 * r) * 4.0 + (1.2 if x - y == cx - cy - r // 2 else 0)
                cv.set(x, y, rstep(WATER, v))
    for a in range(0, 360, 45):                                     # rivets
        t = math.radians(a + 22)
        cv.set(int(round(cx + math.cos(t) * (r + 1.5))), int(round(cy + math.sin(t) * (r + 1.5))), "gold")
    if seed % 2:
        fish(cv, cx + (1 if seed % 4 == 1 else -1), cy + 1, "signalyellow", "honey", seed % 4 == 1)
    cv.set(cx - r // 2, cy - r // 2, "white"); cv.set(cx - r // 2 + 1, cy - r // 2 - 1, "frost")


def rotated(draw, w: int, h: int, clockwise: bool):
    """Draw an emblem into a w x h scratch canvas and return it turned a quarter turn."""
    tmp = Canvas(w, h)
    draw(tmp, w // 2, h // 2)
    out = Canvas(h, w)
    for y in range(h):
        for x in range(w):
            c = tmp.get(x, y)
            if c:
                if clockwise:
                    out.set(h - 1 - y, x, c)
                else:
                    out.set(y, w - 1 - x, c)
    return out


def banner(cv: Canvas, x: int, y: int, w: int, h: int, bg: str, trim: str, emblem) -> None:
    """A hanging cloth banner on a brass rod with a swallow-tail hem."""
    cv.hline(x - 2, y, w + 4, "brass"); cv.set(x - 2, y, "gold"); cv.set(x + w + 1, y, "brassdark")
    for yy in range(y + 1, y + h):
        for xx in range(x, x + w):
            hem = yy - (y + h - 4)
            if hem > 0 and abs(xx - (x + w // 2)) < hem * 1.4:
                continue                                            # swallow-tail notch
            c = bg
            if xx in (x, x + w - 1) or yy == y + 1:
                c = trim
            elif xx == x + 1:
                c = lighter(bg)
            elif xx == x + w - 2:
                c = darker(bg)
            cv.set(xx, yy, c)
    mark = emblem()
    cv.blit(mark, x + (w - mark.w) // 2, y + (h - 4 - mark.h) // 2 + 1)


# ---------------------------------------------------------------------- parts of the building
def skylight(cv: Canvas, W: int, fy: int) -> None:
    """A glazed barrel vault running across the roof, ribbed, with the hall's blue glow under it."""
    x0, x1 = 26, W - 26
    y0, y1 = 22, fy - 30
    for y in range(y0, y1):
        t = (y - y0) / max(1, y1 - y0 - 1)          # 0 at the back eave, 1 at the front eave
        bulge = math.sin(t * math.pi)
        for x in range(x0, x1):
            v = 2.6 + bulge * 2.6 - (0.9 if t > 0.55 else 0) + (hash2(x // 5, y // 3, 7) - 0.5) * 0.5
            if (x - x0) % 14 in (0, 1):
                c = "silver" if (x - x0) % 14 == 0 else "steel"
            else:
                c = rstep(RAMPS["glass"], v + bayer(x, y) * 0.4)
                if t < 0.45 and (x + y * 2) % 23 == 0:
                    c = "frost"                                     # glints on the upper curve
            cv.set(x, y, c)
    for y in (y0, y1 - 1):
        cv.hline(x0 - 1, y, x1 - x0 + 2, "steel")
    cv.hline(x0 - 1, y0 + (y1 - y0) // 2, x1 - x0 + 2, "silver")    # crown rib
    cv.vline(x0 - 1, y0, y1 - y0, "steeldark"); cv.vline(x1, y0, y1 - y0, "steeldark")
    for x in range(x0 - 1, x1 + 1):                                 # kerb shadow on the tar
        for k in range(1, 4):
            if bayer(x, k) < 1 - k * 0.28:
                cv.set(x, y1 + k, darker(cv.get(x, y1 + k)))


def roof_units(cv: Canvas, W: int, fy: int) -> None:
    """Pumps and filter housings at both ends of the roof (an aquarium hums)."""
    from shapes import box
    for (x, y) in ((8, 8), (W - 22, 8)):
        box(cv, x, y, 14, 8, 8, ["ashtray", "warmgrey", "mortardark", "grout", "putty", "stucco"], top_i=3)
        cv.rect(x + 3, y + 10, 8, 3, "graphite")
    for (x, y) in ((10, fy - 26), (W - 18, fy - 26)):
        box(cv, x, y, 8, 4, 5, RAMPS["tin"], top_i=3)
    for x in (W // 2 - 60, W // 2 + 54):                            # ventilation mushrooms
        cv.ellipse(x, 14, 3, 2, "lead"); cv.ellipse(x, 13, 3, 2, "tin"); cv.vline(x, 15, 3, "steeldark")


def whale_tail(cv: Canvas, cx: int, base: int) -> None:
    """A bronze humpback fluke rising out of stone waves on the attic."""
    for x in range(cx - 18, cx + 19):                               # stone wave plinth
        top = base - 4 - int(round(math.sin((x - cx) * 0.45) * 1.2))
        for y in range(top, base + 1):
            cv.set(x, y, rstep(TRAV, 5.6 - (y - top) * 0.7 + (0.6 if x < cx else 0)))
        cv.set(x, top, "white" if (x - cx) % 5 else "frost")
    stem_top = base - 20
    for y in range(stem_top, base - 3):                             # the tail stock
        t = (y - stem_top) / 17
        half = 2 + int(t * 2.5)
        for x in range(cx - half, cx + half + 1):
            v = 3.8 - (x - cx + half) / (2 * half + 1) * 2.2 + (0.5 if y < stem_top + 4 else 0)
            cv.set(x, y, rstep(BRONZE, v))
    span = 22
    for dx in range(-span, span + 1):                               # the flukes
        a = abs(dx) / span
        top = stem_top - 3 - int(round(6 * a ** 1.3))
        bot = stem_top + 3 - int(round(9 * a ** 2.2))
        if abs(dx) <= 1:
            top += 2                                                # median notch
        for y in range(top, bot + 1):
            edge = y == top or y == bot or abs(dx) == span
            v = (4.6 if dx < 0 else 3.0) - (y - top) * 0.25 - (1.4 if edge else 0)
            if y == top and dx < 0:
                v = 5.2
            cv.set(cx + dx, y, rstep(BRONZE, v))
        if a > 0.3 and (dx * 3) % 7 == 0:
            cv.set(cx + dx, bot, "thicket")                         # scalloped trailing edge
    for k in range(4):                                              # water spilling off the tips
        for sx in (cx - span + 1, cx + span - 1):
            cv.set(sx + (1 if sx > cx else -1) * (k // 2), stem_top - 9 + k * 3, "waterlight" if k % 2 else "foam")


def attic(cv: Canvas, cx: int, fy: int) -> int:
    """The pavilion's raised attic carrying the big sign."""
    x0, x1 = cx - PAV, cx + PAV
    top = fy - 12
    for y in range(top, fy + 18):
        for x in range(x0, x1):
            slab = ((y - top) // 7 + (x - x0) // 16) % 2
            v = 4.3 + slab * 0.4 + (hash2(x // 3, y // 2, 61) - 0.5) * 0.6
            if (y - top) % 7 == 0 or (x - x0) % 16 == 0:
                v = 2.4
            cv.set(x, y, rstep(TRAV, v))
    cv.hline(x0 - 2, top - 1, x1 - x0 + 4, "ivory"); cv.hline(x0 - 2, top, x1 - x0 + 4, "limewash")
    cv.hline(x0 - 2, top + 1, x1 - x0 + 4, "putty")
    # the sign panel
    sw = text_width("AQUARIUM", 2) + 30
    sx = cx - sw // 2
    cv.rect(sx, top + 4, sw, 18, "navy")
    cv.frame(sx - 1, top + 3, sw + 2, 20, "brass"); cv.frame(sx - 2, top + 2, sw + 4, 22, "brassdark")
    for x in range(sx, sx + sw):                                    # little waves along the foot
        if (x - sx) % 6 < 3:
            cv.set(x, top + 20, "harbor")
    text_center(cv, cx, top + 8, "AQUARIUM", "foam", shadow="harbor", scale=2)
    fish(cv, sx + 7, top + 12, "turquoise", "seafoam", False)
    fish(cv, sx + sw - 8, top + 12, "turquoise", "seafoam", True)
    return top


def arch_window(cv: Canvas, cx: int, y0: int, y1: int) -> None:
    """Tall arched window into the whale hall: deep water, light shafts, a passing whale."""
    hw = 32
    ry = 13
    def inside(x, y):
        if y < y0 + ry:
            return ((x - cx) / hw) ** 2 + ((y - (y0 + ry)) / ry) ** 2 <= 1
        return abs(x - cx) <= hw
    for y in range(y0 - 3, y1 + 1):                                 # stone surround
        for x in range(cx - hw - 4, cx + hw + 5):
            if not inside(x, y) and (((x - cx) / (hw + 4)) ** 2 + ((y - (y0 + ry)) / (ry + 3)) ** 2 <= 1
                                     if y < y0 + ry else abs(x - cx) <= hw + 4):
                cv.set(x, y, "ivory" if x < cx else "limewash")
    for y in range(y0, y1):
        for x in range(cx - hw, cx + hw + 1):
            if not inside(x, y):
                continue
            v = 6.5 - (y - y0) / (y1 - y0) * 3.0 + (hash2(x // 4, y // 3, 9) - 0.5) * 0.5
            if (x - y // 2) % 19 in (0, 1) and y < y0 + (y1 - y0) * 0.7:
                v += 0.9                                            # light shafts
            cv.set(x, y, rstep(WATER, v + bayer(x, y) * 0.45))
    # the whale: long body to the left, fluke trailing right
    wy = y0 + 9
    for dx in range(-26, 22):
        t = (dx + 26) / 48
        half = int(round(5.5 * math.sin(min(1.0, t * 1.25) * math.pi * 0.62) + (1 if t < 0.2 else 0)))
        for dy in range(-half, half + 1):
            c = "abyss" if dy < -half + 2 else "navy" if dy < half - 1 else "denimmid"
            if dy >= half - 1 and t < 0.65 and dx % 2 == 0:
                c = "slateblue"                                     # throat grooves
            cv.set(cx + dx, wy + dy, c)
    cv.set(cx - 21, wy - 2, "abyss")
    for k in range(5):                                              # flipper
        cv.set(cx - 12 + k, wy + 5 + k // 2, "navy")
    for k in range(6):                                              # fluke
        cv.set(cx + 22 + k // 2, wy - k, "navy"); cv.set(cx + 22 + k // 2, wy + k, "navy")
    for (fx, fy_, b, f) in ((cx - 20, y0 + 10, "signalyellow", "honey"), (cx + 16, y0 + 14, "white", "ice"),
                            (cx + 8, y1 - 10, "coral", "salmon"), (cx - 26, y1 - 14, "turquoise", "seafoam")):
        fish(cv, fx, fy_, b, f, fx > cx)
    for x in range(cx - hw + 8, cx + hw, 16):                       # glazing bars
        for y in range(y0, y1):
            if inside(x, y):
                cv.set(x, y, "bone")
    for x in range(cx - hw, cx + hw + 1):                           # transom at the arch spring
        cv.set(x, y0 + ry, "bone")
    for y in range(y0, y0 + ry):                                    # crisp arch rim
        for x in range(cx - hw, cx + hw + 1):
            if inside(x, y) and not inside(x, y - 1):
                cv.set(x, y, "bone")
    cv.hline(cx - hw - 4, y1, 2 * hw + 9, "putty")


def wing(cv: Canvas, x0: int, x1: int, fy: int, gy: int, bottom: int, seed: int) -> None:
    """One exhibition wing: portholes and a wave frieze upstairs, a long display tank below."""
    for y in range(fy + 6, gy):
        for x in range(x0, x1):
            v = 4.2 + (hash2(x // 2, y // 2, seed) - 0.5) * 0.5 - (0.6 if y > gy - 3 else 0)
            cv.set(x, y, rstep(RAMPS["plaster_blue"], v + bayer(x, y) * 0.3))
    for x in range(x0, x1):                                         # running-wave frieze
        k = (x - x0) % 12
        wy = gy - 7 + (0 if k < 4 else 1 if k < 6 else 2 if k < 8 else 1 if k < 10 else 0)
        for y in range(wy, gy - 2):
            cv.set(x, y, "teal" if y == wy else "harbor")
        if k in (2, 3):
            cv.set(x, wy - 1, "foam")
    cv.hline(x0, gy - 2, x1 - x0, "ivory"); cv.hline(x0, gy - 1, x1 - x0, "ice")
    n = 4
    pitch = (x1 - x0) // n
    for i in range(n):
        px = x0 + pitch // 2 + i * pitch
        porthole(cv, px, fy + 22, 7, seed + i)
    for i in range(n - 1):                                          # shell medallions between them
        mx = x0 + pitch + i * pitch
        for dy in range(4):
            for dx in range(-dy, dy + 1):
                cv.set(mx + dx, fy + 18 + dy, "seafoam" if (dx + dy) % 2 else "frost")
        cv.hline(mx - 3, fy + 22, 7, "teal")
    # ground floor tiles
    for y in range(gy, bottom):
        for x in range(x0, x1):
            v = 4.9 - (1.0 if (x % 8 == 0 or (y - gy) % 4 == 0) else 0) + \
                (hash2(x // 8, (y - gy) // 4, seed + 1) - 0.5) * 0.5
            cv.set(x, y, rstep(TILE_BLUE, v))
    tx0, tx1 = x0 + 8, x1 - 8
    tw = tx1 - tx0
    cv.rect(tx0 - 3, gy + 5, tw + 6, 33, "steeldark")
    cv.hline(tx0 - 3, gy + 5, tw + 6, "steel")
    tank(cv, tx0, gy + 7, tw, 29, seed + 7)
    for k in range(1, 4):                                           # mullions
        cv.vline(tx0 + tw * k // 4, gy + 7, 29, "steel")
    cv.hline(tx0 - 3, gy + 36, tw + 6, "silver")
    cv.hline(tx0 - 2, gy + 37, tw + 4, "steel")
    for k in range(1, 3):                                           # inner shadow from the frame top
        for x in range(tx0, tx1):
            if bayer(x, k) < 0.55 - k * 0.15:
                cv.set(x, gy + 6 + k, darker(cv.get(x, gy + 6 + k)))
    for x in range(tx0 - 3, tx1 + 3):                               # plinth under the glass
        for y in range(gy + 38, bottom):
            cv.set(x, y, "slateblue" if y == gy + 38 else "storm" if (x // 6) % 2 else "slateblue")


def pavilion(cv: Canvas, cx: int, fy: int, gy: int, bottom: int) -> None:
    x0, x1 = cx - PAV, cx + PAV
    for y in range(fy + 18, bottom):                                # travertine body
        for x in range(x0, x1):
            slab = ((y - fy) // 8 + (x - x0) // 14) % 2
            v = 4.5 + slab * 0.4 + (hash2(x // 3, y // 2, 62) - 0.5) * 0.6
            if (y - fy) % 8 == 0 or (x - x0) % 14 == 0:
                v = 2.8
            cv.set(x, y, rstep(TRAV, v))
    for x in (x0, x1 - 5):                                          # pilasters at the corners
        for y in range(fy - 11, bottom):
            for k in range(5):
                cv.set(x + k, y, ("white", "ivory", "limewash", "plaster", "putty")[k])
    for y in range(fy - 11, bottom):                                # cast shadow onto the right wing
        for k in range(5):
            if bayer(x1 + k, y) < 0.8 - k * 0.15:
                cv.set(x1 + k, y, darker(cv.get(x1 + k, y)))
    arch_window(cv, cx, fy + 21, gy + 2)
    # banners either side of the arch: whales left, sharks right
    banner(cv, cx - 51, fy + 21, 12, 38, "navy", "gold",
           lambda: rotated(lambda c, x, y: whale_mark(c, x - 7, y, "ice", "white"), 24, 14, True))
    banner(cv, cx + 39, fy + 21, 12, 38, "teal", "gold",
           lambda: rotated(lambda c, x, y: shark_mark(c, x - 6, y, "silver", "white"), 22, 12, False))
    # entrance: three glass doors between stone piers
    dy0 = gy + 12
    for i, dx in enumerate((-33, -11, 11)):
        for y in range(dy0, bottom):
            for x in range(cx + dx, cx + dx + 22):
                cv.set(x, y, rstep(RAMPS["glass"], 4.6 - (y - dy0) * 0.05 + ((x + y) % 9 == 2) * 1.5))
        cv.vline(cx + dx + 11, dy0, bottom - dy0, "teal")
        cv.frame(cx + dx, dy0, 22, bottom - dy0, "teal")
        cv.hline(cx + dx + 8, dy0 + 14, 2, "brass"); cv.hline(cx + dx + 13, dy0 + 14, 2, "brass")
    for x in (cx - 35, cx + 33):
        cv.rect(x, dy0 - 2, 3, bottom - dy0 + 2, "putty")
    # scalloped canopy over the doors
    for x in range(cx - 44, cx + 45):
        d = abs(x - cx)
        top = gy + 1 + d * d // 500
        for y in range(top, gy + 8):
            cv.set(x, y, "seafoam" if (x // 5) % 2 else "turquoise")
        cv.set(x, top, "frost")
        if (x - cx) % 5 == 0:
            cv.set(x, gy + 8, "teal")
    for k in range(1, 4):
        for x in range(cx - 43, cx + 44):
            c = cv.get(x, gy + 8 + k)
            if c and bayer(x, k) < 0.75 - k * 0.12:
                cv.set(x, gy + 8 + k, darker(c))
    # a bronze-red octopus perched on the canopy, arms spilling over its edge
    octopus_mark(cv, cx, gy - 2, "coral", "crimson")
    # hours plaques and lanterns
    for px in (cx - 52, cx + 44):
        cv.rect(px, gy + 16, 8, 11, "white"); cv.frame(px, gy + 16, 8, 11, "teal")
        for yy in (18, 20, 22, 24):
            cv.hline(px + 2, gy + yy, 4, "harbor")
    for lx in (cx - 40, cx + 39):
        cv.rect(lx, gy + 12, 3, 5, "brassdark"); cv.rect(lx, gy + 13, 3, 3, "lamplight")
    # wide stone steps
    for k in range(4):
        cv.hline(cx - 46 + k * 2, bottom + k, 92 - 4 * k, ("stonelight", "stone", "coolgrey", "gunsmoke")[k])


# ---------------------------------------------------------------------- the building
def aquarium() -> None:
    from buildings_civic import save_building, save_overlay
    s = AQUARIUM
    cv, fh = build(s)
    W = cv.w
    fy = s.d * T
    gy = fy + fh - s.ground_h
    cx = s.doors[0].col * T + T // 2
    bottom = fy + fh - 4
    skylight(cv, W, fy)
    roof_units(cv, W, fy)
    wing(cv, 0, cx - PAV, fy, gy, bottom, 70)
    wing(cv, cx + PAV, W, fy, gy, bottom, 80)
    pavilion(cv, cx, fy, gy, bottom)
    top = attic(cv, cx, fy)
    whale_tail(cv, cx, top - 2)
    for x in (2, W - 3):                                            # downpipes at the ends
        cv.vline(x, fy + 4, fh - 6, "lead"); cv.vline(x + 1, fy + 4, fh - 6, "steel")
    H = cv.h
    lights = [{"offset": [x, -(H - (gy + 20))], "radius": 72, "color": [0.4, 0.82, 1.0],
               "intensity": 0.85, "nightOnly": True, "flicker": {"amp": 0.05, "speed": 1.1}}
              for x in (cx - 112, cx + 112)]
    lights.append({"offset": [cx, -(H - (gy - 4))], "radius": 96, "color": [0.45, 0.8, 1.0],
                   "intensity": 0.8, "nightOnly": True})
    save_building(cv, s.id, s.d, fh, lights=lights)

    # night: the sign letters, the arch window and the tanks glow
    glow = Canvas(W, H)
    def keep(x0, y0, w, h, pred=lambda c: True):
        for y in range(y0, y0 + h):
            for x in range(x0, x0 + w):
                c = cv.get(x, y)
                if c and pred(c):
                    glow.set(x, y, c)
    sw = text_width("AQUARIUM", 2) + 30
    keep(cx - sw // 2, top + 4, sw, 18, lambda c: c in ("foam", "turquoise", "seafoam", "abyss"))
    keep(cx - 32, fy + 21, 65, gy + 2 - fy - 21, lambda c: c in WATER or c in ("navy", "denimmid", "slateblue"))
    for x0 in (8, cx + PAV + 8):
        keep(x0, gy + 7, cx - PAV - 16, 29)
    save_overlay(glow, "bld_aquarium_glow", hours=(19, 6))


def generate() -> list:
    import buildings_civic as bc
    start = len(bc.OUT)
    aquarium()
    items = bc.OUT[start:]
    del bc.OUT[start:]
    return items
