"""Palette-index pixel canvas for OpenSandbox2D art generation.

Every pixel is a palette *name* from content/data/palette.json (or None for
transparent). Output goes to the game's existing JSON formats (prop / tile /
sprite / character), so Art Studio can still open and edit everything.

Lighting convention for all art: light comes from the upper-left (matches the
sun direction in render_fx.json, shadows fall east/south-east). Lit faces use
the lighter end of a ramp, faces turned away use the darker end.
"""
from __future__ import annotations

import json
import math
import random
from pathlib import Path
from typing import Callable, Iterable, Optional

ROOT = Path(__file__).resolve().parents[2]
CONTENT = ROOT / "content"

_PAL_LIST = json.loads((CONTENT / "data" / "palette.json").read_text())
PAL: dict[str, tuple[int, int, int]] = {c["name"]: (c["r"], c["g"], c["b"]) for c in _PAL_LIST}

# Bayer 4x4 ordered dither thresholds in [0,1).
BAYER4 = [
    [0, 8, 2, 10],
    [12, 4, 14, 6],
    [3, 11, 1, 9],
    [15, 7, 13, 5],
]


def bayer(x: int, y: int) -> float:
    return (BAYER4[y & 3][x & 3] + 0.5) / 16.0


def check(name: Optional[str]) -> Optional[str]:
    if name is not None and name not in PAL:
        raise KeyError(f"unknown palette color '{name}'")
    return name


# ---------------------------------------------------------------- ramps
# Dark -> light. Every entry must be a palette name. Ramps are how shading is
# expressed: shade(ramp, i) picks a step; lighting math picks indices.
RAMPS: dict[str, list[str]] = {
    "grass": ["thicket", "hedge", "mossdark", "mossmid", "lawn", "meadow", "leaflight"],
    "drygrass": ["weed", "olive", "reed", "drygrass", "khaki", "hay"],
    "foliage": ["canopydark", "canopy", "canopymid", "leafmid", "leaf", "leaflight", "leafbright"],
    "birch": ["pinedark", "mossdark", "leafdeep", "leafmid", "applegreen", "leafbright", "springleaf"],
    "pine": ["pinedark", "thicket", "pine", "mossdark", "pinelight", "sage"],
    "poplar": ["canopydark", "hedge", "fern", "mossmid", "ivy", "mossbright", "lichen"],
    "bark": ["trunkshadow", "bark", "barkmid", "barklight", "sepia"],
    "birchbark": ["slate", "ash", "fog", "silver", "bone", "ivory"],
    "soil": ["peat", "soildark", "mud", "soil", "sepia", "soillight", "clay"],
    "dust": ["soil", "sepia", "khaki", "tan", "dust", "biscuit", "sand"],
    "sand": ["umber", "toast", "tan", "biscuit", "sand", "sawdust", "cream"],
    "concrete": ["graphite", "cinder", "pavement", "concrete", "cement", "sidewalk", "fog", "silver"],
    "warmconcrete": ["cinder", "ashtray", "warmgrey", "mortardark", "grout", "putty", "stucco", "plaster"],
    "coolconcrete": ["graphite", "steeldark", "gunsmoke", "stone", "coolgrey", "fog", "mist", "silver"],
    "asphalt": ["coal", "soot", "graphite", "asphalt", "charcoal", "gunmetal", "pebble"],
    "brick": ["brickdeep", "brickdark", "brickmid", "brick", "terracotta", "bricklight", "brickpale"],
    "plaster_cream": ["sepia", "toast", "tan", "biscuit", "linen", "plaster", "limewash"],
    "plaster_yellow": ["golddark", "lamport", "ochre", "mustard", "honey", "biscuit", "cream"],
    "plaster_green": ["slategreen", "oxidized", "sage", "lichen", "seafoam", "mint", "frost"],
    "plaster_blue": ["storm", "slateblue", "periwinkle", "horizon", "mist", "ice", "frost"],
    "panel": ["cinder", "ashtray", "warmgrey", "mortardark", "grout", "putty", "stucco", "bone"],
    "wood": ["trunkshadow", "bark", "barkmid", "wood", "woodmid", "woodlight", "plank", "sawdust"],
    "darkwood": ["soot", "trunkshadow", "bark", "barkmid", "sepia", "wood", "woodmid"],
    "redwood": ["oxblood", "brickdeep", "sienna", "cinnamon", "caramel", "toast"],
    "metal": ["soot", "graphite", "irondark", "lead", "iron", "steel", "steelight", "chrome"],
    "rust": ["peat", "umber", "sienna", "cinnamon", "rust", "copperlight"],
    "tin": ["graphite", "steeldark", "lead", "tin", "tinlight", "chrome"],
    "roof_red": ["roofdeep", "oxblood", "maroon", "brickmid", "brick", "terracotta", "bricklight"],
    "roof_tar": ["coal", "soot", "graphite", "asphalt", "charcoal", "gunmetal", "pebble", "gunsmoke"],
    "roof_tin": ["graphite", "steeldark", "slateblue", "lead", "gunsmoke", "tin", "tinlight"],
    "roof_green": ["thicket", "slategreen", "oxidized", "verdigris", "sage", "lichen"],
    "glass": ["abyss", "night", "windowdark", "harbor", "window", "skydeep", "windowlight", "foam", "frost"],
    "glass_warm": ["umber", "sepia", "lamport", "amber", "honey", "lamplight", "cream"],
    "water": ["abyss", "deepwater", "harbor", "lagoon", "river", "water", "skymid", "waterlight", "foam"],
    "red": ["oxblood", "burgundy", "maroon", "crimson", "signalred", "coral", "salmon"],
    "yellow": ["golddark", "brassdark", "mustard", "gold", "signalyellow", "honey", "cream"],
    "blue": ["abyss", "navy", "indigo", "denimmid", "neonblue", "skymid", "sky"],
    "green": ["thicket", "emerald", "jade", "signalgreen", "neongreen", "fluorescent"],
    "skin": ["skindeep", "skinshadow", "skinmid", "skin", "skinpale", "skinfair"],
    "fabric_grey": ["soot", "graphite", "gunsmoke", "ashtray", "wool", "putty"],
    "carpet_red": ["oxblood", "burgundy", "wine", "maroon", "crimson", "plaidred"],
}

