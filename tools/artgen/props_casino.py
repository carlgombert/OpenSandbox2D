"""Casino props for the bar's gaming floor: blackjack table, roulette table, slot machine.

They share one look with the full-screen casino tables: dithered felt with a
vignette, padded leather rails, polished wood aprons with brass trim, chrome
fittings and warm bulb accents. Light comes from the upper left.

Sizes, anchors and hitboxes match what maps.py places, so regenerating these
never moves anything on the map.
"""
from __future__ import annotations

import math

from pix import Canvas, RAMPS, bayer, rstep, write_prop
from shapes import text

OUT: list[tuple[str, Canvas]] = []

BLOB = lambda s=1.0: {"mode": "blob", "scale": s}

FELT = ["pinedark", "pine", "seagreen", "emerald", "jade"]
LEATHER = ["oxblood", "burgundy", "maroon", "crimson", "coral"]
POLISH = ["trunkshadow", "bark", "sienna", "cinnamon", "caramel", "toast", "biscuit"]
CHROME = ["steeldark", "steel", "chrome", "steelight", "white"]
BRASS = ["brassdark", "golddark", "gold", "honey"]
RED = RAMPS["red"]
CHIPS = ["signalred", "neonblue", "signalgreen", "burntorange", "coal"]
REDS = {1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36}


