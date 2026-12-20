"""Battle Royale art: chests (closed / open), the supply drop and its parachute, ammo and heal icons.

Writes
  content/sprites/br_chest_<kind>_closed.sprite.json, br_chest_<kind>_open.sprite.json
      kinds: footlocker, ammo_box, supply_crate, supply_drop
  content/sprites/br_parachute.sprite.json
  content/icons/icon_br_<item>.sprite.json (ammo x5, bandage, medkit, shield plate, shield vest)

3/4 view like every prop: the lid (top face) reads from above, the front face from the south. Light from the
upper left. Rarity glows and beams are drawn by the game, not baked in.

Run: python3 royale_art.py [preview.png]
"""
from __future__ import annotations

import sys

from pix import CONTENT, Canvas, sheet, write_sprite, _dump

OUT_ICONS = CONTENT / "icons"


def write_icon(cv: Canvas, iid: str) -> None:
    chars, rows = cv.rows()
    _dump(OUT_ICONS / f"{iid}.sprite.json", {"id": iid, "width": cv.w, "height": cv.h, "chars": chars, "pixels": rows})


# ---------------------------------------------------------------- chests
def _box(cv: Canvas, x: int, y: int, w: int, lid: int, front: int, top: str, top_hi: str, face: str, face_dk: str,
         edge: str) -> None:
    """A 3/4 box: lid band (top face) over the front face, with a lit rim and a darker base."""
    cv.rect(x, y, w, lid, top)
    cv.hline(x, y, w, top_hi)
    cv.vline(x, y, lid, top_hi)
    cv.rect(x, y + lid, w, front, face)
    cv.hline(x, y + lid, w, edge)
    cv.hline(x, y + lid + front - 1, w, face_dk)
    cv.vline(x + w - 1, y + lid, front, face_dk)


def footlocker(open_: bool) -> Canvas:
    W, Hh = 22, 20
    cv = Canvas(W, Hh)
    y0 = 6
    if open_:
        # lid swung up behind the box
        cv.rect(2, 0, 18, 7, "mossdark")
        cv.hline(2, 0, 18, "moss")
        cv.rect(4, 2, 14, 4, "olive")
        cv.hline(2, 6, 18, "pinedark")
        # inside of the box (dark), then the front face
        cv.rect(2, y0 + 1, 18, 5, "soot")
        cv.hline(2, y0 + 1, 18, "trunkshadow")
        cv.rect(3, y0 + 4, 16, 2, "abyss")
        _front = y0 + 6
    else:
        _box(cv, 2, y0, 18, 6, 0, "olive", "sage", "olive", "mossdark", "mossdark")
        cv.hline(3, y0 + 2, 16, "mossdark")      # lid seam
        cv.rect(10, y0 + 1, 2, 1, "brass")        # stencil star hint
        _front = y0 + 6
    cv.rect(2, _front, 18, 8, "mossdark")
    cv.hline(2, _front, 18, "olive" if not open_ else "moss")
    cv.hline(2, _front + 7, 18, "pinedark")
    cv.vline(19, _front, 8, "pinedark")
    # metal corners and the latch
    for cx in (2, 18):
        cv.rect(cx, _front, 2, 2, "steel")
        cv.rect(cx, _front + 6, 2, 2, "steeldark")
    cv.rect(10, _front + 1, 2, 3, "brass" if not open_ else "brassdark")
    cv.put(10, _front + 1, "gold")
    # rope handles on the sides
    cv.put(1, _front + 3, "burlap")
    cv.put(20, _front + 3, "burlap")
    cv.rect(5, _front + 4, 12, 1, "pinedark")
    cv.outline(darken=3)
    return cv


