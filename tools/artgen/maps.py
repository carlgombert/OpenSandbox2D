"""All OpenSandbox2D maps, authored in code. Run: python3 maps.py

Coordinates are tiles. Buildings: footprint top-left; the sprite rises above
the footprint by its facade height, so leave open ground north of tall blocks.
"""
from __future__ import annotations

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, room

DOORS: dict[str, tuple[int, int]] = {}  # town door aprons, filled by town()


# ====================================================================== town
def town() -> MapBuilder:
    W, H = 148, 72   # 0..79 original town; 80..147 the civic quarter and aquarium (maps_story.py);
    #                  rows 56..71: the south lane with Block 9 (south_lane())
    mb = MapBuilder("town_center", W, H, fill=GRASS, seed=7)
    rng = mb.rng

    # --- rail corridor along the north edge
    mb.rect(0, 0, W, 2, GRASS, solid=True)
    mb.rect(0, 2, W, 5, GRAVEL)
    mb.rect(0, 3, W, 1, RAIL)
    mb.rect(0, 5, W, 1, RAIL)
    mb.solid(0, 2, W, 5)          # tracks are off-limits; platform is the edge
    mb.rect(18, 7, 46, 1, PLATFORM)
    for x in range(0, W, 2):
        mb.prop("fence_concrete", x + 0.5, 1, solid=False)

    # --- station + square
    mb.building("bld_station", 32, 8, {8: ("interior_station", 9, 9)})
    mb.rect(22, 13, 36, 9, PLAZA)
    mb.rect(24, 15, 32, 5, COBBLE)
    mb.rect(37, 15, 6, 5, PLAZA)  # monument plinth area
    mb.prop("monument", 40, 18)
    mb.rect(38, 13, 5, 2, PLAZA)
    for x in (27, 52):
        mb.prop("bench_concrete", x, 16)
        mb.prop("bench_concrete", x, 19)
        mb.prop("trash_urn", x + 1.5, 16)
    for (x, y) in ((24, 14), (55, 14), (24, 20), (55, 20)):
        mb.prop("lamp_post", x, y)
    for (x, y) in ((30, 14), (49, 14), (34, 20), (45, 20)):
        mb.prop("planter_concrete", x, y)
    for (x, y) in ((22.5, 13.5), (57, 13.5), (22.5, 21), (57, 21)):
        mb.prop("tree_poplar", x, y)
    mb.readable("sign_municipal", 46, 13, "Rîbniţa Central Station. Trains to Beach, Farm and Pressworks.")
    mb.prop("phone_booth", 31, 13)
    mb.prop("kvass_barrel", 36, 20.5, solid=True)

    # east platform: canopy + benches (Pavel stands here at midday)
    mb.prop("platform_canopy", 54, 7.4, solid=False)
    mb.prop("bench_concrete", 51, 7, solid=True)
    mb.prop("signal_light", 63, 7)
    mb.prop("lamp_post", 20, 7)

    # --- main street: sidewalk / road / sidewalk
    mb.rect(0, 22, W, 1, SIDEWALK)
    mb.rect(0, 23, W, 3, ASPHALT)
    mb.rect(0, 26, W, 1, SIDEWALK)
    mb.solid(0, 22, 2, 5); mb.solid(W - 2, 22, 2, 5)
    for x in (6, 18, 30, 50, 62, 74):
        mb.prop("lamp_post", x, 26.6)
    mb.prop("car_lada_white", 9, 23.4, solid=True)
    mb.prop("car_lada_red", 46, 25.2, solid=True)
    mb.prop("car_lada_blue", 70, 23.4, solid=True)
    mb.prop("bus_stop", 33, 27.6, solid=True)
    mb.prop("sign_metal", 29, 26.6)

    # --- shop (west of the square)
    mb.rect(10, 21, 14, 1, SIDEWALK)
    mb.building("bld_shop", 14, 17, {5: ("interior_shop", 7, 8)})
    mb.prop("trash_urn", 13, 21)
    mb.prop("planter_concrete", 24, 21)
    # garages + birch grove behind
    mb.rect(2, 12, 14, 4, ASPHALT)
    mb.building("bld_garages", 2, 9)
    mb.prop("tire_stack", 15, 11)
    mb.prop("car_lada_green", 6, 13.8, solid=True)
    for (x, y) in ((4, 18), (7, 20), (10, 17.5), (2.5, 20.5)):
        mb.prop("tree_birch" if rng.random() < 0.6 else "tree_birch_b", x, y)
    mb.prop("bush_lilac", 12, 20)

    # --- bar (east of the square)
    mb.rect(56, 21, 14, 1, SIDEWALK)
    mb.building("bld_bar", 58, 17, {4: ("interior_bar", 8, 10)})
    mb.prop("trash_urn", 57, 21)
    mb.prop("bench_concrete", 69, 21)
    # parking lot behind the bar
    mb.rect(66, 9, 12, 7, ASPHALT)
    mb.prop("car_lada_red", 69, 11, solid=True)
    mb.prop("car_lada_white", 74, 13.5, solid=True)
    mb.prop("dumpster", 67.5, 15, solid=True)
    for (x, y) in ((71, 18.5), (75, 20)):
        mb.prop("tree_oak", x, y)

    # --- residential block, south-west (home)
    mb.building("bld_khrush_a", 3, 34, {3: ("interior_home", 7, 9), 7: ("interior_nina", 7, 9),
                                        10: ("interior_lena", 7, 9)})
    mb.rect(2, 27, 17, 7, GRASS)
    mb.rect(2, 38, 17, 1, SIDEWALK)
    # courtyard
    mb.rect(4, 41, 9, 6, SAND)
    mb.prop("carousel", 6.5, 43)
    mb.prop("slide", 10.5, 45)
    mb.prop("laundry_line", 15.5, 44, solid=False)
    mb.prop("bench_concrete", 4, 48)
    mb.prop("bench_concrete", 8, 48)
    mb.prop("tire_planter", 14, 40)
    mb.prop("tire_planter", 16, 40)
    mb.prop("dumpster", 17, 49)
    mb.prop("tree_linden_b", 3, 51)
    mb.prop("tree_oak", 11, 51.5)
    mb.prop("bush_a", 15, 51)
    mb.line(6, 38, 6, 52, PATH, 1)
    mb.line(6, 52, 20, 52, PATH, 1)

    # --- park with pond (centre-south)
    mb.line(40, 27, 40, 34, PATH, 2)
    mb.line(22, 34, 58, 34, PATH, 2)
    mb.line(22, 34, 22, 52, PATH, 2)
    mb.line(22, 52, 56, 52, PATH, 2)
    mb.line(56, 34, 56, 52, PATH, 2)
    mb.line(40, 34, 40, 40, PATH, 2)
    mb.blob(39, 44.5, 7.5, 4.2, WATER, jitter=0.2, solid=True)
    mb.blob(30, 42, 3, 2, TALLGRASS)
    mb.blob(48, 47, 3, 2, TALLGRASS)
    for (x, y) in ((33, 41.5), (45.5, 41.8), (32.5, 47), (46, 47.5)):
        mb.prop("reeds", x, y, solid=False)
    for (x, y) in ((27, 33), (35, 33), (45, 33), (52, 33), (29, 51), (49, 51)):
        mb.prop("bench_concrete", x, y)
    for (x, y) in ((24, 30), (30, 29), (50, 29.5), (54, 31), (26, 38), (52, 39), (26, 48), (34, 54),
                   (53, 48), (36, 37), (44, 37.5)):
        mb.prop(rng.choice(["tree_oak", "tree_linden_b", "tree_birch", "tree_birch_b"]), x, y)
    for (x, y) in ((24, 44), (55, 44), (31, 36), (49, 36)):
        mb.prop(rng.choice(["bush_a", "bush_b", "bush_lilac"]), x, y)
    for (x, y) in ((24, 35.6), (56, 35.6), (40, 52.6)):
        mb.prop("lamp_post", x, y)
    mb.readable("sign_municipal", 42, 40, "Park of Culture and Rest. Do not feed the ducks bread.")

    # --- east residential + boiler house
    mb.building("bld_khrush_b", 62, 33, {5: ("interior_joffery", 8, 9)})
    mb.rect(60, 37, 16, 1, SIDEWALK)
    mb.prop("bench_concrete", 63, 38.5)
    mb.prop("trash_urn", 70, 38)
    mb.building("bld_boilerhouse", 68, 45, {})            # two tiles west of where it was: Walter is next door
    mb.prop("smokestack_tall", 74.5, 47.5)
    mb.prop("gas_pipe_arch", 64, 49.5, solid=False)
    mb.rect(60, 50, 15, 3, ASPHALT)
    mb.prop("car_lada_green", 66, 51, solid=True)
    mb.prop("transformer", 61.5, 43.5)
    for (x, y) in ((60, 31), (75, 31), (59, 45), (77, 41)):
        mb.prop(rng.choice(["tree_poplar", "tree_oak"]), x, y)

    # --- civic quarter: Block 4 shops, clinic, monument square, depot, administration (docs/story.md)
    import maps_story
    maps_story.civic_quarter(mb)

    south_lane(mb)

    # --- the RecWell on the south lane (Carl's rec; maps_recwell.py)
    import maps_recwell
    maps_recwell.grounds(mb)

    # --- Walter Library between Block 9 and the RecWell (maps_walter.py)
    import maps_walter
    maps_walter.grounds(mb)

    # --- scatter weeds on grass
    for _ in range(70):
        x, y = rng.randrange(2, W - 2), rng.randrange(27, H - 2)
        if mb.get(x, y) == GRASS and (x, y) not in mb.reserved:
            mb.prop(rng.choice(["weed_clump", "weed_dry"]), x + rng.uniform(-0.3, 0.3), y, solid=False)

    # --- borders: tree lines W/E/S (north is the railway)
    mb.solid(0, 27, 2, H - 27); mb.solid(W - 2, 27, 2, H - 27); mb.solid(0, H - 2, W, 2)
    mb.solid(0, 7, 2, 15); mb.solid(W - 2, 7, 2, 15)
    y = 8.0
    while y < H:
        if not (21 <= y <= 27):
            mb.prop(rng.choice(["tree_oak", "tree_poplar", "tree_linden_b"]), 0.5, y, solid=False)
            mb.prop(rng.choice(["tree_oak", "tree_poplar", "tree_linden_b"]), W - 1.5, y, solid=False)
        y += 1.7
    x = 1.0
    while x < W - 1:
        mb.prop(rng.choice(["tree_oak", "tree_linden_b", "tree_poplar", "tree_birch"]), x, H - 1.2, solid=False)
        x += 1.8

    import maps_meadow
    maps_meadow.town_footbridge(mb)               # bridge over the tracks to the North Meadow (no rng)

    mb.spawn = (40, 14)
    for i, d in enumerate(mb.doors):
        DOORS[d["target"]] = (d["x"], d["y"] + 1)
    return mb