def save(cv, pid, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


def dstep(r: list[str], i: float, x: int, y: int) -> str:
    """Ramp step with ordered dither between the two nearest entries."""
    base = math.floor(i)
    return rstep(r, base + (1 if bayer(x, y) < i - base else 0))


def felt(x: int, y: int, r: float, lit: float = 0.0) -> str:
    """Felt vignette: bright in the middle, darker toward the rail."""
    return dstep(FELT, 3.2 - r * 1.5 + lit, x, y)


def chip_stack(cv: Canvas, x: int, y: int, colors: list[str]) -> None:
    """Tiny 3/4 chip stack, bottom-left at (x, y). Each chip is 3 wide, 1 tall plus a lit top."""
    for i, c in enumerate(colors):
        yy = y - i
        cv.hline(x, yy, 3, c)
        cv.set(x + 1, yy, "ivory")  # edge stripe
    top = colors[-1]
    cv.hline(x, y - len(colors), 3, top)
    cv.set(x + 1, y - len(colors), "ivory")


def card(cv: Canvas, x: int, y: int, face: bool, pip: str = "crimson") -> None:
    """2x3 playing card seen from above."""
    if face:
        cv.rect(x, y, 2, 3, "ivory")
        cv.set(x + 1, y + 2, "bone")
        cv.set(x, y + 1, pip)
    else:
        cv.rect(x, y, 2, 3, "crimson")
        cv.set(x, y + 1, "gold")
        cv.set(x + 1, y + 2, "wine")


# ---------------------------------------------------------------- blackjack
def casino_blackjack_table():
    W, H = 48, 32
    cv = Canvas(W, H)
    cx, cy, rx, ry = 24.0, 3.0, 23.5, 20.0

    def norm(x, y):
        dx = (x + 0.5 - cx) / rx
        dy = (y + 0.5 - cy) / ry
        return math.sqrt(dx * dx + dy * dy), dx, dy

    # Polished wood apron below the curved edge (drawn first; the top covers its upper part).
    for x in range(W):
        u = (x + 0.5 - cx) / rx
        if abs(u) > 1:
            continue
        edge = cy + ry * math.sqrt(1 - u * u)
        for d in range(5):
            y = int(edge) + d
            # Face turns away from the light toward the right; the bottom falls into shade.
            i = 3.4 - (u + 1) * 1.0 - (0.9 if d >= 3 else 0)
            cv.set(x, y, dstep(POLISH, i, x, y))
        # Brass trim along the top of the apron.
        cv.set(x, int(edge), dstep(BRASS, 2.6 - (u + 1) * 0.8, x, 0))

    # Table top: felt inside, padded leather rail along the curve, wood strip on the dealer side.
    for y in range(int(cy), H):
        for x in range(W):
            r, dx, dy = norm(x, y)
            if r > 1:
                continue
            if y < cy + 2:
                cv.set(x, y, dstep(POLISH, 3.5 - (dx + 1) * 0.8, x, y))
                continue
            if r > 0.86:
                band = (r - 0.86) / 0.14
                # Rounded pad: lit crown, darker where it dips into the felt and over the edge.
                i = 2.9 - abs(band - 0.4) * 3.2 - dx * 0.5 - max(0.0, dy - 0.6) * 0.8
                cv.set(x, y, dstep(LEATHER, i, x, y))
            else:
                cv.set(x, y, felt(x, y, r, -dx * 0.3))
                # Printed insurance arc.
                if 0.5 < r < 0.535 and dy > 0.2 and bayer(x, y) < 0.75:
                    cv.set(x, y, "golddark")

    # Felt shadow just inside the rail.
    for y in range(int(cy) + 2, H):
        for x in range(W):
            r, dx, dy = norm(x, y)
            if 0.83 < r <= 0.86:
                cv.set(x, y, "pinedark")

    # Betting circles around the curve, some with chips and dealt cards.
    spots = []
    for a in (-62, -31, 0, 31, 62):
        t = math.radians(a)
        spots.append((cx + rx * 0.7 * math.sin(t), cy + ry * 0.7 * math.cos(t)))
    for sx, sy in spots:
        for y in range(int(sy) - 3, int(sy) + 3):
            for x in range(int(sx) - 4, int(sx) + 4):
                d = ((x + 0.5 - sx) / 2.6) ** 2 + ((y + 0.5 - sy) / 1.7) ** 2
                if 0.55 < d <= 1.0:
                    cv.set(x, y, "gold" if y < sy else "golddark")
    stacks = {0: ["signalred", "signalred"], 2: ["neonblue", "neonblue", "signalgreen"], 3: ["burntorange"]}
    for i, colors in stacks.items():
        sx, sy = spots[i]
        chip_stack(cv, int(sx) - 1, int(sy), colors)
    for i, pip in ((1, "raven"), (3, "crimson")):
        sx, sy = spots[i]
        card(cv, int(sx) - 2, int(sy) - 5, True, pip)
        card(cv, int(sx), int(sy) - 6, True, "raven" if pip == "crimson" else "crimson")

    # Dealer's hand: one up, one in the hole.
    card(cv, 22, 7, True, "raven")
    card(cv, 25, 7, False)

    # Chip tray set into the dealer's edge: rows of chips seen from above.
    tx, tw = 15, 18
    cv.rect(tx, 0, tw, 5, "soot")
    cv.hline(tx, 0, tw, "steel")
    for i in range(tw // 2):
        c = CHIPS[i % len(CHIPS)]
        x = tx + 1 + i * 2
        if x >= tx + tw - 1:
            break
        cv.vline(x, 1, 3, c)
        cv.set(x, 1, "ivory" if c != "coal" else "graphite")
    cv.hline(tx, 4, tw, "steeldark")
    cv.vline(tx, 0, 5, "steeldark")
    cv.vline(tx + tw - 1, 0, 5, "steeldark")

    # Card shoe on the dealer's right, discard rack on the left.
    cv.rect(36, 1, 7, 5, "wine")
    cv.hline(36, 1, 7, "maroon")
    cv.rect(37, 3, 4, 2, "void")
    cv.rect(37, 2, 3, 1, "crimson")  # card back peeking out
    cv.vline(42, 1, 5, "oxblood")
    cv.rect(6, 2, 4, 3, "crimson")
    cv.hline(6, 2, 4, "coral")
    cv.hline(6, 5, 4, "wine")
    cv.set(7, 3, "gold")

    cv.outline(None, darken=2)
    save(cv, "casino_blackjack_table", (24, 31), (2, 9, 44, 22), BLOB(1.3))


# ---------------------------------------------------------------- roulette
def casino_roulette_table():
    W, H = 56, 31
    cv = Canvas(W, H)
    x0, x1 = 1, 54          # table left/right (inclusive)
    top0, top1 = 2, 22      # top face rows (inclusive)
    apron = 6

    def rounded(x, y, xa, ya, xb, yb, rad):
        cxr = min(max(x, xa + rad), xb - rad)
        cyr = min(max(y, ya + rad), yb - rad)
        return (x - cxr) ** 2 + (y - cyr) ** 2 <= rad * rad + 0.5

    # Apron: polished wood with brass trim and studs.
    for y in range(top1 + 1, top1 + 1 + apron):
        for x in range(x0, x1 + 1):
            if not rounded(x, y, x0, top0, x1, top1 + apron, 3):
                continue
            t = (x - x0) / (x1 - x0)
            d = y - top1 - 1
            i = 4.0 - t * 1.8 - (0.9 if d >= apron - 2 else 0)
            cv.set(x, y, dstep(POLISH, i, x, y))
    for x in range(x0 + 2, x1 - 1):
        t = (x - x0) / (x1 - x0)
        cv.set(x, top1 + 1, dstep(BRASS, 2.7 - t * 1.4, x, 0))
    for x in range(x0 + 5, x1 - 3, 7):
        cv.set(x, top1 + 3, "honey")
        cv.set(x + 1, top1 + 3, "golddark")

    # Top: leather rail around felt.
    for y in range(top0, top1 + 1):
        for x in range(x0, x1 + 1):
            if not rounded(x, y, x0, top0, x1, top1, 3):
                continue
            inner = rounded(x, y, x0 + 2, top0 + 2, x1 - 2, top1 - 2, 2)
            if inner:
                cx = (x - (x0 + x1) / 2) / ((x1 - x0) / 2)
                cy = (y - (top0 + top1) / 2) / ((top1 - top0) / 2)
                cv.set(x, y, felt(x, y, math.sqrt(cx * cx * 0.8 + cy * cy * 0.9), -cx * 0.2))
            else:
                lit = (y <= top0 or x <= x0) and not (y >= top1 or x >= x1)
                outer = y in (top0, top1) or x in (x0, x1)
                i = 3.2 if lit and outer else 1.4 if outer else 2.3
                if y >= top1 or x >= x1:
                    i -= 0.8
                cv.set(x, y, dstep(LEATHER, i, x, y))

    # ---- Wheel: wooden bowl, chrome lip, pockets, cone with brass turret.
    wx, wy, wrx, wry = 14.5, 12.0, 11.0, 7.6
    # Bowl side visible below the rim.
    for x in range(int(wx - wrx), int(wx + wrx) + 2):
        u = (x + 0.5 - wx) / wrx
        if abs(u) > 1:
            continue
        e = wy + wry * math.sqrt(1 - u * u)
        for d in range(2):
            cv.set(x, int(e) + d, dstep(POLISH, 1.8 - u * 0.6 - d * 0.6, x, int(e) + d))
    for y in range(int(wy - wry) - 1, int(wy + wry) + 2):
        for x in range(int(wx - wrx) - 1, int(wx + wrx) + 2):
            dx = (x + 0.5 - wx) / wrx
            dy = (y + 0.5 - wy) / wry
            r = math.sqrt(dx * dx + dy * dy)
            if r > 1:
                continue
            ang = math.atan2(dy, dx)
            light = -(dx * 0.6 + dy * 0.8) / max(r, 0.01)  # rim facing up-left is lit
            if r > 0.86:
                c = dstep(POLISH, 4.0 + light * 1.4, x, y)
            elif r > 0.79:
                c = dstep(CHROME, 2.3 + light * 1.2, x, y)
            elif r > 0.6:
                seg = int(((ang + math.pi) / (2 * math.pi)) * 26) % 26
                if seg == 6:
                    c = "jade"
                else:
                    c = "crimson" if seg % 2 == 0 else "coal"
                    if r > 0.74 and bayer(x, y) < 0.5:
                        c = "signalred" if c == "crimson" else "graphite"
            elif r > 0.55:
                c = "golddark"
            else:
                # Cone: polished wood, brighter toward the lit side.
                c = dstep(POLISH, 4.2 - r * 2.5 - (dx + dy) * 0.9, x, y)
            cv.set(x, y, c)
    # Brass turret and cross arms.
    ix, iy = int(wx), int(wy)
    cv.hline(ix - 4, iy, 9, "golddark")
    cv.vline(ix, iy - 3, 7, "golddark")
    cv.set(ix - 4, iy, "honey"); cv.set(ix + 4, iy, "gold")
    cv.set(ix, iy - 3, "honey"); cv.set(ix, iy + 3, "gold")
    cv.rect(ix - 1, iy - 1, 2, 2, "gold")
    cv.set(ix - 1, iy - 1, "honey")
    # Ball resting in a pocket.
    cv.set(int(wx + wrx * 0.68), int(wy - wry * 0.35), "white")

    # ---- Betting layout.
    gx0, gy0 = 27, 5
    gold, goldd = "gold", "golddark"
    cv.rect(gx0 - 1, gy0 - 1, x1 - 2 - (gx0 - 1) + 1, 16, goldd)
    cv.rect(gx0, gy0, 2, 8, "jade")          # zero
    cv.set(gx0, gy0 + 3, "ivory")
    for col in range(12):
        for row in range(3):
            n = col * 3 + (3 - row)
            x = gx0 + 2 + col * 2
            y = gy0 + row * 3
            if x + 1 > x1 - 2:
                continue
            base, hi = ("crimson", "signalred") if n in REDS else ("coal", "graphite")
            cv.rect(x, y, 2, 2, base)
            cv.set(x, y, hi)
    # Gold rules between rows and around the outside bets.
    for row in range(1, 3):
        cv.hline(gx0 + 2, gy0 + row * 3 - 1, x1 - 2 - gx0 - 1, gold if row == 1 else goldd)
    yd = gy0 + 9
    for x in range(gx0, x1 - 1):
        cv.set(x, yd - 1, gold)
        cv.set(x, yd, "seagreen")
        cv.set(x, yd + 1, "emerald" if bayer(x, 0) < 0.5 else "seagreen")
        cv.set(x, yd + 2, gold)
        cv.set(x, yd + 3, "emerald")
        cv.set(x, yd + 4, "seagreen")
        cv.set(x, yd + 5, goldd)
    for k in range(1, 3):
        cv.vline(gx0 + 2 + k * 8, yd, 2, goldd)
    for k in range(1, 6):
        cv.vline(gx0 + 2 + k * 4, yd + 3, 2, goldd)
    # Red and black diamonds on the even-money row.
    for dxp, c in ((gx0 + 2 + 2 * 4 + 1, "signalred"), (gx0 + 2 + 3 * 4 + 1, "coal")):
        cv.set(dxp, yd + 3, c); cv.set(dxp + 1, yd + 3, c)
        cv.set(dxp, yd + 4, c); cv.set(dxp + 1, yd + 4, c)

    # Chips placed on the layout.
    chip_stack(cv, gx0 + 6, gy0 + 4, ["neonblue", "neonblue"])
    chip_stack(cv, gx0 + 15, gy0 + 1, ["signalred"])
    chip_stack(cv, gx0 + 2 + 2 * 4 + 1, yd + 4, ["burntorange", "burntorange", "signalgreen"])
    chip_stack(cv, gx0 + 19, yd + 1, ["signalgreen"])

    cv.outline(None, darken=2)
    save(cv, "casino_roulette_table", (28, 30), (1, 9, 54, 21), BLOB(1.3))


# ---------------------------------------------------------------- slot machine
def slot_machine():
    # Same 18x34 footprint as before so it still sits under the CASINO sign.
    W, H = 18, 34
    cv = Canvas(W, H)
    bx0, bx1 = 0, 15  # cabinet body columns (inclusive); lever lives at x 16-17

    # Cabinet body: crimson with a cylindrical sheen, chrome pillars at both edges.
    for y in range(6, H - 2):
        for x in range(bx0 + 1, bx1):
            t = (x - bx0) / (bx1 - bx0)
            cv.set(x, y, dstep(RED, 4.3 - abs(t - 0.3) * 4.2, x, y))
        cv.set(bx0, y, "steel" if y > 8 else "steelight")
        cv.set(bx1, y, "steeldark")
    # Plinth.
    cv.rect(bx0, H - 2, bx1 - bx0 + 1, 2, "soot")
    cv.hline(bx0, H - 2, bx1 - bx0 + 1, "steeldark")

    # Marquee topper with chasing bulbs and "777".
    mx0, mx1, my0, my1 = 1, 14, 0, 7
    for y in range(my0, my1 + 1):
        for x in range(mx0, mx1 + 1):
            if x in (mx0, mx1) and y in (my0, my1):
                continue
            if x in (mx0, mx1) or y in (my0, my1):
                cv.set(x, y, "lamplight" if (x + y) % 2 == 0 else "brassdark")
            else:
                ang = math.atan2(y - 9, x - 7.5)
                ray = int((ang + math.pi) / (math.pi / 10))
                cv.set(x, y, "oxblood" if ray % 2 == 0 else "wine")
    text(cv, 2, 1, "777", "signalred", shadow="void")
    cv.set(3, 1, "coral"); cv.set(7, 1, "coral"); cv.set(11, 1, "coral")

    # Reel window in a chrome bezel; three drums with symbols on the payline.
    cv.frame(2, 8, 12, 9, "chrome")
    cv.hline(2, 8, 12, "steelight")
    cv.vline(13, 9, 8, "steel")
    cv.hline(2, 16, 12, "steeldark")
    drum = ["linen", "bone", "ivory", "white", "white", "ivory", "bone"]
    for rx, rw in ((3, 3), (6, 4), (10, 3)):
        for y in range(9, 16):
            for x in range(rx, rx + rw):
                c = drum[y - 9]
                if x == rx + rw - 1:
                    c = "linen" if y in (9, 15) else "bone"
                cv.set(x, y, c)
    # Middle row: cherry, seven, bell.
    cv.set(3, 12, "signalred"); cv.set(4, 13, "crimson"); cv.set(3, 13, "crimson"); cv.set(4, 11, "leafmid")
    cv.hline(7, 11, 2, "signalred"); cv.set(8, 12, "signalred"); cv.set(7, 13, "crimson")
    cv.set(11, 11, "gold"); cv.hline(10, 12, 3, "gold"); cv.set(11, 12, "honey"); cv.hline(10, 13, 3, "brassdark")
    # Partial symbols rolling past the top and bottom rows.
    cv.set(4, 9, "violet"); cv.set(7, 9, "signalyellow"); cv.set(11, 9, "signalred")
    cv.set(3, 15, "signalyellow"); cv.set(8, 15, "violet"); cv.set(10, 15, "crimson")
    # Payline marks on the bezel.
    cv.set(2, 12, "signalred"); cv.set(13, 12, "signalred")

    # LED readout and control deck with buttons.
    cv.hline(2, 17, 12, "void")
    for x in (3, 5, 10, 12):
        cv.set(x, 17, "signalred" if x < 8 else "lamplight")
    cv.hline(1, 18, 14, "steelight")
    cv.hline(1, 19, 14, "steel")
    cv.hline(3, 18, 2, "signalred"); cv.hline(6, 18, 2, "signalyellow"); cv.hline(10, 18, 3, "neongreen")
    cv.set(10, 18, "fluorescent")

    # Belly glass: gold frame, sunburst.
    cv.rect(2, 21, 12, 5, "golddark")
    cv.hline(2, 21, 6, "gold")
    for y in range(22, 25):
        for x in range(3, 13):
            ang = math.atan2(y - 26, x - 7.5)
            ray = int((ang + math.pi) / (math.pi / 8))
            cv.set(x, y, "oxblood" if ray % 2 == 0 else "void")
    cv.set(7, 23, "lamplight"); cv.set(8, 23, "lamplight"); cv.set(7, 24, "gold"); cv.set(8, 24, "gold")

    # Coin tray.
    cv.hline(3, 27, 10, "steelight")
    cv.rect(3, 28, 10, 2, "void")
    cv.set(5, 29, "gold"); cv.set(6, 29, "golddark"); cv.set(10, 29, "honey")
    cv.hline(3, 30, 10, "steel")

    # Lever on the right side: mount, chrome arm, red ball.
    cv.rect(15, 17, 2, 4, "chrome")
    cv.set(16, 17, "steelight"); cv.vline(16, 18, 3, "steel")
    cv.vline(17, 7, 12, "chrome")
    cv.vline(16, 8, 9, "steeldark")
    cv.rect(16, 4, 2, 3, "crimson")
    cv.set(16, 4, "coral"); cv.set(17, 4, "signalred"); cv.set(17, 6, "wine")

    save(cv, "slot_machine", (9, 33), (1, 22, 16, 11), BLOB(0.8), emissive=True,
         lights=[{"offset": [0, -22], "radius": 30, "color": [1.0, 0.45, 0.5], "intensity": 0.7}])


def generate():
    OUT.clear()
    casino_blackjack_table()
    casino_roulette_table()
    slot_machine()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/casino.png")
    sheet(items, out, scale=4, cols=3, bg=(140, 110, 80))
    print("wrote", len(items), "->", out)
