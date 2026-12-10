"""The Capital Express: the Moscow train's own consist for the ride cutscene.

Run: python3 train_express.py [preview.png]

Writes palette-only sprites into content/sprites/:
  - train_express_loco_east / _west  (124x46, streamlined royal-blue passenger diesel)
  - train_express_coach              (112x46, blue sleeping car, ivory band, MOSCOW - RIBNITA board)

Same rail geometry as the local (train.py): wheels on the bottom row, body band at the
same height, so both trains sit on the rails at StationDef.RailY.
"""
from __future__ import annotations

import sys
from pathlib import Path

from pix import Canvas, bayer, rstep, to_image, write_sprite
from shapes import text, text_width

BLUE = ["abyss", "navy", "indigo", "denimdark", "denimmid", "periwinkle", "horizon"]
IVORY = ["tan", "biscuit", "linen", "bone", "ivory", "white"]
ROOF = ["graphite", "steeldark", "gunsmoke", "lead", "tin", "tinlight", "chrome"]
LIT_WIN = ["umber", "lamport", "amber", "honey", "lamplight", "cream", "white"]
DARK_WIN = ["abyss", "night", "windowdark", "harbor", "window"]

H = 46
ROOF_TOP = 5
EAVE = 15
BAND0, BAND1 = 26, 30      # ivory window band rows (inclusive)
BODY_BOT = 38


def bogie(cv: Canvas, cx: int, bottom: int) -> None:
    """Three-axle passenger bogie with a dark frame and silver tyres."""
    cv.rect(cx - 17, bottom - 7, 35, 3, "soot")
    cv.hline(cx - 16, bottom - 7, 33, "graphite")
    cv.rect(cx - 5, bottom - 6, 11, 4, "irondark")
    cv.hline(cx - 4, bottom - 5, 9, "steel")
    for wx in (cx - 11, cx, cx + 11):
        cv.ellipse(wx, bottom - 2.5, 3.6, 3.2, "void")
        cv.ellipse(wx, bottom - 2.5, 2.7, 2.4, "graphite")
        cv.ellipse(wx, bottom - 2.5, 1.4, 1.2, "irondark")
        cv.set(wx - 1, bottom - 4, "silver")
        cv.set(wx, bottom - 3, "steelight")


def body_pixel(x: int, y: int, W: int, seam: bool = False) -> str:
    """Shared livery: silver crown roof, blue body, ivory band with a red pinstripe."""
    light_x = (1.0 - x / float(W)) * 0.6
    dith = (bayer(x, y) - 0.5) * 0.45
    if y < EAVE:
        crown = 1.0 - abs((y - 8.5) / 6.0)
        v = 2.3 + crown * 2.7 + light_x + dith - (0.9 if seam else 0)
        return rstep(ROOF, v)
    if y == EAVE:
        return "soot"
    if BAND0 <= y <= BAND1:
        return rstep(IVORY, 4.0 - (y - BAND0) * 0.45 + light_x * 0.6 + dith)
    if y == BAND0 - 1:
        return "gold"
    if y == BAND1 + 1:
        return "signalred"
    if y == BAND1 + 2:
        return "crimson"
    t = (y - EAVE) / float(BODY_BOT - EAVE)
    v = 4.6 - t * 2.6 + light_x + dith
    if y == EAVE + 1:
        v -= 1.3
    return rstep(BLUE, v)