# ====================================================================== town: south lane
def south_lane(mb: MapBuilder) -> None:
    """Rows 53..71: allotments, Block 9 and a quiet street along the south edge of town."""
    rng = mb.rng
    W = mb.w
    LANE = 64                                   # north sidewalk row; Block 9's doors open onto it
    mb.rect(2, LANE, W - 4, 1, SIDEWALK)
    mb.rect(2, LANE + 1, W - 4, 2, ASPHALT)
    mb.rect(2, LANE + 3, W - 4, 1, SIDEWALK)
    # connectors from the courtyard, the park and the civic lawn
    mb.line(20, 52, 20, LANE - 1, PATH, 1)
    mb.line(40, 53, 40, LANE - 1, PATH, 2)
    mb.line(102, 54, 102, LANE - 1, PATH, 2)

    # Block 9: communal flat (entrance 1) and Notary Gruzin (entrance 2)
    mb.building("bld_khrush_c", 60, 60, {3: ("interior_kommunalka", 14, 11), 10: ("interior_gruzin", 7, 9)})
    mb.prop("bench_concrete", 58, 63.4)
    mb.prop("trash_urn", 74.4, 63.2)

    # allotments south of the courtyard: cabbages, a shed's worth of junk, a fence
    mb.rect(4, 56, 13, 6, DIRT)
    for yy in range(56, 62, 2):
        for xx in range(5, 16):
            mb.t(xx, yy, MUD)
            mb.prop("crop_cabbage" if xx < 11 else "crop_sunflower", xx, yy, solid=False)
    for x in range(3, 18):
        if x % 4:
            mb.prop("fence_section", x, 62.4, solid=False)
    mb.prop("water_barrel", 17.6, 57)
    mb.prop("crate", 17.4, 59.6)
    mb.mark(3, 55, 16, 9)

    # close the park's south side with a loose row of trees, leaving the path, Gun Store and Como Tap open
    for x in (23,):
        mb.prop(rng.choice(["tree_oak", "tree_linden_b", "tree_birch"]), x + rng.uniform(-0.3, 0.3),
                55.5 + rng.uniform(-0.4, 0.4))
    # Block 11 at the east end: Vika (1), Peter and Morrie (2), Arkady (3)
    mb.building("bld_brick_b", 126, 60, {2: ("interior_vika", 7, 8), 7: ("interior_flat_peter_morrie", 12, 9),
                                        11: ("interior_arkady", 7, 8)})
    mb.prop("bench_concrete", 141.5, 63.4)
    mb.prop("trash_urn", 124.6, 63.2)
    import maps_walter
    for (x, y) in ((84, 58), (92, 61), (112, 59), (120, 62),
                   (143, 59)):
        kind = rng.choice(["tree_oak", "tree_linden_b", "tree_poplar", "tree_birch_b"])
        if (x, y) not in maps_walter.SKIP_TREES:                  # Walter stands there now
            mb.prop(kind, x, y)
    for (x, y) in ((96, 63.4), (116, 63.4)):
        mb.prop("bench_concrete", x, y)
    for x in (10, 28, 46, 64, 82, 100, 118, 136):
        mb.prop("lamp_post", x, LANE + 3.6)
    mb.prop("car_lada_blue", 52, LANE + 1.4, solid=True)
    mb.prop("car_lada_white", 108, LANE + 2.4, solid=True)
    mb.prop("bus_stop", 88, LANE - 0.4, solid=True)
    mb.mark(2, LANE, W - 4, 4)

    # Gun Store on the south lane between the allotments and the central park path (x 26..35, y 59..62)
    import maps_gunshop
    maps_gunshop.grounds(mb)

    # Como Tap corner bar on the south lane, right at the corner of the park path (x 43..56, y 58..62)
    import maps_como_tap
    maps_como_tap.grounds(mb)


