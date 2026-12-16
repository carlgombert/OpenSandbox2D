"""Soviet-style 3/4 top-down train sprites ("The 6:40") for OpenSandbox2D cutscenes.

Run: python3 tools/artgen/train.py [--preview /path/to/preview.png]

Generates palette-only sprites into content/sprites/:
  - train_loco_east.sprite.json  (112x44, Soviet red-and-cream M62/D1 diesel facing east)
  - train_loco_west.sprite.json  (112x44, facing west, proper upper-left lighting & unmirrored 640)
  - train_coach.sprite.json      (104x42, classic Soviet dark-green passenger coach with cream band)
"""
from __future__ import annotations

import sys
from pathlib import Path

from pix import Canvas, RAMPS, bayer, hash2, rstep, to_image, write_sprite
from shapes import text

RED_BODY = ["oxblood", "maroon", "burgundy", "crimson", "brick", "signalred", "coral"]
GREEN_BODY = ["pinedark", "thicket", "pine", "slategreen", "mossdark", "oxidized", "sage"]
CREAM = ["sepia", "tan", "biscuit", "cream", "ivory", "white"]
ROOF = ["graphite", "steeldark", "gunsmoke", "lead", "tin", "tinlight", "chrome"]
LIT_WIN = ["umber", "lamport", "amber", "honey", "lamplight", "cream", "white"]
DARK_WIN = ["abyss", "night", "windowdark", "harbor", "window"]
UNDER = ["void", "coal", "soot", "graphite", "irondark", "steel", "steelight"]


def _draw_bogie(cv: Canvas, cx: int, bottom_y: int) -> None:
    """Two-axle heavy Soviet bogie frame + wheels."""
    # frame beam
    cv.rect(cx - 14, bottom_y - 6, 29, 3, "soot")
    cv.hline(cx - 13, bottom_y - 6, 27, "graphite")
    # coil springs / bolster in middle
    cv.rect(cx - 4, bottom_y - 5, 9, 4, "irondark")
    cv.hline(cx - 3, bottom_y - 4, 7, "steel")
    cv.hline(cx - 3, bottom_y - 2, 7, "soot")
    # two steel wheels
    for wx in (cx - 9, cx + 9):
        cv.ellipse(wx, bottom_y - 2, 3.6, 3.2, "void")
        cv.ellipse(wx, bottom_y - 2, 2.8, 2.4, "graphite")
        cv.ellipse(wx, bottom_y - 2, 1.5, 1.3, "irondark")
        cv.set(wx - 1, bottom_y - 3, "steel")  # rim glint
        cv.set(wx, bottom_y - 2, "steelight")   # axle hub


