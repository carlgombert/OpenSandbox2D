"""Map authoring helpers: terrain painting, building stamping, prop placement.

Writes content/maps/<id>.json in the game's schema. Buildings are props with
`building: true`; the builder stamps their footprint as building tiles (4) with
collision, puts door tiles (7) on the south row, and links doors.
"""
from __future__ import annotations

import json
import random
from pathlib import Path
from typing import Optional

from pix import CONTENT

T = 16

# terrain ids (content/data/tile_kinds.json)
GRASS, PATH, PLAZA, BUILDING, WATER, WALL, DOOR, DIRT, COBBLE, GRAVEL = 1, 2, 3, 4, 5, 6, 7, 8, 9, 10
SIDEWALK, ASPHALT, SAND, MUD, TALLGRASS = 11, 12, 13, 14, 15
RAIL, DOCK = 21, 22
WOODFLOOR, CARPET, TILEFLOOR = 25, 26, 27
PLATFORM, STATION = 33, 34
INTWALL = 35
PARQUET, LINOLEUM, FACTORY, HAZARD = 36, 37, 38, 39
WALL_TILE, WALL_BRICK, WALL_WOOD, WALL_PANEL, WALL_PAPER = 40, 41, 42, 43, 44
GRANITE, MARBLE, WALL_MARBLE = 45, 46, 47
CARPET_SEA = 48
WALL_COMO = 49
WALL_TIN = 50
POLISHED, QUARRY = 51, 52

_PROP_CACHE: dict[str, dict] = {}


def prop_meta(pid: str) -> dict:
    if pid not in _PROP_CACHE:
        hits = list((CONTENT / "props").rglob(f"{pid}.prop.json"))
        if not hits:
            raise KeyError(f"missing prop {pid}")
        d = json.loads(hits[0].read_text())
        _PROP_CACHE[pid] = d
    return _PROP_CACHE[pid]


