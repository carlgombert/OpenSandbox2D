"""Gun Store interior props: glass weapons counter, wall gun racks, steel gun safe, ammo crates, range target.

Run: python3 props_gunshop.py [preview.png]
"""
from __future__ import annotations

import math
from pathlib import Path

from pix import Canvas, RAMPS, bayer, hash2, rstep, write_prop
from shapes import box

OUT: list[tuple[str, Canvas]] = []

BLOB = lambda s=1.0: {"mode": "blob", "scale": s}
NONE = {"mode": "none"}

WOOD = RAMPS["wood"]
DARKWOOD = RAMPS["darkwood"]
METAL = RAMPS["metal"]
OLIVE = ["pinedark", "thicket", "pine", "slategreen", "oxidized", "sage"]
GLASS = RAMPS["glass"]


def save(cv: Canvas, pid: str, anchor: tuple[int, int], hitbox=None, shadow=None, **extra) -> None:
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


def gun_counter() -> None:
    """Glass-topped weapons display counter with racked pistols, ammo boxes & brass cash register.

    Bound in content/data/vendors.json as the gun store vendor prop.
    64x30 px (4 tiles wide), anchored near front-bottom so actors behind the counter sort cleanly behind it.
    """
    cv = Canvas(64, 30)
    # dark wood body + steel kickplate
    for y in range(13, 29):
        for x in range(1, 63):
            v = 2.6 + math.sin(y * 1.1) * 0.35 + (hash2(x, y, 13) - 0.5) * 0.45
            if x < 3:
                v += 0.7
            elif x > 60:
                v -= 0.8
            cv.set(x, y, rstep(DARKWOOD, v))
    cv.frame(1, 13, 62, 16, "soot")
    # recessed lower wooden front panels
    for px in (5, 22, 39):
        cv.rect(px, 19, 14, 7, "bark")
        cv.frame(px, 19, 14, 7, "trunkshadow")
        cv.hline(px + 1, 20, 12, "wood")
    # steel kickplate at floor edge
    cv.rect(2, 26, 60, 2, "irondark")
    cv.hline(2, 26, 60, "steel")

    # glass front vitrine strip (rows 13..18) showing small items inside
    cv.rect(4, 13, 42, 6, "windowdark")
    cv.frame(4, 13, 42, 6, "brass")
    cv.hline(5, 14, 40, "harbor")
    cv.hline(5, 17, 40, "wood")  # display tray
    # little green ammo boxes & handgun silhouettes visible through front glass
    cv.rect(8, 15, 5, 2, "olive")
    cv.rect(14, 15, 4, 2, "brass")
    cv.hline(23, 15, 6, "coal")
    cv.set(23, 16, "bark")
    cv.hline(34, 15, 7, "steel")
    cv.set(34, 16, "bark")
    # diagonal glass glint
    for i in range(4):
        cv.set(10 + i, 14 + i, "frost")
        cv.set(29 + i, 14 + i, "frost")

    # top surface (rows 4..12): wood rim + glass display top (x 2..46) + solid wood register pad (x 47..62)
    cv.rect(1, 4, 62, 9, "woodmid")
    cv.frame(1, 4, 62, 9, "trunkshadow")
    cv.hline(2, 5, 60, "woodlight")
    # glass showcase top panel with felt mat underneath and 3 pistols + revolver inside
    cv.rect(3, 5, 43, 7, "pinedark")
    cv.frame(3, 5, 43, 7, "brass")
    # Makarov pistol
    cv.hline(7, 7, 6, "steel")
    cv.hline(7, 8, 5, "iron")
    cv.rect(7, 9, 2, 2, "sienna")
    # Heavy revolver
    cv.hline(19, 7, 8, "steelight")
    cv.rect(21, 8, 3, 2, "graphite")
    cv.rect(19, 9, 2, 2, "bark")
    # Sawed-off / compact SMG
    cv.hline(32, 7, 10, "charcoal")
    cv.hline(32, 8, 8, "iron")
    cv.rect(31, 8, 3, 2, "sienna")
    # top glass sheen lines
    for i in range(5):
        cv.set(6 + i, 6 + i, "windowlight")
        cv.set(25 + i, 6 + i, "windowlight")
        cv.set(38 + i, 6 + i, "windowlight")

    # old brass/steel cash register on the right end (x 48..60, y 0..10)
    cv.rect(49, 1, 11, 9, "steeldark")
    cv.frame(49, 1, 11, 9, "soot")
    cv.rect(50, 2, 9, 3, "brass")
    cv.rect(51, 3, 7, 1, "cream")  # price flag window
    cv.rect(50, 6, 9, 3, "iron")
    for kx in (51, 53, 55, 57):
        cv.set(kx, 7, "ivory")  # register keys
    cv.hline(50, 9, 9, "golddark")  # drawer line

    save(cv, "gun_counter", anchor=(32, 26), hitbox=(-31, -13, 62, 14), shadow=NONE)


