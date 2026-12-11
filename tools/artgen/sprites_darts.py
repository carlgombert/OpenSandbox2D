"""BAR DARTS minigame art (Ui/Minigames/DartsScreen): the Como Tap dartboard wall and the two darts.

The stage is the board on the back wall seen straight on: a bristle board in its black number ring, mounted on a
round cork surround on dark panelling, an old string of bulbs across the top, and the pockmarks of every dart
anyone at Como has ever missed with. The board is drawn from the same proportions the rules score with
(Minigames/DartBoard.cs): BOARD_R pixels is the outside of the double ring, the centre is (CX, CY). Keep both in
step with DartsScreen.BoardScale / BoardCx / BoardCy. Light from the upper left. Palette names only.

Run:  python3 sprites_darts.py [preview.png]
"""
from __future__ import annotations

import math
import sys
from pathlib import Path

from pix import Canvas, RAMPS, bayer, hash2, rstep, sheet, write_sprite

OUT: list[tuple[str, Canvas]] = []

STAGE_W, STAGE_H = 168, 112
CX, CY = 84, 57
BOARD_R = 37.0                  # outside of the double ring, in pixels (DartsScreen.BoardScale)

# DartBoard.cs, in board units
BULL, OUTER_BULL = 0.037, 0.094
TREBLE_IN, TREBLE_OUT = 0.582, 0.629
DOUBLE_IN = 0.953
SURROUND = 1.28
ORDER = [20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5]

DIGITS = {
    "0": ["111", "101", "101", "101", "111"],
    "1": ["010", "110", "010", "010", "111"],
    "2": ["111", "001", "111", "100", "111"],
    "3": ["111", "001", "011", "001", "111"],
    "4": ["101", "101", "111", "001", "001"],
    "5": ["111", "100", "111", "001", "111"],
    "6": ["111", "100", "111", "101", "111"],
    "7": ["111", "001", "010", "010", "010"],
    "8": ["111", "101", "111", "101", "111"],
    "9": ["111", "101", "111", "001", "111"],
}


def save(cv: Canvas, sid: str) -> None:
    write_sprite(cv, sid)
    OUT.append((sid, cv))


def light(x: float, y: float) -> float:
    """-1 (shadowed, lower right) .. 1 (lit, upper left) across the board face."""
    return max(-1.0, min(1.0, (-(x - CX) - (y - CY)) / (BOARD_R * 1.6)))


# ---------------------------------------------------------------------- the wall

