"""Moscow buildings, part 2: the red fortress wall and its towers, the clock-tower gate,
the onion-dome cathedral, the department store, the theatre, and the palace and gold
domes that show over the wall.

Run:  python3 buildings_moscow_red.py [preview.png]
"""
from __future__ import annotations

import random

import buildings_civic as civic
from buildings import Door, Spec, T, build
from moscow_parts import (BRONZE, GOLD, GREENROOF, IVORY_COL, KREMLIN, LIMESTONE, arch_window, balustrade,
                          brick_wall, clock, column, cornice, dome_paint, drum, flagpole, lift, onion, pediment,
                          pilaster, rect_window, rusticate, smooth_wall, spire, star, string_course, tent)
from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep
from shapes import text_center

OUT: list[tuple[str, Canvas]] = []
WHITESTONE = ["mortardark", "grout", "putty", "stucco", "linen", "bone", "ivory"]


def save(cv: Canvas, bid: str, d: int, fh: int, cast: int | None = None, **extra) -> None:
    civic.save_building(cv, bid, d, fh, cast, **extra)
    OUT.append((bid, cv))


def merlons(cv: Canvas, x0: int, x1: int, y: int, h: int = 11, period: int = 16, w: int = 10) -> None:
    """Swallowtail ('M') merlons standing on the front edge at y, rising h px."""
    for mx in range(x0 + (period - w) // 2, x1, period):
        for yy in range(h):
            for xx in range(w):
                notch = yy < 4 and w // 2 - 2 <= xx <= w // 2 + 1 and yy < 4 - abs(xx - (w - 1) / 2) * 0.9
                if notch:
                    continue
                v = 5.0 if xx < 2 else (2.8 if xx >= w - 2 else 4.0)
                if yy < 2:
                    v += 1.0
                v += (hash2(mx + xx, yy, 7) - 0.5) * 0.8
                cv.set(mx + xx, y - h + yy, rstep(KREMLIN, v))
        cv.rect(mx + w // 2 - 1, y - h + 5, 2, 3, "void")       # loophole
        for yy in range(h):                                        # dark edge against the walkway
            for xx in (-1, w):
                if cv.get(mx + xx, y - h + yy) not in KREMLIN or xx == w:
                    cv.set(mx + xx, y - h + yy, "oxblood" if xx == w else "brickdeep")
        cv.vline(mx + w, y - h + 2, h - 2, darker(cv.get(mx + w, y - 1) or "brickdeep"))


def wall_top(cv: Canvas, x0: int, x1: int, y0: int, y1: int) -> None:
    """Walkway on top of a wall, seen from above: worn brick paving, lit back parapet."""
    walk = ["coal", "soot", "umber", "sepia", "claydull", "toast"]
    for y in range(y0, y1):
        for x in range(x0, x1):
            v = 2.4 + (hash2(x // 5, y // 3, 3) - 0.5) * 0.9 - (0.7 if (y - y0) % 3 == 2 else 0)
            cv.set(x, y, rstep(walk, v))
    cv.hline(x0, y0, x1 - x0, "brickmid")       # low back parapet, lit top
    cv.hline(x0, y0 + 1, x1 - x0, "brickdeep")


# ======================================================================== wall + towers
def kremlin_wall() -> None:
    W, d, fh, M = 64, 1, 58, 12
    cv = Canvas(W, M + d * T + fh)
    fy = M + d * T
    wall_top(cv, 0, W, M, fy)
    brick_wall(cv, 0, W, fy, fy + fh, KREMLIN, seed=5)
    # white-stone plinth and a slight batter at the foot
    for y in range(fy + fh - 8, fy + fh):
        for x in range(W):
            cv.set(x, y, rstep(WHITESTONE, 3.4 + (y == fy + fh - 8) * 1.5 + (hash2(x // 8, y, 9) - 0.5)))
    # blind arcade band and arrow slits under the merlons
    for x in range(4, W, 16):
        cv.rect(x + 3, fy + 8, 2, 6, "brickdeep")
        cv.set(x + 3, fy + 8, "oxblood")
    for x in range(W):
        if (x // 4) % 2 == 0:
            cv.set(x, fy + 3, "brickdeep")
        cv.set(x, fy + 4, "brickmid")
    merlons(cv, 0, W, fy + 1)
    for y in range(fy, fy + fh):                          # lit left seam, shadowed right seam stay subtle
        if bayer(0, y) < 0.3:
            cv.set(W - 1, y, darker(cv.get(W - 1, y)))
    save(cv, "bld_msk_kwall", d, fh, cast=int(fh * 0.9))


def tower_body(cv: Canvas, W: int, fy: int, fh: int, seed: int) -> None:
    brick_wall(cv, 0, W, fy, fy + fh, KREMLIN, seed=seed)
    for y in range(fy + fh - 8, fy + fh):
        for x in range(W):
            cv.set(x, y, rstep(WHITESTONE, 3.4 + (y == fy + fh - 8) * 1.5))
    for x in (0, 1, W - 2, W - 1):                      # corner edges
        for y in range(fy, fy + fh):
            c = cv.get(x, y)
            cv.set(x, y, lighter(c) if x < 2 else darker(c))
    for y in range(fy + 14, fy + fh - 14, 22):          # loopholes
        cv.rect(W // 2 - 1, y, 3, 6, "void")
        cv.hline(W // 2 - 2, y - 1, 5, "bricklight")


def kremlin_tower() -> None:
    W, d, fh = 48, 2, 88
    stages = 130
    cv = Canvas(W, stages + d * T + fh)
    fy = stages + d * T
    wall_top(cv, 0, W, stages, fy)
    tower_body(cv, W, fy, fh, seed=11)
    # machicolation band with merlons
    for x in range(W):
        cv.set(x, fy + 2, "bone"); cv.set(x, fy + 3, "putty")
        if x % 6 in (0, 1):
            cv.set(x, fy + 4, "brickdeep"); cv.set(x, fy + 5, "brickdeep")
    merlons(cv, 0, W, fy + 1, h=10, period=12, w=8)
    # upper tier: narrower brick block with white-stone trim and a lucarne
    ty = fy - 14 - 30
    brick_wall(cv, 8, W - 8, ty, fy - 12, KREMLIN, seed=12)
    cv.hline(7, ty - 1, W - 14, "ivory")
    cv.hline(7, fy - 13, W - 14, "bone")
    arch_window(cv, W // 2 - 4, ty + 12, 8, 12, frame="ivory", glass=["abyss", "void", "night"], mullions=False)
    # green tent with a gilded weather ball and the ruby star
    tent(cv, W // 2, ty - 2, 16, 54, GREENROOF)
    for k in (14, 30):
        cv.rect(W // 2 - 2, ty - 2 - k - 4, 5, 6, "bone")
        cv.rect(W // 2 - 1, ty - 2 - k - 2, 3, 3, "abyss")
    spire(cv, W // 2, ty - 56, 12, GOLD, w=1)
    star(cv, W // 2, ty - 74, 6)
    save(cv, "bld_msk_ktower", d, fh, cast=int(fh * 1.2),
         lights=[{"offset": [W // 2, -(cv.h - (ty - 74))], "radius": 30, "color": [1.0, 0.25, 0.2],
                  "intensity": 0.8, "nightOnly": True}])


def clock_tower() -> None:
    W, d, fh = 96, 3, 104
    stages = 200
    cv = Canvas(W, stages + d * T + fh)
    fy = stages + d * T
    cx = W // 2
    wall_top(cv, 0, W, stages, fy)
    tower_body(cv, W, fy, fh, seed=21)
    # the gate: deep arch, iron portcullis, white-stone surround, an icon above
    gtop = fy + 36
    for y in range(gtop - 10, fy + fh - 4):
        for x in range(cx - 18, cx + 19):
            dx = (x - cx) / 18.5
            if y < gtop and dx * dx + ((y - gtop) / 10.0) ** 2 > 1:
                continue
            edge = abs(x - cx) >= 16 or (y < gtop and dx * dx + ((y - gtop) / 10.0) ** 2 > 0.8)
            cv.set(x, y, "ivory" if edge and x < cx else ("putty" if edge else "void"))
    for x in range(cx - 14, cx + 15, 4):
        cv.vline(x, gtop - 6, fy + fh - gtop + 2, "irondark")
    for y in range(gtop, fy + fh - 4, 5):
        cv.hline(cx - 14, y, 29, "irondark")
    cv.rect(cx - 6, fy + 10, 13, 14, "golddark")
    cv.rect(cx - 5, fy + 11, 11, 12, "navy")
    cv.ellipse(cx + 0.5, fy + 16.5, 3, 3, "honey")
    merlons(cv, 0, W, fy + 1, h=10, period=12, w=8)
    # stage 1: white-stone arcade tier with pinnacles
    s1 = fy - 8 - 34
    brick_wall(cv, 10, W - 10, s1, fy - 8, KREMLIN, seed=22)
    for ax in range(18, W - 18, 16):
        arch_window(cv, ax, s1 + 14, 8, 14, frame="ivory", glass=["abyss", "void", "night"], mullions=False)
    for px in (10, W - 14):
        cv.rect(px, s1 - 14, 4, 14, "bone")
        cv.vline(px, s1 - 14, 14, "ivory")
        spire(cv, px + 2, s1 - 14, 10, GOLD, w=1)
    cornice(cv, 8, W - 8, s1 - 4, WHITESTONE, depth=4)
    # stage 2: the clock storey, four gilded pinnacles, black-and-gold dial
    s2 = s1 - 4 - 40
    brick_wall(cv, 18, W - 18, s2, s1 - 4, KREMLIN, seed=23)
    cv.ellipse(cx + 0.5, s2 + 20.5, 16, 16, "golddark")
    cv.ellipse(cx + 0.5, s2 + 20.5, 15, 15, "gold")
    cv.ellipse(cx + 0.5, s2 + 20.5, 13, 13, "abyss")
    cv.ellipse(cx + 0.5, s2 + 20.5, 12, 12, "navy")
    for i in range(12):
        import math
        a = i * math.pi / 6
        cv.set(int(round(cx + math.cos(a) * 10)), int(round(s2 + 20 + math.sin(a) * 10)), "gold")
    cv.line(cx, s2 + 20, cx + 5, s2 + 14, "gold")
    cv.line(cx, s2 + 20, cx - 2, s2 + 11, "honey")
    for px in (18, W - 22):
        cv.rect(px, s2 - 10, 4, 10, "bone")
        spire(cv, px + 2, s2 - 10, 9, GOLD, w=1)
    cornice(cv, 16, W - 16, s2 - 4, WHITESTONE, depth=4)
    # stage 3: open belfry in white stone
    s3 = s2 - 4 - 28
    smooth_wall(cv, 28, W - 28, s3, s2 - 4, WHITESTONE, seed=24)
    for ax in (cx - 14, cx - 4, cx + 6):
        arch_window(cv, ax, s3 + 10, 8, 14, frame="ivory", glass=["abyss", "void"], mullions=False)
    balustrade(cv, 26, W - 26, s2 - 12, WHITESTONE, h=6)
    # green tent with lucarnes, gilded needle, the big star
    tent(cv, cx, s3 - 2, 22, 70, GREENROOF)
    for k, half in ((16, 12), (34, 6), (50, 0)):
        for dx in range(-half, half + 1, 6):
            cv.rect(cx + dx - 2, s3 - 2 - k - 4, 5, 6, "bone")
            cv.rect(cx + dx - 1, s3 - 2 - k - 2, 3, 3, "abyss")
    spire(cv, cx, s3 - 72, 14, GOLD, w=2)
    star_y = s3 - 72 - 14 - 7
    star(cv, cx, star_y, 8)
    save(cv, "bld_msk_clocktower", d, fh, cast=int(fh * 1.3),
         lights=[{"offset": [cx, -(cv.h - star_y)], "radius": 44, "color": [1.0, 0.25, 0.2], "intensity": 1.0,
                  "nightOnly": True},
                 {"offset": [cx, -(cv.h - (s2 + 20))], "radius": 36, "color": [1.0, 0.85, 0.55], "intensity": 0.6,
                  "nightOnly": True}])
    glow = Canvas(cv.w, cv.h)
    star(glow, cx, star_y, 8, lit=True)
    civic.save_overlay(glow, "bld_msk_clocktower_glow")
    OUT.append(("bld_msk_clocktower_glow", glow))


# ======================================================================== cathedral
def kokoshniks(cv: Canvas, x0: int, x1: int, y: int, size: int, fill: list[str]) -> None:
    """A row of ogee gable arches (kokoshniks) standing on y."""
    for kx in range(x0, x1 - size + 1, size):
        c = kx + size / 2
        for yy in range(size):
            half = (size / 2) * (1 - (yy / size) ** 1.6)
            for x in range(int(c - half), int(c + half) + 1):
                edge = x <= c - half + 1 or x >= c + half - 1
                cv.set(x, y - yy, "ivory" if edge else rstep(fill, 2.6 + (bayer(x, yy) - 0.5) * 0.6))
        cv.set(int(c), y - size, "gold")


def chapel(cv: Canvas, cx: int, base: int, half: int, drum_h: int, dome_r: float, dome_h: int, paint,
           body_h: int = 0) -> None:
    """A chapel tower: optional brick body, kokoshnik ring, drum, onion dome."""
    y = base
    if body_h:
        brick_wall(cv, cx - half, cx + half + 1, y - body_h, y, KREMLIN, seed=cx)
        for x in (cx - half, cx + half):
            cv.vline(x, y - body_h, body_h, "ivory" if x < cx else "putty")
        y -= body_h
        kokoshniks(cv, cx - half, cx + half + 1, y, max(6, (2 * half + 1) // 3), KREMLIN)
        y -= 3
    drum(cv, cx, y - drum_h, y, max(4, int(dome_r * 0.6)), WHITESTONE)
    onion(cv, cx, y - drum_h + 1, dome_r, dome_h, paint)


def cathedral() -> None:
    W, d, fh = 224, 6, 62
    top_extra = 150
    cv = Canvas(W, top_extra + d * T + fh)
    fy = top_extra + d * T
    cx = W // 2
    # roof plane: the gallery terrace seen from above (brick walkway, white parapet)
    for y in range(top_extra + 20, fy):
        for x in range(W):
            v = 3.0 + (hash2(x // 6, y // 3, 4) - 0.5) * 0.6 - (0.9 if x % 6 == 0 else 0) + (0.5 if x % 6 == 1 else 0)
            cv.set(x, y, rstep(GREENROOF, v))
    cv.hline(0, top_extra + 20, W, "lichen")
    # gallery front: red brick, white-stone arcade, porch stair
    brick_wall(cv, 0, W, fy, fy + fh, KREMLIN, seed=31)
    for ax in range(6, W - 10, 18):
        if abs(ax + 5 - cx) < 20:
            continue
        arch_window(cv, ax, fy + 26, 10, 22, frame="ivory", glass=["abyss", "night", "windowdark", "lamport"],
                    mullions=False)
    for x in range(W):
        cv.set(x, fy, "ivory"); cv.set(x, fy + 1, "bone")
        if x % 4 < 2:
            cv.set(x, fy + 2, "putty")
    for y in range(fy + fh - 6, fy + fh):
        for x in range(W):
            cv.set(x, y, rstep(WHITESTONE, 3.4 + (y == fy + fh - 6) * 1.5))
    # tall front porch with an ogee hood over the door
    for y in range(fy - 8, fy + fh - 6):
        for x in range(cx - 18, cx + 19):
            cv.set(x, y, rstep(KREMLIN, 3.4 + (0.8 if x < cx - 12 else 0) + (hash2(x // 6, y // 3, 6) - 0.5)))
    kokoshniks(cv, cx - 18, cx + 19, fy - 8, 12, ["sage", "lichen", "mint", "seafoam"])
    arch_window(cv, cx - 8, fy + 30, 16, fh - 36, frame="gold", glass=["umber", "sepia", "lamport", "amber", "honey"],
                mullions=False)
    # chapels, back (higher on screen) to front
    swirl_gy = dome_paint(["thicket", "emerald", "jade", "mint", "seafoam"], "swirl", ["sepia", "tan", "linen", "ivory", "white"])
    chev_rg = dome_paint(["oxblood", "maroon", "crimson", "signalred", "coral"], "chevron", ["thicket", "emerald", "jade", "mint", "seafoam"])
    diamond = dome_paint(["brassdark", "golddark", "gold", "honey", "cream"], "diamond", ["thicket", "emerald", "jade", "mint"])
    stripes_b = dome_paint(["navy", "indigo", "denimmid", "skymid", "sky"], "stripes", ["tan", "linen", "ivory", "white"])
    plain_gold = dome_paint(["brassdark", "golddark", "gold", "honey", "cream"])
    zig = dome_paint(["mossdark", "fern", "applegreen", "leafbright"], "chevron", ["golddark", "gold", "honey", "cream"])
    back = top_extra + 26
    chapel(cv, cx - 52, back + 8, 12, 16, 14, 30, stripes_b, body_h=26)
    chapel(cv, cx + 52, back + 8, 12, 16, 14, 30, diamond, body_h=26)
    # central tent tower
    tb = back + 30
    brick_wall(cv, cx - 16, cx + 17, tb - 40, tb, KREMLIN, seed=32)
    kokoshniks(cv, cx - 16, cx + 17, tb - 40, 11, KREMLIN)
    kokoshniks(cv, cx - 11, cx + 12, tb - 51, 8, KREMLIN)
    oct_top = tb - 60
    brick_wall(cv, cx - 11, cx + 12, oct_top - 14, oct_top, KREMLIN, seed=33)
    for wx in range(cx - 8, cx + 9, 5):
        cv.vline(wx, oct_top - 11, 8, "ivory")
    tent(cv, cx, oct_top - 14, 13, 64, ["oxblood", "maroon", "crimson", "terracotta", "bricklight", "brickpale"])
    for k in range(4, 60, 8):                            # white diaper pattern on the tent
        half = 13 * (1 - k / 64)
        for dx in range(-int(half) + 2, int(half) - 1, 4):
            cv.set(cx + dx, oct_top - 14 - k, "ivory")
    onion(cv, cx, oct_top - 77, 6, 14, plain_gold, tip=3)
    # front chapels, lower and wider apart, plus a small belfry dome
    chapel(cv, cx - 86, fy + 2, 14, 18, 17, 36, swirl_gy, body_h=34)
    chapel(cv, cx + 86, fy + 2, 14, 18, 17, 36, chev_rg, body_h=34)
    chapel(cv, cx - 30, fy - 4, 9, 10, 10, 22, zig, body_h=18)
    chapel(cv, cx + 30, fy - 4, 9, 10, 10, 22, plain_gold, body_h=18)
    save(cv, "bld_msk_cathedral", d, fh, cast=int(fh * 1.6))


# ======================================================================== department store
GUM = Spec("bld_msk_gum", w=35, d=6, floors=3, wall="plaster", wall_ramp=LIMESTONE, trim="ivory", roof="flat",
           ground_h=46, floor_h=28, bay=32, win_w=12, win_h=16, doors=[Door(17, "shop", canopy=False, lamp=False)],
           seed=41, roof_props=False, grime=0.2, windows_ground=False, lit_share=0.3)


def gum() -> None:
    s = GUM
    base, fh = build(s)
    extra = 44
    cv = lift(base, extra)
    fy = s.d * T + extra
    gy0 = fy + fh - s.ground_h
    bot = fy + fh - 4
    W = s.w * T
    cx = W // 2
    smooth_wall(cv, 0, W, fy + 6, bot, LIMESTONE, seed=41, lo=4.0, hi=4.8)
    # glass arcade roofs seen from above: three barrel vaults with steel ribs
    for i, (y0, y1) in enumerate(((extra + 8, extra + 30), (extra + 36, extra + 58), (extra + 64, extra + 88))):
        for y in range(y0, y1):
            t = (y - y0) / (y1 - y0)
            for x in range(6, W - 6):
                v = 2.2 + (1 - abs(t - 0.4) * 2.2) * 2.6 + ((x + y) % 11 == 3) * 1.2
                c = rstep(RAMPS["glass"], v + (bayer(x, y) - 0.5) * 0.5)
                if x % 12 == 0:
                    c = "steeldark"
                cv.set(x, y, c)
        cv.hline(6, y0, W - 12, "silver")
        cv.hline(6, y1 - 1, W - 12, "graphite")
    # ground-floor shop arcade: arched shop windows with awnings
    rng = random.Random(41)
    for ax in range(10, W - 30, 30):
        if abs(ax + 11 - cx) < 40:
            continue
        arch_window(cv, ax, gy0 + 16, 22, bot - gy0 - 20, frame="bone", lit=True,
                    glass=["sepia", "lamport", "amber", "honey", "lamplight", "cream"])
        awn = rng.choice([("crimson", "ivory"), ("jade", "ivory"), ("navy", "ivory")])
        for k in range(4):
            for x in range(ax - 1, ax + 23):
                cv.set(x, gy0 + 2 + k, awn[(x // 3) % 2] if k < 3 else darker(awn[0]))
    string_course(cv, 0, W, gy0 - 1, IVORY_COL)
    # upper floors: paired arched windows between pilasters
    for fl in (1, 2):
        top = gy0 - fl * s.floor_h
        for wx in range(14, W - 20, 32):
            if abs(wx + 9 - cx) < 44:
                continue
            arch_window(cv, wx, top + 9, 8, 13, frame="ivory", lit=rng.random() < 0.3)
            arch_window(cv, wx + 11, top + 9, 8, 13, frame="ivory", lit=rng.random() < 0.3)
    for px in range(0, W, 64):
        pilaster(cv, px + 2, fy + 8, gy0 - 1, IVORY_COL, w=4)
    cornice(cv, 0, W, fy + 1, IVORY_COL, depth=6)
    # central portal block, sign, and a small tower with a green tent
    smooth_wall(cv, cx - 40, cx + 41, fy - 6, bot, ["tan", "biscuit", "linen", "bone", "ivory", "white"], seed=42)
    arch_window(cv, cx - 24, fy + 40, 48, bot - fy - 40, frame="bone",
                glass=["umber", "sepia", "lamport", "amber", "honey", "lamplight"], keystone="gold")
    cv.rect(cx - 70, gy0 - 22, 141, 11, "maroon")
    cv.frame(cx - 70, gy0 - 22, 141, 11, "gold")
    text_center(cv, cx, gy0 - 19, "STATE DEPARTMENT STORE", "gold")
    cornice(cv, cx - 44, cx + 45, fy - 10, IVORY_COL, depth=5)
    tent(cv, cx, fy - 11, 30, 32, GREENROOF)
    spire(cv, cx, fy - 43, 8, GOLD, w=1)
    cv.ellipse(cx + 0.5, fy - 49, 2, 2, "gold")
    for tx in (30, W - 30):                                     # corner turrets
        smooth_wall(cv, tx - 14, tx + 15, fy - 16, fy + 2, LIMESTONE, seed=tx)
        arch_window(cv, tx - 3, fy - 10, 6, 8, frame="ivory")
        tent(cv, tx, fy - 17, 16, 22, GREENROOF)
        spire(cv, tx, fy - 39, 5, GOLD, w=1)
    # glass doors in the portal
    cv.rect(cx - 10, bot - 24, 21, 24, "graphite")
    for x in range(cx - 9, cx + 10):
        for y in range(bot - 23, bot):
            cv.set(x, y, rstep(RAMPS["glass_warm"], 4.4 - (y - bot + 23) * 0.06 + (bayer(x, y) - 0.5)))
    cv.vline(cx, bot - 23, 23, "brassdark")
    cv.hline(cx - 10, bot - 12, 21, "brass")
    for k in range(3):
        cv.hline(cx - 34 - k, bot + k, 69 + 2 * k, ("stonelight", "stone", "coolgrey")[k])
    H = cv.h
    save(cv, s.id, s.d, fh, cast=int(fh * 0.7),
         lights=[{"offset": [cx, -(H - bot + 18)], "radius": 80, "color": [1.0, 0.82, 0.5], "intensity": 1.0,
                  "nightOnly": True}])


# ======================================================================== theatre
THEATRE = Spec("bld_msk_theatre", w=25, d=7, floors=2, wall="plaster", wall_ramp=RAMPS["plaster_cream"],
               trim="ivory", roof="pitched", roof_ramp=RAMPS["roof_tin"], ground_h=52, floor_h=40, bay=32,
               win_w=12, win_h=20, arched=True, doors=[Door(12, "double", canopy=False, lamp=False)], seed=51,
               roof_props=False, windows_ground=True, grime=0.2, lit_share=0.3)


def quadriga(cv: Canvas, cx: int, base: int) -> None:
    """Bronze chariot with four rearing horses and a charioteer, on a plinth (about 60 x 40 px)."""
    cv.rect(cx - 34, base - 6, 69, 6, "bone")
    cv.hline(cx - 34, base - 6, 69, "ivory")
    cv.hline(cx - 34, base - 1, 69, "putty")
    y = base - 6
    for i, hx in enumerate((cx - 30, cx - 16, cx - 2, cx + 12)):
        tone = 2 + (i % 2)
        for lx, lift_ in ((hx, 0), (hx + 3, 3), (hx + 10, 0), (hx + 12, 2)):     # legs, front pair raised
            cv.vline(lx, y - 9 - lift_, 9, BRONZE[2])
            cv.vline(lx + 1, y - 9 - lift_, 9, BRONZE[1])
        for yy in range(7):                                    # barrel of the body
            for xx in range(14):
                v = tone + 1.2 - yy * 0.25 - xx * 0.04 + (bayer(hx + xx, yy) - 0.5) * 0.5
                cv.set(hx - 1 + xx, y - 16 + yy, rstep(BRONZE, v))
        cv.line(hx + 12, y - 16, hx + 15, y - 25, BRONZE[3])   # neck
        cv.line(hx + 13, y - 16, hx + 16, y - 25, BRONZE[2])
        cv.rect(hx + 14, y - 29, 5, 4, BRONZE[3])              # head
        cv.set(hx + 18, y - 27, BRONZE[1])
        cv.set(hx + 15, y - 30, BRONZE[4])                     # ear
        cv.line(hx - 1, y - 14, hx - 4, y - 8, BRONZE[1])      # tail
    # chariot box, wheel, driver with raised arm
    cv.rect(cx + 28, y - 18, 8, 12, BRONZE[2])
    cv.hline(cx + 28, y - 18, 8, BRONZE[4])
    cv.ellipse(cx + 32, y - 4, 5, 5, BRONZE[1])
    cv.ellipse(cx + 32, y - 4, 3, 3, BRONZE[3])
    cv.rect(cx + 30, y - 30, 4, 12, BRONZE[3])
    cv.rect(cx + 30, y - 35, 4, 4, BRONZE[4])
    cv.line(cx + 33, y - 28, cx + 40, y - 38, BRONZE[3])
    cv.line(cx + 29, y - 26, cx + 20, y - 24, BRONZE[2])       # reins


def theatre() -> None:
    s = THEATRE
    base, fh = build(s)
    extra = 12
    cv = lift(base, extra)
    fy = s.d * T + extra
    gy0 = fy + fh - s.ground_h
    bot = fy + fh - 4
    W = s.w * T
    cx = W // 2
    pw = 7 * 36
    px0 = cx - pw // 2
    # recessed wall behind the colonnade
    for y in range(fy + 16, bot):
        for x in range(px0 - 8, px0 + pw + 9):
            c = cv.get(x, y)
            if c:
                cv.set(x, y, darker(c) if bayer(x, y) < 0.85 else c)
    for wx in range(px0 + 12, px0 + pw - 10, 36):
        arch_window(cv, wx, fy + 34, 12, 20, frame="ivory", lit=True)
        rect_window(cv, wx, gy0 + 12, 12, 26, frame="ivory", lit=True)
    for i in range(8):
        column(cv, px0 + i * 36, fy + 16, bot, half=4, ramp=IVORY_COL)
    cv.rect(px0 - 12, fy + 2, pw + 25, 14, "linen")
    cv.hline(px0 - 12, fy + 2, pw + 25, "ivory")
    cv.hline(px0 - 12, fy + 15, pw + 25, "putty")
    text_center(cv, cx + 1, fy + 6, "STATE THEATRE", "putty", scale=2)
    text_center(cv, cx, fy + 5, "STATE THEATRE", "golddark", scale=2)
    pediment(cv, cx, fy, pw // 2 + 14, 40, IVORY_COL, tympanum=["putty", "stucco", "linen", "bone"])
    # a lyre in the tympanum
    cv.ellipse(cx + 0.5, fy - 14, 7, 9, "golddark")
    cv.ellipse(cx + 0.5, fy - 14, 5, 7, "linen")
    for x in range(cx - 3, cx + 4, 2):
        cv.vline(x, fy - 20, 12, "gold")
    quadriga(cv, cx - 6, fy - 38)
    for k in range(5):
        cv.hline(px0 - 14 - k, bot + k - 1, pw + 29 + 2 * k, ("stonelight", "stone", "coolgrey", "gunsmoke", "slate")[k])
    for side in (-1, 1):                                   # poster columns flank the stair
        x = cx + side * (pw // 2 + 26)
        cv.rect(x - 4, bot - 26, 9, 26, "linen")
        cv.rect(x - 3, bot - 22, 7, 10, "crimson")
        cv.rect(x - 3, bot - 11, 7, 6, "navy")
        cv.hline(x - 5, bot - 27, 11, "golddark")
    H = cv.h
    save(cv, s.id, s.d, fh, cast=int(fh * 0.8),
         lights=[{"offset": [cx + dx, -(H - bot + 20)], "radius": 70, "color": [1.0, 0.82, 0.5], "intensity": 1.0,
                  "nightOnly": True} for dx in (-80, 0, 80)])


# ======================================================================== behind the wall
PALACE = Spec("bld_msk_palace", w=20, d=4, floors=3, wall="plaster", wall_ramp=RAMPS["plaster_yellow"], trim="ivory",
              roof="pitched", roof_ramp=RAMPS["roof_green"], ground_h=36, floor_h=26, bay=24, win_w=10, win_h=16,
              arched=True, doors=[], seed=61, roof_props=False, grime=0.15, windows_ground=True)


def palace() -> None:
    s = PALACE
    base, fh = build(s)
    extra = 46
    cv = lift(base, extra)
    fy = s.d * T + extra
    W = s.w * T
    cx = W // 2
    for x in range(0, W, 48):
        pilaster(cv, x + 22, fy + 6, fy + fh - 4, IVORY_COL, w=3)
    # green drum and dome with the flag
    smooth_wall(cv, cx - 18, cx + 19, fy - 20, fy + 4, RAMPS["plaster_yellow"], seed=62)
    for x in range(cx - 14, cx + 15, 6):
        column(cv, x, fy - 18, fy + 2, half=1, ramp=IVORY_COL, fluted=False)
    for y in range(fy - 38, fy - 20):
        half = 19 * ((y - (fy - 38)) / 18) ** 0.5
        for x in range(int(cx - half), int(cx + half) + 1):
            cv.set(x, y, rstep(RAMPS["roof_green"], 4.2 - (x - cx) / max(1.0, half) * 1.8))
    flagpole(cv, cx, fy - 38, 10)
    save(cv, s.id, s.d, fh)


def domes() -> None:
    """White cathedral of the inner square with five gold domes (only its top shows over the wall)."""
    W, d, fh = 128, 4, 70
    top_extra = 96
    cv = Canvas(W, top_extra + d * T + fh)
    fy = top_extra + d * T
    cx = W // 2
    smooth_wall(cv, 0, W, fy, fy + fh, WHITESTONE, seed=71, lo=4.4, hi=5.2)
    for x in range(W):
        for y in range(top_extra + 10, fy):
            v = 3.2 + (hash2(x // 5, y // 3, 2) - 0.5) * 0.6 - (0.9 if x % 6 == 0 else 0)
            cv.set(x, y, rstep(RAMPS["roof_tin"], v))
    kokoshniks(cv, 0, W, fy + 2, 32, WHITESTONE)
    for ax in range(10, W - 10, 28):
        arch_window(cv, ax, fy + 24, 8, 22, frame="bone", glass=["abyss", "night", "windowdark"], mullions=False)
    gold = dome_paint(["brassdark", "golddark", "gold", "honey", "cream"])
    for (dx, base, r, h, dh) in ((-34, top_extra + 30, 10, 24, 14), (34, top_extra + 30, 10, 24, 14),
                                 (0, top_extra + 34, 15, 34, 22), (-46, fy - 8, 11, 24, 12), (46, fy - 8, 11, 24, 12)):
        drum(cv, cx + dx, base - dh, base, int(r * 0.6), WHITESTONE)
        onion(cv, cx + dx, base - dh + 1, r, h, gold)
    save(cv, "bld_msk_domes", d, fh)


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    kremlin_wall(); kremlin_tower(); clock_tower(); cathedral(); gum(); theatre(); palace(); domes()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/moscow_red.png")
    sheet(items, out, scale=1, cols=3)
    print("wrote", len(items), "->", out)