def gun_rack_wall() -> None:
    """Wall-mounted long-gun display rack with shotgun, AK-74, PPSh-41 SMG & SVD marksman."""
    cv = Canvas(46, 28)
    # sturdy wooden frame + dark pegboard backing
    cv.rect(0, 0, 46, 28, "barkmid")
    cv.frame(0, 0, 46, 28, "trunkshadow")
    cv.hline(1, 1, 44, "woodlight")
    cv.rect(2, 2, 42, 24, "pinedark")
    cv.frame(2, 2, 42, 24, "wood")
    # subtle pegboard dots
    for y in range(4, 24, 4):
        for x in range(4, 42, 4):
            cv.set(x, y, "thicket")

    # Row 1: Double-barrel Shotgun (y=5..7)
    cv.hline(6, 6, 9, "sienna")
    cv.hline(6, 7, 7, "bark")
    cv.hline(15, 5, 24, "steel")
    cv.hline(15, 6, 24, "iron")
    cv.hline(16, 7, 8, "cinnamon")  # wooden forend

    # Row 2: AK-74 Rifle (y=10..14)
    cv.hline(6, 11, 8, "cinnamon")
    cv.hline(6, 12, 6, "sienna")
    cv.hline(14, 11, 25, "graphite")
    cv.hline(15, 10, 12, "steel")
    cv.hline(22, 12, 6, "cinnamon")  # handguard
    cv.vline(21, 12, 3, "soot")      # curved magazine
    cv.set(22, 14, "soot")

    # Row 3: PPSh-41 SMG with drum mag (y=16..19)
    cv.hline(8, 17, 9, "woodmid")
    cv.hline(8, 18, 7, "wood")
    cv.hline(17, 16, 19, "steel")
    cv.hline(17, 17, 19, "charcoal")
    cv.rect(20, 18, 4, 3, "graphite")  # round drum mag
    cv.set(21, 19, "steel")

    # Row 4: SVD Marksman with scope (y=22..24)
    cv.hline(5, 23, 8, "barkmid")
    cv.hline(13, 23, 28, "iron")
    cv.hline(13, 22, 26, "steel")
    cv.hline(17, 21, 7, "coal")      # PSO scope
    cv.set(23, 21, "steelight")      # scope lens

    # brass mounting pegs
    for py in (7, 12, 18, 24):
        cv.set(13, py, "brass")
        cv.set(31, py, "brass")

    save(cv, "gun_rack_wall", anchor=(23, 28), hitbox=None, shadow=NONE)


