"""Malaya Sportivnaya Arena — Brutalist Soviet Sports Palace (`bld_malaya_arena` + `_glow`).

22x6 tile monumental reinforced-concrete Soviet sports facility (352x192 px, 3/4 view):
  - Chamfered concrete roof deck with four corner concrete ventilation/stairhead bunkers
  - Raised stepped brutalist stadium vault spanned by exposed folded-plate concrete arch ribs
    and cool recessed steel-and-glass monitor skylight bays
  - Monumental freestanding rooftop Soviet block lettering ("MALAYA ARENA") on steel truss legs
  - Heavy cantilevered upper concrete ring with rhythmic fluted brise-soleil concrete fins and
    a projected pale-precast central frieze reading "MALAYA SPORTIVNAYA ARENA" + red stars
  - Massive battered concrete buttress piers casting diagonal shadows across deeply recessed
    dark-aluminum curtain-wall glazing
  - Twin entrance concrete pylons inset with weathered Soviet modernist sports mosaic murals
    (left: dynamic sprinter/athlete; right: Spartakiad torch & ribbons)
  - Thick cantilevered raw-concrete entrance visor with coffered fluorescent strip lights over
    a 4-bay aluminum-and-glass stadium lobby vestibule (main double doors at cols 10..11)
  - Full-width granite plinth & broad stepped brutalist concrete approach stairs

Run: python3 buildings_arena.py [preview.png]
"""
from __future__ import annotations

import math
from pathlib import Path

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, vnoise, write_prop
from shapes import box, streak

T = 16
W_TILES = 22
D_TILES = 6
TOP_EXTRA = 14
ROOF_H = D_TILES * T     # 96 px footprint roof depth
FACADE_H = 82            # monumental 3-tier brutalist facade
W = W_TILES * T          # 352 px
H = TOP_EXTRA + ROOF_H + FACADE_H  # 192 px

# Brutalist material ramps (all strict content/data/palette.json names)
BETON = ["soot", "graphite", "cinder", "pavement", "concrete", "cement", "sidewalk", "fog", "silver"]
PRECAST = ["cinder", "ashtray", "warmgrey", "mortardark", "grout", "putty", "stucco", "plaster", "bone"]
GRANITE = ["coal", "soot", "graphite", "gunsmoke", "slate", "stone", "ash"]
TAR = RAMPS["roof_tar"]
GLASS = RAMPS["glass"]
GLASS_WARM = RAMPS["glass_warm"]

# Custom crisp 5x5 / 4x5 architectural fascia font (so M, N, V, Y, R read razor-sharp at 1x)
FASCIA_FONT: dict[str, list[str]] = {
    "A": ["0110", "1001", "1111", "1001", "1001"],
    "E": ["1111", "1000", "1110", "1000", "1111"],
    "I": ["111", "010", "010", "010", "111"],
    "L": ["1000", "1000", "1000", "1000", "1111"],
    "M": ["10001", "11011", "10101", "10001", "10001"],
    "N": ["1001", "1101", "1011", "1001", "1001"],
    "O": ["0110", "1001", "1001", "1001", "0110"],
    "P": ["1110", "1001", "1110", "1000", "1000"],
    "R": ["1110", "1001", "1110", "1010", "1001"],
    "S": ["0111", "1000", "0110", "0001", "1110"],
    "T": ["11111", "00100", "00100", "00100", "00100"],
    "V": ["10001", "10001", "10001", "01010", "00100"],
    "Y": ["10001", "01010", "00100", "00100", "00100"],
    " ": ["00", "00", "00", "00", "00"],
}

# Bold 2px-stroke Soviet Constructivist rooftop block letters (9 px tall)
ROOF_FONT: dict[str, list[str]] = {
    "M": [
        "110000011",
        "111000111",
        "111101111",
        "110111011",
        "110010011",
        "110000011",
        "110000011",
        "110000011",
        "110000011",
    ],
    "A": [
        "00111100",
        "01111110",
        "11100111",
        "11000011",
        "11111111",
        "11111111",
        "11000011",
        "11000011",
        "11000011",
    ],
    "L": [
        "1100000",
        "1100000",
        "1100000",
        "1100000",
        "1100000",
        "1100000",
        "1100000",
        "1111111",
        "1111111",
    ],
    "Y": [
        "11000011",
        "11000011",
        "01100110",
        "00111100",
        "00011000",
        "00011000",
        "00011000",
        "00011000",
        "00011000",
    ],
    "R": [
        "1111110",
        "1111111",
        "1100011",
        "1100011",
        "1111110",
        "1111100",
        "1100110",
        "1100011",
        "1100011",
    ],
    "E": [
        "1111111",
        "1111111",
        "1100000",
        "1100000",
        "1111110",
        "1100000",
        "1100000",
        "1111111",
        "1111111",
    ],
    "N": [
        "11000011",
        "11100011",
        "11110011",
        "11011011",
        "11001111",
        "11000111",
        "11000011",
        "11000011",
        "11000011",
    ],
    " ": ["000000"] * 9,
}


def _fascia_text_width(s: str) -> int:
    return sum(len(FASCIA_FONT[c][0]) + 1 for c in s) - 1


def _draw_fascia_text(cv: Canvas, cx: int, y: int, s: str, fg: str, shadow: str | None = None) -> None:
    x = cx - _fascia_text_width(s) // 2
    for ch in s:
        glyph = FASCIA_FONT[ch]
        gw = len(glyph[0])
        if shadow:
            for gy, row in enumerate(glyph):
                for gx, bit in enumerate(row):
                    if bit == "1":
                        cv.put(x + gx + 1, y + gy + 1, shadow)
        for gy, row in enumerate(glyph):
            for gx, bit in enumerate(row):
                if bit == "1":
                    cv.set(x + gx, y + gy, fg)
        x += gw + 1


def _roof_text_width(s: str, gap: int = 3) -> int:
    return sum(len(ROOF_FONT[c][0]) + gap for c in s) - gap


