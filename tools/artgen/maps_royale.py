"""Battle Royale map: Rîbniţa Outskirts (150x150).

The Dniester runs north to south east of centre (a rail bridge, two road bridges and a shallow ford). A rail line
crosses the north, roads link eight named places:

  Rail Yard (NW)          Steel Works (NE)
  Dacha Row (W)           Water Tower Hill (E, across the river)
  Village Centre (centre-west)
  Collective Farm (SW)    Cement Plant (SE)
  Border Post (S)

Every place has walk-in buildings (walled rooms) holding chest spots and floor-loot spots; open ground between
places carries scattered cover. `royale_ribnita()` returns the map and its manifest entry, whose `royale` block
lists the places, chest spots, floor spots and landing spots. Every spot is checked for reachability the way
the game's NavGrid sees the map (12x16 body) and dropped if it is boxed in.

Run through maps_arena.py (which writes content/data/arena_maps.json), or alone to preview the stats.
"""
from __future__ import annotations

import random
from typing import Optional

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, T, prop_meta

W = H = 150
RIVER_X = 96          # river centre line at y = 0 (it meanders)
NPC_W, NPC_H = 12, 16


class Field:
    """Asymmetric battleground: tracks solid prop footprints and reserved ground so scatter never collides."""

    def __init__(self, mb: MapBuilder, seed: int):
        self.mb = mb
        self.rng = random.Random(seed)
        self.boxes: list[tuple[float, float, int, int, str]] = []
        self.keep_clear: set[tuple[int, int]] = set()
        self.chests: list[dict] = []
        self.floors: list[list[int]] = []
        self.pois: list[dict] = []

    # --- terrain
    def rect(self, x, y, w, h, tile, solid=None):
        self.mb.rect(x, y, w, h, tile, solid)

    def clear(self, x, y, w, h):
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                self.keep_clear.add((xx, yy))

    def wall(self, x, y, w, h, tile=WALL_BRICK, gaps=()):
        horiz = w >= h
        for i in range(w if horiz else h):
            if any(s <= i < s + n for s, n in gaps):
                continue
            if horiz:
                self.mb.rect(x + i, y, 1, h, tile, solid=True)
            else:
                self.mb.rect(x, y + i, w, 1, tile, solid=True)

    def room(self, x, y, w, h, floor, tile=WALL_BRICK, n=(), s=(), e=(), wst=()):
        """Walk-in building: floor inside a wall ring with doorways (offset, length) on each side."""
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                assert self.mb.get(xx, yy) not in (WATER, BUILDING, None) and not self.mb.coll[yy * W + xx], \
                    f"room at ({x},{y}) overlaps water or a wall at ({xx},{yy})"
        self.mb.rect(x, y, w, h, floor, solid=False)
        self.wall(x, y, w, 1, tile, gaps=n)
        self.wall(x, y + h - 1, w, 1, tile, gaps=s)
        self.wall(x, y, 1, h, tile, gaps=wst)
        self.wall(x + w - 1, y, 1, h, tile, gaps=e)
        self.clear(x - 1, y - 1, w + 2, h + 2)
        # keep doorway aprons free
        for off, ln in n:
            self.clear(x + off, y - 2, ln, 2)
        for off, ln in s:
            self.clear(x + off, y + h, ln, 2)
        for off, ln in wst:
            self.clear(x - 2, y + off, 2, ln)
        for off, ln in e:
            self.clear(x + w, y + off, 2, ln)

    def building(self, bid, x, y):
        """Solid facade (not enterable); its footprint and a one-tile ring stay clear of scatter."""
        m = prop_meta(bid)
        fw, fd = m["width"] // T, m["hitbox"]["h"] // T
        for yy in range(y, y + fd):
            for xx in range(x, x + fw):
                assert not self.mb.coll[yy * W + xx], f"{bid} at ({x},{y}) overlaps solid ground at ({xx},{yy})"
        self.mb.building(bid, x, y)
        self.clear(x - 1, y - 1, fw + 2, fd + 3)
        return x, y, fw, fd

    # --- props
    def _box(self, pid, fx, fy):
        m = prop_meta(pid)
        hb = m.get("hitbox")
        if not hb:
            return None
        return fx - m["anchorX"] + hb["x"], fy - m["anchorY"] + hb["y"], hb["w"], hb["h"]

    def fits(self, pid, x, y, margin=4.0) -> bool:
        fx, fy = round(x * T + T / 2), round(y * T + T - 1)
        box = self._box(pid, fx, fy)
        if box is None:
            return 0 <= x < W and 0 <= y < H and not self.mb.coll[int(y) * W + int(x)]
        bx, by, bw, bh = box
        for ty in range(int(by // T), int((by + bh - 1) // T) + 1):
            for tx in range(int(bx // T), int((bx + bw - 1) // T) + 1):
                if not (0 <= tx < W and 0 <= ty < H) or self.mb.coll[ty * W + tx]:
                    return False
        for jx, jy, jw, jh, _ in self.boxes:
            if bx < jx + jw + margin and bx + bw + margin > jx and by < jy + jh + margin and by + bh + margin > jy:
                return False
        return True

    def prop(self, pid, x, y, solid=True, check=True) -> bool:
        if solid and check and not self.fits(pid, x, y, margin=0.0):
            raise AssertionError(f"{pid} at ({x},{y}) collides")
        fx, fy = round(x * T + T / 2), round(y * T + T - 1)
        self.mb.prop_px(pid, fx, fy, solid=solid)
        if solid and (box := self._box(pid, fx, fy)):
            self.boxes.append((*box, pid))
        return True

    def scatter(self, kinds, x0, y0, x1, y1, count, solid=True, avoid_clear=True, margin=10.0, tries=40):
        placed = 0
        for _ in range(count * tries):
            if placed >= count:
                break
            x = self.rng.uniform(x0, x1)
            y = self.rng.uniform(y0, y1)
            tx, ty = int(x), int(y)
            if avoid_clear and (tx, ty) in self.keep_clear:
                continue
            if self.mb.get(tx, ty) in (ASPHALT, RAIL, WATER, PLAZA, COBBLE, DOCK):
                continue
            pid = self.rng.choice(kinds)
            if solid and not self.fits(pid, x, y, margin=margin):
                continue
            if not solid and self.mb.coll[ty * W + tx]:
                continue
            self.prop(pid, x, y, solid=solid, check=False)
            placed += 1
        return placed

    # --- loot
    def poi(self, name, x, y, radius, loot):
        self.pois.append({"nameEn": name, "x": x, "y": y, "radius": radius, "lootWeight": loot})

    def chest(self, kind, x, y, chance=0.75):
        self.chests.append({"kind": kind, "x": x, "y": y, "chance": chance})
        self.clear(x, y, 1, 1)

    def floor(self, x, y):
        self.floors.append([x, y])
        self.clear(x, y, 1, 1)

    def furnish(self, x, y, w, h, chests=2, floors=2, crate=False, props=()):
        """Loot inside a room's floor (x..x+w-1 are the walls): chests along the back wall, floor loot inside."""
        ix0, iy0, ix1, iy1 = x + 1, y + 1, x + w - 2, y + h - 2
        for pid in props:
            self.scatter([pid], ix0 + 0.5, iy0 + 0.5, ix1 - 0.5, iy1 - 0.5, 1, margin=6.0, avoid_clear=False)
        spots = [(cx, iy0) for cx in range(ix0 + 1, ix1, 3)] + [(ix0, cy) for cy in range(iy0 + 2, iy1, 3)]
        self.rng.shuffle(spots)
        n = 0
        if crate and spots:
            sx, sy = spots.pop()
            self.chest("supply_crate", sx, sy, 0.85)
        for sx, sy in spots:
            if n >= chests:
                break
            self.chest("footlocker" if n % 3 != 2 else "ammo_box", sx, sy, 0.7)
            n += 1
        for i in range(floors):
            fx = self.rng.randint(ix0, ix1)
            fy = self.rng.randint(min(iy0 + 1, iy1), iy1)
            self.floor(fx, fy)


def river_x(y: int) -> int:
    """River centre column at row y (a slow S-bend)."""
    import math
    return round(RIVER_X + 5 * math.sin(y / 23.0) + 3 * math.sin(y / 9.0))


def royale_ribnita() -> tuple[MapBuilder, dict]:
    mb = MapBuilder("royale_ribnita", W, H, fill=GRASS, seed=271)
    f = Field(mb, seed=272)

    # ---------------------------------------------------------------- ground
    # Meadows, tall grass and dirt patches
    for _ in range(26):
        mb.blob(f.rng.randint(8, W - 8), f.rng.randint(8, H - 8), f.rng.randint(4, 10), f.rng.randint(3, 8),
                TALLGRASS, jitter=0.35, only={GRASS})
    for _ in range(14):
        mb.blob(f.rng.randint(8, W - 8), f.rng.randint(8, H - 8), f.rng.randint(2, 5), f.rng.randint(2, 4),
                DIRT, jitter=0.4, only={GRASS, TALLGRASS})

    # The Dniester: water with sandy banks, reeds on the shallows
    for y in range(H):
        cx = river_x(y)
        mb.rect(cx - 6, y, 13, 1, SAND)
        mb.rect(cx - 4, y, 9, 1, WATER, solid=True)
    # Rail bridge (y 24-26), north road bridge (y 56-59), ford (y 92-94), south road bridge (y 124-127)
    for y in range(24, 27):
        cx = river_x(y)
        mb.rect(cx - 5, y, 11, 1, DOCK, solid=False)
    for y0, y1 in ((56, 60), (124, 128)):
        for y in range(y0, y1):
            cx = river_x(y)
            mb.rect(cx - 5, y, 11, 1, DOCK, solid=False)
    for y in range(92, 95):
        cx = river_x(y)
        mb.rect(cx - 4, y, 9, 1, SAND, solid=False)
    for y in range(4, H - 4, 3):
        cx = river_x(y)
        if not (22 <= y <= 28 or 54 <= y <= 61 or 90 <= y <= 96 or 122 <= y <= 129):
            for side in (-5, 5):
                if f.rng.random() < 0.5:
                    mb.prop("reeds", cx + side, y, solid=False)
    f.clear(river_x(0) - 7, 0, 15, H)
    for y in range(H):
        f.clear(river_x(y) - 7, y, 15, 1)

    # Rail line east-west across the north (gravel bed, two rails)
    mb.rect(3, 23, W - 6, 5, GRAVEL)
    for y in range(24, 27):
        cx = river_x(y)
        mb.rect(cx - 5, y, 11, 1, DOCK, solid=False)
    mb.rect(3, 24, W - 6, 1, RAIL)
    mb.rect(3, 26, W - 6, 1, RAIL)
    f.clear(3, 22, W - 6, 7)

    # Roads: west trunk road north-south, east road north-south, two cross roads over the bridges, border road
    def road(x, y, w, h):
        mb.rect(x, y, w, h, ASPHALT)
        f.clear(x - 1, y - 1, w + 2, h + 2)

    road(58, 4, 3, H - 8)                 # west trunk (x 58-60)
    road(132, 14, 3, 114)                 # east road (x 132-134)
    for y in range(56, 60):               # north cross road over the bridge
        cx = river_x(y)
        road(4, y, cx - 5 - 4, 1)
        road(cx + 6, y, W - 4 - (cx + 6), 1)
    for y in range(124, 128):             # south cross road
        cx = river_x(y)
        road(30, y, cx - 5 - 30, 1)
        road(cx + 6, y, 135 - (cx + 6), 1)
    road(72, 127, 3, 18)                  # border road to the south edge
    # dirt tracks into the farm and the dachas
    mb.rect(14, 96, 44, 2, DIRT)
    f.clear(14, 95, 44, 4)
    mb.rect(14, 60, 2, 34, DIRT)
    f.clear(13, 60, 4, 34)

    # ---------------------------------------------------------------- Rail Yard (NW)
    f.poi("Rail Yard", 26, 18, 16, 3)
    f.building("bld_station", 30, 8)                    # 16x5 facade, platform side south
    mb.rect(30, 14, 16, 2, PLATFORM)
    f.room(6, 30, 18, 12, FACTORY, WALL_BRICK, n=[(4, 3), (12, 3)], s=[(7, 3)], e=[(4, 3)])        # goods shed
    f.furnish(6, 30, 18, 12, chests=4, floors=3, crate=True, props=("shelf_goods", "crate_stack", "forklift"))
    f.room(30, 31, 12, 9, FACTORY, WALL_PANEL, n=[(5, 2)], s=[(3, 2)], wst=[(3, 2)])                  # signal box
    f.furnish(30, 31, 12, 9, chests=3, floors=1, props=("workbench",))
    f.room(8, 6, 12, 10, WOODFLOOR, WALL_BRICK, s=[(5, 2)], e=[(4, 2)])                              # depot office
    f.furnish(8, 6, 12, 10, chests=3, floors=2, props=("desk", "filing_cabinet"))
    for (pid, x, y) in (("container_rust", 12, 21), ("container_blue", 26, 21), ("container_rust", 40, 21),
                        ("container_blue", 70, 21), ("buffer_stop", 4, 24), ("loading_crane", 48, 19)):
        f.prop(pid, x, y)
    f.chest("ammo_box", 18, 20)
    f.chest("footlocker", 34, 20)
    for x, y in ((22, 18), (44, 17), (50, 32)):
        f.floor(x, y)

    # ---------------------------------------------------------------- Steel Works (NE)
    f.poi("Steel Works", 124, 16, 18, 4)
    f.building("bld_factory", 110, 6)                   # 20x7
    f.building("bld_boilerhouse", 137, 6)
    f.room(107, 30, 23, 16, FACTORY, WALL_BRICK, n=[(5, 3), (16, 3)], s=[(10, 4)], wst=[(7, 3)], e=[(7, 3)])  # rolling hall
    f.furnish(107, 30, 23, 16, chests=5, floors=4, crate=True,
              props=("conveyor_belt", "pipe_rack", "crate_stack", "generator", "drill_rig"))
    f.room(136, 30, 10, 10, FACTORY, WALL_PANEL, wst=[(4, 2)], s=[(4, 2)])                          # pump house
    f.furnish(136, 30, 10, 10, chests=3, floors=1, props=("boiler_tank",))
    for (pid, x, y) in (("smokestack_tall", 131, 12), ("smokestack_tall", 144, 16), ("boiler_tank", 122, 17),
                        ("boiler_tank", 139, 19), ("pipe_rack", 115, 17), ("transformer", 111, 19),
                        ("scrap_heap", 128, 50), ("container_rust", 120, 21), ("forklift", 128, 19)):
        f.prop(pid, x, y)
    f.chest("footlocker", 117, 20)
    f.chest("ammo_box", 141, 21)
    for x, y in ((125, 20), (140, 47), (110, 49)):
        f.floor(x, y)

    # ---------------------------------------------------------------- Dacha Row (W)
    f.poi("Dacha Row", 28, 74, 16, 3)
    for i, (x, y) in enumerate(((20, 63), (36, 63), (20, 79), (36, 79))):
        f.room(x, y, 11, 9, WOODFLOOR, WALL_WOOD, s=[(4, 2)], e=[(3, 2)] if i % 2 == 0 else (), wst=[(3, 2)] if i % 2 else ())
        f.furnish(x, y, 11, 9, chests=3, floors=1, props=("bed", "table"))
        # garden plot in front with a fence run
        for gx in range(x, x + 11):
            if gx not in (x + 4, x + 5):
                f.prop("fence_dacha", gx, y + 11, check=False)
        mb.rect(x + 1, y + 9, 9, 2, DIRT)
        for cx in range(x + 1, x + 10, 2):
            mb.prop("crop_cabbage", cx, y + 10, solid=False)
    f.building("bld_hut", 8, 70)
    f.building("bld_shed", 48, 74)
    f.chest("footlocker", 9, 75)
    f.chest("ammo_box", 50, 79)
    for (pid, x, y) in (("woodpile", 33, 76), ("water_barrel", 17, 70), ("well", 33, 92), ("car_zhiguli", 44, 92)):
        f.prop(pid, x, y)
    for x, y in ((31, 70), (16, 88), (45, 70)):
        f.floor(x, y)

    # ---------------------------------------------------------------- Village Centre (centre-west)
    f.poi("Village Centre", 70, 78, 15, 4)
    mb.rect(64, 72, 18, 14, PLAZA)
    f.clear(64, 72, 18, 14)
    f.building("bld_khrush_a", 63, 62)                  # 14x4 on the cross road's south side
    f.room(84, 64, 10, 9, LINOLEUM, WALL_PANEL, wst=[(3, 2)], s=[(4, 2)])                          # shop
    f.furnish(84, 64, 10, 9, chests=3, floors=2, props=("shelf_goods",))
    f.room(64, 88, 14, 10, PARQUET, WALL_BRICK, n=[(6, 2)], e=[(4, 2)])                             # club house
    f.furnish(64, 88, 14, 10, chests=4, floors=2, crate=True, props=("table", "radiogram"))
    f.room(66, 100, 9, 8, WOODFLOOR, WALL_BRICK, n=[(3, 2)])                                        # post office
    f.furnish(66, 100, 9, 8, chests=3, floors=1)
    f.prop("monument_tractor", 73, 79)
    for (pid, x, y) in (("bus_stop_dacha", 62, 70), ("well", 79, 75), ("car_lada_blue", 66, 74),
                        ("kiosk_press", 82, 81), ("dumpster", 62, 87)):
        f.prop(pid, x, y)
    f.chest("footlocker", 68, 75)
    f.chest("ammo_box", 78, 84)
    for x, y in ((70, 84), (76, 73), (65, 81)):
        f.floor(x, y)

    # ---------------------------------------------------------------- Water Tower Hill (E, across the river)
    f.poi("Water Tower Hill", 122, 78, 14, 3)
    mb.blob(122, 78, 13, 10, TALLGRASS, jitter=0.2, only={GRASS, DIRT})
    f.prop("water_tower", 122, 76)
    f.prop("watchtower", 114, 69)
    f.prop("watchtower", 141, 86)
    f.room(112, 82, 10, 8, FACTORY, WALL_PANEL, n=[(4, 2)], e=[(3, 2)])                             # bunker
    f.furnish(112, 82, 10, 8, chests=3, floors=1, crate=True)
    f.room(137, 66, 9, 8, FACTORY, WALL_PANEL, s=[(4, 2)], wst=[(3, 2)])                            # pump hut
    f.furnish(137, 66, 9, 8, chests=3, floors=1)
    for (pid, x, y) in (("arena_sandbags", 118, 72), ("arena_sandbags", 127, 80), ("concrete_block", 116, 77),
                        ("ammo_crates", 125, 73), ("generator", 128, 76)):
        f.prop(pid, x, y)
    f.chest("footlocker", 120, 79)
    for x, y in ((115, 75), (128, 72), (130, 84)):
        f.floor(x, y)

    # ---------------------------------------------------------------- Collective Farm (SW)
    f.poi("Collective Farm", 30, 118, 18, 3)
    f.building("bld_farmhouse", 12, 101)
    f.room(26, 104, 16, 11, WOODFLOOR, WALL_WOOD, s=[(6, 4)], n=[(3, 2)], e=[(4, 2)])               # barn
    f.furnish(26, 104, 16, 11, chests=4, floors=3, crate=True, props=("haystack", "haystack", "tractor"))
    f.room(10, 118, 12, 9, WOODFLOOR, WALL_WOOD, n=[(5, 2)], e=[(3, 2)])                            # cow shed
    f.furnish(10, 118, 12, 9, chests=3, floors=1, props=("feed_trough",))
    mb.rect(26, 120, 22, 14, DIRT)
    for cy in range(121, 133, 2):
        for cx in range(27, 47, 2):
            mb.prop(f.rng.choice(("crop_corn", "crop_sunflower")), cx, cy, solid=False)
    f.clear(26, 120, 22, 14)
    for (pid, x, y) in (("haystack", 48, 106), ("haystack", 46, 113), ("chicken_coop", 18, 113),
                        ("tractor", 51, 118), ("scarecrow", 37, 127), ("woodpile", 9, 133)):
        f.prop(pid, x, y)
    f.chest("footlocker", 47, 110)
    f.chest("ammo_box", 15, 108)
    for x, y in ((24, 116), (50, 124), (36, 117)):
        f.floor(x, y)

    # ---------------------------------------------------------------- Cement Plant (SE)
    f.poi("Cement Plant", 122, 120, 17, 4)
    mb.blob(122, 120, 18, 14, QUARRY, jitter=0.15, only={GRASS, TALLGRASS, DIRT})
    f.room(108, 104, 20, 12, FACTORY, WALL_PANEL, s=[(8, 4)], n=[(4, 3)], e=[(5, 2)])               # kiln hall
    f.furnish(108, 104, 20, 12, chests=4, floors=3, crate=True, props=("conveyor_belt", "pipe_rack", "generator"))
    f.room(136, 110, 10, 10, FACTORY, WALL_PANEL, wst=[(4, 2)], s=[(4, 2)])                         # bagging shed
    f.furnish(136, 110, 10, 10, chests=3, floors=2, props=("crate_stack",))
    for (pid, x, y) in (("boiler_tank", 114, 121), ("boiler_tank", 118, 121), ("boiler_tank", 122, 122),
                        ("loading_crane", 140, 131), ("conveyor_belt", 112, 134), ("drill_rig", 142, 138),
                        ("scrap_heap", 128, 138), ("tire_stack", 106, 119)):
        f.prop(pid, x, y)
    f.chest("footlocker", 124, 129)
    f.chest("ammo_box", 110, 138)
    for x, y in ((117, 119), (136, 124), (129, 135)):
        f.floor(x, y)

    # ---------------------------------------------------------------- Border Post (S)
    f.poi("Border Post", 73, 136, 12, 3)
    f.building("bld_customs", 78, 131)
    f.room(60, 131, 11, 9, LINOLEUM, WALL_PANEL, e=[(3, 2)], n=[(4, 2)])                            # barracks
    f.furnish(60, 131, 11, 9, chests=3, floors=2, crate=True, props=("bed",))
    for (pid, x, y) in (("gai_booth", 76, 140), ("barrier_boom", 70, 140), ("arena_sandbags", 66, 143),
                        ("arena_sandbags", 82, 143), ("container_blue", 55, 141), ("armored_van", 85, 137),
                        ("arena_barrier_jersey", 77, 128)):
        f.prop(pid, x, y)
    f.chest("footlocker", 84, 142)
    f.chest("ammo_box", 69, 128)
    for x, y in ((74, 134), (88, 133)):
        f.floor(x, y)

    # ---------------------------------------------------------------- the land between
    trees = ("tree_oak", "tree_birch", "tree_poplar", "tree_pine", "tree_spruce")
    f.scatter(trees, 4, 30, 56, 55, 26)
    f.scatter(trees, 62, 30, 90, 56, 22)
    f.scatter(trees, 4, 86, 56, 100, 10)
    f.scatter(trees, 62, 98, 90, 124, 22)
    f.scatter(trees, 100, 48, 146, 64, 16)
    f.scatter(trees, 100, 90, 146, 102, 16)
    f.scatter(trees, 4, 128, 24, 146, 10)
    f.scatter(trees, 90, 130, 146, 146, 12)
    f.scatter(("bush_a", "bush_b", "hedge_low"), 4, 4, W - 4, H - 4, 60, margin=8.0)
    f.scatter(("concrete_block", "arena_barrier_jersey", "car_zhiguli", "scrap_heap", "tire_stack", "haystack"),
              4, 4, W - 4, H - 4, 34, margin=24.0)
    f.scatter(("weed_dry", "weed_clump"), 4, 4, W - 4, H - 4, 120, solid=False)
    for x in range(10, W - 10, 12):
        if f.fits("power_pole", x, 29, margin=2.0):
            f.prop("power_pole", x, 29, check=False)
    # Lone loot in the open: small caches by roads and fields
    for _ in range(54):
        x, y = f.rng.randint(6, W - 7), f.rng.randint(6, H - 7)
        f.floor(x, y)
    for _ in range(26):
        x, y = f.rng.randint(6, W - 7), f.rng.randint(6, H - 7)
        f.chest(f.rng.choice(("ammo_box", "footlocker")), x, y, 0.6)

    mb.tree_border(depth=2, kinds=("tree_oak", "tree_birch", "tree_poplar", "tree_pine", "tree_spruce"))
    mb.spawn = (59, 60)

    meta = _validate(f)
    return mb, meta


def _nav_blocked(f: Field) -> list[list[bool]]:
    mb = f.mb
    ix, iy = (T - NPC_W) / 2, (T - NPC_H) / 2
    grid = [[mb.coll[y * W + x] == 1 for x in range(W)] for y in range(H)]
    for bx, by, bw, bh, _ in f.boxes:
        for ty in range(max(0, int(by // T) - 1), min(H, int((by + bh) // T) + 2)):
            for tx in range(max(0, int(bx // T) - 1), min(W, int((bx + bw) // T) + 2)):
                ox, oy = tx * T + ix, ty * T + iy
                if ox < bx + bw and ox + NPC_W > bx and oy < by + bh and oy + NPC_H > by:
                    grid[ty][tx] = True
    return grid


def _validate(f: Field) -> dict:
    mb = f.mb
    blocked = _nav_blocked(f)
    start = (59, 60)
    assert not blocked[start[1]][start[0]], "start blocked"
    seen = {start}
    todo = [start]
    while todo:
        x, y = todo.pop()
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < W and 0 <= ny < H and (nx, ny) not in seen and not blocked[ny][nx]:
                seen.add((nx, ny))
                todo.append((nx, ny))

    def reachable(x, y, ring=0):
        return all((x + dx, y + dy) in seen for dx in range(-ring, ring + 1) for dy in range(-ring, ring + 1))

    chests = [c for c in f.chests if reachable(c["x"], c["y"])]
    floors = [p for p in f.floors if reachable(*p)]
    # de-duplicate spots on the same tile
    seen_spot: set = set()
    chests = [c for c in chests if (c["x"], c["y"]) not in seen_spot and not seen_spot.add((c["x"], c["y"]))]
    floors = [p for p in floors if tuple(p) not in seen_spot and not seen_spot.add(tuple(p))]

    landing, waypoints = [], []
    for cy in range(4, H - 4, 8):
        for cx in range(4, W - 4, 8):
            best = None
            for y in range(cy, min(H - 3, cy + 8)):
                for x in range(cx, min(W - 3, cx + 8)):
                    if reachable(x, y, 1):
                        d = (x - cx - 4) ** 2 + (y - cy - 4) ** 2
                        if best is None or d < best[0]:
                            best = (d, x, y)
            if best:
                waypoints.append([best[1], best[2]])
                landing.append([best[1], best[2]])

    open_tiles = sum(1 for y in range(H) for x in range(W) if not blocked[y][x])
    pockets = open_tiles - len(seen)
    dropped = len(f.chests) + len(f.floors) - len(chests) - len(floors)
    print(f"  royale_ribnita: {W}x{H}, {len(f.boxes)} solid props, {len(chests)} chest spots, "
          f"{len(floors)} floor spots, {len(landing)} landing spots, {dropped} unreachable spots dropped, "
          f"{pockets} sealed tiles")
    assert len(chests) >= 100, "too few chest spots"

    ffa = landing[:: max(1, len(landing) // 24)][:24]
    return {
        "id": "royale_ribnita",
        "nameEn": "Rîbniţa Outskirts",
        "mapId": "royale_ribnita",
        "descriptionEn": "Battle Royale: the Dniester valley outside town. Rail yard, steel works, dachas, a village, "
                         "a water tower hill, a collective farm, a cement plant and the border post.",
        "recommendedPlayers": "12-24",
        "alphaSpawns": ffa[:12],
        "bravoSpawns": ffa[12:],
        "ffaSpawns": ffa,
        "waypoints": waypoints,
        "royale": {
            "pois": f.pois,
            "chestSpots": chests,
            "floorSpots": floors,
            "landingSpots": landing,
        },
    }


if __name__ == "__main__":
    royale_ribnita()