for _rk, _rv in RAMPS.items():
    for _n in _rv:
        check(_n)


def ramp(name: str) -> list[str]:
    return RAMPS[name]


def rstep(r: list[str], i: float) -> str:
    """Ramp step by (possibly fractional, clamped) index."""
    idx = int(round(i))
    return r[max(0, min(len(r) - 1, idx))]


def shift(color: str, d: int, r: Optional[list[str]] = None) -> str:
    """Move a color d steps along the ramp that contains it (darker if d<0)."""
    if r is None:
        r = _ramp_containing(color)
    if r is None or color not in r:
        return _nearest_shade(color, d)
    i = r.index(color) + d
    return r[max(0, min(len(r) - 1, i))]


def _ramp_containing(color: str) -> Optional[list[str]]:
    best = None
    for r in RAMPS.values():
        if color in r:
            # prefer longer ramps with the color near the middle
            if best is None or len(r) > len(best):
                best = r
    return best


_LUM_CACHE: dict[str, float] = {}


def lum(name: str) -> float:
    if name not in _LUM_CACHE:
        r, g, b = PAL[name]
        _LUM_CACHE[name] = 0.299 * r + 0.587 * g + 0.114 * b
    return _LUM_CACHE[name]


def nearest(rgb: tuple[float, float, float], among: Optional[Iterable[str]] = None) -> str:
    r0, g0, b0 = rgb
    best, bd = "black", 1e18
    for n in (among if among is not None else PAL.keys()):
        r, g, b = PAL[n]
        # weighted RGB distance (good enough for small palettes)
        d = 2 * (r - r0) ** 2 + 4 * (g - g0) ** 2 + 3 * (b - b0) ** 2
        if d < bd:
            bd, best = d, n
    return best


def _nearest_shade(color: str, d: int) -> str:
    r, g, b = PAL[color]
    f = 0.8 ** (-d) if d < 0 else 1.0 + 0.18 * d
    if d < 0:
        f = 0.8 ** (-d)
    tgt = (min(255, r * f), min(255, g * f), min(255, b * f))
    if d < 0:
        # cool shadows slightly toward blue/violet, never navy
        tgt = (tgt[0] * 0.97, tgt[1] * 0.98, tgt[2] * 1.04)
    n = nearest(tgt)
    if n == color:
        n = nearest(tgt, [k for k in PAL if k != color])
    return n


