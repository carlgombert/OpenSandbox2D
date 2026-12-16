"""Props for the footbridge over the town tracks and the North Meadow above them.

Run: python3 props_meadow.py [sheet.png]

footbridge_span    lies flat over the tracks in town: deck, green steel railings, stairs down to the meadow
                   and the bridge's shadow on the ballast to the east (light comes from the upper left).
footbridge_landing the same bridge arriving in the meadow: deck, then stairs down to the grass.
view_telescope     a coin telescope at the overlook.
"""
from __future__ import annotations

import random

from pix import Canvas, RAMPS, bayer, hash2, rstep, write_prop

OUT: list[tuple[str, Canvas]] = []

CONCRETE = RAMPS["concrete"]  # graphite .. silver
DECK = RAMPS["coolconcrete"]  # graphite .. silver, cooler than the fence and the stairs
RAIL_LIT, RAIL, RAIL_SHADE, RAIL_DARK = "mint", "verdigris", "slategreen", "pinedark"


def save(cv: Canvas, pid: str, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


NONE = {"mode": "none"}
SIL = lambda scale=1.0: {"mode": "silhouette", "scale": scale}


# ---------------------------------------------------------------- bridge parts
DECK_W = 64          # bridge width in pixels (4 tiles: railing tile, 2 walkable tiles, railing tile)
WALK0, WALK1 = 6, 58  # deck surface between the parapets


def _deck(cv: Canvas, y0: int, y1: int, seed: int) -> None:
    """Cool grey walkway slabs: a joint every 16 px, the west parapet's shadow on the deck."""
    rng = random.Random(seed)
    for top in range(y0 - (y0 % 16), y1, 16):
        tone = rng.choice([4, 4, 4, 5, 3])
        for y in range(max(top, y0), min(top + 16, y1)):
            for x in range(WALK0, WALK1):
                i = tone
                if y == top:
                    i = 2  # joint
                elif y == top + 1:
                    i = tone + 1  # lit lip of the slab
                n = hash2(x, y, seed)
                if n < 0.05:
                    i -= 1
                elif n > 0.97:
                    i += 1
                if x < WALK0 + 3:  # parapet shadow falls east onto the deck
                    i = min(i, 3) - (1 if bayer(x, y) < 0.5 else 0)
                cv.set(x, y, rstep(DECK, i))
        # a crack or two, a bottle cap
        if rng.random() < 0.5:
            cx, cy = rng.randint(WALK0 + 6, WALK1 - 8), top + rng.randint(4, 12)
            for k in range(rng.randint(3, 6)):
                if y0 <= cy < y1:
                    cv.set(cx, cy, "gunsmoke")
                cx += rng.choice([-1, 0, 1])
                cy += 1


def _parapets(cv: Canvas, y0: int, y1: int, post_every: int = 16) -> None:
    """Concrete curbs with a painted steel railing on each side. A north-south railing is edge-on in 3/4
    view: a narrow band, its lit west face toward the light, with post caps every few metres."""
    for y in range(y0, y1):
        # west: lit curb, rail, inner curb
        cv.set(0, y, "cinder")
        cv.set(1, y, "fog")
        cv.set(2, y, RAIL_LIT)
        cv.set(3, y, RAIL)
        cv.set(4, y, RAIL_SHADE)
        cv.set(5, y, "concrete")
        # east: inner curb, rail, outer curb in shade
        cv.set(58, y, "sidewalk")
        cv.set(59, y, RAIL_LIT)
        cv.set(60, y, RAIL)
        cv.set(61, y, RAIL_SHADE)
        cv.set(62, y, "pavement")
        cv.set(63, y, "graphite")
    for y in range(y0 + 3, y1 - 1, post_every):
        for x0 in (1, 58):
            cv.rect(x0, y, 5, 3, RAIL)
            cv.hline(x0, y, 5, RAIL_LIT)
            cv.hline(x0, y + 2, 5, RAIL_DARK)
            cv.set(x0 + 4, y + 1, RAIL_SHADE)


def _stairs_down_south(cv: Canvas, y0: int, y1: int) -> None:
    """Steps falling toward the viewer: lit treads, risers facing south a step darker."""
    step = 6
    y = y0
    k = 0
    while y < y1:
        for yy in range(y, min(y + step, y1)):
            for x in range(WALK0, WALK1):
                local = yy - y
                if local >= step - 2:
                    i = 3  # riser
                elif local == 0:
                    i = 6  # nosing catches the light
                else:
                    i = 5 if hash2(x, yy, 9) > 0.06 else 4
                if x < WALK0 + 3 and local < step - 2:
                    i -= 1
                cv.set(x, yy, rstep(CONCRETE, i))
            # nosing strip (rubber, worn)
        y += step
        k += 1


def _stairs_down_north(cv: Canvas, y0: int, y1: int) -> None:
    """Steps falling away from the viewer: only treads show, each edged by the shadow of the next drop."""
    step = 5
    for y in range(y0, y1):
        local = (y - y0) % step
        for x in range(WALK0, WALK1):
            if local == 0:
                i = 1  # the drop to the next step down, in shadow
            elif local == 1:
                i = 3
            else:
                i = 5 if hash2(x, y, 4) > 0.06 else 4
            if x < WALK0 + 3 and local > 0:
                i -= 1
            cv.set(x, y, rstep(CONCRETE, i))


def _end_posts(cv: Canvas, y: int) -> None:
    """Heavier newel posts where the railings stop."""
    for x0 in (0, 57):
        cv.rect(x0, y - 4, 7, 6, RAIL)
        cv.hline(x0, y - 4, 7, RAIL_LIT)
        cv.vline(x0, y - 4, 6, RAIL_LIT)
        cv.vline(x0 + 6, y - 3, 5, RAIL_DARK)
        cv.hline(x0, y + 1, 7, RAIL_DARK)


def footbridge_span():
    """Town side: rows 0-6 are the fence line and tracks, rows 7-9 the stairs down to the meadow."""
    gap, shadow_w = 6, 10   # the deck stands high: its shadow lands clear of it, to the east
    cv = Canvas(DECK_W + gap + shadow_w, 160)
    _deck(cv, 0, 112, seed=31)
    _stairs_down_south(cv, 112, 160)
    _parapets(cv, 0, 158)
    _end_posts(cv, 155)
    # the bridge's shadow on the ballast to the east (rows 2-6 of the tracks)
    for y in range(36, 112):
        for x in range(DECK_W + gap, DECK_W + gap + shadow_w):
            d = x - DECK_W - gap
            t = 0.35 if d == 0 or d == shadow_w - 1 else 0.7
            if bayer(x, y) < t:
                cv.set(x, y, "cinder")
    # cast shadow under the stairs' east side onto the grass
    for y in range(114, 158):
        for x in range(DECK_W, DECK_W + 5):
            if bayer(x, y) < 0.5 - (x - DECK_W) * 0.1:
                cv.set(x, y, "hedge")
    save(cv, "footbridge_span", (32, 159), None, NONE)


def footbridge_landing():
    """Meadow side: stairs down to the grass (top two rows), then deck running off the south edge."""
    cv = Canvas(DECK_W, 64)
    _stairs_down_north(cv, 2, 32)
    _deck(cv, 32, 64, seed=47)
    _parapets(cv, 4, 64)
    _end_posts(cv, 6)
    # lowest step meets the grass
    for x in range(WALK0, WALK1):
        cv.set(x, 0, "concrete" if hash2(x, 0, 2) > 0.3 else None)
        cv.set(x, 1, "pavement")
    save(cv, "footbridge_landing", (32, 63), None, NONE)


def view_telescope():
    """Coin telescope on a post, pointed at the mountains."""
    cv = Canvas(16, 26)
    metal = RAMPS["metal"]
    # post
    cv.rect(7, 12, 3, 12, metal[4])
    cv.vline(7, 12, 12, metal[5])
    cv.vline(9, 12, 12, metal[2])
    # foot
    cv.rect(4, 23, 9, 3, metal[3])
    cv.hline(4, 23, 9, metal[5])
    cv.hline(4, 25, 9, metal[1])
    # head: barrel pointing north (away), seen from behind and above
    cv.rect(3, 4, 11, 8, "verdigris")
    cv.hline(3, 4, 11, "mint")
    cv.vline(3, 4, 8, "mint")
    cv.vline(13, 5, 7, "slategreen")
    cv.hline(3, 11, 11, "slategreen")
    # eyepieces
    cv.rect(4, 9, 3, 3, metal[1]); cv.set(5, 10, "night")
    cv.rect(10, 9, 3, 3, metal[1]); cv.set(11, 10, "night")
    # coin box and slot
    cv.rect(6, 12, 5, 4, "jade")
    cv.hline(7, 13, 3, "pinedark")
    # visor
    cv.hline(2, 3, 13, metal[2])
    cv.hline(4, 2, 9, metal[4])
    save(cv, "view_telescope", (8, 25), (5, 22, 7, 4), SIL(0.7))


def generate():
    OUT.clear()
    footbridge_span()
    footbridge_landing()
    view_telescope()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/meadow_props.png")
    sheet(items, out, scale=3, cols=4)
    print("wrote", len(items), "->", out)