def wall(cv: Canvas) -> None:
    """Vertical tongue-and-groove panelling, dark with bar smoke, warmer under the bulbs."""
    wood = RAMPS["darkwood"]                                   # soot .. woodmid
    for y in range(STAGE_H):
        for x in range(STAGE_W):
            plank = x // 9
            seam = x % 9 == 0
            grain = hash2(plank, y // 3, 71) * 0.6 + hash2(x, y, 72) * 0.25
            glow = max(0.0, 1.0 - y / 46.0) * 1.3              # the bulbs warm the top
            v = 1.6 + grain + glow + (0.4 if plank % 3 == 1 else 0.0) - y / STAGE_H * 0.6
            v += (bayer(x, y) - 0.5) * 0.7
            c = rstep(wood, v)
            if seam:
                c = "coal"
            elif x % 9 == 1:
                c = rstep(wood, v + 0.8)                       # the groove's lit lip
            cv.set(x, y, c)
    # a skirting rail low down
    for x in range(STAGE_W):
        cv.set(x, STAGE_H - 9, "bark")
        cv.set(x, STAGE_H - 8, "barkmid" if (x + 1) % 7 else "barklight")
        cv.set(x, STAGE_H - 7, "trunkshadow")


def bulbs(cv: Canvas) -> None:
    """A sagging string of coloured bulbs across the top, each with a little halo on the wood."""
    colours = ["amber", "neonpink", "lamplight", "neonblue", "honey", "coral", "neongreen"]
    pts = []
    for x in range(-2, STAGE_W + 3):
        sag = 5 + 4 * math.sin((x + 10) / STAGE_W * math.pi * 2.0) ** 2
        y = int(round(sag))
        pts.append((x, y))
        cv.set(x, y, "coal")
    for i, x in enumerate(range(6, STAGE_W - 2, 15)):
        y = dict(pts)[x] + 1
        c = colours[i % len(colours)]
        for dy in range(-3, 6):
            for dx in range(-4, 5):
                d = math.hypot(dx, dy - 1.5)
                if 2.2 < d < 4.6 and bayer(x + dx, y + dy) < 0.32 - d * 0.05:
                    cv.set(x + dx, y + dy, "toast")
        cv.set(x, y, "graphite")                               # the socket
        cv.rect(x - 1, y + 1, 3, 3, c)
        cv.set(x, y + 4, c)
        cv.set(x - 1, y + 1, "white")                          # glint


def pockmarks(cv: Canvas) -> None:
    """Missed darts: little dark holes, thickest just outside the surround (Peter has been practising)."""
    for i in range(140):
        a = hash2(i, 3, 91) * math.tau
        r = BOARD_R * (SURROUND + 0.05 + hash2(i, 5, 92) ** 2 * 1.2)
        x = int(round(CX + math.cos(a) * r))
        y = int(round(CY + math.sin(a) * r * 0.95))
        if 0 <= x < STAGE_W and 12 <= y < STAGE_H - 10:
            cv.set(x, y, "coal")
            if hash2(i, 7, 93) < 0.4:
                cv.set(x + 1, y, "soot")


# ---------------------------------------------------------------------- the board

def surround(cv: Canvas) -> None:
    """The round cork backboard a little bigger than the board, with a dark rim."""
    rr = BOARD_R * SURROUND + 6
    for y in range(STAGE_H):
        for x in range(STAGE_W):
            d = math.hypot(x - CX, y - CY)
            if d > rr:
                continue
            if d > rr - 1.2:
                cv.set(x, y, "coal")
                continue
            l = light(x, y)
            v = 2.6 + l * 1.4 + (hash2(x, y, 33) - 0.5) * 1.6 + (bayer(x, y) - 0.5) * 0.8
            cv.set(x, y, rstep(["umber", "sepia", "toast", "tan", "caramel"], v))
            if hash2(x, y, 34) < 0.05:
                cv.set(x, y, "soildark")                       # old holes in the cork


def board(cv: Canvas) -> None:
    for y in range(STAGE_H):
        for x in range(STAGE_W):
            bx, by = (x + 0.5 - CX) / BOARD_R, (y + 0.5 - CY) / BOARD_R
            r = math.hypot(bx, by)
            if r > SURROUND:
                continue
            l = light(x, y)
            shade = 1 if l + (bayer(x, y) - 0.5) * 0.5 > 0.35 else -1 if l + (bayer(x, y) - 0.5) * 0.5 < -0.45 else 0
            if r > 1.0:
                # the black number ring
                cv.set(x, y, "coal" if shade < 1 else "soot")
                continue
            deg = (math.degrees(math.atan2(bx, -by)) + 360.0) % 360.0
            seg = int((deg + 9.0) // 18.0) % 20
            dark = seg % 2 == 0                                # the 20 is a dark wedge
            if r <= BULL:
                c = ["maroon", "crimson", "signalred"][shade + 1]
            elif r <= OUTER_BULL:
                c = ["thicket", "emerald", "jade"][shade + 1]
            elif TREBLE_IN <= r <= TREBLE_OUT or r >= DOUBLE_IN:
                c = (["maroon", "crimson", "signalred"] if dark else ["thicket", "emerald", "jade"])[shade + 1]
            else:
                c = (["coal", "soot", "graphite"] if dark else ["tan", "biscuit", "linen"])[shade + 1]
                # sisal fibre: a faint speckle, more worn round the treble 20
                if hash2(x, y, 51) < 0.08:
                    c = "graphite" if dark else "sand"
            cv.set(x, y, c)
    wires(cv)
    numbers(cv)


def wires(cv: Canvas) -> None:
    """The spider: ring wires on the band edges and radial wires between wedges, a lit steel line."""
    for rad in (OUTER_BULL, TREBLE_IN, TREBLE_OUT, DOUBLE_IN, 1.0):
        n = int(BOARD_R * rad * 7) + 12
        for i in range(n):
            a = i / n * math.tau
            x = int(math.floor(CX + math.sin(a) * BOARD_R * rad))
            y = int(math.floor(CY - math.cos(a) * BOARD_R * rad))
            if rad >= 0.5 and hash2(x, y, 61) < 0.35:
                continue                                       # thin wire: broken up so the colours read
            cv.set(x, y, "chrome" if light(x, y) > 0.1 else "steel")
    for k in range(20):
        a = math.radians(k * 18 + 9)
        for t in range(int(BOARD_R * OUTER_BULL) + 1, int(BOARD_R) + 1, 2):
            x = int(math.floor(CX + math.sin(a) * t))
            y = int(math.floor(CY - math.cos(a) * t))
            cv.set(x, y, "steel" if light(x, y) > 0.1 else "lead")


def numbers(cv: Canvas) -> None:
    """The wire numbers round the outside, upright, in the middle of their wedges."""
    rad = BOARD_R * (1.0 + SURROUND) / 2.0
    for k, n in enumerate(ORDER):
        a = math.radians(k * 18)
        s = str(n)
        w = len(s) * 4 - 1
        x0 = int(round(CX + math.sin(a) * rad - w / 2.0))
        y0 = int(round(CY - math.cos(a) * rad - 2.5))
        for i, ch in enumerate(s):
            for gy, row in enumerate(DIGITS[ch]):
                for gx, bit in enumerate(row):
                    if bit == "1":
                        cv.set(x0 + i * 4 + gx, y0 + gy, "bone" if n == 20 else "silver")


def stage() -> Canvas:
    cv = Canvas(STAGE_W, STAGE_H)
    wall(cv)
    pockmarks(cv)
    bulbs(cv)                       # the string runs behind the board
    surround(cv)
    board(cv)
    return cv


# ---------------------------------------------------------------------- darts

def dart(flight: list[str]) -> Canvas:
    """A dart stuck in the board, tip at (1, 9): barrel up and to the right, flights spread at the top."""
    cv = Canvas(7, 10)
    cv.set(1, 9, "lead")                                       # tip, in the cork
    cv.set(1, 8, "steel")
    cv.set(2, 7, "chrome")
    cv.set(2, 6, "steelight")
    cv.set(3, 6, "steel")                                      # knurled barrel
    cv.set(3, 5, "iron")
    cv.set(4, 4, "graphite")                                   # shaft
    # flights: a crossed pair, one edge-on
    lo, mid, hi = flight
    for (x, y, c) in [(4, 3, mid), (5, 3, hi), (6, 3, mid), (5, 2, hi), (5, 1, hi), (6, 2, mid),
                      (4, 2, lo), (3, 2, lo), (5, 0, mid), (6, 1, lo), (6, 4, lo)]:
        cv.set(x, y, c)
    return cv


def main() -> None:
    save(stage(), "mg_darts_stage")
    save(dart(["navy", "neonblue", "sky"]), "mg_darts_dart")
    save(dart(["maroon", "signalred", "coral"]), "mg_darts_dart_peter")
    if len(sys.argv) > 1:
        sheet(OUT, Path(sys.argv[1]), scale=4, cols=3)


if __name__ == "__main__":
    main()