def darker(color: str, steps: int = 1) -> str:
    return shift(color, -steps)


def lighter(color: str, steps: int = 1) -> str:
    return shift(color, steps)


# ---------------------------------------------------------------- noise
def hash2(x: int, y: int, seed: int = 0) -> float:
    h = (x * 374761393 + y * 668265263 + seed * 2147483647) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    h ^= h >> 16
    return (h & 0xFFFFFF) / float(0x1000000)


def vnoise(x: float, y: float, seed: int = 0) -> float:
    """Smooth value noise in [0,1]."""
    xi, yi = math.floor(x), math.floor(y)
    xf, yf = x - xi, y - yi
    u = xf * xf * (3 - 2 * xf)
    v = yf * yf * (3 - 2 * yf)
    a = hash2(xi, yi, seed)
    b = hash2(xi + 1, yi, seed)
    c = hash2(xi, yi + 1, seed)
    d = hash2(xi + 1, yi + 1, seed)
    return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v


def fbm(x: float, y: float, seed: int = 0, octaves: int = 3) -> float:
    t, amp, norm = 0.0, 1.0, 0.0
    for o in range(octaves):
        t += vnoise(x, y, seed + o * 17) * amp
        norm += amp
        x, y, amp = x * 2.03, y * 2.03, amp * 0.5
    return t / norm


def tnoise(x: float, y: float, period: int, seed: int = 0, octaves: int = 3) -> float:
    """Tileable fbm with given integer period (in noise units)."""
    t, amp, norm, p = 0.0, 1.0, 0.0, period
    for o in range(octaves):
        t += _tvnoise(x, y, p, seed + o * 17) * amp
        norm += amp
        x, y, amp, p = x * 2, y * 2, amp * 0.5, p * 2
    return t / norm


def _tvnoise(x: float, y: float, p: int, seed: int) -> float:
    xi, yi = math.floor(x), math.floor(y)
    xf, yf = x - xi, y - yi
    u = xf * xf * (3 - 2 * xf)
    v = yf * yf * (3 - 2 * yf)
    h = lambda i, j: hash2(i % p, j % p, seed)
    a, b, c, d = h(xi, yi), h(xi + 1, yi), h(xi, yi + 1), h(xi + 1, yi + 1)
    return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v


