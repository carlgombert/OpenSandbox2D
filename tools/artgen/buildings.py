"""Building props: whole buildings as one 3/4 sprite.

Geometry: footprint W x D tiles. Sprite = W*16 wide, D*16 + facade_h tall.
The roof occupies the top D*16 rows (the footprint seen from above, lifted by
the wall height); the south facade occupies the bottom facade_h rows. Anchor is
the bottom-left corner, so a map object at (x0*16, (y0+D)*16) sits exactly on
footprint tiles (x0..x0+W-1, y0..y0+D-1). Hitbox = footprint.

Doors are drawn on the bottom row centred on their footprint column, matching
door tiles the map builder stamps at (x0+col, y0+D-1).
"""
from __future__ import annotations

import math
import random
from dataclasses import dataclass, field
from typing import Optional

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, tnoise, vnoise, write_prop
from shapes import box, cylinder, door, drainpipe, streak, text, text_center, text_width, window

T = 16

WHITEBRICK = ["ashtray", "warmgrey", "grout", "putty", "stucco", "plaster", "limewash"]


@dataclass
class Door:
    col: int                  # footprint column (0-based)
    kind: str = "entrance"    # entrance | shop | double | metal | gate
    canopy: bool = True
    lamp: bool = True
    label: Optional[str] = None  # small plaque text above the door (entrance number)


@dataclass
class Sign:
    text: str
    col0: float               # start column (tiles, may be fractional)
    col1: float               # end column
    y: int = -1               # facade y (px from facade top); -1 = above ground floor
    bg: str = "navy"
    fg: str = "ivory"
    frame: str = "steel"
    neon: bool = False
    scale: int = 1


@dataclass
class Spec:
    id: str
    w: int
    d: int
    floors: int
    wall: str = "panel"       # panel | brick | whitebrick | plaster
    wall_ramp: Optional[list[str]] = None
    trim: str = "bone"
    roof: str = "flat"        # flat | pitched | sawtooth
    roof_ramp: Optional[list[str]] = None
    ground_h: int = 30
    floor_h: int = 22
    bay: int = 24
    win_w: int = 12
    win_h: int = 13
    doors: list[Door] = field(default_factory=list)
    signs: list[Sign] = field(default_factory=list)
    balconies: float = 0.0    # share of upper bays with balconies
    glazed: float = 0.5       # share of balconies that are glazed
    shopfront: bool = False   # big ground-floor windows
    ground_bars: bool = False # window bars on the ground floor
    lit_share: float = 0.0
    seed: int = 1
    roof_props: bool = True
    plinth: str = "cinder"
    arched: bool = False      # arched upper windows (older plaster buildings)
    columns: int = 0          # portico columns (station)
    cast: int = 0             # override shadow height
    windows_ground: bool = True
    grime: float = 0.5


def facade_height(s: Spec) -> int:
    return s.ground_h + (s.floors - 1) * s.floor_h + 6


