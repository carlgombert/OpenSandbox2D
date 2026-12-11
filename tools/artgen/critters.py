"""Critters: the farm chickens (content/data/critters.json, Scenes/WorldScene.Critters.cs).

Each look is one sprite strip, critter_chicken_<variant>.sprite.json: nine 16x16 frames side by side, the bird facing
east (the game mirrors it to face west), feet on the bottom row, centred on column 8:

  0 stand   1 peck   2 walk a   3 walk b   4 run a   5 run b   6 flap up   7 flap down   8 winded (beak open)

Drawn from parts (tail, body, neck, head, comb, wattle, beak, wing, legs) so every frame stays the same bird; the
silhouette gets a selective outline (each edge pixel a darker step of what it borders). Palette names only.

Run:  python3 critters.py [preview.png]
"""
from __future__ import annotations

from pix import Canvas, write_sprite

F = 16
FRAMES = ["stand", "peck", "walk_a", "walk_b", "run_a", "run_b", "flap_up", "flap_down", "winded"]

# role -> palette per look. b body, h highlight, s shade/belly, w wing, t tail, n neck hackles
LOOKS = {
    "white":    {"b": "white", "h": "white", "s": "frost", "w": "ivory", "t": "white", "n": "white",
                 "comb": "signalred", "beak": "honey", "leg": "gold", "eye": "soot"},
    "brown":    {"b": "sienna", "h": "tan", "s": "umber", "w": "umber", "t": "bark", "n": "tan",
                 "comb": "signalred", "beak": "honey", "leg": "gold", "eye": "soot"},
    "speckled": {"b": "fog", "h": "frost", "s": "ash", "w": "stone", "t": "stone", "n": "frost",
                 "comb": "signalred", "beak": "honey", "leg": "gold", "eye": "soot", "speckle": "graphite"},
    "rooster":  {"b": "sienna", "h": "amber", "s": "umber", "w": "maroon", "t": "thicket", "n": "amber",
                 "comb": "crimson", "beak": "honey", "leg": "gold", "eye": "soot", "sickle": "emerald"},
}

# per frame: body centre (x, y), lean (tail lift), head centre, leg phase, wing mode, beak open
POSE = {
    "stand":     dict(body=(7.0, 9.6), head=(11.6, 4.6), legs=(0, 0), wing="fold", beak=False),
    "peck":      dict(body=(7.4, 9.9), head=(12.6, 10.6), legs=(0, 0), wing="fold", beak=False, lean=1),
    "walk_a":    dict(body=(7.0, 9.6), head=(11.8, 4.8), legs=(-1, 1), wing="fold", beak=False),
    "walk_b":    dict(body=(7.0, 9.1), head=(12.0, 4.3), legs=(1, -1), wing="fold", beak=False),
    "run_a":     dict(body=(7.4, 9.4), head=(12.8, 6.2), legs=(-2, 2), wing="lift", beak=True, lean=1),
    "run_b":     dict(body=(7.4, 8.6), head=(13.0, 5.4), legs=(2, -2), wing="lift", beak=True, lean=1),
    "flap_up":   dict(body=(7.0, 8.4), head=(11.6, 3.6), legs=(-1, 0), wing="up", beak=True, hop=1),
    "flap_down": dict(body=(7.0, 8.0), head=(11.6, 3.2), legs=(0, -1), wing="down", beak=True, hop=1),
    "winded":    dict(body=(7.0, 10.4), head=(11.4, 6.0), legs=(0, 0), wing="droop", beak=True),
}


def _disc(cv: Canvas, cx: float, cy: float, rx: float, ry: float, c: str) -> None:
    for y in range(F):
        for x in range(F):
            if ((x + 0.5 - cx) / rx) ** 2 + ((y + 0.5 - cy) / ry) ** 2 <= 1.0:
                cv.set(x, y, c)


def _thick_line(cv: Canvas, x0: float, y0: float, x1: float, y1: float, r: float, c: str) -> None:
    n = 12
    for i in range(n + 1):
        t = i / n
        _disc(cv, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, r, r, c)