def gun_rack_pistols() -> None:
    """Wall-mounted handgun & sawed-off display board."""
    cv = Canvas(28, 24)
    cv.rect(0, 0, 28, 24, "barkmid")
    cv.frame(0, 0, 28, 24, "trunkshadow")
    cv.hline(1, 1, 26, "woodlight")
    cv.rect(2, 2, 24, 20, "asphalt")
    cv.frame(2, 2, 24, 20, "wood")

    # two Makarovs on top row
    for px in (5, 16):
        cv.hline(px, 5, 7, "steel")
        cv.hline(px, 6, 6, "iron")
        cv.rect(px, 7, 2, 3, "sienna")
        cv.set(px + 3, 7, "brass")

    # heavy revolver middle left + ammo box middle right
    cv.hline(5, 11, 9, "chrome")
    cv.rect(7, 12, 3, 2, "graphite")
    cv.rect(5, 13, 2, 3, "bark")
    cv.rect(17, 11, 6, 4, "olive")
    cv.hline(18, 12, 4, "brass")

    # sawed-off shotgun across bottom
    cv.hline(6, 18, 5, "sienna")
    cv.hline(11, 17, 11, "steel")
    cv.hline(11, 18, 11, "iron")

    save(cv, "gun_rack_pistols", anchor=(14, 24), hitbox=None, shadow=NONE)


def gun_safe() -> None:
    """Heavy olive-steel armory vault safe with brass combination dial & wheel handle."""
    cv = Canvas(24, 34)
    box(cv, 2, 2, 20, 8, 22, OLIVE)
    # recessed steel door seam
    cv.frame(4, 12, 16, 18, "pinedark")
    cv.hline(5, 13, 14, "oxidized")
    # heavy hinges on left edge
    for hy in (14, 25):
        cv.rect(3, hy, 2, 3, "iron")
        cv.set(3, hy, "chrome")
    # combination dial + spoked vault wheel
    cv.ellipse(12, 17, 2, 2, "graphite")
    cv.set(12, 17, "ivory")
    cv.ellipse(15, 22, 3, 3, "brass")
    cv.ellipse(15, 22, 1.5, 1.5, "pinedark")
    cv.hline(12, 22, 7, "gold")
    cv.vline(15, 19, 7, "gold")
    # brass serial plate at top
    cv.rect(8, 14, 8, 2, "brass")
    save(cv, "gun_safe", anchor=(12, 32), hitbox=(-10, -10, 20, 10), shadow=BLOB(0.9))


def ammo_crates() -> None:
    """Stacked olive-drab military surplus wooden ammo crates with stenciled markings & brass clasps."""
    cv = Canvas(28, 24)
    # bottom crate
    box(cv, 1, 10, 22, 6, 7, OLIVE)
    cv.hline(2, 16, 20, "pinedark")
    cv.rect(6, 18, 2, 2, "brass")
    cv.rect(16, 18, 2, 2, "brass")
    cv.hline(10, 19, 5, "khaki")  # stencil stripe
    # top crate slightly offset
    box(cv, 5, 2, 18, 5, 6, OLIVE)
    cv.rect(9, 9, 2, 2, "brass")
    cv.rect(17, 9, 2, 2, "brass")
    cv.hline(12, 10, 4, "khaki")
    save(cv, "ammo_crates", anchor=(14, 23), hitbox=(-12, -9, 24, 9), shadow=BLOB(0.85))


def target_poster() -> None:
    """Paper shooting-range bullseye/silhouette target pinned to the wall."""
    cv = Canvas(18, 24)
    cv.rect(0, 0, 18, 24, "paper")
    cv.frame(0, 0, 18, 24, "putty")
    # crimson/coal concentric bullseye rings
    cv.ellipse(9, 11, 6, 7, "charcoal")
    cv.ellipse(9, 11, 4.5, 5.5, "paper")
    cv.ellipse(9, 11, 3, 3.5, "charcoal")
    cv.ellipse(9, 11, 1.5, 1.8, "crimson")
    # pin holes & a couple bullet holes
    cv.set(2, 2, "brass")
    cv.set(15, 2, "brass")
    cv.set(9, 10, "coal")
    cv.set(11, 13, "coal")
    cv.set(7, 12, "coal")
    save(cv, "target_poster", anchor=(9, 24), hitbox=None, shadow=NONE)


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    gun_counter()
    gun_rack_wall()
    gun_rack_pistols()
    gun_safe()
    ammo_crates()
    target_poster()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/props_gunshop.png")
    sheet(items, out, scale=3, cols=3)
    print("wrote", len(items), "->", out)
