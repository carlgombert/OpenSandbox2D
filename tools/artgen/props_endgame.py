"""Props for Chapters 4-6 and the side missions: the terminal's turnstiles, the heist set pieces (drill rig,
open vault, cash shelves, keypad), the getaway (Tolik's Zhiguli, the underpass), the alley gate, Petya's cellar,
Tolik's lockup, the dacha.

Run:  python3 props_endgame.py [preview.png]
"""
from __future__ import annotations

import math

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, write_prop
from shapes import box, cylinder, foliage, text, text_center, text_width

OUT: list[tuple[str, Canvas]] = []
SIL = lambda scale=1.0: {"mode": "silhouette", "scale": scale}
BLOB = lambda scale=1.0: {"mode": "blob", "scale": scale}
NONE = {"mode": "none"}

METAL = RAMPS["metal"]
TIN = RAMPS["tin"]
WOOD = RAMPS["wood"]
DARKWOOD = RAMPS["darkwood"]
CONC = RAMPS["coolconcrete"]
RUST = RAMPS["rust"]


def save(cv: Canvas, pid: str, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


def save_both_ways(cv: Canvas, pid: str, anchor, hitbox, shadow, lettering=None) -> None:
    """Save facing east and a mirrored `_w` copy. `lettering(canvas, west)` paints text after the flip, so
    words never come out backwards."""
    m = Canvas(cv.w, cv.h)
    m.blit(cv, 0, 0, flipx=True)
    if lettering:
        east = cv.copy()
        lettering(east, False)
        lettering(m, True)
        cv = east
    save(cv, pid, anchor, hitbox, shadow)
    hx, hy, hw, hh = hitbox
    save(m, pid + "_w", (cv.w - 1 - anchor[0], anchor[1]), (cv.w - hx - hw, hy, hw, hh), shadow)


# ======================================================================== Central Terminal
def turnstile() -> None:
    """Chrome tripod turnstile on a steel cabinet, with a green arrow lamp. Walk-through (not solid)."""
    cv = Canvas(16, 24)
    box(cv, 3, 9, 7, 3, 11, METAL, top_i=6, front_i=4)
    cv.rect(4, 14, 5, 3, "void")                                 # ticket slot panel
    cv.hline(5, 15, 3, "neongreen")
    cv.set(6, 14, "signalgreen")
    # the three arms, one pointing at the viewer
    cv.line(10, 11, 15, 9, "chrome"); cv.line(10, 12, 15, 10, "steel")
    cv.line(9, 11, 12, 6, "chrome")
    cv.vline(10, 11, 5, "steelight")
    cv.set(10, 11, "white")
    save(cv, "turnstile", (7, 23), None, SIL(0.5))


def station_gate_shut() -> None:
    """A folding steel lattice gate pulled across the turnstiles and padlocked. Solid."""
    cv = Canvas(36, 30)
    for x in range(1, 35, 3):
        cv.vline(x, 4, 24, "steel")
        cv.vline(x + 1, 4, 24, "steeldark")
    for y in range(5, 27, 4):
        for x in range(1, 34):
            if (x + y // 4) % 6 < 3:
                cv.set(x, y + (x % 3 == 0), "steelight")
    cv.rect(0, 2, 36, 3, "irondark")
    cv.hline(0, 2, 36, "lead")
    cv.rect(0, 27, 36, 2, "irondark")
    cv.rect(16, 13, 5, 6, "brass")                               # padlock
    cv.rect(17, 10, 3, 3, None)
    cv.frame(16, 10, 5, 4, "brassdark")
    cv.set(18, 16, "soot")
    cv.rect(23, 15, 10, 6, "paper")                              # a handwritten card on the lattice
    cv.hline(24, 17, 7, "ink"); cv.hline(24, 19, 5, "ink")
    cv.outline("soot")
    save(cv, "station_gate_shut", (18, 29), (0, 22, 36, 8), SIL(0.7))


# ======================================================================== the State Bank: heist set pieces
STEEL = ["void", "soot", "graphite", "irondark", "lead", "steel", "chrome", "white"]
CASH = ["thicket", "pinedark", "mossdark", "sage", "lichen", "mint"]
OLIVE = ["soot", "mossdark", "olive", "khaki", "drygrass", "hay"]


def _brick(cv: Canvas, x: int, y: int, w: int = 6, h: int = 3) -> None:
    for yy in range(h):
        for xx in range(w):
            cv.set(x + xx, y + yy, rstep(CASH, 3.6 - yy * 0.7 + (xx == 0) * 0.6))
    cv.vline(x + w // 2, y, h, "violet")                         # the purple State Bank band


def vault_door_open() -> None:
    """The round vault door swung open on its hinge: the empty steel frame, a lit doorway with shelves of cash
    beyond, and the 30-cm door slab standing edge-on to the east. Only the slab is solid."""
    W, H = 72, 66
    cv = Canvas(W, H)
    cv.rect(2, 4, 68, 60, "graphite")
    for y in range(4, 64):
        for x in range(2, 70):
            if x < 6 or x > 65 or y < 8:
                cv.set(x, y, rstep(STEEL, 3.4 - (y - 4) * 0.02 + (x < 6) * 0.6))
    cx, cy, r = 36, 34, 27
    cv.ellipse(cx, cy, r + 2, r + 2, "void")
    cv.ellipse(cx, cy, r, r, lambda x, y, dx, dy: rstep(STEEL, 4.6 - dy * 0.8))   # the bore, lit from inside
    cv.ellipse(cx, cy, r - 3, r - 3, lambda x, y, dx, dy: "lamplight" if dy < -0.2 else ("amber" if dy < 0.4 else "ochre"))
    for sy in (20, 30, 40):                                      # cash shelves seen through the bore
        cv.hline(cx - 16, sy, 33, "steel")
        for bx in range(cx - 15, cx + 15, 7):
            _brick(cv, bx, sy - 4, 6, 4)
    cv.rect(cx - 22, 52, 45, 6, "graphite")                      # threshold step
    cv.hline(cx - 22, 52, 45, "steel")
    for k in range(0, 45, 6):
        cv.set(cx - 22 + k, 55, "signalyellow"); cv.set(cx - 21 + k, 55, "signalyellow")
    # the door slab, swung through 90 degrees: we see its thick edge, bolts sticking out
    for y in range(6, 62):
        for x in range(60, 71):
            if x >= W:
                continue
            cv.set(x, y, rstep(STEEL, 5.0 - (x - 60) * 0.25 + (y < 10) * 0.8))
    for y in range(10, 58, 6):
        cv.hline(58, y, 3, "chrome"); cv.set(58, y + 1, "soot")
    cv.vline(60, 6, 56, "white")
    cv.hline(60, 62, 11, "void")
    save(cv, "vault_door_open", (36, 65), (58, 52, 13, 13), NONE)


def vault_gate_open() -> None:
    """The day gate with its bars run back into the wall: a folded bundle at the west jamb."""
    cv = Canvas(52, 44)
    cv.rect(0, 0, 52, 3, "graphite")
    cv.rect(0, 41, 52, 3, "graphite")
    cv.hline(0, 0, 52, "steel")
    for x in range(1, 11, 2):
        for y in range(3, 41):
            cv.set(x, y, "chrome" if x % 4 == 1 else "steel")
            cv.set(x + 1, y, "irondark")
    for y in (12, 28):
        cv.hline(0, y, 12, "steel")
    for x in range(12, 52, 4):                                   # the empty track along the floor
        cv.set(x, 42, "steel")
    cv.rect(44, 16, 6, 9, "soot")                                # keypad box on the far jamb, lit green
    cv.rect(45, 17, 4, 3, "neongreen")
    save(cv, "vault_gate_open", (26, 43), (0, 38, 12, 6), NONE)


def drill_rig() -> None:
    """Petya's core drill clamped to the vault door: magnetic base, column, yellow motor; a battery crate on
    the left and a water jerrycan with its hose on the right."""
    cv = Canvas(56, 42)
    # battery crate (army olive) with cables
    box(cv, 2, 24, 16, 5, 11, OLIVE, top_i=4, front_i=2.5)
    text(cv, 4, 31, "12V", "hay")
    cv.set(5, 25, "signalred"); cv.set(14, 25, "ink")
    cv.line(9, 24, 22, 14, "soot"); cv.line(10, 24, 23, 15, "graphite")
    # the rig: base plate, column, motor
    box(cv, 20, 30, 16, 4, 6, STEEL, top_i=5, front_i=3.5)
    for y in range(4, 32):
        cv.set(27, y, "chrome"); cv.set(28, y, "steel"); cv.set(29, y, "irondark")
    box(cv, 21, 6, 14, 4, 10, ["brassdark", "ochre", "amber", "signalyellow", "honey", "cream"], top_i=4, front_i=3)
    for y in range(11, 20, 2):
        cv.hline(23, y, 10, "ochre")                             # cooling fins
    cv.rect(24, 16, 8, 3, "soot")
    cv.set(25, 17, "neongreen")
    cv.line(35, 12, 40, 6, "soot"); cv.rect(39, 3, 3, 4, "graphite")   # feed handle
    cv.vline(28, 0, 6, "chrome")                                 # the bit, going into the door
    cv.set(28, 0, "white")
    # water: jerrycan and a blue hose to the bit
    box(cv, 40, 22, 12, 4, 13, ["navy", "denimdark", "denim", "denimmid", "denimlight", "sky"], top_i=4, front_i=2.8)
    cv.rect(41, 21, 3, 2, "soot")
    cv.line(42, 21, 36, 10, "skydeep"); cv.line(36, 10, 30, 3, "skydeep")
    for (x, y) in ((30, 1), (26, 2), (31, 3)):
        cv.set(x, y, "waterlight")
    cv.outline("void")
    save(cv, "drill_rig", (28, 41), (2, 30, 50, 11), SIL(0.8))


def keypad() -> None:
    """Wall keypad for the day gate: steel box, 3x4 buttons, a red lamp."""
    cv = Canvas(14, 20)
    cv.rect(0, 0, 14, 20, "graphite")
    cv.frame(0, 0, 14, 20, "steel")
    cv.rect(2, 2, 10, 3, "void")
    cv.hline(3, 3, 6, "signalred")
    for i in range(12):
        x, y = 3 + (i % 3) * 3, 7 + (i // 3) * 3
        cv.rect(x, y, 2, 2, "fog")
        cv.set(x, y, "white")
    cv.set(11, 3, "signalred")
    save(cv, "keypad", (7, 46), None, NONE, emissive=True, emissiveHours=[0, 24])


def _cage(pid: str, left: float) -> None:
    """The vault's wire cage, with `left` of its cash still on the shelves (0..1)."""
    cv = Canvas(44, 46)
    for y in range(4, 44):
        for x in range(1, 43):
            if x in (1, 42) or y in (4, 43):
                cv.set(x, y, "steel")
            elif (x + y) % 4 == 0 or (x - y) % 4 == 0:
                cv.set(x, y, "lead")
    k = 0
    for sy in (14, 26, 38):
        cv.hline(2, sy, 40, "chrome")
        for bx in range(4, 38, 7):
            k += 1
            if hash2(bx, sy, 11) < left:
                _brick(cv, bx, sy - 4, 6, 4)
            elif hash2(bx, sy, 12) < 0.4:
                cv.hline(bx, sy - 1, 5, "violet")                # a dropped band
    for y in range(1, 4):
        cv.hline(1, y, 42, "irondark" if y == 1 else "graphite")
    cv.rect(18, 24, 8, 6, "soot")                                # the cage door hangs open
    cv.line(1, 4, 10, 1, "steel")
    save(cv, pid, (22, 45), (1, 34, 42, 11), SIL(0.8))


def barbu_pouch() -> None:
    """A canvas courier pouch sealed in red wax, tagged for Rîbniţa, on the gold trolley."""
    cv = Canvas(16, 14)
    cv.ellipse(8, 8, 7, 5, lambda x, y, dx, dy: rstep(["umber", "sepia", "khaki", "canvas", "linen"], 3.2 - dy * 1.4))
    cv.rect(6, 4, 4, 3, "khaki")
    cv.ellipse(8, 8, 2, 2, "signalred")
    cv.set(8, 8, "blood")
    cv.rect(11, 9, 4, 3, "paper")
    cv.outline("soot")
    save(cv, "barbu_pouch", (8, 13), None, BLOB(0.5))


# ======================================================================== the street: the getaway
def alley_gate(pid: str, chained: bool) -> None:
    """Service gate across the Terrace passage (five tiles): steel palisade leaves on brick posts.
    Chained: both leaves shut, a chain and a padlock. Cut: the leaves swung back to the posts."""
    W, H = 84, 46
    cv = Canvas(W, H)
    for px in (0, W - 8):                                       # brick posts with caps
        box(cv, px + 1, 4, 6, 3, 38, RAMPS["brick"], top_i=4, front_i=2.5)
        cv.rect(px, 2, 8, 3, "stone"); cv.hline(px, 2, 8, "stonelight")
    def leaf(x0: int, x1: int) -> None:
        cv.hline(x0, 12, x1 - x0, "irondark"); cv.hline(x0, 36, x1 - x0, "irondark")
        cv.hline(x0, 13, x1 - x0, "steel")
        for x in range(x0, x1, 4):
            for y in range(8, 42):
                cv.set(x, y, "lead"); cv.set(x + 1, y, "irondark")
            cv.set(x, 7, "steel"); cv.set(x, 6, "chrome")       # spear tips
    if chained:
        leaf(8, 42); leaf(42, 76)
        cv.vline(41, 8, 34, "void")
        for i, (x, y) in enumerate(((36, 20), (38, 22), (40, 23), (42, 23), (44, 22), (46, 20), (40, 26), (43, 27))):
            cv.set(x, y, "chrome" if i % 2 else "steel")
        cv.rect(39, 24, 6, 6, "brass"); cv.frame(39, 24, 6, 6, "brassdark"); cv.set(41, 27, "void")
        cv.rect(49, 15, 24, 12, "paper")                         # a hand-painted board wired to the bars
        cv.frame(49, 15, 24, 12, "putty")
        text_center(cv, 61, 16, "NO", "signalred"); text_center(cv, 61, 21, "ENTRY", "ink")
        save(cv, pid, (42, 45), (0, 36, 84, 9), SIL(0.6))
    else:
        # leaves folded flat against the posts, seen nearly edge-on
        for x0 in (8, 70):
            for x in range(x0, x0 + 6, 2):
                for y in range(8, 42):
                    cv.set(x, y, "lead"); cv.set(x + 1, y, "irondark")
        for (x, y) in ((30, 43), (34, 44), (38, 43), (52, 44)):  # the cut chain on the ground
            cv.set(x, y, "steel"); cv.set(x + 1, y, "chrome")
        cv.rect(44, 41, 5, 4, "brass"); cv.set(46, 42, "void")
        save(cv, pid, (42, 45), (0, 38, 14, 7), SIL(0.6))


def van_liquor() -> None:
    """Slava's wholesale van: a tired white panel van with a blue stripe, side view, facing east."""
    cv = Canvas(72, 38)
    body = ["coolgrey", "stone", "fog", "linen", "ivory", "white"]
    for y in range(4, 30):
        for x in range(2, 70):
            if x > 56 and y < 4 + (x - 56):
                continue
            cv.set(x, y, rstep(body, 3.8 - (y - 4) * 0.07 + (y == 4) * 1.0))
    for y in range(9, 16):                                       # cab glass
        for x in range(57, 67):
            if y >= 4 + (x - 56) + 2:
                cv.set(x, y, rstep(RAMPS["glass"], 3.0))
    cv.rect(2, 18, 68, 3, "navy"); cv.hline(2, 18, 68, "denim")
    def letters(c: Canvas, west: bool) -> None:
        for (x, y, word, col) in ((12, 8, "SLAVA", "navy"), (14, 23, "WHOLESALE", "denim")):
            w = text_width(word)
            text(c, x if not west else c.w - x - w, y, word, col)
    cv.vline(54, 6, 24, "stone")
    for x in range(4, 50, 9):                                    # rust and dirt along the sills
        cv.set(x, 28, "rust"); cv.set(x + 3, 27, "mud")
    cv.set(68, 24, "cream"); cv.set(3, 24, "signalred")
    for wx in (14, 58):
        cv.ellipse(wx, 30, 5, 5, "tire")
        cv.ellipse(wx, 30, 2, 2, "steel")
    cv.outline("soot")
    save_both_ways(cv, "van_liquor", (36, 36), (3, 22, 66, 13), SIL(0.95), letters)


def _lada(cv: Canvas, body: list[str], x0: int = 2, x1: int = 42) -> None:
    """Boxy small saloon, side view facing east."""
    for y in range(11, 21):
        for x in range(x0, x1):
            cv.set(x, y, rstep(body, 3.4 - (y - 11) * 0.22 + (y == 11) * 1.2))
    for y in range(4, 11):                                       # the upright glasshouse
        inset = max(0, 3 - (y - 4))
        for x in range(12 + inset, 32 - inset // 2):
            cv.set(x, y, rstep(body, 4.3 if y < 6 else 3.9))
    for y in range(5, 10):
        for x in range(14, 30):
            if x not in (21, 22):
                cv.set(x, y, rstep(RAMPS["glass"], 2.6 + ((x + y) % 6 == 1) * 2))
    cv.hline(x0 + 1, 15, x1 - x0 - 2, "chrome")
    cv.vline(x0 - 1, 12, 7, "chrome"); cv.vline(x1, 12, 7, "chrome")
    cv.set(x1 - 1, 12, "cream"); cv.set(x0, 13, "signalred")


def car_zhiguli() -> None:
    """Tolik's 1991 Zhiguli: primer grey, one blue door, the exhaust wired up. Also a hood-up variant."""
    for pid, hood in (("car_zhiguli", False), ("car_zhiguli_hood", True)):
        cv = Canvas(46, 27)
        body = ["soot", "graphite", "gunsmoke", "stone", "coolgrey", "fog"]
        _lada(cv, body)
        for y in range(11, 21):                                  # the odd door: bright blue
            for x in range(23, 31):
                cv.set(x, y, rstep(["navy", "denimdark", "denim", "denimmid", "denimlight", "sky"], 3.4 - (y - 11) * 0.22))
        cv.vline(23, 11, 10, "soot"); cv.vline(31, 11, 10, "soot")
        for (x, y) in ((6, 18), (9, 13), (37, 17), (16, 19)):    # primer patches and rust
            cv.set(x, y, "rust"); cv.set(x + 1, y, "sienna")
        cv.line(1, 21, 4, 23, "steel")                           # coat-hanger exhaust
        cv.set(0, 22, "soot")
        if hood:
            for y in range(1, 11):
                for x in range(34, 44):
                    if x - 34 > (10 - y) // 2:
                        cv.set(x, y, rstep(body, 3.6 + (y < 3)))
            cv.vline(38, 3, 8, "steel")
        for wx in (10, 35):
            cv.ellipse(wx, 21, 4, 4, "tire")
            cv.ellipse(wx, 21, 2, 2, "steel")
        cv.outline("void")
        save_both_ways(cv, pid, (23, 25), (3, 12, 40, 12), SIL(0.9))


def car_militia() -> None:
    """Militia patrol car: a white-and-blue Zhiguli with a light bar."""
    cv = Canvas(46, 27)
    _lada(cv, ["stone", "fog", "linen", "ivory", "white", "white"])
    cv.rect(3, 16, 38, 3, "navy")
    cv.rect(18, 1, 4, 3, "signalred"); cv.rect(22, 1, 4, 3, "neonblue")
    cv.hline(18, 1, 8, "white")
    for wx in (10, 35):
        cv.ellipse(wx, 21, 4, 4, "tire")
        cv.ellipse(wx, 21, 2, 2, "steel")
    cv.outline("void")
    def letters(c: Canvas, west: bool) -> None:
        w = text_width("MILITIA")
        text(c, (c.w - w) // 2, 11, "MILITIA", "navy")
    save_both_ways(cv, "car_militia", (23, 25), (3, 12, 40, 12), SIL(0.9), letters)


def police_barrier() -> None:
    """Striped militia sawhorse barrier."""
    cv = Canvas(34, 18)
    for x in (4, 28):
        cv.line(x - 3, 17, x, 6, "irondark"); cv.line(x + 3, 17, x, 6, "irondark")
    for y in range(5, 11):
        for x in range(1, 33):
            cv.set(x, y, "signalred" if ((x + y) // 4) % 2 else "white")
    cv.hline(1, 5, 32, "white")
    cv.outline("soot")
    save(cv, "police_barrier", (17, 17), (1, 12, 32, 5), SIL(0.6))


def underpass_ramp() -> None:
    """The west rail underpass: a road ramp dropping north into a concrete portal under the tracks, with a
    girder bridge over the mouth and kerb walls with railings down both sides. Flat apart from the portal."""
    W, H = 128, 150
    cv = Canvas(W, H)
    # portal face and bridge girder
    for y in range(0, 40):
        for x in range(0, W):
            cv.set(x, y, rstep(CONC, 3.0 + (y < 6) * 1.2 - (y > 32) * 0.6 + (hash2(x, y, 3) < 0.05) * -0.8))
    cv.rect(0, 6, W, 8, "irondark")                              # the steel girder
    for x in range(2, W, 8):
        cv.vline(x, 6, 8, "lead"); cv.set(x + 1, 7, "steel")
    cv.hline(0, 6, W, "steel")
    text_center(cv, W // 2, 8, "MPS 1957", "stone")
    for y in range(18, 40):                                      # the dark mouth
        half = 44 + (y - 18) // 6
        for x in range(W // 2 - half, W // 2 + half):
            d = (y - 18) / 22
            cv.set(x, y, "void" if d < 0.6 else ("abyss" if d < 0.85 else "soot"))
    for x in (W // 2 - 30, W // 2 + 30):                         # sodium lamps inside
        cv.rect(x - 2, 20, 4, 2, "amber")
    # ramp: asphalt, darker toward the mouth, lane lines
    for y in range(40, H):
        d = (y - 40) / (H - 40)
        for x in range(14, W - 14):
            cv.set(x, y, rstep(RAMPS["asphalt"], 1.4 + d * 2.0 + (hash2(x, y, 9) < 0.06) * 0.6))
    for y in range(44, H, 10):
        cv.rect(W // 2 - 1, y, 2, 5, "linen")
    # kerb walls with railings
    for x0 in (0, W - 14):
        for y in range(40, H):
            for x in range(x0, x0 + 14):
                cv.set(x, y, rstep(CONC, 3.6 - (x - x0 in (0, 13)) * 1.2))
        for y in range(42, H, 6):
            cv.set(x0 + 6, y, "irondark"); cv.set(x0 + 6, y + 1, "lead")
        cv.vline(x0 + 7, 40, H - 40, "steel")
    cv.hline(0, 39, W, "graphite")
    save(cv, "underpass_ramp", (W // 2, H - 1), None, NONE, flat=True)


def bus_stop_dacha() -> None:
    """A suburban bus stop: a tin shelter, a timetable board, a yellow route plate for the dacha settlement."""
    cv = Canvas(40, 40)
    box(cv, 2, 4, 36, 5, 2, TIN, top_i=4, front_i=3)
    for x in (4, 35):
        cv.vline(x, 11, 27, "steel"); cv.vline(x + 1, 11, 27, "irondark")
    cv.rect(6, 12, 28, 14, "graphite")                           # back panel
    cv.rect(8, 14, 10, 8, "paper")
    for y in range(15, 21, 2):
        cv.hline(9, y, 8, "ink")
    box(cv, 7, 26, 26, 2, 4, WOOD, top_i=4, front_i=2)           # bench
    cv.vline(38, 2, 36, "steel")                                 # the route pole and plate
    cv.rect(30, 0, 10, 8, "signalyellow"); cv.frame(30, 0, 10, 8, "golddark")
    text(cv, 31, 2, "459", "ink")
    cv.outline("soot")
    save(cv, "bus_stop_dacha", (20, 39), (2, 30, 36, 9), SIL(0.7))


def sign_tackle() -> None:
    """Hanging board over a basement stair: a painted fish, FISHING & TACKLE, an arrow down."""
    cv = Canvas(30, 30)
    cv.vline(2, 0, 30, "irondark"); cv.vline(3, 0, 30, "lead")
    cv.hline(2, 2, 24, "irondark")
    box(cv, 5, 4, 22, 1, 16, WOOD, top_i=4, front_i=3)
    cv.ellipse(15, 8, 6, 2, "teal"); cv.set(9, 8, "teal"); cv.set(8, 7, "teal"); cv.set(8, 9, "teal")
    cv.set(19, 7, "white")
    text(cv, 6, 12, "TACKLE", "ivory")
    cv.line(16, 17, 16, 20, "signalyellow"); cv.set(15, 19, "signalyellow"); cv.set(17, 19, "signalyellow")
    cv.outline("soot")
    save(cv, "sign_tackle", (3, 29), None, NONE)


# ======================================================================== the dacha
LOG = ["trunkshadow", "bark", "barkmid", "sepia", "wood", "woodmid", "woodlight"]     # weathered pine boards
FRAME_BLUE = ["navy", "denimdark", "denim", "denimmid", "denimlight", "sky"]
ROOF = RAMPS["roof_green"]


def _carved_window(cv: Canvas, x: int, y: int, w: int = 14, h: int = 18, lit: bool = False) -> None:
    """Sash window in a carved frame (white fretwork on a blue surround), with shutters."""
    cv.rect(x - 3, y - 4, w + 6, h + 7, "denim")
    cv.frame(x - 3, y - 4, w + 6, h + 7, "navy")
    for k in range(w + 6):                                       # the fretwork crest
        if (k % 4) in (1, 2):
            cv.set(x - 3 + k, y - 6, "ivory")
        cv.set(x - 3 + k, y - 5, "bone" if k % 2 else "ivory")
    cv.set(x + w // 2, y - 8, "ivory"); cv.set(x + w // 2, y - 7, "ivory")
    for yy in range(h):
        for xx in range(w):
            c = rstep(RAMPS["glass_warm" if lit else "glass"], 2.4 + ((xx + yy) % 7 == 2) * 2 - (yy > h * 0.6) * 0.6)
            cv.set(x + xx, y + yy, c)
    cv.vline(x + w // 2, y, h, "ivory"); cv.hline(x, y + h // 3, w, "ivory")
    cv.hline(x - 2, y + h, w + 4, "bone")                        # sill
    for k in range(0, h + 2, 3):
        cv.hline(x - 3, y + h + 2 - k, 1, "ivory")


def bld_dacha() -> None:
    """Two-storey 1974 timber dacha: grey-brown boards, a green tin roof with a carved mezzanine gable, a
    porch across the front on turned posts, a brick chimney. Door at column 7."""
    from buildings_civic import save_building
    W, H = 224, 208
    cv = Canvas(W, H)
    rng = __import__("random").Random(74)
    fy = 112                                                     # facade top (eaves line)
    # --- facade boards
    for y in range(fy, H - 4):
        for x in range(0, W):
            plank = (y - fy) // 4
            i = 3.6 + (hash2(plank, x // 37, 7) - 0.5) * 1.0
            if (y - fy) % 4 == 3:
                i -= 1.4
            if hash2(x, y, 3) < 0.03:
                i -= 0.8
            cv.set(x, y, rstep(LOG, i))
    for x in (0, W - 1):                                         # corner boards
        cv.vline(x, fy, H - fy - 4, "trunkshadow")
    cv.vline(1, fy, H - fy - 4, "woodlight"); cv.vline(W - 2, fy, H - fy - 4, "bark")
    cv.rect(0, H - 4, W, 4, "stone"); cv.hline(0, H - 4, W, "stonelight")
    cv.hline(0, fy + 44, W, "woodlight"); cv.hline(0, fy + 45, W, "trunkshadow")   # floor band
    # upper windows
    for wx in (22, 62, 148, 188):
        _carved_window(cv, wx, fy + 14, 14, 18, lit=wx in (62, 148))
    # --- porch: roof, posts, railing, deck, steps
    pr = fy + 52
    for y in range(pr, pr + 8):
        for x in range(0, W):
            cv.set(x, y, rstep(ROOF, 4.2 - (y - pr) * 0.35 - ((x % 8) == 0) * 0.7))
    cv.hline(0, pr + 8, W, "thicket")
    for k in range(0, W, 6):                                     # fretwork valance
        cv.set(k + 2, pr + 9, "ivory"); cv.set(k + 3, pr + 9, "ivory"); cv.set(k + 3, pr + 10, "bone")
    gw = fy + 62
    for wx in (20, 66, 152, 190):
        _carved_window(cv, wx, gw + 6, 14, 16, lit=False)
    # door
    cv.rect(110, gw + 2, 20, H - 4 - gw - 2, "trunkshadow")
    for y in range(gw + 3, H - 6):
        for x in range(112, 128):
            cv.set(x, y, rstep(["oxblood", "maroon", "brickmid", "brick", "terracotta"], 2.6 + (x in (112, 119)) * 0.8))
    cv.vline(119, gw + 3, H - 6 - gw - 3, "oxblood")
    cv.set(125, gw + 18, "brass")
    for px in (4, 54, 104, 134, 186, 218):                       # turned porch posts
        for y in range(pr + 8, H - 8):
            bulge = 1 if (y - pr) % 9 in (3, 4) else 0
            for x in range(px - 1 - bulge, px + 2 + bulge):
                cv.set(x, y, rstep(["bark", "barkmid", "bone", "ivory", "white"], 3.0 + (x - px) * 0.6))
    rail = H - 22
    for x in range(0, W):
        if 104 < x < 134:
            continue
        cv.set(x, rail, "ivory"); cv.set(x, rail + 1, "bone")
        if x % 5 == 0:
            for y in range(rail + 2, H - 9):
                cv.set(x, y, "ivory" if (y - rail) % 4 else "bone")
    for y in range(H - 9, H - 4):                                # deck edge
        for x in range(0, W):
            cv.set(x, y, rstep(RAMPS["wood"], 5.2 - (y - H + 9) * 0.5 - (x % 11 == 0)))
    for k, y in enumerate(range(H - 8, H, 3)):                   # steps
        cv.rect(106 - k * 2, y, 28 + k * 4, 3, rstep(RAMPS["wood"], 5.5 - k * 0.6))
        cv.hline(106 - k * 2, y, 28 + k * 4, "sawdust")
    # --- the roof seen from above (eaves at fy, ridge 64 px up), standing seams
    for y in range(fy - 64, fy):
        d = (fy - y) / 64
        inset = int(d * 18)
        for x in range(inset, W - inset):
            seam = (x - inset) % 10 == 0
            i = 3.0 + d * 1.8 - seam * 1.0
            if hash2(x // 3, y, 5) < 0.025:
                cv.set(x, y, "rust"); continue
            cv.set(x, y, rstep(ROOF, i))
    for x in range(18, W - 18):
        cv.set(x, fy - 65, "lichen")
    for x in range(-2, W + 2):                                   # eaves and gutter
        if 0 <= x < W:
            cv.set(x, fy, "thicket"); cv.set(x, fy + 1, "slategreen"); cv.set(x, fy + 2, "trunkshadow")
    # mezzanine gable in the middle of the roof, facing the yard
    gx0, gx1, gtop = 76, 148, fy - 70
    for y in range(gtop, fy + 2):
        half = int((y - gtop) * 0.62) + 2
        cx = (gx0 + gx1) // 2
        for x in range(max(gx0, cx - half), min(gx1, cx + half)):
            plank = x // 4
            cv.set(x, y, rstep(LOG, 3.8 - (plank % 2) * 0.5 - (x % 4 == 3) * 1.0))
        for x in (cx - half - 1, cx + half):                     # carved barge boards
            if gx0 - 2 <= x <= gx1 + 2:
                cv.set(x, y, "ivory"); cv.set(x + (1 if x < cx else -1), y, "bone")
    cx = (gx0 + gx1) // 2
    cv.ellipse(cx, fy - 24, 9, 10, "navy")
    cv.ellipse(cx, fy - 24, 7, 8, lambda x, y, dx, dy: rstep(RAMPS["glass_warm"], 3.0 - dy))
    cv.vline(cx, fy - 32, 16, "ivory"); cv.hline(cx - 7, fy - 24, 15, "ivory")
    for k in range(-3, 4):
        cv.set(cx + k, gtop + 3 + abs(k), "ivory")              # the sun-ray finial
    cv.vline(cx, gtop - 4, 6, "ivory")
    # chimney
    box(cv, 172, fy - 82, 12, 4, 24, RAMPS["brick"], top_i=3, front_i=3.2)
    cv.rect(171, fy - 84, 14, 3, "stone")
    # a TV aerial
    cv.vline(40, fy - 86, 36, "steel")
    for k in range(4):
        cv.hline(34 + k, fy - 84 + k * 4, 12 - 2 * k, "steel")
    save_building(cv, "bld_dacha", d=5, fh=96, cast=70)
    OUT.append(("bld_dacha", cv))


def string_lights() -> None:
    """Festoon of bulbs between two poles (5 tiles); lit at dusk."""
    cv = Canvas(84, 40)
    for x in (2, 81):
        cv.vline(x, 4, 36, "bark"); cv.vline(x + 1, 4, 36, "barkmid")
    for x in range(3, 81):
        t = (x - 3) / 78
        y = int(5 + math.sin(t * math.pi) * 12)
        cv.set(x, y, "soot")
        if (x - 3) % 7 == 3:
            cv.set(x, y + 1, "lamplight"); cv.set(x, y + 2, "amber")
    save(cv, "string_lights", (42, 39), None, NONE, emissive=True, emissiveHours=[18, 6],
         lights=[{"x": dx, "y": -26, "radius": 40, "color": [1.0, 0.8, 0.5], "intensity": 0.7} for dx in (-26, 0, 26)])


def party_table() -> None:
    """Folding table with an oilcloth, bottles, bread, plastic cups, a soup pot and wrapped gifts."""
    cv = Canvas(56, 32)
    box(cv, 2, 8, 52, 12, 4, ["maroon", "plaidred", "crimson", "coral", "salmon", "peach"], top_i=4.4, front_i=3)
    for x in range(2, 54, 4):                                    # oilcloth checks
        for y in range(8, 20, 4):
            cv.rect(x, y, 2, 2, "ivory")
    for x in (5, 50):
        cv.vline(x, 24, 8, "steel"); cv.vline(x + 1, 24, 8, "irondark")
    for (x, c) in ((8, "bottle"), (12, "bottle"), (16, "wine"), (44, "bottle")):
        cv.rect(x, 0, 3, 10, "seagreen" if c == "bottle" else "wine"); cv.set(x + 1, 0, "cork" if False else "bark")
    cv.ellipse(26, 12, 6, 3, "toast"); cv.ellipse(26, 11, 5, 2, "caramel")             # bread
    box(cv, 34, 5, 9, 2, 6, ["navy", "denimdark", "denim", "denimmid", "ivory", "white"], top_i=4, front_i=3)  # soup pot
    for x in (20, 23, 48):
        cv.rect(x, 14, 2, 3, "white")
    box(cv, 40, 13, 7, 3, 4, ["wine", "crimson", "coral", "pink", "pinklight", "white"], top_i=3, front_i=2)
    cv.vline(43, 13, 7, "gold")
    cv.outline("soot")
    save(cv, "party_table", (28, 31), (2, 18, 52, 13), SIL(0.8))


def birch_stump() -> None:
    cv = Canvas(18, 14)
    cylinder(cv, 9, 3, 7, 3, 7, RAMPS["birchbark"])
    cv.ellipse(9, 5, 6, 2, "sawdust"); cv.ellipse(9, 5, 3, 1, "woodlight")
    for (x, y) in ((4, 9), (12, 10), (7, 11)):
        cv.hline(x, y, 2, "slate")
    save(cv, "birch_stump", (9, 13), (2, 8, 14, 5), BLOB(0.6))


def woodpile() -> None:
    """Split birch logs stacked under a tin lean-to."""
    cv = Canvas(40, 30)
    box(cv, 1, 2, 38, 4, 2, TIN, top_i=4, front_i=3)
    for row in range(5):
        for k in range(9):
            x, y = 3 + k * 4 + (row % 2) * 2, 12 + row * 3
            if x > 35:
                continue
            cv.ellipse(x, y, 2, 1.4, "bone"); cv.set(x, y, "sawdust"); cv.set(x - 1, y + 1, "slate")
    cv.vline(1, 6, 24, "bark"); cv.vline(38, 6, 24, "bark")
    save(cv, "woodpile", (20, 29), (1, 22, 38, 7), SIL(0.7))


def fence_dacha(pid: str = "fence_dacha") -> None:
    """Grey picket fence, one tile."""
    cv = Canvas(16, 18)
    cv.hline(0, 7, 16, "ash"); cv.hline(0, 13, 16, "ash")
    for x in range(1, 16, 4):
        for y in range(3, 18):
            cv.set(x, y, "fog" if x % 8 == 1 else "silver"); cv.set(x + 1, y, "ash")
        cv.set(x, 2, "silver")
    save(cv, pid, (8, 17), (0, 14, 16, 3), NONE)


def dacha_gate() -> None:
    """Gate in the picket fence, open, hanging off a post."""
    cv = Canvas(32, 24)
    cv.vline(1, 2, 22, "bark"); cv.vline(2, 2, 22, "barkmid")
    cv.vline(29, 2, 22, "bark"); cv.vline(30, 2, 22, "barkmid")
    for x in range(3, 9, 3):                                     # the leaf, swung inward and edge-on
        for y in range(6, 22):
            cv.set(x, y, "silver"); cv.set(x + 1, y, "ash")
    cv.rect(24, 4, 5, 3, "navy")
    cv.set(26, 5, "white")
    save(cv, "dacha_gate", (16, 23), None, NONE)


def pech() -> None:
    """Whitewashed brick stove with a cooking niche and a bench on top."""
    cv = Canvas(48, 62)
    box(cv, 2, 6, 44, 12, 42, ["stone", "fog", "bone", "linen", "ivory", "white"], top_i=4.4, front_i=3.6)
    for y in range(20, 58, 6):
        for x in range(4, 46, 9):
            cv.set(x + (y // 6 % 2) * 4, y, "bone")
    cv.rect(12, 34, 18, 12, "soot")
    cv.ellipse(21, 36, 9, 4, "soot")
    cv.rect(14, 40, 14, 6, "ember" if False else "burntorange")
    cv.rect(16, 42, 10, 3, "amber")
    cv.rect(34, 44, 8, 6, "irondark")
    cv.rect(30, 4, 10, 4, "graphite")
    cv.rect(4, 6, 20, 4, "plaidred")                             # a folded blanket on the top bench
    save(cv, "pech", (24, 61), (2, 44, 44, 17), SIL(0.8))


def stairs_loft() -> None:
    """Steep timber stair to the loft, against the back wall."""
    cv = Canvas(32, 62)
    for k in range(10):
        y = 58 - k * 6
        box(cv, 6, y - 2, 20, 2, 3, RAMPS["wood"], top_i=6, front_i=4)
    for x in (4, 27):
        cv.line(x, 61, x, 2, "bark"); cv.line(x + 1, 61, x + 1, 2, "barkmid")
    cv.rect(4, 0, 24, 3, "trunkshadow")
    save(cv, "stairs_loft", (16, 61), (3, 46, 26, 15), SIL(0.6))


# keepsakes from the housewarming toast: tabletop items, placeable as furniture
def keepsake(pid: str) -> None:
    cv = Canvas(16, 14)
    if pid == "keepsake_cards":
        for k in range(3):
            cv.rect(3 + k * 3, 3 + k, 8, 10, "white"); cv.frame(3 + k * 3, 3 + k, 8, 10, "fog")
        cv.set(10, 7, "ink"); cv.set(11, 8, "ink"); cv.set(9, 8, "ink"); cv.set(10, 9, "ink")
        text(cv, 10, 10, "7", "ink")
    elif pid == "keepsake_clock":
        box(cv, 2, 4, 12, 2, 8, RAMPS["wood"], top_i=5, front_i=4)
        cv.ellipse(5, 9, 2.4, 2.4, "ivory"); cv.ellipse(11, 9, 2.4, 2.4, "ivory")
        cv.set(5, 8, "ink"); cv.set(11, 9, "ink"); cv.set(12, 9, "signalred")
        cv.rect(4, 2, 2, 2, "brass"); cv.rect(10, 3, 2, 1, "brass")
    elif pid == "keepsake_camera":
        cv.rect(3, 6, 10, 5, "silver"); cv.hline(3, 6, 10, "white"); cv.rect(3, 9, 10, 2, "slate")
        cv.ellipse(10, 8, 1.5, 1.5, "void"); cv.set(4, 7, "ink")
    elif pid == "keepsake_receipt":
        cv.rect(4, 1, 9, 12, "bark"); cv.rect(5, 2, 7, 10, "paper")
        for y in range(3, 11, 2):
            cv.hline(6, y, 5 - (y % 4 == 3), "ink")
        cv.ellipse(6, 13, 3, 1, "toast")
    else:  # keepsake_frame
        cv.rect(3, 1, 10, 12, "golddark"); cv.frame(3, 1, 10, 12, "gold")
        cv.rect(5, 3, 6, 8, "linen")
    cv.outline("soot")
    save(cv, pid, (8, 13), None, NONE)


# ======================================================================== Petya's cellar, Tolik's lockup
def rod_rack() -> None:
    """Dusty fishing rods in a wooden rack, a landing net, a bucket."""
    cv = Canvas(36, 52)
    box(cv, 2, 42, 32, 3, 6, RAMPS["wood"], top_i=5, front_i=3)
    for k in range(8):
        x = 4 + k * 4
        cv.line(x, 44, x + (k % 3) - 1, 2 + (k % 3) * 3, "bark" if k % 2 else "sepia")
        cv.set(x + 1, 30, "steel")
    cv.ellipse(30, 10, 5, 7, None)
    for y in range(3, 18):
        for x in range(25, 36):
            if ((x - 30) / 5.0) ** 2 + ((y - 10) / 7.0) ** 2 <= 1 and (x + y) % 2 == 0:
                cv.set(x, y, "fog")
    cv.line(30, 17, 30, 44, "bark")
    cylinder(cv, 8, 40, 4, 1.5, 7, RAMPS["tin"])
    save(cv, "rod_rack", (18, 51), (2, 44, 32, 7), SIL(0.6))


def gear_rack() -> None:
    """Steel racking behind the curtain: core drills in cases, vests, ammo tins, a battery crate."""
    cv = Canvas(48, 56)
    box(cv, 2, 2, 44, 4, 50, ["soot", "graphite", "gunsmoke", "stone", "coolgrey", "fog"], top_i=3, front_i=1.4)
    for sy in (18, 34, 50):
        cv.hline(3, sy, 42, "steel"); cv.hline(3, sy + 1, 42, "irondark")
    box(cv, 5, 9, 14, 2, 7, ["soot", "brassdark", "ochre", "amber", "signalyellow", "honey"], top_i=4, front_i=3)
    box(cv, 22, 9, 14, 2, 7, ["soot", "brassdark", "ochre", "amber", "signalyellow", "honey"], top_i=4, front_i=3)
    for k in range(3):                                           # vests on hangers
        x = 6 + k * 12
        cv.rect(x, 22, 9, 11, rstep(OLIVE, 2.6 + k * 0.4)); cv.rect(x + 3, 22, 3, 3, "soot")
        cv.hline(x, 26, 9, "mossdark")
    for k in range(5):                                           # ammo tins
        box(cv, 5 + k * 8, 42, 6, 2, 6, OLIVE, top_i=4, front_i=2.4)
        cv.set(7 + k * 8, 46, "hay")
    cv.outline("void")
    save(cv, "gear_rack", (24, 55), (2, 46, 44, 9), SIL(0.7))


def curtain_canvas() -> None:
    """Army canvas curtain on a wire, half drawn: the back room starts here."""
    cv = Canvas(48, 52)
    cv.hline(0, 1, 48, "steel")
    for x in range(0, 30):
        fold = (x // 3) % 2
        for y in range(2, 51):
            cv.set(x, y, rstep(OLIVE, 3.0 + fold * 0.8 - (y > 46) * 0.6))
        cv.set(x, 2, "steel")
    cv.rect(30, 2, 3, 49, "mossdark")
    save(cv, "curtain_canvas", (24, 51), None, NONE)


def battery_crate() -> None:
    """Petya's crate of drill batteries (also the quest pickup on the embankment)."""
    cv = Canvas(24, 18)
    box(cv, 2, 3, 20, 5, 9, OLIVE, top_i=4, front_i=2.4)
    text(cv, 5, 9, "12V", "hay")
    cv.rect(4, 3, 3, 2, "signalred"); cv.rect(17, 3, 3, 2, "ink")
    cv.hline(10, 3, 4, "steel")
    save(cv, "battery_crate", (12, 17), (2, 9, 20, 8), BLOB(0.6))


def generator() -> None:
    """The disputed generator: a red petrol genset on a tube frame."""
    cv = Canvas(32, 26)
    for (x0, y0, x1, y1) in ((2, 8, 2, 24), (29, 8, 29, 24), (2, 8, 29, 8), (2, 24, 29, 24)):
        cv.line(x0, y0, x1, y1, "irondark")
    box(cv, 5, 6, 22, 4, 10, ["oxblood", "maroon", "crimson", "signalred", "coral", "salmon"], top_i=4, front_i=3)
    cylinder(cv, 11, 17, 5, 2, 5, RAMPS["tin"])
    cv.rect(20, 18, 6, 4, "soot"); cv.set(21, 19, "signalyellow")
    save(cv, "generator", (16, 25), (2, 16, 28, 9), SIL(0.7))


def oil_drum() -> None:
    cv = Canvas(16, 22)
    cylinder(cv, 8, 1, 6.5, 2.5, 17, ["soot", "navy", "denimdark", "denim", "denimmid", "denimlight"])
    for y in (8, 14):
        cv.hline(2, y, 13, "navy")
    cv.set(6, 11, "rust"); cv.set(10, 17, "rust")
    save(cv, "oil_drum", (8, 21), (2, 16, 12, 5), BLOB(0.6))


def plates_lean() -> None:
    """Licence plates leaning against the wall, none of them from the same car."""
    cv = Canvas(24, 18)
    for k, (x, y) in enumerate(((2, 8), (6, 6), (11, 4))):
        cv.rect(x, y, 12, 9 - k, "white"); cv.frame(x, y, 12, 9 - k, "ink")
        for j in range(3):
            cv.rect(x + 2 + j * 3, y + 3, 2, 3 - (k == 2), "ink")
    cv.rect(1, 13, 22, 4, "graphite")
    save(cv, "plates_lean", (12, 17), None, NONE)


def bulb_hanging() -> None:
    """A bare bulb on a flex, hung from the ceiling (wall-layer prop)."""
    cv = Canvas(8, 24)
    cv.vline(4, 0, 18, "soot")
    cv.ellipse(4, 20, 2.5, 3, "lamplight"); cv.set(4, 20, "white")
    save(cv, "bulb_hanging", (4, 48), None, NONE, emissive=True, emissiveHours=[0, 24],
         lights=[{"x": 0, "y": -28, "radius": 64, "color": [1.0, 0.86, 0.6], "intensity": 0.9}])


def door_stairs() -> None:
    """Hotel stair door (wall prop): brown leatherette panel in a marble frame, a STAIRS plate."""
    cv = Canvas(28, 44)
    cv.rect(0, 4, 28, 40, "stone"); cv.frame(0, 4, 28, 40, "coolgrey")
    for y in range(8, 44):
        for x in range(3, 25):
            cv.set(x, y, rstep(["oxblood", "maroon", "sienna", "cinnamon", "caramel"], 2.4 + ((x - 3) % 7 == 0) * -0.8 + (y < 10) * 0.6))
    for (x, y) in ((6, 14), (13, 14), (20, 14), (6, 26), (13, 26), (20, 26)):
        cv.set(x, y, "brass")
    cv.rect(21, 28, 2, 4, "brass")
    cv.rect(6, 0, 16, 5, "navy"); text_center(cv, 14, 0, "STAIRS", "ivory")
    save(cv, "door_stairs", (14, 44), None, NONE)


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    turnstile(); station_gate_shut()
    vault_door_open(); vault_gate_open(); drill_rig(); keypad(); barbu_pouch()
    _cage("cash_cage_half", 0.5); _cage("cash_cage_empty", 0.0)
    alley_gate("alley_gate_chained", True); alley_gate("alley_gate_open", False)
    bld_dacha(); string_lights(); party_table(); birch_stump(); woodpile(); fence_dacha(); dacha_gate()
    pech(); stairs_loft(); door_stairs()
    for k in ("keepsake_cards", "keepsake_clock", "keepsake_camera", "keepsake_receipt", "keepsake_frame"):
        keepsake(k)
    rod_rack(); gear_rack(); curtain_canvas(); battery_crate(); generator(); oil_drum(); plates_lean(); bulb_hanging()
    van_liquor(); car_zhiguli(); car_militia(); police_barrier(); underpass_ramp(); bus_stop_dacha(); sign_tackle()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/endgame_props.png")
    sheet(items, out, scale=4, cols=6)
    print("wrote", len(items), "->", out)
