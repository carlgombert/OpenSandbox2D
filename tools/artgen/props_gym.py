"""RecWell gym props: squat rack, leg press, bench, dumbbell rack, treadmill, cable tower, wall mirror, banner.

Same rules as props_interior: light from the upper left, 3/4 view (top faces above front faces), palette names
only. Free-standing pieces are anchored at the bottom centre (feet); wall pieces at the floor line.

Run:  python3 props_gym.py [preview.png]
"""
from __future__ import annotations

from pix import Canvas, RAMPS, rstep, write_prop
from shapes import box, text_center

OUT: list[tuple[str, Canvas]] = []

BLOB = lambda s=1.0: {"mode": "blob", "scale": s}
NONE = {"mode": "none"}
STEEL = RAMPS["metal"]                                       # soot .. chrome
FRAME = ["coal", "soot", "graphite", "irondark", "lead", "iron"]
PAD = ["oxblood", "burgundy", "maroon", "crimson", "brickmid"]
RUBBER = ["coal", "soot", "graphite", "charcoal", "asphalt", "gunmetal"]


def save(cv, pid, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


def plate(cv: Canvas, x: int, y: int, h: int, rim: str = "crimson") -> None:
    """A bumper plate seen edge-on: a tall dark slab with a coloured rim stripe."""
    cv.rect(x, y, 3, h, "soot")
    cv.vline(x, y, h, "graphite")
    cv.vline(x + 1, y + 1, h - 2, rim)
    cv.set(x + 1, y, "charcoal"); cv.set(x + 1, y + h - 1, "coal")


def barbell(cv: Canvas, x0: int, x1: int, y: int, plate_h: int = 10) -> None:
    cv.hline(x0, y, x1 - x0 + 1, "chrome")
    cv.hline(x0, y + 1, x1 - x0 + 1, "steel")
    for x in (x0 + 1, x1 - 3):
        plate(cv, x, y - plate_h // 2 + 1, plate_h)


def upright(cv: Canvas, x: int, y0: int, y1: int) -> None:
    cv.vline(x, y0, y1 - y0, "iron")
    cv.vline(x + 1, y0, y1 - y0, "irondark")
    for y in range(y0 + 3, y1 - 2, 3):                       # the hole pattern
        cv.set(x + 1, y, "soot")


def squat_rack():
    cv = Canvas(44, 50)
    # rubber platform with a wooden centre strip
    box(cv, 1, 38, 42, 8, 3, RUBBER, top_i=3, front_i=2)
    cv.rect(12, 38, 20, 8, rstep(RAMPS["wood"], 4)); cv.hline(12, 41, 20, rstep(RAMPS["wood"], 3))
    # back uprights peek above the front ones; crossbars at the top
    for x in (5, 37):
        upright(cv, x, 3, 40)
        upright(cv, x, 10, 46)
    cv.rect(5, 3, 34, 2, "iron"); cv.hline(5, 4, 34, "irondark")
    cv.rect(5, 10, 34, 2, "lead"); cv.hline(5, 11, 34, "irondark")
    # safety arms and J-hooks
    for x in (3, 39):
        cv.rect(x, 32, 3, 1, "steel")
    cv.set(4, 23, "signalyellow"); cv.set(39, 23, "signalyellow")
    barbell(cv, 0, 43, 22, 12)
    save(cv, "gym_squat_rack", (22, 49), (2, 38, 40, 10), BLOB(1.3))


def leg_press():
    cv = Canvas(48, 36)
    box(cv, 2, 27, 44, 4, 4, FRAME, top_i=4, front_i=2)          # base frame
    # the two sled rails at 45 degrees
    cv.line(16, 27, 40, 5, "iron"); cv.line(17, 28, 41, 6, "irondark")
    cv.line(20, 27, 44, 5, "iron"); cv.line(21, 28, 45, 6, "irondark")
    # the sled with plates loaded on both horns
    box(cv, 30, 6, 12, 4, 9, STEEL, top_i=5, front_i=3)
    for x in (27, 43):
        plate(cv, x, 6, 12, "navy")
    # the seat and the reclined back pad
    box(cv, 4, 19, 12, 5, 4, PAD, top_i=3, front_i=2)
    for k in range(8):
        cv.hline(5 + k // 2, 18 - k, 6, rstep(PAD, 3 if k % 3 else 2))
    cv.hline(5, 26, 3, "soot")
    save(cv, "gym_leg_press", (24, 35), (2, 22, 44, 13), BLOB(1.3))


def bench_press():
    cv = Canvas(38, 34)
    # long bench seen end-on from the head: pad on legs
    box(cv, 12, 10, 14, 15, 4, PAD, top_i=3, front_i=2)
    for x in (13, 24):
        cv.rect(x, 29, 2, 4, "irondark")
    cv.hline(12, 32, 14, "soot")
    # uprights at the head end, bar racked
    for x in (8, 28):
        upright(cv, x, 1, 15)
    barbell(cv, 0, 37, 5, 10)
    save(cv, "gym_bench_press", (19, 33), (8, 14, 22, 19), BLOB(1.1))


def dumbbell_rack():
    cv = Canvas(52, 24)
    box(cv, 1, 10, 50, 5, 7, FRAME, top_i=4, front_i=2)
    cv.hline(2, 18, 48, "steel")                               # lower tier rail
    colors = ("crimson", "navy", "jade", "signalyellow", "slate", "burntorange")
    for i in range(6):
        x = 3 + i * 8
        c = colors[i]
        for (dx, dy) in ((0, 6), (0, 17)):
            cv.rect(x + dx, dy, 2, 4, c); cv.rect(x + dx + 5, dy, 2, 4, c)
            cv.hline(x + dx + 2, dy + 2, 3, "chrome")
            cv.set(x + dx, dy, "white" if c == "signalyellow" else "silver")
    save(cv, "gym_dumbbell_rack", (26, 23), (1, 10, 50, 13), BLOB(1.2))


def treadmill():
    cv = Canvas(26, 40)
    # deck and belt running toward the viewer
    box(cv, 3, 12, 20, 22, 4, ["coal", "soot", "graphite", "gunmetal", "steeldark", "stone"], top_i=2, front_i=3,
        top_tex=lambda x, y: "charcoal" if 3 <= x <= 16 and y % 4 else ("graphite" if 3 <= x <= 16 else None))
    # handrails and console at the head end
    for x in (3, 22):
        cv.vline(x, 3, 12, "steel"); cv.vline(x + 1, 3, 12, "irondark")
    box(cv, 2, 1, 22, 3, 4, STEEL, top_i=5, front_i=3)
    cv.rect(9, 5, 8, 2, "abyss"); cv.hline(10, 5, 3, "neongreen"); cv.set(14, 6, "signalred")
    save(cv, "gym_treadmill", (13, 39), (3, 14, 20, 24), BLOB(1.0))


def cable_tower():
    cv = Canvas(38, 52)
    box(cv, 1, 44, 36, 4, 3, RUBBER, top_i=3, front_i=2)       # base plate
    for x in (3, 31):
        box(cv, x, 3, 4, 3, 42, FRAME, top_i=4, front_i=3)
    box(cv, 3, 1, 32, 3, 3, FRAME, top_i=5, front_i=3)         # top beam
    # the weight stack in a guarded column
    for y in range(18, 42, 2):
        cv.hline(13, y, 12, "graphite"); cv.hline(13, y + 1, 12, "soot")
    cv.vline(18, 8, 34, "chrome")
    cv.rect(13, 29, 12, 1, "signalred")                         # the selector pin
    # pulleys and cables down to two handles
    for x in (7, 30):
        cv.ellipse(x + 0.5, 9.5, 2, 2, "steel"); cv.set(x, 9, "chrome")
        cv.line(x, 12, x + (3 if x < 18 else -3), 30, "fog")
        cv.rect(x + (2 if x < 18 else -4), 30, 3, 2, "crimson")
    save(cv, "gym_cable_tower", (19, 51), (1, 42, 36, 9), BLOB(1.2))


def mirror_gym():
    """A wide wall mirror (wall prop): the whole point of a gym."""
    cv = Canvas(64, 30)
    cv.rect(0, 0, 64, 28, "steel")
    for y in range(1, 27):
        for x in range(1, 63):
            v = 5.0 - y * 0.06 + (((x + y * 2) % 23) < 3) * 1.6 + (((x + y * 2) % 23) == 4) * 0.8
            cv.set(x, y, rstep(["coolgrey", "fog", "mist", "frost", "silver", "white", "white"], v))
    cv.hline(0, 27, 64, "lead")
    cv.rect(0, 28, 64, 2, "graphite")
    save(cv, "gym_mirror", (32, 33), None, NONE)


def banner_recwell():
    """Maroon-and-gold wall banner (wall prop)."""
    cv = Canvas(34, 26)
    cv.rect(0, 0, 34, 22, "maroon")
    cv.hline(0, 0, 34, "crimson")
    cv.frame(1, 1, 32, 20, "gold")
    text_center(cv, 17, 5, "THE REC", "gold")
    text_center(cv, 17, 12, "GO HARD", "cream")
    for x in range(0, 34, 4):                                  # swallowtail fringe
        cv.set(x + 1, 22, "maroon"); cv.set(x + 2, 22, "maroon"); cv.set(x + 2, 23, "maroon")
    save(cv, "gym_banner", (17, 32), None, NONE)


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    squat_rack(); leg_press(); bench_press(); dumbbell_rack(); treadmill(); cable_tower(); mirror_gym(); banner_recwell()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/gym.png")
    sheet(items, out, scale=4, cols=4, bg=(110, 110, 116))
    print("wrote", len(items), "->", out)