def _draw_loco(facing_east: bool) -> Canvas:
    """112x44 3/4 top-down Soviet diesel locomotive (The 6:40)."""
    W, H = 112, 44
    cv = Canvas(W, H)

    # Coordinate helper: u = 0 at rear coupler, u = W-1 at front nose tip.
    def ux(u: int) -> int:
        return u if facing_east else (W - 1 - u)

    def set_u(u: int, y: int, col: str) -> None:
        cv.set(ux(u), y, col)

    def rect_u(u0: int, y0: int, w: int, h: int, col: str) -> None:
        for y in range(y0, y0 + h):
            for u in range(u0, u0 + w):
                set_u(u, y, col)

    # Geometry bands (y):
    # 0..3:   roof gear (exhaust stack, horn, vents)
    # 4..14:  3/4 crowned roof
    # 15..36: south-facing body wall (15=eave, 16..24=windows/louvres, 25..28=cream stripe, 29..36=lower skirt)
    # 37..43: underframe, fuel tank, cowcatcher, bogies
    roof_top = 4
    eave_y = 14
    body_bot = 36
    u_rear = 4
    u_cab_start = 80   # cab begins here
    u_nose_top = 98    # roof slopes down from 98 -> 107
    u_front = 107      # front nose vertical face

    # 1) Rear accordion coupler / buffer
    rect_u(0, 17, 4, 18, "coal")
    rect_u(1, 18, 2, 16, "soot")
    for y in range(18, 34, 3):
        set_u(2, y, "graphite")
    rect_u(1, 34, 3, 3, "irondark")
    set_u(0, 35, "steel")

    # 2) Main body silhouette (rear to sloped nose)
    for y in range(roof_top, body_bot + 1):
        # Nose taper near roof and cab front
        if y < eave_y:
            t_roof = (y - roof_top) / max(1, eave_y - roof_top)
            u_max = int(u_nose_top + t_roof * (u_front - u_nose_top - 2))
            u_min = u_rear + (1 if y == roof_top else 0)
        elif y < 27:
            t_win = (y - eave_y) / 13.0
            u_max = int(u_front - 2 + t_win * 2)
            u_min = u_rear
        else:
            u_max = u_front
            u_min = u_rear

        for u in range(u_min, u_max + 1):
            x = ux(u)
            # Lighting bias: upper-left light (smaller x is slightly brighter)
            light_x = (1.0 - x / float(W)) * 0.65
            dith = (bayer(x, y) - 0.5) * 0.45

            if y < eave_y:
                # 3/4 arched steel roof (brighter along upper crown y=5..8)
                crown = 1.0 - abs((y - 7.0) / 6.5)
                v = 2.4 + crown * 2.5 + light_x + dith
                # Subtle roof seam ribs every 14 px
                if (u - u_rear) % 14 == 0 and u < u_nose_top - 2:
                    v -= 1.0
                # Soot streak around exhaust stack (u=38..50)
                if 34 <= u <= 54 and 5 <= y <= 12:
                    dist = abs(u - 44) / 10.0 + abs(y - 8) / 5.0
                    if dist < 1.2:
                        v -= (1.2 - dist) * 1.6
                col = rstep(ROOF, v)
                if y == roof_top:
                    col = "tinlight" if x < W // 2 else "tin"
            elif y == eave_y:
                # Rain gutter / roof overhang shadow
                col = "soot" if u < u_max else "graphite"
            else:
                # South-facing body wall: deep Soviet red + cream stripe (26..29) + gold pinstripe (25, 30)
                if y in (26, 27, 28, 29):
                    v = 3.8 - (y - 26) * 0.45 + light_x * 0.6 + dith
                    col = rstep(CREAM, v)
                elif y == 25:
                    col = "gold" if (u % 2 == 0) else "brass"
                elif y == 30:
                    col = "oxblood"
                else:
                    # Red enamel body, darker toward bottom skirt & shadow edge
                    t_wall = (y - eave_y) / float(body_bot - eave_y)
                    v = 4.3 - t_wall * 2.4 + light_x + dith
                    if y == eave_y + 1:
                        v -= 1.2  # shadow under roof eave
                    if u == u_max:
                        v -= 1.1  # bevel edge on nose
                    # Vertical engine-room panel seams
                    if u in (26, 52, 78):
                        v -= 1.1
                    col = rstep(RED_BODY, v)
            cv.set(x, y, col)

    # 3) Classic Soviet cream chevron "V" on the nose front (u = 99..107, y = 26..33)
    for y in range(26, 33):
        shift = (y - 26) // 2
        for du in range(0, 4):
            u = u_front - du - shift
            if u >= u_cab_start + 16:
                set_u(u, y, "cream" if y < 30 else "biscuit")
    # Small Soviet red/gold nose star emblem on the front bevel
    set_u(u_front - 1, 29, "signalred")
    set_u(u_front - 2, 29, "gold")
    set_u(u_front - 1, 28, "gold")

    # 4) Roof equipment: diesel exhaust stack, radiator fan housing, air horn
    # Exhaust stack (u = 41..47)
    rect_u(41, 1, 7, 5, "graphite")
    rect_u(42, 1, 5, 2, "soot")
    rect_u(42, 0, 5, 1, "void")      # open flue mouth
    rect_u(41, 2, 1, 4, "steel")
    rect_u(47, 2, 1, 4, "soot")
    # Radiator fan blister (u = 16..31)
    rect_u(16, 2, 16, 4, "steeldark")
    rect_u(17, 2, 14, 2, "tin")
    for u in range(18, 31, 2):
        set_u(u, 3, "graphite")
        set_u(u, 4, "soot")
    # Second smaller roof vent (u = 60..69)
    rect_u(60, 2, 10, 3, "steeldark")
    rect_u(61, 2, 8, 1, "tinlight")
    # Brass twin air horns above cab (u = 89..95)
    rect_u(90, 2, 5, 2, "brass")
    rect_u(91, 2, 3, 1, "gold")
    set_u(95, 2, "brassdark")

    # 5) Engine-room portholes & louvered ventilation grilles (u = 8..74)
    # Three recessed ventilation louver bays
    for bx in (10, 31, 55):
        rect_u(bx, 17, 16, 7, "oxblood")
        for u in range(bx + 1, bx + 15):
            for y in range(18, 23):
                col = "void" if (y % 2 == 0) else ("maroon" if u % 2 == 0 else "oxblood")
                set_u(u, y, col)
        # subtle top highlight on louver frame
        for u in range(bx, bx + 16):
            set_u(u, 24, "brick")

    # Two small circular/square engine-room windows between louver bays (warm glow)
    for wx in (27, 50):
        rect_u(wx, 18, 3, 4, "oxblood")
        rect_u(wx + 1, 19, 1, 2, "amber")

    # 6) Cab door + silver vertical handrails (u = 79..85)
    rect_u(79, 16, 7, 20, "oxblood")
    rect_u(80, 17, 5, 18, "maroon")
    # door window
    rect_u(81, 18, 3, 6, "windowdark")
    rect_u(81, 19, 3, 4, "amber")
    # cream stripe continues across door
    rect_u(80, 26, 5, 4, "biscuit")
    # silver grab rails either side of door
    for y in range(18, 35):
        set_u(78, y, "silver" if y % 2 == 0 else "steel")
        set_u(86, y, "silver" if y % 2 == 0 else "steel")

    # 7) Cab side window + wraparound windscreen (warm lit cab with conductor silhouette!)
    # Side cab window (u = 88..97, y = 17..23)
    rect_u(88, 16, 11, 8, "oxblood")
    for y in range(17, 23):
        for u in range(89, 98):
            v = 1.6 + (y - 17) * 0.5 + (u - 89) * 0.25 + (bayer(ux(u), y) - 0.5) * 0.4
            set_u(u, y, rstep(LIT_WIN, v))
    # Conductor silhouette in peaked cap inside cab
    rect_u(92, 18, 4, 1, "navy")       # cap visor
    rect_u(93, 19, 3, 2, "ink")        # head
    rect_u(92, 21, 5, 2, "ink")        # shoulders

    # Front wraparound windscreen (u = 100..105, y = 16..23)
    for y in range(16, 23):
        u0 = 100
        u1 = 104 + (1 if y >= 19 else 0)
        for u in range(u0, u1 + 1):
            v = 2.8 + (y - 16) * 0.4 + (bayer(ux(u), y) - 0.5) * 0.4
            set_u(u, y, rstep(LIT_WIN, v))
        set_u(u0 - 1, y, "oxblood")    # A-pillar

    # 8) Brass "640" number plate on the lower side (unmirrored!)
    plate_x = ux(62) - 8
    cv.rect(plate_x, 30, 17, 7, "brassdark")
    cv.rect(plate_x + 1, 31, 15, 5, "cream")
    text(cv, plate_x + 3, 31, "640", "oxblood")

    # 9) Headlight & red marker light on nose + front buffer/cowcatcher
    # Bright headlight (u = 105..107, y = 31..34)
    rect_u(105, 31, 3, 4, "brassdark")
    rect_u(106, 32, 2, 2, "lamplight")
    set_u(107, 32, "white")
    # Small red marker lamp
    set_u(106, 24, "signalred")
    set_u(107, 24, "coral")

    # Cowcatcher / snowplow + buffer beam at front (u = 106..111, y = 35..41)
    rect_u(106, 35, 4, 3, "soot")
    rect_u(107, 36, 4, 1, "signalred")
    for y in range(38, 42):
        w = 3 + (y - 38) // 2
        for du in range(w):
            col = "crimson" if (y + du) % 2 == 0 else "ivory"
            set_u(106 + du, y, col)
        set_u(106 + w, y, "void")
    rect_u(106, 42, 5, 1, "void")

    # 10) Underframe, heavy fuel tank, and two 2-axle bogies
    rect_u(u_rear, 37, u_front - u_rear + 1, 3, "coal")
    rect_u(u_rear + 1, 37, u_front - u_rear - 1, 1, "graphite")
    # Central diesel fuel tank between bogies
    rect_u(42, 38, 28, 5, "soot")
    rect_u(43, 39, 26, 2, "graphite")
    rect_u(44, 41, 24, 1, "void")
    # Bogies (in screen coordinates)
    _draw_bogie(cv, ux(24), H - 1)
    _draw_bogie(cv, ux(88), H - 1)

    # Crisp dark outline around silhouette (just top edge & front/rear edges)
    for u in range(u_rear, u_nose_top + 1):
        if cv.get(ux(u), roof_top - 1) is None:
            set_u(u, roof_top - 1, "void")

    return cv