def ammo_box(open_: bool) -> Canvas:
    cv = Canvas(18, 15)
    if open_:
        cv.rect(2, 0, 14, 4, "mossdark")
        cv.hline(2, 0, 14, "moss")
        cv.rect(2, 4, 14, 3, "soot")
        for i in range(5):
            cv.rect(3 + i * 3, 4, 2, 2, "brass")
            cv.put(3 + i * 3, 4, "gold")
        top = 7
    else:
        cv.rect(2, 3, 14, 4, "olive")
        cv.hline(2, 3, 14, "sage")
        cv.rect(6, 2, 6, 1, "steeldark")       # carry handle
        cv.put(5, 3, "steeldark")
        cv.put(12, 3, "steeldark")
        top = 7
    cv.rect(2, top, 14, 7, "mossdark")
    cv.hline(2, top, 14, "olive")
    cv.rect(2, top + 2, 14, 2, "signalyellow")   # stencil band
    cv.hline(2, top + 3, 14, "mustard")
    cv.hline(2, top + 6, 14, "pinedark")
    cv.vline(15, top, 7, "pinedark")
    cv.rect(14, top + 1, 1, 2, "steel")          # latch
    cv.outline(darken=3)
    return cv


def supply_crate(open_: bool) -> Canvas:
    W, Hh = 28, 24
    cv = Canvas(W, Hh)
    y0 = 7
    if open_:
        cv.rect(3, 0, 22, 8, "barkmid")
        for x in range(3, 25, 5):
            cv.vline(x, 0, 8, "bark")
        cv.hline(3, 0, 22, "woodmid")
        cv.rect(3, y0 + 1, 22, 6, "soot")
        cv.rect(4, y0 + 4, 20, 3, "abyss")
        cv.rect(5, y0 + 2, 5, 2, "straw" if False else "hay")     # packing straw
        cv.rect(17, y0 + 3, 4, 1, "hay")
        front = y0 + 7
    else:
        cv.rect(3, y0, 22, 7, "woodmid")
        cv.hline(3, y0, 22, "woodlight")
        for x in range(3, 25, 5):
            cv.vline(x, y0 + 1, 6, "barkmid")
        cv.line(4, y0 + 1, 23, y0 + 5, "wood")
        front = y0 + 7
    cv.rect(3, front, 22, 10, "wood")
    cv.hline(3, front, 22, "woodlight")
    for yy in (front + 3, front + 6):
        cv.hline(3, yy, 22, "barkmid")
    cv.hline(3, front + 9, 22, "bark")
    cv.vline(24, front, 10, "bark")
    # cross brace and stencil
    cv.line(4, front + 1, 23, front + 8, "barkmid")
    cv.rect(10, front + 4, 8, 2, "trunkshadow")
    for cx in (3, 23):
        cv.rect(cx, front, 2, 10, "barkmid")
        cv.put(cx, front + 1, "steel")
        cv.put(cx, front + 8, "steel")
    cv.outline(darken=3)
    return cv


