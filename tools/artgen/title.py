"""Title screen art: a dusk panorama of the station with the 6:40 waiting at the platform.

Layers (sprites, palette-index):
  title_sky      480x270  dithered dusk gradient, moon, sunset glow behind the train
  title_far      520x112  hills, panel blocks, chapel, chimney: silhouettes with lit windows
  title_station  480x150  canopy, departure board, clock, lamp, the 6:40, platform
  title_cloud_a/b         thin dithered cloud streaks that drift
  title_logo     ~290x60  "FREE TOWN" in brass letters on a red enamel plaque

Also writes content/data/title_scene.json: where smoke rises, what glows and blinks,
so the C# title scene animates the right pixels without hardcoding them.

Light: the sun has just set behind the train (right); rims catch warm light from the right,
the sky side (left) is cool. Run: python3 title.py [preview.png]
"""
from __future__ import annotations

import json
import math
import random
import sys
from pathlib import Path

from pix import CONTENT, Canvas, bayer, darker, hash2, lighter, rstep, vnoise, write_sprite
from shapes import text, text_center, text_width

W, H = 480, 270
FAR_Y, FAR_W, FAR_H = 98, 520, 120       # far layer drawn at x = -20 + parallax, y = FAR_Y
ST_Y, ST_H = 120, 150                     # station layer drawn at y = ST_Y
PLATFORM_Y = 226                          # screen y of the platform's back edge

SKY = ["abyss", "night", "indigo", "twilight", "violet", "mauve", "coral", "salmon", "afterglow", "apricot", "peach"]
SIL_FAR = ["ink", "aubergine", "twilight", "violet", "mauve"]       # far hills, lit by the afterglow
SIL = ["void", "ink", "night", "denimdark", "slateblue", "storm"]       # buildings
RED = ["void", "oxblood", "brickdeep", "maroon", "crimson", "signalred", "coral"]
CREAM = ["sepia", "tan", "biscuit", "cream", "ivory"]
STEEL = ["void", "soot", "graphite", "gunmetal", "slate", "pebble"]
CONC = ["void", "ink", "soot", "graphite", "cinder", "pavement", "concrete"]
LIT = ["lamport", "amber", "honey", "lamplight"]

OUT: list[tuple[str, Canvas]] = []
SCENE: dict = {"smoke": [], "glows": [], "blink": []}


def save(cv: Canvas, sid: str) -> None:
    write_sprite(cv, sid)
    OUT.append((sid, cv))


# ======================================================================== sky
def sky() -> None:
    cv = Canvas(W, H)
    sun_x, sun_y = 400, 214
    for y in range(H):
        for x in range(W):
            t = y / 214.0                                   # 0 top .. 1 horizon
            d = math.hypot((x - sun_x) / 300.0, (y - sun_y) / 120.0)
            glow = max(0.0, 1.0 - d) ** 1.6                 # warm pool where the sun went down
            v = t ** 1.35 * 6.2 + glow * 4.6
            v += (vnoise(x / 60.0, y / 9.0, 3) - 0.5) * 0.5   # soft banding, like thin haze
            cv.set(x, y, rstep(SKY, v + (bayer(x, y) - 0.5) * 0.9))
    # moon, upper left, with a faint halo
    mx, my = 50, 40
    for y in range(my - 16, my + 17):
        for x in range(mx - 16, mx + 17):
            r = math.hypot(x - mx, y - my)
            if 7.5 < r < 15 and bayer(x, y) < (15 - r) / 18:
                cv.set(x, y, lighter(cv.get(x, y) or "night"))
    cv.ellipse(mx, my, 7, 7, "moon")
    cv.ellipse(mx - 1, my - 1, 5.5, 5.5, "frost")
    for (x, y, c) in ((mx + 2, my + 1, "ice"), (mx - 2, my + 3, "ice"), (mx + 3, my - 3, "moon"), (mx + 1, my + 4, "moon")):
        cv.set(x, y, c)
    cv.ellipse(mx + 3, my - 1, 6, 7, None)                  # crescent bite
    for y in range(my - 8, my + 9):
        for x in range(mx - 8, mx + 9):
            if cv.get(x, y) is None:
                t = y / 214.0
                cv.set(x, y, rstep(SKY, t ** 1.35 * 6.2 + (bayer(x, y) - 0.5) * 0.9))
    save(cv, "title_sky")