# ====================================================================== interiors
def home() -> MapBuilder:
    ax, ay = DOORS["interior_home"]
    mb = room("interior_home", 14, 11, PARQUET, WALL_PAPER, 7, "town_center", ax, ay)
    mb.rect(5, 5, 5, 4, CARPET)
    mb.wall_prop("window_wall", 4.5)
    mb.wall_prop("window_wall", 9.5)
    mb.wall_prop("wall_carpet", 1.9)
    mb.wall_prop("clock_wall", 7)
    mb.wall_prop("picture_landscape", 12)
    mb.prop("plant_pot", 12, 3)
    mb.prop("tv", 7, 3)
    mb.prop("lamp_floor", 10.8, 3)
    mb.prop("fridge", 11.6, 8)
    mb.prop("stove", 10.5, 8)
    return mb


def shop() -> MapBuilder:
    ax, ay = DOORS["interior_shop"]
    mb = room("interior_shop", 20, 10, LINOLEUM, INTWALL, 7, "town_center", ax, ay)
    # Ivan's back room, behind the old east wall: he lives where he works
    mb.rect(13, 3, 1, 6, INTWALL, solid=True)
    mb.t(13, 5, WOODFLOOR, solid=False)
    mb.rect(14, 3, 5, 6, WOODFLOOR)
    mb.prop("bed", 17.4, 5.2)
    mb.readable("desk", 15.4, 8.2,
                "A monitor, the only light in the room. A paused stream: 'WHY THEY STOP TEXTING BACK (PART 9)'. "
                "A sticky note on the bezel: 'L. walks past 13:58 - 14:03.'")
    mb.prop("crate_stack", 17.6, 8.2)
    mb.light(15, 7, radius=40, color=(0.6, 0.75, 1.0), intensity=0.7)
    mb.prop("shelf_goods", 2.5, 3)
    mb.prop("shelf_goods", 10.5, 3)
    mb.wall_prop("poster_sport", 5.5)
    mb.wall_prop("window_wall", 7.5)
    mb.prop("counter", 5.5, 5)
    mb.prop("plant_pot", 12, 7)
    mb.prop("crate_stack", 1.8, 7.2)
    mb.wall_prop("clock_wall", 12)
    mb.light(6, 4, radius=90, color=(1.0, 0.95, 0.85), intensity=0.6)
    return mb


