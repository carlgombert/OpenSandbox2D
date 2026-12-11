"""Maps for Chapters 4-6: Petya's cellar off the Boulevard, Tolik's lockup behind the sidings, Room 304 upstairs
at the hotel, and the dacha (yard and house) out past the ring road.

Moscow doors are linked through `doors` (target map id -> the apron tile outside that door on `moscow`).
The dacha is not on the Moscow map: bus 459 takes you there (a story spot at each stop).
"""
from __future__ import annotations

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, room

# where the bus 459 stops leave you (stories / spots.json use these)
DACHA_BUS = (17, 30)
DACHA_DOOR_X = 22


def surplus(doors) -> MapBuilder:
    """Petya's "Fishing & Tackle": a low concrete basement. Rods and a desk out front; behind an army curtain,
    steel racks of drills, vests and ammo, and the generator Zhenya never paid for."""
    ax, ay = doors["interior_moscow_surplus"]
    W, H = 26, 14
    mb = room("interior_moscow_surplus", W, H, FACTORY, WALL_BRICK, 4, "moscow", ax, ay)
    mb.rect(1, 3, 13, 10, LINOLEUM)
    # partition with a curtained gap
    mb.rect(14, 3, 1, 10, WALL_BRICK, solid=True)
    mb.rect(14, 7, 1, 3, FACTORY, solid=False)
    mb.prop("curtain_canvas", 14, 9.2, solid=False)
    # front: rods, the desk, a bucket of floats
    for x in (2.5, 5.5, 9.5):
        mb.prop("rod_rack", x, 3.8)
    mb.prop("desk_office", 8, 7.4)
    mb.prop("chair", 8, 6.2, solid=False)
    mb.prop("shelf_goods", 12.4, 4.4)
    mb.prop("water_barrel", 1.8, 11.4)
    mb.prop("crate", 11.6, 11.6)
    mb.prop("umbrella_stand", 1.8, 8)
    mb.readable("sign_metal", 6, 11.6, "FISHING & TACKLE. Rods, line, hooks, bait. No credit. "
                "Especially not to Kolesnikov.")
    # back: the real stock
    for x in (16.5, 19.6, 22.7):
        mb.prop("gear_rack", x, 3.9)
    mb.prop("generator", 23.4, 8.6)
    mb.prop("crate_stack", 16.4, 11.4)
    mb.prop("crate", 18.4, 11.6)
    mb.prop("workbench", 20.5, 11.4)
    mb.prop("battery_crate", 24, 11.6)
    for x in (7, 19):
        mb.wall_prop("bulb_hanging", x)
    mb.light(7, 6, radius=80, color=(1.0, 0.84, 0.56), intensity=0.9)
    mb.light(19, 7, radius=72, color=(1.0, 0.84, 0.56), intensity=0.8)
    mb.lighting = {"mode": "indoor", "ambient": [0.42, 0.38, 0.32], "intensity": 1.0}
    return mb


def garage(doors) -> MapBuilder:
    """Tolik's lockup: one bay of corrugated tin, a primer-grey Zhiguli with its hood up, oil drums, plates."""
    ax, ay = doors["interior_moscow_garage"]
    W, H = 18, 12
    mb = room("interior_moscow_garage", W, H, FACTORY, WALL_PANEL, 9, "moscow", ax, ay)
    mb.rect(5, 5, 9, 5, ASPHALT)
    mb.prop("car_zhiguli_hood", 9, 7.6)
    mb.prop("workbench", 3, 3.6)
    mb.prop("pipe_rack", 14.5, 3.6)
    mb.prop("tire_stack", 1.8, 7)
    mb.prop("tire_stack", 1.8, 9.2)
    for (x, y) in ((15.8, 6.4), (16.2, 8.4), (14.6, 9.8)):
        mb.prop("oil_drum", x, y)
    mb.prop("plates_lean", 6.6, 3.4, solid=False)
    mb.prop("crate", 11.8, 3.6)
    mb.wall_prop("bulb_hanging", 9)
    mb.wall_prop("poster_sport", 12)
    mb.readable("sign_metal", 13.5, 10.6, "TOLIK. Repairs, tyres, plates. Cash. If I'm not here I'm at "
                "the kiosk.", solid=False)
    mb.light(9, 6, radius=88, color=(1.0, 0.86, 0.6), intensity=0.95)
    mb.lighting = {"mode": "indoor", "ambient": [0.46, 0.44, 0.40], "intensity": 1.0}
    return mb


def hotel_room(doors) -> MapBuilder:
    """Room 304: a single bed, a wardrobe, a TV on a stand, a radiator that knocks. Down the stairs to the lobby."""
    W, H = 14, 10
    mb = room("interior_moscow_hotel_room", W, H, CARPET, WALL_PAPER, 3, "interior_moscow_hotel", 10, 4)
    mb.prop("bed", 10, 4.6, use="sleep")
    mb.prop("nightstand", 12.4, 3.8)
    mb.prop("wardrobe", 2, 3.6)
    mb.prop("tv", 6.5, 3.6)
    mb.prop("chair", 6.5, 5.2, solid=False)
    mb.prop("radiator", 9, 8.6, solid=False)
    mb.wall_prop("window_wall", 6)
    mb.wall_prop("picture_landscape", 10)
    mb.prop("rug", 7, 6.6, solid=False)
    mb.light(7, 5, radius=70, color=(1.0, 0.84, 0.6), intensity=0.8)
    return mb


