#!/usr/bin/env python3
"""Generate station tiles + expanded town / beach / farm / interior_station maps."""
from __future__ import annotations

import json
from copy import deepcopy
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TILES = ROOT / "content" / "tiles"
MAPS = ROOT / "content" / "maps"
DATA = ROOT / "content" / "data"

CHARS = {
    ".": "",
    "a": "concrete",
    "b": "ash",
    "c": "fog",
    "d": "cement",
    "y": "mortardark",
    "e": "ink",
    "n": "navy",
    "o": "ochre",
    "r": "crimson",
    "g": "gold",
    "s": "slate",
    "t": "tin",
    "u": "tinlight",
    "w": "wood",
    "k": "charcoal",
    "m": "warmgrey",
    "p": "paper",
    "h": "soil",
    "i": "soildark",
    "f": "dust",
    "z": "slate",
    "v": "roofdeep",
    "x": "roofshadow",
    "q": "gunmetal",
}


def write_tile(tid: str, pixels: list[str]) -> None:
    assert len(pixels) == 16, f"{tid} rows={len(pixels)}"
    for i, row in enumerate(pixels):
        assert len(row) == 16, f"{tid} row {i} len={len(row)} {row!r}"
    used = {c for row in pixels for c in row}
    chars = {c: CHARS[c] for c in used}
    doc = {"id": tid, "size": 16, "chars": chars, "pixels": pixels}
    (TILES / f"{tid}.tile.json").write_text(json.dumps(doc, indent=2) + "\n")


def edge_variant(base: list[str], side: str) -> list[str]:
    out = []
    for row in base:
        r = list(row)
        if side == "e":
            r[-1] = "e"
        elif side == "w":
            r[0] = "e"
        elif side == "alone":
            r[0] = "e"
            r[-1] = "e"
        out.append("".join(r))
    return out


def write_family(stem: str, base: list[str]) -> None:
    write_tile(stem, base)
    write_tile(f"{stem}_e", edge_variant(base, "e"))
    write_tile(f"{stem}_w", edge_variant(base, "w"))
    write_tile(f"{stem}_alone", edge_variant(base, "alone"))


def gen_station_tiles() -> None:
    facade = [
        "nnnnnnnnnnnnnnnn",
        "noooooooooooooon",
        "nopppopppoppppon",
        "noooooooooooooon",
        "norrggrrorrggron",
        "noooooooooooooon",
        "nopppopppoppppon",
        "noooooooooooooon",
        "naaaaaaaaaaaaaan",
        "naaaaaaaaaaaaaan",
        "nbbbbbbbbbbbbbbn",
        "nbbbbbbbbbbbbbbn",
        "neeeeeeeeeeeeeen",
        "nkkkkkkkkkkkkkkn",
        "nkkkkkkkkkkkkkkn",
        "nnnnnnnnnnnnnnnn",
    ]
    write_family("station_facade", facade)

    upper = [
        "ssssssssssssssss",
        "sbbbbbbbbbbbbbbs",
        "snoooooooooooons",
        "snopppopppoppons",
        "snoooooooooooons",
        "snorrggrorrggons",
        "snoooooooooooons",
        "snopppopppoppons",
        "snoooooooooooons",
        "snaaaaaaaaaaaans",
        "snaaaaaaaaaaaans",
        "snbbbbbbbbbbbbns",
        "sneeeeeeeeeeeens",
        "ssssssssssssssss",
        "aaaaaaaaaaaaaaaa",
        "bbbbbbbbbbbbbbbb",
    ]
    write_family("station_upper", upper)

    wall = [
        "caaaaaaaaaaaaaac",
        "yaooooooooooooya",
        "aaaaaaaaaaaaaaaa",
        "yaopppopppoppoya",
        "aaaaaaaaaaaaaaaa",
        "yaooooooooooooya",
        "aaaaaaaaaaaaaaaa",
        "yaopppopppoppoya",
        "aaaaaaaaaaaaaaaa",
        "yaooooooooooooya",
        "aaaaaaaaaaaaaaaa",
        "yaddddddddddddya",
        "aaaaaaaaaaaaaaaa",
        "yaddddddddddddya",
        "aaaaaaaaaaaaaaaa",
        "bbbbbbbbbbbbbbbb",
    ]
    write_family("station_wall", wall)

    roof = [
        "vvvvvvvvvvvvvvvv",
        "vvvvvvvvvvvvvvvv",
        "vvxvvvvvvvvxvvvv",
        "vvvvvvvvvvvvvvvv",
        "vvvvvvvvvvvvvvvv",
        "vvvvxvvvvvvvvvvv",
        "vvvvvvvvvvvvvvvv",
        "vvvvvvvvvvvvvvvv",
        "vvvvvvvvvvvvvvvv",
        "vvxvvvvvvvvxvvvv",
        "vvvvvvvvvvvvvvvv",
        "xxxxxxxxxxxxxxxx",
        "nnnnnnnnnnnnnnnn",
        "noooooooooooooon",
        "nnnnnnnnnnnnnnnn",
        "eeeeeeeeeeeeeeee",
    ]
    write_tile("station_roof", roof)
    write_tile("station_roof_n", roof)
    roof_e = [r[:-1] + "e" for r in roof]
    roof_w = ["e" + r[1:] for r in roof]
    write_tile("station_roof_e", roof_e)
    write_tile("station_roof_w", roof_w)
    write_tile("station_roof_ne", ["e" + r[1:-1] + "e" for r in roof])
    write_tile("station_roof_nw", ["e" + r[1:-1] + "e" for r in roof])

    # Rail art lives in content/tiles/rail.tile.json (hand-tuned); do not clobber.
    pass

    platform = [
        "mmmmmmmmmmmmmmmm",
        "mccccccccccccccm",
        "mcaaaaaaaaaaaacm",
        "mcaaaaaaaaaaaacm",
        "mcaagggggggaaacm",
        "mcaaaaaaaaaaaacm",
        "mcaaaaaaaaaaaacm",
        "mccccccccccccccm",
        "mcaaaaaaaaaaaacm",
        "mcaaaaaaaaaaaacm",
        "mcaaaaaaaaaaaacm",
        "mcaaaaaaaaaaaacm",
        "mccccccccccccccm",
        "mmmmmmmmmmmmmmmm",
        "kkkkkkkkkkkkkkkk",
        "kkkkkkkkkkkkkkkk",
    ]
    write_tile("platform", platform)
    print("station tiles written")


