"""Como Tap props: exterior patio & corner signs, plus big interior bar, dining, games & karaoke.

Faithfully crafted from the Como Tap reference photos:
  - Exterior patio tables with red & blue umbrellas, corner STOP + bus sign, red fire hydrant
  - Weathered forest-green slatted chairs, black vinyl wall banquettes, walnut & cream tables
    with metal condiment caddies & upright menus, dark wood pillar & entry divider railing
  - Long golden-oak L-shaped tap bar with chrome multi-tap draft towers, backlit bottle shelves,
    glass-door beer cooler, chalkboard menu & warm burger kitchen pass-through
  - Photo gallery walls, large vintage mural, glowing beer-guitar neon, retro beach poster,
    warm draped fairy string lights, trio of crimson tavern lamps
  - Twin glowing electronic dartboard cabinets, green-felt pool table, karaoke stage, mic, TV & cart

Run: python3 props_como_tap.py [preview.png]
"""
from __future__ import annotations

import math
import random
from pathlib import Path

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, write_prop
from shapes import box, cylinder, text, text_center, text_width

OUT: list[tuple[str, Canvas]] = []

BLOB = lambda s=1.0: {"mode": "blob", "scale": s}
NONE = {"mode": "none"}

WOOD = RAMPS["wood"]
DARKWOOD = RAMPS["darkwood"]
WALNUT = ["trunkshadow", "bark", "sienna", "cinnamon", "caramel", "toast", "biscuit"]
OAK = ["bark", "barkmid", "wood", "woodmid", "woodlight", "plank", "sawdust"]
GREEN_CHAIR = ["pinedark", "thicket", "pine", "slategreen", "oxidized", "sage", "lichen"]
VINYL_BLK = ["coal", "soot", "graphite", "charcoal", "gunmetal", "slate"]
VINYL_TAN = ["trunkshadow", "bark", "sepia", "corduroy", "tan", "biscuit"]
CHROME = ["graphite", "steeldark", "iron", "steel", "steelight", "chrome", "white"]


def save(cv: Canvas, pid: str, anchor: tuple[int, int], hitbox=None, shadow=None, **extra) -> None:
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


