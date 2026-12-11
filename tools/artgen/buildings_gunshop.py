"""Gun Store building (`bld_gunshop` + `bld_gunshop_glow`).

10x4 tile fortified neighborhood surplus / firearms shop on the south lane of town_center:
  - Flat tarred concrete roof with parapet wall, galvanized vent stack, roof access hatch & steel sign struts
  - Rugged concrete/plaster facade with weathered brick pilasters and olive-drab steel trim
  - Bolted olive-green & brass signboard reading "GUN STORE" with twin overhead floodlamps
  - Steel-barred display windows on left & right showing warm interior glow and racked rifle silhouettes
  - Heavy recessed steel security door with barred peep window and concrete stoop

Run: python3 buildings_gunshop.py [preview.png]
"""
from __future__ import annotations

import math
from pathlib import Path

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, write_prop
from shapes import text_center

T = 16
W_TILES = 10
D_TILES = 4
FACADE_H = 44  # single-story reinforced commercial facade

ROOF_TAR = RAMPS["roof_tar"]
CONC = RAMPS["coolconcrete"]
PLASTER = RAMPS["warmconcrete"]
BRICK = RAMPS["brick"]
METAL = RAMPS["metal"]
OLIVE = ["pinedark", "thicket", "pine", "slategreen", "oxidized", "sage"]
GLASS_WARM = RAMPS["glass_warm"]


