"""Como Tap: the two-storey corner neighborhood bar and burger taproom.

Designed from the Como Tap reference photos:
  - Light cool-grey/sage-tinted weathered stucco walls with a slightly stepped east wing
  - Full second storey with signature muted teal/pine-green window frames & slatted aprons
  - Tall projecting corner lightbox sign sitting above the awning: red/blue Como Tap crest
    over FAMOUS BURGERS / KARAOKE
  - Wide white fascia banner sign: circular crest + crisp bold COMO TAP + FOOD & DRINK
  - Deep forest-green & white vertically striped awnings with scalloped valances & fairy lights
  - Multi-pane floor-to-ceiling storefront windows with interior neon beer signs & window planters
  - Recessed dark glass entrance door on the right of the main awning
  - Night overlay (`bld_como_tap_glow`) lighting the lightboxes, string lights, neons & bar glow

Run: python3 buildings_como_tap.py [preview.png]
"""
from __future__ import annotations

import math
import random
from pathlib import Path

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, tnoise, vnoise, write_prop
from shapes import box, drainpipe, streak, text, text_center, text_width

T = 16
W_TILES = 14
D_TILES = 5
W = W_TILES * T          # 224 px
ROOF_H = D_TILES * T     # 80 px
FACADE_H = 96            # ground (42) + banner/upper floor (48) + cornice (6)
H = ROOF_H + FACADE_H    # 176 px
DOOR_COL = 8             # recessed front bar door centred on footprint column 8 (x=136)

STUCCO = ["gunsmoke", "coolgrey", "stone", "fog", "mist", "silver", "bleached", "ivory"]
TEAL_TRIM = ["pinedark", "thicket", "slategreen", "pine", "oxidized", "verdigris", "sage"]
AWNING_DARK = ["pinedark", "thicket", "pine", "mossdark", "emerald"]
ROOF_SHINGLE = ["coal", "soot", "graphite", "asphalt", "charcoal", "gunmetal", "slate", "pebble"]

# Custom crisp 5-wide bold glyphs for the main COMO TAP fascia banner (so M never reads like H!)
BANNER_FONT: dict[str, list[str]] = {
    "C": ["01110", "11001", "11000", "11000", "11001", "01110"],
    "O": ["01110", "11011", "11011", "11011", "11011", "01110"],
    "M": ["1100011", "1110111", "1111111", "1101011", "1100011", "1100011"],
    "T": ["11111", "00110", "00110", "00110", "00110", "00110"],
    "A": ["01110", "11011", "11011", "11111", "11011", "11011"],
    "P": ["11110", "11011", "11011", "11110", "11000", "11000"],
    " ": ["0000", "0000", "0000", "0000", "0000", "0000"],
}

AMP_3X5 = ["010", "101", "010", "101", "011"]


def draw_banner_text(cv: Canvas, x: int, y: int, s: str, color: str, scale_y: int = 1) -> int:
    """Draw bold custom banner lettering with generous kerning; returns total width."""
    cx = x
    for ch in s:
        rows = BANNER_FONT[ch]
        gw = len(rows[0])
        for ry, row in enumerate(rows):
            for rx, bit in enumerate(row):
                if bit == "1":
                    for sy in range(scale_y):
                        cv.set(cx + rx, y + ry * scale_y + sy, color)
        cx += gw + 2
    return cx - x - 2


def banner_text_width(s: str) -> int:
    return sum(len(BANNER_FONT[ch][0]) + 2 for ch in s) - 2


def draw_small_text_amp(cv: Canvas, cx: int, y: int, s: str, color: str) -> None:
    """3x5 text supporting '&' cleanly."""
    w = len(s) * 4 - 1
    x0 = cx - w // 2
    for i, ch in enumerate(s):
        if ch == "&":
            for gy, row in enumerate(AMP_3X5):
                for gx, bit in enumerate(row):
                    if bit == "1":
                        cv.set(x0 + i * 4 + gx, y + gy, color)
        else:
            text(cv, x0 + i * 4, y, ch, color)