def _draw_coach() -> Canvas:
    """104x44 3/4 top-down classic Soviet dark-green passenger coach with cream band."""
    W, H = 104, 44
    cv = Canvas(W, H)

    roof_top = 5
    eave_y = 14
    body_bot = 36
    x0, x1 = 3, W - 4

    # Accordion rubber bellows couplers at both ends
    for bx in (0, W - 3):
        cv.rect(bx, 15, 3, 21, "coal")
        cv.rect(bx + 1, 16, 1, 19, "soot")
        for y in range(17, 35, 3):
            cv.set(bx + 1, y, "graphite")
        cv.rect(bx, 35, 3, 3, "irondark")

    # Main roof + green body with cream window band (aligned with locomotive stripe at y=26..29!)
    for y in range(roof_top, body_bot + 1):
        for x in range(x0, x1 + 1):
            light_x = (1.0 - x / float(W)) * 0.55
            dith = (bayer(x, y) - 0.5) * 0.45

            if y < eave_y:
                crown = 1.0 - abs((y - 8.0) / 5.5)
                v = 2.3 + crown * 2.4 + light_x + dith
                if (x - x0) % 16 == 0:
                    v -= 0.9
                col = rstep(ROOF, v)
                if y == roof_top:
                    col = "tinlight" if x < W // 2 else "tin"
            elif y == eave_y:
                col = "soot"
            else:
                if y in (26, 27, 28):
                    v = 3.8 - (y - 26) * 0.45 + light_x * 0.5 + dith
                    col = rstep(CREAM, v)
                elif y == 25:
                    col = "golddark"
                elif y == 29:
                    col = "pinedark"
                else:
                    t_wall = (y - eave_y) / float(body_bot - eave_y)
                    v = 4.2 - t_wall * 2.5 + light_x + dith
                    if y == eave_y + 1:
                        v -= 1.2
                    # Subtle horizontal corrugation ribs on lower green wall (classic Soviet coach!)
                    if y in (31, 33, 35):
                        v -= 0.75
                    col = rstep(GREEN_BODY, v)
            cv.set(x, y, col)

    # 4 cylindrical Soviet roof ventilators ("deflectors")
    for vx in (16, 38, 62, 84):
        cv.rect(vx, 3, 6, 3, "steeldark")
        cv.rect(vx + 1, 3, 4, 1, "tinlight")
        cv.hline(vx, 6, 6, "soot")

    # End vestibule doors + grab rails (left x=5..11, right x=W-12..W-6)
    for dx in (5, W - 12):
        cv.rect(dx, 16, 7, 20, "pinedark")
        cv.rect(dx + 1, 17, 5, 18, "thicket")
        cv.rect(dx + 2, 18, 3, 6, "windowdark")
        cv.rect(dx + 2, 19, 3, 4, "lamport")
        cv.rect(dx + 1, 26, 5, 3, "tan")
        for y in range(18, 35):
            cv.set(dx - 1, y, "silver" if y % 2 == 0 else "steel")
            cv.set(dx + 7, y, "silver" if y % 2 == 0 else "steel")

    # 6 passenger windows (most warmly lit, some with passenger silhouettes & curtains!)
    for idx, wx in enumerate(range(15, 86, 12)):
        cv.rect(wx, 16, 10, 8, "pinedark")
        cv.frame(wx, 16, 10, 8, "soot")
        lit = idx != 2  # one dim compartment for authentic lived-in rhythm
        for y in range(17, 23):
            for x in range(wx + 1, wx + 9):
                if lit:
                    v = 1.4 + (y - 17) * 0.55 + (bayer(x, y) - 0.5) * 0.4
                    cv.set(x, y, rstep(LIT_WIN, v))
                else:
                    v = 1.2 + (y - 17) * 0.2
                    cv.set(x, y, rstep(DARK_WIN, v))
        # Upper sliding transom bar
        cv.hline(wx + 1, 18, 8, "steel")
        if lit:
            # Tiny Soviet curtain on one side
            cv.vline(wx + 1, 19, 4, "linen")
            # Passenger silhouette in half the windows
            if idx in (0, 3, 4):
                px = wx + (4 if idx % 2 == 0 else 3)
                cv.rect(px, 20, 3, 3, "ink")
                cv.rect(px + 1, 19, 2, 1, "ink")

    # Underframe + battery boxes + two 2-axle bogies
    cv.rect(x0, 37, x1 - x0 + 1, 3, "coal")
    cv.hline(x0 + 1, 37, x1 - x0 - 1, "graphite")
    # Battery & brake reservoir boxes under center
    cv.rect(38, 38, 14, 4, "soot")
    cv.hline(39, 39, 12, "graphite")
    cv.rect(55, 38, 10, 3, "soot")
    cv.hline(56, 39, 8, "irondark")

    _draw_bogie(cv, 21, H - 1)
    _draw_bogie(cv, W - 22, H - 1)

    for x in range(x0, x1 + 1):
        if cv.get(x, roof_top - 1) is None:
            cv.set(x, roof_top - 1, "void")

    return cv


def generate() -> list[tuple[str, Canvas]]:
    loco_e = _draw_loco(facing_east=True)
    loco_w = _draw_loco(facing_east=False)
    coach = _draw_coach()
    write_sprite(loco_e, "train_loco_east")
    write_sprite(loco_w, "train_loco_west")
    write_sprite(coach, "train_coach")
    return [
        ("train_loco_east", loco_e),
        ("train_loco_west", loco_w),
        ("train_coach", coach),
    ]


if __name__ == "__main__":
    items = generate()
    print("Generated train sprites:", [n for n, _ in items])
    if len(sys.argv) >= 3 and sys.argv[1] == "--preview":
        from PIL import Image
        out = Path(sys.argv[2])
        scale = 3
        pad = 8
        w = max(c.w for _, c in items) + pad * 2
        h = sum(c.h + pad for _, c in items) + pad
        im = Image.new("RGB", (w, h), (78, 76, 72))
        y = pad
        for _, c in items:
            im.paste(to_image(c, bg=(78, 76, 72)), (pad, y))
            y += c.h + pad
        im = im.resize((w * scale, h * scale), Image.NEAREST)
        out.parent.mkdir(parents=True, exist_ok=True)
        im.save(out)
        print("Saved preview:", out)