def grain(r: list[str], base: float, seed: int = 0, horiz: bool = True):
    def f(x, y):
        g = math.sin((y if horiz else x) * 1.15 + hash2((x if horiz else y) // 6, 0, seed) * 6) * 0.4
        return rstep(r, base + g + (hash2(x, y, seed) - 0.5) * 0.45)
    return f


# ====================================================================== EXTERIOR PATIO & CORNER
def patio_table(pid: str, umb_ramp: list[str], open_umb: bool = True) -> None:
    """Sidewalk cafe table with two wrought-iron patio chairs and a red or blue umbrella."""
    cv = Canvas(40, 48)
    cx = 20
    # left & right dark metal patio chairs behind/beside table
    for sx, side in ((5, -1), (28, 1)):
        cv.rect(sx, 28, 7, 9, "graphite")
        cv.frame(sx, 28, 7, 9, "soot")
        for dx in (2, 4):
            cv.vline(sx + dx, 29, 7, "charcoal")
        cv.rect(sx, 36, 7, 3, "gunmetal")
        cv.vline(sx, 39, 7, "soot")
        cv.vline(sx + 6, 39, 7, "soot")
    # table base & stem
    cv.ellipse(cx, 45, 7, 2.2, "graphite")
    cv.vline(cx, 35, 10, "steeldark")
    cv.vline(cx - 1, 35, 10, "iron")
    # round dark mesh patio tabletop
    cv.ellipse(cx, 34, 10, 4.5, "soot")
    cv.ellipse(cx, 33, 10, 4.5, lambda x, y, dx, dy: "steel" if (x + y) % 2 == 0 and dy < 0.2 else "charcoal")
    cv.ellipse(cx, 33, 9, 3.8, lambda x, y, dx, dy: "gunsmoke" if (x + y) % 2 == 0 and dx < 0.2 else "graphite")
    # umbrella pole
    cv.vline(cx, 12, 22, "woodmid")
    cv.vline(cx - 1, 12, 22, "woodlight")
    if open_umb:
        # open patio umbrella canopy
        for yy in range(2, 19):
            t = (yy - 2) / 16.0
            hw = int(round(2 + t * 17))
            for xx in range(cx - hw, cx + hw + 1):
                u = (xx - cx) / max(1, hw)
                rib = abs(((u + 1.0) * 3.0) % 1.0 - 0.5) < 0.09
                v = 4.5 - u * 1.4 - t * 1.5 - (1.2 if rib else 0)
                if yy == 18:
                    v -= 1.0
                cv.set(xx, yy, rstep(umb_ramp, v + (bayer(xx, yy) - 0.5) * 0.4))
        cv.set(cx, 1, "woodlight")
        cv.set(cx, 2, umb_ramp[-1])
        # shadow under canopy
        for xx in range(cx - 16, cx + 17):
            if abs(xx - cx) % 4 != 0:
                cv.set(xx, 19, umb_ramp[0])
    else:
        # folded patio umbrella (matching outside1.png!)
        for yy in range(6, 29):
            t = (yy - 6) / 22.0
            hw = int(round(1 + math.sin(t * math.pi * 0.85) * 3.2))
            for xx in range(cx - hw, cx + hw + 1):
                u = (xx - cx) / max(1, hw)
                v = 4.2 - u * 1.5 + (0.6 if (xx - cx) % 2 == 0 else -0.4)
                cv.set(xx, yy, rstep(umb_ramp, v))
        cv.set(cx, 5, "woodlight")
        cv.hline(cx - 3, 22, 7, "soot")  # tie strap
    save(cv, pid, (cx, 46), (8, 34, 24, 12), BLOB(1.1))


def corner_sign() -> None:
    """Corner street pole with red octagonal STOP sign + blue transit bus sign (outside2.png)."""
    cv = Canvas(18, 48)
    cx = 9
    # steel post
    cv.vline(cx, 14, 32, "steel")
    cv.vline(cx + 1, 14, 32, "steeldark")
    cv.ellipse(cx, 46, 2.5, 1.0, "graphite")
    # red octagonal STOP sign (13 x 13) with crisp white rim & clean bar
    for dy in range(-6, 7):
        for dx in range(-6, 7):
            if abs(dx) + abs(dy) <= 9:
                edge = (abs(dx) == 6 or abs(dy) == 6 or abs(dx) + abs(dy) == 9)
                inner = (abs(dx) == 5 or abs(dy) == 5 or abs(dx) + abs(dy) == 8)
                c = "maroon" if edge else ("ivory" if inner else ("signalred" if dx + dy < 2 else "crimson"))
                cv.set(cx + dx, 8 + dy, c)
    # crisp readable white lettering stripe across middle
    for dx in (-3, -1, 1, 3):
        cv.set(cx + dx, 7, "white")
        cv.set(cx + dx, 8, "ivory")
        cv.set(cx + dx, 9, "white")
    cv.set(cx - 2, 8, "crimson"); cv.set(cx, 8, "crimson"); cv.set(cx + 2, 8, "crimson")
    # blue transit/bus stop plate right below STOP sign
    cv.rect(cx - 3, 17, 7, 10, "navy")
    cv.frame(cx - 3, 17, 7, 10, "ivory")
    cv.rect(cx - 2, 18, 5, 4, "neonblue")
    cv.rect(cx - 1, 19, 3, 2, "white")   # tiny bus icon
    cv.hline(cx - 2, 24, 5, "white")
    save(cv, "como_corner_sign", (cx, 46), (7, 42, 4, 5), BLOB(0.45))


def fire_hydrant() -> None:
    """Classic red corner fire hydrant with silver caps (outside2.png)."""
    cv = Canvas(12, 18)
    cx = 6
    cv.ellipse(cx, 16, 4, 1.5, "graphite")
    cylinder(cv, cx, 6, 3.0, 1.2, 8, RAMPS["red"], cap=True, outline=False)
    cv.ellipse(cx, 5, 3.2, 1.5, "crimson")
    cv.ellipse(cx, 4, 2.4, 1.1, "signalred")
    cv.set(cx, 2, "coral")
    # side nozzles + silver bolt caps
    cv.rect(cx - 5, 8, 2, 3, "maroon"); cv.set(cx - 5, 9, "silver")
    cv.rect(cx + 4, 8, 2, 3, "maroon"); cv.set(cx + 5, 9, "silver")
    cv.rect(cx - 1, 8, 3, 3, "chrome"); cv.set(cx, 9, "steel")
    cv.outline("oxblood")
    save(cv, "como_hydrant", (cx, 17), (3, 13, 6, 4), BLOB(0.4))


def chalkboard_aframe() -> None:
    """Sidewalk A-frame chalkboard outside the front patio."""
    cv = Canvas(18, 24)
    box(cv, 2, 2, 14, 1, 18, OAK, top_i=5, front_i=3)
    cv.rect(4, 5, 10, 14, "soot")
    cv.hline(5, 7, 8, "cream")
    cv.hline(6, 10, 6, "coral")
    cv.hline(5, 13, 8, "honey")
    cv.hline(6, 16, 6, "mist")
    cv.vline(3, 20, 3, "bark"); cv.vline(14, 20, 3, "bark")
    save(cv, "como_aframe", (9, 23), (3, 17, 12, 6), BLOB(0.5))


# ====================================================================== INTERIOR DINING & SEATING
def banquette() -> None:
    """Long dark charcoal/black padded vinyl wall banquette (inside1.png & inside3.png)."""
    cv = Canvas(48, 26)
    # tall padded vinyl backrest against the slate-blue wall
    for y in range(1, 14):
        t = (y - 1) / 12.0
        for x in range(1, 47):
            # subtle tufted vertical seams every 16 px + soft leather top highlight
            seam = (x % 16 == 0)
            v = 3.2 - abs(t - 0.25) * 2.2 - (1.4 if seam else 0) + (0.4 if x % 16 == 1 else 0)
            v += (bayer(x, y) - 0.5) * 0.4
            cv.set(x, y, rstep(VINYL_BLK, v))
    cv.hline(1, 1, 46, "gunsmoke")
    cv.hline(1, 13, 46, "coal")
    # wood bench seat frame & dark padded seat cushion
    box(cv, 1, 14, 46, 6, 4, VINYL_BLK, top_i=3.2, front_i=1.5, outline=False)
    for x in (16, 32):
        cv.vline(x, 14, 6, "soot")
    cv.hline(1, 19, 46, "slate")   # front cushion sheen
    # dark wood base plinth
    cv.rect(2, 22, 44, 3, "trunkshadow")
    cv.hline(2, 22, 44, "bark")
    cv.outline("coal")
    save(cv, "como_banquette", (24, 25), (1, 14, 46, 11), BLOB(1.1))


def draw_condiment_caddy(cv: Canvas, x: int, y: int) -> None:
    """Metal caddy with ketchup, mustard, hot sauce & upright laminated Como Tap menu (inside1.png)."""
    # upright laminated menu card (white with red top header!)
    cv.rect(x + 1, y - 5, 6, 7, "ivory")
    cv.hline(x + 1, y - 5, 6, "crimson")
    cv.hline(x + 2, y - 3, 4, "coolgrey")
    cv.hline(x + 2, y - 1, 4, "stone")
    # ketchup (red), mustard (yellow), hot sauce (green) bottles in silver wire caddy
    cv.rect(x, y - 2, 2, 4, "signalred"); cv.set(x, y - 3, "white")
    cv.rect(x + 3, y - 1, 2, 3, "signalyellow"); cv.set(x + 3, y - 2, "honey")
    cv.rect(x + 6, y - 2, 2, 4, "signalgreen"); cv.set(x + 6, y - 3, "crimson")
    # wire metal tray base
    cv.rect(x - 1, y + 1, 10, 2, "steel")
    cv.hline(x - 1, y + 1, 10, "chrome")


def table_wood() -> None:
    """Warm mahogany/walnut dining table with condiment caddy & menus (inside1.png)."""
    cv = Canvas(36, 26)
    box(cv, 1, 4, 34, 11, 3, WALNUT, top_i=4.6, front_i=2.2,
        top_tex=grain(WALNUT, 4.4, seed=11, horiz=True))
    # crisp black rubber bumper trim around tabletop edge (exact detail from inside1.png!)
    cv.hline(1, 15, 34, "soot")
    cv.hline(1, 16, 34, "graphite")
    # dark iron pedestal legs
    cv.rect(16, 18, 4, 6, "graphite"); cv.vline(16, 18, 6, "steel")
    cv.ellipse(18, 24, 7, 1.5, "soot")
    draw_condiment_caddy(cv, 13, 8)
    save(cv, "como_table_wood", (18, 25), (1, 6, 34, 18), BLOB(1.0))


def table_cream() -> None:
    """Cream/white square center dining table with chrome pedestal & caddy (inside3.png)."""
    cv = Canvas(34, 26)
    cream_r = ["grout", "putty", "stucco", "linen", "bone", "ivory", "white"]
    box(cv, 1, 4, 32, 11, 3, cream_r, top_i=5.2, front_i=3.0)
    cv.hline(1, 14, 32, "white")
    cv.hline(1, 17, 32, "coolgrey")
    # shiny chrome central pedestal column
    cv.rect(15, 18, 4, 6, "steel"); cv.vline(16, 18, 6, "chrome"); cv.vline(17, 18, 6, "white")
    cv.ellipse(17, 24, 6, 1.5, "graphite")
    draw_condiment_caddy(cv, 12, 8)
    save(cv, "como_table_cream", (17, 25), (1, 6, 32, 18), BLOB(1.0))


def chair_green_south() -> None:
    """Signature weathered forest-green slatted wood chair, facing south (inside1.png & inside3.png)."""
    cv = Canvas(14, 24)
    # tall slatted green wooden backrest
    cv.rect(2, 1, 10, 11, "pinedark")
    cv.hline(2, 1, 10, "sage")       # curved top rail highlight
    cv.hline(2, 2, 10, "oxidized")
    cv.vline(2, 1, 11, "slategreen")
    cv.vline(11, 1, 11, "pinedark")
    # 4 vertical wooden slats with gaps
    for sx in (4, 6, 8, 10):
        cv.vline(sx, 3, 8, "pine" if sx < 9 else "thicket")
    for gx in (3, 5, 7, 9):
        cv.vline(gx, 3, 7, None)
    # seat (weathered green with subtle dark scuff like inside3.png)
    box(cv, 1, 12, 12, 4, 2, GREEN_CHAIR, top_i=3.5, front_i=2.2, outline=False)
    cv.rect(4, 13, 6, 2, "thicket")
    cv.hline(1, 15, 12, "sage")
    # wooden legs
    for lx in (2, 10):
        cv.rect(lx, 18, 2, 5, "thicket")
        cv.vline(lx, 18, 5, "slategreen")
    cv.hline(3, 20, 8, "pinedark")
    cv.outline("pinedark")
    save(cv, "como_chair_green", (7, 23), (2, 14, 10, 8), BLOB(0.55))


def chair_green_north() -> None:
    """Forest-green slatted wooden chair facing north (seen from behind, facing a table!)."""
    cv = Canvas(14, 24)
    # seat glimpsed behind the slats
    cv.rect(2, 12, 10, 4, "thicket")
    # legs
    for lx in (2, 10):
        cv.rect(lx, 16, 2, 7, "thicket")
        cv.vline(lx, 16, 7, "slategreen")
    cv.hline(3, 19, 8, "pinedark")
    # full slatted back in front (dominant silhouette in inside1.png & inside3.png!)
    cv.hline(2, 2, 10, "sage")
    cv.hline(2, 3, 10, "oxidized")
    cv.hline(2, 4, 10, "pine")
    cv.vline(2, 2, 15, "slategreen")
    cv.vline(11, 2, 15, "pinedark")
    for sx in (4, 6, 8, 10):
        cv.vline(sx, 5, 10, "oxidized" if sx < 8 else "pine")
    cv.hline(2, 15, 10, "slategreen")
    cv.hline(2, 16, 10, "pinedark")
    cv.outline("pinedark")
    save(cv, "como_chair_green_n", (7, 23), (2, 14, 10, 8), BLOB(0.55))


def booth_highback() -> None:
    """High-back espresso-wood & tan-vinyl tavern booth (seen by the dartboards in inside2.png)."""
    cv = Canvas(28, 32)
    # high wood-trimmed booth back
    box(cv, 1, 1, 26, 3, 15, DARKWOOD, top_i=5, front_i=2.5)
    # inner tan vinyl backrest cushion
    for y in range(6, 17):
        for x in range(3, 25):
            v = 3.6 - (y - 6) * 0.12 + (0.4 if x % 8 == 1 else (-0.6 if x % 8 == 0 else 0))
            cv.set(x, y, rstep(VINYL_TAN, v))
    # tan vinyl bench seat
    box(cv, 2, 17, 24, 6, 4, VINYL_TAN, top_i=4.2, front_i=2.5, outline=False)
    cv.hline(2, 22, 24, "biscuit")
    # espresso wood plinth base
    cv.rect(2, 27, 24, 4, "trunkshadow")
    cv.hline(2, 27, 24, "bark")
    cv.outline("soot")
    save(cv, "como_booth", (14, 31), (1, 16, 26, 15), BLOB(1.1))


def structural_pillar() -> None:
    """Thick dark espresso-brown structural wood column in the dining room (inside3.png)."""
    cv = Canvas(16, 62)
    for y in range(1, 58):
        for x in range(2, 14):
            # subtle 3D shading across column width (left lit, right shadow)
            v = 3.2 - (x - 2) / 11.0 * 1.9 + math.sin(y * 0.4 + x) * 0.25
            if x == 2:
                v += 0.9
            elif x == 13:
                v -= 0.8
            cv.set(x, y, rstep(DARKWOOD, v))
    # top ceiling cap collar
    cv.rect(1, 0, 14, 3, "bark")
    cv.hline(1, 0, 14, "wood")
    # bottom oak baseboard trim collar
    cv.rect(1, 56, 14, 5, "wood")
    cv.hline(1, 56, 14, "plank")
    cv.hline(1, 60, 14, "trunkshadow")
    cv.outline("soot")
    save(cv, "como_pillar", (8, 61), (2, 52, 12, 9), BLOB(0.8), fadeBehind=True)


def entry_railing() -> None:
    """Dark espresso wood half-wall entry divider railing (inside3.png)."""
    cv = Canvas(46, 24)
    # top handrail cap
    box(cv, 1, 2, 44, 3, 2, DARKWOOD, top_i=5.2, front_i=3.0)
    # middle rail & bottom baseboard rail
    cv.rect(2, 12, 42, 3, "barkmid"); cv.hline(2, 12, 42, "wood")
    cv.rect(2, 19, 42, 4, "bark"); cv.hline(2, 19, 42, "barkmid")
    # end & middle thick square posts
    for px in (1, 21, 41):
        cv.rect(px, 1, 4, 22, "barkmid")
        cv.vline(px, 1, 22, "wood")
        cv.vline(px + 3, 1, 22, "trunkshadow")
        cv.hline(px, 1, 4, "woodlight")
    cv.outline("soot")
    save(cv, "como_railing", (23, 23), (1, 14, 44, 9), BLOB(0.9))


# ====================================================================== LONG TAP BAR & BACKBAR
def _draw_seamless_bar_body(cv: Canvas, seed: int, cap_left: bool = False, cap_right: bool = False) -> None:
    """Smooth varnished golden-oak bartop & espresso paneled front with brass footrail (seamless across 48px)."""
    x0 = 1 if cap_left else 0
    x1 = 47 if cap_right else 48
    # smooth varnished oak bartop (y = 6..12)
    for y in range(6, 13):
        for x in range(x0, x1):
            # sleek longitudinal plank grain + soft specular varnish sheen
            plank = (y - 6) // 2
            seam = (y in (8, 10))
            v = 4.6 + (0.35 if plank % 2 == 0 else -0.25) - (0.9 if seam else 0)
            v += math.sin(x * 0.22 + seed + plank * 2.0) * 0.28
            if y == 6:
                v = 5.4
            elif y == 12:
                v = 5.8  # lit bullnose front rim
            cv.set(x, y, rstep(OAK, v))
    cv.hline(x0, 5, x1 - x0, "bark")
    # espresso wood paneled front apron (y = 13..27) + brass footrail
    for y in range(13, 28):
        for x in range(x0, x1):
            if y == 13:
                c = "trunkshadow"   # deep under-lip shadow
            elif y == 25:
                c = "gold"          # polished brass footrail!
            elif y == 26:
                c = "brassdark"
            elif y == 27:
                c = "trunkshadow"
            else:
                # recessed shaker panels every 16 px
                px = x % 16
                if px in (0, 15) or y in (15, 23):
                    c = "trunkshadow"
                elif px == 1 or y == 16:
                    c = "wood"
                elif px == 14 or y == 22:
                    c = "bark"
                else:
                    c = "barkmid" if (x + y) % 7 else "wood"
            cv.set(x, y, c)
    if cap_left:
        cv.vline(0, 6, 22, "trunkshadow")
        cv.vline(1, 6, 7, "plank")
    if cap_right:
        cv.vline(47, 6, 22, "trunkshadow")
        cv.vline(46, 13, 15, "trunkshadow")


def bar_counter_taps() -> None:
    """Golden-oak bar counter section with chrome 4-tap draft tower, drip mat & pint glasses."""
    cv = Canvas(48, 30)
    _draw_seamless_bar_body(cv, seed=31, cap_left=False, cap_right=False)
    # black rubber bar spill mat
    cv.rect(14, 7, 20, 5, "soot")
    cv.frame(14, 7, 20, 5, "graphite")
    # shiny chrome 4-tap draft tower rising from the bartop!
    cv.rect(19, 1, 10, 2, "chrome")
    cv.hline(19, 0, 10, "white")
    cv.rect(21, 2, 2, 7, "steelight"); cv.vline(21, 2, 7, "white")
    cv.rect(25, 2, 2, 7, "steel"); cv.vline(25, 2, 7, "chrome")
    # 4 colorful beer tap handles!
    for tx, tc in ((19, "signalred"), (22, "signalyellow"), (25, "neonblue"), (28, "signalgreen")):
        cv.vline(tx, 0, 4, tc)
        cv.set(tx, 0, lighter(tc))
        cv.set(tx, 4, "chrome")
    # frosted amber beer pints + coasters on bar top
    for px in (6, 38, 42):
        cv.rect(px, 5, 3, 4, "amber")
        cv.hline(px, 5, 3, "white")
        cv.vline(px, 6, 3, "honey")
        cv.hline(px, 9, 3, "frost")
    save(cv, "como_bar_taps", (24, 29), (0, 10, 48, 19), BLOB(1.1))


def bar_counter_register(pid: str = "como_bar_register", cap_right: bool = False) -> None:
    """Golden-oak bar section with POS register, glassware, tip jar & coasters."""
    cv = Canvas(48, 30)
    _draw_seamless_bar_body(cv, seed=37 + (5 if cap_right else 0), cap_left=False, cap_right=cap_right)
    # sleek dark POS terminal + glowing screen
    box(cv, 18, 0, 12, 3, 6, VINYL_BLK, top_i=3, front_i=2)
    cv.rect(20, 4, 8, 4, "navy")
    cv.hline(21, 5, 6, "neoncyan")
    cv.hline(21, 6, 4, "neongreen")
    # glass tip jar with green bills
    cv.rect(34, 4, 4, 5, "frost"); cv.rect(35, 5, 2, 3, "sage"); cv.hline(34, 4, 4, "chrome")
    # stack of coasters & napkin dispenser
    cv.rect(7, 5, 5, 4, "chrome"); cv.rect(8, 6, 3, 2, "ivory")
    cv.rect(13, 8, 3, 2, "crimson")
    save(cv, pid, (24, 29), (0, 10, 48, 19), BLOB(1.1))


def bar_counter_side() -> None:
    """Vertical north-south return leg of the golden-oak L-shaped tap bar."""
    cv = Canvas(16, 48)
    # smooth varnished vertical oak planks
    for y in range(1, 38):
        for x in range(1, 15):
            seam = (x in (5, 10))
            v = 4.6 + (0.3 if x < 5 else (-0.2 if x >= 10 else 0)) - (0.8 if seam else 0)
            v += math.sin(y * 0.25 + x) * 0.25
            if x == 1:
                v = 5.5
            elif y == 37:
                v = 5.8
            cv.set(x, y, rstep(OAK, v))
    cv.hline(1, 0, 14, "bark")
    cv.vline(0, 1, 46, "trunkshadow")
    cv.vline(15, 1, 46, "trunkshadow")
    # espresso paneled south end face + brass footrail
    for y in range(38, 48):
        for x in range(1, 15):
            c = "trunkshadow" if y in (38, 47) else ("gold" if y == 45 else ("brassdark" if y == 46 else "barkmid"))
            cv.set(x, y, c)
    # pint glass & coaster on return leg
    cv.rect(5, 12, 3, 4, "amber"); cv.hline(5, 12, 3, "white"); cv.hline(5, 16, 3, "frost")
    cv.rect(8, 25, 3, 2, "ivory")
    save(cv, "como_bar_side", (8, 47), (0, 4, 16, 43), BLOB(0.9))


def bar_stool() -> None:
    """Classic plump padded black-vinyl tavern barstool on tapered chrome pedestal."""
    cv = Canvas(14, 20)
    cx = 7
    # plump round padded black-leather seat cushion with curved specular sheen
    cv.ellipse(cx, 5, 5.2, 2.8, "soot")
    cv.ellipse(cx, 4, 5.2, 2.6, lambda x, y, dx, dy: rstep(VINYL_BLK, 4.6 - dy * 1.5 - dx * 0.9))
    cv.hline(cx - 2, 2, 4, "gunsmoke")
    cv.hline(cx - 4, 6, 9, "chrome")      # bright chrome cushion bezel rim
    cv.hline(cx - 3, 7, 7, "steel")
    # slender tapered chrome pedestal + subtle footrest ring + floor base
    cv.vline(cx, 8, 10, "steelight"); cv.vline(cx - 1, 8, 10, "steeldark")
    cv.hline(cx - 3, 14, 7, "steel")      # footrest crossbar
    cv.set(cx - 3, 14, "chrome"); cv.set(cx + 3, 14, "iron")
    cv.ellipse(cx, 18, 3.8, 1.2, "steeldark")
    cv.hline(cx - 2, 17, 5, "steel")
    save(cv, "como_bar_stool", (cx, 19), (3, 14, 8, 5), BLOB(0.45))


def bar_mat() -> None:
    """Dark perforated rubber anti-fatigue mat behind the tap bar (non-solid floor accent)."""
    cv = Canvas(48, 16)
    for y in range(1, 15):
        for x in range(1, 47):
            hole = (x % 4 == 2 and y % 4 == 2)
            c = "coal" if hole else ("graphite" if (x + y) % 3 == 0 else "soot")
            cv.set(x, y, c)
    cv.frame(0, 0, 48, 16, "charcoal")
    # top-edge anchor so bartenders/players walking on the mat always sort cleanly above it
    save(cv, "como_bar_mat", (24, 1), None, NONE)


def newspaper_rack() -> None:
    """Small metal wire magazine/newspaper stand & bar flyers beside the lounge (inside3.png)."""
    cv = Canvas(16, 26)
    for lx in (2, 13):
        cv.vline(lx, 2, 23, "steel")
    for sy in (5, 12, 19):
        cv.hline(2, sy, 12, "chrome")
        # stacked newspapers & colorful flyers
        cv.rect(4, sy - 3, 4, 4, "ivory"); cv.hline(4, sy - 3, 4, "crimson")
        cv.rect(9, sy - 3, 4, 4, "paper"); cv.hline(9, sy - 2, 4, "navy")
    cv.hline(2, 24, 12, "steeldark")
    save(cv, "como_news_rack", (8, 25), (2, 17, 12, 8), BLOB(0.5))


def backbar_shelves() -> None:
    """Wide backlit liquor & pint-glass shelves + center Como Tap crest mirror (wall-mounted)."""
    cv = Canvas(68, 38)
    # dark espresso backbar cabinet frame
    cv.rect(0, 0, 68, 36, "trunkshadow")
    cv.frame(0, 0, 68, 36, "barkmid")
    cv.hline(0, 0, 68, "woodlight")
    # warm backlit mirror/shelf bays (left, center crest mirror, right)
    for bx, bw in ((3, 22), (43, 22)):
        for y in range(3, 33):
            for x in range(bx, bx + bw):
                t = (y - 3) / 29.0
                v = 3.2 - abs(t - 0.45) * 1.5 + (bayer(x, y) - 0.5) * 0.4
                cv.set(x, y, rstep(["bark", "sepia", "lamport", "amber", "honey"], v))
        # 3 rows of glowing liquor bottles
        rng = random.Random(bx * 7)
        for sy in (11, 21, 31):
            cv.hline(bx, sy, bw, "woodmid")
            cv.hline(bx, sy + 1, bw, "trunkshadow")
            x = bx + 1
            while x < bx + bw - 2:
                bh = rng.randrange(5, 8)
                bc = rng.choice(["emerald", "amber", "crimson", "frost", "sienna", "neonblue", "honey", "gold"])
                cv.rect(x, sy - bh, 2, bh, bc)
                cv.set(x, sy - bh - 1, "chrome" if bc == "frost" else darker(bc))
                cv.set(x, sy - bh + 1, lighter(bc))
                x += 3
    # center framed Como Tap bar mirror (x=27..41)
    cv.rect(27, 4, 14, 28, "barkmid")
    cv.frame(27, 4, 14, 28, "golddark")
    for y in range(6, 30):
        for x in range(29, 39):
            c = rstep(RAMPS["glass"], 3.2 + ((x + y) % 9 == 2) * 2.0 - (y - 6) * 0.08)
            cv.set(x, y, c)
    # tiny Como Tap crest painted on the bar mirror
    for dy in range(-4, 5):
        for dx in range(-4, 5):
            d2 = dx * dx + dy * dy
            if d2 <= 16:
                cv.set(34 + dx, 15 + dy, "crimson" if d2 > 6 else "navy")
    cv.vline(34, 12, 7, "ivory")
    cv.set(34, 15, "signalred")
    # lower counter lip
    cv.rect(0, 35, 68, 3, "wood")
    cv.hline(0, 35, 68, "plank")
    save(cv, "como_backbar_shelves", (34, 42), None, NONE, emissive=True)


def beer_cooler() -> None:
    """Tall glass-door illuminated beer cooler behind the bar."""
    cv = Canvas(26, 42)
    box(cv, 1, 1, 24, 3, 36, VINYL_BLK, top_i=3, front_i=1.5)
    # illuminated cool interior behind glass door
    cv.rect(3, 6, 20, 29, "abyss")
    cv.frame(3, 6, 20, 29, "steel")
    for y in range(7, 34):
        for x in range(4, 22):
            c = "ice" if y % 7 == 0 else ("harbor" if (x + y) % 5 == 0 else "windowdark")
            cv.set(x, y, c)
    # shelves stocked with colorful cans & beer bottles
    rng = random.Random(55)
    for sy in (13, 20, 27, 33):
        cv.hline(4, sy, 18, "silver")
        for x in range(5, 21, 3):
            c = rng.choice(["signalred", "signalyellow", "neonblue", "signalgreen", "ivory", "amber"])
            cv.rect(x, sy - 4, 2, 4, c)
            cv.set(x, sy - 5, "chrome")
    # door handle & diagonal glass sheen
    cv.vline(21, 15, 10, "chrome")
    for k in range(14):
        cv.set(5 + k, 8 + k, "frost") if k % 3 == 0 else None
    save(cv, "como_beer_cooler", (13, 41), (1, 30, 24, 11), BLOB(0.9), emissive=True)


def tap_board() -> None:
    """Golden-oak framed chalkboard menu: COMO TAP / BURGERS / TAPS (wall-mounted)."""
    cv = Canvas(46, 28)
    cv.rect(0, 0, 46, 28, "woodmid")
    cv.frame(0, 0, 46, 28, "bark")
    cv.hline(1, 1, 44, "plank")
    cv.rect(3, 3, 40, 22, "soot")
    text_center(cv, 23, 5, "COMO TAP", "ivory")
    cv.hline(6, 11, 34, "crimson")
    text(cv, 5, 13, "BURGERS", "honey")
    text(cv, 5, 19, "12 TAPS", "seafoam")
    # little price dots on right
    for y in (15, 21):
        cv.hline(35, y, 5, "chalk")
    save(cv, "como_tap_board", (23, 38), None, NONE)


def kitchen_pass() -> None:
    """Warm-lit burger kitchen pass-through window with oak trim, heat lamps & order tickets."""
    cv = Canvas(48, 34)
    # golden-oak frame (matches the wood-trimmed doorway/window frames in inside3.png)
    cv.rect(0, 0, 48, 32, "woodlight")
    cv.frame(0, 0, 48, 32, "bark")
    cv.hline(1, 1, 46, "plank")
    # warm brightly-lit kitchen interior!
    for y in range(3, 27):
        t = (y - 3) / 23.0
        for x in range(3, 45):
            v = 5.4 - t * 1.8 + (bayer(x, y) - 0.5) * 0.4
            cv.set(x, y, rstep(RAMPS["glass_warm"], v))
    # hanging copper heat lamp shades along top
    for lx in (12, 24, 36):
        cv.vline(lx, 3, 3, "iron")
        cv.rect(lx - 3, 6, 7, 3, "copper")
        cv.hline(lx - 2, 9, 5, "cream")
    # stainless ticket rail + hanging white order slips
    cv.hline(3, 12, 42, "chrome")
    for tx in (8, 15, 22, 31, 38):
        cv.rect(tx, 13, 3, 5, "white")
        cv.hline(tx, 15, 3, "coolgrey")
    # hot burger baskets sitting on stainless pass counter!
    for bx in (10, 27):
        cv.rect(bx, 22, 8, 4, "signalred")      # red plastic diner basket
        cv.ellipse(bx + 3, 22, 3, 1.5, "toast") # burger bun
        cv.hline(bx + 1, 22, 5, "bark")         # patty
        cv.rect(bx + 5, 21, 3, 2, "signalyellow")  # fries!
    # stainless pass ledge
    cv.rect(1, 26, 46, 4, "chrome")
    cv.hline(1, 26, 46, "white")
    cv.hline(1, 29, 46, "steel")
    cv.rect(0, 30, 48, 4, "wood")
    save(cv, "como_kitchen_pass", (24, 40), None, NONE, emissive=True)


# ====================================================================== WALL ART, MURAL & LIGHTS
def wall_mural() -> None:
    """Large vintage hand-painted beer/skateboard mural framed by dark wood pilasters (inside1.png)."""
    cv = Canvas(44, 46)
    # dark espresso pilasters flanking left & right
    cv.rect(0, 0, 4, 46, "trunkshadow"); cv.vline(3, 0, 46, "barkmid")
    cv.rect(40, 0, 4, 46, "trunkshadow"); cv.vline(40, 0, 46, "bark")
    cv.hline(4, 0, 36, "bark"); cv.hline(4, 45, 36, "bark")
    # vintage sepia/ochre/teal/crimson hand-painted mural canvas (x=4..39, y=1..44)
    for y in range(1, 45):
        for x in range(4, 40):
            n = hash2(x // 2, y // 2, 91)
            # warm vintage parchment/ochre base with stylized diagonal banner & ribbon waves
            diag = (x - 4) * 0.7 + (y - 1) * 0.9
            if 18 < diag < 30:
                c = "navy" if (x + y) % 3 else "denimmid"   # blue ribbon sweep!
            elif 30 <= diag < 34:
                c = "ivory" if (x + y) % 2 else "cream"
            elif (x - 20) ** 2 + (y - 18) ** 2 < 75:
                c = "crimson" if n > 0.4 else "burntorange" # vintage red emblem/character
            elif y > 32:
                c = "sepia" if n > 0.35 else "umber"
            else:
                v = 3.2 + (n - 0.5) * 1.6 + math.sin(diag * 0.25) * 0.8
                c = rstep(["sepia", "tan", "ochre", "biscuit", "cream"], v)
            cv.set(x, y, c)
    # crisp stylized diagonal skateboard / banner deck accent
    for k in range(22):
        px, py = 10 + k, 35 - k
        if 4 <= px < 40 and 1 <= py < 45:
            cv.set(px, py, "gold")
            cv.set(px + 1, py, "sienna")
            cv.set(px, py + 1, "trunkshadow")
    # corner vintage scroll dots
    for cx, cy in ((8, 5), (35, 5), (8, 40), (35, 40)):
        cv.rect(cx, cy, 2, 2, "golddark")
    save(cv, "como_mural", (22, 46), None, NONE)


def photo_gallery(pid: str, seed: int) -> None:
    """Two-row gallery of black-framed B&W and color photos on the slate-blue wall (inside1/3)."""
    cv = Canvas(48, 28)
    rng = random.Random(seed)
    # Top row (2 taller portrait frames) + bottom row (4 smaller frames), just like inside1.png!
    frames = [
        (3, 1, 12, 13, False),
        (29, 0, 15, 13, True),
        (1, 16, 10, 10, True),
        (13, 16, 10, 10, False),
        (25, 16, 10, 10, True),
        (37, 16, 10, 10, False),
    ]
    for fx, fy, fw, fh, bw in frames:
        cv.rect(fx, fy, fw, fh, "soot")              # crisp black frame
        cv.rect(fx + 1, fy + 1, fw - 2, fh - 2, "ivory")  # white mat
        # photo image inside mat
        px0, py0, pw, ph = fx + 2, fy + 2, fw - 4, fh - 4
        for y in range(py0, py0 + ph):
            for x in range(px0, px0 + pw):
                if bw:
                    c = rng.choice(["graphite", "slate", "fog", "silver", "charcoal"])
                    if abs(x - (px0 + pw // 2)) <= 1 and y < py0 + ph - 1:
                        c = "paper" if y < py0 + 2 else "charcoal"  # little B&W portrait figure
                else:
                    c = rng.choice(["denimmid", "burntorange", "crimson", "ochre", "pine", "skin"])
                    if y < py0 + ph // 2:
                        c = "skymid" if seed % 2 else "amber"
                cv.set(x, y, c)
        # subtle frame drop shadow
        cv.hline(fx + 1, fy + fh, fw, "storm")
    save(cv, pid, (24, 34), None, NONE)


def neon_guitar() -> None:
    """Glowing beer-guitar neon sign on the gallery wall (exact match for Miller Lite guitar in inside1.png!)."""
    cv = Canvas(24, 26)
    # vibrant magenta/purple stylized angular backing plate
    for y in range(5, 23):
        for x in range(3, 21):
            if abs(x - 12) + abs(y - 14) < 11:
                cv.set(x, y, "magenta" if (x + y) % 3 else "velvet")
    # glowing cyan/turquoise electric guitar diagonal body!
    for k in range(13):
        gx, gy = 6 + k, 19 - k
        cv.rect(gx - 1, gy - 1, 3, 3, "neoncyan")
        cv.set(gx, gy, "white")
    # guitar body flare bottom-left
    cv.rect(5, 16, 6, 5, "turquoise")
    cv.rect(6, 17, 4, 3, "neoncyan")
    cv.set(7, 18, "white")
    # classic gold/white beer crest top-left
    cv.rect(7, 3, 9, 6, "navy")
    cv.frame(7, 3, 9, 6, "gold")
    cv.hline(9, 5, 5, "white")
    cv.hline(9, 7, 5, "signalyellow")
    save(cv, "como_neon_guitar", (12, 34), None, NONE, emissive=True,
         lights=[{"offset": [0, -20], "radius": 44, "color": [0.55, 0.85, 1.0], "intensity": 0.65}])


def poster_beach() -> None:
    """Framed retro beach poster hung beside the back room archway (inside3.png)."""
    cv = Canvas(28, 20)
    cv.rect(0, 0, 28, 20, "soot")
    cv.frame(1, 1, 26, 18, "graphite")
    # sky, blue ocean, golden sand beach
    cv.rect(2, 2, 24, 7, "skymid")
    cv.hline(2, 2, 24, "sky")
    cv.rect(2, 9, 24, 4, "water")
    cv.hline(2, 12, 24, "foam")
    cv.rect(2, 13, 24, 5, "sand")
    # 5 tiny red beach figures in a row (classic Baywatch/beach poster silhouette from inside3.png!)
    for fx in (5, 9, 13, 17, 21):
        cv.set(fx, 10, "skin")
        cv.rect(fx, 11, 2, 3, "signalred")
        cv.vline(fx, 14, 2, "skinmid")
    cv.hline(4, 16, 20, "crimson")  # poster title bar at bottom
    save(cv, "como_poster_beach", (14, 32), None, NONE)


def exit_sign() -> None:
    """Glowing red EXIT box sign (inside3.png top-left)."""
    cv = Canvas(16, 10)
    cv.rect(0, 0, 16, 10, "oxblood")
    cv.frame(0, 0, 16, 10, "graphite")
    cv.rect(1, 1, 14, 8, "crimson")
    text_center(cv, 8, 2, "EXIT", "white", shadow="signalred")
    save(cv, "como_exit_sign", (8, 42), None, NONE, emissive=True,
         lights=[{"offset": [0, -34], "radius": 32, "color": [1.0, 0.25, 0.25], "intensity": 0.55}])


def string_lights() -> None:
    """Warm white fairy string lights draped in a double catenary swag (inside1.png & inside2.png)."""
    cv = Canvas(64, 18)
    for x in range(1, 63):
        # two graceful swags (0..31 and 32..63)
        u = ((x - 1) % 31) / 31.0
        sag = int(round(math.sin(u * math.pi) * 9.0))
        y = 2 + sag
        cv.set(x, y, "graphite")
        if x % 4 == 2:
            cv.set(x, y + 1, "cream")
            cv.set(x, y, "white")
            cv.set(x - 1, y + 1, "lamplight")
            cv.set(x + 1, y + 1, "honey")
    save(cv, "como_string_lights", (32, 44), None, NONE, emissive=True,
         lights=[
             {"offset": [-16, -34], "radius": 48, "color": [1.0, 0.88, 0.62], "intensity": 0.55},
             {"offset": [16, -34], "radius": 48, "color": [1.0, 0.88, 0.62], "intensity": 0.55},
         ])


def red_tavern_lamps() -> None:
    """Trio of iconic crimson-red glowing tavern bell lamps on brass bar with ceiling chains (inside2.png!)."""
    cv = Canvas(46, 30)
    # twin suspension chains dropping from ceiling
    for cx in (14, 32):
        for y in range(0, 11, 2):
            cv.set(cx, y, "brass")
            cv.set(cx, y + 1, "brassdark")
    # ceiling brass bar
    cv.hline(7, 11, 32, "brass")
    cv.hline(7, 12, 32, "golddark")
    for cx in (9, 23, 37):
        cv.vline(cx, 11, 3, "gold")
        if cx == 23:
            cv.rect(cx - 5, 8, 11, 4, "crimson")
            cv.frame(cx - 5, 8, 11, 4, "gold")
            cv.hline(cx - 3, 10, 7, "white")
        # glowing crimson-red scalloped bell shade
        for dy in range(9):
            hw = 2 + int(dy * 0.65)
            for dx in range(-hw, hw + 1):
                if dy < 2:
                    c = "gold"
                elif dy == 8:
                    c = "cream" if abs(dx) < hw - 1 else "coral"
                else:
                    c = "white" if (abs(dx) <= 1 and dy in (5, 6)) else (
                        "coral" if dx < 0 else ("signalred" if abs(dx) < hw else "crimson")
                    )
                cv.set(cx + dx, 14 + dy, c)
    save(cv, "como_red_lamp", (23, 52), None, NONE, emissive=True,
         lights=[{"offset": [0, -28], "radius": 84, "color": [1.0, 0.36, 0.28], "intensity": 0.85}])


def arch_frame() -> None:
    """Warm golden-oak trimmed open archway header/jambs into the back room (inside3.png)."""
    cv = Canvas(68, 48)
    # top oak header lintel
    cv.rect(0, 0, 68, 6, "woodlight")
    cv.hline(0, 0, 68, "plank")
    cv.hline(0, 5, 68, "barkmid")
    # left & right oak jamb posts (open center 56 px wide!)
    for px in (0, 62):
        cv.rect(px, 0, 6, 48, "woodmid")
        cv.vline(px, 0, 48, "plank")
        cv.vline(px + 5, 0, 48, "bark")
    # tiny string of warm fairy lights draped across the top of the archway!
    for x in range(7, 61, 5):
        sag = 1 if (x // 5) % 2 else 0
        cv.set(x, 6 + sag, "cream")
        cv.set(x + 1, 6 + sag, "lamplight")
    save(cv, "como_arch_trim", (34, 47), None, NONE)


# ====================================================================== GAMES, DARTS & KARAOKE
def dartboard_cabinet() -> None:
    """Tall black electronic dartboard arcade cabinet with glowing pink/red target & cyan score screen
    (inside1.png & inside2.png — place two side by side!)."""
    cv = Canvas(22, 52)
    # tall contoured black arcade cabinet body
    box(cv, 2, 2, 18, 3, 44, VINYL_BLK, top_i=2.5, front_i=1.2)
    # rounded glowing neon-pink/magenta canopy arch around the dartboard
    for dy in range(-7, 8):
        for dx in range(-7, 8):
            d2 = dx * dx + dy * dy
            cx, cy = 11, 14
            if 44 <= d2 <= 58:
                cv.set(cx + dx, cy + dy, "neonpink" if dy < 2 else "magenta")
            elif d2 < 44:
                # concentric dartboard target rings + segments!
                r = math.sqrt(d2)
                ang = int((math.atan2(dy, dx) + math.pi) / (math.pi / 6)) % 2
                if r < 1.6:
                    c = "signalred"    # bullseye!
                elif r < 3.5:
                    c = "ivory" if ang else "soot"
                elif r < 5.0:
                    c = "signalred" if ang else "signalgreen"
                else:
                    c = "cream" if ang else "graphite"
                cv.set(cx + dx, cy + dy, c)
    # side neon LED strips flanking the dartboard (exact detail from inside2.png!)
    cv.vline(2, 8, 12, "neonpink")
    cv.vline(19, 8, 12, "neonblue")
    # bright glowing digital score monitor below the dartboard
    cv.rect(4, 24, 14, 10, "graphite")
    cv.rect(5, 25, 12, 8, "ice")
    cv.hline(6, 26, 10, "white")
    cv.hline(6, 28, 7, "neoncyan")
    cv.hline(6, 30, 9, "skymid")
    # button deck & coin door below
    cv.rect(4, 36, 14, 3, "charcoal")
    cv.set(6, 37, "signalred"); cv.set(10, 37, "signalyellow"); cv.set(14, 37, "neongreen")
    cv.rect(7, 41, 8, 6, "soot"); cv.frame(7, 41, 8, 6, "graphite")
    save(cv, "como_dartboard", (11, 51), (2, 38, 18, 13), BLOB(0.9), emissive=True,
         lights=[{"offset": [0, -34], "radius": 46, "color": [1.0, 0.45, 0.82], "intensity": 0.65}])


def pool_table() -> None:
    """Classic tavern green-felt pool table with walnut rails, brass corners, racked balls & cue."""
    cv = Canvas(64, 38)
    # rich mahogany outer frame + sturdy wooden legs
    box(cv, 2, 2, 60, 22, 7, WALNUT, top_i=4.8, front_i=2.5)
    for lx in (4, 54):
        cv.rect(lx, 31, 6, 6, "bark"); cv.vline(lx, 31, 6, "sienna")
    # baize green felt playing surface (x=7..56, y=6..20)
    for y in range(6, 21):
        for x in range(7, 57):
            v = 3.2 - (y - 6) * 0.05 + (bayer(x, y) - 0.5) * 0.35
            if y == 6 or x == 7:
                v -= 1.2     # inner cushion shadow
            cv.set(x, y, rstep(["pinedark", "emerald", "jade", "signalgreen", "mossbright"], v))
    # 6 dark pockets with brass corner castings
    for px, py in ((6, 5), (32, 5), (57, 5), (6, 21), (32, 21), (57, 21)):
        cv.ellipse(px, py, 2.2, 1.6, "soot")
        if px != 32:
            cv.set(px + (-2 if px < 32 else 2), py, "gold")
    # cue ball on west end + triangle rack of colorful billiard balls on east end
    cv.rect(17, 12, 2, 2, "white")
    balls = [
        (40, 13, "signalyellow"),
        (42, 12, "neonblue"), (42, 14, "signalred"),
        (44, 11, "violet"), (44, 13, "soot"), (44, 15, "burntorange"),
        (46, 10, "signalgreen"), (46, 12, "crimson"), (46, 14, "honey"), (46, 16, "neoncyan"),
    ]
    for bx, by, bc in balls:
        cv.set(bx, by, bc)
        cv.set(bx + 1, by, lighter(bc) if bc != "soot" else "graphite")
    # wooden pool cue resting diagonally on the south rail
    for k in range(28):
        cv.set(14 + k, 22, "sawdust" if k < 10 else ("woodlight" if k < 22 else "bark"))
    save(cv, "como_pool_table", (32, 37), (2, 12, 60, 24), BLOB(1.5))


def cue_rack() -> None:
    """Wall-mounted wooden pool cue rack with 4 cues & triangle."""
    cv = Canvas(20, 32)
    cv.rect(2, 2, 16, 4, "woodmid"); cv.hline(2, 2, 16, "plank")
    cv.rect(2, 26, 16, 4, "woodmid"); cv.hline(2, 26, 16, "plank")
    for cx in (5, 8, 11, 14):
        cv.vline(cx, 1, 27, "sawdust")
        cv.vline(cx, 16, 12, "sienna")
        cv.set(cx, 1, "neonblue")  # chalked tip
    save(cv, "como_cue_rack", (10, 38), None, NONE)


def karaoke_stage() -> None:
    """Low golden-oak karaoke corner platform (walkable non-solid floor stage!)."""
    cv = Canvas(68, 38)
    # flat oak deck with warm stage edge
    for y in range(2, 33):
        for x in range(2, 66):
            plank_seam = (y % 4 == 0)
            v = 4.6 + (hash2(x // 12, y // 4, 66) - 0.5) * 1.0 - (1.2 if plank_seam else 0)
            cv.set(x, y, rstep(OAK, v))
    cv.frame(1, 1, 66, 33, "barkmid")
    cv.hline(2, 2, 64, "sawdust")
    # front low step riser
    cv.rect(1, 33, 66, 4, "bark")
    cv.hline(1, 33, 66, "wood")
    cv.hline(1, 36, 66, "trunkshadow")
    # subtle coiled black mic cable on stage floor
    cv.ellipse(26, 20, 5, 2.5, "soot"); cv.ellipse(26, 20, 3.5, 1.5, "woodlight")
    # top-edge anchor so players & the mic stand always sort cleanly ON TOP of the stage!
    save(cv, "como_karaoke_stage", (34, 1), None, NONE)


def mic_stand() -> None:
    """Chrome karaoke microphone stand."""
    cv = Canvas(12, 32)
    cv.ellipse(6, 30, 4, 1.5, "soot")
    cv.vline(6, 7, 23, "chrome"); cv.vline(5, 7, 23, "steel")
    # angled boom & silver ball mic
    cv.line(6, 8, 9, 4, "steel")
    cv.ellipse(9, 4, 1.6, 1.6, "chrome")
    cv.set(9, 3, "white")
    save(cv, "como_mic_stand", (6, 31), (3, 27, 6, 4), BLOB(0.35))


def pa_speaker() -> None:
    """Black PA karaoke speaker cabinet."""
    cv = Canvas(18, 28)
    box(cv, 1, 1, 16, 4, 21, VINYL_BLK, top_i=2.5, front_i=1.2)
    cv.rect(3, 7, 12, 17, "soot")
    cv.ellipse(9, 12, 3.5, 3.0, "graphite"); cv.ellipse(9, 12, 1.5, 1.2, "charcoal")
    cv.ellipse(9, 20, 4.5, 3.5, "graphite"); cv.ellipse(9, 20, 2.0, 1.5, "charcoal")
    cv.set(14, 7, "neongreen")  # power LED
    save(cv, "como_speaker", (9, 27), (1, 17, 16, 10), BLOB(0.7))


def karaoke_tv() -> None:
    """Wall-mounted dark flatscreen TV showing glowing karaoke lyrics (inside2.png)."""
    cv = Canvas(28, 20)
    cv.rect(0, 0, 28, 18, "soot")
    cv.frame(0, 0, 28, 18, "graphite")
    # deep blue karaoke screen with yellow highlighted lyrics!
    cv.rect(2, 2, 24, 14, "navy")
    cv.hline(4, 5, 18, "signalyellow")
    cv.hline(4, 8, 14, "ivory")
    cv.hline(4, 11, 20, "neoncyan")
    cv.set(24, 15, "signalred")
    # white vertical cord conduit down wall (exact detail from inside2.png!)
    cv.vline(14, 18, 2, "ivory")
    save(cv, "como_karaoke_tv", (14, 38), None, NONE, emissive=True,
         lights=[{"offset": [0, -28], "radius": 44, "color": [0.45, 0.72, 1.0], "intensity": 0.55}])


def av_cart() -> None:
    """Small black 3-tier rolling metal utility/karaoke cart (exact match for inside2.png!)."""
    cv = Canvas(18, 22)
    for lx in (2, 15):
        cv.vline(lx, 2, 18, "graphite")
        cv.set(lx, 20, "soot")  # caster wheel
    for sy in (3, 10, 17):
        cv.rect(2, sy, 14, 2, "charcoal")
        cv.hline(2, sy, 14, "steel")
    # little karaoke songbook binder + mic receiver on top shelf
    cv.rect(4, 1, 5, 2, "crimson")
    cv.rect(10, 1, 4, 2, "soot"); cv.set(13, 2, "neongreen")
    save(cv, "como_av_cart", (9, 21), (2, 13, 14, 8), BLOB(0.6))


def generate():
    OUT.clear()
    # exterior
    patio_table("como_patio_table_blue", RAMPS["blue"], open_umb=True)
    patio_table("como_patio_table_red", RAMPS["red"], open_umb=False)
    corner_sign()
    fire_hydrant()
    chalkboard_aframe()
    # dining & architecture
    banquette()
    table_wood()
    table_cream()
    chair_green_south()
    chair_green_north()
    booth_highback()
    structural_pillar()
    entry_railing()
    # tap bar & backbar
    bar_counter_taps()
    bar_counter_register("como_bar_register", cap_right=False)
    bar_counter_register("como_bar_register_end", cap_right=True)
    bar_counter_side()
    bar_stool()
    bar_mat()
    newspaper_rack()
    backbar_shelves()
    beer_cooler()
    tap_board()
    kitchen_pass()
    # wall art, murals & lighting
    wall_mural()
    photo_gallery("como_photo_gallery_a", seed=17)
    photo_gallery("como_photo_gallery_b", seed=29)
    neon_guitar()
    poster_beach()
    exit_sign()
    string_lights()
    red_tavern_lamps()
    arch_frame()
    # games & karaoke
    dartboard_cabinet()
    pool_table()
    cue_rack()
    karaoke_stage()
    mic_stand()
    pa_speaker()
    karaoke_tv()
    av_cart()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/como_tap_props.png")
    sheet(items, out, scale=3, cols=7, bg=(88, 96, 114))
    print("wrote", len(items), "props ->", out)