def idx(w: int, x: int, y: int) -> int:
    return y * w + x


def fill_rect(tiles, coll, w, x0, y0, x1, y1, tile, solid=False):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            tiles[idx(w, x, y)] = tile
            coll[idx(w, x, y)] = 1 if solid else 0


def stamp_old_town(new_tiles, new_coll, nw, ox, oy, old):
    ow, oh = old["width"], old["height"]
    for y in range(oh):
        for x in range(ow):
            # skip old outer wall; new map has its own border
            if x == 0 or y == 0 or x == ow - 1 or y == oh - 1:
                continue
            nx, ny = x + ox, y + oy
            new_tiles[idx(nw, nx, ny)] = old["tiles"][idx(ow, x, y)]
            new_coll[idx(nw, nx, ny)] = old["collision"][idx(ow, x, y)]


def offset_objects(objs, ox, oy, ts=16):
    out = []
    for o in objs:
        if o.get("tag") == "station":
            continue
        no = deepcopy(o)
        no.pop("tag", None)
        no.pop("note", None)
        no["x"] = float(no["x"]) + ox * ts
        no["y"] = float(no["y"]) + oy * ts
        out.append(no)
    return out


def offset_facade(items, ox, oy):
    out = []
    for f in items:
        nf = deepcopy(f)
        nf["x"] = f["x"] + ox
        nf["y"] = f["y"] + oy
        out.append(nf)
    return out


def offset_lights(items, ox, oy, ts=16):
    out = []
    for L in items:
        nL = deepcopy(L)
        nL["x"] = float(L["x"]) + ox * ts
        nL["y"] = float(L["y"]) + oy * ts
        out.append(nL)
    return out