# ---------------------------------------------------------------- canvas
class Canvas:
    def __init__(self, w: int, h: int, fill: Optional[str] = None):
        self.w, self.h = w, h
        self.px: list[list[Optional[str]]] = [[check(fill)] * w for _ in range(h)]

    # -- basic access
    def inb(self, x: int, y: int) -> bool:
        return 0 <= x < self.w and 0 <= y < self.h

    def get(self, x: int, y: int) -> Optional[str]:
        return self.px[y][x] if self.inb(x, y) else None

    def set(self, x: int, y: int, c: Optional[str]) -> None:
        if self.inb(x, y):
            self.px[y][x] = c

    def put(self, x: int, y: int, c: Optional[str]) -> None:
        """Set only if c is not None (transparent brush does nothing)."""
        if c is not None and self.inb(x, y):
            self.px[y][x] = c

    def copy(self) -> "Canvas":
        c = Canvas(self.w, self.h)
        c.px = [row[:] for row in self.px]
        return c

    # -- shapes
    def rect(self, x: int, y: int, w: int, h: int, c) -> None:
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                self.put(xx, yy, c(xx, yy) if callable(c) else c)

    def frame(self, x: int, y: int, w: int, h: int, c: str) -> None:
        self.hline(x, y, w, c)
        self.hline(x, y + h - 1, w, c)
        self.vline(x, y, h, c)
        self.vline(x + w - 1, y, h, c)

    def hline(self, x: int, y: int, w: int, c: str) -> None:
        for xx in range(x, x + w):
            self.put(xx, y, c)

    def vline(self, x: int, y: int, h: int, c: str) -> None:
        for yy in range(y, y + h):
            self.put(x, yy, c)

    def line(self, x0: int, y0: int, x1: int, y1: int, c: str) -> None:
        dx, dy = abs(x1 - x0), -abs(y1 - y0)
        sx, sy = (1 if x0 < x1 else -1), (1 if y0 < y1 else -1)
        err = dx + dy
        while True:
            self.put(x0, y0, c)
            if x0 == x1 and y0 == y1:
                break
            e2 = 2 * err
            if e2 >= dy:
                err += dy
                x0 += sx
            if e2 <= dx:
                err += dx
                y0 += sy

    def ellipse(self, cx: float, cy: float, rx: float, ry: float, c) -> None:
        for yy in range(int(cy - ry - 1), int(cy + ry + 2)):
            for xx in range(int(cx - rx - 1), int(cx + rx + 2)):
                dx = (xx + 0.5 - cx) / max(rx, 0.01)
                dy = (yy + 0.5 - cy) / max(ry, 0.01)
                if dx * dx + dy * dy <= 1.0:
                    self.put(xx, yy, c(xx, yy, dx, dy) if callable(c) else c)

    def blit(self, other: "Canvas", x: int, y: int, flipx: bool = False) -> None:
        for yy in range(other.h):
            for xx in range(other.w):
                c = other.px[yy][other.w - 1 - xx if flipx else xx]
                self.put(x + xx, y + yy, c)

    def dither(self, x: int, y: int, w: int, h: int, a: str, b: str, t: float) -> None:
        """Fill with a/b mixed by ordered dither; t = share of b in [0,1]."""
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                self.put(xx, yy, b if bayer(xx, yy) < t else a)

    def vgrad(self, x: int, y: int, w: int, h: int, r: list[str], i0: float, i1: float, dither_amt: float = 1.0) -> None:
        """Vertical ramp gradient from index i0 (top) to i1 (bottom), dithered."""
        for yy in range(y, y + h):
            t = (yy - y) / max(1, h - 1)
            f = i0 + (i1 - i0) * t
            for xx in range(x, x + w):
                fi = math.floor(f)
                frac = f - fi
                idx = fi + (1 if bayer(xx, yy) < frac * dither_amt else 0)
                self.put(xx, yy, rstep(r, idx))

    def replace(self, a: str, b: str) -> None:
        for row in self.px:
            for i, c in enumerate(row):
                if c == a:
                    row[i] = b

    # -- post-processing
    def outline(self, color: Optional[str] = None, darken: int = 2, sides: str = "nesw",
                inner: bool = False) -> None:
        """Draw a 1px silhouette outline outside (or on the inner edge of) opaque pixels.

        color=None means "selective outline": each outline pixel is the adjacent
        opaque pixel darkened by `darken` ramp steps (keeps hue, looks hand-made).
        """
        src = self.copy()
        dirs = {"n": (0, -1), "e": (1, 0), "s": (0, 1), "w": (-1, 0)}
        for y in range(self.h):
            for x in range(self.w):
                here = src.px[y][x]
                if inner:
                    if here is None:
                        continue
                    for s in sides:
                        dx, dy = dirs[s]
                        if src.get(x + dx, y + dy) is None:
                            self.px[y][x] = color or darker(here, darken)
                            break
                else:
                    if here is not None:
                        continue
                    for s in sides:
                        dx, dy = dirs[s]
                        # pixel sits on side s of a neighbour => neighbour is at -d
                        nb = src.get(x - dx, y - dy)
                        if nb is not None:
                            self.px[y][x] = color or darker(nb, darken)
                            break

    def bbox(self) -> tuple[int, int, int, int]:
        xs = [x for y in range(self.h) for x in range(self.w) if self.px[y][x] is not None]
        ys = [y for y in range(self.h) for x in range(self.w) if self.px[y][x] is not None]
        if not xs:
            return 0, 0, 0, 0
        return min(xs), min(ys), max(xs) + 1, max(ys) + 1

    # -- export
    def rows(self, keyspace: Optional[str] = None) -> tuple[dict[str, str], list[str]]:
        used: list[str] = []
        for row in self.px:
            for c in row:
                if c is not None and c not in used:
                    used.append(c)
        keys = keyspace or KEYSPACE
        if len(used) > len(keys):
            raise ValueError(f"too many colors ({len(used)}) for keyspace")
        # stable: sort by luminance so files diff nicely
        used.sort(key=lambda n: (lum(n), n))
        mapping = {n: keys[i] for i, n in enumerate(used)}
        chars = {".": ""}
        for n, k in mapping.items():
            chars[k] = n
        rows = ["".join("." if c is None else mapping[c] for c in row) for row in self.px]
        return chars, rows