class MapBuilder:
    def __init__(self, mid: str, w: int, h: int, fill: int = GRASS, seed: int = 1):
        self.id, self.w, self.h = mid, w, h
        self.tiles = [fill] * (w * h)
        self.coll = [0] * (w * h)
        self.objects: list[dict] = []
        self.doors: list[dict] = []
        self.lights: list[dict] = []
        self.lighting: Optional[dict] = None
        self.warps: list[dict] = []
        self.backdrop: Optional[dict] = None
        self.spawn = (w // 2, h // 2)
        self.rng = random.Random(seed)
        self.reserved: set[tuple[int, int]] = set()

    # ------------------------------------------------ terrain
    def inb(self, x, y):
        return 0 <= x < self.w and 0 <= y < self.h

    def t(self, x, y, tile, solid: Optional[bool] = None):
        if self.inb(x, y):
            self.tiles[y * self.w + x] = tile
            if solid is not None:
                self.coll[y * self.w + x] = 1 if solid else 0

    def get(self, x, y):
        return self.tiles[y * self.w + x] if self.inb(x, y) else None

    def rect(self, x, y, w, h, tile, solid: Optional[bool] = None):
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                self.t(xx, yy, tile, solid)

    def solid(self, x, y, w=1, h=1, v=True):
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                if self.inb(xx, yy):
                    self.coll[yy * self.w + xx] = 1 if v else 0

    def blob(self, cx, cy, rx, ry, tile, jitter=0.25, solid: Optional[bool] = None, only=None):
        """Elliptic patch; with `only`, paint just over those tile ids."""
        for yy in range(int(cy - ry - 1), int(cy + ry + 2)):
            for xx in range(int(cx - rx - 1), int(cx + rx + 2)):
                dx, dy = (xx - cx) / rx, (yy - cy) / ry
                if dx * dx + dy * dy <= 1 + self.rng.uniform(-jitter, jitter):
                    if only is not None and self.get(xx, yy) not in only:
                        continue
                    self.t(xx, yy, tile, solid)

    def line(self, x0, y0, x1, y1, tile, width=1):
        n = max(abs(x1 - x0), abs(y1 - y0), 1)
        for i in range(n + 1):
            x = round(x0 + (x1 - x0) * i / n)
            y = round(y0 + (y1 - y0) * i / n)
            self.rect(x - width // 2, y - width // 2, width, width, tile)

    def mark(self, x, y, w=1, h=1):
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                self.reserved.add((xx, yy))

    # ------------------------------------------------ objects
    def prop(self, pid: str, x: float, y: float, solid: bool = True, **extra) -> dict:
        """Place a prop with its feet at the bottom-centre of tile (x, y) (fractions allowed)."""
        prop_meta(pid)
        o = {"prop": pid, "x": round(x * T + T / 2), "y": round(y * T + T - 1)}
        if solid:
            o["solid"] = True
        o.update(extra)
        self.objects.append(o)
        return o

    def prop_px(self, pid: str, px: float, py: float, solid: bool = True, **extra) -> dict:
        prop_meta(pid)
        o = {"prop": pid, "x": round(px), "y": round(py)}
        if solid:
            o["solid"] = True
        o.update(extra)
        self.objects.append(o)
        return o

    def wall_prop(self, pid: str, x: float, wall_rows: int = 3) -> dict:
        """Wall-mounted interior prop centred on tile column x, on the back wall face."""
        return self.prop_px(pid, x * T + T / 2, wall_rows * T, solid=False)

    def readable(self, pid: str, x: float, y: float, text: str, solid=True) -> dict:
        return self.prop(pid, x, y, solid=solid, readable=True, text={"en": text})

    def building(self, bid: str, x: int, y: int, doors: Optional[dict[int, tuple[str, int, int]]] = None,
                 base: int = BUILDING):
        """Stamp a building prop whose footprint top-left is tile (x, y)."""
        m = prop_meta(bid)
        assert m.get("building"), bid
        fw = m["width"] // T
        fd = m["hitbox"]["h"] // T
        self.rect(x, y, fw, fd, base, solid=True)
        self.mark(x - 1, y - 1, fw + 2, fd + 2)
        for col, (target, sx, sy) in (doors or {}).items():
            dx, dy = x + col, y + fd - 1
            self.t(dx, dy, DOOR, solid=True)
            self.doors.append({"x": dx, "y": dy, "target": target, "spawnX": sx, "spawnY": sy})
            # keep the apron walkable
            self.solid(dx, dy + 1, v=False)
        self.objects.append({"prop": bid, "x": x * T, "y": (y + fd) * T})
        return (x, y, fw, fd)

    def apron(self, door_index: int) -> tuple[int, int]:
        d = self.doors[door_index]
        return d["x"], d["y"] + 1

    def warp(self, x: int, y: int, w: int, h: int, target: str, sx: int, sy: int) -> dict:
        """Walk-through exit: stepping into the tile rect changes map (no key press)."""
        wd = {"x": x, "y": y, "w": w, "h": h, "target": target, "spawnX": sx, "spawnY": sy}
        self.warps.append(wd)
        return wd

    def light(self, x: float, y: float, radius=56, color=(1.0, 0.85, 0.6), intensity=1.0, night=False):
        self.lights.append({"x": round(x * T + T / 2), "y": round(y * T + T / 2), "radius": radius,
                            "color": list(color), "intensity": intensity, "nightOnly": night})

    # ------------------------------------------------ borders
    def tree_border(self, depth: int = 2, kinds=("tree_oak", "tree_birch", "tree_poplar", "tree_linden_b"),
                    skip: Optional[set] = None, step: float = 1.6):
        skip = skip or set()
        self.solid(0, 0, self.w, depth)
        self.solid(0, self.h - depth, self.w, depth)
        self.solid(0, 0, depth, self.h)
        self.solid(self.w - depth, 0, depth, self.h)
        x = 0.3
        while x < self.w:
            for y in (depth - 1.2, self.h - 1.1):
                if (round(x), round(y)) not in skip:
                    self.prop(self.rng.choice(kinds), x + self.rng.uniform(-0.3, 0.3), y, solid=False)
            x += step + self.rng.uniform(-0.3, 0.4)
        y = depth + 0.5
        while y < self.h - depth:
            for x in (0.6, self.w - 1.6):
                self.prop(self.rng.choice(kinds), x + self.rng.uniform(-0.2, 0.2), y, solid=False)
            y += step + self.rng.uniform(-0.2, 0.5)

    # ------------------------------------------------ output
    def write(self) -> Path:
        # door tiles must be solid; spawn must be walkable
        for d in self.doors:
            self.coll[d["y"] * self.w + d["x"]] = 1
        doc = {
            "id": self.id, "width": self.w, "height": self.h, "tileSize": T,
            "tiles": self.tiles, "collision": self.coll,
            "spawn": {"x": self.spawn[0], "y": self.spawn[1]},
            "doors": self.doors,
            "objects": sorted(self.objects, key=lambda o: o["y"]),
            "facadeDecor": [],
        }
        if self.lighting:
            doc["lighting"] = self.lighting
        if self.warps:
            doc["warps"] = self.warps
        if self.backdrop:
            doc["backdrop"] = self.backdrop
        if self.lights:
            doc["lights"] = self.lights
        path = CONTENT / "maps" / f"{self.id}.json"
        text = json.dumps(doc, indent=1)
        # keep the big arrays readable: one map row per line
        text = _rows(text, "tiles", self.w)
        text = _rows(text, "collision", self.w)
        path.write_text(text + "\n")
        return path


def _rows(text: str, key: str, w: int) -> str:
    start = text.index(f'"{key}": [')
    end = text.index("]", start)
    nums = [n.strip() for n in text[start + len(key) + 5:end].split(",")]
    lines = [", ".join(nums[i:i + w]) for i in range(0, len(nums), w)]
    body = "[\n  " + ",\n  ".join(lines) + "\n ]"
    return text[:start] + f'"{key}": ' + body + text[end + 1:]


# ------------------------------------------------ interiors
def room(mid: str, w: int, h: int, floor: int, wall: int, door_x: int, target: str, sx: int, sy: int,
         wall_rows: int = 3) -> MapBuilder:
    """Rectangular interior: `wall_rows` back-wall rows, 1-tile side/bottom walls, exit door bottom."""
    mb = MapBuilder(mid, w, h, fill=floor)
    mb.rect(0, 0, w, wall_rows, wall, solid=True)
    mb.rect(0, 0, 1, h, wall, solid=True)
    mb.rect(w - 1, 0, 1, h, wall, solid=True)
    mb.rect(0, h - 1, w, 1, wall, solid=True)
    mb.t(door_x, h - 1, DOOR, solid=True)
    mb.doors.append({"x": door_x, "y": h - 1, "target": target, "spawnX": sx, "spawnY": sy})
    mb.spawn = (door_x, h - 2)
    mb.prop("doormat", door_x, h - 2, solid=False)
    return mb