def _draw_beton_rect(cv: Canvas, x0: int, y0: int, w: int, h: int, seed: int,
                     base: float = 4.6, lift_step: int = 7, seam_step: int = 24,
                     tie_holes: bool = True, ramp: list[str] = BETON) -> None:
    """Raw board-formed poured concrete with horizontal lift lines, expansion seams & tie-rod holes."""
    for dy in range(h):
        y = y0 + dy
        for dx in range(w):
            x = x0 + dx
            n = (vnoise(x / 7.0, y / 5.0, seed) - 0.5) * 1.05
            n2 = (hash2(x // 2, y // 2, seed + 13) - 0.5) * 0.45
            v = base + n + n2
            # Horizontal formwork lift seams
            if lift_step > 0:
                if dy % lift_step == 0 and dy > 0:
                    v += 0.45
                elif dy % lift_step == lift_step - 1:
                    v -= 0.75
            # Vertical precast panel seams
            if seam_step > 0 and dx > 0:
                if dx % seam_step == 0:
                    v -= 0.9
                elif dx % seam_step == 1:
                    v += 0.45
            fi = math.floor(v)
            c = rstep(ramp, fi + (1 if bayer(x, y) < v - fi else 0))
            cv.set(x, y, c)
    # Regular brutalist formwork tie-rod dimples
    if tie_holes and lift_step >= 5:
        for dy in range(lift_step // 2, h - 2, lift_step):
            for dx in range(6, w - 4, 12):
                cv.set(x0 + dx, y0 + dy, ramp[1])
                cv.put(x0 + dx, y0 + dy + 1, ramp[min(len(ramp) - 1, 6)])


def _draw_red_star(cv: Canvas, glow: Canvas, cx: int, cy: int, r: int = 4) -> None:
    """Crisp Soviet 5-pointed star medallion in crimson/signalred with brass rim."""
    pts = [
        (0, -r), (1, -1), (r, -1), (2, 1), (3, r),
        (0, 2), (-3, r), (-2, 1), (-r, -1), (-1, -1),
    ]
    # Dark recessed backing circle
    cv.ellipse(cx, cy, r + 1.4, r + 1.4, "graphite")
    cv.ellipse(cx, cy, r + 0.6, r + 0.6, "brassdark")
    # Star body
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            a = math.atan2(dy, dx) + math.pi / 2.0
            if a < 0:
                a += 2 * math.pi
            # 5-point radial distance threshold
            sector = (a % (2 * math.pi / 5)) / (2 * math.pi / 5)
            wave = abs(sector - 0.5) * 2.0  # 1 at points, 0 at inner notches
            rad = r * (0.42 + 0.58 * (wave ** 1.35))
            dist = math.hypot(dx, dy)
            if dist <= rad + 0.35:
                lit_side = (dx <= 0 and dy <= 0)
                c = "signalred" if lit_side else "crimson"
                if dist <= 1.2:
                    c = "coral" if lit_side else "signalred"
                cv.set(cx + dx, cy + dy, c)
                glow.set(cx + dx, cy + dy, c)
    # Subtle brass pin highlight at top point
    cv.set(cx, cy - r, "gold")
    glow.set(cx, cy - r, "gold")
    _ = pts


def _draw_roof(cv: Canvas, glow: Canvas, fy: int) -> None:
    """Sculptural chamfered brutalist concrete roof deck + raised folded-plate concrete stadium vault."""
    y_top = TOP_EXTRA  # 14
    cham = 10          # angled brutalist outer corner chamfer

    def in_deck(x: int, y: int) -> bool:
        if y < y_top or y >= fy or x < 0 or x >= W:
            return False
        # NW & NE chamfered corners
        if (x + (y - y_top)) < cham:
            return False
        if ((W - 1 - x) + (y - y_top)) < cham:
            return False
        return True

    # 1) Base weathered asphalt/gravel perimeter roof membrane
    for y in range(y_top, fy):
        for x in range(W):
            if not in_deck(x, y):
                continue
            v = 2.6 + (vnoise(x / 9.0, y / 7.0, 47) - 0.5) * 0.9 + (hash2(x, y, 13) - 0.5) * 0.55
            # Roof membrane panel seams every 24px
            if x % 24 == 0:
                v -= 0.55
            elif x % 24 == 1:
                v += 0.35
            # Soft ambient shading from upper-left sun
            v += 0.28 * (1.0 - x / W) + 0.2 * (1.0 - (y - y_top) / max(1, fy - y_top))
            # Cast shadow inside north & west parapets
            if y < y_top + 9 or x < 9:
                v -= 0.75
            cv.set(x, y, rstep(TAR, v + (bayer(x, y) - 0.5) * 0.35))

    # 2) Heavy raised raw-concrete perimeter parapet wall (with beveled chamfers)
    parapet = 5
    for y in range(y_top, fy):
        for x in range(W):
            if not in_deck(x, y):
                continue
            dl = x
            dr = W - 1 - x
            dt = y - y_top
            db = fy - 1 - y
            d_nw = (x + dt) - cham
            d_ne = (dr + dt) - cham
            min_edge = min(dl, dr, dt, db, d_nw, d_ne)
            if min_edge < parapet:
                # Top lit concrete coping with concrete joint ticks
                joint = ((x % 16 == 0) and (dt < parapet or db < parapet)) or (
                    (y % 16 == 0) and (dl < parapet or dr < parapet)
                )
                if min_edge == 0:
                    c = "silver" if (dl == 0 or dt == 0 or d_nw == 0) else "graphite"
                elif min_edge == 1:
                    c = "fog" if (dl <= 1 or dt <= 1 or d_nw <= 1) else "pavement"
                elif min_edge == parapet - 1:
                    c = "pavement" if (dt < parapet or dl < parapet) else "fog"
                else:
                    c = "sidewalk" if not joint else "pavement"
                if joint and min_edge > 0:
                    c = "cinder"
                cv.set(x, y, c)

    # 3) Four heavy brutalist corner concrete exhaust / stairhead bunkers
    bunkers = [(14, y_top + 10, 22, 10, 8), (W - 36, y_top + 10, 22, 10, 8),
               (12, fy - 28, 20, 8, 8), (W - 32, fy - 28, 20, 8, 8)]
    for bx, by, bw, btop, bfront in bunkers:
        # Cast shadow east & south onto tar membrane
        for sy in range(by + 3, by + btop + bfront + 4):
            for sx in range(bx + 3, bx + bw + 5):
                if in_deck(sx, sy) and cv.get(sx, sy):
                    cv.set(sx, sy, darker(cv.get(sx, sy)))
        box(cv, bx, by, bw, btop, bfront, BETON, top_i=6.2, front_i=3.8, outline=True)
        # Recessed dark louver vent grille on the bunker front face
        cv.rect(bx + 3, by + btop + 2, bw - 6, bfront - 4, "soot")
        for ly in range(by + btop + 2, by + btop + bfront - 2, 2):
            cv.hline(bx + 4, ly, bw - 8, "graphite")
        # Concrete roof access hatch on top
        cv.rect(bx + 4, by + 2, 6, 4, "pavement")
        cv.hline(bx + 4, by + 2, 6, "silver")

    # 4) Monumental Raised Stepped Brutalist Concrete Stadium Vault / Drum (3/4 elevated!)
    # Sits proudly above the perimeter deck, lifting slightly into TOP_EXTRA for heroic presence.
    vx0, vx1 = 44, W - 44     # 264 px wide
    vy0, vy1 = 10, fy - 22    # 78 px tall (rises 4 px above outer north parapet!)
    vcham = 12                # octagonal chamfered stadium shell corners
    drum_h = 11               # visible south battered concrete drum wall of the raised bowl

    def in_vault(x: int, y: int) -> bool:
        if x < vx0 or x >= vx1 or y < vy0 or y >= vy1:
            return False
        if (x - vx0) + (y - vy0) < vcham:
            return False
        if (vx1 - 1 - x) + (y - vy0) < vcham:
            return False
        if (x - vx0) + (vy1 - 1 - y) < vcham:
            return False
        if (vx1 - 1 - x) + (vy1 - 1 - y) < vcham:
            return False
        return True

    # Deep ESE cast shadow from the raised concrete stadium bowl onto the perimeter roof deck
    for y in range(vy0 + 4, vy1 + drum_h + 7):
        for x in range(vx0 + 5, vx1 + 9):
            if in_deck(x, y) and (in_vault(x - 6, y - 5) or in_vault(x - 4, y - drum_h - 3)):
                cur = cv.get(x, y)
                if cur and bayer(x, y) < 0.72:
                    cv.set(x, y, darker(cur, 2))

    # Visible south wall of the raised concrete arena drum (3/4 orthographic vertical drop)
    for x in range(vx0, vx1):
        # Find lowest y in vault at column x
        bot_y = None
        for yy in range(vy1 - 1, vy0 - 1, -1):
            if in_vault(x, yy):
                bot_y = yy
                break
        if bot_y is None:
            continue
        for dy in range(1, drum_h + 1):
            y = bot_y + dy
            if y >= fy - 5:
                break
            rib = ((x - vx0) % 16)
            if rib in (0, 1):
                v = 5.4 if rib == 0 else 4.5
            elif rib == 2:
                v = 2.4
            else:
                v = 3.5 - dy * 0.08 + (hash2(x, y, 63) - 0.5) * 0.45
            # Deep underside shadow along drum foot
            if dy >= drum_h - 1:
                v -= 1.4
            cv.set(x, y, rstep(BETON, v))
            # Dark clerestory ribbon slot recessed midway along south drum wall
            if 3 <= dy <= 6 and rib >= 4 and rib <= 13 and (vx0 + vcham <= x < vx1 - vcham):
                glint = (x + dy) % 7 == 0
                cv.set(x, y, "windowlight" if glint else ("harbor" if dy <= 4 else "windowdark"))

    # Top deck of the raised folded-plate reinforced concrete stadium roof
    mid_y = (vy0 + vy1) // 2
    for y in range(vy0, vy1):
        for x in range(vx0, vx1):
            if not in_vault(x, y):
                continue
            dl = x - vx0
            dr = vx1 - 1 - x
            dt = y - vy0
            db = vy1 - 1 - y
            d_nw = dl + dt - vcham
            d_ne = dr + dt - vcham
            d_sw = dl + db - vcham
            d_se = dr + db - vcham
            edge = min(dl, dr, dt, db, d_nw, d_ne, d_sw, d_se)

            if edge < 4:
                # Heavy chamfered concrete ring collar around the folded-plate roof
                if edge == 0:
                    c = "silver" if (dt == 0 or dl == 0 or d_nw == 0) else "graphite"
                elif edge == 1:
                    c = "fog" if (dt <= 1 or dl <= 1 or d_nw <= 1) else "pavement"
                elif edge == 2:
                    c = "sidewalk"
                else:
                    c = "pavement" if (dt < 4 or dl < 4) else "fog"
                cv.set(x, y, c)
                continue

            # Inner recessed folded-plate ribbed concrete vault + monitor skylight troughs
            rib_pos = (x - vx0) % 16
            # Central east-west structural concrete compression spine beam
            if abs(y - mid_y) <= 2:
                c = "silver" if y == mid_y - 2 else ("fog" if y == mid_y - 1 else (
                    "sidewalk" if y == mid_y else ("pavement" if y == mid_y + 1 else "cinder")))
                cv.set(x, y, c)
                continue

            # Transverse folded-plate concrete arch ribs (width 6px, trough 10px)
            if rib_pos < 6:
                # Sculpted concrete rib lit on west crest, shadowed on east slope
                arch_lift = 1.0 - abs((y - mid_y) / max(1.0, (vy1 - vy0) * 0.5)) * 0.65
                if rib_pos == 0:
                    v = 7.4 + arch_lift * 0.5   # bright sun-lit west lip
                elif rib_pos == 1:
                    v = 6.5 + arch_lift * 0.4
                elif rib_pos == 2:
                    v = 5.5 + arch_lift * 0.3
                elif rib_pos == 3:
                    v = 4.3
                elif rib_pos == 4:
                    v = 3.1
                else:
                    v = 2.0                      # deep dark east bevel
                v += (hash2(x, y, 81) - 0.5) * 0.35
                cv.set(x, y, rstep(BETON, v))
            else:
                # Recessed industrial monitor skylight bay between concrete ribs
                # Concrete cross-purlin bars every 12px along Y
                if (y - vy0) % 12 == 0:
                    cv.set(x, y, "pavement")
                elif (y - vy0) % 12 == 1:
                    cv.set(x, y, "steeldark")
                elif rib_pos == 6:
                    # Cast shadow from concrete rib onto left edge of skylight bay
                    cv.set(x, y, "abyss")
                elif rib_pos == 7:
                    cv.set(x, y, "windowdark")
                else:
                    # Cool steel-blue sky-reflecting stadium skylight glass (crisp & dark, NO yellow dots!)
                    t_y = (y - vy0) / max(1, vy1 - vy0)
                    gv = 4.2 - t_y * 1.4 + (hash2(x // 2, y // 2, 29) - 0.5) * 0.45
                    if (x + y) % 13 in (0, 1):
                        gv += 1.6  # crisp diagonal sky reflection streak
                    cv.set(x, y, rstep(GLASS, gv + (bayer(x, y) - 0.5) * 0.4))

    # 5) Monumental Freestanding Rooftop Soviet Block Lettering on Steel Truss ("MALAYA ARENA")
    _draw_rooftop_sign(cv, glow, fy)


def _draw_rooftop_sign(cv: Canvas, glow: Canvas, fy: int) -> None:
    """Heroic Soviet Palace of Sports rooftop block letters on an exposed dark-steel truss."""
    word = "MALAYA ARENA"
    tw = _roof_text_width(word, gap=3)
    cx = W // 2
    x0 = cx - tw // 2
    y_top = fy - 15
    y_bot = fy - 4

    # Dark steel mounting truss behind & below the letters
    truss_x0, truss_x1 = x0 - 8, x0 + tw + 8
    cv.hline(truss_x0, y_top + 2, truss_x1 - truss_x0, "graphite")
    cv.hline(truss_x0, y_top + 7, truss_x1 - truss_x0, "graphite")
    cv.hline(truss_x0, y_bot, truss_x1 - truss_x0, "steeldark")
    for sx in range(truss_x0 + 2, truss_x1, 12):
        cv.vline(sx, y_top + 1, y_bot - y_top + 2, "steeldark")
        cv.vline(sx + 1, y_top + 1, y_bot - y_top + 2, "coal")
        # Diagonal steel strut shadow onto parapet behind
        cv.line(sx, y_bot + 1, sx + 4, y_bot + 3, "soot")

    # Draw 3D extruded Soviet crimson-enamel & silver-rimmed block letters
    cur_x = x0
    for ch in word:
        glyph = ROOF_FONT[ch]
        gw = len(glyph[0])
        # Pass 1: 3D dark steel side/bottom extrusion + drop shadow
        for gy, row in enumerate(glyph):
            for gx, bit in enumerate(row):
                if bit == "1":
                    cv.set(cur_x + gx + 1, y_top + gy + 1, "oxblood")
                    cv.set(cur_x + gx + 2, y_top + gy + 2, "coal")
        # Pass 2: Vibrant Soviet red-enamel face + crisp white/ivory top-left bevel
        for gy, row in enumerate(glyph):
            for gx, bit in enumerate(row):
                if bit == "1":
                    px, py = cur_x + gx, y_top + gy
                    top_edge = (gy == 0 or glyph[gy - 1][gx] != "1")
                    left_edge = (gx == 0 or row[gx - 1] != "1")
                    if top_edge:
                        c = "ivory"
                    elif left_edge:
                        c = "coral"
                    else:
                        c = "signalred" if gy < 5 else "crimson"
                    cv.set(px, py, c)
                    # Identical pixels in glow so daytime looks seamless & night blazes!
                    glow.set(px, py, c)
        cur_x += gw + 3


def _draw_curtain_wall(cv: Canvas, glow: Canvas, x0: int, y0: int, w: int, h: int, seed: int) -> None:
    """Deeply recessed dark-aluminum stadium concourse curtain-wall glazing with interior depth."""
    # Deep shadow recess frame
    cv.rect(x0, y0, w, h, "soot")
    mid_y = y0 + int(h * 0.46)  # interior concrete mezzanine deck visible behind glass

    for dy in range(h):
        y = y0 + dy
        t = dy / max(1, h - 1)
        for dx in range(w):
            x = x0 + dx
            # Vertical aluminum curtain-wall mullions every 10px
            if dx % 10 == 0:
                cv.set(x, y, "graphite")
                continue
            if dx % 10 == 1:
                cv.set(x, y, "steeldark")
                continue
            # Horizontal mezzanine structural spandrel band behind glass
            if mid_y <= y <= mid_y + 3:
                c = "graphite" if y == mid_y else ("steeldark" if y == mid_y + 1 else "soot")
                cv.set(x, y, c)
                continue
            # Deep recessed architectural glass reflecting sky & showing faint interior structure
            v = 4.0 - t * 1.8 + (hash2(x // 2, y // 2, seed) - 0.5) * 0.45
            # Faint interior arena concrete columns glimpsed inside the dark hall
            if (x - x0) % 20 in (5, 6, 7):
                v -= 1.1
            # Crisp diagonal sky reflection streaks across upper glass
            if ((x + y) % 15 in (2, 3)) and t < 0.68:
                v += 1.65
            # Subtle cool-white interior fluorescent ceiling tubes in upper concourse bays
            if (y == y0 + 8 or y == mid_y + 8) and (3 <= dx % 10 <= 7):
                cv.set(x, y, "ice")
                glow.set(x, y, "ice")
                continue
            if (y == y0 + 9 or y == mid_y + 9) and (3 <= dx % 10 <= 7):
                cv.set(x, y, "waterlight")
                glow.set(x, y, "waterlight")
                continue
            cv.set(x, y, rstep(GLASS, v + (bayer(x, y) - 0.5) * 0.4))

    # Crisp dark horizontal sill & aluminum drip bar
    cv.hline(x0, y0 + h - 2, w, "steeldark")
    cv.hline(x0, y0 + h - 1, w, "concrete")


def _draw_battered_pier(cv: Canvas, cx: int, y0: int, y1: int, seed: int) -> None:
    """Massive sculpted battered Soviet brutalist concrete buttress pier with angled haunch & shadow."""
    h = y1 - y0
    for dy in range(h):
        y = y0 + dy
        # Flared top haunch supporting the cantilevered upper ring, tapering cleanly downward
        if dy < 9:
            half_w = 6 - int(dy * 0.25)  # 6 -> 4 (12px wide at top haunch!)
        elif dy > h - 7:
            half_w = 5                   # heavy flared granite-seated base
        else:
            half_w = 4                   # 9px solid brutalist concrete shaft
        x_l = cx - half_w
        x_r = cx + half_w
        for x in range(x_l, x_r + 1):
            u = (x - x_l) / max(1, x_r - x_l)
            n = (hash2(x // 2, y // 2, seed) - 0.5) * 0.45
            if x == x_l:
                v = 7.6                  # crisp sun-lit west chamfer
            elif x == x_l + 1:
                v = 6.5
            elif x == x_r:
                v = 2.0                  # deep shadowed east edge
            elif x == x_r - 1:
                v = 3.2
            else:
                v = 5.4 - u * 1.4 + n
                if dy % 8 == 0:
                    v += 0.35
                elif dy % 8 == 7:
                    v -= 0.6
            # Dark overhang cast shadow at very top of pier
            if dy < 4:
                v -= (4 - dy) * 0.8
            cv.set(x, y, rstep(BETON, v))
        # Subtle tie-rod dimples down center of pier
        if 10 <= dy <= h - 10 and dy % 8 == 4:
            cv.set(cx, y, "cinder")
        # Bold diagonal cast shadow falling east onto the recessed curtain wall
        sh_w = 4 if dy >= 4 else 5
        for k in range(1, sh_w + 1):
            sx = x_r + k
            cur = cv.get(sx, y)
            if cur and bayer(sx, y) < 0.92 - k * 0.16:
                cv.set(sx, y, darker(cur, 2 if k <= 2 else 1))
    # Heavy chamfered concrete base shoe
    cv.rect(cx - 5, y1 - 4, 11, 4, "pavement")
    cv.hline(cx - 5, y1 - 4, 11, "fog")
    cv.vline(cx - 5, y1 - 4, 4, "sidewalk")
    cv.vline(cx + 5, y1 - 4, 4, "graphite")


def _draw_sports_mosaic_pylon(cv: Canvas, glow: Canvas, x0: int, y0: int, w: int, h: int,
                              kind: str, seed: int) -> None:
    """Monumental brutalist concrete entry pylon inset with a Soviet modernist sports mosaic mural."""
    _draw_beton_rect(cv, x0, y0, w, h, seed=seed, base=5.0, lift_step=8, seam_step=0, tie_holes=True)
    # Lit west bevel & dark east bevel + east cast shadow
    cv.vline(x0, y0, h, "silver")
    cv.vline(x0 + 1, y0, h, "fog")
    cv.vline(x0 + w - 1, y0, h, "graphite")
    cv.vline(x0 + w - 2, y0, h, "cinder")
    for dy in range(h):
        for k in range(1, 5):
            cur = cv.get(x0 + w - 1 + k, y0 + dy)
            if cur and bayer(x0 + w + k, y0 + dy) < 0.85 - k * 0.16:
                cv.set(x0 + w - 1 + k, y0 + dy, darker(cur, 2 if k <= 2 else 1))

    # Recessed brutalist concrete frame for the Soviet smalt mosaic mural
    mx, my, mw, mh = x0 + 3, y0 + 7, w - 6, h - 15
    cv.rect(mx - 1, my - 1, mw + 2, mh + 2, "graphite")
    cv.hline(mx - 1, my + mh + 1, mw + 2, "fog")
    cv.vline(mx + mw + 1, my - 1, mh + 2, "sidewalk")

    # Mosaic tesserae background: bold Soviet Constructivist diagonal composition
    for dy in range(mh):
        for dx in range(mw):
            tx, ty = mx + dx, my + dy
            # Subtle mosaic tile grid dither
            grout = (dx % 3 == 0 and dy % 3 == 0)
            diag = (dx + dy * 0.65)
            if kind == "athlete":
                # Dynamic cobalt/navy sky with sweeping Soviet crimson & gold diagonal motion bands
                if diag < 14:
                    c = "navy" if not grout else "abyss"
                elif diag < 20:
                    c = "harbor" if (dx + dy) % 2 else "skydeep"
                elif diag < 25:
                    c = "crimson" if not grout else "maroon"
                elif diag < 28:
                    c = "gold" if not grout else "brass"
                else:
                    c = "oxblood" if not grout else "burgundy"
            else:
                # Deep navy/teal backdrop with radiating terracotta/crimson athletic sunrays
                cx_m, cy_m = mw // 2, mh // 2 - 2
                ang = math.atan2(dy - cy_m, dx - cx_m)
                ray = int((ang + math.pi) / (math.pi / 5)) % 2
                if dy > mh - 8:
                    c = "maroon" if not grout else "oxblood"
                elif ray == 0:
                    c = "navy" if dy < mh // 2 else "harbor"
                else:
                    c = "denimmid" if dy < mh // 2 else "teal"
                if grout:
                    c = darker(c)
            cv.set(tx, ty, c)

    if kind == "athlete":
        # Stylized heroic Soviet sprinter/discus silhouette in ivory & gold
        ax, ay = mx + mw // 2, my + mh // 2 + 2
        # Head
        cv.rect(ax + 1, ay - 10, 3, 3, "ivory")
        cv.set(ax + 3, ay - 9, "bone")
        # Torso leaning forward dynamically
        cv.line(ax - 1, ay - 6, ax + 3, ay - 6, "ivory")
        cv.line(ax - 2, ay - 5, ax + 2, ay - 5, "ivory")
        cv.line(ax - 2, ay - 4, ax + 1, ay - 4, "bone")
        cv.line(ax - 1, ay - 3, ax + 1, ay - 3, "bone")
        cv.line(ax - 1, ay - 2, ax + 2, ay - 2, "ivory")
        # Raised forward arm holding laurel/baton
        cv.line(ax + 2, ay - 6, ax + 6, ay - 9, "ivory")
        cv.line(ax + 2, ay - 5, ax + 6, ay - 8, "gold")
        # Trailing arm swept back
        cv.line(ax - 2, ay - 5, ax - 6, ay - 3, "bone")
        # Striding legs
        cv.line(ax + 1, ay - 1, ax + 5, ay + 4, "ivory")
        cv.line(ax + 5, ay + 4, ax + 4, ay + 9, "bone")
        cv.line(ax - 1, ay - 1, ax - 5, ay + 3, "ivory")
        cv.line(ax - 5, ay + 3, ax - 7, ay + 7, "bone")
        # Stylized gold speed/laurel arc at top-left
        cv.line(mx + 2, my + 4, mx + 8, my + 2, "gold")
        cv.line(mx + 2, my + 6, mx + 7, my + 4, "honey")
    else:
        # Iconic Soviet Spartakiad flaming athletic torch + dynamic red ribbons & star
        tx_c = mx + mw // 2
        # Torch handle (fluted brass & ivory)
        cv.rect(tx_c - 1, my + 16, 3, 13, "brass")
        cv.vline(tx_c - 1, my + 16, 13, "gold")
        cv.vline(tx_c + 1, my + 16, 13, "brassdark")
        # Flared torch bowl
        cv.hline(tx_c - 4, my + 14, 9, "gold")
        cv.hline(tx_c - 3, my + 15, 7, "brass")
        cv.hline(tx_c - 2, my + 16, 5, "brassdark")
        # Dynamic leaping flame (signalred -> coral -> gold -> ivory)
        for dy_f, half_f, col_f in (
            (13, 3, "crimson"), (12, 4, "signalred"), (11, 3, "signalred"),
            (10, 3, "coral"), (9, 2, "gold"), (8, 2, "signalyellow"),
            (7, 1, "ivory"), (6, 1, "gold"), (5, 0, "signalred"),
        ):
            cv.hline(tx_c - half_f, my + dy_f, half_f * 2 + 1, col_f)
        # Sweeping Soviet ribbon arcs flanking the torch
        cv.line(mx + 2, my + 22, tx_c - 2, my + 19, "signalred")
        cv.line(mx + 2, my + 23, tx_c - 2, my + 20, "gold")
        cv.line(tx_c + 2, my + 19, mx + mw - 3, my + 22, "signalred")
        cv.line(tx_c + 2, my + 20, mx + mw - 3, my + 23, "gold")
        # Small glowing red emblem spark on torch flame tip at night
        glow.set(tx_c, my + 7, "ivory")
        glow.hline(tx_c - 1, my + 8, 3, "signalyellow")
        glow.hline(tx_c - 1, my + 10, 3, "coral")

    # Rainwater drip streaks under the mural ledge
    for sx in (mx + 2, mx + mw // 2, mx + mw - 3):
        streak(cv, sx, my + mh + 2, 5, seed + sx, 0.55)


def _draw_entrance_portico(cv: Canvas, glow: Canvas, cx: int, fy: int, bot: int) -> None:
    """Monumental cantilevered raw-concrete visor, 4-bay glass/aluminum stadium doors & granite steps."""
    px0, px1 = cx - 40, cx + 40
    pw = px1 - px0

    # 1) Upper recessed concourse mezzanine glass above the cantilevered visor
    uy0, uy1 = fy + 25, fy + 38
    _draw_curtain_wall(cv, glow, px0 + 2, uy0, pw - 4, uy1 - uy0, seed=91)
    # Strong overhang shadow from upper cantilevered fascia onto mezzanine glass
    for dy in range(4):
        for x in range(px0 + 2, px1 - 2):
            cur = cv.get(x, uy0 + dy)
            if cur and bayer(x, dy) < 0.9 - dy * 0.2:
                cv.set(x, uy0 + dy, darker(cur, 2))

    # 2) Heavy Recessed Stadium Lobby Vestibule & 4-Bay Aluminum/Glass Doors
    # Main double doors aligned directly to footprint cols 10 & 11 -> x = 160..192 (cx-16..cx+16)
    vy0 = fy + 46
    step_y = bot - 7
    vh = step_y - vy0

    # Deep dark lobby interior recess
    cv.rect(px0, vy0, pw, vh, "coal")
    cv.rect(px0 + 2, vy0, pw - 4, vh, "soot")

    # Flanking sidelight glass bays (west: cx-36..cx-20, east: cx+20..cx+36)
    for bx in (cx - 36, cx + 20):
        bw = 16
        cv.rect(bx, vy0 + 2, bw, vh - 2, "steeldark")
        cv.frame(bx, vy0 + 2, bw, vh - 2, "steel")
        for dy in range(2, vh - 4):
            t = dy / max(1, vh - 6)
            for dx in range(2, bw - 2):
                x, y = bx + dx, vy0 + 2 + dy
                if dy == 6:
                    cv.set(x, y, "steel")  # transom bar
                    continue
                if dx == bw // 2:
                    cv.set(x, y, "graphite")
                    continue
                v = 3.2 - t * 1.4 + ((x + y) % 11 == 2) * 1.3
                cv.set(x, y, rstep(GLASS, v))
        # Subtle illuminated stadium schedule / sector plaque behind sidelight glass
        cv.rect(bx + 3, vy0 + 11, 5, 7, "paper")
        cv.hline(bx + 4, vy0 + 12, 3, "crimson")
        cv.hline(bx + 4, vy0 + 14, 3, "graphite")
        cv.hline(bx + 4, vy0 + 16, 3, "graphite")

    # Slender raw concrete vestibule mullions framing the main double doors
    for mx in (cx - 20, cx + 16):
        cv.rect(mx, vy0, 4, vh, "concrete")
        cv.vline(mx, vy0, vh, "fog")
        cv.vline(mx + 3, vy0, vh, "cinder")

    # Center Wide Double Glazed Aluminum Arena Doors (x = cx-16..cx+16 -> 32 px wide!)
    dx0, dw = cx - 16, 32
    cv.rect(dx0, vy0 + 1, dw, vh - 1, "steeldark")
    cv.hline(dx0, vy0 + 1, dw, "silver")
    # Transom glass bar above double doors
    for x in range(dx0 + 2, dx0 + dw - 2):
        for y in range(vy0 + 2, vy0 + 6):
            c = "lamplight" if y == vy0 + 3 else ("honey" if y == vy0 + 4 else "amber")
            cv.set(x, y, c)
            glow.set(x, y, c)
    cv.hline(dx0 + 1, vy0 + 6, dw - 2, "steelight")
    cv.hline(dx0 + 1, vy0 + 7, dw - 2, "graphite")

    # Twin heavy brushed-aluminum glass door leaves (14 px each)
    for leaf_idx, lx in enumerate((dx0 + 1, dx0 + 17)):
        lw = 14
        ly0 = vy0 + 8
        lh = step_y - ly0
        cv.rect(lx, ly0, lw, lh, "steel")
        cv.frame(lx, ly0, lw, lh, "steelight" if leaf_idx == 0 else "steeldark")
        # Tall recessed lobby glass showing warm interior staging concourse
        for dy in range(2, lh - 5):
            t = dy / max(1, lh - 7)
            for dx in range(2, lw - 2):
                x, y = lx + dx, ly0 + dy
                v = 5.4 - t * 2.1 + (bayer(x, y) - 0.5) * 0.45
                if (x + y) % 9 == 1 and t < 0.5:
                    v += 0.9
                c = rstep(GLASS_WARM, v)
                cv.set(x, y, c)
                glow.set(x, y, c)
        # Brushed aluminum kick-plate & horizontal push bar
        cv.rect(lx + 1, ly0 + lh - 5, lw - 2, 4, "steeldark")
        cv.hline(lx + 2, ly0 + lh - 5, lw - 4, "chrome")
        push_y = ly0 + lh // 2 + 1
        cv.hline(lx + 2, push_y, lw - 4, "chrome")
        cv.hline(lx + 2, push_y + 1, lw - 4, "graphite")
        # Vertical brass/chrome pull handle near center seam
        hx = lx + lw - 3 if leaf_idx == 0 else lx + 2
        cv.vline(hx, push_y - 3, 5, "ivory")
    # Crisp dark center door meeting stile
    cv.vline(cx - 1, vy0 + 8, step_y - (vy0 + 8), "coal")
    cv.vline(cx, vy0 + 8, step_y - (vy0 + 8), "coal")

    # 3) Thick Cantilevered Raw-Concrete Entrance Visor Slab (projects out to cx-45..cx+45!)
    vx0, vx1 = cx - 45, cx + 45
    vw = vx1 - vx0
    cy0 = fy + 38
    ch = 8
    # Deep dark cast shadow from visor onto the lobby doors & sidelights
    for dy in range(1, 6):
        for x in range(vx0 + 3, vx1 - 1):
            cur = cv.get(x, cy0 + ch + dy - 1)
            if cur and bayer(x, dy) < 0.95 - dy * 0.16:
                cv.set(x, cy0 + ch + dy - 1, darker(cur, 2 if dy <= 2 else 1))
    # Slab top bevel + fluted brutalist front concrete edge
    _draw_beton_rect(cv, vx0, cy0, vw, ch - 2, seed=97, base=5.6, lift_step=0, seam_step=15, tie_holes=False)
    cv.hline(vx0, cy0, vw, "silver")
    cv.hline(vx0, cy0 + 1, vw, "fog")
    cv.vline(vx0, cy0, ch, "silver")
    cv.vline(vx1 - 1, cy0, ch, "graphite")
    # Subtle vertical brutalist fluting along the cantilevered visor fascia
    for fx in range(vx0 + 3, vx1 - 3, 4):
        cv.vline(fx, cy0 + 2, ch - 4, "fog")
        cv.vline(fx + 1, cy0 + 2, ch - 4, "pavement")
    # Deep coffered dark underside of visor + 5 bright recessed fluorescent light bars
    cv.rect(vx0 + 1, cy0 + ch - 2, vw - 2, 2, "soot")
    cv.hline(vx0 + 1, cy0 + ch - 2, vw - 2, "graphite")
    for lx in (cx - 34, cx - 18, cx, cx + 18, cx + 34):
        cv.hline(lx - 3, cy0 + ch - 1, 7, "ivory")
        cv.hline(lx - 2, cy0 + ch - 2, 5, "cream")
        glow.hline(lx - 3, cy0 + ch - 1, 7, "white")
        glow.hline(lx - 2, cy0 + ch - 2, 5, "lamplight")

    # 4) Broad Monumental Brutalist Concrete & Granite Approach Steps (cx-48..cx+48)
    sx0, sx1 = cx - 48, cx + 48
    # 4 crisp wide steps stepping slightly wider toward ground
    step_colors = [
        ("silver", "pavement"),
        ("fog", "cinder"),
        ("sidewalk", "pavement"),
        ("fog", "graphite"),
    ]
    for i, (tread, riser) in enumerate(step_colors):
        sy = step_y + i * 2
        if sy >= bot:
            break
        pad = i * 2
        cv.hline(sx0 - pad, sy, (sx1 - sx0) + pad * 2, tread)
        if sy + 1 < bot:
            cv.hline(sx0 - pad, sy + 1, (sx1 - sx0) + pad * 2, riser)
    # Chunky brutalist concrete stair cheek-walls framing both sides of the grand staircase
    for cheek_x in (sx0 - 7, sx1 + 1):
        cv.rect(cheek_x, step_y - 2, 6, bot - (step_y - 2), "concrete")
        cv.hline(cheek_x, step_y - 2, 6, "silver")
        cv.vline(cheek_x, step_y - 2, bot - (step_y - 2), "fog")
        cv.vline(cheek_x + 5, step_y - 2, bot - (step_y - 2), "graphite")
        cv.hline(cheek_x, bot - 1, 6, "coal")


def build() -> tuple[Canvas, Canvas]:
    cv = Canvas(W, H)
    glow = Canvas(W, H)

    fy = TOP_EXTRA + ROOF_H  # 110
    bot = H                  # 192
    cx = W // 2              # 176

    # ---------------- 1. Sculptural Brutalist Roof + Raised Folded-Plate Vault + Rooftop Letters
    _draw_roof(cv, glow, fy)

    # ---------------- 2. Tier 2 Base: Deep Recessed Curtain-Wall Concourse & Lower Granite Plinth
    crown_h = 24
    lower_y = fy + crown_h   # 134
    plinth_y = bot - 7       # 185

    # Concrete end-return piers at very west & east corners
    _draw_beton_rect(cv, 0, lower_y, W, plinth_y - lower_y, seed=71, base=4.0, lift_step=8, seam_step=24)

    # Recessed dark stadium curtain-wall glazing across both left & right wings
    _draw_curtain_wall(cv, glow, 8, lower_y, 102, plinth_y - lower_y, seed=73)
    _draw_curtain_wall(cv, glow, W - 110, lower_y, 102, plinth_y - lower_y, seed=79)

    # Deep dramatic overhang cast shadow from the cantilevered upper concrete ring!
    for dy in range(6):
        y = lower_y + dy
        for x in range(W):
            cur = cv.get(x, y)
            if cur and bayer(x, dy) < 0.96 - dy * 0.15:
                cv.set(x, y, darker(cur, 2 if dy < 3 else 1))

    # Full-width heavy weathered granite plinth base with recessed basement vent grates
    for dy in range(bot - plinth_y):
        y = plinth_y + dy
        for x in range(W):
            v = 3.2 + (1.5 if dy == 0 else 0.0) - (1.4 if dy == bot - plinth_y - 1 else 0.0)
            v += (hash2(x // 8, y, 55) - 0.5) * 0.7
            if x % 16 == 0:
                v -= 0.7
            cv.set(x, y, rstep(GRANITE, v))
    for vx in (20, 50, 80, W - 88, W - 58, W - 28):
        cv.rect(vx, plinth_y + 2, 8, 3, "coal")
        for gx in range(vx + 1, vx + 7, 2):
            cv.vline(gx, plinth_y + 2, 3, "graphite")

    # Massive battered concrete buttress piers standing proud across both wings
    for px in (4, 34, 64, 94, W - 95, W - 65, W - 35, W - 5):
        _draw_battered_pier(cv, px, lower_y, plinth_y + 2, seed=px + 101)

    # Twin monumental brutalist concrete entrance pylons with Soviet modernist sports mosaic murals
    _draw_sports_mosaic_pylon(cv, glow, cx - 66, lower_y, 26, plinth_y - lower_y + 1, "athlete", seed=121)
    _draw_sports_mosaic_pylon(cv, glow, cx + 40, lower_y, 26, plinth_y - lower_y + 1, "torch", seed=127)

    # ---------------- 3. Tier 1: Heavy Cantilevered Upper Brutalist Concrete Ring & Fluted Brise-Soleil
    _draw_beton_rect(cv, 0, fy, W, crown_h, seed=61, base=4.8, lift_step=6, seam_step=22, tie_holes=True)

    # Top lit concrete cornice lip & sharp dark bottom cantilever undercut
    cv.hline(0, fy, W, "silver")
    cv.hline(0, fy + 1, W, "fog")
    cv.hline(0, fy + 2, W, "sidewalk")
    cv.hline(0, fy + crown_h - 2, W, "pavement")
    cv.hline(0, fy + crown_h - 1, W, "graphite")
    # Crisp lit west & dark east outer vertical building edges
    cv.vline(0, fy, bot - fy, "silver")
    cv.vline(W - 1, fy, bot - fy, "graphite")

    # Rhythmic projecting brutalist vertical concrete brise-soleil fins across both wings!
    for wing_range in (range(6, cx - 90, 10), range(cx + 94, W - 6, 10)):
        for fx in wing_range:
            # 4px wide projecting vertical concrete rib
            cv.rect(fx, fy + 4, 4, crown_h - 6, "cement")
            cv.vline(fx, fy + 4, crown_h - 6, "silver")
            cv.vline(fx + 1, fy + 4, crown_h - 6, "fog")
            cv.vline(fx + 3, fy + 4, crown_h - 6, "pavement")
            cv.hline(fx, fy + 4, 4, "silver")
            cv.hline(fx, fy + crown_h - 3, 4, "cinder")
            # Sharp diagonal cast shadow to the right of every fin
            for k in (1, 2, 3):
                for sy in range(fy + 5, fy + crown_h - 2):
                    cur = cv.get(fx + 3 + k, sy)
                    if cur and bayer(fx + k, sy) < 0.95 - k * 0.22:
                        cv.set(fx + 3 + k, sy, darker(cur, 2 if k == 1 else 1))
            # Subtle rainwater weathering streak under alternating ribs
            if fx % 20 == 6:
                streak(cv, fx + 1, fy + crown_h - 2, 4, fx + 31, 0.5)

    # Central projected pale-precast architectural frieze slab
    fx0, fx1 = cx - 88, cx + 88
    fw = fx1 - fx0
    _draw_beton_rect(cv, fx0, fy + 3, fw, crown_h - 5, seed=67, base=5.8,
                     lift_step=0, seam_step=22, tie_holes=False, ramp=PRECAST)
    cv.hline(fx0, fy + 3, fw, "bone")
    cv.vline(fx0, fy + 3, crown_h - 5, "bone")
    cv.vline(fx1 - 1, fy + 3, crown_h - 5, "mortardark")
    cv.hline(fx0, fy + crown_h - 3, fw, "mortardark")
    # Deep shadow cast by the projected frieze onto the right wing
    for sy in range(fy + 4, fy + crown_h - 1):
        for k in (1, 2, 3):
            cur = cv.get(fx1 - 1 + k, sy)
            if cur:
                cv.set(fx1 - 1 + k, sy, darker(cur, 2 if k == 1 else 1))

    # Recessed dark crimson & brass Soviet architectural banner strip inset into the precast frieze
    bx0, by0, bw, bh = cx - 84, fy + 6, 168, 13
    cv.rect(bx0, by0, bw, bh, "oxblood")
    cv.rect(bx0 + 1, by0 + 1, bw - 2, bh - 2, "maroon")
    cv.hline(bx0 + 1, by0 + 1, bw - 2, "crimson")
    cv.hline(bx0, by0, bw, "graphite")
    cv.hline(bx0, by0 + bh, bw, "bone")
    cv.hline(bx0 + 2, by0 + bh - 2, bw - 4, "brassdark")

    # Crisp custom-glyph architectural title (M, N, V razor sharp!)
    _draw_fascia_text(cv, cx, by0 + 4, "MALAYA SPORTIVNAYA ARENA", "ivory", shadow="oxblood")
    _draw_fascia_text(glow, cx, by0 + 4, "MALAYA SPORTIVNAYA ARENA", "ivory")

    # Twin 5-pointed Soviet red star medallions flanking the frieze title
    _draw_red_star(cv, glow, bx0 + 9, by0 + 6, r=4)
    _draw_red_star(cv, glow, bx0 + bw - 10, by0 + 6, r=4)

    # ---------------- 4. Tier 3: Cantilevered Concrete Portico Visor, 4-Bay Doors & Granite Steps
    _draw_entrance_portico(cv, glow, cx, fy, bot)

    # Subtle grime runoff below upper concrete cornice across the building
    for sx in range(12, W - 12, 17):
        streak(cv, sx, fy + crown_h, 5, sx * 7, 0.45)

    return cv, glow


def generate() -> list[tuple[str, Canvas]]:
    cv, glow = build()
    lights = [
        # Rooftop monumental red sign glow
        {"offset": [W // 2, -(H - (TOP_EXTRA + ROOF_H - 10))], "radius": 115,
         "color": [1.0, 0.42, 0.36], "intensity": 0.72, "nightOnly": True},
        # Central cantilevered entrance visor warm-white stadium spill
        {"offset": [W // 2, -32], "radius": 110,
         "color": [1.0, 0.92, 0.76], "intensity": 1.0, "nightOnly": True},
        # Architectural cool-warm uplighting on west & east brutalist colonnades
        {"offset": [72, -38], "radius": 88,
         "color": [0.82, 0.90, 1.0], "intensity": 0.65, "nightOnly": True},
        {"offset": [W - 72, -38], "radius": 88,
         "color": [0.82, 0.90, 1.0], "intensity": 0.65, "nightOnly": True},
    ]
    write_prop(
        cv,
        "bld_malaya_arena",
        anchor=(0, H),
        hitbox=(0, H - D_TILES * T, W, D_TILES * T),
        subdir="buildings",
        building=True,
        castHeight=52,
        shadow={"mode": "none"},
    )
    write_prop(
        glow,
        "bld_malaya_arena_glow",
        anchor=(0, H + 1),
        hitbox=None,
        subdir="buildings",
        emissive=True,
        emissiveHours=[18, 6],
        lights=lights,
        shadow={"mode": "none"},
    )
    return [("bld_malaya_arena", cv), ("bld_malaya_arena_glow", glow)]


if __name__ == "__main__":
    import sys
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/bld_malaya_arena.png")
    sheet(items, out, scale=2, cols=1)
    print("wrote", len(items), "->", out)