def draw_crest(cv: Canvas, cx: int, cy: int, r: int, lit: bool = False) -> None:
    """Circular Como Tap red-and-blue bottle/tap crest logo."""
    outer_r = r
    inner_r = max(2, r - 2)
    red_c = "signalred" if lit else "crimson"
    red_d = "crimson" if lit else "maroon"
    blue_c = "neonblue" if lit else "navy"
    blue_l = "skymid" if lit else "denimmid"
    for dy in range(-outer_r, outer_r + 1):
        for dx in range(-outer_r, outer_r + 1):
            d2 = dx * dx + dy * dy
            if d2 <= outer_r * outer_r:
                if d2 > inner_r * inner_r:
                    cv.set(cx + dx, cy + dy, red_c if dx + dy <= 0 else red_d)
                else:
                    cv.set(cx + dx, cy + dy, blue_l if dx < 0 and dy < 0 else blue_c)
    hi = "white" if lit else "ivory"
    cv.vline(cx, cy - outer_r + 1, outer_r * 2 - 2, hi)
    if r >= 5:
        cv.rect(cx - 1, cy - 1, 3, 4, hi)
        cv.set(cx, cy + 1, "signalred")
        cv.hline(cx - 1, cy - outer_r + 1, 3, red_c)
    else:
        cv.set(cx, cy, "signalred")


