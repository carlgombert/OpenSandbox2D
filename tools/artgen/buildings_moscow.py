"""Moscow buildings, part 1: the rail terminal, the hotel tower, ministry, post office,
metro pavilion, Stalinist apartment blocks, the State Bank, and Casino Troika.

Built on buildings.build() (facade, plinth, roof, footprint conventions) and dressed with
moscow_parts. Night signage gets a *_glow overlay drawn on top (see buildings_civic.save_overlay).
Part 2 (Kremlin wall, cathedral, department store, theatre) is buildings_moscow_red.py.

Run:  python3 buildings_moscow.py [preview.png]
"""
from __future__ import annotations

import random

import buildings_civic as civic
from buildings import Door, Sign, Spec, T, build
from moscow_parts import (BRONZE, GOLD, GRANITE, GREENROOF, IVORY_COL, LIMESTONE, REDGRANITE, SAND, STONE,
                          arch_window, balustrade, clock, column, cornice, flagpole, flat_roof_band, lift,
                          pediment, pilaster, rect_window, rusticate, smooth_wall, spire, star, string_course,
                          tent)
from pix import Canvas, RAMPS, bayer, darker, lighter, rstep
from shapes import text, text_center, text_width

OUT: list[tuple[str, Canvas]] = []

CREAM = ["sepia", "toast", "tan", "biscuit", "linen", "plaster", "limewash"]
OCHRE = RAMPS["plaster_yellow"]
TERRACOTTA = ["oxblood", "sienna", "cinnamon", "caramel", "peach", "apricot", "cream"]
GREYSTONE = ["cinder", "ashtray", "warmgrey", "mortardark", "grout", "putty", "stucco", "plaster"]


def save(cv: Canvas, bid: str, d: int, fh: int, cast: int | None = None, **extra) -> None:
    civic.save_building(cv, bid, d, fh, cast, **extra)
    OUT.append((bid, cv))


def overlay(cv: Canvas, pid: str, lights=None) -> None:
    civic.save_overlay(cv, pid, lights=lights)
    OUT.append((pid, cv))


def frame_of(s: Spec, fh: int, extra: int) -> tuple[int, int, int, int]:
    """(fy, gy0, bottom, W) for a built + lifted spec: facade top, ground-floor top, step line, width."""
    fy = s.d * T + extra
    return fy, fy + fh - s.ground_h, fy + fh - 4, s.w * T


def big_letters(cv: Canvas, cx: int, y: int, word: str, face: str, shade: str, scale: int = 2) -> None:
    text_center(cv, cx + 1, y + 1, word, shade, scale=scale)
    text_center(cv, cx, y, word, face, scale=scale)


def steps(cv: Canvas, cx: int, bottom: int, half: int, ramp: list[str] = None, n: int = 4) -> None:
    ramp = ramp or ["gunsmoke", "stone", "coolgrey", "stonelight", "fog"]
    for k in range(n):
        y = bottom + k
        cv.hline(cx - half - k, y, 2 * (half + k) + 1, ramp[min(len(ramp) - 1, len(ramp) - 1 - k)])