def _draw_roof(cv: Canvas, w: int, roof_h: int) -> None:
    """Flat tarred roof with raised concrete parapet, tar seams, roof hatch & exhaust vent."""
    # main tar gravel surface
    for y in range(roof_h):
        for x in range(w):
            v = 2.6 + (hash2(x, y, 31) - 0.5) * 1.1
            # rolled bitumen seams every 24px
            if x % 24 == 0:
                v -= 0.7
            elif x % 24 == 1:
                v += 0.35
            # upper-left light falloff
            v += 0.35 * (1.0 - x / max(1, w)) + 0.3 * (1.0 - y / max(1, roof_h))
            # cast shadow from north/west parapet
            if y < 6 or x < 6:
                v -= 0.9
            cv.set(x, y, rstep(ROOF_TAR, v + (bayer(x, y) - 0.5) * 0.45))

    # concrete parapet border around roof edges (3px thick)
    # north wall
    cv.rect(0, 0, w, 3, "cement")
    cv.hline(0, 0, w, "silver")
    cv.hline(0, 2, w, "pavement")
    # west wall (lit)
    cv.rect(0, 0, 3, roof_h, "sidewalk")
    cv.vline(0, 0, roof_h, "silver")
    cv.vline(2, 3, roof_h - 3, "concrete")
    # east wall (shaded)
    cv.rect(w - 3, 0, 3, roof_h, "pavement")
    cv.vline(w - 1, 0, roof_h, "cinder")
    cv.vline(w - 3, 3, roof_h - 3, "concrete")
    # south parapet coping right above facade
    cv.rect(0, roof_h - 4, w, 4, "concrete")
    cv.hline(1, roof_h - 4, w - 2, "fog")
    cv.hline(1, roof_h - 3, w - 2, "sidewalk")
    cv.hline(0, roof_h - 1, w, "graphite")
    # coping stone joints
    for x in range(16, w, 16):
        cv.vline(x, roof_h - 4, 4, "pavement")

    # roof steel access hatch (west side)
    hx, hy, hw, hh = 18, 16, 22, 16
    cv.rect(hx + 2, hy + 2, hw, hh, "coal")  # cast shadow
    cv.rect(hx, hy, hw, hh, "slategreen")
    cv.frame(hx, hy, hw, hh, "pinedark")
    cv.hline(hx + 1, hy + 1, hw - 2, "oxidized")
    cv.vline(hx + 1, hy + 1, hh - 2, "oxidized")
    cv.rect(hx + hw - 5, hy + hh // 2 - 1, 3, 2, "brass")  # padlock latch

    # sheet-metal ventilation unit + duct (east side)
    vx, vy, vw, vh = 114, 18, 20, 14
    cv.rect(vx + 2, vy + 2, vw, vh, "coal")
    cv.rect(vx, vy, vw, vh, "steel")
    cv.frame(vx, vy, vw, vh, "graphite")
    cv.hline(vx + 1, vy + 1, vw - 2, "chrome")
    for ly in range(vy + 3, vy + vh - 2, 2):
        cv.hline(vx + 3, ly, vw - 6, "irondark")
    # small round exhaust cowl nearby
    cv.ellipse(104, 24, 4, 3, "soot")
    cv.ellipse(103, 23, 4, 3, "steel")
    cv.ellipse(103, 22, 2, 1.5, "chrome")

    # steel sign-frame back struts anchoring the front signboard
    for sx in (42, 68, 94, 118):
        cv.vline(sx, roof_h - 12, 8, "irondark")
        cv.vline(sx + 1, roof_h - 12, 8, "steel")
        cv.rect(sx - 1, roof_h - 13, 4, 2, "graphite")


def _draw_brick_pilaster(cv: Canvas, x0: int, y0: int, pw: int, ph: int, seed: int) -> None:
    """Weathered red-brick corner/structural pilaster."""
    for dy in range(ph):
        row = dy // 3
        mortar_y = (dy % 3 == 2)
        for dx in range(pw):
            mortar_x = ((dx + (row % 2) * 3) % 6 == 0)
            if mortar_y or mortar_x:
                c = "mortardark" if dx > pw // 2 else "grout"
            else:
                v = 2.8 + (hash2(x0 + dx, row, seed) - 0.5) * 1.4
                if dx == 0:
                    v += 0.8
                elif dx == pw - 1:
                    v -= 1.0
                if dy > ph - 6:
                    v -= 0.7
                c = rstep(BRICK, v)
            cv.set(x0 + dx, y0 + dy, c)
    # concrete cap & plinth
    cv.hline(x0, y0, pw, "fog")
    cv.hline(x0, y0 + 1, pw, "concrete")
    cv.rect(x0, y0 + ph - 4, pw, 4, "pavement")
    cv.hline(x0, y0 + ph - 4, pw, "cement")


def _draw_barred_window(cv: Canvas, glow: Canvas, x0: int, y0: int, ww: int, wh: int, flip: bool = False) -> None:
    """Reinforced gun-shop display window with interior pegboard, rifle silhouettes & steel security bars."""
    # recessed steel window frame + sill
    cv.rect(x0 - 2, y0 - 2, ww + 4, wh + 4, "graphite")
    cv.hline(x0 - 2, y0 - 2, ww + 4, "steel")
    cv.vline(x0 - 2, y0 - 2, wh + 4, "iron")
    cv.rect(x0 - 3, y0 + wh + 1, ww + 6, 3, "sidewalk")
    cv.hline(x0 - 3, y0 + wh + 1, ww + 6, "silver")
    cv.hline(x0 - 3, y0 + wh + 3, ww + 6, "cinder")

    # warm lit interior display backdrop (pegboard + warm amber glass tint)
    for dy in range(wh):
        for dx in range(ww):
            gx, gy = x0 + dx, y0 + dy
            # warm top-down light gradient inside display case
            v = 3.6 - (dy / max(1, wh)) * 2.0 + (hash2(gx, gy, 77) - 0.5) * 0.35
            if dy < 3:
                v -= 0.9  # lintel shadow
            cv.set(gx, gy, rstep(GLASS_WARM, v))
            # soft nighttime glow inside window pane
            glow.set(gx, gy, "lamplight" if dy < wh * 0.6 else "amber")

    # racked weapon silhouettes inside the window (2 long guns on pegs)
    for row_i, ry in enumerate((y0 + 5, y0 + 11)):
        rx = x0 + 5
        rlen = ww - 10
        if flip:
            # shotgun / rifle pointing left
            cv.hline(rx, ry, rlen - 5, "soot")
            cv.hline(rx + rlen - 9, ry + 1, 9, "trunkshadow")
            cv.hline(rx + rlen - 6, ry + 2, 5, "bark")
            cv.set(rx + 9, ry + 1, "soot")
            if row_i == 0:
                cv.vline(rx + rlen // 2, ry + 1, 3, "coal")  # curved mag
        else:
            # rifle / SMG pointing right
            cv.hline(rx + 5, ry, rlen - 5, "soot")
            cv.hline(rx, ry + 1, 9, "trunkshadow")
            cv.hline(rx + 1, ry + 2, 5, "bark")
            cv.set(rx + rlen - 10, ry + 1, "soot")
            if row_i == 1:
                cv.rect(rx + rlen // 2 - 2, ry + 1, 4, 3, "coal")  # drum mag
        # faint reflection highlight on barrel
        cv.hline(rx + 7, ry, 6, "iron")

    # subtle diagonal glass reflection streak
    for i in range(6):
        rx = x0 + 3 + i
        ry = y0 + 2 + i * 2
        if rx < x0 + ww - 1 and ry < y0 + wh - 1:
            cv.set(rx, ry, "cream")

    # vertical steel security bars across window (every 6px) + horizontal cross-bar
    for bx in range(x0 + 4, x0 + ww - 2, 6):
        cv.vline(bx, y0, wh, "coal")
        cv.vline(bx - 1, y0, wh, "irondark")
        glow.vline(bx, y0, wh, None)
        glow.vline(bx - 1, y0, wh, None)
    mid_y = y0 + wh // 2
    cv.hline(x0, mid_y, ww, "coal")
    glow.hline(x0, mid_y, ww, None)


def _draw_security_door(cv: Canvas, glow: Canvas, dx0: int, fy: int, fh: int) -> None:
    """Reinforced olive-steel shop door at col 5 (x=80..95) with barred peep window & awning."""
    dw = 18
    dh = 25
    dy0 = fy + fh - dh - 2

    # steel transom / slim rain hood over door
    cv.rect(dx0 - 3, dy0 - 4, dw + 6, 4, "slategreen")
    cv.hline(dx0 - 3, dy0 - 4, dw + 6, "sage")
    cv.hline(dx0 - 3, dy0 - 1, dw + 6, "pinedark")
    # cast shadow under awning
    cv.hline(dx0 - 2, dy0, dw + 4, "cinder")

    # recessed steel jamb
    cv.rect(dx0 - 1, dy0, dw + 2, dh, "coal")
    # olive-steel reinforced door leaf
    for y in range(dy0 + 1, dy0 + dh):
        for x in range(dx0, dx0 + dw):
            v = 2.4 + (hash2(x, y, 51) - 0.5) * 0.45
            if x == dx0:
                v += 0.9
            elif x == dx0 + dw - 1:
                v -= 0.9
            cv.set(x, y, rstep(OLIVE, v))
    # lower kickplate
    cv.rect(dx0 + 1, dy0 + dh - 6, dw - 2, 5, "steeldark")
    cv.hline(dx0 + 1, dy0 + dh - 6, dw - 2, "steel")
    # small barred window in upper half of door
    wx, wy, ww, wh = dx0 + 4, dy0 + 4, dw - 8, 8
    cv.rect(wx - 1, wy - 1, ww + 2, wh + 2, "graphite")
    cv.rect(wx, wy, ww, wh, "amber")
    cv.rect(wx, wy, ww, 3, "lamplight")
    glow.rect(wx, wy, ww, wh, "lamplight")
    for bx in (wx + 3, wx + 6):
        cv.vline(bx, wy, wh, "coal")
        glow.vline(bx, wy, wh, None)
    # brass door handle + deadbolt plate
    cv.rect(dx0 + dw - 4, dy0 + 13, 2, 4, "brass")
    cv.set(dx0 + dw - 4, dy0 + 14, "gold")

    # concrete threshold step
    cv.rect(dx0 - 2, fy + fh - 2, dw + 4, 2, "sidewalk")
    cv.hline(dx0 - 2, fy + fh - 2, dw + 4, "silver")


def build() -> tuple[Canvas, Canvas]:
    W = W_TILES * T          # 160
    roof_h = D_TILES * T     # 64
    H = roof_h + FACADE_H    # 108

    cv = Canvas(W, H)
    glow = Canvas(W, H)

    _draw_roof(cv, W, roof_h)

    fy = roof_h
    fh = FACADE_H

    # --- Base facade: weathered khaki-grey concrete plaster
    for y in range(fy, H):
        dy = y - fy
        for x in range(W):
            v = 4.6 + (hash2(x, y, 19) - 0.5) * 0.9
            if dy < 3:
                v -= 1.3  # parapet overhang shadow
            elif dy > fh - 7:
                v -= 1.2  # damp foundation plinth
            if x < 6:
                v += 0.4
            elif x > W - 6:
                v -= 0.6
            # vertical grime streaks
            if hash2(x // 3, 1, 91) < 0.12 and dy < 14:
                v -= 0.55
            cv.set(x, y, rstep(PLASTER, v + (bayer(x, y) - 0.5) * 0.35))

    # stone base plinth band along bottom
    cv.rect(0, H - 5, W, 5, "pavement")
    cv.hline(0, H - 5, W, "cement")
    cv.hline(0, H - 1, W, "graphite")

    # --- Brick corner & structural pilasters framing windows & door
    _draw_brick_pilaster(cv, 0, fy, 10, fh, seed=11)
    _draw_brick_pilaster(cv, W - 10, fy, 10, fh, seed=12)
    _draw_brick_pilaster(cv, 68, fy + 13, 8, fh - 13, seed=13)
    _draw_brick_pilaster(cv, 100, fy + 13, 8, fh - 13, seed=14)

    # --- Upper fascia signboard ("GUN STORE")
    sx, sy, sw, sh = 14, fy + 2, W - 28, 12
    # dark shadow underneath sign
    cv.hline(sx + 1, sy + sh, sw, "cinder")
    cv.hline(sx + 1, sy + sh + 1, sw, "warmgrey")
    # olive-drab metal signboard with brass/gold border & bolted rivets
    cv.rect(sx, sy, sw, sh, "thicket")
    cv.rect(sx + 1, sy + 1, sw - 2, sh - 2, "pinedark")
    cv.frame(sx, sy, sw, sh, "brass")
    cv.hline(sx + 1, sy + 1, sw - 2, "slategreen")
    # corner rivets
    for rx in (sx + 2, sx + sw - 3):
        for ry in (sy + 2, sy + sh - 3):
            cv.set(rx, ry, "gold")
    # crisp centered English title
    text_center(cv, W // 2, sy + 3, "GUN STORE", "ivory", shadow="coal")
    # subtle crosshair emblems flanking the title
    for ex in (sx + 14, sx + sw - 15):
        ey = sy + 6
        cv.ellipse(ex, ey, 3, 3, "brass")
        cv.ellipse(ex, ey, 2, 2, "pinedark")
        cv.hline(ex - 4, ey, 9, "brass")
        cv.vline(ex, ey - 4, 9, "brass")
        cv.set(ex, ey, "crimson")

    # twin gooseneck floodlamps over the sign + nighttime glow wash
    for lx in (46, 114):
        cv.rect(lx - 2, sy - 2, 5, 2, "graphite")
        cv.hline(lx - 1, sy - 1, 3, "lamplight")
        glow.rect(lx - 1, sy - 1, 3, 2, "cream")
        for gy in range(sy + 1, sy + 11):
            spread = 3 + (gy - sy)
            for gx in range(lx - spread, lx + spread + 1):
                if sx + 2 <= gx <= sx + sw - 3 and bayer(gx, gy) < 0.35:
                    glow.set(gx, gy, "lamplight")

    # --- Barred display windows (west & east of door)
    _draw_barred_window(cv, glow, 16, fy + 18, 46, 17, flip=False)
    _draw_barred_window(cv, glow, 112, fy + 18, 34, 17, flip=True)

    # --- Reinforced steel door centered at tile col 5 (x=80..96)
    _draw_security_door(cv, glow, 79, fy, fh)

    # --- Small steel "OPEN" / "ARMS" placard beside door
    cv.rect(69, fy + 22, 6, 5, "maroon")
    cv.frame(69, fy + 22, 6, 5, "brass")
    cv.hline(70, fy + 24, 4, "ivory")

    return cv, glow


def generate() -> list[tuple[str, Canvas]]:
    cv, glow = build()
    W, H = cv.w, cv.h
    write_prop(
        cv,
        "bld_gunshop",
        anchor=(0, H),
        hitbox=(0, H - D_TILES * T, W, D_TILES * T),
        subdir="buildings",
        building=True,
        castHeight=int(FACADE_H * 0.55),
        shadow={"mode": "none"},
    )
    write_prop(
        glow,
        "bld_gunshop_glow",
        anchor=(0, H),
        hitbox=None,
        subdir="buildings",
        emissive=True,
        nightOnly=True,
        shadow={"mode": "none"},
    )
    return [("bld_gunshop", cv), ("bld_gunshop_glow", glow)]


if __name__ == "__main__":
    import sys
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/bld_gunshop.png")
    sheet(items, out, scale=2, cols=2)
    print("wrote", len(items), "->", out)
