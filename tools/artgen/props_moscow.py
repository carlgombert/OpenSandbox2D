"""Moscow props: street furniture, vehicles, road markings, park and river pieces,
and the fittings of the terminal hall, the bank and the casino.

Run:  python3 props_moscow.py [preview.png]
"""
from __future__ import annotations

import math
import random

from moscow_parts import BRONZE, GOLD, GRANITE, IVORY_COL, fill_poly, star
from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, write_prop
from shapes import box, cylinder, foliage, text, text_center, text_width

OUT: list[tuple[str, Canvas]] = []
SIL = lambda scale=1.0: {"mode": "silhouette", "scale": scale}
BLOB = lambda scale=1.0: {"mode": "blob", "scale": scale}
NONE = {"mode": "none"}
NIGHT = [18, 6]


def save(cv: Canvas, pid: str, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


def save_both_ways(cv: Canvas, pid: str, anchor, hitbox, shadow) -> None:
    """Vehicles: the drawn (east-facing) sprite, plus a mirrored `<pid>_w` for westbound lanes."""
    save(cv, pid, anchor, hitbox, shadow)
    m = Canvas(cv.w, cv.h)
    m.blit(cv, 0, 0, flipx=True)
    hx, hy, hw, hh = hitbox
    save(m, pid + "_w", (cv.w - 1 - anchor[0], anchor[1]), (cv.w - hx - hw, hy, hw, hh), shadow)


def lamp_light(dx: int, dy: int, radius: int = 72, intensity: float = 1.1) -> dict:
    return {"offset": [dx, dy], "radius": radius, "color": [1.0, 0.82, 0.52], "intensity": intensity,
            "flicker": {"amp": 0.04, "speed": 2.2}, "nightOnly": True}


# ======================================================================== street lighting
def lamp_msk() -> None:
    """Stalinist cast-iron lamp standard: fluted shaft, scrolled arms, three frosted globes."""
    cv = Canvas(26, 62)
    iron = ["void", "soot", "graphite", "irondark", "lead", "iron", "steel"]
    for y in range(18, 58):                                     # shaft, widening to the base
        w = 2 if y < 40 else 3
        for dx in range(-w // 2, w - w // 2 + 1):
            cv.set(13 + dx, y, rstep(iron, 4 - dx * 1.2))
    for y in range(52, 61):                                     # plinth
        hw = 4 if y < 56 else 5
        for dx in range(-hw, hw + 1):
            cv.set(13 + dx, y, rstep(iron, 4.2 - (dx + hw) * 0.35))
    for y in (24, 38, 51):
        cv.hline(11, y, 5, "steel")
    for side in (-1, 1):                                        # scrolled arms
        for i in range(8):
            x = 13 + side * (i + 1)
            y = 18 - int(math.sin(i / 7 * math.pi) * 3)
            cv.set(x, y, "iron")
            cv.set(x, y + 1, "graphite")
        cv.set(13 + side * 9, 16, "iron")
    for gx, gy in ((4, 9), (22, 9), (13, 5)):                   # frosted globes
        cv.ellipse(gx + 0.5, gy + 0.5, 3.6, 3.6, lambda x, y, dx, dy: rstep(
            ["fog", "mist", "silver", "frost", "white"], 3.2 - dx * 1.2 - dy * 1.2))
        cv.hline(gx - 1, gy + 4, 3, "graphite")
    cv.set(13, 0, "graphite")
    cv.outline("void")
    save(cv, "lamp_msk", (13, 60), (10, 56, 7, 4), SIL(0.7), emissive=True, emissiveHours=NIGHT,
         lights=[lamp_light(0, -50, 80, 1.2)])


def traffic_light() -> None:
    cv = Canvas(14, 46)
    cv.rect(6, 14, 2, 31, "graphite")
    cv.vline(6, 14, 31, "lead")
    cv.rect(3, 43, 8, 3, "soot")
    cv.rect(3, 0, 8, 16, "soot")
    cv.rect(4, 1, 6, 14, "graphite")
    for i, (on, off) in enumerate((("signalred", "oxblood"), ("signalyellow", "umber"), ("signalgreen", "thicket"))):
        cv.ellipse(7, 3.5 + i * 4.5, 2, 2, off if i != 2 else on)
        if i == 2:
            cv.set(6, 11, "neongreen")
    save(cv, "traffic_light", (7, 45), (4, 42, 6, 3), SIL(0.6))


def banner_red() -> None:
    """Red banner hanging from a tall pole with a gilt finial."""
    cv = Canvas(18, 58)
    cv.vline(3, 3, 54, "steel")
    cv.vline(4, 3, 54, "lead")
    cv.ellipse(3.5, 2, 2, 2, "gold")
    cv.hline(3, 6, 13, "steel")
    for y in range(7, 40):
        for x in range(5, 16):
            wave = math.sin(y * 0.35 + x * 0.2) * 0.8
            cv.set(x, y, rstep(["oxblood", "maroon", "crimson", "signalred", "coral"], 2.6 + wave - (x - 5) * 0.05))
    for x in range(5, 16, 2):
        cv.set(x, 40, "gold")
    star(cv, 10, 14, 3.5, rim="gold")
    cv.rect(2, 55, 4, 3, "soot")
    save(cv, "banner_red", (3, 57), (1, 54, 5, 3), SIL(0.6))


def metro_sign() -> None:
    cv = Canvas(18, 48)
    cv.rect(8, 16, 2, 30, "steel")
    cv.vline(8, 16, 30, "chrome")
    cv.rect(6, 45, 6, 3, "graphite")
    cv.ellipse(9, 8, 8, 8, "crimson")
    cv.ellipse(9, 8, 7, 7, "signalred")
    for k in range(9):
        cv.hline(4, 4 + k, 2, "white")
        cv.hline(12, 4 + k, 2, "white")
    for k in range(5):
        cv.set(6 + k // 2, 4 + k, "white")
        cv.set(11 - k // 2, 4 + k, "white")
    save(cv, "metro_sign", (9, 47), (6, 44, 6, 3), SIL(0.6), emissive=True, emissiveHours=NIGHT,
         lights=[{"offset": [0, -40], "radius": 34, "color": [1.0, 0.3, 0.3], "intensity": 0.8, "nightOnly": True}])


# ======================================================================== vehicles (side view, facing east)
def car_body(cv: Canvas, r: list[str], x0: int, x1: int, roof0: int, roof1: int, low: int = 12, high: int = 21) -> None:
    for y in range(low, high):
        for x in range(x0, x1):
            i = 3.6 - (y - low) * 0.28
            if y == low:
                i = 4.6
            cv.set(x, y, rstep(r, i))
    for y in range(low - 3, low):
        for x in range(x0, x1):
            cv.set(x, y, rstep(r, 4.7 if y == low - 3 else 4.2))
    for y in range(2, low - 3):
        inset = max(0, 3 - y // 2)
        for x in range(roof0 + inset, roof1 - inset):
            cv.set(x, y, rstep(r, 4.9 if y < 4 else 4.4))


def wheels(cv: Canvas, xs, y: int = 21, r: float = 4.2) -> None:
    for wx in xs:
        cv.ellipse(wx, y, r, r, "tire")
        cv.ellipse(wx, y, 2, 2, "chrome")
        cv.set(wx - 1, y - 1, "white")


def volga(pid: str, body: list[str], taxi: bool = False) -> None:
    cv = Canvas(48, 27)
    car_body(cv, body, 2, 46, 11, 35)
    for x in range(13, 33):                                      # glasshouse
        for y in range(4, 9):
            cv.set(x, y, rstep(RAMPS["glass"], 2.5 + ((x + y) % 7 == 1) * 2 + (y == 4)))
    cv.vline(23, 4, 5, rstep(body, 3))
    cv.hline(3, 15, 42, "chrome")                                # side chrome strip
    cv.vline(1, 10, 9, "chrome"); cv.vline(46, 10, 9, "chrome")
    cv.set(2, 11, "cream"); cv.set(2, 12, "lamplight")
    cv.set(45, 12, "signalred"); cv.set(45, 13, "crimson")
    cv.set(24, 13, "chrome")
    if taxi:
        for x in range(4, 44):                                   # chequer band
            cv.set(x, 17, "coal" if (x // 2) % 2 else "ivory")
            cv.set(x, 18, "ivory" if (x // 2) % 2 else "coal")
        cv.rect(20, 0, 8, 3, "signalgreen")
        cv.hline(20, 0, 8, "neongreen")
        text(cv, 19, 9, "", "coal")
    wheels(cv, (11, 36))
    cv.outline(body[0])
    save_both_ways(cv, pid, (24, 25), (3, 12, 42, 12), SIL(0.9))


def chaika() -> None:
    body = ["void", "coal", "soot", "graphite", "gunsmoke", "slate"]
    cv = Canvas(58, 27)
    car_body(cv, body, 2, 56, 15, 43)
    for x in range(17, 41):
        for y in range(4, 9):
            cv.set(x, y, rstep(RAMPS["glass"], 2.0 + ((x + y) % 9 == 1) * 2))
    cv.vline(29, 4, 5, "soot")
    cv.hline(3, 14, 52, "chrome")
    cv.hline(3, 19, 52, "steel")
    cv.vline(1, 10, 10, "chrome"); cv.vline(56, 10, 10, "chrome")
    for y in range(11, 18, 2):
        cv.hline(1, y, 3, "chrome")                              # grille
    cv.set(4, 10, "cream")
    cv.set(54, 12, "signalred")
    cv.rect(50, 4, 2, 6, "steel")                                # little pennant mast
    cv.rect(52, 4, 4, 3, "signalred")
    wheels(cv, (13, 44))
    cv.outline("void")
    save_both_ways(cv, "car_chaika", (29, 25), (3, 12, 52, 12), SIL(0.9))


def trolleybus() -> None:
    """ZiU-style trolleybus: cream body, red belt, glazed sides, two trolley poles up to the (unseen) wires."""
    W, H = 104, 50
    cv = Canvas(W, H)
    cream = ["tan", "biscuit", "linen", "bone", "ivory", "white"]
    red = ["oxblood", "maroon", "crimson", "signalred", "coral"]
    for y in range(14, 42):
        for x in range(2, W - 2):
            t = (y - 14) / 28
            if 30 <= y <= 34:
                c = rstep(red, 3.4 - (y - 30) * 0.4)
            elif y > 34:
                c = rstep(cream, 3.6 - t * 1.4)
            else:
                c = rstep(cream, 4.4 - t * 1.0)
            cv.set(x, y, c)
    for y in range(11, 14):                                      # roof
        for x in range(4, W - 4):
            cv.set(x, y, rstep(["steeldark", "gunsmoke", "fog", "silver"], 3 - (y - 11)))
    cv.rect(30, 8, 40, 4, "gunsmoke")                            # roof equipment box
    cv.hline(30, 8, 40, "fog")
    for i, wx in enumerate(range(8, W - 12, 13)):                # side windows
        for y in range(17, 28):
            for x in range(wx, wx + 11):
                cv.set(x, y, rstep(RAMPS["glass"], 4.2 - (y - 17) * 0.18 + ((x + y) % 9 == 2) * 1.6))
        cv.vline(wx + 11, 17, 11, "graphite")
        if i in (1, 4):
            cv.rect(wx + 3, 22, 3, 4, "ink")
            cv.rect(wx + 4, 20, 2, 2, "ink")
    for dx in (20, 64):                                          # doors
        cv.rect(dx, 17, 10, 24, "graphite")
        cv.vline(dx + 5, 17, 24, "soot")
    cv.rect(W - 6, 16, 4, 12, rstep(RAMPS["glass"], 3))          # windscreen (east)
    cv.set(W - 3, 36, "cream"); cv.set(W - 3, 37, "lamplight")
    cv.set(3, 36, "signalred")
    text(cv, W - 26, 36, "12", "navy")
    for px in (36, 44):                                          # trolley poles
        cv.line(px, 10, px + 30, 0, "graphite")
        cv.line(px + 1, 10, px + 31, 0, "lead")
    wheels(cv, (20, 84), y=42, r=5)
    cv.outline("graphite")
    save_both_ways(cv, "trolleybus", (52, 48), (3, 32, 98, 15), SIL(0.95))


# ======================================================================== kiosks and stalls
def kiosk_press() -> None:
    """Soyuzpechat-style newspaper kiosk: blue and white, glazed, magazines on display."""
    cv = Canvas(34, 40)
    box(cv, 2, 4, 30, 4, 4, ["navy", "indigo", "denimmid", "periwinkle", "horizon", "ice"], top_i=4, front_i=2)
    cv.rect(3, 10, 28, 7, "white")
    cv.frame(3, 10, 28, 7, "denimmid")
    text_center(cv, 17, 11, "PRESS", "navy")
    for y in range(17, 30):
        for x in range(3, 31):
            cv.set(x, y, rstep(RAMPS["glass"], 4.0 - (y - 17) * 0.1 + ((x + y) % 8 == 3) * 1.3))
    rng = random.Random(3)
    for x in range(5, 29, 4):                                    # magazine covers behind the glass
        cv.rect(x, 21 + rng.randrange(0, 3), 3, 4, rng.choice(["crimson", "signalyellow", "jade", "ivory", "coral"]))
    for x in (3, 17, 30):
        cv.vline(x, 17, 13, "denimmid")
    cv.rect(2, 30, 30, 8, "indigo")
    cv.hline(2, 30, 30, "denimmid")
    cv.rect(12, 31, 10, 4, "linen")                              # the little hatch
    cv.outline("abyss")
    save(cv, "kiosk_press", (17, 38), (2, 30, 30, 8), SIL(0.85))


def cart_icecream() -> None:
    cv = Canvas(30, 38)
    for y in range(4, 10):                                       # parasol
        half = 4 + (y - 4) * 2.2
        for x in range(int(15 - half), int(15 + half) + 1):
            cv.set(x, y, ("ivory" if (x // 3) % 2 else "denimmid") if y < 9 else "navy")
    cv.vline(15, 10, 10, "steel")
    box(cv, 3, 18, 24, 4, 10, ["navy", "indigo", "denimmid", "skymid", "ice", "frost"], top_i=5, front_i=3)
    cv.rect(5, 25, 20, 6, "white")
    text_center(cv, 15, 26, "ICES", "navy")
    for i, c in enumerate(("cream", "pinklight", "peach")):        # cones on top
        cv.rect(7 + i * 5, 16, 3, 2, c)
        cv.set(8 + i * 5, 18, "caramel")
    cv.ellipse(6, 34, 3, 3, "tire")
    cv.ellipse(24, 34, 3, 3, "tire")
    cv.set(6, 34, "chrome"); cv.set(24, 34, "chrome")
    cv.outline("abyss")
    save(cv, "cart_icecream", (15, 37), (3, 28, 24, 8), SIL(0.8))


def flower_stall() -> None:
    cv = Canvas(34, 30)
    box(cv, 2, 12, 30, 5, 10, RAMPS["wood"], top_i=5, front_i=3)
    rng = random.Random(9)
    for bx in range(4, 30, 6):                                   # zinc buckets of flowers
        cv.rect(bx, 10, 5, 5, "tin")
        cv.hline(bx, 10, 5, "chrome")
        col = rng.choice([("signalred", "crimson"), ("signalyellow", "honey"), ("pinklight", "rosy"),
                          ("ivory", "linen"), ("lavender", "violet")])
        for k in range(9):
            fx, fy = bx + rng.randrange(-1, 6), 2 + rng.randrange(0, 8)
            cv.set(fx, fy + 1, "leaf")
            cv.set(fx, fy, col[k % 2])
    cv.rect(4, 23, 26, 5, "ivory")
    text_center(cv, 17, 23, "FLOWERS", "jade")
    cv.outline("trunkshadow")
    save(cv, "flower_stall", (17, 29), (2, 20, 30, 9), SIL(0.8))


def souvenir_stall() -> None:
    """Folding table of nesting dolls under a striped awning."""
    cv = Canvas(36, 36)
    for y in range(2, 9):
        for x in range(1, 35):
            cv.set(x, y, ("crimson" if (x // 4) % 2 else "ivory") if y < 8 else "maroon")
    for x in (3, 32):
        cv.vline(x, 9, 25, "bark")
    box(cv, 3, 20, 30, 4, 8, RAMPS["wood"], top_i=5, front_i=3)
    for i, mx in enumerate(range(6, 31, 5)):                     # matryoshkas, biggest first
        h = 9 - i
        body = ["oxblood", "crimson", "signalred"] if i % 2 == 0 else ["golddark", "gold", "honey"]
        for y in range(h):
            half = 2 if y > h // 3 else 1.4
            for x in range(int(mx - half), int(mx + half) + 1):
                cv.set(x, 20 - h + y, body[min(2, 1 + (x < mx))])
        cv.set(mx, 20 - h + 1, "skinpale")
        cv.set(mx, 20 - h + h // 2 + 1, "ivory")
    cv.rect(6, 29, 24, 5, "navy")
    text_center(cv, 18, 29, "SOUVENIR", "gold")
    cv.outline("trunkshadow")
    save(cv, "souvenir_stall", (18, 35), (3, 24, 30, 11), SIL(0.8))


def gai_booth() -> None:
    """Traffic-police glass booth on a striped pedestal."""
    cv = Canvas(22, 42)
    for y in range(26, 41):
        for x in range(5, 17):
            cv.set(x, y, "white" if ((y - 26) // 3) % 2 else "signalred")
    for y in range(8, 26):
        for x in range(3, 19):
            cv.set(x, y, rstep(RAMPS["glass"], 4.2 - (y - 8) * 0.08 + ((x + y) % 7 == 2) * 1.5))
    for x in (3, 10, 18):
        cv.vline(x, 8, 18, "silver")
    cv.rect(2, 3, 18, 5, "white")
    cv.hline(2, 3, 18, "silver")
    text_center(cv, 11, 3, "GAI", "navy")
    cv.rect(9, 0, 4, 3, "neonblue")
    cv.rect(7, 14, 7, 6, "navy")                                 # an officer's cap inside
    cv.rect(8, 12, 5, 2, "navy")
    cv.outline("graphite")
    save(cv, "gai_booth", (11, 41), (4, 34, 14, 7), SIL(0.8))


# ======================================================================== parks, squares, river
def fountain_big() -> None:
    """Round granite basin with a tiered bronze centrepiece and jets."""
    W, H = 128, 78
    cv = Canvas(W, H)
    cx, cy = W // 2, 54
    rx, ry = 60, 20
    for y in range(cy - ry - 1, cy + ry + 8):
        for x in range(cx - rx - 1, cx + rx + 2):
            dx, dy = (x + 0.5 - cx) / rx, (y + 0.5 - cy) / ry
            d = dx * dx + dy * dy
            if d <= 1.0:
                inner = (x + 0.5 - cx) ** 2 / (rx - 6) ** 2 + (y + 0.5 - cy) ** 2 / (ry - 3) ** 2
                if inner <= 1.0:
                    v = 4.4 - dy * 1.6 + ((x * 3 + y * 7) % 17 == 0) * 2 + (bayer(x, y) - 0.5) * 0.6
                    cv.set(x, y, rstep(RAMPS["water"], v))
                else:
                    cv.set(x, y, rstep(GRANITE, 5.2 if dy < 0 else 4.6))
            elif dy > 0 and (x + 0.5 - cx) ** 2 / rx ** 2 + (y - 6 + 0.5 - cy) ** 2 / ry ** 2 <= 1.0:
                cv.set(x, y, rstep(GRANITE, 3.2 - (x - cx) / rx * 0.8))      # outer rim face
    # ripples
    for k in range(3):
        cv.ellipse(cx, cy + 1, 14 + k * 12, 4 + k * 3, None)
    for a in range(0, 360, 4):
        for rr in (18, 32):
            x = int(cx + math.cos(math.radians(a)) * rr)
            y = int(cy + 1 + math.sin(math.radians(a)) * rr * 0.32)
            if cv.get(x, y) in RAMPS["water"]:
                cv.set(x, y, "foam" if a % 12 == 0 else "waterlight")
    # tiered centrepiece
    cylinder(cv, cx, cy - 10, 4, 1.5, 10, GRANITE)
    cv.ellipse(cx, cy - 12, 16, 4, "gunsmoke")
    cv.ellipse(cx, cy - 13, 15, 3.4, "stone")
    cv.ellipse(cx, cy - 13, 13, 2.6, "water")
    cylinder(cv, cx, cy - 26, 3, 1.2, 13, BRONZE)
    cv.ellipse(cx, cy - 27, 9, 2.4, "seagreen")
    cv.ellipse(cx, cy - 28, 8, 1.8, "waterlight")
    star(cv, cx, cy - 36, 4, rim="gold")
    # jets: arcs of foam and spray
    for side in (-1, 1):
        for t in range(16):
            x = cx + side * (6 + t * 2.4)
            y = cy - 30 + (t - 6) ** 2 * 0.3
            cv.set(int(x), int(y), "foam" if t % 3 else "white")
            cv.set(int(x), int(y) + 1, "waterlight")
    for t in range(14):
        cv.set(cx, cy - 38 - t, "white" if t % 2 else "foam")
        cv.set(cx + (1 if t % 3 == 0 else -1), cy - 40 - t, "waterlight")
    save(cv, "fountain_big", (cx, H - 1), (6, H - 34, W - 12, 32), BLOB(1.0))


def flowerbed(pid: str, w: int, h: int, round_: bool, seed: int) -> None:
    cv = Canvas(w, h + 4)
    rng = random.Random(seed)
    cx, cy = w / 2, h / 2 + 1
    def inside(x, y, shrink=0):
        if round_:
            return ((x + 0.5 - cx) / (w / 2 - shrink)) ** 2 + ((y + 0.5 - cy) / (h / 2 - shrink)) ** 2 <= 1
        return shrink <= x < w - shrink and 1 + shrink <= y < h + 1 - shrink
    for y in range(h + 4):
        for x in range(w):
            if inside(x, y):
                cv.set(x, y, "stonelight" if not inside(x, y, 2) else rstep(RAMPS["soil"], 2 + (bayer(x, y) < 0.3)))
            elif inside(x, y - 3) and y > cy:
                cv.set(x, y, "stone" if y < h + 3 else "gunsmoke")          # curb face
    palette = [("signalred", "crimson"), ("signalyellow", "honey"), ("ivory", "bone"), ("coral", "salmon")]
    for i in range(int(w * h * 0.28)):
        x, y = rng.randrange(w), rng.randrange(h)
        if inside(x, y, 3):
            band = int((x / w) * 4 + (y / h) * 2) % len(palette) if round_ else (x // 8) % len(palette)
            cv.set(x, y, "leaf")
            cv.set(x, y - 1, palette[band][0])
            cv.set(x + 1, y - 1, palette[band][1]) if rng.random() < 0.3 else None
    save(cv, pid, (w // 2, h + 3), (2, 2, w - 4, h), BLOB(0.4))


def tree_spruce_blue() -> None:
    cv = Canvas(30, 64)
    ramp = ["abyss", "harbor", "slateblue", "storm", "periwinkle", "mist", "frost"]
    cv.rect(14, 54, 3, 9, "bark")
    for k in range(8):
        top = 4 + k * 6
        half = 3 + k * 1.7
        for y in range(top, top + 9):
            t = (y - top) / 9
            hw = half * (0.4 + t * 0.6)
            for x in range(int(15 - hw), int(15 + hw) + 1):
                v = 3.2 - (x - 15) / max(1.0, hw) * 1.4 + (1 - t) * 0.8 + (bayer(x, y) - 0.5) * 0.8
                cv.set(x, y, rstep(ramp, v))
    cv.set(15, 2, "storm"); cv.set(15, 3, "slateblue")
    cv.outline("abyss")
    save(cv, "tree_spruce_blue", (15, 62), (12, 57, 7, 5), SIL(0.95), fadeBehind=True)


def statue_poet() -> None:
    """Bronze poet in a long coat, one hand on his chest, hat in the other, on a granite plinth."""
    cv = Canvas(34, 76)
    box(cv, 3, 52, 28, 5, 18, GRANITE, top_i=5, front_i=3.5)
    cv.rect(9, 62, 16, 6, "golddark")
    text_center(cv, 17, 63, "POET", "honey")
    box(cv, 7, 46, 20, 4, 6, GRANITE, top_i=6, front_i=4)
    patina = ["void", "soot", "pinedark", "slategreen", "seagreen", "verdigris", "mint"]

    def sh(x, y, cx=17.0, lift=0.0):
        return rstep(patina, 3.2 - (x - cx) * 0.22 + lift + (bayer(x, y) - 0.5) * 0.6)
    for y in range(42, 48):                                       # legs and boots under the hem
        for x in (14, 15, 19, 20):
            cv.set(x, y, sh(x, y, lift=-0.6))
    cv.hline(13, 47, 3, "soot"); cv.hline(19, 47, 3, "soot")
    for y in range(17, 43):                                       # coat: shoulders, waist, flared hem
        t = (y - 17) / 25
        half = 6.5 - math.sin(min(1.0, t * 2.2) * math.pi / 2) * 1.8 + max(0.0, t - 0.45) * 5
        for x in range(int(17 - half), int(17 + half) + 1):
            cv.set(x, y, sh(x, y, lift=0.5 if y < 21 else 0))
        cv.set(int(17 - half), y, "soot")
    for y in range(25, 43):                                       # coat opening and fold shadows
        cv.set(17 + (y > 34), y, "pinedark")
        if y > 30:
            cv.set(13, y, "slategreen")
    for y in range(13, 17):
        cv.hline(16, y, 3, sh(17, y, lift=-0.4))                  # neck and cravat
    cv.ellipse(17.5, 9.5, 3.6, 4.2, lambda x, y, dx, dy: rstep(patina, 4.2 - dx * 1.6 - dy * 0.6))
    for x in range(14, 22):                                       # swept hair
        cv.set(x, 5 + (x % 3 == 0), "slategreen")
    cv.set(16, 10, "pinedark"); cv.set(19, 10, "pinedark")        # brow shadows, head bowed
    for i in range(7):                                            # left arm folded to the chest
        cv.set(12 + i, 20 + i // 2, sh(12 + i, 20, lift=0.6))
        cv.set(12 + i, 21 + i // 2, "pinedark")
    cv.rect(17, 23, 3, 2, "verdigris")
    for y in range(19, 33):                                       # right arm hanging, hat in hand
        cv.set(23, y, sh(23, y, lift=-0.3))
        cv.set(24, y, "soot")
    cv.ellipse(24, 35, 3.5, 1.6, "slategreen")
    cv.rect(22, 33, 4, 2, "seagreen")
    cv.outline("soot")
    save(cv, "statue_poet", (17, 75), (4, 58, 26, 16), SIL(0.9), fadeBehind=True)


def eternal_flame() -> None:
    """Bronze star set in a polished granite slab, a flame burning at its centre day and night."""
    cv = Canvas(40, 30)
    box(cv, 2, 12, 36, 10, 6, ["coal", "void", "oxblood", "maroon", "burgundy", "brickmid"], top_i=4, front_i=2)
    star(cv, 20, 17, 9, rim="golddark")
    for y in range(17, 22):
        for x in range(12, 29):
            c = cv.get(x, y)
            if c in ("signalred", "crimson", "coral", "oxblood", "salmon"):
                cv.set(x, y, rstep(BRONZE, 2.6 - (x - 20) * 0.1))
    for t in range(14):                                           # flame tongues
        y = 15 - t
        half = max(0, 3 - t * 0.22)
        for x in range(int(20 - half), int(20 + half) + 1):
            cv.set(x + (1 if t > 8 and t % 2 else 0), y, ["white", "cream", "lamplight", "honey", "amber", "burntorange"][min(5, t // 2 + abs(x - 20))])
    save(cv, "eternal_flame", (20, 29), (3, 14, 34, 14), BLOB(0.6), emissive=True, emissiveHours=[0, 24],
         lights=[{"offset": [0, -18], "radius": 46, "color": [1.0, 0.6, 0.3], "intensity": 1.0, "nightOnly": False,
                  "flicker": {"amp": 0.15, "speed": 7.0}}])


def bench_park() -> None:
    """Boulevard bench: green slats on scrolled cast-iron legs."""
    cv = Canvas(30, 20)
    for x in (2, 25):
        for y in range(0, 18):
            cv.set(x + (1 if 6 < y < 12 else 0), y, "graphite" if y % 5 else "irondark")
            cv.set(x + 2, y, "soot") if y > 9 else None
        cv.hline(x - 1, 18, 5, "soot")
    for y in (1, 3, 5):
        cv.hline(1, y, 28, "leaf")
        cv.hline(1, y + 1, 28, "mossdark")
    for y in range(9, 13):
        cv.hline(1, y, 28, "leaflight" if y % 2 else "leaf")
    cv.hline(1, 13, 28, "mossdark")
    for x in range(6, 25):
        cv.set(x, 14, "graphite")
    cv.outline("soot")
    save(cv, "bench_park", (15, 19), (2, 11, 26, 8), BLOB(1.0))


def parapet_granite() -> None:
    """Embankment parapet segment, 32 px: dressed granite blocks with a rounded coping."""
    cv = Canvas(32, 20)
    for y in range(6, 20):
        for x in range(32):
            v = 3.6 + (hash2(x // 16, y // 7, 4) - 0.5) * 0.8
            if x % 16 == 0 or y == 13:
                v = 2.0
            cv.set(x, y, rstep(["coal", "oxblood", "brickdeep", "claydull", "adobe", "toast", "tan"], v))
    for y in range(0, 6):
        for x in range(32):
            cv.set(x, y, rstep(GRANITE, 6 - abs(y - 2) * 0.9))
    cv.hline(0, 5, 32, "graphite")
    save(cv, "parapet_granite", (16, 19), (0, 6, 32, 13), SIL(0.6))


def river_boat() -> None:
    """River tram: white hull, blue stripe, glazed saloon, a little flag."""
    cv = Canvas(110, 44)
    for y in range(28, 40):                                       # hull
        inset = max(0, (y - 34)) * 2
        for x in range(4 + inset, 104 - inset * 2):
            c = rstep(["silver", "fog", "mist", "white"], 3 - (y - 28) * 0.2)
            if y in (32, 33):
                c = "denimmid"
            cv.set(x, y, c)
    for x in range(8, 100):
        cv.set(x, 40, "harbor")
        if x % 7 < 3:
            cv.set(x, 41, "foam")
    for y in range(14, 28):                                       # saloon
        for x in range(16, 92):
            cv.set(x, y, rstep(RAMPS["glass"], 4.4 - (y - 14) * 0.12 + ((x + y) % 10 == 3) * 1.5))
    for x in range(16, 92, 8):
        cv.vline(x, 14, 14, "white")
    cv.rect(14, 11, 80, 3, "white")
    cv.hline(14, 11, 80, "silver")
    cv.rect(70, 4, 16, 7, "white")                                # wheelhouse
    cv.rect(72, 6, 12, 3, rstep(RAMPS["glass"], 3))
    cv.vline(30, 0, 11, "steel")
    cv.rect(31, 0, 7, 4, "signalred")
    text(cv, 40, 34, "MOSKVA", "navy")
    cv.outline("graphite")
    save(cv, "river_boat", (55, 42), (4, 28, 100, 12), NONE)


def ferris_wheel() -> None:
    """Park observation wheel: steel rim and spokes, coloured gondolas, A-frame legs."""
    W, H = 196, 214
    cv = Canvas(W, H)
    cx, cy, R = W // 2, 92, 86
    for a in range(0, 360, 15):                                   # spokes
        x = int(cx + math.cos(math.radians(a)) * R)
        y = int(cy + math.sin(math.radians(a)) * R)
        cv.line(cx, cy, x, y, "steel")
    for a10 in range(0, 3600, 3):                                 # double rim
        a = math.radians(a10 / 10)
        for rr, c in ((R, "silver"), (R - 3, "steel")):
            cv.set(int(round(cx + math.cos(a) * rr)), int(round(cy + math.sin(a) * rr)), c)
    cv.ellipse(cx, cy, 5, 5, "graphite")
    cv.ellipse(cx, cy, 3, 3, "steel")
    for side in (-1, 1):                                          # A-frame legs
        cv.line(cx, cy, cx + side * 50, H - 8, "graphite")
        cv.line(cx + side, cy, cx + side * 51, H - 8, "steel")
        cv.line(cx, cy + 30, cx + side * 38, H - 8, "irondark")
    cols = ["signalred", "signalyellow", "jade", "denimmid", "coral", "mint"]
    for i, a in enumerate(range(0, 360, 24)):                     # gondolas hang below the rim
        x = int(cx + math.cos(math.radians(a)) * R)
        y = int(cy + math.sin(math.radians(a)) * R)
        cv.vline(x, y, 3, "graphite")
        c = cols[i % len(cols)]
        cv.rect(x - 5, y + 3, 11, 9, c)
        cv.hline(x - 5, y + 3, 11, lighter(c))
        cv.rect(x - 4, y + 5, 9, 3, rstep(RAMPS["glass"], 4))
        cv.hline(x - 5, y + 11, 11, darker(c))
    cv.rect(cx - 56, H - 10, 113, 10, "gunsmoke")                 # concrete pad + booth
    cv.hline(cx - 56, H - 10, 113, "fog")
    cv.rect(cx - 12, H - 24, 24, 14, "crimson")
    cv.rect(cx - 13, H - 27, 26, 4, "ivory")
    cv.rect(cx - 6, H - 20, 12, 6, rstep(RAMPS["glass"], 3))
    save(cv, "ferris_wheel", (cx, H - 1), (cx - 56, H - 10, 112, 9), SIL(0.9), fadeBehind=True)


def billboard() -> None:
    cv = Canvas(82, 52)
    for x in (14, 66):
        cv.rect(x, 30, 3, 21, "graphite")
        cv.vline(x, 30, 21, "lead")
    cv.rect(1, 2, 80, 30, "graphite")
    cv.rect(3, 4, 76, 26, "ivory")
    cv.rect(3, 4, 22, 26, "crimson")
    cv.ellipse(14, 17, 8, 8, "gold")
    cv.ellipse(14, 17, 6, 6, "honey")
    star(cv, 14, 17, 4, rim="golddark")
    text(cv, 29, 7, "KEEP SAVINGS", "navy")
    text(cv, 29, 14, "IN THE", "navy")
    cv.rect(27, 22, 50, 7, "navy")
    text_center(cv, 52, 23, "STATE BANK", "gold")
    cv.outline("soot")
    save(cv, "billboard_bank", (41, 51), (12, 47, 58, 4), SIL(0.7))


def hedge_low() -> None:
    cv = Canvas(34, 18)
    foliage(cv, [(6, 10, 6), (14, 9, 7), (22, 10, 6), (29, 10, 5)], RAMPS["grass"], 21, clump=2.5)
    for y in range(12, 17):
        for x in range(1, 33):
            if cv.get(x, y):
                cv.set(x, y, darker(cv.get(x, y)))
    save(cv, "hedge_low", (17, 16), (1, 11, 32, 5), SIL(0.7))


def pigeons() -> None:
    cv = Canvas(22, 9)
    for (x, y, flip) in ((3, 4, False), (10, 6, True), (16, 3, False)):
        d = -1 if flip else 1
        cv.rect(x, y, 4, 2, "slate")
        cv.hline(x, y, 4, "ash")
        cv.set(x + (4 if d > 0 else -1), y - 1, "gunsmoke")
        cv.set(x + (4 if d > 0 else -1), y, "jade")
        cv.set(x - d, y + 1, "graphite")
        cv.set(x + 1, y + 2, "coral")
        cv.set(x + 3, y + 2, "coral")
    save(cv, "pigeons", (11, 8), None, NONE)


# ======================================================================== road markings (flat)
def crosswalk() -> None:
    """Zebra segment for a road running east-west: two bars, 2 tiles wide, 1 tile tall."""
    cv = Canvas(32, 16)
    for y in range(16):
        if y % 8 < 4:
            for x in range(1, 31):
                c = "white" if hash2(x, y, 5) > 0.12 else "fog"
                cv.set(x, y, c)
    save(cv, "crosswalk", (16, 15), None, NONE)


def lane_dash() -> None:
    cv = Canvas(16, 2)
    for x in range(2, 12):
        cv.set(x, 0, "silver" if x % 5 else "fog")
        cv.set(x, 1, "fog")
    save(cv, "lane_dash", (8, 1), None, NONE)


def center_line() -> None:
    cv = Canvas(16, 4)
    for x in range(16):
        cv.set(x, 0, "silver")
        cv.set(x, 3, "silver")
        if hash2(x, 0, 7) < 0.15:
            cv.set(x, 0, "fog")
    save(cv, "center_line", (8, 3), None, NONE)


def manhole() -> None:
    cv = Canvas(12, 7)
    cv.ellipse(6, 3.5, 5.5, 3.2, "soot")
    cv.ellipse(6, 3.5, 4.5, 2.4, "graphite")
    for x in range(3, 10, 2):
        cv.set(x, 3, "irondark")
    cv.hline(4, 2, 5, "gunmetal")
    save(cv, "manhole", (6, 6), None, NONE)


# ======================================================================== interiors
def bank_counter(num: int) -> None:
    """Teller position: walnut counter, brass-framed glass screen, numbered plate, a little bell."""
    cv = Canvas(40, 40)
    box(cv, 1, 22, 38, 5, 12, RAMPS["darkwood"], top_i=6, front_i=3.5)
    for x in range(1, 39):
        cv.set(x, 22, "linen")                                   # marble counter top
        cv.set(x, 23, "bone")
        cv.set(x, 24, "putty")
    for y in range(28, 38, 4):
        cv.hline(3, y, 34, "trunkshadow")
    for y in range(4, 22):                                        # glass screen
        for x in range(3, 37):
            cv.set(x, y, rstep(RAMPS["glass"], 5.0 - (y - 4) * 0.06 + ((x + y) % 9 == 3) * 1.4))
    cv.frame(2, 3, 36, 20, "brass")
    cv.hline(2, 3, 36, "gold")
    cv.rect(14, 18, 12, 4, "abyss")                               # the slot
    cv.rect(14, 0, 12, 7, "navy")
    cv.frame(14, 0, 12, 7, "gold")
    text_center(cv, 20, 1, str(num), "gold")
    cv.set(32, 21, "gold"); cv.set(31, 21, "brassdark")           # service bell
    save(cv, f"bank_counter_{num}", (20, 39), (1, 26, 38, 13), BLOB(0.8))


def vault_door() -> None:
    """Round steel vault door with a spoked handwheel, set in the back wall."""
    cv = Canvas(48, 46)
    cv.ellipse(24, 23, 22, 22, "soot")
    cv.ellipse(24, 23, 20, 20, lambda x, y, dx, dy: rstep(RAMPS["metal"], 5.0 - dx * 1.6 - dy * 1.6))
    cv.ellipse(24, 23, 15, 15, lambda x, y, dx, dy: rstep(RAMPS["metal"], 3.6 - dx * 1.2 - dy * 1.2))
    for a in range(0, 360, 30):                                   # bolts around the rim
        x = int(24 + math.cos(math.radians(a)) * 18)
        y = int(23 + math.sin(math.radians(a)) * 18)
        cv.set(x, y, "chrome")
        cv.set(x + 1, y + 1, "graphite")
    cv.ellipse(24, 23, 7, 7, "graphite")
    for a in range(0, 360, 60):
        cv.line(24, 23, int(24 + math.cos(math.radians(a)) * 8), int(23 + math.sin(math.radians(a)) * 8), "chrome")
    cv.ellipse(24, 23, 2, 2, "gold")
    for y in range(18, 29):                                       # hinge block
        cv.set(45, y, "steel")
        cv.set(46, y, "graphite")
    save(cv, "vault_door", (24, 46), None, NONE)


def departures_board() -> None:
    """Split-flap departures board: amber letters on black, in a gilt frame."""
    cv = Canvas(72, 36)
    cv.rect(0, 0, 72, 34, "golddark")
    cv.rect(1, 1, 70, 32, "void")
    cv.hline(1, 1, 70, "gold")
    text(cv, 4, 3, "DEPARTURES", "honey")
    rows = (("RIBNITA", "08:10"), ("RIBNITA", "14:40"), ("RIBNITA", "21:05"))
    for i, (dest, t) in enumerate(rows):
        y = 11 + i * 7
        for x in range(3, 69):
            if x % 4 == 3:
                cv.set(x, y + 5, "soot")
        text(cv, 4, y, dest, "amber")
        text(cv, 50, y, t, "lamplight")
    cv.hline(0, 34, 72, "brassdark")
    save(cv, "departures_board", (36, 40), None, NONE, emissive=True, emissiveHours=[0, 24])


def mosaic_panel() -> None:
    """Gold-ground wall mosaic: a locomotive under a rising sun, framed in marble."""
    cv = Canvas(64, 40)
    cv.rect(0, 0, 64, 40, "bone")
    cv.frame(0, 0, 64, 40, "golddark")
    for y in range(3, 37):
        for x in range(3, 61):
            v = 2.6 + hash2(x // 2, y // 2, 8) * 1.4
            cv.set(x, y, rstep(["brassdark", "golddark", "gold", "honey", "cream"], v))
    for a in range(-80, 81, 10):                                  # sun rays
        for r in range(8, 20):
            x = int(32 + math.sin(math.radians(a)) * r)
            y = int(24 - math.cos(math.radians(a)) * r)
            if 3 <= y < 37:
                cv.set(x, y, "cream" if r % 3 else "honey")
    cv.ellipse(32, 24, 7, 7, "signalred")
    cv.ellipse(31, 23, 4, 4, "coral")
    for y in range(26, 33):                                       # locomotive band across
        for x in range(6, 58):
            cv.set(x, y, "maroon" if y < 30 else "oxblood")
    cv.hline(6, 29, 52, "ivory")
    for wx in (12, 24, 40):
        cv.rect(wx, 27, 4, 2, "honey")
    for wx in (14, 30, 46):
        cv.ellipse(wx, 34, 2, 2, "soot")
    cv.rect(52, 22, 4, 4, "graphite")
    save(cv, "mosaic_panel", (32, 44), None, NONE)


def exchange_board() -> None:
    """Currency board: 'BUY / SELL' rates in red LEDs."""
    cv = Canvas(40, 30)
    cv.rect(0, 0, 40, 28, "navy")
    cv.frame(0, 0, 40, 28, "silver")
    text(cv, 3, 2, "RATES", "ivory")
    for i, (cur, rate) in enumerate((("RUB", "1.00"), ("MDL", "0.17"), ("USD", "92.4"))):
        y = 9 + i * 6
        text(cv, 3, y, cur, "fog")
        text(cv, 22, y, rate, "signalred")
    save(cv, "exchange_board", (20, 42), None, NONE, emissive=True, emissiveHours=[0, 24])


def statue_bust() -> None:
    cv = Canvas(20, 38)
    box(cv, 3, 18, 14, 3, 16, ["coal", "void", "oxblood", "maroon", "burgundy", "brickmid"], top_i=4, front_i=2.5)
    cv.rect(6, 26, 8, 3, "golddark")
    def sh(x, y, cx=10):
        return rstep(BRONZE, 3.0 - (x - cx) * 0.3 + (bayer(x, y) - 0.5) * 0.4)
    for y in range(12, 18):
        half = 5 + (y - 12) * 0.5 if y > 12 else 4
        for x in range(int(10 - half), int(10 + half) + 1):
            cv.set(x, y, sh(x, y))
    cv.hline(9, 10, 3, "seagreen"); cv.hline(9, 11, 3, "pinedark")
    cv.ellipse(10.5, 6, 3.2, 3.8, lambda x, y, dx, dy: rstep(BRONZE, 3.6 - dx * 1.4))
    cv.vline(10, 13, 5, "pinedark")
    cv.outline("soot")
    save(cv, "statue_bust", (10, 37), (3, 30, 14, 7), SIL(0.7))


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    lamp_msk(); traffic_light(); banner_red(); metro_sign()
    volga("car_volga_black", ["void", "coal", "soot", "graphite", "gunsmoke", "slate"])
    volga("car_volga_cream", ["tan", "biscuit", "linen", "bone", "ivory", "white"])
    volga("car_volga_taxi", ["golddark", "brassdark", "mustard", "gold", "signalyellow", "honey"], taxi=True)
    chaika(); trolleybus()
    kiosk_press(); cart_icecream(); flower_stall(); souvenir_stall(); gai_booth()
    fountain_big()
    flowerbed("flowerbed_round", 48, 22, True, 31)
    flowerbed("flowerbed_long", 64, 16, False, 32)
    tree_spruce_blue(); statue_poet(); eternal_flame(); bench_park(); parapet_granite(); river_boat()
    ferris_wheel(); billboard(); hedge_low(); pigeons()
    crosswalk(); lane_dash(); center_line(); manhole()
    for n in (1, 2, 3, 4):
        bank_counter(n)
    vault_door(); departures_board(); mosaic_panel(); exchange_board(); statue_bust()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/moscow_props.png")
    sheet(items, out, scale=2, cols=8)
    print("wrote", len(items), "->", out)