def gen_maps() -> dict:
    old = json.loads((MAPS / "town_center.json").read_text())
    # Expand
    W, H = 96, 64
    OX, OY = 24, 26  # old town lower-center
    RAIL_Y = 18
    STATION_ID = 34
    PLATFORM = 33
    RAIL = 21
    GRASS = 1
    PATH = 2
    WALL = 6
    DOOR = 7

    tiles = [GRASS] * (W * H)
    coll = [0] * (W * H)

    # border walls
    fill_rect(tiles, coll, W, 0, 0, W - 1, 0, WALL, True)
    fill_rect(tiles, coll, W, 0, H - 1, W - 1, H - 1, WALL, True)
    fill_rect(tiles, coll, W, 0, 0, 0, H - 1, WALL, True)
    fill_rect(tiles, coll, W, W - 1, 0, W - 1, H - 1, WALL, True)

    stamp_old_town(tiles, coll, W, OX, OY, old)

    # Path from old plaza north to station
    for y in range(RAIL_Y + 2, OY + 18):
        for x in range(46, 50):
            if tiles[idx(W, x, y)] in (GRASS, PATH, 9, 11, 10, 8, 15, 13):
                tiles[idx(W, x, y)] = PATH
                coll[idx(W, x, y)] = 0

    # Rails across entire map (leave wall edges)
    for x in range(1, W - 1):
        tiles[idx(W, x, RAIL_Y)] = RAIL
        coll[idx(W, x, RAIL_Y)] = 0

    # Platform north of rails only; rails overlay grass south of the platform
    for x in range(36, 60):
        tiles[idx(W, x, RAIL_Y - 1)] = PLATFORM
        coll[idx(W, x, RAIL_Y - 1)] = 0
        tiles[idx(W, x, RAIL_Y)] = RAIL
        coll[idx(W, x, RAIL_Y)] = 0

    # Station building footprint north of rails (structure id 34)
    # sx..ex, sy..ey inclusive; south facade at ey
    sx, ex = 40, 55
    sy, ey = 10, 16
    fill_rect(tiles, coll, W, sx, sy, ex, ey, STATION_ID, True)
    # Door stack on south facade center
    door_x = (sx + ex) // 2
    tiles[idx(W, door_x, ey - 1)] = DOOR
    tiles[idx(W, door_x, ey)] = DOOR
    coll[idx(W, door_x, ey - 1)] = 1
    coll[idx(W, door_x, ey)] = 1  # MapLoader also marks door tiles solid

    # Clear platform south of door for approach
    for y in (ey + 1,):
        for x in range(door_x - 1, door_x + 2):
            tiles[idx(W, x, y)] = PLATFORM
            coll[idx(W, x, y)] = 0
    # reconnect rail under approach
    tiles[idx(W, door_x, RAIL_Y)] = RAIL

    doors = []
    for d in old["doors"]:
        doors.append(
            {
                "x": d["x"] + OX,
                "y": d["y"] + OY,
                "target": d["target"],
                "spawnX": d["spawnX"],
                "spawnY": d["spawnY"],
            }
        )
    doors.append(
        {
            "x": door_x,
            "y": ey,
            "target": "interior_station",
            "spawnX": 8,
            "spawnY": 9,
        }
    )

    objects = offset_objects(old.get("objects", []), OX, OY)
    # Station dressing
    ts = 16
    objects.extend(
        [
            {
                "prop": "station_kiosk",
                "x": (sx - 1) * ts + 8,
                "y": (ey + 1) * ts,
                "solid": True,
            },
            {
                "prop": "bench_concrete",
                "x": (door_x - 3) * ts,
                "y": (RAIL_Y + 2) * ts,
                "solid": True,
            },
            {
                "prop": "bench_concrete",
                "x": (door_x + 3) * ts,
                "y": (RAIL_Y + 2) * ts,
                "solid": True,
            },
            {
                "prop": "lamp_post",
                "x": (sx - 2) * ts,
                "y": (RAIL_Y + 1) * ts,
                "solid": True,
            },
            {
                "prop": "lamp_post",
                "x": (ex + 2) * ts,
                "y": (RAIL_Y + 1) * ts,
                "solid": True,
            },
            {
                "prop": "sign_municipal",
                "x": (ex + 1) * ts,
                "y": ey * ts,
                "solid": False,
            },
        ]
    )

    town = {
        "id": "town_center",
        "width": W,
        "height": H,
        "tileSize": 16,
        "tiles": tiles,
        "collision": coll,
        "spawn": {"x": old["spawn"]["x"] + OX, "y": old["spawn"]["y"] + OY},
        "doors": doors,
        "objects": objects,
        "facadeDecor": offset_facade(old.get("facadeDecor", []), OX, OY),
        "lighting": old.get("lighting", {"mode": "timeOfDay"}),
        "lights": offset_lights(old.get("lights", []), OX, OY),
    }
    (MAPS / "town_center.json").write_text(json.dumps(town, indent=2) + "\n")

    # Update interior return spawns
    for name, sx0, sy0 in [
        ("interior_shop", 7 + OX, 9 + OY),
        ("interior_bar", 31 + OX, 9 + OY),
        ("interior_home", 8 + OX, 24 + OY),
    ]:
        path = MAPS / f"{name}.json"
        doc = json.loads(path.read_text())
        doc["doors"][0]["spawnX"] = sx0
        doc["doors"][0]["spawnY"] = sy0
        path.write_text(json.dumps(doc, indent=2) + "\n")

    # Interior station
    iw, ih = 16, 12
    it = [WALL] * (iw * ih)
    ic = [1] * (iw * ih)
    for y in range(1, ih - 1):
        for x in range(1, iw - 1):
            it[idx(iw, x, y)] = 27  # tilefloor
            ic[idx(iw, x, y)] = 0
    # carpet aisle
    for y in range(2, 9):
        for x in range(6, 10):
            it[idx(iw, x, y)] = 26
    # ticket counter (solid)
    for x in range(3, 13):
        it[idx(iw, x, 3)] = 28
        ic[idx(iw, x, 3)] = 1
    # door
    it[idx(iw, 8, ih - 2)] = DOOR
    it[idx(iw, 8, ih - 1)] = DOOR
    ic[idx(iw, 8, ih - 2)] = 1
    ic[idx(iw, 8, ih - 1)] = 1
    # ticket interact tiles (walkable in front of counter)
    ticket_x, ticket_y = 8, 4

    interior = {
        "id": "interior_station",
        "width": iw,
        "height": ih,
        "tileSize": 16,
        "tiles": it,
        "collision": ic,
        "spawn": {"x": 8, "y": 9},
        "doors": [
            {
                "x": 8,
                "y": ih - 1,
                "target": "town_center",
                "spawnX": door_x,
                "spawnY": ey + 1,
            }
        ],
        "objects": [
            {"prop": "counter", "x": 8 * 16, "y": 3 * 16 + 8, "solid": True},
            {"prop": "bench_concrete", "x": 3 * 16, "y": 7 * 16, "solid": True},
            {"prop": "bench_concrete", "x": 12 * 16, "y": 7 * 16, "solid": True},
            {"prop": "crate", "x": 2 * 16, "y": 2 * 16, "solid": True},
            {"prop": "sign_municipal", "x": 8 * 16, "y": 2 * 16 + 4, "solid": False},
        ],
    }
    (MAPS / "interior_station.json").write_text(json.dumps(interior, indent=2) + "\n")

    def make_destination(map_id: str, ground: int, accent: int, water_row: int | None):
        bw, bh = 48, 32
        bt = [ground] * (bw * bh)
        bc = [0] * (bw * bh)
        fill_rect(bt, bc, bw, 0, 0, bw - 1, 0, WALL, True)
        fill_rect(bt, bc, bw, 0, bh - 1, bw - 1, bh - 1, WALL, True)
        fill_rect(bt, bc, bw, 0, 0, 0, bh - 1, WALL, True)
        fill_rect(bt, bc, bw, bw - 1, 0, bw - 1, bh - 1, WALL, True)
        ry = 12
        for x in range(1, bw - 1):
            bt[idx(bw, x, ry)] = RAIL
            bc[idx(bw, x, ry)] = 0
        for x in range(18, 30):
            bt[idx(bw, x, ry - 1)] = PLATFORM
            bt[idx(bw, x, ry + 1)] = PLATFORM
            bc[idx(bw, x, ry - 1)] = 0
            bc[idx(bw, x, ry + 1)] = 0
        # small station shelter (no enterable door — ticket on the platform)
        ssx, sex, ssy, sey = 20, 27, 6, 10
        fill_rect(bt, bc, bw, ssx, ssy, sex, sey, STATION_ID, True)
        dx = (ssx + sex) // 2
        # accents
        for y in range(14, bh - 1):
            for x in range(1, bw - 1):
                if (x + y) % 7 == 0:
                    bt[idx(bw, x, y)] = accent
        if water_row is not None:
            for y in range(water_row, bh - 1):
                for x in range(1, bw - 1):
                    bt[idx(bw, x, y)] = 5
                    bc[idx(bw, x, y)] = 1
            # sand strip above water
            for y in range(water_row - 2, water_row):
                for x in range(1, bw - 1):
                    bt[idx(bw, x, y)] = 13
                    bc[idx(bw, x, y)] = 0
            # dock
            for x in range(22, 26):
                for y in range(water_row - 1, water_row + 2):
                    if y < bh - 1:
                        bt[idx(bw, x, y)] = 22
                        bc[idx(bw, x, y)] = 0
        # farm dirt patches
        if map_id == "farm":
            for y in range(16, 28):
                for x in range(8, 40):
                    bt[idx(bw, x, y)] = 8 if (x + y) % 2 == 0 else 14
                    bc[idx(bw, x, y)] = 0
            # re-apply rail/platform/shelter
            for x in range(1, bw - 1):
                bt[idx(bw, x, ry)] = RAIL
            for x in range(18, 30):
                bt[idx(bw, x, ry - 1)] = PLATFORM
                bt[idx(bw, x, ry + 1)] = PLATFORM
            fill_rect(bt, bc, bw, ssx, ssy, sex, sey, STATION_ID, True)

        ticket_tile = (dx, sey + 1)
        # approach walkable
        bt[idx(bw, ticket_tile[0], ticket_tile[1])] = PLATFORM
        bc[idx(bw, ticket_tile[0], ticket_tile[1])] = 0

        # Ticket booth window: second tile up from the south facade (sey - 1).
        ticket_window = {"x": dx, "y": sey - 1, "id": "window_ticket"}

        doc = {
            "id": map_id,
            "width": bw,
            "height": bh,
            "tileSize": 16,
            "tiles": bt,
            "collision": bc,
            "spawn": {"x": ticket_tile[0], "y": ticket_tile[1]},
            "doors": [],
            "facadeDecor": [ticket_window],
            "objects": [
                {
                    "prop": "station_kiosk",
                    "x": (ssx - 1) * 16,
                    "y": (sey + 1) * 16,
                    "solid": True,
                },
                {
                    "prop": "bench_concrete",
                    "x": (dx - 2) * 16,
                    "y": (ry + 2) * 16,
                    "solid": True,
                },
                {
                    "prop": "lamp_post",
                    "x": (sex + 1) * 16,
                    "y": (ry + 1) * 16,
                    "solid": True,
                },
            ],
        }
        (MAPS / f"{map_id}.json").write_text(json.dumps(doc, indent=2) + "\n")
        return {
            "ticket": ticket_tile,
            "spawn": ticket_tile,
            "door": (dx, sey),
        }

    beach_info = make_destination("beach", ground=13, accent=15, water_row=24)
    farm_info = make_destination("farm", ground=1, accent=15, water_row=None)

    stations = {
        "ticketPrice": 15,
        "rideSeconds": 2.5,
        "stations": [
            {
                "id": "central",
                "name": {"ru": "Центральная", "en": "Central"},
                "map": "interior_station",
                "tileX": ticket_x,
                "tileY": ticket_y,
                "spawnX": ticket_x,
                "spawnY": ticket_y + 1,
            },
            {
                "id": "beach",
                "name": {"ru": "Пляж", "en": "Beach"},
                "map": "beach",
                "tileX": beach_info["ticket"][0],
                "tileY": beach_info["ticket"][1],
                "spawnX": beach_info["spawn"][0],
                "spawnY": beach_info["spawn"][1],
            },
            {
                "id": "farm",
                "name": {"ru": "Ферма", "en": "Farm"},
                "map": "farm",
                "tileX": farm_info["ticket"][0],
                "tileY": farm_info["ticket"][1],
                "spawnX": farm_info["spawn"][0],
                "spawnY": farm_info["spawn"][1],
            },
        ],
    }
    (DATA / "stations.json").write_text(json.dumps(stations, indent=2) + "\n")

    # tile kinds + singles
    kinds = json.loads((DATA / "tile_kinds.json").read_text())
    keys = {k["key"] for k in kinds}
    if "platform" not in keys:
        kinds.append(
            {
                "id": 33,
                "key": "platform",
                "palette": "concrete",
                "name": {"ru": "Перрон", "en": "Platform"},
            }
        )
    if "station" not in keys:
        kinds.append(
            {
                "id": 34,
                "key": "station",
                "palette": "ochre",
                "name": {"ru": "Вокзал", "en": "Station"},
            }
        )
    (DATA / "tile_kinds.json").write_text(json.dumps(kinds, indent=2) + "\n")

    singles = json.loads((TILES / "singles.json").read_text())
    singles["21"] = "rail"
    singles["33"] = "platform"
    (TILES / "singles.json").write_text(json.dumps(singles, indent=2) + "\n")

    print(
        f"maps ok W={W} H={H} OX={OX} OY={OY} door=({door_x},{ey}) "
        f"ticket=({ticket_x},{ticket_y})"
    )
    return {
        "ox": OX,
        "oy": OY,
        "door": (door_x, ey),
        "rail_y": RAIL_Y,
        "ticket": (ticket_x, ticket_y),
    }


if __name__ == "__main__":
    gen_station_tiles()
    gen_maps()