def draw_loco(east: bool) -> Canvas:
    W = 124
    cv = Canvas(W, H)
    rear, nose = 4, 118        # u range of the body; u grows toward the nose

    def ux(u: int) -> int:
        return u if east else W - 1 - u

    def put(u: int, y: int, c: str) -> None:
        cv.set(ux(u), y, c)

    def rect(u0: int, y0: int, w: int, h: int, c: str) -> None:
        for y in range(y0, y0 + h):
            for u in range(u0, u0 + w):
                put(u, y, c)

    # rear bellows
    rect(0, 17, 4, 20, "coal")
    rect(1, 18, 2, 18, "soot")
    for y in range(19, 35, 3):
        put(2, y, "graphite")

    # body silhouette: long hood, then a raked, rounded cab nose
    for y in range(ROOF_TOP, BODY_BOT + 1):
        if y < EAVE:
            # roof curves down toward the nose
            k = (EAVE - y) / (EAVE - ROOF_TOP)
            u_max = int(nose - 6 - k * k * 12)
        elif y < 24:
            k = (24 - y) / (24 - EAVE)
            u_max = int(nose - k * k * 6)
        else:
            u_max = nose + (1 if y > 31 else 0)
        u_min = rear + (1 if y == ROOF_TOP else 0)
        for u in range(u_min, u_max + 1):
            x = ux(u)
            seam = (u - rear) % 16 == 0 and u < nose - 20
            c = body_pixel(x, y, W, seam)
            if u >= u_max - 1 and y > EAVE:          # rounded nose edge turns away
                c = rstep(BLUE, 1.5) if not (BAND0 <= y <= BAND1) else "biscuit"
            put(u, y, c)

    # ivory "speed whiskers" sweeping onto the nose
    for i, y in enumerate(range(BAND0, BAND1 + 1)):
        for du in range(0, 8 - i):
            put(nose - 12 + i + du, y, "ivory" if du < 5 - i // 2 else "bone")

    # big gold star on a red roundel at the nose
    cxu, cy = nose - 4, 21
    for dy in range(-3, 4):
        for du in range(-3, 4):
            if du * du + dy * dy <= 10:
                put(cxu + du, cy + dy, "crimson" if du * du + dy * dy > 4 else "signalred")
    for (du, dy) in ((0, -2), (-1, -1), (0, -1), (1, -1), (-2, 0), (-1, 0), (0, 0), (1, 0), (2, 0),
                     (-1, 1), (1, 1), (0, 1)):
        put(cxu + du, cy + dy, "gold" if dy < 1 else "honey")

    # wraparound windscreen with a driver silhouette
    for y in range(16, 22):
        for u in range(nose - 18, nose - 8 + (y - 16) // 2):
            v = 2.6 + (y - 16) * 0.35 + (bayer(ux(u), y) - 0.5) * 0.4
            put(u, y, rstep(LIT_WIN, v))
        put(nose - 19, y, "abyss")
    rect(nose - 15, 18, 3, 1, "navy")
    rect(nose - 15, 19, 3, 3, "ink")
    for u in range(nose - 18, nose - 8):
        put(u, 22, "abyss")
    # cab side door + grab rails
    rect(nose - 30, 17, 7, 20, "navy")
    rect(nose - 29, 18, 5, 18, "indigo")
    rect(nose - 28, 19, 3, 5, "amber")
    rect(nose - 29, BAND0, 5, BAND1 - BAND0 + 1, "linen")
    for y in range(18, 37):
        put(nose - 31, y, "silver" if y % 2 == 0 else "steel")
        put(nose - 22, y, "silver" if y % 2 == 0 else "steel")

    # engine room: a run of small portholes on the band, louvres below the roof
    for wu in range(14, nose - 36, 10):
        rect(wu, 27, 4, 3, "navy")
        rect(wu + 1, 28, 2, 1, "skymid")
    for bu in (10, 34, 58):
        rect(bu, 17, 18, 6, "abyss")
        for u in range(bu + 1, bu + 17):
            for y in range(18, 22):
                put(u, y, "void" if y % 2 == 0 else ("navy" if u % 2 else "abyss"))
        rect(bu, 23, 18, 1, "denimdark")

    # gold "EXPRESS" lettering on the lower body (never mirrored)
    word = "EXPRESS"
    tw = text_width(word)
    lx = ux(46) - tw // 2 if east else ux(46) - tw // 2
    text(cv, lx + 1, 34, word, "brassdark")
    text(cv, lx, 33, word, "gold")

    # roof gear: exhaust, fan blisters, horns
    rect(48, 1, 7, 5, "graphite")
    rect(49, 1, 5, 2, "soot")
    rect(49, 0, 5, 1, "void")
    put(48, 2, "steel")
    for fu in (16, 70):
        rect(fu, 2, 18, 4, "steeldark")
        rect(fu + 1, 2, 16, 2, "tinlight")
        for u in range(fu + 2, fu + 17, 2):
            put(u, 3, "graphite")
            put(u, 4, "soot")
    rect(nose - 26, 2, 6, 2, "chrome")
    put(nose - 21, 2, "steel")

    # headlights: one high in the roof dome, two low under the band
    rect(nose - 10, 9, 3, 2, "lamplight")
    put(nose - 9, 9, "white")
    for hy in (33,):
        rect(nose - 2, hy, 3, 3, "brassdark")
        rect(nose - 1, hy + 1, 2, 1, "white")
    put(nose - 1, 24, "signalred")

    # cowcatcher and skirt
    rect(nose - 3, BODY_BOT - 1, 6, 2, "soot")
    for y in range(BODY_BOT + 1, BODY_BOT + 5):
        w = 3 + (y - BODY_BOT - 1) // 2
        for du in range(w):
            put(nose - 4 + du, y, "silver" if (y + du) % 2 == 0 else "steel")
        put(nose - 4 + w, y, "void")

    # underframe, tanks, bogies
    rect(rear, BODY_BOT + 1, nose - rear - 4, 3, "coal")
    rect(rear + 1, BODY_BOT + 1, nose - rear - 6, 1, "graphite")
    rect(44, BODY_BOT + 2, 30, 5, "soot")
    rect(45, BODY_BOT + 3, 28, 2, "graphite")
    bogie(cv, ux(24), H - 1)
    bogie(cv, ux(nose - 24), H - 1)

    for u in range(rear, nose - 6):
        if cv.get(ux(u), ROOF_TOP - 1) is None:
            put(u, ROOF_TOP - 1, "void")
    return cv


def draw_coach() -> Canvas:
    W = 112
    cv = Canvas(W, H)
    x0, x1 = 3, W - 4

    for bx in (0, W - 3):
        cv.rect(bx, 16, 3, 21, "coal")
        cv.rect(bx + 1, 17, 1, 19, "soot")
        for y in range(18, 35, 3):
            cv.set(bx + 1, y, "graphite")

    for y in range(ROOF_TOP, BODY_BOT + 1):
        for x in range(x0, x1 + 1):
            cv.set(x, y, body_pixel(x, y, W, seam=(x - x0) % 18 == 0))

    # roof vents
    for vx in (18, 40, 62, 84):
        cv.rect(vx, 3, 7, 3, "steeldark")
        cv.rect(vx + 1, 3, 5, 1, "tinlight")
        cv.hline(vx, 6, 7, "soot")

    # end vestibule doors
    for dx in (6, W - 13):
        cv.rect(dx, 17, 7, 21, "navy")
        cv.rect(dx + 1, 18, 5, 19, "indigo")
        cv.rect(dx + 2, 19, 3, 5, "lamport")
        cv.rect(dx + 1, BAND0, 5, BAND1 - BAND0 + 1, "linen")
        for y in range(19, 37):
            cv.set(dx - 1, y, "silver" if y % 2 == 0 else "steel")
            cv.set(dx + 7, y, "silver" if y % 2 == 0 else "steel")

    # eight compartment windows: warm light, red curtains, a lamp, the odd passenger
    for i, wx in enumerate(range(16, 94, 10)):
        cv.rect(wx, 17, 8, 8, "abyss")
        lit = i not in (3,)
        for y in range(18, 24):
            for x in range(wx + 1, wx + 7):
                if lit:
                    cv.set(x, y, rstep(LIT_WIN, 1.5 + (y - 18) * 0.5 + (bayer(x, y) - 0.5) * 0.4))
                else:
                    cv.set(x, y, rstep(DARK_WIN, 1.2 + (y - 18) * 0.25))
        cv.hline(wx + 1, 18, 6, "silver")                 # transom
        cv.vline(wx + 1, 19, 5, "crimson")                # curtains
        cv.vline(wx + 6, 19, 5, "maroon")
        if lit:
            cv.set(wx + 4, 20, "white")                   # table lamp
            cv.set(wx + 4, 21, "honey")
            if i in (0, 2, 5, 6):
                px = wx + (2 if i % 2 else 4)
                cv.rect(px, 21, 2, 3, "ink")
                cv.set(px, 20, "ink")

    # route board on the ivory band: navy plate, white letters
    route = "MOSCOW - RIBNITA"
    tw = text_width(route)
    bx = W // 2 - tw // 2 - 2
    cv.rect(bx, BAND0, tw + 4, 5, "navy")
    cv.hline(bx, BAND0, tw + 4, "indigo")
    text(cv, bx + 2, BAND0, route, "white")

    # coach number and a small crest under the band
    text(cv, W - 26, 33, "05", "gold")
    cv.rect(20, 33, 5, 4, "crimson")
    cv.set(22, 34, "gold")

    # underframe, battery boxes, bogies
    cv.rect(x0, BODY_BOT + 1, x1 - x0 + 1, 3, "coal")
    cv.hline(x0 + 1, BODY_BOT + 1, x1 - x0 - 1, "graphite")
    cv.rect(42, BODY_BOT + 2, 14, 4, "soot")
    cv.hline(43, BODY_BOT + 3, 12, "graphite")
    cv.rect(60, BODY_BOT + 2, 10, 3, "soot")
    bogie(cv, 24, H - 1)
    bogie(cv, W - 25, H - 1)

    for x in range(x0, x1 + 1):
        if cv.get(x, ROOF_TOP - 1) is None:
            cv.set(x, ROOF_TOP - 1, "void")
    return cv


def generate() -> list[tuple[str, Canvas]]:
    east, west, coach = draw_loco(True), draw_loco(False), draw_coach()
    write_sprite(east, "train_express_loco_east")
    write_sprite(west, "train_express_loco_west")
    write_sprite(coach, "train_express_coach")
    return [("train_express_loco_east", east), ("train_express_loco_west", west),
            ("train_express_coach", coach)]


if __name__ == "__main__":
    items = generate()
    print("wrote", [n for n, _ in items])
    if len(sys.argv) >= 2:
        from PIL import Image
        out = Path(sys.argv[1])
        pad, scale = 8, 3
        w = 124 + 112 * 2 + pad * 4
        im = Image.new("RGB", (w, (H + pad) * 2 + pad), (78, 76, 72))
        bg = (78, 76, 72)
        im.paste(to_image(items[0][1], bg), (pad, pad))
        im.paste(to_image(items[2][1], bg), (pad + 124 - 2, pad))
        im.paste(to_image(items[2][1], bg), (pad + 124 + 110 - 4, pad))
        im.paste(to_image(items[2][1], bg), (pad, H + pad * 2))
        im.paste(to_image(items[1][1], bg), (pad + 110, H + pad * 2))
        im = im.resize((im.width * scale, im.height * scale), Image.NEAREST)
        im.save(out)
        print("preview", out)