def bar() -> MapBuilder:
    ax, ay = DOORS["interior_bar"]
    mb = room("interior_bar", 29, 12, WOODFLOOR, WALL_WOOD, 8, "town_center", ax, ay)
    # Madame Barbu's private room, through a door at the back of her office
    mb.rect(22, 3, 1, 8, WALL_WOOD, solid=True)
    mb.t(22, 5, PARQUET, solid=False)
    mb.rect(23, 3, 5, 8, PARQUET)
    mb.rect(23, 7, 5, 3, CARPET)
    mb.wall_prop("portrait_horse", 25)
    mb.prop("bed", 26.4, 5.2)
    mb.prop("palm_pot", 23.4, 3.6)
    mb.prop("wardrobe", 26.6, 8.4)
    mb.readable("table", 24.2, 9.6,
                "A dressing table. Where a jewellery box would go there is a grey steel cash box, locked. "
                "Next to it, a photo of a much younger Barbu dealing cards under a sign that says TROIKA.")
    mb.light(25, 6, radius=56, color=(1.0, 0.72, 0.5), intensity=0.7)
    mb.rect(1, 3, 6, 2, PARQUET)
    mb.wall_prop("bottle_shelf", 3.5)
    mb.wall_prop("neon_bar", 7.5)
    mb.wall_prop("neon_casino", 12)
    mb.prop("bar", 2.5, 4)
    mb.prop("bar", 4.5, 4)
    for x in (2, 3.5, 5):
        mb.prop("stool", x, 5.2, solid=False)
    mb.rect(1, 6, 15, 4, CARPET)  # gaming floor
    mb.prop("casino_blackjack_table", 4, 8.2)
    mb.prop("casino_roulette_table", 11.5, 8.2)
    mb.prop("slot_machine", 12.4, 3.6)
    mb.prop("slot_machine", 13.5, 3.6)
    mb.prop("slot_machine", 14.6, 3.6)
    mb.prop("table_round", 9.5, 4.6)
    mb.prop("stool", 8.6, 5.0, solid=False)
    mb.prop("plant_pot", 1.5, 9.5)
    # Madame Barbu's office: back right, panelled partition, the house keeps its books here
    mb.rect(17, 3, 5, 5, PARQUET)
    mb.rect(16, 3, 1, 6, WALL_WOOD, solid=True)
    mb.rect(16, 8, 6, 1, WALL_WOOD, solid=True)
    mb.t(19, 8, PARQUET, solid=False)
    mb.wall_prop("portrait_horse", 19)
    mb.wall_prop("clock_wall", 21)
    mb.prop("desk_barbu", 19, 4.6)
    mb.prop("palm_pot", 17.1, 4)
    mb.prop("ledger_lectern", 17.3, 6.8)
    mb.prop("safe_big", 20.7, 7)
    mb.prop("sofa_velvet", 19, 10.2)
    mb.readable("sign_municipal", 21, 9.6,
                "OFFICE. Madame Barbu. Debts settled, extended, inherited. Knock once. "
                "Knocking twice counts as a second visit.")
    for (x, y) in (3, 5), (12, 5), (5, 9), (11, 9):
        mb.light(x, y, radius=60, color=(1.0, 0.7, 0.45), intensity=0.9)
    mb.light(19, 5, radius=56, color=(1.0, 0.78, 0.5), intensity=0.8)
    return mb


