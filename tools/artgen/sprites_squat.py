"""LEG DAY minigame art (Ui/Minigames/SquatScreen): the rec's lifting corner, the lifter at eight squat depths
with the bar on their back, and the HUD glyphs (rep plates, strike sockets).

Seen from the mirror: the lifter faces us, the rack's uprights stand either side, and the mirror behind shows
the gym. Light from the upper left. Palette names only. The stage and the frames line up: a frame's bottom row
sits on the platform at STAGE FEET_Y, and the J-hooks and safeties sit just under the bar's top and bottom.

Run:  python3 sprites_squat.py [preview.png]
"""
from __future__ import annotations

import math

from pix import Canvas, RAMPS, bayer, hash2, rstep, write_sprite
from sprites_aquarium import poly

OUT: list[tuple[str, Canvas]] = []

STAGE_W, STAGE_H = 168, 112
FEET_Y = 100                    # stage row the lifter stands on
LIFT_W, LIFT_H = 120, 84        # one lifter frame; feet on the bottom row, centred
FRAMES = 8
CX = LIFT_W // 2
ANKLE = LIFT_H - 5

STEEL = RAMPS["metal"]          # soot .. chrome
RUBBER = ["coal", "soot", "graphite", "charcoal", "asphalt", "gunmetal"]
SKIN = RAMPS["skin"]            # skindeep .. skinfair
TEE = RAMPS["yellow"]           # golddark .. cream
SHORTS = RAMPS["blue"]          # abyss .. sky
RED = RAMPS["red"]
BLUE = RAMPS["blue"]


def save(cv: Canvas, sid: str) -> None:
    write_sprite(cv, sid)
    OUT.append((sid, cv))


# ---------------------------------------------------------------------- pose

def pose(d: float) -> dict[str, float]:
    """Joint positions for depth d (0 standing, 1 at the bottom). Front view, frame coordinates."""
    knee_y = ANKLE - 18 + 6 * d
    hip_y = ANKLE - 36 + 23 * d
    sh_y = hip_y - 21 + 4 * d              # leaning forward foreshortens the torso
    return {
        "foot_dx": 13, "knee_y": knee_y, "knee_dx": 11 + 8 * d,
        "hip_y": hip_y, "hip_dx": 7, "sh_y": sh_y, "sh_dx": 12,
        "bar_y": sh_y - 2, "head_y": sh_y - 14, "d": d,
    }


def bar_y_at(d: float) -> int:
    """Stage row of the bar's top edge at depth d."""
    return int(round(pose(d)["bar_y"])) + FEET_Y - (LIFT_H - 1)


# ---------------------------------------------------------------------- shading helpers

def capsule(cv: Canvas, x0: float, y0: float, x1: float, y1: float, r0: float, r1: float,
            ramp: list[str], mid: int) -> None:
    """A tapered limb, lit from the upper left: the side facing the light one step up, the far side down."""
    vx, vy = x1 - x0, y1 - y0
    ln2 = max(vx * vx + vy * vy, 1e-6)
    ln = math.sqrt(ln2)
    nx, ny = -vy / ln, vx / ln             # left-hand normal
    if nx * -1 + ny * -1 < 0:              # make the normal point toward the light (up-left)
        nx, ny = -nx, -ny
    xs0, xs1 = int(min(x0, x1) - max(r0, r1) - 2), int(max(x0, x1) + max(r0, r1) + 2)
    ys0, ys1 = int(min(y0, y1) - max(r0, r1) - 2), int(max(y0, y1) + max(r0, r1) + 2)
    for y in range(ys0, ys1 + 1):
        for x in range(xs0, xs1 + 1):
            px, py = x + 0.5 - x0, y + 0.5 - y0
            t = max(0.0, min(1.0, (px * vx + py * vy) / ln2))
            r = r0 + (r1 - r0) * t
            ox, oy = px - vx * t, py - vy * t
            dist = math.sqrt(ox * ox + oy * oy)
            if dist > r:
                continue
            side = (ox * nx + oy * ny) / max(r, 0.5)   # +1 lit edge .. -1 shadow edge
            idx = mid + (1 if side > 0.45 else -1 if side < -0.35 else 0)
            cv.set(x, y, rstep(ramp, idx))


