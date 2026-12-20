"""Malaya Sportivnaya Arena maps + battleground manifest (`content/data/arena_maps.json`).

Generates:
  - content/maps/arena_exterior.json       (train stop + stadium forecourt)
  - content/maps/interior_arena_lobby.json (walk-in staging concourse)
  - content/maps/arena_pitch.json          (Center Court 72x48: 3-lane stadium bowl)
  - content/maps/arena_killhouse.json      (Killhouse 14 56x40: nine-room CQB block)
  - content/maps/arena_yard.json           (Depot Courtyard 88x60: cargo yard)
  - content/maps/royale_ribnita.json       (Rîbniţa Outskirts 150x150: Battle Royale, see maps_royale.py)
  - content/data/arena_maps.json           (spawn points, waypoints & map metadata)

Battlegrounds are point-symmetric (see Battleground) and validated on generation: no prop overlaps,
every spawn reachable, waypoints laid out automatically.

Run: python3 maps_arena.py
"""
from __future__ import annotations

import json
from pathlib import Path
from typing import Optional

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, T, room
from pix import CONTENT


def arena_exterior() -> MapBuilder:
    W, H = 56, 34
    mb = MapBuilder("arena_exterior", W, H, fill=GRASS, seed=41)

    # --- North rail corridor (standard Local line geometry: rails y=3,5; platform y=7)
    mb.rect(0, 0, W, 2, GRASS, solid=True)
    mb.rect(0, 2, W, 5, GRAVEL)
    mb.rect(0, 3, W, 1, RAIL)
    mb.rect(0, 5, W, 1, RAIL)
    mb.solid(0, 2, W, 5)
    for x in range(0, W, 2):
        mb.prop("fence_concrete", x + 0.5, 1, solid=False)

    mb.rect(16, 7, 24, 1, PLATFORM)
    mb.prop("platform_canopy", 28, 7.4, solid=False)
    mb.prop("station_kiosk", 32, 7, solid=True)
    mb.prop("bench_concrete", 22, 7, solid=True)
    mb.prop("lamp_post_bright", 17, 7, solid=True)
    mb.prop("lamp_post_bright", 39, 7, solid=True)
    mb.prop("signal_light", 42, 7, solid=True)

    # --- Concrete forecourt & promenade leading from station to Malaya Sportivnaya Arena
    mb.rect(14, 8, 28, 20, PLAZA)
    mb.rect(18, 9, 20, 4, COBBLE)
    mb.rect(25, 8, 6, 17, SIDEWALK)
    mb.rect(4, 24, 48, 4, ASPHALT)
    mb.rect(4, 23, 48, 1, SIDEWALK)
    mb.rect(4, 28, 48, 1, SIDEWALK)

    # --- Malaya Sportivnaya Arena stadium (20x6 tiles at x=18..37, y=15..20)
    # Doors at cols 9 & 10 -> x=27,28 y=20 (apron y=21) -> interior_arena_lobby (14, 17)
    mb.building("bld_malaya_arena", 18, 15, {
        9: ("interior_arena_lobby", 13, 17),
        10: ("interior_arena_lobby", 14, 17),
    })
    mb.prop_px("bld_malaya_arena_glow", 18 * T, (15 + 6) * T + 1, solid=False)

    # Stadium forecourt props, banners, military vehicles, floodlights & readable sign
    mb.readable("sign_municipal", 22, 22, "MALAYA SPORTIVNAYA ARENA — Tactical Combat Grounds. Step inside to join the lobby.")
    mb.prop("arena_floodlight", 15.5, 16, solid=True)
    mb.prop("arena_floodlight", 40.5, 16, solid=True)
    mb.prop("arena_floodlight", 15.5, 22.5, solid=True)
    mb.prop("arena_floodlight", 40.5, 22.5, solid=True)

    mb.prop("planter_concrete", 20, 22.2, solid=True)
    mb.prop("planter_concrete", 35, 22.2, solid=True)
    mb.prop("bench_concrete", 16.5, 9.2, solid=True)
    mb.prop("bench_concrete", 38.5, 9.2, solid=True)
    mb.prop("trash_urn", 24, 22.2, solid=True)
    mb.prop("trash_urn", 31, 22.2, solid=True)

    # Parked military / arena support vehicles on south road
    mb.prop("armored_van", 11, 25.4, solid=True)
    mb.prop("car_militia", 44, 25.4, solid=True)
    mb.prop("car_lada_white", 35, 26.8, solid=True)
    mb.prop("arena_barrier_jersey", 8, 23, solid=True)
    mb.prop("arena_barrier_jersey", 47, 23, solid=True)

    # Framing perimeter pines & poplars
    for (x, y) in ((6, 10), (10, 12), (7, 17), (11, 20), (45, 10), (49, 13), (46, 18), (50, 21),
                   (8, 30.5), (18, 30.5), (28, 30.8), (38, 30.5), (48, 30.5)):
        mb.prop("tree_poplar" if int(x) % 2 == 0 else "tree_spruce", x, y, solid=True)

    # Solid world bounds
    mb.solid(0, 7, 2, H - 7)
    mb.solid(W - 2, 7, 2, H - 7)
    mb.solid(0, H - 2, W, 2)

    # Stadium plaza lighting
    for (lx, ly) in ((15.5, 16), (40.5, 16), (28, 22), (17, 7), (39, 7)):
        mb.light(lx, ly, radius=88, color=(1.0, 0.92, 0.78), intensity=0.65, night=True)

    mb.spawn = (28, 9)
    return mb