def cloud(sid: str, w: int, h: int, seed: int, warm: bool) -> None:
    cv = Canvas(w, h)
    ramp = ["twilight", "violet", "mauve", "salmon", "afterglow"] if warm else ["night", "twilight", "dusk", "mauve"]
    for y in range(h):
        for x in range(w):
            u = (x / w - 0.5) * 2
            v = (y / h - 0.5) * 2
            body = 1 - (u * u * 0.9 + v * v * 1.8)
            body += (vnoise(x / 14.0, y / 3.0, seed) - 0.5) * 0.9
            if body > 0.15 and bayer(x, y) < min(1.0, body * 1.4):
                lit = (1 - (y / h)) * 0.8 + (x / w) * (0.9 if warm else 0.2)
                cv.set(x, y, rstep(ramp, 0.8 + lit * (len(ramp) - 1.5)))
    save(cv, sid)


# ======================================================================== far skyline
def far() -> None:
    cv = Canvas(FAR_W, FAR_H)
    rng = random.Random(11)
    base = FAR_H - 1
    # rolling hills (furthest), warm rim from the afterglow
    for x in range(FAR_W):
        hy = int(58 + math.sin(x / 47.0) * 9 + math.sin(x / 13.0 + 1) * 3 + vnoise(x / 20.0, 0, 5) * 6)
        for y in range(hy, base + 1):
            v = 2.6 - (y - hy) / 30.0 + (0.9 if y - hy < 2 and x > 220 else 0)
            cv.set(x, y, rstep(SIL_FAR, v + (bayer(x, y) - 0.5) * 0.6))

    def block(x0, w, h, floors, seed, lit=0.3):
        top = base - h
        for y in range(top, base + 1):
            for x in range(x0, x0 + w):
                v = 1.45 + (0.9 if x == x0 + w - 1 else 0) + (0.7 if y == top else 0) + (bayer(x, y) - 0.5) * 0.5
                cv.set(x, y, rstep(SIL, v))
        cv.hline(x0 - 1, top - 1, w + 2, "ink")                # parapet
        r = random.Random(seed)
        fh = max(5, h // floors)
        for f in range(floors):
            wy = top + 3 + f * fh
            if wy + 2 > base - 1:
                break
            for wx in range(x0 + 2, x0 + w - 2, 4):
                if r.random() < lit:
                    c = r.choice(LIT)
                    cv.rect(wx, wy, 2, 2, c)
                    cv.set(wx, wy + 1, darker(c))
                else:
                    cv.rect(wx, wy, 2, 2, "ink")
        return top

    # panel blocks, the chapel, a chimney, a water tower: left to right
    tops = {}
    for (x0, w, h, fl, sd) in ((4, 46, 52, 9, 1), (58, 30, 36, 5, 2), (96, 54, 60, 9, 3), (182, 40, 44, 7, 4),
                               (226, 22, 30, 4, 5), (318, 50, 48, 9, 6), (376, 34, 38, 6, 7), (414, 64, 56, 9, 8),
                               (482, 36, 34, 5, 9)):
        tops[x0] = block(x0, w, h, fl, sd)
    # rooftop clutter: antennas and a sign frame on the tallest block
    for (x, y0) in ((112, tops[96]), (130, tops[96]), (20, tops[4]), (440, tops[414])):
        cv.vline(x, y0 - 6, 6, "ink"); cv.hline(x - 2, y0 - 5, 5, "ink")
    # chapel: onion dome between the blocks
    cx = 160
    cv.rect(cx - 9, base - 26, 18, 27, rstep(SIL, 1.6)); cv.vline(cx + 8, base - 26, 27, rstep(SIL, 3))
    cv.rect(cx - 5, base - 36, 10, 10, rstep(SIL, 1.7))
    cv.ellipse(cx, base - 42, 7, 7, rstep(SIL, 1.8)); cv.ellipse(cx, base - 48, 3, 4, rstep(SIL, 1.8))
    for k in range(4):
        cv.set(cx + 3 + k // 2, base - 46 + k, "mauve")                  # warm rim on the dome
    cv.vline(cx, base - 58, 6, "ink"); cv.hline(cx - 2, base - 55, 5, "ink")
    cv.rect(cx - 1, base - 20, 2, 5, "amber")                              # a candle in the window
    # boiler-house chimney with an aviation light (blinks in game)
    chx = 380
    for y in range(base - 92, base + 1):
        w = 5 + (y - (base - 92)) // 22
        for x in range(chx - w // 2, chx + (w + 1) // 2):
            cv.set(x, y, rstep(SIL, 1.5 + (0.9 if x >= chx + w // 2 - 1 else 0)))
        if (y - (base - 92)) % 14 == 6:
            cv.hline(chx - w // 2, y, w, "signalred" if (y // 14) % 2 else "ivory")
    cv.rect(chx - 3, base - 93, 6, 2, "ink")
    SCENE["blink"].append({"x": -20 + chx - 1, "y": FAR_Y + base - 95, "w": 2, "h": 2, "color": "signalred",
                           "period": 1.6, "duty": 0.35, "layer": "far"})
    SCENE["smoke"].append({"x": -20 + chx, "y": FAR_Y + base - 94, "rate": 1.8, "size": 2.4, "layer": "far",
                           "drift": 6})
    # water tower
    wx = 300
    for lx in (wx - 6, wx + 6):
        cv.line(lx, base, wx + (lx - wx) // 3, base - 30, "ink")
    cv.hline(wx - 6, base - 15, 13, "ink")
    cv.ellipse(wx, base - 36, 9, 7, rstep(SIL, 1.6)); cv.rect(wx - 9, base - 36, 19, 3, rstep(SIL, 1.6))
    for k in range(5):
        cv.set(wx + 6 + k // 3, base - 41 + k, "mauve")
    # power line pylons across the hills
    for px in (40, 250, 470):
        py = 70
        cv.line(px - 5, base - 20, px, py - 16, "ink"); cv.line(px + 5, base - 20, px, py - 16, "ink")
        cv.hline(px - 7, py - 12, 15, "ink"); cv.hline(px - 5, py - 7, 11, "ink")
    for (a, b) in ((40, 250), (250, 470)):
        for x in range(a, b):
            t = (x - a) / (b - a)
            y = int(58 - 12 + math.sin(t * math.pi) * 8)
            if cv.get(x, y) is None or cv.get(x, y) in SKY:
                cv.set(x, y, "ink")
    save(cv, "title_far")


# ======================================================================== station + the 6:40
def station() -> None:
    cv = Canvas(W, ST_H)
    py = PLATFORM_Y - ST_Y           # platform back edge in layer coords
    rail_y = py - 4

    # --- ballast and rails behind the platform edge
    for y in range(rail_y - 8, py):
        for x in range(W):
            cv.set(x, y, rstep(CONC, 2.4 + (hash2(x, y, 4) - 0.5) * 1.6))
    cv.hline(0, rail_y - 2, W, "gunmetal"); cv.hline(0, rail_y - 1, W, "soot")
    cv.hline(0, rail_y + 2, W, "slate"); cv.hline(0, rail_y + 3, W, "soot")

    # --- the 6:40: a red-and-cream diesel facing left, cab lit
    tx0, tx1 = 248, 478
    roof, floor = 26, rail_y - 4
    nose = 26
    for y in range(roof, floor + 1):
        for x in range(tx0, tx1):
            # nose slopes back toward the roof
            if x < tx0 + nose and (x - tx0) < (nose - (y - roof) * 0.75) * 0.9:
                continue
            band = roof + 30 <= y <= roof + 36
            ramp = CREAM if band else RED
            v = 3.2 + (1.4 if y < roof + 3 else 0) - (y - roof) / 40.0
            v += 1.0 if x > tx1 - 70 and y < roof + 6 else 0                  # warm roof catch near the sun
            cv.set(x, y, rstep(ramp, v + (bayer(x, y) - 0.5) * 0.5))
    # rim light along the roof and the nose slope (sunset behind, to the right)
    for x in range(tx0 + nose, tx1):
        cv.set(x, roof, "peach" if x > tx1 - 120 else "coral")
    for y in range(roof, roof + 34):
        xs = tx0 + int((nose - (y - roof) * 0.75) * 0.9)
        cv.set(xs, y, "coral"); cv.set(xs - 1, y, "oxblood")
    # cab windscreen and side windows, lit warm from inside
    for y in range(roof + 6, roof + 20):
        xs = tx0 + int((nose - (y - roof) * 0.75) * 0.9) + 2
        for x in range(xs, xs + 14):
            cv.set(x, y, rstep(LIT, 1.5 + (x - xs) / 10 + (bayer(x, y) - 0.5)))
    cv.vline(tx0 + 20, roof + 6, 14, "oxblood")
    for k, wx in enumerate(range(tx0 + 48, tx1 - 20, 26)):
        cv.rect(wx - 1, roof + 7, 18, 13, "oxblood")
        lit = k % 3 != 1
        for y in range(roof + 8, roof + 19):
            for x in range(wx, wx + 16):
                c = rstep(LIT, 1.0 + (y - roof - 8) / 8 + (bayer(x, y) - 0.5)) if lit else rstep(STEEL, 1.4)
                cv.set(x, y, c)
        if lit:
            cv.rect(wx + 3, roof + 12, 4, 7, "ink")                                # someone's head and shoulders
            cv.rect(wx + 2, roof + 15, 6, 4, "ink")
    # the conductor in the cab
    cv.rect(tx0 + 16, roof + 10, 4, 5, "ink"); cv.rect(tx0 + 15, roof + 9, 6, 2, "navy")
    # grilles, doors, handrails
    for x in range(tx1 - 60, tx1 - 10, 3):
        cv.vline(x, roof + 40, 10, "oxblood")
    for dx in (tx0 + 36, tx1 - 76):
        cv.frame(dx, roof + 6, 10, floor - roof - 8, "oxblood"); cv.vline(dx + 11, roof + 10, 20, "silver")
    # number plate and headlight on the nose
    cv.rect(tx0 + 6, roof + 40, 18, 9, "brassdark"); cv.rect(tx0 + 7, roof + 41, 16, 7, "cream")
    text(cv, tx0 + 9, roof + 42, "640", "oxblood")
    hx, hy = tx0 + 4, floor - 8
    cv.ellipse(hx + 2, hy, 3, 3, "lamport"); cv.ellipse(hx + 2, hy, 2, 2, "lamplight"); cv.set(hx + 1, hy - 1, "white")
    SCENE["glows"].append({"x": hx + 2, "y": ST_Y + hy, "r": 18, "color": "lamplight", "beam": -1, "pulse": 0.08})
    cv.rect(tx0 + 4, floor - 14, 3, 2, "signalred")                               # marker light
    # roof gear: exhaust stack, horn, a fan grille
    cv.rect(tx0 + 120, roof - 6, 8, 6, "graphite"); cv.hline(tx0 + 120, roof - 6, 8, "slate"); cv.rect(tx0 + 121, roof - 7, 6, 1, "soot")
    SCENE["smoke"].append({"x": tx0 + 124, "y": ST_Y + roof - 8, "rate": 4.0, "size": 2.6, "layer": "station", "drift": 14})
    cv.rect(tx0 + 60, roof - 3, 12, 3, "gunmetal"); cv.hline(tx0 + 60, roof - 3, 12, "slate")
    cv.rect(tx0 + 40, roof - 4, 5, 2, "brass")
    # underframe and bogies, half hidden by the platform
    cv.rect(tx0 + 4, floor - 2, tx1 - tx0 - 8, 4, "soot")
    for bx in (tx0 + 40, tx1 - 60):
        for wx in (bx, bx + 22):
            cv.ellipse(wx, floor + 3, 6, 6, "graphite"); cv.ellipse(wx, floor + 3, 3, 3, "gunmetal")

    # --- platform: concrete slab, yellow line, joints; darker toward the viewer
    for y in range(py, ST_H):
        for x in range(W):
            d = (y - py) / (ST_H - py)
            v = 4.6 - d * 3.2 + (hash2(x // 3, y // 2, 8) - 0.5) * 0.7
            cv.set(x, y, rstep(CONC, v + (bayer(x, y) - 0.5) * 0.8))
    cv.hline(0, py, W, "cement"); cv.hline(0, py + 1, W, "concrete")
    for x in range(0, W, 2):
        cv.set(x, py + 4, "signalyellow"); cv.set(x + 1, py + 4, "mustard")
    for jx in range(18, W, 44):
        for y in range(py + 6, ST_H):
            off = (y - py) * (jx - W / 2) / 260
            cv.set(int(jx + off), y, "soot")

    # --- canopy on cast-iron posts over the left half of the platform
    c0, c1, ctop = 0, 232, 8
    for (x, y) in ((x, y) for y in range(ctop, ctop + 8) for x in range(c0, c1)):
        cv.set(x, y, rstep(STEEL, 2.6 + (1.2 if y == ctop else 0) - (y - ctop) / 6))
    for x in range(c0, c1, 6):                                                   # corrugation
        cv.vline(x, ctop + 1, 6, "soot")
    for y in range(ctop + 8, ctop + 11):                                         # lit underside
        cv.hline(c0, y, c1 - c0, rstep(LIT, 0.6 - (y - ctop - 8) * 0.3))
    for (px_, lamp) in ((22, True), (118, True), (214, False)):
        for y in range(ctop + 11, py):
            cv.hline(px_, y, 3, "soot"); cv.set(px_, y, "graphite")
        cv.rect(px_ - 2, py - 2, 7, 2, "graphite")
        for k in range(5):                                                       # cast-iron bracket
            cv.set(px_ - k - 1, ctop + 11 + k, "soot"); cv.set(px_ + 3 + k, ctop + 11 + k, "soot")
        if lamp:
            cv.rect(px_ + 8, ctop + 11, 5, 4, "lamplight"); cv.hline(px_ + 7, ctop + 11, 7, "graphite")
            SCENE["glows"].append({"x": px_ + 10, "y": ST_Y + ctop + 14, "r": 14, "color": "lamplight", "pulse": 0.05})
    # departure board hanging from the canopy
    bx0, by0, bw, bh = 40, ctop + 16, 128, 25
    for x in (bx0 + 10, bx0 + bw - 12):
        cv.vline(x, ctop + 11, 5, "graphite")
    cv.rect(bx0, by0, bw, bh, "graphite"); cv.rect(bx0 + 1, by0 + 1, bw - 2, bh - 2, "void")
    for y in range(by0 + 2, by0 + bh - 2, 2):
        cv.hline(bx0 + 2, y, bw - 4, "ink")                                      # split-flap rows
    text(cv, bx0 + 5, by0 + 4, "06:40  TERMINUS", "amber")
    text(cv, bx0 + 5, by0 + 12, "PLATFORM 1", "honey")
    dl = "DELAYED"
    dx = bx0 + bw - 6 - text_width(dl)
    text(cv, dx, by0 + 12, dl, "signalred")
    SCENE["blink"].append({"x": dx - 1, "y": ST_Y + by0 + 11, "w": text_width(dl) + 2, "h": 7, "color": "void",
                           "stripe": "ink", "stripePhase": 1,
                           "period": 1.2, "duty": 0.3, "layer": "station"})
    text(cv, bx0 + 5, by0 + 19 - 1, "", "honey")
    # station clock, stuck at 6:41
    ccx, ccy = 194, ctop + 26
    cv.vline(ccx, ctop + 11, 6, "graphite")
    cv.ellipse(ccx, ccy, 9, 9, "soot"); cv.ellipse(ccx, ccy, 8, 8, "ivory"); cv.ellipse(ccx - 1, ccy - 1, 6, 6, "white")
    for a in range(0, 360, 30):
        r = math.radians(a)
        cv.set(int(round(ccx + math.cos(r) * 7)), int(round(ccy + math.sin(r) * 7)), "graphite")
    for (ang, ln) in ((math.radians(6 * 41 - 90), 6), (math.radians(30 * 6.68 - 90), 4)):   # 6:41
        for k in range(ln + 1):
            cv.set(int(round(ccx + math.cos(ang) * k)), int(round(ccy + math.sin(ang) * k)), "ink")
    cv.set(ccx, ccy, "signalred")
    SCENE["glows"].append({"x": ccx, "y": ST_Y + ccy, "r": 11, "color": "ivory", "pulse": 0.0})

    # --- lamp post between canopy and train
    lx = 238
    for y in range(4, py):
        cv.vline(lx, y, 1, "soot"); cv.set(lx + 1, y, "graphite")
    cv.rect(lx - 3, py - 3, 7, 3, "soot")
    cv.line(lx, 6, lx - 6, 2, "soot")
    cv.rect(lx - 9, 2, 6, 3, "graphite"); cv.rect(lx - 8, 5, 4, 3, "lamplight"); cv.set(lx - 7, 5, "white")
    SCENE["glows"].append({"x": lx - 6, "y": ST_Y + 7, "r": 18, "color": "lamplight", "pulse": 0.06, "flicker": True})

    # --- on the platform: a bench, a suitcase with a tag, a pigeon
    bx = 150
    cv.rect(bx, py - 7, 36, 2, "bark"); cv.rect(bx, py - 4, 36, 2, "barkmid")
    cv.hline(bx, py - 7, 36, "sienna")
    for lx_ in (bx + 3, bx + 31):
        cv.rect(lx_, py - 2, 2, 4, "soot")
    sx, sy = 196, py - 7
    cv.rect(sx, sy, 14, 9, "sienna"); cv.hline(sx, sy, 14, "caramel"); cv.rect(sx, sy + 8, 14, 1, "trunkshadow")
    cv.rect(sx + 5, sy - 2, 4, 2, "bark"); cv.rect(sx + 2, sy + 3, 10, 1, "trunkshadow")
    cv.rect(sx + 14, sy + 2, 3, 4, "paper"); cv.set(sx + 15, sy + 3, "signalred")   # luggage tag
    for (x, y, c) in ((126, py - 2, "slate"), (127, py - 3, "slate"), (128, py - 3, "pebble"), (129, py - 4, "graphite"),
                      (126, py - 1, "signalyellow"), (125, py - 2, "gunmetal")):
        cv.set(x, y, c)

    save(cv, "title_station")


# ======================================================================== logo
# "Kafkaesque Adventures" in brass on a red enamel plaque, and a paper ribbon underneath:
# "in Transnistria and the Greater Eastern Europe".
GLYPHS = {
    "K": ["##..##", "##.##.", "####..", "###...", "####..", "##.##.", "##..##", "##..##"],
    "A": [".####.", "######", "##..##", "##..##", "######", "######", "##..##", "##..##"],
    "F": ["######", "######", "##....", "#####.", "#####.", "##....", "##....", "##...."],
    "E": ["######", "######", "##....", "#####.", "#####.", "##....", "######", "######"],
    "S": [".#####", "######", "##....", "#####.", ".#####", "....##", "######", "#####."],
    "Q": [".####.", "######", "##..##", "##..##", "##..##", "##.##.", "#####.", ".##.##"],
    "U": ["##..##", "##..##", "##..##", "##..##", "##..##", "##..##", "######", ".####."],
    "D": ["#####.", "######", "##..##", "##..##", "##..##", "##..##", "######", "#####."],
    "V": ["##..##", "##..##", "##..##", "##..##", "##..##", ".####.", ".####.", "..##.."],
    "N": ["##..##", "###.##", "######", "######", "##.###", "##..##", "##..##", "##..##"],
    "T": ["######", "######", "..##..", "..##..", "..##..", "..##..", "..##..", "..##.."],
    "R": ["#####.", "######", "##..##", "######", "#####.", "##.##.", "##..##", "##..##"],
}
SMALL = {
    "I": ["###", ".#.", ".#.", ".#.", ".#.", ".#.", "###"],
    "N": ["#...#", "##..#", "#.#.#", "#.#.#", "#..##", "#...#", "#...#"],
    "T": ["#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.."],
    "R": ["####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#"],
    "A": [".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
    "S": [".####", "#....", "#....", ".###.", "....#", "....#", "####."],
    "D": ["####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####."],
    "H": ["#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
    "E": ["#####", "#....", "#....", "####.", "#....", "#....", "#####"],
    "G": [".####", "#....", "#....", "#.###", "#...#", "#...#", ".###."],
    "O": [".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###."],
    "U": ["#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###."],
    "P": ["####.", "#...#", "#...#", "####.", "#....", "#....", "#...."],
    " ": ["..", "..", "..", "..", "..", "..", ".."],
}
LETTER = ["brassdark", "golddark", "brass", "gold", "honey", "cream", "ivory"]
PAPER = ["sepia", "tan", "biscuit", "linen", "cream", "ivory"]
LINES = ["KAFKAESQUE", "ADVENTURES"]
RIBBON = "IN TRANSNISTRIA AND THE GREATER EASTERN EUROPE"


def _big_mask(word: str, x0: int, y0: int, s: int) -> tuple[set, int]:
    mask: set[tuple[int, int]] = set()
    x = x0
    for c in word:
        g = GLYPHS[c]
        for gy, row in enumerate(g):
            for gx, bit in enumerate(row):
                if bit == "#":
                    for yy in range(s):
                        for xx in range(s):
                            mask.add((x + gx * s + xx, y0 + gy * s + yy))
        x += len(g[0]) * s + s
    return mask, x - s - x0


def _big_width(word: str, s: int) -> int:
    return sum(len(GLYPHS[c][0]) * s for c in word) + s * (len(word) - 1)


def _small_width(t: str) -> int:
    return sum(len(SMALL[c][0]) + 1 for c in t) - 1


def logo() -> None:
    s = 3
    tw = max(_big_width(w, s) for w in LINES)
    pw = tw + 48
    lh = 8 * s
    ph = lh * 2 + 7 + 24
    rw = _small_width(RIBBON) + 26
    cw = max(pw, rw + 16) + 4
    ch = 12 + ph + 14
    cv = Canvas(cw, ch)
    ox, oy = (cw - pw) // 2, 12
    # chains from the top edge
    for cx_ in (ox + 34, ox + pw - 35):
        for y in range(0, oy + 2):
            cv.set(cx_, y, "gunmetal" if y % 3 else "slate"); cv.set(cx_ + 1, y, "soot" if y % 3 else "graphite")
    # plaque: dark rim, brass bevel (lit top-left), red enamel with a soft top light
    cv.rect(ox + 2, oy + ph, pw - 2, 2, "void")
    for y in range(oy, oy + ph):
        for x in range(ox, ox + pw):
            if (x - ox in (0, pw - 1)) and (y - oy in (0, ph - 1)):
                continue
            e = min(x - ox, ox + pw - 1 - x, y - oy, oy + ph - 1 - y)
            if e == 0:
                c = "void"
            elif e <= 2:
                c = "gold" if (y - oy <= 2 or x - ox <= 2) else ("brassdark" if e == 1 else "brass")
                if y - oy >= ph - 3 or x - ox >= pw - 3:
                    c = "brassdark" if e == 1 else "golddark"
            elif e == 3:
                c = "oxblood"
            else:
                t = (y - oy - 3) / (ph - 6)
                c = rstep(RED, 4.6 - t * 1.6 + (vnoise(x / 9.0, y / 4.0, 2) - 0.5) * 0.4 + (bayer(x, y) - 0.5) * 0.5)
            cv.set(x, y, c)
    for (x, y) in ((ox + 5, oy + 5), (ox + pw - 7, oy + 5), (ox + 5, oy + ph - 7), (ox + pw - 7, oy + ph - 7)):
        cv.rect(x, y, 2, 2, "brass"); cv.set(x, y, "cream"); cv.set(x + 1, y + 1, "brassdark")
    # a thin brass rule between the two lines, with a star in the middle
    ry = oy + 8 + lh + 3
    for x in range(ox + 14, ox + pw - 14):
        cv.set(x, ry, "golddark" if (x // 2) % 2 else "brassdark")
    # letters: drop shadow, dark outline, then a bevelled brass face
    mask: set[tuple[int, int]] = set()
    tops = []
    for i, word in enumerate(LINES):
        ly = oy + 7 + i * (lh + 7)
        lx = ox + (pw - _big_width(word, s)) // 2
        m, _ = _big_mask(word, lx, ly, s)
        mask |= m
        tops.append(ly)
    for (px, py) in mask:
        for d in (1, 2):
            if (px + d, py + d) not in mask:
                cv.set(px + d, py + d, "oxblood" if d == 2 else "void")
    for (px, py) in mask:
        for (dx, dy) in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            if (px + dx, py + dy) not in mask:
                cv.set(px + dx, py + dy, "void")
    for (px, py) in mask:
        ly = max(t for t in tops if t <= py)
        t = (py - ly) / lh
        v = 5.4 - t * 3.6
        if (px - 1, py) not in mask or (px, py - 1) not in mask:
            v += 1.4
        if (px + 1, py) not in mask or (px, py + 1) not in mask:
            v -= 1.6
        if py - ly == 3 * s and (px + py) % 2 == 0:
            v += 0.6
        cv.set(px, py, rstep(LETTER, v + (bayer(px, py) - 0.5) * 0.6))
    for ly in tops:
        cv.set(ox + (pw - tw) // 2 + 1, ly + 1, "white")
    # paper ribbon across the bottom edge, with folded tails
    rx0 = (cw - rw) // 2
    ry0 = oy + ph - 8
    rh = 13
    for (tx, d) in ((rx0 - 8, 1), (rx0 + rw - 2, -1)):              # tails, tucked behind
        for y in range(ry0 + 4, ry0 + rh + 4):
            for k in range(10):
                x = tx + k
                notch = abs(y - (ry0 + 4 + rh / 2)) < (3 - abs(k - (0 if d == 1 else 9)) * 0.6)
                if not notch:
                    cv.set(x, y, rstep(PAPER, 1.4 + (bayer(x, y) - 0.5) * 0.6))
        cv.hline(tx, ry0 + rh + 4, 10, "trunkshadow")
    for (fx, d) in ((rx0, 1), (rx0 + rw - 3, -1)):                   # fold shadows
        for y in range(ry0 + 4, ry0 + rh + 4):
            cv.set(fx + (0 if d == 1 else 2), y, "sepia")
    for y in range(ry0, ry0 + rh):
        for x in range(rx0, rx0 + rw):
            t = (y - ry0) / rh
            cv.set(x, y, rstep(PAPER, 4.6 - t * 1.8 + (bayer(x, y) - 0.5) * 0.5))
    cv.hline(rx0, ry0, rw, "ivory"); cv.hline(rx0, ry0 + rh, rw, "sepia"); cv.hline(rx0 + 1, ry0 + rh + 1, rw - 2, "void")
    cv.vline(rx0 - 1, ry0, rh + 1, "sepia"); cv.vline(rx0 + rw, ry0, rh + 1, "sepia")
    x = rx0 + 13
    for c in RIBBON:
        g = SMALL[c]
        for gy, row in enumerate(g):
            for gx, bit in enumerate(row):
                if bit == "#":
                    cv.set(x + gx, ry0 + 3 + gy, "oxblood")
                    if cv.get(x + gx, ry0 + 4 + gy) not in ("oxblood",):
                        pass
        x += len(g[0]) + 1
    # tiny red diamonds at the ribbon ends
    for dx in (rx0 + 5, rx0 + rw - 7):
        cy = ry0 + rh // 2
        cv.set(dx + 1, cy - 1, "crimson"); cv.hline(dx, cy, 3, "crimson"); cv.set(dx + 1, cy + 1, "crimson")
    save(cv, "title_logo")
    SCENE["logo"] = {"w": cv.w, "h": cv.h}


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    SCENE.update({"smoke": [], "glows": [], "blink": []})
    sky()
    cloud("title_cloud_a", 150, 14, 21, warm=True)
    cloud("title_cloud_b", 110, 10, 33, warm=False)
    far()
    station()
    logo()
    SCENE["layers"] = {"farY": FAR_Y, "farX": -20, "stationY": ST_Y, "platformY": PLATFORM_Y}
    path = CONTENT / "data" / "title_scene.json"
    path.write_text(json.dumps(SCENE, indent=2) + "\n")
    return list(OUT)


def composite(scale: int = 2):
    """Preview of the stacked layers (no animation)."""
    from pix import PAL
    from PIL import Image

    def rgba(cv):
        im = Image.new("RGBA", (cv.w, cv.h), (0, 0, 0, 0))
        p = im.load()
        for y in range(cv.h):
            for x in range(cv.w):
                c = cv.px[y][x]
                if c is not None:
                    p[x, y] = PAL[c] + (255,)
        return im

    img = Image.new("RGB", (W, H))
    layers = {n: rgba(c) for n, c in OUT}
    def paste(name, x, y):
        im = layers[name].convert("RGBA")
        img.paste(im, (x, y), im)
    img.paste(layers["title_sky"].convert("RGB"), (0, 0))
    paste("title_cloud_a", 250, 120)
    paste("title_cloud_b", 40, 80)
    paste("title_far", -20, FAR_Y)
    paste("title_station", 0, ST_Y)
    lw = SCENE["logo"]["w"]
    paste("title_logo", (W - lw) // 2, 0)
    return img.resize((W * scale, H * scale), Image.NEAREST)


if __name__ == "__main__":
    generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/title.png")
    composite().save(out)
    print("wrote", len(OUT), "sprites ->", out)