KEYSPACE = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789#$%&*+-=?@^~!<>:;/|"


# ---------------------------------------------------------------- writers
def _dump(path: Path, doc: dict) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    # Compact but diff-friendly: pixel rows one per line.
    pixels = doc.pop("pixels")
    text = json.dumps(doc, indent=2)
    assert text.endswith("}")
    body = ",\n".join(f"    {json.dumps(r)}" for r in pixels)
    text = text[:-2] + ',\n  "pixels": [\n' + body + "\n  ]\n}\n"
    path.write_text(text)


def write_prop(cv: Canvas, pid: str, anchor: tuple[int, int], hitbox: Optional[tuple[int, int, int, int]] = None,
               subdir: str = "", **extra) -> Path:
    chars, rows = cv.rows()
    doc: dict = {"id": pid, "width": cv.w, "height": cv.h, "anchorX": anchor[0], "anchorY": anchor[1]}
    if hitbox:
        doc["hitbox"] = {"x": hitbox[0], "y": hitbox[1], "w": hitbox[2], "h": hitbox[3]}
    doc.update(extra)
    doc["chars"] = chars
    doc["pixels"] = rows
    path = CONTENT / "props" / subdir / f"{pid}.prop.json"
    _dump(path, doc)
    return path


def write_tile(cv: Canvas, tid: str) -> Path:
    assert cv.w == cv.h, "tiles are square"
    chars, rows = cv.rows()
    doc = {"id": tid, "size": cv.w, "chars": chars, "pixels": rows}
    path = CONTENT / "tiles" / f"{tid}.tile.json"
    _dump(path, doc)
    return path


def write_sprite(cv: Canvas, sid: str) -> Path:
    chars, rows = cv.rows()
    doc = {"id": sid, "width": cv.w, "height": cv.h, "chars": chars, "pixels": rows}
    path = CONTENT / "sprites" / f"{sid}.sprite.json"
    _dump(path, doc)
    return path


def write_character(cv: Canvas, cid: str, fw: int, fh: int, frames: int) -> Path:
    chars, rows = cv.rows()
    doc = {"id": cid, "frameWidth": fw, "frameHeight": fh, "frameCount": frames,
           "dirs": ["south", "east", "west", "north"], "chars": chars, "pixels": rows}
    path = CONTENT / "sprites" / f"{cid}.character.json"
    _dump(path, doc)
    return path


def write_decal(cv: Canvas, did: str) -> Path:
    chars, rows = cv.rows()
    doc = {"id": did, "width": cv.w, "height": cv.h, "chars": chars, "pixels": rows}
    path = CONTENT / "decals" / f"{did}.decal.json"
    _dump(path, doc)
    return path


# ---------------------------------------------------------------- preview
def to_image(cv: Canvas, bg=(30, 30, 36)):
    from PIL import Image
    im = Image.new("RGB", (cv.w, cv.h), bg)
    p = im.load()
    for y in range(cv.h):
        for x in range(cv.w):
            c = cv.px[y][x]
            if c is not None:
                p[x, y] = PAL[c]
    return im


def sheet(items: list[tuple[str, Canvas]], out: Path, scale: int = 3, cols: int = 6, bg=(64, 88, 60)) -> None:
    from PIL import Image, ImageDraw
    pad = 6
    cw = max(c.w for _, c in items) + pad
    ch = max(c.h for _, c in items) + pad + 8
    rows = (len(items) + cols - 1) // cols
    im = Image.new("RGB", (cw * cols, ch * rows), (20, 20, 24))
    d = ImageDraw.Draw(im)
    for i, (name, c) in enumerate(items):
        x, y = (i % cols) * cw, (i // cols) * ch
        im.paste(to_image(c, bg), (x + 2, y + 10))
        d.text((x + 2, y), name[:18], fill=(220, 220, 220))
    im = im.resize((im.width * scale, im.height * scale), Image.NEAREST)
    out.parent.mkdir(parents=True, exist_ok=True)
    im.save(out)
