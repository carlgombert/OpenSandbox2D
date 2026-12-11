"""Walter Library props: the rolling stacks, glass study rooms, reading tables, circulation desk, card catalog,
the lift that only goes up, terminals and printers on the fourth floor, and the AXO easel in the lobby.

Same rules as props_interior: light from the upper left, 3/4 view (top faces above front faces), palette names
only. Free-standing pieces are anchored at the bottom centre (feet); wall pieces at the floor line.

The compact-shelving carriages (stacks_carriage_0..8, one per Dewey class) are moved at runtime by
Scenes/WorldScene.Stacks.cs: their footprint is exactly 2 x 8 tiles and they cast no baked shadow.

Run:  python3 props_walter.py [preview.png]
"""
from __future__ import annotations

import math

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, write_prop
from shapes import box, text, text_center, text_width

OUT: list[tuple[str, Canvas]] = []

BLOB = lambda s=1.0: {"mode": "blob", "scale": s}
SIL = lambda s=0.7: {"mode": "silhouette", "scale": s}
NONE = {"mode": "none"}
OAK = RAMPS["darkwood"]                                     # soot .. woodmid
WOOD = RAMPS["wood"]
STEEL = RAMPS["metal"]
ENAMEL = ["sepia", "tan", "biscuit", "linen", "bone", "ivory"]   # library-beige steel
MARBLE = ["stucco", "putty", "linen", "bone", "ivory", "white"]
BRONZE = ["soot", "umber", "sepia", "bronze", "brass", "gold"]
BOOKS = ["burgundy", "navy", "thicket", "mustard", "oxblood", "slateblue", "sepia", "emerald", "wine", "denimmid",
         "ochre", "aubergine", "bone", "teal", "maroon", "indigo"]
DEWEY = ["000", "100", "200", "300", "400", "500", "600", "700", "800"]

T = 16
STACK_DEPTH = 8                                             # tiles, north-south
STACK_H = 30                                                # px, height of the carriage


