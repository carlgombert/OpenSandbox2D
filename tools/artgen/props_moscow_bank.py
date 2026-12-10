"""Moscow interiors, part 2: the State Bank's back rooms and vault (built for the heist), the
Registry's numbered windows, the hotel lobby, plus Dolgov's parking lot and the job board.

Run:  python3 props_moscow_bank.py [preview.png]
"""
from __future__ import annotations

import math
import random

from moscow_parts import GOLD
from pix import Canvas, RAMPS, bayer, hash2, lighter, rstep, write_prop
from shapes import box, text, text_center, text_width

OUT: list[tuple[str, Canvas]] = []
SIL = lambda scale=1.0: {"mode": "silhouette", "scale": scale}
BLOB = lambda scale=1.0: {"mode": "blob", "scale": scale}
NONE = {"mode": "none"}
STEEL = ["void", "soot", "graphite", "irondark", "lead", "steel", "chrome", "white"]
CASH = ["thicket", "pinedark", "mossdark", "sage", "lichen", "mint"]


def save(cv: Canvas, pid: str, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


def brick_of_cash(cv: Canvas, x: int, y: int, w: int = 6, h: int = 3) -> None:
    """A banded stack of notes, seen from the front-top."""
    for yy in range(h):
        for xx in range(w):
            cv.set(x + xx, y + yy, rstep(CASH, 3.6 - yy * 0.7 + (xx == 0) * 0.6))
    cv.vline(x + w // 2, y, h, "ivory")


# ======================================================================== bank: security
def security_arch() -> None:
    """Walk-through metal detector: two grey posts and a header with a red/green lamp."""
    cv = Canvas(28, 46)
    for x0 in (1, 23):
        for y in range(8, 45):
            for x in range(x0, x0 + 4):
                cv.set(x, y, rstep(["graphite", "gunsmoke", "stone", "fog", "silver"], 3.2 - (x - x0) * 0.5))
        cv.vline(x0 + 1, 10, 33, "coolgrey")
    for y in range(2, 9):
        for x in range(1, 27):
            cv.set(x, y, rstep(["graphite", "gunsmoke", "stone", "fog"], 3.0 - (y - 2) * 0.3))
    cv.hline(1, 2, 26, "silver")
    cv.rect(11, 4, 6, 3, "soot")
    cv.set(12, 5, "signalgreen"); cv.set(15, 5, "oxblood")
    cv.hline(0, 45, 28, "soot")
    save(cv, "security_arch", (14, 45), None, NONE, emissive=True, emissiveHours=[0, 24])


def guard_desk() -> None:
    """Security desk: a CRT, a logbook, a phone and a ring of keys."""
    cv = Canvas(40, 34)
    box(cv, 1, 14, 38, 5, 14, RAMPS["darkwood"], top_i=6, front_i=3.5)
    cv.rect(4, 4, 14, 11, "graphite")                                # monitor
    cv.rect(5, 5, 12, 8, "abyss")
    for y in range(6, 12):
        cv.hline(6, y, 10, "jade" if y % 2 else "thicket")
    cv.rect(9, 15, 4, 2, "graphite")
    cv.rect(22, 15, 10, 4, "ivory")                                  # logbook
    cv.vline(27, 15, 4, "bone")
    cv.rect(33, 14, 4, 3, "crimson")                                 # phone
    cv.set(34, 13, "crimson"); cv.set(36, 13, "crimson")
    cv.set(20, 17, "gold"); cv.set(21, 18, "gold")                   # keys
    cv.outline("trunkshadow")
    save(cv, "guard_desk", (20, 33), (1, 18, 38, 15), BLOB(0.8))


def monitor_wall() -> None:
    """Security room wall: nine CCTV screens showing grey rooms and one empty corridor."""
    cv = Canvas(72, 40)
    cv.rect(0, 0, 72, 40, "soot")
    cv.frame(0, 0, 72, 40, "graphite")
    rng = random.Random(14)
    for r in range(3):
        for c in range(3):
            x, y = 3 + c * 23, 3 + r * 12
            cv.rect(x, y, 21, 10, "graphite")
            for yy in range(y + 1, y + 9):
                for xx in range(x + 1, x + 20):
                    v = 2.2 + hash2(xx, yy, r * 3 + c) * 0.8 + ((yy % 2) == 0) * 0.4
                    cv.set(xx, yy, rstep(["abyss", "harbor", "slateblue", "storm", "periwinkle"], v))
            cv.hline(x + 2, y + 7, 16, "storm")                    # a floor line
            if rng.random() < 0.6:                                   # a figure
                fx = x + 4 + rng.randrange(12)
                cv.vline(fx, y + 3, 4, "ink"); cv.set(fx, y + 2, "ink")
            text(cv, x + 1, y + 1, str(r * 3 + c + 1), "mint")
    save(cv, "monitor_wall", (36, 46), None, NONE, emissive=True, emissiveHours=[0, 24])


def alarm_panel() -> None:
    cv = Canvas(22, 28)
    cv.rect(0, 0, 22, 26, "bone")
    cv.frame(0, 0, 22, 26, "stone")
    cv.rect(3, 3, 16, 6, "soot")
    text(cv, 4, 4, "ARM", "signalred")
    for i in range(9):
        x, y = 4 + (i % 3) * 5, 11 + (i // 3) * 4
        cv.rect(x, y, 3, 2, "fog")
    cv.set(18, 11, "signalred"); cv.set(18, 14, "signalgreen")
    save(cv, "alarm_panel", (11, 40), None, NONE, emissive=True, emissiveHours=[0, 24])


def cctv() -> None:
    cv = Canvas(16, 12)
    cv.rect(0, 1, 3, 4, "fog")
    cv.line(2, 3, 6, 4, "stone")
    cv.rect(5, 2, 10, 5, "bone")
    cv.hline(5, 2, 10, "white")
    cv.rect(13, 3, 2, 3, "abyss")
    cv.set(6, 3, "signalred")
    cv.outline("graphite")
    save(cv, "cctv", (8, 44), None, NONE, emissive=True, emissiveHours=[0, 24])


# ======================================================================== bank: the vault
def vault_door_big() -> None:
    """The main vault door, set in a steel frame across a doorway; solid until opened."""
    W, H = 72, 66
    cv = Canvas(W, H)
    cv.rect(2, 4, 68, 60, "graphite")                               # frame in the wall
    for y in range(4, 64):
        for x in range(2, 70):
            if x < 6 or x > 65 or y < 8:
                cv.set(x, y, rstep(STEEL, 3.4 - (y - 4) * 0.02 + (x < 6) * 0.6))
    cx, cy, r = 36, 34, 27
    cv.ellipse(cx, cy, r + 2, r + 2, "void")
    cv.ellipse(cx, cy, r, r, lambda x, y, dx, dy: rstep(STEEL, 5.4 - dx * 1.6 - dy * 1.6))
    cv.ellipse(cx, cy, r - 5, r - 5, lambda x, y, dx, dy: rstep(STEEL, 4.0 - dx * 1.2 - dy * 1.2))
    for a in range(0, 360, 20):                                      # locking bolts
        x = int(cx + math.cos(math.radians(a)) * (r - 2.5))
        y = int(cy + math.sin(math.radians(a)) * (r - 2.5))
        cv.set(x, y, "chrome"); cv.set(x + 1, y + 1, "soot")
    cv.ellipse(cx, cy, 9, 9, "soot")
    for a in range(0, 360, 45):                                      # handwheel
        cv.line(cx, cy, int(cx + math.cos(math.radians(a)) * 10), int(cy + math.sin(math.radians(a)) * 10), "chrome")
    cv.ellipse(cx, cy, 3, 3, "gold")
    cv.rect(cx + 14, cy - 4, 6, 8, "soot")                           # time-lock dial
    cv.rect(cx + 15, cy - 3, 4, 6, "lamplight")
    for y in range(18, 52):                                          # hinge
        cv.set(66, y, "steel"); cv.set(67, y, "soot")
    cv.hline(2, 64, 68, "void")
    save(cv, "vault_door_big", (36, 65), (6, 52, 60, 13), NONE)


def vault_gate() -> None:
    """Day gate: steel bars across the vault antechamber's doorway."""
    cv = Canvas(52, 44)
    cv.rect(0, 0, 52, 3, "graphite")
    cv.rect(0, 41, 52, 3, "graphite")
    for x in range(2, 51, 5):
        for y in range(3, 41):
            cv.set(x, y, "chrome" if x % 10 == 2 else "steel")
            cv.set(x + 1, y, "irondark")
    for y in (12, 28):
        cv.hline(0, y, 52, "steel")
        cv.hline(0, y + 1, 52, "soot")
    cv.rect(22, 18, 8, 8, "soot")                                    # lock box
    cv.rect(24, 20, 4, 4, "brass")
    cv.set(25, 22, "void")
    save(cv, "vault_gate", (26, 43), (0, 38, 52, 6), NONE)


def cash_cage() -> None:
    """Wire-mesh cage with shelves of banded notes."""
    cv = Canvas(44, 46)
    for y in range(4, 44):
        for x in range(1, 43):
            if x in (1, 42) or y in (4, 43):
                cv.set(x, y, "steel")
            elif (x + y) % 4 == 0 or (x - y) % 4 == 0:
                cv.set(x, y, "lead")
    for sy in (14, 26, 38):                                          # shelves with cash bricks
        cv.hline(2, sy, 40, "chrome")
        for bx in range(4, 38, 7):
            brick_of_cash(cv, bx, sy - 4, 6, 4)
            if hash2(bx, sy, 3) < 0.5:
                brick_of_cash(cv, bx, sy - 7, 6, 3)
    for y in range(1, 4):                                            # cage top seen from above
        cv.hline(1, y, 42, "irondark" if y == 1 else "graphite")
    cv.rect(18, 24, 8, 6, "soot")
    cv.rect(20, 26, 4, 2, "brass")
    save(cv, "cash_cage", (22, 45), (1, 34, 42, 11), SIL(0.8))


def money_pallet() -> None:
    """Shrink-wrapped pallet of notes."""
    cv = Canvas(36, 30)
    box(cv, 2, 24, 32, 2, 4, RAMPS["wood"], top_i=4, front_i=2.5)    # pallet
    for row in range(4):
        for col in range(5):
            brick_of_cash(cv, 3 + col * 6, 20 - row * 4, 6, 4)
    for y in range(4, 24):                                           # cling-film sheen
        cv.set(3 + (y % 7), y, "mint")
    cv.outline("pinedark")
    save(cv, "money_pallet", (18, 29), (2, 16, 32, 13), SIL(0.8))


def gold_trolley() -> None:
    cv = Canvas(32, 26)
    box(cv, 2, 10, 28, 4, 6, STEEL[1:], top_i=5, front_i=3)
    for row in range(3):
        for col in range(4 - row):
            x, y = 5 + col * 6 + row * 3, 9 - row * 3
            for yy in range(3):
                for xx in range(5):
                    cv.set(x + xx, y + yy, rstep(GOLD, 4.2 - yy * 0.8 + (xx == 0)))
    for wx in (5, 26):
        cv.ellipse(wx, 22, 2.5, 2.5, "tire")
    cv.outline("soot")
    save(cv, "gold_trolley", (16, 25), (2, 14, 28, 10), SIL(0.8))


def counting_table() -> None:
    """Counting-room table: a note counter, rubber bands, stacks waiting to be strapped."""
    cv = Canvas(44, 30)
    box(cv, 1, 12, 42, 6, 10, ["soot", "graphite", "gunsmoke", "stone", "coolgrey", "fog", "silver"], top_i=5, front_i=3)
    cv.rect(14, 6, 14, 9, "bone")                                    # counting machine
    cv.rect(15, 7, 12, 3, "graphite")
    text(cv, 16, 7, "100", "signalred")
    cv.rect(18, 11, 6, 3, "soot")
    brick_of_cash(cv, 17, 4, 8, 3)
    for bx, by in ((3, 12), (7, 11), (30, 12), (35, 13)):
        brick_of_cash(cv, bx, by, 6, 3)
    cv.set(31, 16, "honey"); cv.set(32, 16, "honey")
    cv.outline("soot")
    save(cv, "counting_table", (22, 29), (1, 17, 42, 12), BLOB(0.8))


def cash_cart() -> None:
    cv = Canvas(26, 28)
    box(cv, 2, 14, 22, 3, 8, STEEL[1:], top_i=5, front_i=3)
    for (x, y) in ((4, 6), (12, 4), (16, 8)):                        # canvas money bags
        cv.ellipse(x + 3, y + 4, 4, 4.5, lambda xx, yy, dx, dy: rstep(["sepia", "khaki", "canvas", "sand"], 2.8 - dx - dy))
        cv.hline(x + 1, y, 5, "bark")
        cv.set(x + 3, y + 4, "signalred")
    for wx in (5, 21):
        cv.ellipse(wx, 25, 2, 2, "tire")
    cv.outline("soot")
    save(cv, "cash_cart", (13, 27), (2, 17, 22, 9), SIL(0.8))


def deposit_boxes() -> None:
    """A wall of numbered safe-deposit boxes (wall prop)."""
    cv = Canvas(64, 44)
    cv.rect(0, 0, 64, 44, "graphite")
    n = 100
    for r in range(5):
        for c in range(6):
            x, y = 2 + c * 10, 2 + r * 8
            for yy in range(y, y + 7):
                for xx in range(x, x + 9):
                    cv.set(xx, yy, rstep(["brassdark", "golddark", "brass", "gold", "honey"], 2.6 - (yy - y) * 0.25 + (xx == x) * 0.8))
            cv.set(x + 4, y + 3, "soot")
            cv.set(x + 4, y + 4, "brassdark")
            n += 1
            if c % 2 == 0:
                cv.set(x + 1, y + 1, "cream")
    save(cv, "deposit_boxes", (32, 46), None, NONE)


def deposit_box_bank() -> None:
    """Free-standing double-sided bank of deposit boxes with a viewing ledge."""
    cv = Canvas(52, 42)
    for y in range(4, 10):                                           # top
        for x in range(1, 51):
            cv.set(x, y, rstep(STEEL, 4.6 - (y - 4) * 0.2))
    for r in range(4):
        for c in range(6):
            x, y = 2 + c * 8, 10 + r * 7
            for yy in range(y, y + 6):
                for xx in range(x, x + 7):
                    cv.set(xx, yy, rstep(["brassdark", "golddark", "brass", "gold", "honey"], 2.4 - (yy - y) * 0.25 + (xx == x) * 0.8))
            cv.set(x + 3, y + 3, "soot")
    cv.rect(1, 38, 50, 3, "soot")
    cv.outline("void")
    save(cv, "deposit_box_bank", (26, 41), (1, 26, 50, 15), SIL(0.9))


def armored_van() -> None:
    """Cash-in-transit van (side view, facing east)."""
    cv = Canvas(76, 40)
    body = ["coal", "pinedark", "thicket", "slategreen", "sage", "lichen"]
    for y in range(6, 32):
        for x in range(2, 74):
            if x > 58 and y < 6 + (x - 58) // 2:
                continue
            cv.set(x, y, rstep(body, 3.6 - (y - 6) * 0.08 + (y == 6) * 1.2))
    for y in range(10, 18):                                          # cab window
        for x in range(60, 71):
            if y >= 6 + (x - 58) // 2 + 2:
                cv.set(x, y, rstep(RAMPS["glass"], 3.0))
    cv.rect(10, 10, 6, 4, "soot")                                    # gun port
    cv.rect(11, 11, 4, 2, "abyss")
    cv.hline(2, 22, 72, "signalyellow")
    text(cv, 18, 14, "CASH IN", "signalyellow")
    text(cv, 20, 24, "TRANSIT", "ivory")
    cv.vline(56, 8, 24, "soot")                                      # cab door seam
    cv.set(72, 26, "cream"); cv.set(3, 26, "signalred")
    for wx in (16, 60):
        cv.ellipse(wx, 32, 5, 5, "tire")
        cv.ellipse(wx, 32, 2, 2, "chrome")
    cv.outline("void")
    save(cv, "armored_van", (38, 38), (3, 22, 70, 14), SIL(0.95))


def roller_door() -> None:
    """Loading-bay roller shutter (wall prop)."""
    cv = Canvas(64, 46)
    cv.rect(0, 0, 64, 46, "graphite")
    for y in range(4, 46):
        for x in range(3, 61):
            cv.set(x, y, rstep(["soot", "graphite", "gunsmoke", "stone", "coolgrey"], 3.0 - (y % 3) * 0.7))
    cv.rect(0, 0, 64, 4, "soot")
    for x in range(3, 61, 6):                                        # hazard stripes on the sill
        for k in range(3):
            cv.set(x + k, 45, "signalyellow")
    save(cv, "roller_door", (32, 46), None, NONE)


def archive_shelf() -> None:
    cv = Canvas(34, 46)
    box(cv, 1, 4, 32, 3, 40, ["soot", "graphite", "gunsmoke", "stone", "coolgrey", "fog"], top_i=4, front_i=2)
    rng = random.Random(5)
    for sy in (14, 24, 34, 43):
        cv.hline(2, sy, 30, "fog")
        x = 3
        while x < 30:
            w = rng.choice((4, 5, 6))
            col = rng.choice(["tan", "biscuit", "sepia", "canvas", "putty"])
            cv.rect(x, sy - 8, min(w, 31 - x), 8, col)
            cv.vline(x, sy - 8, 8, "sepia")
            cv.set(x + 2, sy - 5, "ivory")
            x += w + 1
    save(cv, "archive_shelf", (17, 45), (1, 34, 32, 11), SIL(0.9))


def vault_rack() -> None:
    """Steel racking in the vault: sealed cash bags and strapped bricks."""
    cv = Canvas(40, 44)
    box(cv, 1, 4, 38, 3, 38, STEEL[1:], top_i=4, front_i=2)
    for sy in (16, 28, 41):
        cv.hline(2, sy, 36, "chrome")
        for bx in range(4, 34, 8):
            if hash2(bx, sy, 9) < 0.55:
                brick_of_cash(cv, bx, sy - 4, 7, 4)
            else:
                cv.ellipse(bx + 3, sy - 4, 3.5, 4, lambda xx, yy, dx, dy: rstep(["sepia", "khaki", "canvas", "sand"], 2.8 - dx - dy))
                cv.set(bx + 3, sy - 4, "signalred")
    save(cv, "vault_rack", (20, 43), (1, 32, 38, 11), SIL(0.9))


# ======================================================================== the Registry
def registry_window(num: int) -> None:
    """A numbered service window in the wall, like ticket_window but with a big number plate."""
    cv = Canvas(36, 36)
    cv.rect(1, 6, 34, 26, "bark")
    cv.rect(3, 8, 30, 18, "graphite")
    for y in range(9, 25):
        for x in range(4, 32):
            cv.set(x, y, rstep(RAMPS["glass"], 3.2 + ((x + y) % 9 == 2) * 1.5 - (y - 9) * 0.05))
    cv.rect(13, 22, 10, 4, "abyss")                                  # the slot
    cv.rect(0, 28, 36, 5, "woodmid")
    cv.hline(0, 28, 36, "woodlight")
    cv.rect(10, 0, 16, 7, "ivory")
    cv.frame(10, 0, 16, 7, "navy")
    text_center(cv, 18, 1, str(num), "navy")
    save(cv, f"registry_window_{num}", (18, 34), None, NONE)


def rep_placard() -> None:
    """Desk placard: RIBNITA / REPRESENTATION, a little flag on a stick."""
    cv = Canvas(64, 24)
    cv.rect(1, 9, 62, 14, "ivory")
    cv.frame(1, 9, 62, 14, "golddark")
    text_center(cv, 32, 10, "RIBNITA", "maroon")
    text_center(cv, 32, 16, "REPRESENTATION", "navy")
    cv.vline(58, 0, 9, "graphite")
    cv.rect(59, 0, 4, 1, "signalred"); cv.rect(59, 1, 4, 1, "jade"); cv.rect(59, 2, 4, 1, "signalred")
    save(cv, "rep_placard", (32, 23), None, NONE)


# ======================================================================== the hotel
def hotel_desk() -> None:
    """Long reception desk in walnut and marble, a brass bell, a guest book."""
    cv = Canvas(80, 34)
    box(cv, 1, 12, 78, 5, 16, RAMPS["darkwood"], top_i=6, front_i=3.5)
    for x in range(1, 79):
        cv.set(x, 12, "linen"); cv.set(x, 13, "bone"); cv.set(x, 14, "putty")
    for x in range(6, 76, 14):                                       # panels
        cv.frame(x, 19, 10, 8, "trunkshadow")
    cv.rect(10, 9, 10, 4, "ivory")                                   # guest book
    cv.vline(15, 9, 4, "bone")
    cv.ellipse(62, 10, 2.5, 2, "gold")                               # bell
    cv.set(62, 8, "brassdark")
    cv.rect(40, 6, 6, 7, "soot")                                     # phone
    cv.outline("trunkshadow")
    save(cv, "hotel_desk", (40, 33), (1, 18, 78, 15), BLOB(0.8))


def key_rack() -> None:
    cv = Canvas(48, 34)
    cv.rect(0, 0, 48, 32, "woodmid")
    cv.frame(0, 0, 48, 32, "trunkshadow")
    for r in range(4):
        for c in range(8):
            x, y = 3 + c * 5 + 1, 3 + r * 7
            cv.rect(x, y, 4, 5, "bark")
            if hash2(r, c, 2) < 0.6:                                 # a key on its hook
                cv.vline(x + 1, y + 1, 3, "gold")
                cv.set(x + 2, y + 3, "brass")
    save(cv, "key_rack", (24, 40), None, NONE)


def lift_doors() -> None:
    cv = Canvas(40, 46)
    cv.rect(0, 0, 40, 46, "golddark")
    cv.rect(2, 8, 36, 38, "brassdark")
    for y in range(9, 46):
        for x in range(3, 37):
            cv.set(x, y, rstep(["brassdark", "brass", "gold", "honey"], 2.4 - abs(x - 20) * 0.04 + (x in (3, 21)) * 1.2))
    cv.vline(20, 9, 37, "soot")
    cv.rect(14, 1, 12, 6, "soot")                                    # floor indicator
    text_center(cv, 20, 1, "4", "amber")
    save(cv, "lift_doors", (20, 46), None, NONE)


def luggage_cart() -> None:
    cv = Canvas(30, 38)
    for x in (3, 26):
        cv.vline(x, 2, 30, "gold")
    cv.line(3, 2, 15, 0, "gold"); cv.line(26, 2, 15, 0, "gold")
    box(cv, 2, 26, 26, 3, 4, ["oxblood", "maroon", "crimson", "signalred", "coral"], top_i=3, front_i=1.6)
    for i, (x, y, w, h, col) in enumerate(((5, 14, 12, 12, "navy"), (17, 17, 9, 9, "sepia"), (7, 8, 9, 6, "jade"))):
        cv.rect(x, y, w, h, col)
        cv.hline(x, y, w, lighter(col))
        cv.rect(x + w // 2 - 1, y - 1, 3, 1, "graphite")
    for wx in (5, 25):
        cv.ellipse(wx, 34, 2, 2, "tire")
    cv.outline("soot")
    save(cv, "luggage_cart", (15, 37), (2, 27, 26, 9), SIL(0.8))


# ======================================================================== outdoors: lot and job board
def bay_line() -> None:
    """Parking bay divider: a white line two tiles long running north-south."""
    cv = Canvas(4, 32)
    for y in range(32):
        cv.set(1, y, "silver" if hash2(1, y, 3) > 0.15 else "fog")
        cv.set(2, y, "fog")
    save(cv, "bay_line", (2, 31), None, NONE)


def bay_number(num: int) -> None:
    w = text_width(str(num)) + 2
    cv = Canvas(w, 7)
    text(cv, 1, 1, str(num), "silver")
    save(cv, f"bay_num_{num}", (w // 2, 6), None, NONE)


def sign_parking() -> None:
    cv = Canvas(16, 40)
    cv.rect(7, 14, 2, 25, "steel")
    cv.rect(1, 0, 14, 14, "denimmid")
    cv.frame(1, 0, 14, 14, "white")
    text_center(cv, 8, 4, "P", "white")
    cv.rect(5, 38, 6, 2, "graphite")
    save(cv, "sign_parking", (8, 39), (5, 36, 6, 3), SIL(0.6))


def job_board() -> None:
    """Free-standing notice board crowded with pinned job slips."""
    cv = Canvas(46, 46)
    for x in (4, 40):
        cv.rect(x, 26, 3, 19, "bark")
    cv.rect(1, 2, 44, 26, "barkmid")
    cv.rect(3, 4, 40, 22, "toast")
    rng = random.Random(77)
    for _ in range(11):
        w, h = rng.choice(((8, 9), (9, 7), (7, 8), (10, 6)))
        x, y = 3 + rng.randrange(40 - w), 4 + rng.randrange(22 - h)
        cv.rect(x, y, w, h, rng.choice(["ivory", "paper", "cream", "bone"]))
        for k in range(1, h - 1, 2):
            cv.hline(x + 1, y + k, w - 2, "fog")
        cv.set(x + w // 2, y, rng.choice(["signalred", "denimmid", "signalyellow"]))
    cv.rect(10, 0, 26, 5, "navy")
    text_center(cv, 23, 0, "JOBS", "ivory")
    cv.outline("trunkshadow")
    save(cv, "job_board", (23, 45), (2, 40, 42, 5), SIL(0.7))


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    security_arch(); guard_desk(); monitor_wall(); alarm_panel(); cctv()
    vault_door_big(); vault_gate(); cash_cage(); money_pallet(); gold_trolley(); counting_table(); cash_cart()
    deposit_boxes(); deposit_box_bank(); armored_van(); roller_door(); archive_shelf(); vault_rack()
    for num in (3, 7, 12, 19, 23, 31, 40, 44):
        registry_window(num)
    rep_placard()
    hotel_desk(); key_rack(); lift_doors(); luggage_cart()
    bay_line()
    for num in range(1, 21):
        bay_number(num)
    sign_parking(); job_board()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/moscow_bank_props.png")
    sheet([i for i in items if not i[0].startswith("bay_num_")], out, scale=3, cols=8)
    print("wrote", len(items), "->", out)