def supply_drop(open_: bool) -> Canvas:
    W, Hh = 28, 24
    cv = Canvas(W, Hh)
    y0 = 6
    if open_:
        cv.rect(3, 0, 22, 7, "steeldark")
        cv.hline(3, 0, 22, "steel")
        cv.rect(3, y0 + 1, 22, 6, "void")
        cv.rect(4, y0 + 4, 20, 3, "abyss")
        front = y0 + 7
    else:
        cv.rect(3, y0, 22, 7, "steel")
        cv.hline(3, y0, 22, "steelight")
        cv.vline(3, y0, 7, "steelight")
        cv.rect(12, y0 + 2, 4, 3, "signalyellow")
        front = y0 + 7
    cv.rect(3, front, 22, 11, "slateblue")
    cv.hline(3, front, 22, "periwinkle")
    cv.hline(3, front + 10, 22, "storm")
    cv.vline(24, front, 11, "storm")
    # hazard stripes band
    for x in range(3, 25):
        cv.put(x, front + 4, "signalyellow" if (x // 2) % 2 == 0 else "coal")
        cv.put(x, front + 5, "signalyellow" if ((x + 1) // 2) % 2 == 0 else "coal")
    cv.rect(12, front + 7, 4, 2, "neoncyan" if not open_ else "storm")   # status lamp
    for cx in (3, 23):
        cv.rect(cx, front, 2, 11, "steeldark")
        cv.put(cx, front + 1, "steelight")
    cv.outline(darken=3)
    return cv


def parachute() -> Canvas:
    W, Hh = 36, 26
    cv = Canvas(W, Hh)
    # canopy: a flattened dome in alternating panels
    for y in range(0, 11):
        half = int(17 * (1 - ((10 - y) / 11) ** 2) ** 0.5) if y < 11 else 17
        for x in range(18 - half, 18 + half):
            panel = ((x - 1) // 6) % 2
            col = ("coral" if panel else "paper") if y > 2 else ("salmon" if panel else "white")
            if y >= 9:
                col = "crimson" if panel else "bone"
            cv.set(x, y, col)
    # rigging lines to the crate below
    for sx in (2, 9, 18, 26, 33):
        cv.line(sx, 10, 18 + (sx - 18) // 4, 25, "ash")
    cv.outline(darken=2)
    return cv


# ---------------------------------------------------------------- icons
def _round(cv: Canvas, x: int, y: int, h: int, body: str, tip: str, shine: str) -> None:
    cv.rect(x, y + 2, 2, h - 2, body)
    cv.vline(x, y + 2, h - 2, shine)
    cv.rect(x, y, 2, 2, tip)


def icon_ammo_light() -> Canvas:
    cv = Canvas(16, 16)
    cv.rect(2, 8, 12, 6, "tan")
    cv.hline(2, 8, 12, "biscuit")
    cv.hline(2, 13, 12, "sepia")
    cv.rect(4, 10, 8, 2, "sienna")
    for i in range(4):
        _round(cv, 3 + i * 3, 3, 5, "brass", "copper", "gold")
    cv.outline(darken=3)
    return cv


def icon_ammo_medium() -> Canvas:
    cv = Canvas(16, 16)
    cv.rect(2, 9, 12, 5, "olive")
    cv.hline(2, 9, 12, "sage")
    cv.hline(2, 13, 12, "mossdark")
    cv.rect(2, 11, 12, 1, "signalyellow")
    for i in range(3):
        _round(cv, 4 + i * 3, 1, 8, "brass", "copper", "gold")
    cv.outline(darken=3)
    return cv


def icon_ammo_shells() -> Canvas:
    cv = Canvas(16, 16)
    for i, x in enumerate((3, 7, 11)):
        y = 4 + (i % 2)
        cv.rect(x, y, 3, 7, "crimson")
        cv.vline(x, y, 7, "coral")
        cv.rect(x, y + 7, 3, 3, "brass")
        cv.vline(x, y + 7, 3, "gold")
        cv.hline(x, y, 3, "wine")
    cv.outline(darken=3)
    return cv


def icon_ammo_heavy() -> Canvas:
    cv = Canvas(16, 16)
    cv.rect(2, 10, 12, 4, "gunmetal")
    cv.hline(2, 10, 12, "steel")
    cv.hline(2, 13, 12, "graphite")
    for i, x in enumerate((4, 9)):
        cv.rect(x, 2, 3, 8, "brass")
        cv.vline(x, 2, 8, "gold")
        cv.rect(x, 0, 3, 2, "copper")
        cv.put(x + 1, 0, "copperlight")
    cv.outline(darken=3)
    return cv


def icon_ammo_special() -> Canvas:
    cv = Canvas(16, 16)
    # rocket on a diagonal
    for i in range(9):
        cv.rect(2 + i, 12 - i, 2, 2, "olive" if i < 6 else "mossdark")
    cv.rect(10, 3, 3, 3, "sage")
    cv.put(12, 2, "khaki")
    cv.rect(1, 12, 2, 3, "steeldark")
    # crossbow bolt
    cv.line(5, 14, 14, 9, "woodlight")
    cv.put(14, 9, "steelight")
    cv.put(13, 9, "steel")
    cv.put(5, 13, "coral")
    cv.outline(darken=3)
    return cv


def icon_bandage() -> Canvas:
    cv = Canvas(16, 16)
    cv.ellipse(7.5, 8.5, 5.5, 5, "linen")
    cv.ellipse(6.5, 7.5, 3.5, 3, "ivory")
    cv.ellipse(7.5, 8.5, 2, 1.8, "bone")
    cv.put(7, 8, "putty")
    cv.rect(12, 10, 3, 3, "linen")     # loose end
    cv.rect(10, 4, 2, 5, "crimson")
    cv.rect(8, 5, 6, 2, "crimson")
    cv.outline(darken=3)
    return cv


def icon_medkit() -> Canvas:
    cv = Canvas(16, 16)
    cv.rect(2, 4, 12, 10, "paper")
    cv.hline(2, 4, 12, "white")
    cv.hline(2, 13, 12, "silver")
    cv.vline(13, 4, 10, "fog")
    cv.rect(6, 2, 4, 2, "ash")      # handle
    cv.rect(7, 6, 2, 6, "signalred")
    cv.rect(5, 8, 6, 2, "signalred")
    cv.outline(darken=3)
    return cv


def icon_shield_plate() -> Canvas:
    cv = Canvas(16, 16)
    pts = [(4, 3), (11, 3), (12, 4), (12, 9), (8, 13), (7, 13), (3, 9), (3, 4)]
    for y in range(3, 14):
        for x in range(3, 13):
            inside = (y <= 9 and 3 <= x <= 12) or (y > 9 and abs(x - 7.5) <= 13 - y)
            if inside:
                cv.set(x, y, "neonblue")
    for x in range(4, 12):
        cv.put(x, 3, "neoncyan")
    for y in range(4, 10):
        cv.put(4, y, "neoncyan")
    cv.rect(6, 5, 4, 4, "periwinkle")
    cv.put(6, 5, "ice")
    cv.outline(color="navy")
    return cv


def icon_shield_vest() -> Canvas:
    cv = Canvas(16, 16)
    cv.rect(3, 4, 10, 10, "slateblue")
    cv.rect(5, 2, 2, 3, "slateblue")
    cv.rect(9, 2, 2, 3, "slateblue")
    cv.rect(7, 4, 2, 3, None)
    cv.rect(4, 6, 8, 6, "neonblue")
    cv.hline(4, 6, 8, "neoncyan")
    cv.rect(6, 8, 4, 3, "periwinkle")
    cv.put(6, 8, "ice")
    cv.hline(3, 13, 10, "storm")
    cv.outline(color="navy")
    return cv


def build() -> list[tuple[str, Canvas]]:
    out: list[tuple[str, Canvas]] = []
    for kind, fn in (("footlocker", footlocker), ("ammo_box", ammo_box), ("supply_crate", supply_crate),
                     ("supply_drop", supply_drop)):
        for state, flag in (("closed", False), ("open", True)):
            sid = f"br_chest_{kind}_{state}"
            cv = fn(flag)
            write_sprite(cv, sid)
            out.append((sid, cv))
    p = parachute()
    write_sprite(p, "br_parachute")
    out.append(("br_parachute", p))
    for iid, fn in (("icon_br_ammo_light", icon_ammo_light), ("icon_br_ammo_medium", icon_ammo_medium),
                    ("icon_br_ammo_shells", icon_ammo_shells), ("icon_br_ammo_heavy", icon_ammo_heavy),
                    ("icon_br_ammo_special", icon_ammo_special), ("icon_br_bandage", icon_bandage),
                    ("icon_br_medkit", icon_medkit), ("icon_br_shield_plate", icon_shield_plate),
                    ("icon_br_shield_vest", icon_shield_vest)):
        cv = fn()
        write_icon(cv, iid)
        out.append((iid, cv))
    return out


if __name__ == "__main__":
    items = build()
    if len(sys.argv) > 1:
        from pathlib import Path
        sheet(items, Path(sys.argv[1]), scale=6, cols=6)
    print(f"wrote {len(items)} Battle Royale sprites")