def shaded_poly(cv: Canvas, pts: list[tuple[float, float]], ramp: list[str], mid: int, cx: float) -> None:
    """Fill a body part; the left third a step lighter, the right edge a step darker (light from the left)."""
    xs = [p[0] for p in pts]
    left, right = min(xs), max(xs)
    w = max(1.0, right - left)

    def col(x: int, y: int) -> str:
        f = (x + 0.5 - left) / w
        if f < 0.28:
            return rstep(ramp, mid + 1)
        if f > 0.8:
            return rstep(ramp, mid - 1)
        return rstep(ramp, mid)

    poly(cv, pts, col)


def selective_outline(cv: Canvas) -> None:
    """Darken the outermost opaque pixels two steps (hand-drawn look, keeps each part's hue)."""
    cv.outline(inner=True, darken=2)


# ---------------------------------------------------------------------- the stage

def stage() -> Canvas:
    cv = Canvas(STAGE_W, STAGE_H)
    wall = RAMPS["coolconcrete"]
    # wall: concrete panels with seams, a little noise
    for y in range(0, 60):
        for x in range(STAGE_W):
            n = hash2(x // 2, y // 2, 71)
            cv.set(x, y, rstep(wall, 2 + (1 if n > 0.78 else 0) - (1 if n < 0.08 else 0)))
    for y in (2, 58):
        cv.hline(0, y, STAGE_W, rstep(wall, 1))
    # strip light glow along the top
    for x in range(STAGE_W):
        cv.set(x, 0, "mist" if bayer(x, 0) < 0.6 else "fog")
        cv.set(x, 1, "fog" if bayer(x, 1) < 0.5 else "coolgrey")

    # the mirror: steel frame, glass gradient, the gym reflected faintly, diagonal glints
    mx0, my0, mx1, my1 = 6, 6, STAGE_W - 7, 55
    cv.rect(mx0 - 1, my0 - 1, mx1 - mx0 + 3, my1 - my0 + 3, "irondark")
    cv.hline(mx0 - 1, my0 - 1, mx1 - mx0 + 3, "steel")
    cv.vgrad(mx0, my0, mx1 - mx0 + 1, my1 - my0 + 1, RAMPS["glass"], 3.2, 2.0)
    # reflected far wall and a row of treadmills
    for x in range(mx0, mx1 + 1):
        if bayer(x, my0 + 2) < 0.5:
            cv.set(x, my0 + 1, "windowlight")
    for i, tx in enumerate(range(mx0 + 10, mx1 - 10, 26)):
        cv.rect(tx, 34, 12, 3, "harbor")
        cv.rect(tx + 1, 37, 10, 12, "windowdark")
        cv.vline(tx + 2, 28, 6, "harbor")
        cv.vline(tx + 9, 28, 6, "harbor")
        cv.hline(tx + 2, 28, 8, "window")
    # glints: slanted bands of light, soft at the edges and fading toward the bottom
    for bx, bw in ((30, 5), (40, 2), (122, 3)):
        for y in range(my0, my1 + 1):
            fade = 1.0 - (y - my0) / (my1 - my0 + 1) * 0.7
            for k in range(bw):
                x = bx + k + (my1 - y) // 2
                edge = k in (0, bw - 1)
                if mx0 <= x <= mx1 and bayer(x, y) < (0.4 if edge else 0.8) * fade:
                    cv.set(x, y, "windowlight" if edge else "foam")
    cv.hline(mx0, my1 + 1, mx1 - mx0 + 1, "lead")

    # baseboard and rubber floor with tile seams
    cv.rect(0, 59, STAGE_W, 2, "coal")
    for y in range(61, STAGE_H):
        for x in range(STAGE_W):
            seam = (x % 28 == 0) or ((y - 61) % 14 == 0)
            speck = hash2(x, y, 9) > 0.93
            cv.set(x, y, "soot" if seam else ("graphite" if speck else "charcoal"))
    # the lifting platform: rubber wings, a plank centre, a lit front lip
    px0, px1, py0, py1 = 18, STAGE_W - 19, 86, 104
    cv.rect(px0, py0, px1 - px0 + 1, py1 - py0 + 1, "asphalt")
    cv.hline(px0, py0, px1 - px0 + 1, "gunmetal")
    wood = RAMPS["wood"]
    wx0, wx1 = 50, STAGE_W - 51
    for y in range(py0 + 1, py1 - 1):
        for x in range(wx0, wx1 + 1):
            plank = (x - wx0) // 11
            n = hash2(x // 3, y, 31 + plank)
            cv.set(x, y, rstep(wood, 4 + (1 if n > 0.72 else 0) - (1 if (x - wx0) % 11 == 0 else 0)))
    cv.hline(wx0, py0 + 1, wx1 - wx0 + 1, rstep(wood, 6))
    cv.rect(px0, py1 - 1, px1 - px0 + 1, 2, "soot")
    cv.hline(px0, py1 + 1, px1 - px0 + 1, "coal")
    # chalk dust on the planks
    for i in range(12):
        x = wx0 + 4 + int(hash2(i, 3, 5) * (wx1 - wx0 - 8))
        y = py0 + 2 + int(hash2(i, 7, 5) * (py1 - py0 - 5))
        cv.set(x, y, "sawdust" if i % 3 else "bone")

    # the rack, front on: two uprights with holes, a crossbar, J-hooks under the bar, safeties under the bottom
    top = 9
    uprights = (24, STAGE_W - 28)
    for ux in uprights:
        cv.rect(ux, top, 4, FEET_Y + 2 - top, "iron")
        cv.vline(ux, top, FEET_Y + 2 - top, "steelight")
        cv.vline(ux + 3, top, FEET_Y + 2 - top, "irondark")
        for y in range(top + 4, FEET_Y, 4):
            cv.set(ux + 1, y, "soot")
            cv.set(ux + 2, y, "graphite")
        # foot plate
        cv.rect(ux - 3, FEET_Y + 2, 10, 2, "irondark")
        cv.hline(ux - 3, FEET_Y + 2, 10, "steel")
    cv.rect(uprights[0], top, uprights[1] - uprights[0] + 4, 3, "iron")
    cv.hline(uprights[0], top, uprights[1] - uprights[0] + 4, "steelight")
    cv.hline(uprights[0], top + 3, uprights[1] - uprights[0] + 4, "irondark")
    # pull-up bar knurl
    for x in range(uprights[0] + 6, uprights[1] - 2, 3):
        cv.set(x, top + 1, "lead")
    hook_y = bar_y_at(0.0) + 3
    safe_y = bar_y_at(1.0) + 4
    for ux, sgn in ((uprights[0], 1), (uprights[1], -1)):
        hx = ux + 4 if sgn > 0 else ux - 4
        cv.rect(min(hx, hx + 3 * sgn), hook_y, 4, 2, "steel")
        cv.set(hx + 3 * sgn if sgn > 0 else hx, hook_y - 1, "chrome")
        cv.rect(min(hx, hx + 7 * sgn), safe_y, 8, 2, "lead")
        cv.hline(min(hx, hx + 7 * sgn), safe_y, 8, "steel")

    # leaning plates on the left, a chalk bowl and a towel on the right
    for i, (x, h, c) in enumerate(((5, 22, "crimson"), (9, 20, "denimmid"), (13, 16, "signalyellow"))):
        cv.rect(x, FEET_Y + 2 - h, 3, h, "soot")
        cv.vline(x + 1, FEET_Y + 3 - h, h - 2, c)
        cv.set(x + 1, FEET_Y + 1 - h // 2, "soot")
    bx = STAGE_W - 16
    cv.rect(bx, FEET_Y - 4, 10, 6, "irondark")
    cv.hline(bx, FEET_Y - 4, 10, "steel")
    cv.hline(bx + 1, FEET_Y - 5, 8, "white")
    cv.set(bx + 3, FEET_Y - 6, "bone")
    cv.set(bx + 6, FEET_Y - 6, "white")
    cv.rect(STAGE_W - 22, 61, 4, 14, "skymid")
    cv.vline(STAGE_W - 22, 61, 14, "sky")
    cv.hline(STAGE_W - 22, 74, 4, "indigo")
    return cv


# ---------------------------------------------------------------------- the lifter

def plate_edge(cv: Canvas, x: int, cy: int, h: int, ramp: list[str], mid: int, w: int = 4) -> None:
    """A bumper plate seen edge-on: a coloured rubber slab with rounded ends, lit on the left."""
    top = cy - h // 2
    for y in range(top, top + h):
        for k in range(w):
            if (y in (top, top + h - 1)) and k in (0, w - 1):
                continue
            idx = mid + (1 if k == 0 else -1 if k == w - 1 else 0)
            cv.set(x + k, y, rstep(ramp, idx))
    cv.set(x + 1, top + 1, rstep(ramp, mid + 2))


def barbell(cv: Canvas, y: int, droop: int) -> None:
    # bar: chrome top edge, steel underside, knurling in the grip zones, sleeves past the collars
    for x in range(2, LIFT_W - 2):
        off = droop if abs(x - CX) > 48 else 0
        cv.set(x, y + off, "chrome")
        cv.set(x, y + 1 + off, "steel")
        if 18 < abs(x - CX) < 36 and x % 2 == 0:
            cv.set(x, y + 1 + off, "lead")
    for sgn in (-1, 1):
        off = droop
        # inner 25 kg (red) then outer 20 kg (blue), then the collar
        x_in = CX + sgn * 40 - (4 if sgn < 0 else 0)
        x_out = CX + sgn * 45 - (4 if sgn < 0 else 0)
        plate_edge(cv, x_in, y + 1 + off, 21, RED, 3)
        plate_edge(cv, x_out, y + 1 + off, 19, BLUE, 3)
        cx = CX + sgn * 50 - (2 if sgn < 0 else 0)
        cv.rect(cx, y - 1 + off, 2, 5, "steelight")
        cv.vline(cx, y - 1 + off, 5, "chrome")
        sx = CX + sgn * 52 - (5 if sgn < 0 else 0)
        cv.rect(sx, y + off, 5, 3, "steel")
        cv.hline(sx, y + off, 5, "chrome")


def lifter(d: float) -> Canvas:
    p = pose(d)
    cv = Canvas(LIFT_W, LIFT_H)
    ky, kdx, hy, sy = p["knee_y"], p["knee_dx"], p["hip_y"], p["sh_y"]
    fdx, hdx, sdx = p["foot_dx"], p["hip_dx"], p["sh_dx"]
    by = int(round(p["bar_y"]))

    barbell(cv, by, 1 if d > 0.85 else 0)

    body = Canvas(LIFT_W, LIFT_H)
    # legs: shins, then thighs (skin), knee caps lit
    for s in (-1, 1):
        capsule(body, CX + s * fdx, ANKLE, CX + s * kdx, ky, 2.2, 2.8, SKIN, 3)
        capsule(body, CX + s * kdx, ky, CX + s * hdx, hy, 3.4, 4.4, SKIN, 3)
        body.set(int(CX + s * kdx) - 1, int(ky) - 1, "skinpale")
    # shorts over the hips and the top of the thighs
    for s in (-1, 1):
        mx = CX + s * (hdx + (kdx - hdx) * 0.5)
        my = hy + (ky - hy) * 0.5
        capsule(body, CX + s * hdx, hy, mx, my, 4.8, 4.6, SHORTS, 2)
    shaded_poly(body, [(CX - 10, hy - 3), (CX + 10, hy - 3), (CX + 10, hy + 3), (CX - 10, hy + 3)], SHORTS, 2, CX)
    for s in (-1, 1):                                       # white side stripe
        for t in range(0, 6):
            body.set(int(CX + s * (9 + t * 0.4)), int(hy - 2 + t), "bone")
    # socks and shoes
    for s in (-1, 1):
        fx = int(CX + s * fdx)
        body.rect(fx - 2, ANKLE, 5, 2, "white")
        body.rect(fx - 4 + (1 if s > 0 else 0), ANKLE + 2, 8, 2, "signalred")
        body.hline(fx - 4 + (1 if s > 0 else 0), ANKLE + 2, 8, "coral")
        body.hline(fx - 4 + (1 if s > 0 else 0), ANKLE + 4, 8, "bone")
    # torso: the tee, with traps rising to the neck
    shaded_poly(body, [(CX - sdx, sy + 1), (CX - 5, sy - 2), (CX + 5, sy - 2), (CX + sdx, sy + 1),
                       (CX + sdx - 1, sy + 6), (CX + 9, hy - 2), (CX - 9, hy - 2), (CX - sdx + 1, sy + 6)],
                TEE, 3, CX)
    # chest seam and a sweat patch that grows with depth
    body.hline(CX - 4, int(sy + 6), 9, rstep(TEE, 2))
    if d > 0.4:
        for y in range(int(sy + 7), int(sy + 7 + 6 * d)):
            for x in range(CX - 2, CX + 3):
                if bayer(x, y) < 0.6:
                    body.set(x, y, rstep(TEE, 2))
    # collar
    body.hline(CX - 3, int(sy - 2), 7, "skin")
    body.hline(CX - 2, int(sy - 1), 5, "skinshadow")
    # arms: short sleeves, then skin to the grip on the bar
    for s in (-1, 1):
        ex, ey = CX + s * 17, sy + 8
        hx, hy2 = CX + s * 18, by + 1
        capsule(body, CX + s * (sdx - 1), sy + 2, ex, ey, 2.6, 2.2, SKIN, 3)
        capsule(body, CX + s * (sdx - 1), sy + 2, CX + s * (sdx + 2), sy + 4, 3.0, 2.6, TEE, 3)
        capsule(body, ex, ey, hx, hy2, 2.0, 1.8, SKIN, 3)
    # neck and head
    body.rect(CX - 2, int(sy - 5), 5, 4, "skin")
    body.vline(CX + 2, int(sy - 5), 4, "skinshadow")
    hy0 = int(p["head_y"])
    body.ellipse(CX + 0.5, hy0 + 5.5, 5.0, 6.0, lambda x, y, dx, dy: "skinpale" if dx < -0.45 else "skinmid" if dx > 0.5 else "skin")
    # hair: a short dark cut, fade at the sides
    for y in range(hy0 - 1, hy0 + 5):
        for x in range(CX - 5, CX + 7):
            if body.get(x, y) is not None and (y < hy0 + 3 or x <= CX - 4 or x >= CX + 5):
                body.set(x, y, "hair" if (x + y) % 5 == 0 and y > hy0 else "hairdark")
    for ex in (CX - 6, CX + 6):                          # ears
        body.set(ex, hy0 + 6, "skinmid")
        body.set(ex, hy0 + 7, "skinshadow")
    # face: calm at the top, straining at the bottom
    eye_y = hy0 + 6
    if d < 0.85:
        body.set(CX - 2, eye_y, "soot")
        body.set(CX + 3, eye_y, "soot")
    else:
        body.hline(CX - 3, eye_y, 2, "soot")
        body.hline(CX + 2, eye_y, 2, "soot")
    brow = 1 if d > 0.5 else 0
    body.hline(CX - 3, eye_y - 2 + brow, 2, "hairdark")
    body.hline(CX + 2, eye_y - 2 + brow, 2, "hairdark")
    if d > 0.5:
        body.set(CX - 2, eye_y - 2, "hairdark")
        body.set(CX + 3, eye_y - 2, "hairdark")
    body.set(CX + 1, eye_y + 2, "skinshadow")             # nose
    if d < 0.45:
        body.hline(CX - 1, eye_y + 4, 4, "skinshadow")
    else:
        body.rect(CX - 1, eye_y + 3, 4, 2, "white")       # gritted teeth
        body.hline(CX - 1, eye_y + 4, 4, "bone")
    if d > 0.6:
        body.set(CX - 3, eye_y + 2, "salmon")              # red in the face
        body.set(CX + 4, eye_y + 2, "salmon")
    selective_outline(body)
    # chalked hands over the bar (after the outline so they stay bright)
    for s in (-1, 1):
        hx = int(CX + s * 18)
        body.rect(hx - 1, by - 1, 3, 3, "skin")
        body.set(hx - 1, by - 1, "white")
        body.set(hx + 1, by, "bone")
    cv.blit(body, 0, 0)
    return cv


# ---------------------------------------------------------------------- HUD glyphs

def rep_plate(lit: bool) -> Canvas:
    """A rep counter: a bumper plate face. Lit = gold rim, red face; unlit = a dark empty plate."""
    cv = Canvas(11, 11)
    face = RED if lit else RUBBER
    mid = 3 if lit else 2

    def col(x: int, y: int, dx: float, dy: float) -> str:
        r = math.sqrt(dx * dx + dy * dy)
        if r > 0.78:
            return ("gold" if dx + dy < 0 else "golddark") if lit else ("graphite" if dx + dy < 0 else "soot")
        return rstep(face, mid + (1 if dx + dy < -0.5 else -1 if dx + dy > 0.6 else 0))

    cv.ellipse(5.5, 5.5, 5.5, 5.5, col)
    cv.rect(4, 4, 3, 3, "steel" if lit else "graphite")
    cv.set(5, 5, "soot")
    cv.outline(inner=True, darken=1)
    return cv


def strike(filled: bool) -> Canvas:
    """A strike socket; filled = a red X stamped in it."""
    cv = Canvas(9, 9)
    cv.rect(0, 0, 9, 9, "soot")
    cv.rect(1, 1, 7, 7, "coal" if not filled else "oxblood")
    cv.hline(1, 1, 7, "graphite" if not filled else "burgundy")
    if filled:
        for i in range(5):
            cv.set(2 + i, 2 + i, "signalred")
            cv.set(6 - i, 2 + i, "signalred")
        cv.set(2, 2, "coral")
        cv.set(6, 2, "coral")
    return cv


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    save(stage(), "mg_squat_stage")
    for i in range(FRAMES):
        save(lifter(i / (FRAMES - 1)), f"mg_squat_lift_{i}")
    save(rep_plate(True), "mg_squat_rep_on")
    save(rep_plate(False), "mg_squat_rep_off")
    save(strike(True), "mg_squat_strike_on")
    save(strike(False), "mg_squat_strike_off")
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path

    from pix import sheet

    items = generate()
    print("bar rows: standing", bar_y_at(0.0), "bottom", bar_y_at(1.0))
    if len(sys.argv) > 1:
        # the stage with a few depths composited on it, then the glyphs
        comps = []
        for i in (0, 3, 5, 7):
            c = Canvas(STAGE_W, STAGE_H)
            c.blit(items[0][1], 0, 0)
            frame = items[1 + i][1]
            c.blit(frame, (STAGE_W - LIFT_W) // 2, FEET_Y - (LIFT_H - 1))
            comps.append((f"depth {i}", c))
        sheet(comps + items[1 + FRAMES:], Path(sys.argv[1]), scale=3, cols=4)