def wall_color(s: Spec, r: list[str], x: int, y: int, fy: int) -> str:
    """Wall material pixel at facade coords (x, y); fy = facade top in sprite."""
    rng_seed = s.seed
    if s.wall == "panel":
        # precast panels: one per bay per floor; seams light/dark; mottled
        panel_w = s.bay * 2
        row_y = (y - 6) if y >= 6 else y
        level = (y - 6) // s.floor_h if y >= 6 else -1
        px = x % panel_w
        tone = 4.2 + (hash2(x // panel_w, level, rng_seed) - 0.5) * 1.0
        n = vnoise(x / 6, y / 6, rng_seed) - 0.5
        v = tone + n * 0.9
        if px == panel_w - 1:
            return rstep(r, 2)
        if px == 0:
            return rstep(r, 5)
        if y >= 6 and (y - 6) % s.floor_h == s.floor_h - 1:
            return rstep(r, 2)
        if y >= 6 and (y - 6) % s.floor_h == 0:
            return rstep(r, 5)
        fi = math.floor(v)
        return rstep(r, fi + (1 if bayer(x, y) < v - fi else 0))
    if s.wall in ("brick", "whitebrick"):
        row = y // 3
        off = 3 if row % 2 else 0
        if y % 3 == 2:
            return rstep(r, 1) if s.wall == "brick" else rstep(r, 2)
        if (x + off) % 6 == 5:
            return rstep(r, 2)
        tone = 3.6 + (hash2((x + off) // 6, row, rng_seed) - 0.5) * 2.0
        if y % 3 == 0:
            tone += 0.7
        return rstep(r, tone)
    # plaster
    n = tnoise(x / 8, y / 8, 64, rng_seed) - 0.5
    v = 4.0 + n * 1.2
    fi = math.floor(v)
    return rstep(r, fi + (1 if bayer(x, y) < v - fi else 0))


def build(s: Spec) -> tuple[Canvas, int]:
    r = s.wall_ramp or {
        "panel": RAMPS["panel"], "brick": RAMPS["brick"], "whitebrick": WHITEBRICK,
        "plaster": RAMPS["plaster_yellow"],
    }[s.wall]
    W = s.w * T
    roof_h = s.d * T
    fh = facade_height(s)
    H = roof_h + fh
    cv = Canvas(W, H)
    rng = random.Random(s.seed)
    fy = roof_h  # facade top in sprite coords

    # ---------------- facade wall
    for y in range(fh):
        for x in range(W):
            cv.set(x, fy + y, wall_color(s, r, x, y, fy))

    # cornice / parapet face (top 6 px of facade)
    for x in range(W):
        cv.set(x, fy, rstep(r, 6) if s.wall != "brick" else "brickpale")
        cv.set(x, fy + 1, rstep(r, 5))
        cv.set(x, fy + 2, rstep(r, 4))
        cv.set(x, fy + 3, rstep(r, 3))
        cv.set(x, fy + 4, rstep(r, 1))
        cv.set(x, fy + 5, darker(rstep(r, 3)) if bayer(x, 5) < 0.5 else rstep(r, 2))

    # plinth (cokol)
    gy0 = fy + fh - s.ground_h  # ground floor top
    for y in range(fh - 4, fh):
        for x in range(W):
            c = rstep(RAMPS["concrete"], 2.5 + (y == fh - 4) * 1.5 + (hash2(x // 8, y, s.seed) - 0.5))
            cv.set(x, fy + y, c)
    # splash grime above plinth
    for y in range(fh - 12, fh - 4):
        for x in range(W):
            if bayer(x, y) < (y - (fh - 12)) / 16 * s.grime + 0.05 * vnoise(x / 4, y, s.seed):
                cv.set(x, fy + y, darker(cv.get(x, fy + y)))

    bays = max(1, W // s.bay)
    bay_w = W / bays
    door_cols = {d.col for d in s.doors}

    # ---------------- upper floors
    for fl in range(1, s.floors):
        top = gy0 - fl * s.floor_h
        for b in range(bays):
            cx = int(b * bay_w + bay_w / 2)
            wx = cx - s.win_w // 2
            wy = top + 4
            seed = s.seed * 100 + fl * 10 + b
            col = int(cx // T)
            if s.columns and abs(cx - W // 2) < 3.5 * T:
                continue
            over_door = col in door_cols
            if over_door and s.wall == "panel":
                # stairwell window: narrow, offset half a floor (classic khrushchyovka)
                window(cv, cx - 4, top + 9, 8, 10, frame=s.trim, seed=seed, mullion=False)
                continue
            lit = rng.random() < s.lit_share
            curt = rng.choice([None, None, "pinklight", "cream", "linen", "salmon", "lavender"])
            if s.arched:
                window(cv, wx, wy + 1, s.win_w, s.win_h, frame=s.trim, seed=seed, curtains=curt,
                       style="lit" if lit else "day")
                # arch head
                for xx in range(s.win_w + 1):
                    dx = (xx - s.win_w / 2) / (s.win_w / 2)
                    hh = int(round(2.5 * math.sqrt(max(0, 1 - dx * dx))))
                    for k in range(hh):
                        cv.set(wx + xx, wy - k, s.trim if k == hh - 1 else "graphite")
                cv.set(cx, wy - 3, lighter(s.trim))
            else:
                window(cv, wx, wy, s.win_w, s.win_h, frame=s.trim, seed=seed, curtains=curt,
                       style="lit" if lit else "day")
            # balcony
            if rng.random() < s.balconies:
                balcony(cv, wx - 4, wy + s.win_h - 3, s.win_w + 9, rng, glazed=rng.random() < s.glazed)
            else:
                # grime streaks below sills
                for k in range(rng.randrange(0, 3)):
                    streak(cv, wx + rng.randrange(2, s.win_w - 1), wy + s.win_h + 2, rng.randrange(4, 10), seed + k)
                if rng.random() < 0.18:
                    ac_unit(cv, wx + s.win_w - 3, wy + s.win_h - 6)
                elif rng.random() < 0.08:
                    dish(cv, wx + s.win_w + 1, wy + 2)

    # ---------------- ground floor
    for b in range(bays):
        cx = int(b * bay_w + bay_w / 2)
        col = int(cx // T)
        if any(abs(cx - (d.col * T + T // 2)) < bay_w * 0.6 for d in s.doors):
            continue
        if not s.windows_ground or (s.columns and abs(cx - W // 2) < 3.5 * T):
            continue
        seed = s.seed * 100 + b
        if s.shopfront:
            sw = int(bay_w) - 6
            window(cv, cx - sw // 2, gy0 + 6, sw, s.ground_h - 13, frame="steel", seed=seed, mullion=True,
                   sill="cement")
        else:
            wy = gy0 + 7
            window(cv, cx - s.win_w // 2, wy, s.win_w, s.win_h, frame=s.trim, seed=seed,
                   curtains=rng.choice([None, "linen", "cream"]))
            if s.ground_bars:
                for xx in range(cx - s.win_w // 2 + 2, cx + s.win_w // 2, 3):
                    cv.vline(xx, wy + 1, s.win_h - 1, "irondark")
                cv.hline(cx - s.win_w // 2 + 1, wy + s.win_h // 2, s.win_w - 1, "irondark")

    # ---------------- doors
    for d in s.doors:
        cx = d.col * T + T // 2
        dw, dh = 12, 22
        dx, dy = cx - dw // 2, fy + fh - 4 - dh
        if d.kind == "shop":
            door(cv, dx, dy, dw, dh, RAMPS["metal"], style="double", glass=True, knob="chrome")
        elif d.kind == "double":
            door(cv, dx - 1, dy, dw + 2, dh, RAMPS["darkwood"], style="double", knob="brass")
        elif d.kind == "metal":
            door(cv, dx, dy, dw, dh, ["graphite", "slategreen", "oxidized", "verdigris", "sage"], style="metal",
                 knob="iron")
        elif d.kind == "gate":
            gw = 28
            gx0 = cx - gw // 2
            cv.rect(gx0 - 1, fy + fh - 4 - 26, gw + 2, 27, "soot")
            for yy in range(26):
                for xx in range(gw):
                    c = rstep(RAMPS["tin"], 2.5 + (0.8 if xx % 4 == 0 else 0) - (0.8 if xx % 4 == 3 else 0))
                    cv.set(gx0 + xx, fy + fh - 4 - 26 + yy, c)
            cv.hline(gx0, fy + fh - 4 - 13, gw, "steeldark")
            text_center(cv, cx, fy + fh - 4 - 22, "", "signalyellow")
        else:
            door(cv, dx, dy, dw, dh, RAMPS["wood"], style="panel")
        # steps
        cv.rect(dx - 3, fy + fh - 4, dw + 6, 2, "cement")
        cv.hline(dx - 3, fy + fh - 4, dw + 6, "sidewalk")
        cv.rect(dx - 3, fy + fh - 2, dw + 6, 2, "pavement")
        if d.canopy and d.kind != "gate":
            # concrete canopy slab with its shadow on the wall
            cy = dy - 5
            cv.rect(dx - 4, cy, dw + 8, 2, "fog")
            cv.hline(dx - 4, cy, dw + 8, "silver")
            cv.rect(dx - 4, cy + 2, dw + 8, 1, "concrete")
            cv.hline(dx - 3, cy + 3, dw + 6, darker(cv.get(dx - 3, cy + 3) or "graphite"))
            cv.hline(dx - 2, cy + 4, dw + 4, darker(cv.get(dx - 2, cy + 4) or "graphite"))
        if d.lamp:
            lx = dx + dw + 1
            ly = dy - 1
            cv.set(lx, ly, "iron")
            cv.set(lx + 1, ly, "iron")
            cv.set(lx + 1, ly + 1, "lamplight")
            cv.set(lx + 2, ly + 1, "honey")
        if d.label:
            pw = text_width(d.label) + 4
            px0 = cx - pw // 2
            cv.rect(px0, dy - 12, pw, 7, "navy")
            cv.frame(px0, dy - 12, pw, 7, "bone")
            text_center(cv, cx, dy - 11, d.label, "ivory")

    # ---------------- signs
    for sg in s.signs:
        x0, x1 = int(sg.col0 * T), int(sg.col1 * T)
        th = 5 * sg.scale + 4
        sy = sg.y if sg.y >= 0 else (fh - s.ground_h - th + 2)
        sy += fy
        if sg.neon:
            for i, ch in enumerate(sg.text):
                pass
            cv.rect(x0, sy, x1 - x0, th, "soot")
            cv.frame(x0, sy, x1 - x0, th, sg.frame)
            text_center(cv, (x0 + x1) // 2, sy + 2, sg.text, sg.fg, shadow=darker(sg.fg, 2), scale=sg.scale)
        else:
            cv.rect(x0, sy, x1 - x0, th, sg.bg)
            cv.hline(x0, sy, x1 - x0, lighter(sg.bg))
            cv.frame(x0 - 1, sy - 1, x1 - x0 + 2, th + 2, sg.frame)
            cv.hline(x0, sy + th + 1, x1 - x0, darker(cv.get(x0, sy + th + 1) or "graphite"))
            text_center(cv, (x0 + x1) // 2, sy + 2, sg.text, sg.fg, scale=sg.scale)

    # drainpipes at the ends
    drainpipe(cv, 2, fy + 3, fy + fh - 4)
    drainpipe(cv, W - 4, fy + 3, fy + fh - 4)

    # ---------------- roof
    rr = s.roof_ramp or {"flat": RAMPS["roof_tar"], "pitched": RAMPS["roof_tin"],
                         "sawtooth": RAMPS["roof_tin"]}[s.roof]
    if s.roof == "flat":
        flat_roof(cv, s, W, roof_h, rr, r, rng)
    elif s.roof == "pitched":
        pitched_roof(cv, s, W, roof_h, rr, rng)
    elif s.roof == "sawtooth":
        sawtooth_roof(cv, s, W, roof_h, rr, r, rng)

    # silhouette edge darkening at left/right ends of the facade (corners turn away)
    for y in range(fy, H):
        cv.set(0, y, darker(cv.get(0, y)))
        cv.set(W - 1, y, darker(darker(cv.get(W - 1, y))))
    return cv, fh


def balcony(cv: Canvas, x: int, y: int, w: int, rng: random.Random, glazed: bool) -> None:
    if glazed:
        # enclosed loggia: frames + mixed glass + corrugated lower panel
        h = 13
        top = y - 9
        cv.rect(x, top, w, h, "graphite")
        for xx in range(w):
            for yy in range(h):
                if yy < 7:
                    c = rstep(RAMPS["glass"], 4 + ((xx + yy) % 8 == 1) * 2 - yy * 0.2)
                    if xx % 5 == 0:
                        c = "linen"
                else:
                    c = rng.choice(["putty", "stucco"]) if xx % 2 else "grout"
                    if yy == 7:
                        c = "linen"
                cv.set(x + xx, top + yy, c)
        cv.hline(x - 1, top - 1, w + 2, "fog")
        cv.hline(x - 1, top + h, w + 2, "concrete")
        cv.hline(x, top + h + 1, w, "graphite")
    else:
        # slab + steel railing, with laundry sometimes
        cv.hline(x - 1, y + 3, w + 2, "fog")
        cv.hline(x - 1, y + 4, w + 2, "concrete")
        cv.hline(x, y + 5, w, "graphite")
        cv.hline(x, y - 3, w, "iron")
        for xx in range(0, w, 2):
            cv.vline(x + xx, y - 2, 5, "irondark")
        if rng.random() < 0.5:
            for xx in range(2, w - 2):
                if rng.random() < 0.6:
                    cv.set(x + xx, y - 2, rng.choice(["ivory", "skymid", "coral", "pinklight", "mustard"]))
                    cv.set(x + xx, y - 1, rng.choice(["ivory", "skymid", "coral", "linen"]))


def ac_unit(cv: Canvas, x: int, y: int) -> None:
    cv.rect(x, y, 7, 5, "silver")
    cv.hline(x, y, 7, "white")
    cv.rect(x + 1, y + 1, 3, 3, "steel")
    cv.set(x + 2, y + 2, "lead")
    cv.hline(x, y + 5, 7, "graphite")
    streak(cv, x + 5, y + 6, 8, x + y, 0.7)


def dish(cv: Canvas, x: int, y: int) -> None:
    for yy in range(5):
        for xx in range(5):
            dx, dy = xx - 2, yy - 2
            if dx * dx + dy * dy <= 5:
                cv.set(x + xx, y + yy, "silver" if dx + dy < 0 else "fog")
    cv.set(x + 2, y + 2, "steel")
    cv.set(x - 1, y + 3, "iron")
    cv.set(x - 1, y + 4, "iron")


def flat_roof(cv: Canvas, s: Spec, W: int, roof_h: int, rr: list[str], wall_r: list[str], rng: random.Random):
    # tar surface with seams, patches and puddles
    for y in range(roof_h):
        for x in range(W):
            n = vnoise(x / 9, y / 9, s.seed + 3) - 0.5
            strip = x % 20
            v = 4.5 + n * 1.1 + (0.35 if (x // 20) % 2 else 0)
            if strip == 0:
                v -= 1.2
            elif strip == 1:
                v += 0.8
            fi = math.floor(v)
            cv.set(x, y, rstep(rr, fi + (1 if bayer(x, y) < v - fi else 0)))
    # repair patches
    for _ in range(max(1, W // 60)):
        px, py = rng.randrange(6, W - 20), rng.randrange(6, max(7, roof_h - 14))
        pw, ph = rng.randrange(8, 18), rng.randrange(5, 9)
        for y in range(ph):
            for x in range(pw):
                cv.set(px + x, py + y, rstep(rr, 2 + (bayer(x, y) < 0.3)))
        cv.hline(px, py, pw, rstep(rr, 4))
    # puddle
    if roof_h > 30:
        cx, cy = rng.randrange(20, W - 20), rng.randrange(10, roof_h - 12)
        for y in range(-3, 4):
            for x in range(-7, 8):
                if (x / 7) ** 2 + (y / 3) ** 2 <= 1:
                    cv.set(cx + x, cy + y, "slateblue" if y < 0 else "storm")
        cv.hline(cx - 3, cy - 2, 3, "mist")
    # parapet: rim around the roof edge (lit top/left, dark right), front edge is facade cornice
    pr = RAMPS["concrete"]
    for x in range(W):
        cv.set(x, 0, pr[6])
        cv.set(x, 1, pr[5])
        cv.set(x, 2, pr[2])
        cv.set(x, roof_h - 3, pr[2])
        cv.set(x, roof_h - 2, pr[6])
        cv.set(x, roof_h - 1, pr[5])
    for y in range(roof_h):
        cv.set(0, y, pr[5])
        cv.set(1, y, pr[6])
        cv.set(2, y, pr[2]) if 2 < y < roof_h - 3 else None
        cv.set(W - 1, y, pr[2])
        cv.set(W - 2, y, pr[4])
        cv.set(W - 3, y, pr[1]) if 2 < y < roof_h - 3 else None
    if not s.roof_props:
        return
    # roof furniture: vent boxes, machine room, antennas
    def roof_box(x, y, w, d, h, ramp):
        box(cv, x, y, w, d, h, ramp, top_i=len(ramp) - 3)
        # shadow cast to the right/down on the tar
        for yy in range(y + 1, y + d + h + 2):
            for xx in range(x + w + 1, x + w + 1 + max(2, h // 2)):
                if 0 <= xx < W - 3 and 3 <= yy < roof_h - 3 and bayer(xx, yy) < 0.75:
                    cv.set(xx, yy, darker(cv.get(xx, yy)))
    if s.w >= 8 and roof_h >= 48:
        mx = rng.randrange(W // 4, W // 2)
        roof_box(mx, 8, 26, 10, 12, ["ashtray", "warmgrey", "mortardark", "grout", "putty", "stucco"])
        # door on machine room
        cv.rect(mx + 4, 8 + 10 + 4, 5, 8, "graphite")
    for _ in range(max(2, W // 40)):
        vx, vy = rng.randrange(8, W - 14), rng.randrange(6, roof_h - 16)
        if cv.get(vx, vy) in rr:
            roof_box(vx, vy, 6, 3, 4, RAMPS["tin"])
    for _ in range(max(1, W // 70)):
        ax, ay = rng.randrange(10, W - 10), rng.randrange(5, roof_h - 10)
        for k in range(12):
            cv.set(ax, ay + 6 - k, "iron" if k else "steeldark")
        cv.hline(ax - 3, ay - 3, 7, "steel")
        cv.hline(ax - 2, ay, 5, "steel")
        cv.set(ax + 1, ay + 7, "graphite")


def pitched_roof(cv: Canvas, s: Spec, W: int, roof_h: int, rr: list[str], rng: random.Random):
    ridge = int(roof_h * 0.36)
    over = 4  # eave overhang down onto the facade
    for y in range(roof_h + over):
        for x in range(W):
            if y < ridge:
                # back slope: shorter, darker
                v = 2.0 + (y / ridge) * 0.8
            else:
                t = (y - ridge) / max(1, roof_h + over - ridge)
                v = 4.6 - t * 1.6
            # sheet seams (tin) / tile courses
            if s.roof_ramp is RAMPS["roof_red"] or s.roof_ramp == RAMPS["roof_red"]:
                course = (y - ridge) % 5 if y >= ridge else y % 4
                if course == 0:
                    v -= 1.2
                if ((x + (3 if ((y - ridge) // 5) % 2 else 0)) % 6 == 0) and y >= ridge:
                    v -= 0.7
            else:
                if x % 6 == 0:
                    v -= 1.0
                elif x % 6 == 1:
                    v += 0.6
            v += (vnoise(x / 9, y / 6, s.seed) - 0.5) * 0.5
            fi = math.floor(v)
            # dither only in a 2-row band at each step boundary, so slopes read as smooth sheets
            frac = v - fi
            up = frac > 0.75 or (frac > 0.55 and bayer(x, y) < 0.5)
            cv.set(x, y, rstep(rr, fi + (1 if up else 0)))
    # ridge cap
    for x in range(W):
        cv.set(x, ridge - 1, rr[-1])
        cv.set(x, ridge, rr[-2])
        cv.set(x, ridge + 1, rr[1])
    # verge boards at the gable ends
    for y in range(roof_h + over):
        cv.set(0, y, "bark")
        cv.set(1, y, "barkmid")
        cv.set(W - 1, y, "trunkshadow")
        cv.set(W - 2, y, "bark")
    # eave: fascia + shadow on wall
    e = roof_h + over
    cv.hline(0, e - 1, W, "barkmid")
    cv.hline(0, e, W, "trunkshadow")
    for k in range(1, 4):
        for x in range(W):
            if bayer(x, k) < 1 - k * 0.3:
                c = cv.get(x, e + k)
                if c:
                    cv.set(x, e + k, darker(c))
    # gutter
    cv.hline(0, e - 2, W, "lead")
    # chimneys
    if s.roof_props:
        for _ in range(max(1, s.w // 7)):
            cx = rng.randrange(10, W - 16)
            box(cv, cx, ridge + 2, 8, 3, 12, RAMPS["brick"])
            cv.rect(cx + 1, ridge + 2, 6, 2, "soot")


def sawtooth_roof(cv: Canvas, s: Spec, W: int, roof_h: int, rr: list[str], wall_r, rng: random.Random):
    tooth = 16
    for y in range(roof_h):
        k = y % tooth
        for x in range(W):
            if k < 4:
                # north-light glazing strip (we see it from above as a dark band of glass)
                c = rstep(RAMPS["glass"], 2 + (1 if x % 6 == 0 else 0) + (bayer(x, y) < 0.3))
                if x % 12 == 0:
                    c = "steeldark"
                if k == 0:
                    c = "steel"
            else:
                t = (k - 4) / (tooth - 4)
                v = 4.8 - t * 2.2 + (0.6 if x % 6 == 1 else 0) - (0.9 if x % 6 == 0 else 0)
                v += (vnoise(x / 8, y / 4, s.seed) - 0.5) * 0.6
                fi = math.floor(v)
                c = rstep(rr, fi + (1 if bayer(x, y) < v - fi else 0))
            cv.set(x, y, c)
    for y in range(roof_h):
        cv.set(0, y, wall_r[5])
        cv.set(1, y, wall_r[4])
        cv.set(W - 1, y, wall_r[1])
        cv.set(W - 2, y, wall_r[2])
    cv.hline(0, 0, W, wall_r[5])
    cv.hline(0, roof_h - 1, W, wall_r[5])


# ======================================================================== catalogue
def specs() -> list[Spec]:
    out = []
    # 5-storey panel block (khrushchyovka): Block 7. Entrance 1 = Apartment 14, 1A = Nina, 2 = Lena
    out.append(Spec("bld_khrush_a", w=14, d=4, floors=5, wall="panel", balconies=0.45, glazed=0.55,
                    doors=[Door(3, "metal", label="1"), Door(7, "metal", label="1A"),
                           Door(10, "metal", label="2")], ground_bars=True,
                    seed=11, lit_share=0.0))
    # warm-grey twin on the south lane: Block 9 (communal flat + Gruzin's flat)
    out.append(Spec("bld_khrush_c", w=14, d=4, floors=5, wall="panel", wall_ramp=RAMPS["warmconcrete"],
                    balconies=0.55, glazed=0.5, doors=[Door(3, "metal", label="1"), Door(10, "metal", label="2")],
                    seed=24, trim="ivory", lit_share=0.0))
    # 4-storey brick block at the east end of the south lane: Block 11 (Vika, Peter + Morrie, Arkady)
    out.append(Spec("bld_brick_b", w=14, d=4, floors=4, wall="brick", balconies=0.6, glazed=0.35,
                    doors=[Door(2, "metal", label="1"), Door(7, "metal", label="2"), Door(11, "metal", label="3")],
                    seed=25, trim="linen"))
    # cooler-grey variant, 4 storeys, used for home (one entrance)
    out.append(Spec("bld_khrush_b", w=10, d=4, floors=4, wall="panel", wall_ramp=RAMPS["coolconcrete"],
                    balconies=0.5, glazed=0.4, doors=[Door(5, "metal", label="3")], seed=12, trim="linen"))
    # silicate-brick block with ground floor shop (furniture store)
    out.append(Spec("bld_shop", w=10, d=4, floors=3, wall="whitebrick", shopfront=True,
                    doors=[Door(5, "shop", canopy=False)],
                    signs=[Sign("FURNITURE", 1.2, 8.8, bg="navy", fg="signalyellow", frame="steel", scale=2)],
                    balconies=0.35, glazed=0.6, seed=13, trim="ivory"))
    # old two-storey red brick bar / casino, pitched tin roof
    out.append(Spec("bld_bar", w=9, d=4, floors=2, wall="brick", roof="pitched", roof_ramp=RAMPS["roof_tin"],
                    doors=[Door(4, "double", canopy=False)], ground_h=32, floor_h=24,
                    signs=[Sign("BAR", 0.6, 3.4, neon=True, fg="neonpink", frame="magenta", scale=2),
                           Sign("CASINO", 5.0, 8.4, neon=True, fg="lamplight", frame="amber", scale=1)],
                    seed=14, trim="woodlight", arched=True))
    # neoclassical station hall: yellow plaster, white trim, columns, clock
    out.append(Spec("bld_station", w=16, d=5, floors=2, wall="plaster", roof="pitched",
                    roof_ramp=RAMPS["roof_green"], ground_h=36, floor_h=26, win_w=12, win_h=16,
                    doors=[Door(8, "double", canopy=False, lamp=False)], arched=True, columns=7,
                    signs=[],
                    seed=15, trim="ivory"))
    # brick 4-storey with balconies (filler block)
    out.append(Spec("bld_brick_a", w=12, d=4, floors=4, wall="brick", balconies=0.6, glazed=0.3,
                    doors=[Door(6, "metal", label="7")], seed=16, trim="linen"))
    # factory hall: red brick, sawtooth roof, big gate
    out.append(Spec("bld_factory", w=20, d=7, floors=2, wall="brick", roof="sawtooth", ground_h=40, floor_h=30,
                    bay=32, win_w=24, win_h=20, doors=[Door(10, "gate", canopy=False, lamp=True),
                                                      Door(3, "metal")],
                    signs=[Sign("PRESSWORKS", 5.5, 14.5, bg="burgundy", fg="ivory", frame="golddark",
                                y=4, scale=2)],
                    seed=17, trim="steel", ground_bars=False))
    # factory admin block
    out.append(Spec("bld_factory_office", w=8, d=3, floors=2, wall="panel", wall_ramp=RAMPS["coolconcrete"],
                    doors=[Door(2, "metal", label="A")], seed=18, trim="bone", balconies=0))
    # farmhouse: whitewashed, red pitched roof
    out.append(Spec("bld_farmhouse", w=7, d=4, floors=1, wall="plaster", wall_ramp=RAMPS["plaster_blue"],
                    roof="pitched", roof_ramp=RAMPS["roof_red"], ground_h=34,
                    doors=[Door(3, "entrance", canopy=True)], seed=19, trim="ivory"))
    # tin shed / workshop (mechanic)
    out.append(Spec("bld_shed", w=6, d=3, floors=1, wall="plaster", wall_ramp=RAMPS["tin"], roof="pitched",
                    roof_ramp=RAMPS["rust"], ground_h=30, doors=[Door(3, "gate", canopy=False, lamp=False)],
                    windows_ground=False, seed=20, trim="steel"))
    # row of garages
    out.append(Spec("bld_garages", w=12, d=3, floors=1, wall="whitebrick", ground_h=26, roof="flat",
                    roof_ramp=RAMPS["roof_tar"], doors=[], windows_ground=False, seed=21, roof_props=False))
    # beach cafe / kiosk pavilion
    out.append(Spec("bld_pavilion", w=6, d=3, floors=1, wall="plaster", wall_ramp=RAMPS["plaster_blue"],
                    shopfront=True, roof="flat", ground_h=30, doors=[Door(1, "shop", canopy=False)],
                    signs=[Sign("KVAS", 2.2, 5.6, bg="crimson", fg="ivory", frame="ivory")],
                    seed=22, roof_props=False))
    # boiler house with tall chimney drawn as a separate prop
    out.append(Spec("bld_boilerhouse", w=6, d=4, floors=2, wall="brick", roof="flat", floor_h=20,
                    doors=[Door(2, "metal")], seed=23, roof_props=True))
    return out


def garage_doors(cv: Canvas, s: Spec, fh: int) -> None:
    W = s.w * T
    fy = s.d * T
    colors = ["slategreen", "storm", "maroon", "oxidized", "slateblue", "sienna"]
    rng = random.Random(s.seed)
    for i in range(0, s.w // 2):
        gx0 = i * 32 + 3
        gw = 26
        gy0 = fy + 7
        gh = fh - 11
        base = rng.choice(colors)
        cv.rect(gx0 - 1, gy0 - 1, gw + 2, gh + 1, "soot")
        for yy in range(gh):
            for xx in range(gw):
                c = base
                if xx == gw // 2:
                    c = darker(base, 2)
                elif xx in (0, gw // 2 + 1):
                    c = lighter(base)
                elif yy % 5 == 0:
                    c = lighter(base)
                if hash2(gx0 + xx, gy0 + yy, 5) < 0.06:
                    c = "rust"
                cv.set(gx0 + xx, gy0 + yy, c)
        cv.set(gx0 + gw // 2 - 2, gy0 + gh // 2, "iron")
        cv.set(gx0 + gw // 2 + 2, gy0 + gh // 2, "iron")
        # number painted above
        text(cv, gx0 + gw // 2 - 3, fy + 1, f"{i + 1:02d}"[-2:], "linen")


def station_portico(cv: Canvas, s: Spec, fh: int) -> None:
    """Columns + pediment + clock for the station hall."""
    W = s.w * T
    fy = s.d * T
    cxm = W // 2
    pw = 7 * T
    x0 = cxm - pw // 2
    # projecting portico wall slightly lighter
    for y in range(fy + 6, fy + fh - 4):
        for x in range(x0, x0 + pw):
            c = cv.get(x, y)
            if c in RAMPS["plaster_yellow"] and bayer(x, y) < 0.5:
                cv.set(x, y, lighter(c))
    # pediment triangle above the facade top (over the roof)
    ph = 14
    for k in range(ph):
        half = int((pw / 2) * (1 - k / ph))
        for x in range(cxm - half, cxm + half):
            c = "plaster" if k > 0 else "ivory"
            if x in (cxm - half, cxm - half + 1):
                c = "ivory"
            elif x in (cxm + half - 1, cxm + half - 2):
                c = "stucco"
            cv.set(x, fy - k, c)
    # star + clock
    cv.ellipse(cxm, fy - 5, 4, 4, "ivory")
    cv.ellipse(cxm, fy - 5, 3, 3, "bone")
    cv.set(cxm, fy - 7, "ink")
    cv.set(cxm, fy - 6, "ink")
    cv.set(cxm + 1, fy - 5, "ink")
    cv.set(cxm + 2, fy - 5, "ink")
    for (dx, dy) in ((0, -12), (-1, -11), (1, -11), (0, -11), (0, -10)):
        cv.set(cxm + dx, fy + dy - 2, "crimson")
    # recessed hall behind the columns: darker plaster + tall windows
    for y in range(fy + 16, fy + fh - 4):
        for x in range(x0 + 2, x0 + pw - 2):
            cv.set(x, y, darker(cv.get(x, y)) if bayer(x, y) < 0.7 else cv.get(x, y))
    for wxp in (x0 + 18, x0 + pw - 30):
        window(cv, wxp, fy + 22, 12, 22, frame="ivory", seed=wxp, sill=None)
    # entablature with the name
    cv.rect(x0 - 2, fy + 6, pw + 4, 10, "bone")
    cv.hline(x0 - 2, fy + 6, pw + 4, "ivory")
    cv.hline(x0 - 2, fy + 15, pw + 4, "putty")
    text_center(cv, cxm, fy + 8, "STATION", "crimson", shadow="linen")
    # columns
    n = s.columns
    for i in range(n):
        cx = x0 + 6 + int(i * (pw - 12) / (n - 1))
        if abs(cx - cxm) < 9:
            continue  # keep the doorway clear
        top = fy + 16
        bot = fy + fh - 4
        for y in range(top, bot):
            for xx in range(-2, 3):
                shade = {-2: "stucco", -1: "ivory", 0: "bone", 1: "linen", 2: "putty"}[xx]
                cv.set(cx + xx, y, shade)
        cv.hline(cx - 3, top, 7, "ivory")
        cv.hline(cx - 3, top + 1, 7, "linen")
        cv.hline(cx - 3, bot - 2, 7, "linen")
        cv.hline(cx - 3, bot - 1, 7, "putty")


def generate() -> list[tuple[str, Canvas]]:
    out = []
    for s in specs():
        cv, fh = build(s)
        if s.id == "bld_garages":
            garage_doors(cv, s, fh)
        if s.id == "bld_station":
            station_portico(cv, s, fh)
        W, H = cv.w, cv.h
        cast = s.cast or int(fh * 0.55)
        write_prop(cv, s.id, anchor=(0, H), hitbox=(0, H - s.d * T, W, s.d * T), subdir="buildings",
                   building=True, castHeight=cast, shadow={"mode": "none"})
        out.append((s.id, cv))
    return out


def footprints() -> dict[str, dict]:
    """Footprint + door columns for the map builder."""
    res = {}
    for s in specs():
        res[s.id] = {"w": s.w, "d": s.d, "doors": [d.col for d in s.doors if d.kind != "gate" or True]}
    return res


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/buildings.png")
    sheet(items, out, scale=2, cols=3)
    print("wrote", len(items), "->", out)