def save(cv, pid, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


def book_row(cv: Canvas, x0: int, x1: int, y0: int, y1: int, seed: int, spine_left: bool) -> None:
    """Tops of books on a shelf seen from above: a run of coloured blocks along y, of uneven depth."""
    y = y0
    k = 0
    while y < y1:
        th = 2 + int(hash2(k, seed, 3) * 3)
        col = BOOKS[int(hash2(k, seed, 7) * len(BOOKS))]
        depth = (x1 - x0) - int(hash2(k, seed, 11) * 4)
        for yy in range(y, min(y + th, y1)):
            for i in range(depth):
                xx = x0 + i if spine_left else x1 - 1 - i
                c = col
                if yy == y:
                    c = lighter(col)
                elif yy == y + th - 1:
                    c = darker(col)
                if i == 0:
                    c = "paper" if (yy + k) % 3 else darker(col)     # page edges show at the aisle side
                cv.set(xx, yy, c)
        y += th
        k += 1


# ---------------------------------------------------------------------- the rolling stacks
def stacks_carriage(n: int) -> None:
    """One compact-shelving carriage, 2 tiles wide and 8 deep, double-sided, on rails. Seen from above with its
    south end panel facing you: Dewey class on a card, a three-spoke handwheel, an amber run light."""
    W, D, H = 2 * T, STACK_DEPTH * T, STACK_H
    cv = Canvas(W, D + H)
    # top: steel frame, the two shelf faces back to back
    for y in range(D):
        for x in range(W):
            cv.set(x, y, rstep(ENAMEL, 4.4 - (x > W // 2) * 0.6 + (bayer(x, y) - 0.5) * 0.4))
    book_row(cv, 2, W // 2 - 1, 3, D - 3, n * 31 + 1, spine_left=True)
    book_row(cv, W // 2 + 1, W - 2, 3, D - 3, n * 31 + 2, spine_left=False)
    cv.vline(W // 2 - 1, 2, D - 4, "tan"); cv.vline(W // 2, 2, D - 4, "sepia")       # the divider
    for y in range(2, D - 2, 32):                                                      # cross braces
        cv.hline(1, y, W - 2, "biscuit"); cv.hline(1, y + 1, W - 2, "tan")
    cv.hline(0, 0, W, "ivory"); cv.hline(0, 1, W, "bone")
    cv.vline(0, 0, D, "ivory"); cv.vline(W - 1, 0, D, "tan")
    cv.hline(0, D - 1, W, "white")                                                     # lit rim at the end
    # south end panel
    ey = D
    for y in range(H):
        for x in range(W):
            v = 3.0 - y / H * 0.8 + (bayer(x, y) - 0.5) * 0.35
            cv.set(x, ey + y, rstep(ENAMEL, v))
    cv.vline(0, ey, H, "bone"); cv.vline(W - 1, ey, H, "sepia")
    cv.rect(0, ey + H - 4, W, 4, "graphite"); cv.hline(0, ey + H - 4, W, "steel")      # base on the rails
    cv.set(3, ey + H - 2, "chrome"); cv.set(W - 4, ey + H - 2, "chrome")                # wheels
    # the class card
    cv.rect(3, ey + 4, 14, 9, "sepia")
    cv.rect(4, ey + 5, 12, 7, "paper")
    text(cv, 5, ey + 6, DEWEY[n], "ink")
    # handwheel
    hx, hy = 24, ey + 12
    for a in range(0, 360, 12):
        t = math.radians(a)
        cv.set(round(hx + math.cos(t) * 5), round(hy + math.sin(t) * 5), "chrome" if a < 200 else "steel")
    for a in (90, 210, 330):
        t = math.radians(a)
        for r in range(1, 5):
            cv.set(round(hx + math.cos(t) * r), round(hy + math.sin(t) * r), "steel")
    cv.set(hx, hy, "brass"); cv.set(hx + 1, hy, "brassdark")
    cv.set(hx + 5, hy + 4, "signalred")                                                 # the knob
    # run light
    cv.rect(5, ey + 17, 3, 2, "amber"); cv.set(5, ey + 17, "honey")
    cv.hline(10, ey + 18, 7, "tan")                                                     # a scrap of tape
    save(cv, f"stacks_carriage_{n}", (W // 2, D + H - 1), (0, H, W, D), NONE)


def stacks_panel() -> None:
    """The master control panel at the end of the rails: one button per aisle, a big red stop."""
    cv = Canvas(22, 34)
    box(cv, 2, 10, 18, 8, 16, ENAMEL, top_i=4.5, front_i=2.6)
    cv.rect(4, 11, 14, 6, "graphite")
    for i in range(10):
        cv.set(5 + (i % 5) * 3, 12 + (i // 5) * 3, "signalgreen" if i == 3 else "lead")
    cv.rect(15, 20, 3, 3, "signalred"); cv.set(15, 20, "coral")
    cv.rect(5, 20, 3, 2, "amber")
    cv.rect(4, 26, 14, 4, "paper"); cv.hline(5, 27, 12, "ink"); cv.hline(5, 28, 8, "ash")
    cv.vline(11, 0, 10, "steel"); cv.rect(9, 0, 5, 3, "amber"); cv.set(9, 0, "honey")    # the warning beacon
    save(cv, "stacks_panel", (11, 33), (2, 26, 18, 7), BLOB(0.7))


def warning_sign() -> None:
    """A yellow stanchion sign about the safety sweep, which does not work."""
    cv = Canvas(18, 30)
    cv.vline(8, 10, 18, "steel"); cv.vline(9, 10, 18, "steeldark")
    cv.rect(5, 27, 9, 2, "graphite")
    cv.rect(1, 1, 16, 12, "soot")
    cv.rect(2, 2, 14, 10, "signalyellow")
    for x in range(2, 16):
        if (x // 2) % 2 == 0:
            cv.set(x, 2, "soot"); cv.set(x, 11, "soot")
    cv.vline(8, 4, 4, "soot"); cv.vline(9, 4, 4, "soot"); cv.rect(8, 9, 2, 1, "soot")
    cv.hline(4, 10, 10, "ochre")
    save(cv, "walter_sign_warning", (9, 29), (6, 26, 6, 3), SIL(0.5))


# ---------------------------------------------------------------------- glass study rooms
GLASS_H = 34


def glass_wall(vent: bool = False) -> None:
    """One tile of glass partition running east-west: aluminium rails, a frosted band, a glint. The vent variant
    has a return-air grille in the bottom rail: Study Room 3 breathes into the stacks."""
    W, H = T, GLASS_H + 4
    cv = Canvas(W, H)
    for x in range(W):
        cv.set(x, 0, "steelight"); cv.set(x, 1, "steel")
        cv.set(x, H - 4, "steelight"); cv.set(x, H - 3, "steel"); cv.set(x, H - 2, "steeldark")
        cv.set(x, H - 1, "graphite")
    for y in range(18, 23):                                   # frosted band, dotted so the room shows through
        for x in range(W):
            if (x + y) % 2 == 0:
                cv.set(x, y, "frost" if y in (18, 22) else "mist")
    for k in range(4):                                       # a glint
        cv.set(5 + k, 12 - k, "white")
    if vent:
        cv.rect(2, H - 9, 12, 7, "graphite")
        for y in range(H - 8, H - 3, 2):
            cv.hline(3, y, 10, "lead")
        cv.hline(2, H - 9, 12, "steelight")
    save(cv, "glass_wall_vent" if vent else "glass_wall", (W // 2, H - 1), (0, H - 5, W, 5), NONE)


def glass_post() -> None:
    """One tile of glass partition running north-south: seen edge-on it is a thin bright line."""
    H = GLASS_H + T
    cv = Canvas(4, H)
    for y in range(H):
        cv.set(1, y, "steelight"); cv.set(2, y, "steel")
    cv.rect(0, H - 3, 4, 3, "steeldark")
    save(cv, "glass_post", (2, H - 1), (0, H - T, 4, T), NONE)


def glass_door(n: int) -> None:
    """A study-room doorway in a glass partition: the leaf stands open, the room number is on the transom."""
    W, H = 2 * T, GLASS_H + 4
    cv = Canvas(W, H)
    cv.rect(0, 0, W, 9, "steel")
    cv.hline(0, 0, W, "steelight")
    cv.rect(4, 2, W - 8, 5, "ink")
    text_center(cv, W // 2, 2, f"ROOM {n}", "ivory")
    for y in range(9, H):
        cv.set(0, y, "steelight"); cv.set(1, y, "steel")
        cv.set(W - 2, y, "steelight"); cv.set(W - 1, y, "steeldark")
    # the open leaf, edge-on against the west post, with its push bar
    for y in range(12, H - 1):
        cv.set(3, y, "frost"); cv.set(4, y, "steelight")
    cv.rect(3, 24, 4, 2, "chrome")
    save(cv, f"glass_door_{n}", (W // 2, H - 1), None, NONE)


def whiteboard() -> None:
    """Study Room 3's whiteboard: the AXO agenda. Item four is under a pink sticky note."""
    W, H = 80, 42
    cv = Canvas(W, H)
    cv.rect(0, 0, W, H - 4, "steel")
    cv.rect(1, 1, W - 2, H - 6, "white")
    cv.hline(1, 1, W - 2, "frost")
    text(cv, 4, 3, "AGENDA", "navy")
    cv.hline(4, 9, 23, "navy")
    text(cv, 4, 11, "1 PHILANTHROPY", "denimmid")
    text(cv, 4, 17, "2 FORMAL", "denimmid")
    text(cv, 4, 23, "3 SNACKS", "denimmid")
    cv.rect(10, 27, 16, 7, "neonpink"); cv.rect(10, 27, 16, 2, "pinklight"); cv.set(25, 33, "fuchsia")
    text(cv, 4, 29, "4", "crimson")
    text(cv, 56, 3, "SADIE", "crimson")
    for x in range(56, 75, 4):                                               # a row of hearts
        cv.set(x, 10, "neonpink"); cv.set(x + 2, 10, "neonpink"); cv.hline(x, 11, 3, "neonpink"); cv.set(x + 1, 12, "neonpink")
    text(cv, 48, 23, "NO BOYS", "denimmid")
    cv.hline(47, 29, 30, "denimmid")
    cv.rect(0, H - 4, W, 2, "steeldark")                                     # tray with markers
    for i, c in enumerate(("navy", "crimson", "emerald")):
        cv.rect(8 + i * 5, H - 5, 4, 1, c)
    save(cv, "walter_whiteboard", (W // 2, H + 8), None, NONE)


# ---------------------------------------------------------------------- reading room
def reading_table() -> None:
    """A long oak reading table with two green banker's lamps and open books."""
    tw, top, front = 70, 14, 8
    cv = Canvas(tw + 2, top + front + 6)
    X, Y = 1, 2
    for yy in range(top):
        for xx in range(tw):
            v = 4.6 + (0.6 if yy < 2 else 0) + (hash2(xx // 9, yy // 3, 5) - 0.5) * 0.6
            cv.set(X + xx, Y + yy, rstep(OAK, v + (bayer(xx, yy) - 0.5) * 0.5))
    for yy in range(front):
        for xx in range(tw):
            cv.set(X + xx, Y + top + yy, rstep(OAK, 2.6 - (0.8 if yy > 4 else 0)))
    cv.hline(X, Y - 1, tw, "soot")
    cv.hline(X, Y + top - 1, tw, "woodmid")
    for lx in (X + 3, X + tw - 5):
        for yy in range(front, front + 4):
            cv.set(lx, Y + top + yy, "trunkshadow"); cv.set(lx + 1, Y + top + yy, "soot")
    for (bx, by) in ((X + 8, Y + 4), (X + 44, Y + 6)):
        cv.rect(bx, by, 10, 5, "paper"); cv.vline(bx + 5, by, 5, "putty")
        cv.hline(bx + 1, by + 1, 3, "ash"); cv.hline(bx + 6, by + 2, 3, "ash")
    cv.rect(X + 60, Y + 5, 6, 4, "navy"); cv.hline(X + 60, Y + 5, 6, "indigo")         # a closed book
    for lx in (X + 26, X + 58):
        ly = Y + 3
        for dx in range(-3, 4):
            cv.set(lx + dx, ly, "emerald" if dx < 2 else "thicket")
        for dx in range(-2, 3):
            cv.set(lx + dx, ly - 1, "jade" if dx < 1 else "emerald")
            cv.set(lx + dx, ly + 1, "lamplight")
        cv.set(lx, ly + 2, "brass"); cv.set(lx, ly + 3, "brass")
        cv.set(lx - 1, ly + 4, "brassdark"); cv.set(lx + 1, ly + 4, "brassdark")
    save(cv, "walter_reading_table", (tw // 2 + 1, top + front + 5), (1, 10, tw, top + front - 6), BLOB(1.5))


def frieze() -> None:
    """Gilded frieze along the top of the Reading Room's back wall."""
    W = 20 * T
    cv = Canvas(W, 8)
    cv.rect(0, 0, W, 8, "burgundy")
    cv.hline(0, 0, W, "golddark"); cv.hline(0, 7, W, "golddark")
    for x in range(4, W - 4, 8):
        cv.set(x, 3, "golddark"); cv.set(x + 1, 4, "golddark")
    msg = "READING ROOM - SILENCE"
    w = text_width(msg) + 8
    cv.rect(W // 2 - w // 2, 1, w, 6, "burgundy")
    text_center(cv, W // 2, 1, msg, "gold")
    save(cv, "walter_frieze", (W // 2, 48), None, NONE)


# ---------------------------------------------------------------------- lobby
def circ_desk() -> None:
    """The circulation desk: a long raised oak counter, a date stamp, returns, a green lamp, a brass bell."""
    W, H = 112, 42
    cv = Canvas(W, H)
    box(cv, 2, 14, W - 4, 10, 16, OAK, top_i=5.2, front_i=2.4)
    for x0 in range(8, W - 12, 20):                                     # raised panels on the front
        cv.frame(x0, 27, 16, 10, "sepia"); cv.hline(x0 + 1, 28, 14, "woodmid")
    cv.rect(W // 2 - 24, 28, 48, 7, "sepia")
    cv.rect(W // 2 - 23, 29, 46, 5, "brass")
    text_center(cv, W // 2, 29, "CIRCULATION", "soot")
    cv.rect(0, H - 2, W, 2, "soot")
    # on the counter
    for i, c in enumerate(("burgundy", "navy", "thicket", "mustard", "wine")):        # a stack of returns
        cv.rect(10, 15 + 0 - i * 2 + 6, 14, 2, c); cv.hline(10, 15 - i * 2 + 6, 14, lighter(c))
    cv.rect(34, 15, 8, 5, "soot"); cv.rect(35, 13, 6, 3, "graphite"); cv.set(37, 12, "chrome")   # date stamp
    cv.rect(46, 16, 14, 6, "paper"); cv.hline(47, 18, 10, "ash")                        # card tray
    lx, ly = 76, 13                                                                     # banker's lamp
    for dx in range(-4, 5):
        cv.set(lx + dx, ly, "emerald" if dx < 2 else "thicket")
    for dx in range(-3, 4):
        cv.set(lx + dx, ly - 1, "jade"); cv.set(lx + dx, ly + 1, "lamplight")
    cv.vline(lx, ly + 2, 4, "brass")
    cv.rect(94, 17, 5, 3, "brass"); cv.set(96, 16, "gold"); cv.hline(93, 20, 7, "brassdark")   # bell
    save(cv, "walter_circ_desk", (W // 2, H - 1), (2, H - 16, W - 4, 15), BLOB(1.6))


def card_catalog() -> None:
    """Oak card catalog: a wall of tiny drawers, each with a brass pull and a paper label."""
    W, H = 32, 38
    cv = Canvas(W, H)
    box(cv, 1, 2, W - 2, 6, 28, OAK, top_i=5, front_i=3.2)
    for r in range(6):
        for c in range(4):
            x, y = 3 + c * 7, 9 + r * 4
            cv.rect(x, y, 6, 3, "barkmid"); cv.hline(x, y, 6, "woodmid")
            cv.set(x + 1, y + 1, "paper"); cv.set(x + 2, y + 1, "paper")
            cv.set(x + 4, y + 1, "brass")
    cv.rect(2, H - 3, W - 4, 3, "soot")
    cv.set(3 + 2 * 7 + 1, 9 + 3 * 4 + 1, "ink")                         # one drawer stands open a little
    save(cv, "walter_card_catalog", (W // 2, H - 1), (2, H - 10, W - 4, 9), BLOB(1.0))


def security_gate() -> None:
    """Library security pedestal: beige, a red light, beeps at the innocent."""
    cv = Canvas(8, 30)
    for y in range(2, 28):
        for x in range(1, 7):
            cv.set(x, y, rstep(ENAMEL, 4 - (x > 4) * 1.4 + (bayer(x, y) - 0.5) * 0.3))
    cv.hline(1, 1, 6, "ivory"); cv.vline(1, 2, 26, "white")
    cv.rect(3, 6, 2, 2, "signalred")
    cv.rect(0, 28, 8, 2, "graphite")
    save(cv, "walter_security_gate", (4, 29), (1, 25, 6, 4), SIL(0.5))


def easel_axo() -> None:
    """AXO's easel in the lobby: navy board, gold letters, FINALS STUDY HOURS, ROOM 3, members only."""
    W, H = 32, 44
    cv = Canvas(W, H)
    cv.line(7, 40, 12, 6, "bark"); cv.line(24, 40, 19, 6, "bark"); cv.line(16, 40, 16, 4, "barkmid")
    cv.rect(2, 4, 28, 28, "navy")
    cv.frame(2, 4, 28, 28, "golddark")
    text_center(cv, 16, 6, "AXO", "gold", scale=2)
    cv.hline(5, 17, 22, "golddark")
    text_center(cv, 16, 19, "FINALS", "ivory")
    text_center(cv, 16, 25, "ROOM 3", "pinklight")
    cv.rect(4, 32, 24, 2, "woodmid")                                    # the ledge
    for x in range(5, 27, 3):                                           # bunting
        cv.set(x, 3, "neonpink"); cv.set(x + 1, 2, "ivory")
    save(cv, "walter_easel_axo", (16, H - 1), (10, H - 5, 12, 4), SIL(0.6))


def rotunda_inlay() -> None:
    """A marble compass rose let into the lobby floor (flat)."""
    W, H = 96, 64
    cv = Canvas(W, H)
    cx, cy = W / 2, H / 2
    for y in range(H):
        for x in range(W):
            dx, dy = (x + 0.5 - cx) / (W / 2), (y + 0.5 - cy) / (H / 2)
            d = dx * dx + dy * dy
            if d > 1:
                continue
            if d > 0.86:
                c = "burgundy" if d < 0.93 else "golddark"
            else:
                r = math.sqrt(d)
                a = math.degrees(math.atan2(dy, dx)) % 360
                k = round(a / 45) % 8
                off = (a - k * 45 + 180) % 360 - 180                     # signed degrees from the point's axis
                length = 0.8 if k % 2 == 0 else 0.5
                c = rstep(MARBLE, 3.4 + (bayer(x, y) - 0.5) * 0.5)
                if abs(r - 0.56) < 0.025:
                    c = "brass"
                if r < length * (1 - abs(off) / 30) and r > 0.0:
                    if k % 2 == 0:
                        c = "ivory" if off < 0 else "sepia"
                    else:
                        c = "linen" if off < 0 else "tan"
                if r < 0.07:
                    c = "burgundy"
            cv.set(x, y, c)
    save(cv, "walter_rotunda_inlay", (W // 2, H - 1), None, NONE)


def portrait_walter() -> None:
    """Walter, in oils: bald, a vast moustache, a burgundy coat. Nobody downstairs knows who he was."""
    W, H = 26, 32
    cv = Canvas(W, H)
    cv.rect(0, 0, W, H, "golddark"); cv.frame(1, 1, W - 2, H - 2, "gold"); cv.frame(0, 0, W, H, "brassdark")
    cv.rect(3, 3, W - 6, H - 6, "peat")
    cv.dither(3, 3, W - 6, H - 6, "peat", "umber", 0.25)
    cv.rect(7, 20, 12, 9, "burgundy"); cv.rect(11, 21, 4, 8, "ivory"); cv.set(13, 22, "maroon")
    cv.ellipse(13, 13, 5, 6, "skin"); cv.rect(9, 9, 8, 2, "skinpale")
    cv.hline(10, 16, 7, "hairgrey"); cv.hline(9, 17, 9, "hairgrey"); cv.set(8, 17, "hairwhite"); cv.set(18, 17, "hairwhite")
    cv.set(11, 13, "ink"); cv.set(15, 13, "ink")
    cv.rect(8, 28, 10, 2, "golddark"); text_center(cv, 13, 26, "", "gold")
    save(cv, "walter_portrait", (W // 2, H + 12), None, NONE)


def window_arch() -> None:
    """A tall arched window for the inside of the back wall."""
    W, H = 22, 40
    cv = Canvas(W, H)
    g = RAMPS["glass"]
    for y in range(H):
        for x in range(W):
            dx = (x + 0.5 - W / 2) / (W / 2)
            top = 10 * (1 - math.sqrt(max(0, 1 - dx * dx)))
            if y < top:
                continue
            if x in (0, W - 1) or y >= H - 2 or y < top + 1:
                cv.set(x, y, "bone")
                continue
            v = 5.2 - y / H * 2.4 + (1.4 if (x + y) % 9 in (2, 3) else 0)
            cv.set(x, y, rstep(g, v + (bayer(x, y) - 0.5) * 0.6))
    cv.vline(W // 2, 6, H - 8, "bone")
    for y in (16, 27):
        cv.hline(1, y, W - 2, "bone")
    cv.hline(0, H - 1, W, "ivory")
    save(cv, "walter_window_arch", (W // 2, H + 4), None, NONE)


def stairs_up() -> None:
    """A marble archway with stairs rising inside, a bronze plaque: UP."""
    W, H = 32, 46
    cv = Canvas(W, H)
    for y in range(H):
        for x in range(W):
            cv.set(x, y, rstep(MARBLE, 3.2 + (bayer(x, y) - 0.5) * 0.4 - (x > W - 4) * 1.2))
    ox, ow, oy = 5, 22, 12
    for y in range(oy, H):
        for x in range(ox, ox + ow):
            dx = (x + 0.5 - (ox + ow / 2)) / (ow / 2)
            if y < oy + 6 * (1 - math.sqrt(max(0, 1 - dx * dx))):
                continue
            step = (H - 1 - y) // 4
            inset = step // 2
            if x < ox + inset or x >= ox + ow - inset:
                cv.set(x, y, "umber")
                continue
            riser = (H - 1 - y) % 4 == 3
            cv.set(x, y, rstep(["soot", "umber", "sepia", "tan", "putty", "linen"], 4.6 - step * 0.35 - riser * 1.4))
    cv.vline(ox + 2, oy + 6, H - oy - 6, "brass")                              # handrail
    cv.rect(10, 2, 12, 7, "bronze"); cv.frame(10, 2, 12, 7, "brassdark")
    text_center(cv, 16, 3, "UP", "gold")
    save(cv, "walter_stairs_up", (W // 2, H), None, NONE)


def stairs_basement() -> None:
    """The closed stacks: a stair down behind an iron gate, chained, STAFF ONLY."""
    W, H = 32, 46
    cv = Canvas(W, H)
    for y in range(H):
        for x in range(W):
            cv.set(x, y, rstep(MARBLE, 2.8 + (bayer(x, y) - 0.5) * 0.4))
    cv.rect(5, 10, 22, H - 10, "void")
    for y in range(H - 12, H):
        cv.hline(6, y, 20, "soot" if (y // 3) % 2 else "coal")
    for x in range(6, 27, 3):                                                  # the gate
        cv.vline(x, 10, H - 10, "irondark")
    cv.hline(5, 12, 22, "iron"); cv.hline(5, 30, 22, "iron")
    for x in range(6, 26):
        cv.set(x, 22 + int(3 * math.sin((x - 6) / 20 * math.pi)), "steel")     # the chain
    cv.rect(14, 24, 4, 4, "brass")                                             # padlock
    cv.rect(5, 1, 22, 7, "signalred"); cv.frame(5, 1, 22, 7, "maroon"); text_center(cv, 16, 2, "STAFF", "white")
    save(cv, "walter_stairs_basement", (W // 2, H), None, NONE)


def lift() -> None:
    """Art-deco bronze lift doors. The dial has one arrow and it points up."""
    W, H = 40, 46
    cv = Canvas(W, H)
    cv.rect(0, 0, W, H, "sepia")
    for y in range(4, 12):                                                     # sunburst fan
        for x in range(4, W - 4):
            a = math.atan2(12 - y, x - W / 2)
            cv.set(x, y, "brass" if int(a * 8) % 2 else "bronze")
    cv.ellipse(W / 2, 8, 5, 4, "ivory")
    cv.vline(20, 6, 5, "crimson"); cv.hline(19, 7, 3, "crimson"); cv.hline(18, 8, 5, "crimson")   # the arrow: up
    for x in range(4, W - 4):
        for y in range(13, H):
            cv.set(x, y, rstep(BRONZE, 3.4 + (x % 6 == 0) * 0.8 - (x > W // 2) * 0.5 + (bayer(x, y) - 0.5) * 0.4))
    cv.vline(W // 2, 13, H - 13, "soot")
    for y in range(17, H - 4, 8):                                              # chevrons
        for k in range(4):
            cv.set(W // 2 - 4 - k, y + k, "gold"); cv.set(W // 2 + 4 + k, y + k, "gold")
    cv.rect(W - 3, 24, 2, 4, "brass"); cv.set(W - 3, 25, "lamplight")          # the call button (one)
    cv.rect(11, 0, 18, 4, "soot")
    save(cv, "walter_lift", (W // 2, H), None, NONE)


def guest_book() -> None:
    cv = Canvas(18, 28)
    box(cv, 3, 6, 12, 6, 16, OAK, top_i=5, front_i=2.6)
    cv.rect(4, 3, 10, 6, "paper"); cv.vline(9, 3, 6, "putty"); cv.hline(5, 5, 3, "ash"); cv.hline(10, 6, 3, "ash")
    cv.set(13, 2, "ink"); cv.set(14, 1, "ink")                                 # the pen on its chain
    cv.rect(2, 26, 14, 2, "soot")
    save(cv, "walter_guest_book", (9, 27), (4, 22, 10, 5), BLOB(0.5))


def globe() -> None:
    cv = Canvas(20, 30)
    cv.ellipse(10, 10, 7, 7, lambda x, y, dx, dy: ("leafmid" if hash2(x // 3, y // 2, 4) > 0.62 else "denimmid")
               if dx < 0.4 else ("leafdeep" if hash2(x // 3, y // 2, 4) > 0.62 else "navy"))
    for a in range(-80, 260, 8):
        t = math.radians(a)
        cv.set(round(10 + math.cos(t) * 8.5), round(10 + math.sin(t) * 8.5), "brass")
    cv.vline(10, 18, 8, "barkmid"); cv.line(4, 28, 10, 24, "bark"); cv.line(16, 28, 10, 24, "bark")
    save(cv, "walter_globe", (10, 29), (5, 25, 10, 4), SIL(0.6))


def book_cart() -> None:
    cv = Canvas(28, 28)
    box(cv, 2, 4, 24, 4, 4, OAK, top_i=4.5, front_i=2.5)
    box(cv, 2, 14, 24, 4, 4, OAK, top_i=4.5, front_i=2.5)
    for shelf, y in ((0, 4), (1, 14)):
        x = 3
        k = 0
        while x < 25:
            w = 2 + int(hash2(k, shelf, 9) * 2)
            h = 5 + int(hash2(k, shelf, 5) * 4)
            c = BOOKS[int(hash2(k, shelf, 2) * len(BOOKS))]
            cv.rect(x, y - h + 1, w, h, c); cv.vline(x, y - h + 1, h, lighter(c))
            x += w
            k += 1
    cv.vline(3, 8, 16, "barkmid"); cv.vline(24, 8, 16, "bark")
    for x in (4, 23):
        cv.rect(x, 25, 2, 2, "rubber")
    save(cv, "walter_book_cart", (14, 27), (3, 20, 22, 7), BLOB(0.7))


def carrel() -> None:
    """A study carrel: desk, three tall panels, a lamp, somebody's highlighters."""
    W, H = 32, 38
    cv = Canvas(W, H)
    box(cv, 1, 2, W - 2, 4, 18, OAK, top_i=4.8, front_i=3.0)                   # back panel
    box(cv, 1, 22, W - 2, 6, 8, OAK, top_i=5.2, front_i=2.4)                    # desk
    cv.rect(1, 6, 2, 22, "bark"); cv.rect(W - 3, 6, 2, 22, "sepia")             # side panels
    cv.hline(10, 23, 4, "neonpink"); cv.hline(15, 24, 4, "signalyellow")
    cv.rect(19, 22, 8, 4, "paper")
    cv.vline(6, 16, 7, "brass"); cv.hline(4, 16, 5, "emerald")
    cv.rect(1, H - 2, W - 2, 2, "soot")
    save(cv, "walter_carrel", (W // 2, H - 1), (1, H - 12, W - 2, 11), BLOB(1.0))


def fountain() -> None:
    """A steel drinking fountain. The water runs the colour of weak tea."""
    cv = Canvas(16, 24)
    box(cv, 2, 6, 12, 4, 8, STEEL, top_i=6, front_i=4)
    cv.rect(5, 7, 6, 2, "sepia"); cv.set(8, 5, "chrome"); cv.set(8, 4, "caramel")
    cv.rect(6, 18, 4, 6, "steel")
    save(cv, "walter_fountain", (8, 23), None, NONE)


# ---------------------------------------------------------------------- fourth floor
def terminal() -> None:
    """A beige catalog terminal on a desk: green text, a blinking cursor, a keyboard on a cable."""
    W, H = 32, 36
    cv = Canvas(W, H)
    box(cv, 1, 20, W - 2, 6, 8, ENAMEL, top_i=4.4, front_i=2.4)                 # the desk
    cv.vline(3, 34, 2, "graphite"); cv.vline(W - 4, 34, 2, "graphite")
    box(cv, 7, 2, 18, 4, 16, ENAMEL, top_i=4.8, front_i=3.4)                    # the monitor
    cv.rect(9, 7, 14, 10, "void")
    for i, w in enumerate((10, 7, 11, 5)):
        cv.hline(10, 8 + i * 2, w, "signalgreen" if i else "neongreen")
    cv.set(16, 15, "neongreen")
    cv.rect(8, 21, 16, 3, "bone"); cv.hline(9, 22, 14, "putty")                 # keyboard
    save(cv, "walter_terminal", (W // 2, H - 1), (1, 24, W - 2, 11), BLOB(1.0))


def printer() -> None:
    """A dot-matrix printer on a stand, a river of green-bar paper going over the edge."""
    W, H = 30, 30
    cv = Canvas(W, H)
    box(cv, 2, 12, 26, 4, 8, STEEL, top_i=5, front_i=3)
    box(cv, 5, 6, 20, 5, 5, ENAMEL, top_i=4.6, front_i=3)
    cv.rect(7, 2, 16, 5, "paper"); cv.hline(7, 3, 16, "mint"); cv.hline(7, 5, 16, "mint")
    for y in range(17, 29):
        cv.hline(8, y, 14, "paper" if y % 2 else "mint")
    cv.vline(7, 17, 12, "ash"); cv.vline(22, 17, 12, "ash")
    save(cv, "walter_printer", (W // 2, H - 1), (2, 18, 26, 11), BLOB(0.9))


def microfilm() -> None:
    """A grey microfilm reader with a page of a 1974 newspaper on its screen."""
    W, H = 30, 42
    cv = Canvas(W, H)
    box(cv, 1, 26, W - 2, 6, 8, OAK, top_i=4.8, front_i=2.4)
    box(cv, 5, 2, 20, 4, 20, STEEL, top_i=5.5, front_i=3.6)
    cv.rect(7, 7, 16, 13, "smog")
    for y in range(8, 19, 2):
        cv.hline(8, y, 6, "ash"); cv.hline(15, y, 7, "ash")
    cv.rect(8, 8, 14, 2, "graphite")
    cv.rect(10, 24, 10, 2, "graphite"); cv.set(12, 23, "chrome"); cv.set(17, 23, "chrome")
    save(cv, "walter_microfilm", (W // 2, H - 1), (1, 30, W - 2, 11), BLOB(1.0))


def tube_station() -> None:
    """Pneumatic tube station: brass pipes into the ceiling and a wire basket for the carriers."""
    W, H = 20, 46
    cv = Canvas(W, H)
    for x0 in (5, 12):
        cv.rect(x0, 0, 3, 30, "brass"); cv.vline(x0, 0, 30, "gold"); cv.vline(x0 + 2, 0, 30, "brassdark")
        cv.rect(x0 - 1, 28, 5, 4, "bronze")
    cv.rect(3, 32, 14, 8, "steeldark"); cv.frame(3, 32, 14, 8, "steel")
    cv.rect(6, 35, 6, 3, "amber"); cv.rect(7, 34, 5, 2, "ochre")                # a carrier waiting
    cv.rect(2, 4, 16, 5, "paper"); text_center(cv, 10, 4, "TUBE", "ink")
    save(cv, "walter_tube_station", (W // 2, H + 2), None, NONE)


def book_lift() -> None:
    """The book lift: a dumbwaiter hatch in the wall with a little brass plate."""
    W, H = 28, 30
    cv = Canvas(W, H)
    cv.rect(0, 0, W, H, "sepia")
    cv.rect(2, 6, W - 4, H - 8, "bark")
    cv.rect(3, 7, W - 6, H - 10, "barkmid")
    for y in range(9, H - 4, 3):
        cv.hline(4, y, W - 8, "woodmid")
    cv.rect(W // 2 - 2, H - 7, 4, 2, "brass")
    cv.rect(4, 0, W - 8, 5, "brass"); text_center(cv, W // 2, 0, "BOOKS", "soot")
    save(cv, "walter_book_lift", (W // 2, H + 12), None, NONE)


def plaque() -> None:
    """A small bronze wall plaque (readable)."""
    cv = Canvas(12, 9)
    cv.rect(0, 0, 12, 9, "bronze"); cv.frame(0, 0, 12, 9, "brassdark")
    for y in (2, 4, 6):
        cv.hline(2, y, 8, "gold")
    save(cv, "walter_plaque", (6, 9 + 20), None, NONE)


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    for n in range(len(DEWEY)):
        stacks_carriage(n)
    stacks_panel(); warning_sign()
    glass_wall(); glass_wall(vent=True); glass_post()
    for n in (1, 2, 3, 4):
        glass_door(n)
    whiteboard(); reading_table(); frieze()
    circ_desk(); card_catalog(); security_gate(); easel_axo(); rotunda_inlay(); portrait_walter(); window_arch()
    stairs_up(); stairs_basement(); lift(); guest_book(); globe(); book_cart(); carrel(); fountain()
    terminal(); printer(); microfilm(); tube_station(); book_lift(); plaque()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/walter_props.png")
    sheet(items, out, scale=3, cols=8, bg=(110, 104, 96))
    print("wrote", len(items), "->", out)