def interior_arena_lobby() -> MapBuilder:
    W, H = 28, 20
    mb = room("interior_arena_lobby", W, H, TILEFLOOR, WALL_PANEL, 14, "arena_exterior", 28, 22)
    # Add second adjacent exit door tile at x=13 to match wide double doors
    mb.t(13, H - 1, DOOR, solid=True)
    mb.doors.append({"x": 13, "y": H - 1, "target": "arena_exterior", "spawnX": 27, "spawnY": 22})

    mb.lighting = {"mode": "indoor", "ambient": [0.56, 0.58, 0.62], "intensity": 1.0}

    # Floor zoning: central staging hall runner + Alpha (west) & Bravo (east) warm-up strips
    mb.rect(11, 7, 6, 11, PLAZA)
    mb.rect(3, 8, 6, 8, COBBLE)
    mb.rect(19, 8, 6, 8, COBBLE)
    mb.rect(10, 6, 8, 2, HAZARD)

    # North wall decor: giant scoreboard, weapon racks, honor boards, posters
    mb.wall_prop("arena_scoreboard", 14.0)
    mb.wall_prop("gun_rack_wall", 4.5)
    mb.wall_prop("gun_rack_pistols", 8.0)
    mb.wall_prop("target_poster", 2.0)
    mb.wall_prop("poster_sport", 19.5)
    mb.wall_prop("board_honor", 23.0)
    mb.wall_prop("clock_wall", 25.5)

    # Interactive stations (Match Control Desk, Armory Loadout Bench, Quartermaster Gear Locker)
    mb.prop("arena_terminal", 14.0, 5.2, solid=True)       # Match Desk [E]
    mb.prop("arena_armory_bench", 5.5, 5.2, solid=True)    # Loadout Bench [E]
    mb.prop("arena_locker", 22.5, 5.2, solid=True)         # Gear Locker [E] (look_shops.json)

    # Supporting concourse props (clear walkways around all 3 stations & exit)
    mb.prop("gun_safe", 2.0, 5.0, solid=True)
    mb.prop("ammo_crates", 2.0, 9.0, solid=True)
    mb.prop("ammo_crates", 2.0, 14.0, solid=True)
    mb.prop("lockers", 25.5, 9.0, solid=True)
    mb.prop("lockers", 25.5, 14.0, solid=True)
    mb.prop("bench_station", 7.0, 12.0, solid=True)
    mb.prop("bench_station", 20.5, 12.0, solid=True)
    mb.prop("water_cooler", 18.0, 5.0, solid=True)
    mb.prop("trash_urn", 10.5, 16.5, solid=True)
    mb.prop("trash_urn", 17.0, 16.5, solid=True)
    mb.prop("security_arch", 13.5, 16.5, solid=False)
    # Tactical crates & sandbag accent along side walls (keeps walkways wide open)
    mb.prop("crate_stack", 3.5, 16.2, solid=True)
    mb.prop("ammo_crates", 24.0, 16.2, solid=True)
    # Center doormat directly over the double exit doors (cols 13 & 14)
    mb.objects = [o for o in mb.objects if o.get("prop") != "doormat"]
    mb.prop("doormat", 13.5, H - 1.3, solid=False)

    # Crisp overhead stadium concourse lighting
    mb.light(14.0, 5.5, radius=110, color=(0.82, 0.94, 1.0), intensity=0.72)
    mb.light(5.5, 6.0, radius=95, color=(1.0, 0.92, 0.78), intensity=0.68)
    mb.light(22.5, 6.0, radius=95, color=(1.0, 0.92, 0.78), intensity=0.68)
    mb.light(14.0, 14.0, radius=120, color=(0.94, 0.94, 0.98), intensity=0.65)

    mb.spawn = (14, 16)
    return mb