def dacha() -> MapBuilder:
    """The dacha: birch wood all round, a grey picket fence, the two-storey house on its porch, a shed and a
    woodpile, an overgrown lawn, a vegetable bed someone gave up on. The gravel road and the bus stop are south."""
    W, H = 44, 34
    mb = MapBuilder("dacha", W, H, fill=GRASS, seed=74)
    rng = mb.rng
    mb.tree_border(depth=2, kinds=("tree_birch", "tree_birch_b", "tree_birch", "tree_pine"))
    # the road
    mb.rect(2, 29, W - 4, 3, GRAVEL)
    mb.rect(2, 28, W - 4, 1, DIRT)
    # overgrown lawn patches
    for _ in range(14):
        mb.blob(rng.uniform(7, 36), rng.uniform(14, 26), rng.uniform(1.2, 2.6), rng.uniform(0.8, 1.6), TALLGRASS,
                only={GRASS})
    # the fence: x 6..37, rows 5..27, gate at the bottom middle
    fx0, fx1, fy0, fy1 = 6, 37, 5, 27
    for x in range(fx0, fx1 + 1):
        if x in (21, 22):
            continue
        mb.prop("fence_dacha", x, fy1, solid=False)
        mb.prop("fence_dacha", x, fy0, solid=False)
    for y in range(fy0 + 1, fy1):
        mb.prop("fence_dacha", fx0, y, solid=False)
        mb.prop("fence_dacha", fx1, y, solid=False)
    mb.solid(fx0, fy0, fx1 - fx0 + 1, 1); mb.solid(fx0, fy1, fx1 - fx0 + 1, 1)
    mb.solid(fx0, fy0, 1, fy1 - fy0 + 1); mb.solid(fx1, fy0, 1, fy1 - fy0 + 1)
    mb.solid(21, fy1, 2, 1, v=False)
    mb.prop("dacha_gate", 21.5, fy1, solid=False)
    # the house
    mb.building("bld_dacha", 15, 7, {7: ("interior_dacha", 14, 14)})
    mb.rect(21, 12, 2, 15, DIRT)                                 # the path, gate to porch
    mb.rect(20, 12, 4, 2, DIRT)
    # yard
    mb.building("bld_shed", 30, 7)
    mb.prop("woodpile", 33, 12.4)
    mb.prop("well", 10, 15)
    mb.prop("birch_stump", 12.5, 12.6)
    mb.prop("water_barrel", 29.2, 11.4)
    mb.prop("laundry_line", 10, 21.4, solid=False)
    mb.rect(27, 20, 8, 5, DIRT)                                  # the vegetable bed nobody kept up
    for (x, y) in ((28, 21), (30, 21), (32, 21), (28, 23), (31, 23.4), (33, 22.6)):
        mb.prop(rng.choice(("crop_cabbage", "weed_clump", "weed_dry")), x, y, solid=False)
    mb.prop("scarecrow", 34, 21.6)
    for (x, y) in ((8.4, 8.6), (35.4, 15.6), (8.2, 25.4), (35.6, 25.6), (26.6, 16.4)):
        mb.prop(rng.choice(("tree_birch", "tree_birch_b")), x, y)
    for (x, y) in ((14, 25.5), (17.5, 17), (29.5, 18.5)):
        mb.prop("weed_clump", x, y, solid=False)
    # the bus stop outside the gate
    mb.prop("bus_stop_dacha", 14, 28.8)
    mb.readable("sign_metal", 11, 28.6, "Bus 459. Dacha Settlement, the ring road, Station Square (Moscow). "
                "When it comes.", solid=True)
    mb.spawn = DACHA_BUS
    mb.light(22, 13, radius=70, color=(1.0, 0.82, 0.55), intensity=0.6, night=True)
    return mb


def dacha_house() -> MapBuilder:
    """Inside the dacha: one big pine-boarded room with a whitewashed stove, a steep stair to the loft,
    windows on the yard. Empty apart from what Edik's client left: the player furnishes it."""
    W, H = 28, 16
    mb = room("interior_dacha", W, H, WOODFLOOR, WALL_WOOD, 14, "dacha", DACHA_DOOR_X, 13)
    mb.prop("pech", 3.5, 6.2)
    mb.prop("stairs_loft", 25, 6.2)
    for x in (8, 12, 17, 21):
        mb.wall_prop("window_wall", x)
    mb.wall_prop("picture_landscape", 14.5)
    mb.prop("radiogram", 1.8, 12.6)
    mb.prop("rug_round", 14, 9, solid=False)
    for (x, y) in ((7, 7), (14, 9), (21, 7), (8, 13), (20, 13)):
        mb.light(x, y, radius=70, color=(1.0, 0.84, 0.6), intensity=0.75)
    return mb


def generate(doors) -> list[MapBuilder]:
    return [surplus(doors), garage(doors), hotel_room(doors), dacha(), dacha_house()]