def station_hall() -> MapBuilder:
    ax, ay = DOORS["interior_station"]
    mb = room("interior_station", 24, 12, TILEFLOOR, WALL_TILE, 9, "town_center", ax, ay)
    # stationmaster's quarters off the east end of the hall: Pavel sleeps on the job, properly
    mb.rect(17, 3, 1, 8, WALL_TILE, solid=True)
    mb.t(17, 7, LINOLEUM, solid=False)
    mb.rect(18, 3, 5, 8, LINOLEUM)
    mb.wall_prop("timetable", 20)
    mb.prop("bed", 21.4, 5.2)
    mb.prop("lockers", 19.4, 10.2)
    mb.readable("table", 21.0, 8.2,
                "A uniform jacket on a hanger, brushed. On the table, a pocket watch set to the station clock "
                "and a newspaper photo of Sergei holding up a large carp, cut out carefully along the edges.")
    mb.light(20, 6, radius=56, color=(1.0, 0.92, 0.75), intensity=0.6)
    mb.wall_prop("ticket_window", 4.5)
    mb.wall_prop("ticket_window", 8.5)
    mb.wall_prop("timetable", 13.5)
    mb.wall_prop("clock_wall", 11)
    mb.wall_prop("poster_train", 16)
    mb.prop("station_kiosk", 14, 4)
    mb.prop("bench_station", 5, 7)
    mb.prop("bench_station", 12, 7)
    mb.prop("bench_station", 5, 9)
    mb.prop("bench_station", 12, 9)
    mb.prop("plant_pot", 1.5, 4)
    mb.prop("plant_pot", 16.5, 9)
    mb.prop("trash_urn", 16.5, 5)
    return mb


def factory_floor() -> MapBuilder:
    mb = MapBuilder("interior_pressworks_factory", 32, 20, fill=FACTORY)
    mb.rect(0, 0, 32, 3, WALL_BRICK, solid=True)
    mb.rect(0, 0, 1, 20, WALL_BRICK, solid=True)
    mb.rect(31, 0, 1, 20, WALL_BRICK, solid=True)
    mb.rect(0, 19, 32, 1, WALL_BRICK, solid=True)
    # office partition (top-left)
    mb.rect(1, 8, 7, 1, WALL_PANEL, solid=True)
    mb.rect(8, 3, 1, 6, WALL_PANEL, solid=True)
    mb.rect(1, 3, 7, 5, LINOLEUM)
    mb.t(8, 6, LINOLEUM, solid=False)
    mb.prop("table", 3.5, 5)
    mb.prop("chair", 3.5, 6.2, solid=False)
    mb.prop("lockers", 6, 3)
    mb.wall_prop("poster_work", 2.5)
    # press line with hazard zones
    mb.rect(11, 4, 14, 8, HAZARD)
    mb.rect(12, 5, 12, 6, FACTORY)
    mb.prop("can_press_machine", 14, 7)
    mb.prop("can_press_machine", 21, 7)
    mb.prop("conveyor_belt", 17.5, 10.4)
    mb.prop("switch_console", 25.5, 6)
    mb.prop("warning_tripod", 11, 12.5, solid=False)
    # back wall dressing
    mb.wall_prop("pipes_wall", 14)
    mb.wall_prop("pipes_wall", 22)
    mb.wall_prop("wall_fan", 27)
    mb.wall_prop("poster_work", 10)
    mb.wall_prop("wall_fan", 18)
    # stock + workshop
    mb.prop("workbench", 27.5, 9)
    mb.prop("can_pallet", 7, 16)
    mb.prop("can_pallet", 9, 16)
    mb.prop("can_pallet", 25, 16)
    mb.prop("crate_stack", 28.5, 16.5)
    mb.prop("forklift", 27.5, 13.5)
    mb.prop("barrels", 2, 12)
    mb.prop("scrap_heap", 29, 12.5)
    # packing line: cans ride south from the presses to the pallets
    mb.prop("conveyor_belt", 13.5, 15)
    mb.prop("conveyor_belt", 22.5, 15)
    mb.prop("workbench", 3.5, 15.5)
    mb.prop("lockers", 30, 3)
    # exits
    for x, (sx, sy) in ((16, (40, 23)), (4, (33, 23))):
        mb.t(x, 19, DOOR, solid=True)
        mb.doors.append({"x": x, "y": 19, "target": "pressworks", "spawnX": sx, "spawnY": sy})
        mb.prop("doormat", x, 18, solid=False)
    mb.spawn = (16, 17)
    for (x, y) in ((6, 6), (14, 9), (21, 9), (27, 11), (16, 15), (5, 14)):
        mb.light(x, y, radius=80, color=(0.85, 0.95, 1.0), intensity=0.8)
    return mb