# ------------------------------------------------------------------ battleground authoring

NPC_W, NPC_H = 12, 16  # Npc.BodyWidth / BodyHeight: NavGrid bakes a tile blocked if this body can't stand in it


def _hitbox(pid: str) -> dict:
    m = prop_meta(pid)
    return m.get("hitbox") or {"x": 0, "y": 0, "w": m["width"], "h": m["height"]}


class Battleground:
    """
    Point-symmetric battleground: author one half and the other is the same layout turned 180 degrees
    around the map centre, so Alpha (west) and Bravo (east) get identical cover. Tracks every solid prop
    footprint so `validate` can check overlaps and reachability the way the game's NavGrid will.
    """

    def __init__(self, mb: MapBuilder):
        self.mb = mb
        self.W, self.H = mb.w, mb.h
        self.boxes: list[tuple[float, float, int, int, str]] = []

    # --- terrain
    def rect(self, x: int, y: int, w: int, h: int, tile: int, solid=None, sym: bool = True) -> None:
        self.mb.rect(x, y, w, h, tile, solid)
        if sym:
            self.mb.rect(self.W - x - w, self.H - y - h, w, h, tile, solid)

    def wall(self, x: int, y: int, w: int, h: int, tile: int = WALL_BRICK, gaps=(), sym: bool = True) -> None:
        """Solid wall run (horizontal if w >= h). `gaps` are (offset, length) doorways along its length."""
        horiz = w >= h
        for i in range(w if horiz else h):
            if any(s <= i < s + n for s, n in gaps):
                continue
            if horiz:
                self.rect(x + i, y, 1, h, tile, solid=True, sym=sym)
            else:
                self.rect(x, y + i, w, 1, tile, solid=True, sym=sym)

    def room(self, x: int, y: int, w: int, h: int, floor: int, tile: int = WALL_BRICK,
             n=(), s=(), e=(), wst=(), sym: bool = True) -> None:
        """Walled building with doorways; the ring's own tiles sit on x..x+w-1, y..y+h-1."""
        self.rect(x + 1, y + 1, w - 2, h - 2, floor, solid=False, sym=sym)
        self.wall(x, y, w, 1, tile, gaps=n, sym=sym)
        self.wall(x, y + h - 1, w, 1, tile, gaps=s, sym=sym)
        self.wall(x, y, 1, h, tile, gaps=wst, sym=sym)
        self.wall(x + w - 1, y, 1, h, tile, gaps=e, sym=sym)

    # --- props
    def _place_px(self, pid: str, fx: int, fy: int, solid: bool) -> None:
        self.mb.prop_px(pid, fx, fy, solid=solid)
        m = prop_meta(pid)
        if solid and m.get("hitbox"):
            hb = m["hitbox"]
            self.boxes.append((fx - m["anchorX"] + hb["x"], fy - m["anchorY"] + hb["y"], hb["w"], hb["h"], pid))

    def _body_offset(self, pid: str) -> tuple[float, float]:
        """Footprint centre relative to the prop's feet."""
        m, hb = prop_meta(pid), _hitbox(pid)
        return -m["anchorX"] + hb["x"] + hb["w"] / 2, -m["anchorY"] + hb["y"] + hb["h"] / 2

    def prop(self, pid: str, x: float, y: float, solid: bool = True, twin: Optional[str] = None,
             sym: bool = True) -> None:
        """Prop with feet at the bottom-centre of tile (x, y); its turned twin (optionally another prop) too."""
        fx, fy = round(x * T + T / 2), round(y * T + T - 1)
        self._place_px(pid, fx, fy, solid)
        if not sym:
            return
        ox, oy = self._body_offset(pid)
        cx, cy = self.W * T - (fx + ox), self.H * T - (fy + oy)
        other = twin or pid
        tx, ty = self._body_offset(other)
        self._place_px(other, round(cx - tx), round(cy - ty), solid)

    def centre(self, pid: str, solid: bool = True) -> None:
        """One prop whose footprint sits dead centre (its own twin)."""
        ox, oy = self._body_offset(pid)
        self._place_px(pid, round(self.W * T / 2 - ox), round(self.H * T / 2 - oy), solid)

    def light(self, x: float, y: float, radius=120, color=(1.0, 0.95, 0.85), intensity=0.8, night=False,
              sym: bool = True) -> None:
        self.mb.light(x, y, radius=radius, color=color, intensity=intensity, night=night)
        if sym:
            self.mb.light(self.W - 1 - x, self.H - 1 - y, radius=radius, color=color, intensity=intensity, night=night)

    def turn(self, pt: tuple[int, int]) -> list[int]:
        return [self.W - 1 - pt[0], self.H - 1 - pt[1]]

    # --- checks
    def nav_blocked(self) -> list[list[bool]]:
        W, H = self.W, self.H
        ix, iy = (T - NPC_W) / 2, (T - NPC_H) / 2
        grid = [[self.mb.coll[y * W + x] == 1 for x in range(W)] for y in range(H)]
        for bx, by, bw, bh, _ in self.boxes:
            for ty in range(max(0, int(by // T) - 1), min(H, int((by + bh) // T) + 2)):
                for tx in range(max(0, int(bx // T) - 1), min(W, int((bx + bw) // T) + 2)):
                    ox, oy = tx * T + ix, ty * T + iy
                    if ox < bx + bw and ox + NPC_W > bx and oy < by + bh and oy + NPC_H > by:
                        grid[ty][tx] = True
        return grid

    def validate(self, meta: dict, waypoint_step: int = 8) -> None:
        """Props must not overlap walls or each other; every spawn must reach every other; fills waypoints."""
        W, H, mb = self.W, self.H, self.mb
        errors = []
        for i, (bx, by, bw, bh, pid) in enumerate(self.boxes):
            for ty in range(int(by // T), int((by + bh - 1) // T) + 1):
                for tx in range(int(bx // T), int((bx + bw - 1) // T) + 1):
                    if not mb.inb(tx, ty) or mb.coll[ty * W + tx]:
                        errors.append(f"{pid} @({bx:.0f},{by:.0f}) overlaps a wall at tile ({tx},{ty})")
                        break
            for jx, jy, jw, jh, jpid in self.boxes[:i]:
                if bx < jx + jw and bx + bw > jx and by < jy + jh and by + bh > jy:
                    errors.append(f"{pid} @({bx:.0f},{by:.0f}) overlaps {jpid} @({jx:.0f},{jy:.0f})")

        blocked = self.nav_blocked()
        start = meta["alphaSpawns"][0]
        seen = {tuple(start)}
        todo = [tuple(start)]
        while todo:
            x, y = todo.pop()
            for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= nx < W and 0 <= ny < H and (nx, ny) not in seen and not blocked[ny][nx]:
                    seen.add((nx, ny))
                    todo.append((nx, ny))

        def clear(x, y):
            return all((x + dx, y + dy) in seen for dx in (-1, 0, 1) for dy in (-1, 0, 1))

        for key in ("alphaSpawns", "bravoSpawns", "ffaSpawns"):
            for pt in meta[key]:
                if not clear(*pt):
                    errors.append(f"{key} {pt} is blocked, boxed in or unreachable")

        open_tiles = sum(1 for y in range(H) for x in range(W) if not blocked[y][x])
        pockets = open_tiles - len(seen)
        if pockets > 8:
            stray = [(x, y) for y in range(H) for x in range(W) if not blocked[y][x] and (x, y) not in seen]
            errors.append(f"{pockets} walkable tiles are sealed off, e.g. {stray[:6]}")

        if errors:
            raise AssertionError(f"{mb.id}:\n  " + "\n  ".join(errors))

        # Patrol waypoints: one open tile per grid cell, nearest the cell centre.
        wps = []
        for cy in range(0, H, waypoint_step):
            for cx in range(0, W, waypoint_step):
                mx, my = cx + waypoint_step / 2, cy + waypoint_step / 2
                best = None
                for y in range(cy, min(H, cy + waypoint_step)):
                    for x in range(cx, min(W, cx + waypoint_step)):
                        if clear(x, y):
                            d = (x - mx) ** 2 + (y - my) ** 2
                            if best is None or d < best[0]:
                                best = (d, x, y)
                if best:
                    wps.append([best[1], best[2]])
        meta["waypoints"] = wps
        total = (W - 4) * (H - 5)
        print(f"  {mb.id}: {W}x{H}, {len(self.boxes)} solid props, {len(wps)} waypoints, "
              f"{100 * (total - len(seen)) / total:.0f}% blocked, {pockets} sealed tiles")


def _battle_meta(bg: Battleground, mid: str, name: str, desc: str, players: str,
                 alpha: list, ffa_half: list) -> dict:
    return {
        "id": mid,
        "nameEn": name,
        "mapId": mid,
        "descriptionEn": desc,
        "recommendedPlayers": players,
        "alphaSpawns": [list(p) for p in alpha],
        "bravoSpawns": [bg.turn(p) for p in alpha],
        "ffaSpawns": [list(p) for p in ffa_half] + [bg.turn(p) for p in ffa_half],
        "waypoints": [],
    }


def _perimeter(bg: Battleground, tile: int) -> None:
    """3-row north facade, 3-row south wall, 2-column sides: the playable interior is point-symmetric."""
    W, H = bg.W, bg.H
    bg.mb.rect(0, 0, W, 3, tile, solid=True)
    bg.mb.rect(0, H - 3, W, 3, tile, solid=True)
    bg.mb.rect(0, 3, 2, H - 6, tile, solid=True)
    bg.mb.rect(W - 2, 3, 2, H - 6, tile, solid=True)


def arena_pitch() -> tuple[MapBuilder, dict]:
    """Center Court (72x48): stadium bowl, three lanes split by broken brick dividers, a central press bunker."""
    W, H = 72, 48
    mb = MapBuilder("arena_pitch", W, H, fill=PLAZA, seed=101)
    bg = Battleground(mb)
    _perimeter(bg, WALL_PANEL)

    # Running track lanes north & south, cobbled court, hazard midline, dugout aprons
    bg.rect(2, 3, W - 4, 5, ASPHALT)
    mb.rect(12, 11, W - 24, H - 22, COBBLE)
    mb.rect(35, 9, 2, H - 18, HAZARD)
    bg.rect(2, 16, 8, 16, TILEFLOOR)
    for x in range(4, W - 4, 6):
        bg.prop("lane_dash", x, 5, solid=False)

    # Dugout shields: 4-wide mid exit plus open north/south shoulders
    bg.wall(10, 15, 1, 18, WALL_BRICK, gaps=[(6, 6)])

    # Lane dividers: broken brick walls with three gaps per side
    bg.wall(13, 12, 9, 1, WALL_BRICK)
    bg.wall(26, 12, 6, 1, WALL_BRICK)
    bg.wall(13, 35, 9, 1, WALL_BRICK)
    bg.wall(26, 35, 6, 1, WALL_BRICK)

    # Central press bunker: 8x8 ring with a door on every face
    bg.wall(32, 20, 8, 1, WALL_PANEL, gaps=[(2, 2)])
    bg.wall(32, 20, 1, 8, WALL_PANEL, gaps=[(3, 2)])
    bg.prop("ammo_crates", 34, 22)

    # Dugout kit (spawn room)
    bg.prop("bench_station", 5, 16)
    bg.prop("gun_safe", 8, 17)
    bg.prop("water_cooler", 3, 17)
    bg.prop("ammo_crates", 8, 30)

    # Spawn-exit screen: blocks the straight shot into the dugout without sealing it
    bg.prop("arena_sandbags", 13, 21)
    bg.prop("tire_stack", 13, 26)

    # North lane cover (its turned twin is the south lane on the Bravo side)
    bg.prop("arena_barrier_jersey", 12, 8)
    bg.prop("arena_sandbags", 18, 10)
    bg.prop("ammo_crates", 23, 6)
    bg.prop("arena_barrier_jersey", 28, 10)
    bg.prop("tire_stack", 32, 6)
    bg.prop("concrete_block", 34, 9)
    bg.prop("crate_stack", 16, 4)
    bg.prop("arena_sandbags", 8, 11)
    bg.prop("police_barrier", 21, 10)

    # South lane cover
    bg.prop("arena_barrier_jersey", 13, 41)
    bg.prop("concrete_block", 18, 38)
    bg.prop("arena_sandbags", 24, 42)
    bg.prop("crate_stack", 29, 39)
    bg.prop("arena_barrier_jersey", 33, 42)

    # Mid court: containers, barrier chicanes, crate piles
    bg.prop("arena_container_blue", 18, 18, twin="arena_container_red")
    bg.prop("arena_container_olive", 18, 31)
    bg.prop("crate_stack", 16, 24)
    bg.prop("arena_barrier_jersey", 22, 22)
    bg.prop("arena_barrier_jersey", 22, 27)
    bg.prop("arena_container_olive", 27, 16, twin="arena_container_blue")
    bg.prop("arena_sandbags", 28, 25)
    bg.prop("tire_stack", 26, 30)
    bg.prop("oil_drum", 30, 21)
    bg.prop("crate", 31, 32)
    bg.prop("concrete_block", 14, 16)
    bg.prop("concrete_block", 14, 32)
    bg.prop("ammo_crates", 25, 21)

    # Stadium furniture: floodlight masts on the stands, banners, flags
    for fx in (6, 20, 31):
        bg.prop("arena_floodlight", fx, 3)
        bg.light(fx, 4, radius=150, intensity=0.85, night=True)
    bg.light(36, 24, radius=110, intensity=0.6, night=True, sym=False)
    for bx in (14, 25):
        bg.prop("banner_red", bx, 3, solid=False)
    bg.prop("flag_stand", 3, 31)

    mb.spawn = (4, 24)
    alpha = [(4, 19), (4, 24), (4, 29), (7, 21), (7, 27), (5, 9), (5, 38)]
    ffa = [(4, 19), (4, 29), (5, 9), (5, 39), (16, 8), (26, 8), (16, 40), (26, 39), (20, 25), (30, 28), (34, 25)]
    meta = _battle_meta(bg, "arena_pitch", "Center Court",
                        "Stadium bowl: three lanes split by broken walls, containers mid-court, a press bunker dead centre.",
                        "4-12", alpha, ffa)
    bg.validate(meta)
    return mb, meta


def arena_killhouse() -> tuple[MapBuilder, dict]:
    """Killhouse 14 (56x40): indoor CQB block of nine rooms around a central atrium."""
    W, H = 56, 40
    mb = MapBuilder("arena_killhouse", W, H, fill=FACTORY, seed=102)
    mb.lighting = {"mode": "indoor", "ambient": [0.58, 0.56, 0.54], "intensity": 1.0}
    bg = Battleground(mb)
    _perimeter(bg, WALL_BRICK)

    # Floor zoning: atrium plaza, hazard breach lines through every doorway
    mb.rect(15, 15, 26, 10, PLAZA)
    bg.rect(2, 15, 12, 10, TILEFLOOR)
    mb.rect(3, 19, 50, 2, HAZARD)

    # Room walls (author the west half; the east is turned in)
    bg.wall(14, 3, 1, 34, WALL_PANEL, gaps=[(4, 3), (15, 4), (27, 3)])
    bg.wall(2, 14, 12, 1, WALL_PANEL, gaps=[(4, 3)])
    bg.wall(15, 14, 12, 1, WALL_PANEL, gaps=[(4, 3)])
    bg.wall(2, 25, 12, 1, WALL_PANEL, gaps=[(4, 3)])
    bg.wall(15, 25, 12, 1, WALL_PANEL, gaps=[(4, 3)])
    bg.wall(27, 3, 2, 11, WALL_PANEL, gaps=[(4, 3)])

    # NW office
    bg.prop("desk_office", 6, 6)
    bg.prop("filing_cabinet", 11, 4)
    bg.prop("filing_cabinet", 12, 4)
    bg.prop("crate", 11, 11)
    bg.prop("chair", 4, 11, solid=False)

    # West armory (Alpha spawn)
    bg.prop("gun_safe", 3, 16)
    bg.prop("lockers", 11, 16)
    bg.prop("ammo_crates", 3, 24)
    bg.prop("bench_station", 10, 24)

    # SW storage
    bg.prop("shelf_goods", 5, 27)
    bg.prop("crate_stack", 11, 30)
    bg.prop("barrels", 4, 33)
    bg.prop("can_pallet", 10, 35)
    bg.prop("crate", 7, 31)

    # North range
    bg.prop("workbench", 18, 5)
    bg.prop("arena_sandbags", 22, 9)
    bg.prop("crate_stack", 17, 11)
    bg.prop("target_poster", 24, 3, solid=False)
    bg.prop("tire_stack", 25, 12)

    # South mess hall
    bg.prop("table", 18, 29)
    bg.prop("table", 23, 29)
    bg.prop("table", 18, 33)
    bg.prop("table", 23, 33)
    bg.prop("chair", 20, 29, solid=False)
    bg.prop("chair", 20, 33, solid=False)

    # Atrium: container dead centre, barrier & sandbag pockets around it
    mb.prop("arena_container_olive", 27.5, 20.0, solid=True)
    bg.boxes.append((27.5 * T + T / 2 - 32 + 2, 20 * T + T - 1 - 43 + 25, 60, 18, "arena_container_olive"))
    bg.prop("arena_sandbags", 19, 17)
    bg.prop("arena_barrier_jersey", 18, 23)
    bg.prop("oil_drum", 23, 16)
    bg.prop("crate", 24, 23)

    # Overhead strip lights per room + atrium
    for lx, ly in ((7, 8), (7, 20), (7, 31), (20, 8), (20, 31), (21, 20)):
        bg.light(lx, ly, radius=110, color=(1.0, 0.94, 0.84), intensity=0.72)

    mb.spawn = (5, 20)
    alpha = [(5, 19), (5, 22), (8, 18), (8, 21), (5, 10), (5, 30)]
    ffa = [(5, 20), (5, 9), (5, 30), (20, 7), (21, 35), (17, 20), (22, 19)]
    meta = _battle_meta(bg, "arena_killhouse", "Killhouse 14",
                        "Indoor CQB block: nine rooms of desks, lockers and crates around a container atrium.",
                        "2-8", alpha, ffa)
    bg.validate(meta, waypoint_step=7)
    return mb, meta


def arena_yard() -> tuple[MapBuilder, dict]:
    """Depot Courtyard (88x60): cargo yard with rail sidings, two warehouses, container alleys, a water tower."""
    W, H = 88, 60
    mb = MapBuilder("arena_yard", W, H, fill=ASPHALT, seed=103)
    bg = Battleground(mb)
    _perimeter(bg, WALL_PANEL)

    # Rail sidings (north and, turned, south)
    bg.rect(2, 3, W - 4, 7, GRAVEL)
    bg.rect(2, 5, W - 4, 1, RAIL)
    bg.rect(2, 8, W - 4, 1, RAIL)
    # Ground: warehouse slab, loading apron, mid yard, dirt patches
    bg.rect(5, 15, 14, 12, FACTORY, solid=False)
    bg.rect(22, 11, 18, 16, PLAZA)
    mb.rect(34, 24, 20, 12, COBBLE)
    bg.rect(4, 32, 12, 8, DIRT)

    # West warehouse (its twin sits east): four doors, brick shell
    bg.room(4, 14, 16, 14, FACTORY, WALL_BRICK, n=[(9, 3)], s=[(4, 3), (11, 3)], e=[(5, 3)], wst=[(5, 3)])
    bg.prop("shelf_goods", 8, 16)
    bg.prop("crate_stack", 13, 18)
    bg.prop("forklift", 16, 21)
    bg.prop("can_pallet", 7, 22)
    bg.prop("workbench", 9, 25)
    bg.prop("crate", 15, 25)

    # Freight on the sidings
    bg.prop("container_rust", 9, 7)
    bg.prop("container_blue", 26, 7)
    bg.prop("container_rust", 40, 6)
    bg.prop("buffer_stop", 3, 5)
    bg.prop("container_blue", 18, 53)
    bg.prop("container_rust", 33, 54)
    bg.prop("buffer_stop", 3, 54)

    # Container alleys (west-centre)
    bg.prop("arena_container_olive", 26, 14, twin="arena_container_red")
    bg.prop("arena_container_blue", 33, 14)
    bg.prop("arena_container_red", 26, 20, twin="arena_container_olive")
    bg.prop("arena_container_olive", 36, 21)
    bg.prop("crate_stack", 30, 17)
    bg.prop("arena_barrier_jersey", 23, 24)

    # Vehicle depot (south-west)
    bg.prop("armored_van", 11, 35)
    bg.prop("trolleybus", 26, 45)
    bg.prop("car_volga_black", 34, 38)
    bg.prop("tractor", 17, 40)
    bg.prop("car_zhiguli", 8, 44)
    bg.prop("scrap_heap", 38, 47)
    bg.prop("dumpster", 22, 34)
    bg.prop("barrels", 29, 32)
    bg.prop("oil_drum", 31, 33)
    bg.prop("concrete_block", 25, 38)
    bg.prop("generator", 40, 42)
    bg.prop("tire_stack", 14, 47)
    bg.prop("concrete_block", 30, 41)
    bg.prop("arena_sandbags", 20, 37)
    bg.prop("pipe_rack", 11, 41)
    bg.prop("woodpile", 36, 50)
    bg.prop("crate_stack", 4, 47)

    # Open ground between the alleys and the centre
    bg.prop("arena_container_red", 41, 12, twin="arena_container_blue")
    bg.prop("concrete_block", 40, 17)
    bg.prop("arena_barrier_jersey", 15, 31)
    bg.prop("crate_stack", 35, 30)
    bg.prop("transformer", 44, 18)
    for wx, wy in ((12, 30), (27, 28), (36, 36), (9, 48), (43, 45)):
        bg.prop("weed_dry", wx, wy, solid=False)
    for mx, my in ((20, 27), (38, 44)):
        bg.prop("manhole", mx, my, solid=False)
    bg.wall(18, 30, 6, 1, WALL_BRICK)

    # Centre: water tower ringed by sandbag nests
    bg.centre("water_tower")
    bg.prop("arena_sandbags", 40, 27)
    bg.prop("arena_sandbags", 44, 26)
    bg.prop("arena_barrier_jersey", 39, 31)

    # Watchtowers, power poles, guard booth, floodlights
    bg.prop("watchtower", 3, 12)
    bg.prop("guard_booth", 21, 11)
    for px in (14, 34):
        bg.prop("power_pole", px, 11)
    for fx, fy in ((6, 10), (30, 10), (21, 29), (6, 49)):
        bg.prop("arena_floodlight", fx, fy)
        bg.light(fx, fy, radius=160, intensity=0.85, night=True)
    bg.light(11.5, 20, radius=120, color=(1.0, 0.9, 0.7), intensity=0.6, night=True)

    mb.spawn = (3, 36)
    alpha = [(3, 31), (3, 36), (3, 41), (6, 33), (6, 38), (8, 30), (8, 12)]
    ffa = [(3, 36), (8, 30), (8, 12), (12, 20), (18, 4), (18, 12), (30, 26), (22, 41), (10, 50), (31, 51), (40, 35)]
    meta = _battle_meta(bg, "arena_yard", "Depot Courtyard",
                        "Cargo yard: rail sidings, two warehouses, container alleys, a vehicle depot and a water tower.",
                        "6-12", alpha, ffa)
    bg.validate(meta)
    return mb, meta


def generate() -> None:
    arena_exterior().write()
    interior_arena_lobby().write()

    maps_meta = []
    for fn in (arena_pitch, arena_killhouse, arena_yard):
        mb, meta = fn()
        mb.write()
        maps_meta.append(meta)

    from maps_royale import royale_ribnita
    mb, meta = royale_ribnita()
    mb.write()
    maps_meta.append(meta)

    out_path = CONTENT / "data" / "arena_maps.json"
    out_path.write_text(json.dumps(maps_meta, indent=2) + "\n")
    print(f"wrote 6 arena maps + {out_path}")


if __name__ == "__main__":
    generate()