def frame(look: str, pose: str) -> Canvas:
    L = LOOKS[look]
    P = POSE[pose]
    rooster = look == "rooster"
    bx, by = P["body"]
    hx, hy = P["head"]
    lean = P.get("lean", 0)
    rx, ry = (4.6, 3.3) if not rooster else (4.8, 3.4)
    sil = Canvas(F, F)                                    # silhouette parts, outlined together

    # tail: a fan of feathers rising up and back from the rump (taller on the rooster, lifted when it leans)
    tx, ty = bx - rx + 1.2, by - 1.2
    tip = (bx - rx - 0.6, by - ry - (4.2 if rooster else 2.6) - lean)
    _thick_line(sil, tx, ty, tip[0], tip[1], 1.25, L["t"])
    _thick_line(sil, tx + 1.0, ty - 0.2, tip[0] + 1.4, tip[1] + 0.6, 1.0, L["t"])
    if rooster:                                            # the sickle feathers arch over and down
        _thick_line(sil, tip[0] + 0.4, tip[1] + 0.2, tip[0] - 1.0, tip[1] + 3.0, 0.75, L["sickle"])
        _thick_line(sil, tip[0] + 1.2, tip[1] + 0.6, tip[0] - 0.4, tip[1] + 4.2, 0.7, L["t"])

    # body, neck, head
    _disc(sil, bx, by, rx, ry, L["b"])
    _thick_line(sil, bx + rx - 2.0, by - ry + 1.6, hx - 0.4, hy + 0.6, 1.35, L["n"])
    _disc(sil, hx, hy, 1.75, 1.7, L["b"])
    # shading: a lit back, a shaded belly
    for y in range(F):
        for x in range(F):
            if sil.get(x, y) == L["b"]:
                if y + 0.5 > by + ry * 0.35:
                    sil.set(x, y, L["s"])
                elif y + 0.5 < by - ry * 0.45 and x + 0.5 < bx + 1:
                    sil.set(x, y, L["h"])
    if "speckle" in L:
        for (x, y) in ((4, 9), (7, 8), (9, 10), (5, 11), (8, 11), (6, 9), (10, 8), (3, 10), (9, 7), (7, 11)):
            if sil.get(x, int(y + by - 9.6)) is not None:
                sil.set(x, int(y + by - 9.6), L["speckle"])

    # wing
    wing = P["wing"]
    if wing == "fold":
        _disc(sil, bx - 0.6, by + 0.4, 2.8, 1.5, L["w"])
    elif wing == "lift":
        _disc(sil, bx - 0.9, by - 0.4, 3.0, 1.4, L["w"])
        _thick_line(sil, bx - 2.2, by - 0.6, bx - 4.4, by - 2.2, 0.8, L["w"])
    elif wing == "up":
        _thick_line(sil, bx - 0.4, by - 1.0, bx - 2.6, by - ry - 3.4, 1.3, L["w"])
        _thick_line(sil, bx + 0.6, by - 1.0, bx - 0.6, by - ry - 3.8, 1.0, L["h"])
    elif wing == "down":
        _thick_line(sil, bx - 0.4, by + 0.2, bx - 3.4, by + ry + 1.4, 1.3, L["w"])
    elif wing == "droop":
        _disc(sil, bx - 0.8, by + 1.2, 3.0, 1.5, L["w"])
        _thick_line(sil, bx - 2.6, by + 1.6, bx - 4.6, by + ry + 0.8, 0.8, L["w"])

    sil.outline(darken=2)

    cv = sil
    # comb and wattle (on top of the outline, so they read red)
    comb = [(0, -2), (-1, -2), (1, -2), (0, -3)] if not rooster else [(0, -2), (-1, -2), (1, -2), (0, -3), (-1, -3), (1, -3), (-1, -4)]
    if pose == "peck":
        comb = [(-1, -1), (-2, -1), (-1, -2)]
    for (dx, dy) in comb:
        cv.set(int(hx + dx), int(hy + dy), L["comb"])
    wat = [(1, 2)] if not rooster else [(1, 2), (1, 3)]
    if pose != "peck":
        for (dx, dy) in wat:
            cv.set(int(hx + dx), int(hy + dy), L["comb"])
    # beak, eye
    if pose == "peck":
        cv.set(int(hx + 1), int(hy + 2), L["beak"])
        cv.set(int(hx + 2), int(hy + 2), L["beak"])
        cv.set(int(hx), int(hy - 0.5), L["eye"])
    else:
        bxk, byk = int(hx + 2), int(hy)
        if P["beak"]:
            cv.set(bxk, byk - 1, L["beak"]); cv.set(bxk + 1, byk - 1, L["beak"])
            cv.set(bxk, byk + 1, L["beak"])
        else:
            cv.set(bxk, byk, L["beak"]); cv.set(bxk + 1, byk, L["beak"])
        cv.set(int(hx + 0.6), int(hy - 0.6), L["eye"])

    # legs: two thin legs from under the belly to the ground, toes pointing forward
    hop = P.get("hop", 0)
    foot_y = F - 1 - hop
    top = int(by + ry - 0.5)
    for i, off in enumerate(P["legs"]):
        lx = int(bx) - 1 + i * 2
        fx = lx + off
        for y in range(top, foot_y + 1):
            t = (y - top) / max(1, foot_y - top)
            cv.set(int(round(lx + (fx - lx) * t)), y, L["leg"])
        cv.set(fx + 1, foot_y, L["leg"])
        if hop == 0:
            cv.set(fx - 1, foot_y, L["leg"])
    return cv


def strip(look: str) -> Canvas:
    cv = Canvas(F * len(FRAMES), F)
    for i, pose in enumerate(FRAMES):
        cv.blit(frame(look, pose), i * F, 0)
    return cv


def generate() -> list[tuple[str, Canvas]]:
    out = []
    for look in LOOKS:
        sid = f"critter_chicken_{look}"
        cv = strip(look)
        write_sprite(cv, sid)
        out.append((sid, cv))
    return out


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/critters.png")
    sheet(items, out, scale=6, cols=1, bg=(104, 140, 76))
    print("wrote", len(items), "->", out)