# ====================================================================== pressworks
def pressworks() -> MapBuilder:
    W, H = 64, 40
    mb = MapBuilder("pressworks", W, H, fill=GRAVEL, seed=11)
    rng = mb.rng
    mb.rect(0, 0, W, 2, GRASS, solid=True)
    mb.rect(0, 2, W, 5, GRAVEL)
    mb.rect(0, 3, W, 1, RAIL)
    mb.rect(0, 5, W, 1, RAIL)
    mb.solid(0, 2, W, 5)
    mb.rect(6, 7, 20, 1, PLATFORM)
    mb.prop("platform_canopy", 16, 7.4, solid=False)
    mb.prop("station_kiosk", 11, 7)
    mb.prop("bench_concrete", 21, 7)
    mb.prop("lamp_post", 7, 7)
    mb.prop("lamp_post", 25, 7)
    for x in range(0, W, 2):
        mb.prop("fence_concrete", x + 0.5, 1, solid=False)

    # roads
    mb.rect(10, 8, 4, 32, ASPHALT)
    mb.rect(0, 23, W, 4, ASPHALT)
    mb.rect(14, 8, 50, 1, SIDEWALK)
    mb.prop("gas_pipe_arch", 12, 14.5, solid=False)

    # factory hall + office + boiler house
    mb.building("bld_factory", 30, 16, {10: ("interior_pressworks_factory", 16, 18),
                                         3: ("interior_pressworks_factory", 4, 18)})
    mb.rect(30, 9, 20, 7, GRAVEL)
    mb.building("bld_factory_office", 16, 18, {2: ("interior_factory_office", 4, 8)})
    mb.rect(16, 21, 8, 2, SIDEWALK)
    mb.readable("sign_municipal", 27, 22, "Pressworks No. 3. Cans for the whole republic. Hard hats required.")
    mb.building("bld_boilerhouse", 53, 17, {})
    mb.prop("smokestack_tall", 59.5, 20.5)
    mb.prop("smokestack_tall", 51, 14)
    mb.prop("boiler_tank", 57, 14)
    mb.prop("pipe_rack", 27, 14.5)
    mb.prop("transformer", 22, 12)

    # loading yard (south)
    mb.rect(30, 27, 30, 10, PLAZA)  # concrete slab yard
    mb.rect(14, 27, 16, 10, GRAVEL)
    mb.prop("loading_crane", 44, 33.5, solid=False)
    mb.prop("container_blue", 36, 31)
    mb.prop("container_rust", 52, 31)
    mb.prop("container_blue", 52, 35.5)
    mb.prop("can_pallet", 41, 29)
    mb.prop("can_pallet", 43, 29)
    mb.prop("can_pallet", 45, 29)
    mb.prop("forklift", 47, 30)
    mb.prop("crate_stack", 33, 35)
    mb.prop("barrels", 57.5, 28.5)
    mb.prop("barrels", 31.5, 28.5)
    mb.prop("tire_stack", 58, 34)
    mb.prop("crate", 39, 36)
    mb.prop("crate", 40.2, 36.3)
    mb.prop("tire_stack", 16, 29)
    mb.prop("scrap_heap", 20, 33)
    mb.prop("scrap_heap", 25, 31)
    mb.prop("warning_tripod", 28, 28, solid=False)
    mb.prop("car_lada_white", 18, 25.2, solid=True)
    mb.prop("car_lada_blue", 54, 23.4, solid=True)
    for x in (6, 22, 38, 54):
        mb.prop("lamp_post", x, 26.6)

    # break the gravel up: worn dirt tracks and weedy patches
    for (cx, cy, rx, ry, tile) in ((22, 12, 5, 2.5, PATH), (40, 11, 6, 2, PATH), (58, 10, 3, 2, GRASS),
                                   (20, 30, 4, 3, PATH), (17, 35, 3, 1.5, GRASS), (28, 35, 2.5, 1.5, GRASS),
                                   (34, 12, 3, 1.5, GRASS), (61, 32, 2, 4, GRASS), (48, 9.5, 2, 1, GRASS)):
        mb.blob(cx, cy, rx, ry, tile, jitter=0.35, only=(GRAVEL,))
    # west: weedy lot + birches
    mb.rect(2, 8, 8, 15, GRASS)
    mb.rect(2, 27, 8, 11, GRASS)
    mb.blob(5, 32, 3, 3, MUD)
    for (x, y) in ((3, 11), (6, 14), (3, 18), (7, 20.5), (4, 29), (7, 35)):
        mb.prop(rng.choice(["tree_birch", "tree_birch_b", "tree_poplar"]), x, y)
    for _ in range(50):
        x, y = rng.randrange(2, W - 2), rng.randrange(8, H - 2)
        if mb.get(x, y) in (GRASS, GRAVEL, PLAZA) and (x, y) not in mb.reserved:
            mb.prop(rng.choice(["weed_dry", "weed_clump"]), x, y, solid=False)

    # perimeter: concrete fence south, trees west/east
    mb.solid(0, H - 2, W, 2)
    for x in range(0, W, 2):
        mb.prop("fence_concrete", x + 0.5, H - 2, solid=False)
    mb.solid(0, 7, 2, H - 7); mb.solid(W - 2, 7, 2, H - 7)
    y = 8.0
    while y < H - 2:
        mb.prop("tree_poplar", 0.6, y, solid=False)
        mb.prop("tree_poplar", W - 1.6, y, solid=False)
        y += 2.2
    mb.spawn = (13, 9)
    return mb


