"""Instagram Notes props: the clinic's STAFF ONLY door, the cloning pod and the lab desk in the back room,
and the picket outside (folding table with rifles, three crossed-out hand-painted signs).

Same rules as props_interior: light from the upper left, 3/4 view (top faces above front faces), palette names
only. Free-standing pieces are anchored at the bottom centre (feet); wall pieces at the floor line.

Run:  python3 props_instagram.py [preview.png]
"""
from __future__ import annotations

from pix import Canvas, RAMPS, rstep, write_prop
from shapes import box, cylinder, text_center

OUT: list[tuple[str, Canvas]] = []

BLOB = lambda s=1.0: {"mode": "blob", "scale": s}
NONE = {"mode": "none"}
STEEL = RAMPS["metal"]
CLINIC_WHITE = ["coolgrey", "fog", "mist", "frost", "white"]
GLASS = ["deepwater", "harbor", "lagoon", "seafoam", "foam"]
FLUID = ["pinedark", "emerald", "jade", "seagreen", "mint"]
TABLE_TOP = ["graphite", "cinder", "warmgrey", "putty", "stucco"]
CARDBOARD = ["umber", "toast", "tan", "biscuit", "sand"]


def save(cv, pid, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


# ------------------------------------------------------------------ the back room
def door_staff():
    """STAFF ONLY door (wall prop): a scuffed grey steel door with a wired-glass slot and a keypad
    beside it. It has always been there. Nobody has ever seen it open."""
    cv = Canvas(30, 44)
    cv.rect(0, 4, 26, 40, "coolgrey"); cv.frame(0, 4, 26, 40, "steeldark")       # frame
    for y in range(6, 44):
        for x in range(2, 24):
            v = 2.6 - (x - 2) * 0.05 + (y < 8) * 0.7 + (((x * 7 + y * 3) % 31) == 0) * -0.9
            cv.set(x, y, rstep(["gunsmoke", "stone", "coolgrey", "fog", "mist"], v))
    cv.vline(2, 6, 38, "steeldark")
    # wired-glass slot
    cv.rect(8, 11, 10, 8, "windowdark"); cv.frame(8, 11, 10, 8, "steeldark")
    for x in range(9, 17, 3):
        cv.vline(x, 12, 6, "slate")
    cv.hline(9, 15, 8, "slate")
    cv.set(10, 12, "windowlight"); cv.set(11, 12, "window")
    # STAFF ONLY plate
    cv.rect(2, 21, 23, 15, "white"); cv.frame(2, 21, 23, 15, "signalred")
    text_center(cv, 14, 23, "STAFF", "signalred")
    text_center(cv, 14, 29, "ONLY", "signalred")
    # lever handle and a kick plate
    cv.rect(19, 37, 3, 1, "chrome"); cv.set(19, 38, "steel")
    cv.rect(3, 40, 20, 4, "lead"); cv.hline(3, 40, 20, "steel")
    # keypad on the wall to the right
    cv.rect(26, 22, 4, 7, "graphite"); cv.frame(26, 22, 4, 7, "coal")
    for y in (24, 26):
        cv.set(27, y, "fog"); cv.set(28, y, "fog")
    cv.set(27, 23, "signalred")
    save(cv, "door_staff", (13, 44), None, NONE)


def clone_pod():
    """The cloning pod: a tall steel capsule with a glass front full of green fluid, hoses down to a
    humming base, a vial slot, and THE dial (set to adult)."""
    cv = Canvas(34, 58)
    # base plinth
    box(cv, 2, 46, 30, 4, 7, STEEL, top_i=4, front_i=2)
    cv.hline(5, 54, 24, "neongreen")                                             # glow strip
    cv.set(4, 54, "emerald"); cv.set(29, 54, "emerald")
    # capsule body: a steel cylinder with a domed cap
    cylinder(cv, 17, 4, 12, 4, 40, STEEL, cap=True)
    cv.ellipse(17, 6, 9, 3, "chrome"); cv.ellipse(17, 6, 6, 2, "silver")
    # glass window with fluid, bubbles and a dark shape you'd rather not look at
    for y in range(12, 42):
        for x in range(9, 26):
            edge = abs(x - 17) / 8.5
            if edge > 1:
                continue
            v = 3.2 - edge * 1.6 - (y - 12) * 0.02 + (x < 13) * 0.8
            cv.set(x, y, rstep(FLUID, v))
    cv.frame(8, 11, 19, 32, "steeldark")
    for (x, y) in ((12, 15), (20, 19), (14, 24), (19, 30), (13, 35), (21, 37), (16, 20)):
        cv.set(x, y, "mint"); cv.set(x, y - 1, "foam")
    cv.vline(10, 13, 26, "seafoam")                                              # glass glint
    cv.vline(11, 13, 10, "foam")
    cv.ellipse(18, 27, 3, 7, "pinedark"); cv.ellipse(18, 19, 2, 2, "pinedark")  # silhouette
    # hoses into the base
    for (x0, c) in ((5, "coal"), (29, "coal")):
        cv.vline(x0, 18, 28, c)
        cv.vline(x0 + (1 if x0 < 17 else -1), 18, 28, "graphite")
    # control strip: vial slot, the dial, two lamps
    cv.rect(11, 47, 12, 4, "graphite"); cv.frame(11, 47, 12, 4, "coal")
    cv.rect(12, 48, 3, 2, "soot"); cv.set(13, 48, "neoncyan")                   # vial slot
    cv.ellipse(19, 49, 2, 1, "silver"); cv.set(20, 48, "signalred")             # dial
    cv.set(9, 48, "neongreen"); cv.set(25, 48, "signalyellow")
    save(cv, "clone_pod", (17, 57), (4, 46, 26, 11), BLOB(1.4))


def lab_desk():
    """Lab desk: a beige CRT showing a helix, a keyboard, a stack of forms and a mug with a cartoon sperm."""
    cv = Canvas(40, 34)
    box(cv, 1, 16, 38, 6, 10, ["coolgrey", "stone", "fog", "mist", "frost"], top_i=3, front_i=2)
    cv.rect(3, 27, 3, 6, "steeldark"); cv.rect(34, 27, 3, 6, "steeldark")       # legs
    cv.rect(22, 23, 12, 8, "stone"); cv.frame(22, 23, 12, 8, "gunsmoke")        # drawer unit
    cv.hline(26, 26, 4, "steeldark"); cv.hline(26, 29, 4, "steeldark")
    # CRT monitor
    box(cv, 5, 2, 18, 3, 13, ["umber", "toast", "biscuit", "sand", "cream"], top_i=3, front_i=3)
    cv.rect(7, 6, 14, 9, "night"); cv.frame(7, 6, 14, 9, "toast")
    for i in range(12):                                                          # a double helix
        y = 7 + (i % 7)
        cv.set(8 + i, 7 + abs(6 - (i * 2) % 12) // 2 + 1, "neongreen")
        cv.set(8 + i, 13 - abs(6 - (i * 2) % 12) // 2, "neoncyan")
    cv.rect(11, 18, 6, 1, "toast")                                               # stand
    # keyboard
    cv.rect(4, 20, 14, 3, "biscuit"); cv.hline(4, 22, 14, "toast")
    for x in range(5, 17, 2):
        cv.set(x, 21, "cream")
    # forms
    cv.rect(26, 17, 8, 5, "white"); cv.hline(26, 21, 8, "fog")
    cv.hline(27, 18, 5, "slate"); cv.hline(27, 20, 4, "slate")
    # the mug: white, a little cartoon sperm swimming on it
    cv.rect(20, 14, 5, 6, "white"); cv.vline(20, 14, 6, "frost"); cv.hline(20, 19, 5, "fog")
    cv.set(25, 15, "white"); cv.set(26, 16, "white"); cv.set(25, 17, "white")    # handle
    cv.ellipse(21.6, 13.6, 2, 0.6, "sepia")                                      # coffee
    cv.set(22, 16, "skydeep"); cv.set(23, 16, "skydeep"); cv.set(22, 17, "skydeep")
    cv.set(21, 17, "skymid"); cv.set(20, 18, "skymid")                           # tail
    save(cv, "lab_desk", (20, 33), (2, 16, 36, 16), BLOB(1.2))


# ------------------------------------------------------------------ the picket
def rifle(cv, x, y, h=18, lean=1):
    """A rifle standing on its butt and leaning on the table: wooden stock, steel barrel, curved magazine."""
    for i in range(h):
        xx = x + lean * (i // 4)
        yy = y + h - 1 - i
        if i < 6:                                              # stock, two px wide
            cv.set(xx, yy, "woodlight" if i < 5 else "woodmid"); cv.set(xx + 1, yy, "wood")
        elif i < 11:                                           # receiver
            cv.set(xx, yy, "graphite"); cv.set(xx + 1, yy, "soot")
        else:                                                  # barrel
            cv.set(xx, yy, "steel" if i % 3 else "lead")
    mx = x + lean * (8 // 4) + (2 if lean > 0 else -1)
    cv.set(mx, y + h - 9, "soot"); cv.set(mx, y + h - 8, "soot"); cv.set(mx + lean, y + h - 7, "soot")


def protest_table():
    """Folding picket table: thermos, pamphlet stacks, a rosary, and two rifles leaning on the front."""
    cv = Canvas(46, 32)
    box(cv, 2, 10, 42, 5, 3, TABLE_TOP, top_i=3, front_i=2)
    cv.line(6, 18, 3, 29, "steeldark"); cv.line(40, 18, 43, 29, "steeldark")  # folding legs
    cv.line(7, 18, 10, 29, "steel"); cv.line(39, 18, 36, 29, "steel")
    # a cloth draped over the front with a cross
    cv.rect(10, 18, 26, 7, "ivory"); cv.hline(10, 24, 26, "linen")
    cv.vline(22, 19, 5, "crimson"); cv.hline(20, 20, 5, "crimson")
    # thermos and a cup
    cylinder(cv, 9, 1, 2.5, 1, 10, ["navy", "indigo", "denimmid", "periwinkle", "frost"])
    cv.rect(7, 1, 5, 2, "silver")
    cylinder(cv, 14, 8, 1.5, 0.6, 3, ["fog", "mist", "white", "white", "white"])
    # pamphlet stacks
    for (x, c, sh) in ((19, "white", "fog"), (25, "salmon", "coral"), (31, "white", "fog")):
        cv.rect(x, 8, 5, 4, c); cv.hline(x, 11, 5, sh); cv.hline(x + 1, 9, 3, "slate")
    cv.set(37, 10, "bark"); cv.set(38, 9, "bark"); cv.set(39, 10, "gold")       # rosary
    rifle(cv, 12, 9, 22, lean=1)
    rifle(cv, 33, 9, 22, lean=-1)
    save(cv, "protest_table", (23, 31), (2, 10, 42, 10), BLOB(1.4))


def _sign(pid: str, board: list[str], old: list[tuple[str, str]], new: list[tuple[str, str]], tilt: int = 0,
          keep: tuple[str, ...] = ()):
    """A hand-painted picket sign on a stick: the old words struck through, the new ones painted over."""
    cv = Canvas(30, 38)
    cv.rect(14, 20, 2, 18, "woodmid"); cv.vline(14, 20, 18, "wood")             # stick
    cv.rect(0, 1, 30, 21, board[2]); cv.frame(0, 1, 30, 21, board[0])
    cv.hline(1, 2, 28, board[3]); cv.vline(1, 2, 19, board[3])
    rows = len(old) + len(new)
    y0 = 2 + (19 - rows * 6) // 2 + 1
    for (i, (word, c)) in enumerate(old):
        y = y0 + i * 6
        text_center(cv, 15, y, word, c)
        w = len(word) * 4
        if word not in keep:
            cv.line(15 - w // 2 - 1, y + 3, 15 + w // 2, y + 1, "coal")          # struck through
    for (i, (word, c)) in enumerate(new):
        y = y0 + (len(old) + i) * 6
        text_center(cv, 15 + tilt, y, word, c)
    save(cv, pid, (15, 37), (12, 32, 6, 5), BLOB(0.6))


def protest_signs():
    paper = ["sepia", "toast", "linen", "plaster"]
    card = CARDBOARD[:2] + CARDBOARD[3:]
    _sign("protest_sign_pray", paper, [("PRAY", "skydeep")], [("ARM UP", "signalred")])
    _sign("protest_sign_honk", card, [("HONK", "navy")], [("DUCK", "signalred")], tilt=1)
    _sign("protest_sign_life", paper, [("PRO", "pine"), ("LIFE", "pine")], [("AMMO", "signalred")], keep=("PRO",))


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    door_staff(); clone_pod(); lab_desk(); protest_table(); protest_signs()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/instagram_props.png")
    sheet(items, out, scale=5, cols=4, bg=(110, 110, 116))
    print("wrote", len(items), "->", out)