def bronze_doors(cv: Canvas, cx: int, bottom: int, w: int, h: int) -> None:
    x0 = cx - w // 2
    cv.rect(x0 - 2, bottom - h - 2, w + 4, h + 2, "soot")
    for y in range(bottom - h, bottom):
        for x in range(x0, x0 + w):
            v = 2.6 + (0.8 if (x - x0) < w // 2 else -0.2) + (bayer(x, y) - 0.5) * 0.6
            if (y - (bottom - h)) % 8 == 0 or (x - x0) % (w // 2) == 0:
                v -= 1.2
            cv.set(x, y, rstep(["umber", "sepia", "brassdark", "golddark", "brass", "gold"], v))
    cv.vline(cx, bottom - h, h, "umber")
    cv.set(cx - 2, bottom - h // 2, "honey")
    cv.set(cx + 1, bottom - h // 2, "honey")


# ======================================================================== terminal
TERMINAL = Spec("bld_msk_terminal", w=37, d=6, floors=3, wall="plaster", wall_ramp=CREAM, trim="ivory",
                roof="pitched", roof_ramp=RAMPS["roof_green"], ground_h=50, floor_h=28, bay=32, win_w=12,
                win_h=17, arched=True, doors=[Door(18, "double", canopy=False, lamp=False)], seed=61,
                roof_props=False, grime=0.2, lit_share=0.35, windows_ground=False)
TOWER_LIFT = 126
# tower stages above the facade top (px): clock block, belfry, tent, needle
CLOCK_H, BELFRY_H, TENT_H, NEEDLE_H = 56, 40, 78, 18


def terminal_tower(cv: Canvas, cx: int, fy: int, lit: bool) -> int:
    """Clock stage, open belfry, green tent spire, gold needle and ruby star; returns the star's y."""
    y1 = fy - CLOCK_H
    y2 = y1 - 4 - BELFRY_H
    tent_base = y2 - 5
    star_y = tent_base - TENT_H - NEEDLE_H - 7
    if not lit:
        smooth_wall(cv, cx - 48, cx + 49, y1, fy + 2, LIMESTONE, seed=62, lo=3.6, hi=4.4)
        for px in (cx - 48, cx + 43):
            pilaster(cv, px, y1 + 2, fy + 2, IVORY_COL, w=6)
        for k in range(2, CLOCK_H - 4, 8):              # rusticated quoins
            cv.hline(cx - 41, y1 + k, 5, "bone")
            cv.hline(cx + 37, y1 + k, 5, "bone")
        cornice(cv, cx - 52, cx + 53, y1 - 4, IVORY_COL, depth=5)
        for side in (-1, 1):                            # corner urns
            ux = cx + side * 46
            cv.rect(ux - 2, y1 - 12, 5, 8, "bone")
            cv.hline(ux - 3, y1 - 12, 7, "ivory")
            cv.set(ux, y1 - 14, "gold")
            cv.set(ux, y1 - 13, "honey")
        smooth_wall(cv, cx - 34, cx + 35, y2, y1 - 4, LIMESTONE, seed=63)
        for ax in (cx - 26, cx - 7, cx + 12):
            arch_window(cv, ax, y2 + 16, 14, 20, frame="ivory", glass=["abyss", "void", "night", "abyss"],
                        mullions=False)
        balustrade(cv, cx - 35, cx + 36, y1 - 11, IVORY_COL, h=7)
        cornice(cv, cx - 38, cx + 39, y2 - 4, IVORY_COL, depth=5)
        tent(cv, cx, tent_base, 36, TENT_H, GREENROOF)
        for k, half in ((16, 24), (36, 14), (56, 6)):    # rows of dormer lucarnes up the tent
            for dx in range(-half, half + 1, 8):
                cv.rect(cx + dx - 2, tent_base - k - 4, 5, 6, "ivory")
                cv.rect(cx + dx - 1, tent_base - k - 2, 3, 3, "abyss")
                cv.set(cx + dx, tent_base - k - 5, "bone")
        spire(cv, cx, tent_base - TENT_H, NEEDLE_H, GOLD, w=2)
        cv.ellipse(cx + 0.5, tent_base - TENT_H - 4, 3, 2, "gold")
    clock(cv, cx, y1 + 22, 15, lit=lit, hour=6.66)
    star(cv, cx, star_y, 8, lit=lit)
    return star_y


def roof_dormers(cv: Canvas, W: int, fy: int, roof_h: int, skip: tuple[int, int], every: int = 48) -> None:
    """Small gabled dormers on the front slope of a pitched roof (skipping the tower span)."""
    for dx in range(30, W - 24, every):
        if skip[0] - 10 < dx < skip[1] + 10:
            continue
        top = fy - roof_h // 2 + 4
        cv.rect(dx - 5, top, 11, 12, "bone")
        cv.vline(dx + 5, top, 12, "putty")
        for k in range(6):
            cv.hline(dx - 6 + k, top - k, 13 - 2 * k, "slategreen" if k else "thicket")
            cv.set(dx - 6 + k, top - k, "sage")
        cv.rect(dx - 3, top + 3, 7, 7, "abyss")
        cv.rect(dx - 2, top + 4, 5, 5, rstep(RAMPS["glass"], 4))
        cv.vline(dx, top + 4, 5, "bone")
        for x in range(dx - 6, dx + 7):
            c = cv.get(x, top + 12)
            if c:
                cv.set(x, top + 12, darker(c))


def terminal() -> None:
    s = TERMINAL
    base, fh = build(s)
    cv = lift(base, TOWER_LIFT)
    fy, gy0, bot, W = frame_of(s, fh, TOWER_LIFT)
    cx = W // 2
    # granite ground floor with a long arcade of round-headed windows
    rusticate(cv, 0, W, gy0, bot, ["gunsmoke", "stone", "coolgrey", "fog", "mist", "silver"], course=7, seed=61)
    string_course(cv, 0, W, gy0 - 2, IVORY_COL)
    for ax in list(range(14, cx - 60, 30)) + list(range(cx + 70, W - 20, 30)):
        arch_window(cv, ax, gy0 + 16, 16, bot - gy0 - 22, frame="ivory", lit=bayer(ax, 3) < 0.4,
                    keystone="bone")
    # end pavilions: white-stone quoins + small green tents with gold finials
    for px in (0, W - 72):
        for y in range(fy + 6, gy0):
            for x in (px + 2, px + 3, px + 68, px + 69):
                if (y // 6) % 2 == 0:
                    cv.set(x, y, "ivory" if x % 2 == 0 else "bone")
        tent(cv, px + 36, fy + 2, 34, 30, GREENROOF)
        spire(cv, px + 36, fy - 28, 8, GOLD, w=1)
        cv.ellipse(px + 36, fy - 37, 2, 2, "gold")
    # central portal block: limestone, pilasters, the great arch
    smooth_wall(cv, cx - 56, cx + 57, fy + 2, bot, LIMESTONE, seed=64, lo=3.6, hi=4.6)
    for px in (cx - 56, cx - 44, cx + 40, cx + 52):
        pilaster(cv, px, fy + 8, gy0, IVORY_COL, w=5)
    cornice(cv, cx - 60, cx + 61, fy + 2, IVORY_COL, depth=6)
    arch_window(cv, cx - 26, fy + 52, 52, bot - fy - 52, frame="bone",
                glass=["umber", "sepia", "lamport", "amber", "honey", "lamplight"], keystone="gold")
    for y in range(fy + 40, bot):
        cv.set(cx - 27, y, "ivory")
        cv.set(cx + 26, y, "putty")
    # name band over the portal
    cv.rect(cx - 40, fy + 12, 81, 14, "maroon")
    cv.hline(cx - 40, fy + 12, 81, "crimson")
    cv.hline(cx - 40, fy + 25, 81, "oxblood")
    big_letters(cv, cx, fy + 15, "MOSCOW", "gold", "brassdark")
    bronze_doors(cv, cx, bot, 22, 26)
    steps(cv, cx, bot, 30)
    roof_dormers(cv, W, fy, s.d * T, (cx - 52, cx + 52))
    star_y = terminal_tower(cv, cx, fy, lit=False)
    H = cv.h
    lights = [
        {"offset": [cx, -(H - (bot - 20))], "radius": 90, "color": [1.0, 0.82, 0.5], "intensity": 1.1, "nightOnly": True},
        {"offset": [cx, -(H - (fy - 34))], "radius": 60, "color": [1.0, 0.9, 0.65], "intensity": 0.8, "nightOnly": True},
        {"offset": [cx, -(H - star_y)], "radius": 40, "color": [1.0, 0.25, 0.2], "intensity": 0.9, "nightOnly": True},
    ]
    save(cv, s.id, s.d, fh, cast=int(fh * 0.7), lights=lights)
    glow = Canvas(cv.w, cv.h)
    big_letters(glow, cx, fy + 15, "MOSCOW", "cream", "amber")
    terminal_tower(glow, cx, fy, lit=True)
    overlay(glow, "bld_msk_terminal_glow")


# ======================================================================== hotel tower
HOTEL = Spec("bld_msk_hotel", w=18, d=5, floors=3, wall="plaster", wall_ramp=SAND, trim="ivory", roof="flat",
             ground_h=40, floor_h=22, bay=24, win_w=10, win_h=13, doors=[Door(9, "double", canopy=False, lamp=False)],
             seed=71, roof_props=False, grime=0.25, lit_share=0.4, windows_ground=True)
HOTEL_LIFT = 160


def hotel_tier(cv: Canvas, x0: int, x1: int, bot: int, floors: int, fl_h: int, seed: int, band: int) -> int:
    """One setback tier: piered facade with window columns; returns the tier's top y (roof band above)."""
    top = bot - floors * fl_h
    smooth_wall(cv, x0, x1, top, bot, SAND, seed=seed, lo=3.8, hi=4.6)
    rng = random.Random(seed)
    for x in range(x0 + 6, x1 - 6, 12):
        for f in range(floors):
            lit = rng.random() < 0.3
            rect_window(cv, x, top + f * fl_h + 5, 7, 12, frame="bone", lit=lit)
        for y in range(top, bot):                      # vertical pier between window columns
            cv.set(x + 9, y, "biscuit")
            cv.set(x + 10, y, "tan")
    for x in range(x0, x1):
        cv.set(x, bot - 1, "toast")
    cornice(cv, x0 - 2, x1 + 2, top - 4, LIMESTONE, depth=4)
    flat_roof_band(cv, x0 - 2, x1 + 2, top - 4 - band, top - 4, seed=seed)
    # corner obelisks with gold tips
    for ox in (x0 + 2, x1 - 4):
        cv.rect(ox, top - 4 - band - 10, 3, band + 10, "biscuit")
        cv.vline(ox, top - 4 - band - 10, band + 10, "linen")
        cv.set(ox + 1, top - 4 - band - 12, "gold")
        cv.set(ox + 1, top - 4 - band - 11, "honey")
    return top - 4 - band


def hotel() -> None:
    s = HOTEL
    base, fh = build(s)
    cv = lift(base, HOTEL_LIFT)
    fy, gy0, bot, W = frame_of(s, fh, HOTEL_LIFT)
    cx = W // 2
    rusticate(cv, 0, W, gy0, bot, REDGRANITE, course=8, seed=71)
    for x in range(10, W - 10, 24):
        if abs(x + 6 - cx) > 30:
            arch_window(cv, x, gy0 + 16, 12, 16, frame="golddark", lit=True)
    cornice(cv, 0, W, fy + 1, LIMESTONE, depth=5)
    # tiers rise from the middle of the base roof
    y = fy - 14
    y = hotel_tier(cv, 48, W - 48, y, 3, 22, 72, 10)
    y = hotel_tier(cv, 88, W - 88, y + 4, 2, 22, 73, 8)
    y = hotel_tier(cv, 116, W - 116, y + 3, 1, 26, 74, 6)
    # drum + needle + star
    smooth_wall(cv, cx - 10, cx + 11, y - 14, y + 2, SAND, seed=75)
    for wx in range(cx - 8, cx + 9, 4):
        cv.vline(wx, y - 11, 9, "abyss")
    cornice(cv, cx - 12, cx + 13, y - 18, LIMESTONE, depth=4)
    spire(cv, cx, y - 18, 34, GOLD, w=2)
    star(cv, cx, y - 58, 7)
    # the entrance: gilt canopy, revolving door, name
    cv.rect(cx - 26, gy0 + 2, 53, 5, "gold")
    cv.hline(cx - 26, gy0 + 2, 53, "cream")
    cv.hline(cx - 26, gy0 + 7, 53, "brassdark")
    bronze_doors(cv, cx, bot, 18, 24)
    cv.rect(cx - 34, fy + fh - s.ground_h - 22, 69, 11, "navy")
    cv.frame(cx - 34, fy + fh - s.ground_h - 22, 69, 11, "gold")
    text_center(cv, cx, fy + fh - s.ground_h - 19, "HOTEL ZARYA", "gold")
    steps(cv, cx, bot, 22)
    for fx in (30, W - 42):
        flagpole(cv, fx, fy + 2, 22)
    H = cv.h
    lights = [{"offset": [cx, -(H - bot + 14)], "radius": 70, "color": [1.0, 0.8, 0.5], "intensity": 1.0, "nightOnly": True},
              {"offset": [cx, -(H - (y - 58))], "radius": 36, "color": [1.0, 0.25, 0.2], "intensity": 0.9, "nightOnly": True}]
    save(cv, s.id, s.d, fh, cast=int(fh * 0.9), lights=lights)
    glow = Canvas(cv.w, cv.h)
    star(glow, cx, y - 58, 7, lit=True)
    text_center(glow, cx, fy + fh - s.ground_h - 19, "HOTEL ZARYA", "cream")
    overlay(glow, "bld_msk_hotel_glow")


# ======================================================================== ministry
MINISTRY = Spec("bld_msk_ministry", w=22, d=5, floors=5, wall="plaster", wall_ramp=GREYSTONE, trim="putty",
                roof="flat", ground_h=44, floor_h=24, bay=32, win_w=10, win_h=15,
                doors=[Door(11, "double", canopy=False, lamp=False)], seed=81, grime=0.45, lit_share=0.15)


def ministry() -> None:
    s = MINISTRY
    base, fh = build(s)
    extra = 30
    cv = lift(base, extra)
    fy, gy0, bot, W = frame_of(s, fh, extra)
    cx = s.doors[0].col * T + T // 2
    rusticate(cv, 0, W, gy0, bot, GRANITE, course=8, block=24, seed=81)
    for x in range(12, W - 12, 32):
        if abs(x + 5 - cx) > 30:
            rect_window(cv, x, gy0 + 12, 11, 18, frame="graphite")
            for bx in range(x + 2, x + 11, 3):
                cv.vline(bx, gy0 + 13, 17, "irondark")
    # full-height pilasters between bay pairs
    for x in range(0, W, 64):
        pilaster(cv, x + 26, fy + 8, gy0, ["mortardark", "grout", "putty", "stucco", "plaster"], w=5)
    cornice(cv, 0, W, fy + 1, ["warmgrey", "mortardark", "grout", "putty", "stucco", "plaster"], depth=6)
    # attic with the coat of arms and the name
    cv.rect(cx - 60, fy - 26, 121, 27, "warmgrey")
    smooth_wall(cv, cx - 60, cx + 61, fy - 26, fy + 1, GREYSTONE, seed=82, lo=4.0, hi=4.8)
    cornice(cv, cx - 63, cx + 64, fy - 30, ["warmgrey", "mortardark", "grout", "putty", "stucco"], depth=4)
    cv.ellipse(cx, fy - 13, 11, 11, "golddark")
    cv.ellipse(cx, fy - 13, 9, 9, "gold")
    cv.ellipse(cx, fy - 13, 7, 7, "skymid")
    star(cv, cx, fy - 14, 5)
    for k in range(-8, 9, 3):
        cv.set(cx - 12, fy - 13 + k, "honey")
        cv.set(cx + 12, fy - 13 + k, "honey")
    cv.rect(cx - 70, gy0 - 14, 141, 11, "soot")
    text_center(cv, cx, gy0 - 11, "MINISTRY OF FORMS", "gold", shadow="brassdark")
    # tall recessed entrance with bronze doors and two lanterns
    for y in range(gy0 - 2, bot):
        for x in range(cx - 18, cx + 19):
            cv.set(x, y, "graphite" if (x + y) % 7 else "soot")
    bronze_doors(cv, cx, bot, 22, 30)
    for lx in (cx - 24, cx + 22):
        cv.rect(lx, gy0 + 8, 3, 6, "lamplight")
        cv.frame(lx - 1, gy0 + 7, 5, 8, "brassdark")
    steps(cv, cx, bot, 26)
    save(cv, s.id, s.d, fh, cast=int(fh * 0.7))


# ======================================================================== post & telegraph
POST = Spec("bld_msk_post", w=16, d=5, floors=4, wall="plaster", wall_ramp=STONE[1:], trim="silver", roof="flat",
            ground_h=46, floor_h=24, bay=32, win_w=14, win_h=15, doors=[Door(8, "shop", canopy=False, lamp=False)],
            seed=91, grime=0.35, lit_share=0.25, windows_ground=False)


def post_office() -> None:
    s = POST
    base, fh = build(s)
    extra = 44
    cv = lift(base, extra)
    fy, gy0, bot, W = frame_of(s, fh, extra)
    cx = s.doors[0].col * T + T // 2
    rusticate(cv, 0, W, gy0, bot, GRANITE, course=9, block=32, seed=91)
    for x in (10, 44, W - 74, W - 40):
        arch_window(cv, x, gy0 + 18, 22, bot - gy0 - 24, frame="steel", keystone="fog")
    # glazed central stair strip and the sign band
    for y in range(fy + 8, gy0 - 14):
        for x in range(cx - 14, cx + 15):
            v = 4.3 - (y - fy) * 0.012 + ((x + y) % 10 == 2) * 1.4
            cv.set(x, y, rstep(RAMPS["glass"], v + (bayer(x, y) - 0.5) * 0.5))
    for x in range(cx - 14, cx + 15, 7):
        cv.vline(x, fy + 8, gy0 - fy - 22, "silver")
    cv.rect(10, gy0 - 13, W - 20, 10, "navy")
    cv.frame(10, gy0 - 13, W - 20, 10, "fog")
    text_center(cv, cx, gy0 - 11, "POST  TELEGRAPH  TELEPHONE", "ivory")
    clock(cv, W - 34, fy + 26, 9)
    cornice(cv, 0, W, fy + 1, STONE, depth=5)
    # the globe on the roof: meridians and a gold ring
    gx, gy = cx, fy - 22
    cv.rect(gx - 6, fy - 6, 13, 8, "gunsmoke")
    cv.hline(gx - 6, fy - 6, 13, "fog")
    for yy in range(-15, 16):
        for xx in range(-15, 16):
            if xx * xx + yy * yy <= 225:
                land = ((xx * 3 + yy * 5) // 7 + (xx // 5)) % 3 == 0
                l = (-xx - yy) / 21 + 0.5
                ramp = ["thicket", "emerald", "jade", "mint"] if land else ["navy", "indigo", "denimmid", "skymid"]
                cv.set(gx + xx, gy + yy, rstep(ramp, 1 + l * 2.4 + (bayer(xx, yy) - 0.5) * 0.6))
    for xx in range(-17, 18):
        cv.set(gx + xx, gy + int(xx * 0.18), "gold")
    for yy in range(-15, 16, 5):
        cv.set(gx - 15, gy + yy, "golddark")
    bronze_doors(cv, cx, bot, 18, 24)
    steps(cv, cx, bot, 20)
    save(cv, s.id, s.d, fh, cast=int(fh * 0.7))


# ======================================================================== metro pavilion
METRO = Spec("bld_msk_metro", w=8, d=3, floors=1, wall="plaster", wall_ramp=CREAM, trim="ivory", roof="flat",
             ground_h=50, doors=[Door(4, "double", canopy=False, lamp=False)], seed=95, roof_props=False,
             windows_ground=False, grime=0.2)


def metro_m(cv: Canvas, cx: int, top: int, lit: bool) -> None:
    """The red 'M' on a white disc (lit from inside at night)."""
    cv.ellipse(cx + 0.5, top + 11.5, 12, 12, "crimson" if not lit else "signalred")
    cv.ellipse(cx + 0.5, top + 11.5, 10, 10, "ivory" if not lit else "white")
    face = "signalred" if not lit else "coral"
    for k in range(13):
        y = top + 5 + k
        cv.hline(cx - 7, y, 3, face)
        cv.hline(cx + 5, y, 3, face)
    for k in range(7):
        cv.hline(cx - 4 + k // 2, top + 5 + k, 2, face)
        cv.hline(cx + 3 - k // 2, top + 5 + k, 2, face)


def metro() -> None:
    s = METRO
    base, fh = build(s)
    extra = 34
    cv = lift(base, extra)
    fy, gy0, bot, W = frame_of(s, fh, extra)
    cx = s.doors[0].col * T + T // 2
    smooth_wall(cv, 0, W, fy + 6, bot, CREAM, seed=95, lo=4.0, hi=5.0)
    # three-arch portal on ivory columns
    for ax in (8, 52, 96):
        arch_window(cv, ax, fy + 24, 24, bot - fy - 24, frame="ivory",
                    glass=["abyss", "night", "windowdark", "lamport", "amber"], mullions=False)
    for colx in (6, 50, 78, 122):
        column(cv, colx, fy + 12, bot, half=2, ramp=IVORY_COL)
    cornice(cv, 0, W, fy + 4, LIMESTONE, depth=5)
    cv.rect(16, fy + 9, W - 32, 8, "maroon")
    text_center(cv, cx, fy + 10, "METRO", "gold")
    metro_m(cv, cx, fy - extra + 4, lit=False)
    cv.vline(cx, fy - extra + 28, extra - 26, "steel")
    steps(cv, cx, bot, 26)
    H = cv.h
    save(cv, s.id, s.d, fh, cast=int(fh * 0.7),
         lights=[{"offset": [cx, -(H - (fy - extra + 16))], "radius": 50, "color": [1.0, 0.3, 0.3],
                  "intensity": 0.9, "nightOnly": True}])
    glow = Canvas(cv.w, cv.h)
    metro_m(glow, cx, fy - extra + 4, lit=True)
    overlay(glow, "bld_msk_metro_glow")


# ======================================================================== stalinka apartment blocks
def stalinka(bid: str, ramp: list[str], trim: str, shops: list[tuple[str, str, str]], seed: int,
             turret: bool) -> None:
    """Seven-storey Stalinist block: rusticated two-floor base with shops, balconies, arched top floor,
    balustraded cornice, optional corner turret with a gilt spire."""
    s = Spec(bid, w=18, d=5, floors=6, wall="plaster", wall_ramp=ramp, trim=trim, roof="flat", ground_h=40,
             floor_h=22, bay=24, win_w=10, win_h=14, balconies=0.0, seed=seed, lit_share=0.25, grime=0.3,
             shopfront=True, doors=[Door(9, "entrance", canopy=False, lamp=True)], arched=False)
    base, fh = build(s)
    extra = 46 if turret else 10
    cv = lift(base, extra)
    fy, gy0, bot, W = frame_of(s, fh, extra)
    rng = random.Random(seed)
    stone = [darker(ramp[0]), ramp[0], ramp[1], ramp[2], ramp[3], ramp[4]]
    # two-floor rusticated base
    rusticate(cv, 0, W, gy0 - s.floor_h, gy0, stone, course=5, block=24, seed=seed)
    for x in range(12, W - 12, 24):
        rect_window(cv, x - 5, gy0 - s.floor_h + 4, 10, 13, frame=trim, lit=rng.random() < 0.3)
    string_course(cv, 0, W, gy0 - s.floor_h - 2, IVORY_COL)
    string_course(cv, 0, W, gy0 - 1, IVORY_COL)
    # shopfronts: (sign text, sign colour, letter colour) every third of the base
    third = W // len(shops)
    for i, (word, bg, fg) in enumerate(shops):
        x0 = i * third + 6
        x1 = (i + 1) * third - 6
        if x0 < W // 2 < x1:
            continue
        cv.rect(x0, gy0 + 3, x1 - x0, 9, bg)
        cv.hline(x0, gy0 + 3, x1 - x0, lighter(bg))
        cv.frame(x0 - 1, gy0 + 2, x1 - x0 + 2, 11, "golddark")
        text_center(cv, (x0 + x1) // 2, gy0 + 5, word, fg)
    # balconies with stone balustrades on floors 3 and 5
    for fl in (3, 5):
        top = gy0 - fl * s.floor_h
        for b in range(1, W // 24 - 1, 2):
            bx = b * 24 + 12
            balustrade(cv, bx - 9, bx + 10, top + 16, IVORY_COL, h=6)
            cv.hline(bx - 9, top + 22, 19, "graphite")
    # arched top-floor windows over the regular ones
    top = gy0 - 5 * s.floor_h
    for x in range(12, W - 12, 24):
        arch_window(cv, x - 5, top + 7, 10, 12, frame=trim, lit=rng.random() < 0.3)
    cornice(cv, 0, W, fy + 1, IVORY_COL, depth=6)
    balustrade(cv, 2, W - 2, fy - 6, IVORY_COL, h=7)
    # courtyard arch at the middle, with the entrance inside it
    cx = W // 2
    for y in range(gy0 - 6, bot):
        for x in range(cx - 14, cx + 15):
            dx = (x - cx) / 14.5
            if y < gy0 + 2 and dx * dx + ((y - gy0 - 2) / 8.0) ** 2 > 1:
                continue
            cv.set(x, y, "graphite" if (x + y) % 9 else "soot")
    cv.rect(cx - 5, bot - 22, 11, 22, "bark")
    cv.rect(cx - 4, bot - 21, 9, 20, "barkmid")
    cv.vline(cx, bot - 21, 20, "bark")
    if turret:
        tx = W - 40
        smooth_wall(cv, tx - 16, tx + 17, fy - 30, fy + 2, ramp, seed=seed + 1)
        for wx in (tx - 10, tx + 4):
            arch_window(cv, wx, fy - 20, 7, 11, frame=trim)
        cornice(cv, tx - 18, tx + 19, fy - 34, IVORY_COL, depth=4)
        tent(cv, tx, fy - 34, 14, 22, GREENROOF)
        spire(cv, tx, fy - 56, 8, GOLD, w=1)
        star(cv, tx, fy - 66, 3)
    save(cv, bid, s.d, fh, cast=int(fh * 0.75))


# ======================================================================== state bank
BANK = Spec("bld_msk_bank", w=23, d=6, floors=3, wall="plaster", wall_ramp=GREYSTONE, trim="ivory", roof="flat",
            ground_h=46, floor_h=30, bay=32, win_w=12, win_h=18, doors=[Door(11, "double", canopy=False, lamp=False)],
            seed=101, grime=0.25, lit_share=0.2, windows_ground=False, roof_props=False)
BANK_LIFT = 44


def bank() -> None:
    s = BANK
    base, fh = build(s)
    cv = lift(base, BANK_LIFT)
    fy, gy0, bot, W = frame_of(s, fh, BANK_LIFT)
    cx = W // 2
    pw = 7 * 32                                   # portico width: eight columns
    px0 = cx - pw // 2
    # podium: dark rusticated granite, barred arched windows in the wings
    rusticate(cv, 0, W, gy0, bot, GRANITE, course=8, block=32, seed=101)
    for x in list(range(10, px0 - 20, 30)) + list(range(px0 + pw + 14, W - 20, 30)):
        arch_window(cv, x, gy0 + 16, 14, 18, frame="graphite")
        for bx in range(x + 2, x + 14, 3):
            cv.vline(bx, gy0 + 10, 26, "irondark")
    # clean the upper facade (the stock window grid would fight the portico)
    smooth_wall(cv, 0, W, fy + 6, gy0, GREYSTONE, seed=102, lo=3.8, hi=4.8)
    # recessed loggia behind the columns: darker wall, tall windows
    for y in range(fy + 18, gy0):
        for x in range(px0 - 6, px0 + pw + 6):
            c = cv.get(x, y)
            if c and bayer(x, y) < 0.8:
                cv.set(x, y, darker(c))
    for wx in range(px0 + 12, px0 + pw - 10, 32):
        rect_window(cv, wx, fy + 22, 12, 16, frame="bone", lit=bayer(wx, 1) < 0.3)
        rect_window(cv, wx, fy + 44, 12, 16, frame="bone", lit=bayer(wx, 2) < 0.3)
    # wings: pedimented window heads
    for wx in list(range(16, px0 - 16, 32)) + list(range(px0 + pw + 16, W - 16, 32)):
        for fl in (0, 1):
            wy = fy + 22 + fl * 24
            rect_window(cv, wx - 6, wy, 12, 17, frame="ivory")
            for k in range(3):
                cv.hline(wx - 7 + k * 2, wy - 2 - k, 15 - k * 4, "ivory" if k < 2 else "bone")
    # colossal columns on the podium
    for i in range(8):
        colx = px0 + i * 32
        column(cv, colx, fy + 16, gy0 + 2, half=4, ramp=IVORY_COL, capital=GOLD[2:] + ["cream"])
    # entablature with the name, then the pediment above the roof line
    cv.rect(px0 - 10, fy + 2, pw + 21, 14, "linen")
    cv.hline(px0 - 10, fy + 2, pw + 21, "ivory")
    cv.hline(px0 - 10, fy + 15, pw + 21, "putty")
    big_letters(cv, cx, fy + 5, "STATE BANK", "golddark", "putty")
    cornice(cv, 0, W, fy - 2, IVORY_COL, depth=5)
    pediment(cv, cx, fy - 3, pw // 2 + 12, 38, IVORY_COL, tympanum=["putty", "stucco", "linen", "bone"])
    # tympanum relief: a gilt coin with a star between wheat sheaves
    cv.ellipse(cx + 0.5, fy - 16.5, 9, 9, "golddark")
    cv.ellipse(cx + 0.5, fy - 16.5, 8, 8, "gold")
    cv.ellipse(cx + 0.5, fy - 16.5, 6, 6, "honey")
    star(cv, cx, fy - 17, 4, rim="golddark")
    for side in (-1, 1):
        for k in range(14):
            x = cx + side * (12 + k)
            y = fy - 10 - int(k * 0.5)
            cv.set(x, y, "golddark")
            if k % 2 == 0:
                cv.set(x, y - 1, "gold")
                cv.set(x + side, y - 2, "honey")
    # bronze doors under the portico, granite stair across it
    bronze_doors(cv, cx, bot, 26, 34)
    steps(cv, cx, bot, pw // 2 - 8, n=4)
    for fx in (12, W - 24):
        flagpole(cv, fx, fy - 2, 30)
    H = cv.h
    lights = [{"offset": [cx + dx, -(H - gy0 - 10)], "radius": 60, "color": [1.0, 0.85, 0.6], "intensity": 0.8,
               "nightOnly": True} for dx in (-70, 70)]
    save(cv, s.id, s.d, fh, cast=int(fh * 0.75), lights=lights)


# ======================================================================== generate
def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    terminal(); hotel(); ministry(); post_office(); metro()
    stalinka("bld_msk_stalinka_a", OCHRE, "ivory",
             [("GASTRONOM", "maroon", "gold"), ("", "", ""), ("BOOKS", "navy", "ivory")], 111, turret=True)
    stalinka("bld_msk_stalinka_b", TERRACOTTA, "ivory",
             [("CAFE", "thicket", "honey"), ("", "", ""), ("PHARMACY", "ivory", "jade")], 112, turret=False)
    stalinka("bld_msk_stalinka_c", GREYSTONE, "bone",
             [("FLOWERS", "jade", "ivory"), ("", "", ""), ("CINEMA", "oxblood", "lamplight")], 113, turret=True)
    bank()
    civic.OUT.clear()
    civic.casino(blade="TROIKA")
    OUT.extend(civic.OUT)
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/moscow_buildings.png")
    sheet(items, out, scale=1, cols=4)
    print("wrote", len(items), "->", out)