# ====================================================================== beach
def beach() -> MapBuilder:
    W, H = 48, 44
    mb = MapBuilder("beach", W, H, fill=SAND, seed=13)
    rng = mb.rng
    mb.rect(0, 0, W, 2, GRASS, solid=True)
    mb.rect(0, 2, W, 5, GRAVEL)
    mb.rect(0, 3, W, 1, RAIL)
    mb.rect(0, 5, W, 1, RAIL)
    mb.solid(0, 2, W, 5)
    mb.rect(14, 7, 20, 1, PLATFORM)
    mb.prop("platform_canopy", 24, 7.4, solid=False)
    mb.prop("station_kiosk", 28, 7)
    mb.prop("bench_concrete", 18, 7)
    mb.prop("lamp_post", 15, 7)
    mb.prop("lamp_post", 33, 7)
    # dunes
    mb.rect(0, 8, W, 4, GRASS)
    for i in range(W):
        mb.rect(i, 11 + rng.choice((0, 0, 1)), 1, 1, GRASS)
    mb.blob(6, 9.5, 5, 2, TALLGRASS)
    mb.blob(40, 10, 6, 2, TALLGRASS)
    mb.line(24, 8, 24, 13, PATH, 2)
    # sea
    mb.rect(0, 24, W, H - 24, WATER, solid=True)
    for i in range(W):
        mb.rect(i, 23, 1, 1, WATER if rng.random() < 0.35 else SAND, solid=None)
    for x in range(W):
        if mb.get(x, 23) == WATER:
            mb.solid(x, 23)
    # fishing pier: long walkway out to a wide end platform (fishing spot, see fishing.json)
    mb.rect(30, 21, 2, 11, DOCK, solid=False)
    mb.rect(27, 32, 8, 3, DOCK, solid=False)
    mb.prop("crate", 28, 32)
    mb.prop("barrels", 34, 32)
    mb.prop("rowboat", 34.5, 27.5, solid=False)
    # beach life
    mb.building("bld_pavilion", 6, 13, {1: ("interior_pavilion", 4, 8)})
    mb.prop("table_round", 6.5, 17)
    mb.prop("table_round", 10, 17)
    for (x, y, k) in ((15, 16, "beach_umbrella"), (21, 18, "beach_umbrella_b"), (38, 16, "beach_umbrella"),
                      (43, 19, "beach_umbrella_b")):
        mb.prop(k, x, y)
        mb.prop("lounger", x + 1.4, y + 1.2, solid=False)
    mb.prop("lifeguard_tower", 27, 17)
    mb.prop("trash_urn", 12, 15)
    for (x, y) in ((2, 22.5), (46, 22.4), (18, 22.6)):
        mb.prop("reeds", x, y, solid=False)
    for (x, y) in ((2, 13), (45, 13), (35, 9.5), (12, 9.5)):
        mb.prop(rng.choice(["bush_a", "bush_b", "tree_pine"]), x, y)
    mb.solid(0, 8, 1, H); mb.solid(W - 1, 8, 1, H)
    for y in (9.0, 12.0, 15.0, 18.0, 21.0):
        mb.prop("tree_pine", 0.4, y, solid=False)
        mb.prop("tree_pine", W - 1.4, y, solid=False)
    mb.spawn = (24, 9)
    return mb