def draw_stucco(cv: Canvas, x0: int, y0: int, w: int, h: int, seed: int, shade: float = 0.0) -> None:
    for y in range(y0, y0 + h):
        for x in range(x0, x0 + w):
            n = tnoise(x / 9.0, y / 9.0, 32, seed) - 0.5
            n2 = (hash2(x // 2, y // 2, seed + 13) - 0.5) * 0.35
            v = 4.95 + shade + n * 1.15 + n2 - (y - y0) / max(1, h) * 0.45
            fi = math.floor(v)
            cv.set(x, y, rstep(STUCCO, fi + (1 if bayer(x, y) < v - fi else 0)))


def draw_roof(cv: Canvas, x0: int, y0: int, w: int, h: int, seed: int, ridge_offset: int = 0) -> None:
    """Shallow hipped shingle roof seen in 3/4 view (light from upper-left)."""
    ridge_y = y0 + h // 2 - 4 + ridge_offset
    margin = max(14, h // 4)
    for y in range(y0, y0 + h):
        for x in range(x0, x0 + w):
            dl = x - x0
            dr = (x0 + w - 1) - x
            dt = y - y0
            db = (y0 + h - 1) - y
            if dl < margin and dl < dt and dl < db:
                slope = 1.15      # west hip catches upper-left sun
            elif dr < margin and dr < dt and dr < db:
                slope = -1.25     # east hip turned away
            elif y < ridge_y:
                slope = 0.6       # north slope
            else:
                slope = -0.2      # south slope
            row = (y - y0) // 3
            off = 3 if row % 2 else 0
            course = (y - y0) % 3
            joint = (x + off) % 7 == 0
            n = (vnoise(x / 7.0, y / 7.0, seed) - 0.5) * 0.9
            v = 3.9 + slope + n + (0.45 if course == 0 else (-0.65 if course == 2 else 0))
            if joint:
                v -= 0.7
            if abs(y - ridge_y) <= 1 and dl >= margin - 2 and dr >= margin - 2:
                v = 5.6 if y == ridge_y else 2.2
            fi = math.floor(v)
            cv.set(x, y, rstep(ROOF_SHINGLE, fi + (1 if bayer(x, y) < v - fi else 0)))
    cv.hline(x0, y0, w, "gunsmoke")
    cv.hline(x0, y0 + h - 1, w, "soot")
    cv.vline(x0, y0, h, "slate")
    cv.vline(x0 + w - 1, y0, h, "coal")
    for k in range(margin):
        cv.set(x0 + k, y0 + k, "pebble")
        cv.set(x0 + k, y0 + h - 1 - k, "slate")
        cv.set(x0 + w - 1 - k, y0 + k, "graphite")
        cv.set(x0 + w - 1 - k, y0 + h - 1 - k, "soot")


def draw_upper_window(cv: Canvas, glow: Canvas, x: int, y: int, w: int, h: int, seed: int,
                      apron: bool = True, lit: bool = False) -> None:
    """Second-floor Como Tap window with signature muted teal-green wood trim & slatted apron."""
    cv.rect(x - 1, y - 1, w + 2, h + 2, "steeldark")
    cv.rect(x, y, w, h, "slategreen")
    cv.hline(x, y, w, "sage")
    cv.vline(x, y, h, "verdigris")
    cv.vline(x + w - 1, y, h, "pinedark")
    cv.hline(x, y + h - 1, w, "pinedark")
    gx, gy, gw, gh = x + 2, y + 2, w - 4, h - 4
    g = RAMPS["glass_warm"] if lit else RAMPS["glass"]
    for yy in range(gh):
        for xx in range(gw):
            if lit:
                v = 4.8 - yy / max(1, gh) * 1.4 + (bayer(xx, yy) - 0.5) * 0.6
                cv.set(gx + xx, gy + yy, rstep(g, v))
                glow.set(gx + xx, gy + yy, "lamplight" if yy < gh // 2 else "amber")
            else:
                v = 4.5 - yy / max(1, gh) * 2.2
                if (xx + yy) % 8 in (2, 3) and yy < gh - 1:
                    v += 1.4
                v += (bayer(xx + x, yy + y) - 0.5) * 0.7
                cv.set(gx + xx, gy + yy, rstep(g, v))
    if not lit:
        for xx in range(gw):
            cv.set(gx + xx, gy, "mist" if xx % 2 else "fog")
            cv.set(gx + xx, gy + 1, "coolgrey")
    mid_y = gy + gh // 2
    cv.hline(gx, mid_y, gw, "sage")
    cv.hline(gx, mid_y + 1, gw, "pinedark")
    if gw >= 12:
        mx = gx + gw // 2
        cv.vline(mx, gy, gh, "verdigris")
        cv.vline(mx + 1, gy, gh, "pinedark")
    cv.hline(x - 1, y + h, w + 2, "fog")
    cv.hline(x - 1, y + h + 1, w + 2, "gunsmoke")
    if apron:
        ay = y + h + 2
        ah = 5
        cv.rect(x, ay, w, ah, "slategreen")
        cv.vline(x, ay, ah, "verdigris")
        cv.vline(x + w - 1, ay, ah, "pinedark")
        for r in range(0, ah, 2):
            cv.hline(x + 1, ay + r, w - 2, "oxidized")
            if r + 1 < ah:
                cv.hline(x + 1, ay + r + 1, w - 2, "thicket")
        cv.hline(x, ay + ah, w, "gunsmoke")
    streak(cv, x + 2, y + h + (8 if apron else 2), 4, seed, 0.35)


def draw_striped_awning(cv: Canvas, glow: Canvas, x0: int, y0: int, w: int, h: int,
                        string_lights: bool = True, corner_left: bool = False) -> None:
    """Deep-green & white vertically striped awning with scalloped valance & café string lights."""
    cv.hline(x0, y0 - 1, w, "steeldark")
    for yy in range(h):
        t = yy / max(1, h - 1)
        # slight trapezoidal flare outward on the bottom for 3/4 depth
        flare = 1 if (corner_left and yy >= h // 2) else 0
        for xx in range(-flare, w):
            # narrow crisp white stripes every 4 pixels on rich forest green
            stripe = ((xx + 4) % 4 == 1)
            if stripe:
                c = "ivory" if t < 0.25 else ("silver" if t < 0.6 else ("mist" if t < 0.85 else "coolgrey"))
                if xx < 3:
                    c = "white" if t < 0.5 else "silver"
                elif xx >= w - 3:
                    c = "stone"
            else:
                v = 3.3 - t * 1.9 + (0.6 if xx < 5 else (-0.8 if xx >= w - 4 else 0))
                if (xx + 4) % 4 == 0:
                    v += 0.35
                elif (xx + 4) % 4 == 3:
                    v -= 0.45
                fi = math.floor(v)
                c = rstep(AWNING_DARK, fi + (1 if bayer(xx, yy) < v - fi else 0))
            cv.set(x0 + xx, y0 + yy, c)
    vy = y0 + h
    cv.hline(x0 - (1 if corner_left else 0), vy - 1, w + (1 if corner_left else 0), "pinedark")
    # scalloped valance hem
    for xx in range(-1 if corner_left else 0, w):
        scallop = (xx + 4) % 4
        vh = 3 if scallop in (1, 2) else 2
        stripe = ((xx + 4) % 4 == 1)
        for dy in range(vh):
            if dy == vh - 1:
                c = "mist" if stripe else "sage"
            else:
                c = "fog" if stripe else "pinedark"
            cv.set(x0 + xx, vy + dy, c)
        for sy in range(vh, vh + 4):
            prev = cv.get(x0 + xx, vy + sy)
            if prev:
                cv.set(x0 + xx, vy + sy, darker(prev, 2 if sy == vh else 1))
    # warm café string lights hanging right under the scalloped lip
    if string_lights:
        for xx in range(3, w - 3, 6):
            sag = 1 if (xx // 6) % 2 == 1 else 0
            bx = x0 + xx
            by = vy + 3 + sag
            cv.set(bx, by, "honey")
            cv.set(bx + 1, by, "amber")
            glow.set(bx, by, "white")
            glow.set(bx + 1, by, "lamplight")
            glow.set(bx, by - 1, "cream")
            glow.set(bx, by + 1, "honey")


def draw_storefront_windows(cv: Canvas, glow: Canvas, x0: int, y0: int, w: int, h: int,
                            bays: int, seed: int, neons: list[tuple[int, str, str]]) -> None:
    """Multi-pane floor-to-ceiling bar windows with warm tavern interior, neon signs & planter boxes."""
    cv.rect(x0 - 1, y0, w + 2, h, "coolgrey")
    cv.hline(x0 - 1, y0, w + 2, "fog")
    cv.vline(x0 - 1, y0, h, "mist")
    cv.vline(x0 + w, y0, h, "gunsmoke")
    bay_w = w / bays
    for b in range(bays):
        bx0 = int(round(x0 + b * bay_w)) + 1
        bx1 = int(round(x0 + (b + 1) * bay_w)) - 1
        bw = max(4, bx1 - bx0)
        for yy in range(y0 + 1, y0 + h - 2):
            t = (yy - y0) / max(1, h)
            for xx in range(bx0, bx1):
                # natural organic dimly-lit bar interior through street glass (no repetitive blobs!)
                # continuous warm horizontal glow across the room, softly brighter in middle-upper bays
                cx_b = (bx0 + bx1) * 0.5
                has_pendant = (b % 2 == 1)
                pendant = 0.0
                if has_pendant:
                    dx = (xx - cx_b) / max(1.0, bw * 0.42)
                    dy = (t - 0.34) / 0.24
                    pendant = math.exp(-(dx * dx * 1.8 + dy * dy * 2.4)) * 1.4
                if t < 0.20:
                    c = "soot"
                elif t < 0.66:
                    # warm wood-and-amber bar room haze, subtle vertical booth/column shadows
                    wall_v = 2.0 + math.sin((xx - x0) * 0.14 + seed) * 0.45 - abs(t - 0.46) * 2.2 + pendant
                    c = rstep(["soot", "trunkshadow", "bark", "sepia", "lamport", "amber"], wall_v)
                else:
                    # lower dining chairs & booth backs silhouetted inside the window
                    sil = ((xx - x0) % 7 in (1, 2, 3, 4))
                    c = "trunkshadow" if sil else "soot"
                # crisp diagonal street-glass sky reflection streaks
                if ((xx + yy) % 16 == 3) and t < 0.60:
                    c = "windowlight" if t < 0.22 else ("window" if t < 0.42 else "steel")
                cv.set(xx, yy, c)
                # warm continuous tavern spill at night
                if 0.18 < t < 0.86:
                    gv = 2.2 + math.sin((xx - x0) * 0.14 + seed) * 0.35 - abs(t - 0.48) * 2.6 + pendant * 0.9
                    glow.set(xx, yy, rstep(["trunkshadow", "bark", "sepia", "lamport", "amber", "honey"], gv))
        # horizontal transom bar
        ty = y0 + int(h * 0.64)
        cv.hline(bx0 - 1, ty, bw + 2, "silver")
        cv.hline(bx0 - 1, ty + 1, bw + 2, "gunsmoke")
        glow.hline(bx0 - 1, ty, bw + 2, None)
        glow.hline(bx0 - 1, ty + 1, bw + 2, None)
        # white window lettering decals ("OPEN FOR LUNCH" / "KITCHEN 1:30AM")
        if b in (0, 2) and bw >= 12:
            cv.hline(bx0 + 2, y0 + 10, bw - 4, "fog")
            cv.hline(bx0 + 3, y0 + 12, bw - 6, "mist")
        # interior neon signs in upper panes
        for nb, col_day, col_glow in neons:
            if nb == b:
                nx = bx0 + 2
                ny = y0 + 5
                nw = max(4, bw - 4)
                cv.rect(nx, ny, nw, 4, "soot")
                cv.hline(nx + 1, ny + 1, nw - 2, col_day)
                cv.hline(nx + 2, ny + 2, max(2, nw - 4), lighter(col_day))
                glow.rect(nx, ny, nw, 4, col_day)
                glow.hline(nx + 1, ny + 1, nw - 2, col_glow)
                glow.hline(nx + 2, ny + 2, max(2, nw - 4), "white")
    for b in range(1, bays):
        mx = int(round(x0 + b * bay_w))
        cv.vline(mx, y0, h, "fog")
        cv.vline(mx + 1, y0, h, "gunsmoke")
        glow.vline(mx, y0, h, None)
        glow.vline(mx + 1, y0, h, None)
    # sill + signature dark-green window-box planter
    sy = y0 + h - 2
    cv.hline(x0 - 1, sy, w + 2, "silver")
    cv.hline(x0 - 1, sy + 1, w + 2, "gunsmoke")
    if w >= 36:
        px0, pw = x0 + 4, w - 8
        cv.rect(px0, sy - 2, pw, 4, "slategreen")
        cv.hline(px0, sy - 2, pw, "oxidized")
        cv.hline(px0, sy + 1, pw, "pinedark")
        for gx in range(px0 + 2, px0 + pw - 2, 4):
            cv.set(gx, sy - 3, "pine")
            cv.set(gx + 1, sy - 3, "mossmid")


def draw_recessed_door(cv: Canvas, glow: Canvas, cx: int, y0: int, y_bot: int) -> None:
    """Recessed dark bar entrance alcove with glass-pane door & warm tavern light inside."""
    ax0, aw = cx - 11, 22
    cv.rect(ax0, y0, aw, y_bot - y0, "soot")
    cv.vline(ax0, y0, y_bot - y0, "graphite")
    cv.vline(ax0 + 1, y0, y_bot - y0, "charcoal")
    cv.vline(ax0 + aw - 1, y0, y_bot - y0, "coal")
    cv.hline(ax0 - 1, y_bot - 1, aw + 2, "sidewalk")
    cv.hline(ax0 - 1, y_bot, aw + 2, "pavement")
    dx, dw = cx - 7, 14
    dy, dh = y0 + 3, y_bot - y0 - 4
    cv.rect(dx, dy, dw, dh, "graphite")
    cv.frame(dx, dy, dw, dh, "steeldark")
    for yy in range(dy + 2, dy + dh - 7):
        t = (yy - dy) / max(1, dh - 9)
        for xx in range(dx + 2, dx + dw - 2):
            v = 4.6 - t * 1.4 + (bayer(xx, yy) - 0.5) * 0.6
            cv.set(xx, yy, rstep(RAMPS["glass_warm"], v))
            glow.set(xx, yy, "cream" if t < 0.35 else ("lamplight" if t < 0.7 else "amber"))
    cv.rect(dx + 4, dy + 6, 6, 3, "ivory")
    cv.hline(dx + 5, dy + 7, 4, "crimson")
    cv.hline(dx + 2, dy + dh - 7, dw - 4, "chrome")
    cv.hline(dx + 2, dy + dh - 6, dw - 4, "steel")
    cv.set(dx + dw - 3, dy + dh - 5, "gold")
    cv.rect(dx + 1, dy + dh - 3, dw - 2, 2, "iron")
    cv.set(cx, y0 + 1, "cream")
    glow.set(cx, y0 + 1, "white")
    glow.hline(cx - 2, y0 + 2, 5, "lamplight")


def draw_main_banner(cv: Canvas, glow: Canvas, x0: int, y0: int, w: int, h: int) -> None:
    """Signature wide white fascia banner above the main awning: crest + COMO TAP + FOOD & DRINK."""
    cv.rect(x0 + 1, y0 + 1, w, h, "graphite")
    for y in range(y0, y0 + h):
        t = (y - y0) / max(1, h - 1)
        for x in range(x0, x0 + w):
            c = "white" if t < 0.25 else ("ivory" if t < 0.72 else "paper")
            if bayer(x, y) < 0.12 and t > 0.55:
                c = "silver"
            cv.set(x, y, c)
            glow.set(x, y, "ivory" if t < 0.65 else "paper")
    cv.hline(x0, y0, w, "white")
    cv.hline(x0, y0 + h - 1, w, "coolgrey")
    cv.frame(x0 - 1, y0 - 1, w + 2, h + 2, "steeldark")
    glow.frame(x0 - 1, y0 - 1, w + 2, h + 2, "silver")

    # left circular Como Tap red/blue crest
    draw_crest(cv, x0 + 13, y0 + h // 2, 6, lit=False)
    draw_crest(glow, x0 + 13, y0 + h // 2, 6, lit=True)

    # bold custom COMO TAP title (6*2 = 12px tall, ~58px wide -> super crisp!)
    tw = banner_text_width("COMO TAP")
    tx = x0 + 24 + (w - 28 - tw) // 2
    ty = y0 + 2
    draw_banner_text(cv, tx, ty, "COMO TAP", "ink", scale_y=2)
    draw_banner_text(glow, tx, ty, "COMO TAP", "navy", scale_y=2)

    # subtext: FOOD & DRINK
    sub_cx = tx + tw // 2
    draw_small_text_amp(cv, sub_cx, y0 + 15, "FOOD & DRINK", "maroon")
    draw_small_text_amp(glow, sub_cx, y0 + 15, "FOOD & DRINK", "signalred")
    cv.set(sub_cx - 27, y0 + 17, "crimson")
    cv.set(sub_cx + 27, y0 + 17, "crimson")
    glow.set(sub_cx - 27, y0 + 17, "signalred")
    glow.set(sub_cx + 27, y0 + 17, "signalred")


def draw_corner_lightbox(cv: Canvas, glow: Canvas, x0: int, y0: int) -> None:
    """Tall stacked projecting corner lightbox on the west corner sitting ABOVE the awning."""
    for by in (y0 + 6, y0 + 20, y0 + 32, y0 + 44):
        cv.hline(x0 + 28, by, 10, "irondark")
        cv.hline(x0 + 28, by + 1, 10, "soot")

    # top square logo lightbox (28 x 25)
    tw, th = 28, 25
    tx = x0 + 4
    cv.rect(tx - 1, y0 - 1, tw + 2, th + 2, "steeldark")
    cv.rect(tx, y0, tw, th, "ivory")
    cv.hline(tx, y0, tw, "white")
    cv.vline(tx, y0, th, "white")
    cv.hline(tx, y0 + th - 1, tw, "silver")
    cv.vline(tx + tw - 1, y0, th, "coolgrey")
    draw_crest(cv, tx + tw // 2, y0 + th // 2, 9, lit=False)

    glow.rect(tx + 1, y0 + 1, tw - 2, th - 2, "white")
    glow.frame(tx, y0, tw, th, "ivory")
    draw_crest(glow, tx + tw // 2, y0 + th // 2, 9, lit=True)

    # lower FAMOUS / BURGERS / KARAOKE lightbox (36 x 22)
    bw, bh = 36, 22
    bx, by = x0, y0 + th + 1
    cv.rect(bx - 1, by - 1, bw + 2, bh + 2, "steeldark")
    cv.rect(bx, by, bw, bh, "ivory")
    cv.hline(bx, by, bw, "white")
    cv.vline(bx, by, bh, "white")
    cv.hline(bx, by + bh - 1, bw, "silver")
    cv.vline(bx + bw - 1, by, bh, "coolgrey")
    cx = bx + bw // 2
    text_center(cv, cx, by + 2, "FAMOUS", "navy")
    text_center(cv, cx, by + 8, "BURGERS", "navy")
    cv.hline(bx + 3, by + 14, bw - 6, "coolgrey")
    text_center(cv, cx, by + 16, "KARAOKE", "ink")

    glow.rect(bx + 1, by + 1, bw - 2, bh - 2, "ivory")
    glow.frame(bx, by, bw, bh, "paper")
    text_center(glow, cx, by + 2, "FAMOUS", "navy")
    text_center(glow, cx, by + 8, "BURGERS", "navy")
    text_center(glow, cx, by + 16, "KARAOKE", "ink")


def build_como_tap() -> tuple[Canvas, Canvas]:
    cv = Canvas(W, H)
    glow = Canvas(W, H)

    fy = ROOF_H                  # main block facade top = 80
    gy0 = fy + FACADE_H - 42     # ground floor top = 134
    bot = H                      # bottom = 176

    MX0, MX1 = 12, 158
    EX0, EX1 = 158, 222
    EFY = fy + 10                # east wing sits 10 px lower (matches outside2.png)

    # ---------------- 1. Roofs
    draw_roof(cv, MX0 - 2, 4, (MX1 - MX0) + 4, fy - 2, seed=71)
    draw_roof(cv, EX0 - 2, 14, (EX1 - EX0) + 4, EFY - 12, seed=79, ridge_offset=2)
    # rooftop kitchen exhaust hood & vents
    box(cv, 62, 22, 16, 8, 8, RAMPS["tin"], top_i=4)
    cv.rect(65, 32, 10, 3, "graphite")
    cv.ellipse(106, 26, 4, 2.5, "steel"); cv.ellipse(106, 25, 4, 2.5, "tinlight")
    box(cv, 178, 30, 12, 6, 6, RAMPS["tin"], top_i=3.5)

    # ---------------- 2. Main Block Facade
    draw_stucco(cv, MX0, fy, MX1 - MX0, FACADE_H, seed=81, shade=0.1)
    cv.hline(MX0 - 2, fy - 2, (MX1 - MX0) + 4, "fog")
    cv.hline(MX0 - 2, fy - 1, (MX1 - MX0) + 4, "silver")
    cv.hline(MX0 - 1, fy, (MX1 - MX0) + 2, "gunsmoke")
    for x in range(MX0, MX1):
        for k in (1, 2):
            c = cv.get(x, fy + k)
            if c:
                cv.set(x, fy + k, darker(c, 2 if k == 1 else 1))

    # ---------------- 3. East Wing Facade
    draw_stucco(cv, EX0, EFY, EX1 - EX0, bot - EFY, seed=89, shade=-0.35)
    cv.hline(EX0 - 1, EFY - 2, (EX1 - EX0) + 3, "fog")
    cv.hline(EX0 - 1, EFY - 1, (EX1 - EX0) + 3, "coolgrey")
    cv.hline(EX0, EFY, (EX1 - EX0) + 1, "gunsmoke")
    for x in range(EX0, EX1):
        c = cv.get(x, EFY + 1)
        if c:
            cv.set(x, EFY + 1, darker(c, 1))
    cv.vline(EX0, EFY, bot - EFY, "gunsmoke")
    cv.vline(EX0 + 1, EFY, bot - EFY, "stone")

    # ---------------- 4. Concrete Plinth & Base Grime
    for y in range(bot - 4, bot):
        for x in range(MX0, EX1):
            c = rstep(RAMPS["concrete"], 2.6 + (y == bot - 4) * 1.4 + (hash2(x // 7, y, 77) - 0.5))
            cv.set(x, y, c)
    for y in range(bot - 9, bot - 4):
        for x in range(MX0, EX1):
            if bayer(x, y) < (y - (bot - 9)) / 14.0:
                cv.set(x, y, darker(cv.get(x, y)))

    # ---------------- 5. Second-Floor Windows (clearly visible ABOVE the COMO TAP banner!)
    draw_upper_window(cv, glow, 44, fy + 6, 18, 16, seed=101, apron=True, lit=False)
    draw_upper_window(cv, glow, 82, fy + 6, 24, 16, seed=102, apron=True, lit=True)
    draw_upper_window(cv, glow, 124, fy + 6, 20, 16, seed=103, apron=True, lit=False)
    # East wing upper windows
    draw_upper_window(cv, glow, 168, EFY + 8, 16, 15, seed=104, apron=True, lit=False)
    draw_upper_window(cv, glow, 196, EFY + 8, 16, 15, seed=105, apron=True, lit=True)

    # Drainpipes
    drainpipe(cv, MX0 + 1, fy + 2, bot - 4)
    drainpipe(cv, EX0 - 2, fy + 2, bot - 4)
    drainpipe(cv, EX1 - 3, EFY + 2, bot - 4)

    # ---------------- 6. Ground Floor Storefronts & Recessed Entrance
    draw_storefront_windows(
        cv, glow, 18, gy0 + 4, 100, 34, bays=5, seed=201,
        neons=[(1, "crimson", "signalred"), (2, "neonblue", "neoncyan"), (4, "amber", "lamplight")]
    )
    draw_recessed_door(cv, glow, DOOR_COL * T + T // 2, gy0 + 3, bot - 1)

    # East wing ground floor: small dark-green side window + 3-bay storefront
    cv.rect(EX0 + 4, gy0 + 10, 9, 10, "steeldark")
    cv.rect(EX0 + 5, gy0 + 11, 7, 8, "slategreen")
    cv.rect(EX0 + 6, gy0 + 12, 5, 6, "windowdark")
    draw_storefront_windows(
        cv, glow, EX0 + 17, gy0 + 6, 41, 32, bays=3, seed=205,
        neons=[(1, "magenta", "neonpink")]
    )

    # ---------------- 7. Iconic Green-and-White Striped Scalloped Awnings + String Lights
    draw_striped_awning(cv, glow, MX0 - 1, gy0 - 11, 145, 13, string_lights=True, corner_left=True)
    draw_striped_awning(cv, glow, EX0 + 13, gy0 - 8, 49, 11, string_lights=True)

    # ---------------- 8. Main White COMO TAP Banner Sign (tucked right between upper windows & awning)
    draw_main_banner(cv, glow, 40, gy0 - 33, 112, 22)

    # ---------------- 9. Projecting Stacked Corner Lightbox Sign (sits ABOVE the awning!)
    draw_corner_lightbox(cv, glow, 1, fy - 4)

    # ---------------- 10. Subtle Corner Darkening
    for y in range(fy, bot):
        if cv.get(EX1 - 1, y):
            cv.set(EX1 - 1, y, darker(cv.get(EX1 - 1, y), 2))

    return cv, glow


def generate():
    cv, glow = build_como_tap()
    write_prop(
        cv, "bld_como_tap",
        anchor=(0, H),
        hitbox=(0, H - D_TILES * T, W, D_TILES * T),
        subdir="buildings",
        building=True,
        castHeight=int(FACADE_H * 0.56),
        shadow={"mode": "none"},
    )
    lights = [
        {"offset": [20, -76], "radius": 68, "color": [1.0, 0.96, 0.88], "intensity": 0.9},   # corner lightbox
        {"offset": [96, -64], "radius": 78, "color": [1.0, 0.95, 0.85], "intensity": 0.85},  # COMO TAP banner
        {"offset": [68, -22], "radius": 74, "color": [1.0, 0.78, 0.45], "intensity": 0.85},  # main awning & windows
        {"offset": [136, -16], "radius": 64, "color": [1.0, 0.75, 0.42], "intensity": 0.95}, # recessed doorway spill
        {"offset": [194, -20], "radius": 58, "color": [1.0, 0.72, 0.52], "intensity": 0.75}, # east wing awning
    ]
    write_prop(
        glow, "bld_como_tap_glow",
        anchor=(0, H + 1),
        hitbox=None,
        subdir="buildings",
        shadow={"mode": "none"},
        emissive=True,
        emissiveHours=[18, 6],
        lights=lights,
    )
    return [("bld_como_tap", cv), ("bld_como_tap_glow", glow)]


if __name__ == "__main__":
    import sys
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/como_tap_bld.png")
    sheet(items, out, scale=3, cols=2, bg=(70, 88, 72))
    print("wrote", [n for n, _ in items], "->", out)