# ====================================================================== farm
def farm() -> MapBuilder:
    W, H = 48, 32
    mb = MapBuilder("farm", W, H, fill=GRASS, seed=17)
    rng = mb.rng
    mb.rect(0, 0, W, 2, GRASS, solid=True)
    mb.rect(0, 2, W, 5, GRAVEL)
    mb.rect(0, 3, W, 1, RAIL)
    mb.rect(0, 5, W, 1, RAIL)
    mb.solid(0, 2, W, 5)
    mb.rect(14, 7, 20, 1, PLATFORM)
    mb.prop("platform_canopy", 24, 7.4, solid=False)
    mb.prop("station_kiosk", 28, 7)
    mb.prop("lamp_post", 15, 7)
    mb.prop("lamp_post", 33, 7)
    mb.line(24, 8, 24, 28, PATH, 2)
    mb.line(4, 18, 46, 18, DIRT, 2)
    # homestead
    mb.building("bld_farmhouse", 5, 11, {3: ("interior_farmhouse", 7, 8)})
    mb.building("bld_shed", 14, 12, {})
    mb.rect(14, 15, 6, 2, DIRT)
    mb.prop("tractor", 12, 17.5)
    mb.prop("well", 3, 16)
    mb.prop("water_tower", 21.5, 14.5)
    mb.prop("haystack", 4, 22)
    mb.prop("haystack", 7, 24)
    mb.prop("scrap_heap", 18.5, 21)
    mb.prop("barrels", 21, 17)
    for x in range(3, 22, 1):
        if x % 4: mb.prop("fence_section", x, 20.2, solid=False)
    # fields
    for (fx, fy, fw, fh, crop) in ((27, 10, 9, 6, "crop_cabbage"), (37, 10, 9, 6, "crop_sunflower"),
                                   (27, 21, 9, 7, "crop_corn"), (37, 21, 9, 7, "crop_cabbage")):
        mb.rect(fx, fy, fw, fh, DIRT)
        for yy in range(fy, fy + fh, 2):
            for xx in range(fx, fx + fw):
                mb.t(xx, yy, MUD)
                mb.prop(crop, xx, yy, solid=False)
    mb.prop("scarecrow", 41, 13)
    mb.prop("haystack", 44, 18.2)
    for (x, y) in ((2, 9), (11, 9), (2, 27), (10, 28), (16, 26), (45, 8.5)):
        mb.prop(rng.choice(["tree_oak", "tree_linden_b", "tree_poplar"]), x, y)
    mb.blob(12, 26, 4, 2.5, TALLGRASS)
    mb.solid(0, 8, 1, H); mb.solid(W - 1, 8, 1, H); mb.solid(0, H - 1, W, 1)
    x = 0.5
    while x < W:
        mb.prop(rng.choice(["tree_oak", "tree_poplar", "tree_linden_b"]), x, H - 1.1, solid=False)
        x += 2.0
    for y in (10.0, 14.0, 18.0, 22.0, 26.0):
        mb.prop("tree_poplar", 0.4, y, solid=False)
        mb.prop("tree_poplar", W - 1.4, y, solid=False)
    import maps_chipotle
    maps_chipotle.farm_yard(mb)                    # Sergei's hens (after the random draws above)
    mb.spawn = (24, 9)
    return mb


def generate():
    built = [town()]
    built += [home(), shop(), bar(), station_hall(), factory_floor(), pressworks(), beach(), farm()]
    import maps_gunshop
    built.append(maps_gunshop.interior(DOORS))
    import maps_como_tap
    built.append(maps_como_tap.interior(DOORS))
    import maps_story
    built += maps_story.generate(DOORS)
    import maps_moscow
    built += maps_moscow.generate()
    import maps_recwell
    built.append(maps_recwell.interior(DOORS))
    import maps_walter
    built += maps_walter.generate(DOORS)
    import maps_chipotle
    built += maps_chipotle.generate()
    import maps_homes
    built += maps_homes.generate([m for m in built if not m.id.startswith("interior_")])
    import maps_meadow
    built += maps_meadow.generate()
    for mb in built:
        mb.write()
    return built


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from preview_map import render
    built = generate()
    outdir = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp")
    for mb in built:
        render(mb.id, outdir / f"map_{mb.id}.png")
    print("maps:", [m.id for m in built])
    print("doors:", DOORS)
