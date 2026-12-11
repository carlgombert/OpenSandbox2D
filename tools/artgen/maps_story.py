"""Story maps (docs/story.md): the civic quarter east of the town centre, its interiors,
the Hillside Cemetery and the Terminus customs post. Called from maps.py.

Coordinates are tiles. Buildings: footprint top-left; sprites rise north of it.
"""
from __future__ import annotations

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, T, room

CIVIC_X0 = 80          # first column of the civic quarter (town grew east from 80 to 148)
STORY_DOORS: dict[str, tuple[int, int]] = {}


# ====================================================================== town: civic quarter
def civic_quarter(mb: MapBuilder) -> None:
    rng = mb.rng
    x0 = CIVIC_X0

    # --- Block 4: a five-storey panel block with the clothes shop and the barber on the ground floor.
    mb.rect(x0, 20, 17, 1, SIDEWALK)
    mb.building("bld_khrush_shops", x0 + 2, 16, {2: ("interior_clothes", 7, 8), 11: ("interior_barber", 6, 8)})
    mb.prop("lamp_post", x0 + 1, 20.6)
    mb.prop("lamp_post", x0 + 15.6, 20.6)
    mb.prop("trash_urn", x0 + 6.2, 20)
    mb.prop("bench_concrete", x0 + 11.6, 20.2)
    mb.readable("sign_municipal", x0 + 14.4, 20,
                "Block 4. Ground floor: CLOTHES, open 10:00 to 19:00, and BARBER, open 8:00 to 17:00. "
                "Residents' entrance in the middle.")
    mb.mark(x0, 20, 17, 2)

    # --- monument square
    sx0, sx1 = x0 + 17, x0 + 30
    mb.rect(sx0, 9, sx1 - sx0, 12, PLAZA)
    mb.rect(sx0 + 2, 11, sx1 - sx0 - 4, 8, COBBLE)
    mb.rect(sx0 + 4, 13, sx1 - sx0 - 8, 5, PLAZA)
    mb.prop("monument_tractor", (sx0 + sx1) / 2 - 0.5, 16.6)
    mb.readable("sign_municipal", sx0 + 2.5, 10,
                "The Tractor That Waited. It waited for spare parts from 1974 to 1981, then for a driver. "
                "It is still waiting. Please do not climb the tractor.")
    for (x, y) in ((sx0 + 1, 10), (sx1 - 2, 10), (sx0 + 1, 19.5), (sx1 - 2, 19.5)):
        mb.prop("tree_spruce", x + 0.5, y)
    for y in (12.5, 16.5):
        mb.prop("bench_concrete", sx0 + 2.5, y)
        mb.prop("bench_concrete", sx1 - 3.5, y)
    mb.prop("street_clock", sx1 - 1.5, 13)
    mb.prop("lamp_post", sx0 + 4.5, 20.6)
    mb.prop("lamp_post", sx1 - 5.5, 20.6)
    mb.prop("planter_concrete", sx0 + 3.5, 19)
    mb.prop("planter_concrete", sx1 - 4.5, 19)
    mb.mark(sx0, 9, sx1 - sx0, 13)

    # --- depot + lost property (east end, against the line)
    dx = x0 + 31
    mb.rect(dx - 1, 16, 16, 5, GRAVEL)
    mb.rect(dx - 1, 20, 16, 1, SIDEWALK)
    mb.building("bld_depot", dx, 11, {12: ("interior_lost_property", 7, 8)})
    mb.prop("buffer_stop", dx + 2.5, 16.5)
    mb.prop("buffer_stop", dx + 6.5, 16.5)
    mb.prop("barrels", dx + 9, 17.5)
    mb.prop("crate_stack", dx + 10.5, 19)
    mb.prop("tire_stack", dx + 0.5, 19.5)
    mb.prop("signal_light", dx + 14, 16)
    mb.mark(dx - 1, 16, 16, 5)

    # --- administration building (south of the street) with its front plaza
    ax = x0 + 14
    mb.rect(x0 + 10, 27, 24, 6, GRASS)
    mb.building("bld_admin", ax, 33, {8: ("interior_admin", 11, 10)})
    mb.rect(x0 + 8, 37, 28, 7, PLAZA)
    mb.rect(ax + 6, 37, 5, 7, COBBLE)
    for x in (ax - 4, ax + 19):                                    # side walks round the building
        mb.rect(x, 27, 2, 10, SIDEWALK)
    for (x, y) in ((ax + 2, 38), (ax + 5, 38), (ax + 11, 38), (ax + 14, 38)):
        mb.prop("flagpole", x, y)
    for (x, y) in ((x0 + 9, 39), (x0 + 9, 43), (x0 + 34, 39), (x0 + 34, 43), (ax - 1, 30), (ax + 17, 30)):
        mb.prop("tree_spruce", x + 0.5, y)
    mb.prop("board_honor", ax + 2.5, 42.6)
    mb.readable("sign_municipal", ax + 14, 42.6,
                "Administration. Notary: by appointment. Stamps: by queue. Forms: by form. "
                "Lost stamps: please enquire at Stamps.")
    for x in (ax + 0.5, ax + 15):
        mb.prop("bench_concrete", x, 41)
    mb.prop("lamp_post", ax + 4, 43.6)
    mb.prop("lamp_post", ax + 12, 43.6)
    mb.mark(x0 + 8, 27, 28, 17)

    # --- family planning clinic (south of the street, west of the administration)
    cx = x0 + 1
    mb.rect(x0, 27, 10, 3, GRASS)
    mb.building("bld_clinic", cx, 31, {4: ("interior_clinic", 8, 9)})
    mb.rect(x0, 35, 10, 2, SIDEWALK)
    mb.rect(cx + 3, 35, 3, 2, PLAZA)
    mb.prop("bench_concrete", cx + 1, 36.2)
    mb.prop("planter_concrete", cx + 7.5, 36)
    mb.readable("sign_municipal", cx + 6.4, 36.4,
                "Planned Parenthood. Free, confidential consultations. Walk-ins welcome. "
                "No form required, which is a first for this street.")
    mb.prop("lamp_post", x0 + 1.4, 39.4)     # lights the lawn in front of the steps (the Instagram Notes picket)
    mb.prop("bush_lilac", x0 + 0.6, 29)
    mb.prop("bush_a", x0 + 8.6, 29.2)
    mb.mark(x0, 27, 10, 10)

    # --- the Town Aquarium and its forecourt (maps_aquarium.py)
    import maps_aquarium
    maps_aquarium.grounds(mb)

    # --- south-east: a quiet lawn of lindens and a path to nowhere in particular
    mb.line(ax + 8, 44, ax + 8, 50, PATH, 2)                     # stops at the lawn path; the RecWell is south
    mb.line(x0 + 14, 49, x0 + 44, 49, PATH, 2)                   # starts at the alley beside Walter Library
    import maps_walter
    for (x, y) in ((x0 + 3, 45), (x0 + 60, 51), (x0 + 63, 45), (x0 + 45, 53),
                   (x0 + 11, 53), (x0 + 33, 55), (x0 + 36, 52), (x0 + 5, 53)):
        kind = rng.choice(["tree_oak", "tree_linden_b", "tree_birch", "tree_poplar"])
        if (x, y) not in maps_walter.SKIP_TREES:                  # Walter's roof is there now
            mb.prop(kind, x, y)
    for (x, y) in ((x0 + 18, 47.6), (x0 + 30, 47.6)):
        mb.prop("bench_concrete", x, y)
    mb.prop("bush_lilac", x0 + 23, 46)
    mb.prop("bush_a", x0 + 62, 42.6)

    # --- bread kiosk in the old courtyard (west side): Dusya's stall
    mb.prop("kiosk_bread", 19.5, 47)
    mb.mark(18, 45, 4, 3)


# ====================================================================== interiors
def clinic_interior() -> MapBuilder:
    ax, ay = STORY_DOORS["interior_clinic"]
    mb = room("interior_clinic", 18, 11, TILEFLOOR, WALL_TILE, 8, "town_center", ax, ay)
    # exam room, right, behind a partition with a curtain gap
    mb.rect(12, 3, 1, 5, WALL_TILE, solid=True)
    mb.rect(12, 7, 5, 1, WALL_TILE, solid=True)
    mb.t(14, 7, TILEFLOOR, solid=False)
    mb.prop("exam_bed", 14.5, 4.4)
    mb.prop("cabinet_medical", 16.1, 6.2)
    mb.prop("scale_medical", 13.4, 6.0)
    mb.prop("privacy_screen", 14.5, 8.6, solid=False)
    mb.wall_prop("poster_clinic_plan", 14.5)
    # waiting room and reception
    mb.wall_prop("poster_clinic_ask", 2.5)
    mb.wall_prop("window_wall", 5.5)
    mb.wall_prop("clock_wall", 8)
    # behind reception: the STAFF ONLY door that has always been there and never opened (Instagram Notes;
    # content/story/locks.json keeps it shut until clinic_back_unlocked)
    mb.wall_prop("door_staff", 10)
    mb.t(10, 2, DOOR, solid=True)
    mb.doors.append({"x": 10, "y": 2, "target": "interior_clinic_back", "spawnX": 6, "spawnY": 6})
    mb.prop("clinic_reception", 7, 4.6)
    mb.prop("water_cooler", 1.6, 4)
    mb.prop("brochure_rack", 10.6, 4.2)
    for y in (6.6, 8.6):
        mb.prop("bench_station", 3.4, y)
    mb.prop("plant_pot", 1.6, 9.4)
    mb.readable("sign_municipal", 10.6, 9.2,
                "Welcome. Everything said in this building stays in this building. "
                "The nurse asks that you also leave the tractor jokes outside.")
    for (x, y) in ((4, 5), (8, 6), (14, 5)):
        mb.light(x, y, radius=80, color=(0.92, 1.0, 0.96), intensity=0.7)
    return mb


def clinic_back_room() -> MapBuilder:
    """The clinic's STAFF ONLY back room: a steel cloning pod, a lab desk with the sperm mug, a filing
    cabinet, cold green light. Exit returns to just below the STAFF ONLY door."""
    mb = room("interior_clinic_back", 12, 8, TILEFLOOR, WALL_TILE, 6, "interior_clinic", 10, 3)
    mb.wall_prop("poster_clinic_plan", 2.5)
    mb.wall_prop("clock_wall", 9.5)
    mb.prop("clone_pod", 6, 4.3)
    mb.prop("lab_desk", 9.2, 4.2)
    mb.prop("cabinet_medical", 1.8, 4.4)
    mb.prop("water_cooler", 1.6, 6.3)
    for (x, y) in ((6, 4), (3, 5), (9, 5)):
        mb.light(x, y, radius=70, color=(0.62, 1.0, 0.78), intensity=0.85)
    return mb


def barber_interior() -> MapBuilder:
    """Arkady's barber shop, Block 4: two chairs at the mirrors, the basin, a hood dryer, a waiting bench.
    The left chair is the one you sit in (content/data/look_shops.json)."""
    ax, ay = STORY_DOORS["interior_barber"]
    mb = room("interior_barber", 12, 10, TILEFLOOR, WALL_TILE, 6, "town_center", ax, ay)
    mb.wall_prop("sign_barber", 1.5)
    mb.wall_prop("barber_mirror", 4)
    mb.wall_prop("barber_mirror", 7.5)
    mb.wall_prop("clock_wall", 10)
    mb.wall_prop("barber_pole_wall", 9.2)
    mb.prop("barber_chair", 4, 4.6)
    mb.prop("barber_chair", 7.5, 4.6)
    mb.prop("barber_basin", 10.2, 4.4)
    mb.prop("hair_dryer", 1.6, 5.4)
    mb.prop("bench_station", 2.4, 8.4)
    mb.prop("plant_pot", 10.6, 8.4)
    mb.readable("sign_municipal", 9.4, 8.2,
                "PRICE LIST. Shave 8. Short cut 12. Long, bun 15. Bob 20. Pompadour 25. Perm 30. Mohawk 40. "
                "Colour from 20. Sit in the chair by the window. - A.")
    for (x, y) in ((4, 5), (8, 5), (2, 7)):
        mb.light(x, y, radius=72, color=(0.95, 0.98, 1.0), intensity=0.65)
    return mb


def clothes_interior() -> MapBuilder:
    """Vika's clothes shop, Block 4: rails, mannequins, shelves of knitwear and the fitting booth."""
    ax, ay = STORY_DOORS["interior_clothes"]
    mb = room("interior_clothes", 14, 10, PARQUET, WALL_PAPER, 7, "town_center", ax, ay)
    mb.rect(4, 5, 6, 3, CARPET)
    mb.wall_prop("sign_clothes", 3)
    mb.wall_prop("window_wall", 6.5)
    mb.wall_prop("poster_sport", 9)
    mb.prop("fitting_booth", 11.6, 5.0)
    mb.prop("mirror_tall", 9.4, 4.4)
    mb.prop("shelf_knitwear", 2.0, 4.6)
    mb.prop("clothes_rail", 5.2, 6.6)
    mb.prop("clothes_rail_b", 8.4, 6.6)
    mb.prop("mannequin_coat", 1.2, 7.4)
    mb.prop("mannequin_dress", 3.0, 8.4)
    mb.prop("mannequin_suit", 12.4, 8.4)
    mb.prop("counter", 10.0, 8.6)
    mb.readable("sign_municipal", 4.6, 4.2,
                "Handwritten in silver marker: NO REFUNDS. NO JUST LOOKING. Fitting booth at the back, pull the curtain hard. - V.")
    for (x, y) in ((3, 5), (7, 6), (11, 6)):
        mb.light(x, y, radius=72, color=(1.0, 0.86, 0.92), intensity=0.6)
    return mb


def lena_interior() -> MapBuilder:
    """Apartment 15, Block 7: Lena works early shifts. Blackout curtains, three alarm clocks, the timetable."""
    ax, ay = STORY_DOORS["interior_lena"]
    mb = room("interior_lena", 14, 11, PARQUET, WALL_PAPER, 7, "town_center", ax, ay)
    mb.rect(1, 6, 4, 3, CARPET)
    mb.wall_prop("window_wall", 3)
    mb.wall_prop("timetable", 8.2)
    mb.wall_prop("clock_wall", 10.2)
    mb.wall_prop("poster_train", 11.5)
    mb.prop("bed", 2.6, 5.2)
    mb.prop("wardrobe", 5.4, 3.6)
    mb.prop("lamp_floor", 1.4, 3)
    mb.readable("table", 10, 6.2,
                "A note on the table, in very neat handwriting: 'Early shift. If you are the new neighbour: "
                "welcome. If you are the new neighbour with a drill: no.' Beside it, three alarm clocks.")
    mb.prop("chair", 9, 6.4, solid=False)
    mb.prop("chair", 11.2, 6.4, solid=False)
    mb.prop("stove", 11.1, 3.4)
    mb.prop("fridge", 12.4, 3.6)
    mb.prop("coat_rack_full", 12.4, 8.8)
    mb.prop("plant_pot", 1.5, 8.8)
    mb.light(2, 4, radius=60, color=(1.0, 0.82, 0.55), intensity=0.6)
    mb.light(10, 5, radius=70, color=(1.0, 0.9, 0.7), intensity=0.6)
    return mb


def admin_interior() -> MapBuilder:
    ax, ay = STORY_DOORS["interior_admin"]
    mb = room("interior_admin", 22, 12, LINOLEUM, WALL_PANEL, 11, "town_center", ax, ay)
    # notary's office, right, partitioned
    mb.rect(16, 3, 5, 5, PARQUET)
    mb.rect(15, 3, 1, 6, WALL_WOOD, solid=True)
    mb.rect(15, 8, 6, 1, WALL_WOOD, solid=True)
    mb.t(18, 8, PARQUET, solid=False)
    mb.prop("desk_office", 18, 4.8)
    mb.prop("filing_cabinet", 20.4, 6.8)
    mb.prop("flag_stand", 16.4, 4.6, solid=False)
    mb.wall_prop("window_notary", 18)
    # public hall: three hatches on the back wall, a clerk's stamp desk, queue benches
    mb.wall_prop("window_stamps", 3.5)
    mb.wall_prop("window_forms", 7)
    mb.wall_prop("portrait_tractor", 10.5)
    mb.wall_prop("clock_wall", 13)
    mb.prop("stamp_desk", 5, 4.8)
    mb.prop("queue_machine", 9.2, 3.8)
    mb.prop("coat_rack_full", 13.4, 4.4)
    for y in (7, 9):
        mb.prop("bench_station", 5, y)
        mb.prop("bench_station", 11, y)
    mb.prop("filing_cabinet", 1.6, 3.8)
    mb.prop("filing_cabinet", 2.6, 3.8)
    mb.prop("plant_pot", 1.6, 9.6)
    mb.prop("plant_pot", 20.4, 9.6)
    mb.readable("sign_municipal", 14, 10,
                "Queue rules. 1. Take a number. 2. Wait for your number. 3. If your number is called "
                "while you are reading this sign, take a new number.")
    for (x, y) in ((5, 5), (10, 8), (18, 5)):
        mb.light(x, y, radius=80, color=(0.92, 0.98, 1.0), intensity=0.7)
    return mb


def lost_property_interior() -> MapBuilder:
    ax, ay = STORY_DOORS["interior_lost_property"]
    mb = room("interior_lost_property", 14, 10, LINOLEUM, WALL_BRICK, 7, "town_center", ax, ay)
    mb.wall_prop("umbrella_wall", 3.5)
    mb.wall_prop("umbrella_wall", 10)
    mb.readable("counter_lost", 7, 5,
                "LOST PROPERTY. Ring the bell for attention. Nobody will come, but it is a nice bell. "
                "Logbook, latest entry: 'small iron umbrella (heavy, does not open)'.")
    mb.prop("shelf_lost", 2.2, 8.2)
    mb.prop("shelf_lost", 11.8, 8.2)
    mb.prop("umbrella_pile", 3.2, 4.6)
    mb.prop("umbrella_stand", 11, 4.4)
    mb.prop("umbrella_stand", 12.4, 4.6)
    mb.prop("suitcase_stack", 9.6, 4.4)
    mb.prop("coat_rack_full", 5, 8.6, solid=True)
    mb.light(7, 5, radius=70, color=(1.0, 0.92, 0.75), intensity=0.6)
    return mb


# ====================================================================== cemetery
def cemetery() -> MapBuilder:
    W, H = 48, 38
    mb = MapBuilder("cemetery", W, H, fill=GRASS, seed=31)
    rng = mb.rng
    # rail line + halt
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
    mb.readable("sign_municipal", 19, 7, "Hillside Cemetery halt. Trains stop here on request. Request quietly.")
    for x in range(0, W, 2):
        mb.prop("fence_concrete", x + 0.5, 1, solid=False)
    mb.line(24, 8, 24, 12, PATH, 2)

    # whitewashed wall with the gate
    for x in range(1, W - 1, 2):
        if 21 <= x <= 26:
            continue
        mb.prop("cemetery_wall", x + 0.5, 11.6, solid=True)
    mb.solid(1, 11, 20, 1); mb.solid(27, 11, W - 28, 1)
    mb.prop("cemetery_gate", 24, 12.4, solid=False)
    mb.solid(21, 12, 1, 1); mb.solid(26, 12, 1, 1)

    # paths: main avenue to the chapel, cross alleys between the rows
    mb.line(24, 12, 24, 34, PATH, 2)
    for y in (17, 24, 31):
        mb.line(3, y, 44, y, PATH, 1)
    mb.blob(10, 35, 6, 2, TALLGRASS)
    mb.blob(40, 14, 4, 2, TALLGRASS)

    # chapel at the head of the avenue, the caretaker's hut by the wall
    mb.building("bld_chapel", 31, 20)    # the chapel is locked (Gleb has the key)
    mb.building("bld_hut", 3, 13, {2: ("interior_hut", 5, 7)})
    mb.prop("water_barrel", 8, 15.5)
    mb.prop("bench_concrete", 9.5, 17.6)
    mb.prop("crate", 2.5, 16.6)

    # family plots in loose rows
    kinds = ["grave_plot_blue", "grave_plot_green", "grave_plot_silver", "grave_plot_blue_b", "grave_plot_green_b"]
    spots = [(5, 21), (9, 21), (13, 21), (18, 21), (5, 28), (9, 28), (13, 28), (18, 28.5),
             (30, 28), (34.5, 28), (39, 28), (43, 28.2), (40, 21.5), (44, 21), (5, 35), (14, 35.2), (31, 35), (40, 35)]
    for i, (x, y) in enumerate(spots):
        mb.prop(kinds[(i * 3 + int(x)) % len(kinds)], x, y)

    # Grisha, three times: three corners, three different men
    mb.readable("grave_grisha_magician", 9, 15.4,
                "GRIGORY VALKOV. MAGICIAN. 'He was here a moment ago.' Fresh flowers. Nobody saw who left them.")
    mb.readable("grave_grisha_chess", 43.5, 15.4,
                "G. VALKOV. GRANDMASTER. Carved below the knight: 'Lost on purpose. Every time.'")
    mb.readable("grave_grisha_plain", 22, 35.4,
                "G. V. No dates. Someone polishes this stone every morning. Someone has left sunglasses on it.")
    for (x, y) in ((8, 16.2), (44, 16.1), (21, 36.1)):
        mb.prop("wreath", x, y, solid=False)

    # birches and lilac, crows on the wall
    for (x, y) in ((2, 19), (16, 25), (27, 15), (45, 25), (20, 32), (36, 33), (2, 31), (46, 32), (28, 31.5)):
        mb.prop(rng.choice(["tree_birch", "tree_birch_b", "tree_birch"]), x, y)
    for (x, y) in ((15, 15), (38, 15), (11, 32), (34, 22.5)):
        mb.prop("bush_lilac", x, y)
    for (x, y) in ((6, 10.6), (17, 10.4), (33, 10.6), (40, 10.4)):
        mb.prop("crow", x, y, solid=False)
    for _ in range(40):
        x, y = rng.randrange(2, W - 2), rng.randrange(13, H - 2)
        if mb.get(x, y) == GRASS and (x, y) not in mb.reserved:
            mb.prop(rng.choice(["weed_clump", "weed_dry"]), x + rng.uniform(-0.3, 0.3), y, solid=False)
    # borders
    mb.solid(0, 8, 1, H); mb.solid(W - 1, 8, 1, H); mb.solid(0, H - 1, W, 1)
    x = 0.5
    while x < W:
        mb.prop(rng.choice(["tree_birch", "tree_poplar", "tree_birch_b"]), x, H - 1.1, solid=False)
        x += 2.1
    for y in (13.0, 18.0, 23.0, 28.0, 33.0):
        mb.prop("tree_poplar", 0.4, y, solid=False)
        mb.prop("tree_poplar", W - 1.4, y, solid=False)
    mb.spawn = (24, 9)
    return mb


# ====================================================================== terminus
def terminus() -> MapBuilder:
    W, H = 48, 36
    mb = MapBuilder("terminus", W, H, fill=GRASS, seed=37)
    rng = mb.rng
    END = 40                                  # the line ends here
    mb.rect(0, 0, W, 2, GRASS, solid=True)
    mb.rect(0, 2, END + 2, 5, GRAVEL)
    mb.rect(0, 3, END, 1, RAIL)
    mb.rect(0, 5, END, 1, RAIL)
    mb.solid(0, 2, END + 2, 5)
    mb.prop("buffer_stop", END + 0.4, 3.4)
    mb.prop("buffer_stop", END + 0.4, 5.4)
    mb.rect(14, 7, 22, 1, PLATFORM)
    mb.prop("platform_canopy", 25, 7.4, solid=False)
    mb.prop("station_kiosk", 29, 7)
    mb.prop("lamp_post", 15, 7)
    mb.prop("lamp_post", 35, 7)
    mb.readable("sign_municipal", 19, 7, "Terminus. End of the line. Passengers are asked to stop here, "
                                          "since the train already has.")
    for x in range(0, W, 2):
        mb.prop("fence_concrete", x + 0.5, 1, solid=False)
    mb.blob(45, 4, 3, 2.5, TALLGRASS)

    # the customs post
    mb.line(25, 8, 25, 21, PATH, 2)
    # Valera works outside; the office is "closed for inventory"; door 4 is his barracks
    mb.building("bld_customs", 16, 15, {7: ("interior_customs", 7, 8)})
    mb.rect(14, 19, 14, 2, PLAZA)

    # the road south, with a barrier that guards nothing
    mb.rect(28, 19, 5, H - 19, ASPHALT)
    mb.rect(27, 19, 1, H - 19, SIDEWALK)
    mb.rect(33, 19, 1, H - 19, SIDEWALK)
    mb.prop("barrier_boom", 27.2, 23.6, solid=True)
    mb.prop("guard_booth", 35.2, 22.6)
    mb.prop("road_sign_customs", 26, 26.6)
    mb.readable("sign_municipal", 35.5, 27,
                "Customs post. Present your documents. If you have no documents, present something else. "
                "The barrier rises on its own. This is normal.")
    for (x, y) in ((29, 30.6), (31.6, 33.6)):
        mb.prop("concrete_block", x, y)
    mb.prop("watchtower", 41, 18)
    mb.prop("pigeon_coop", 9, 22)
    mb.prop("bench_concrete", 12, 21)
    mb.prop("street_clock", 22.5, 21)

    # sunflowers to the horizon
    for (fx, fy, fw, fh) in ((2, 26, 22, 9), (36, 28, 10, 7)):
        mb.rect(fx, fy, fw, fh, DIRT)
        for yy in range(fy, fy + fh, 2):
            for xx in range(fx, fx + fw):
                mb.t(xx, yy, MUD)
                mb.prop("crop_sunflower", xx, yy, solid=False)
    for (x, y) in ((3, 11), (8, 14), (44, 11), (46, 24), (2, 19)):
        mb.prop(rng.choice(["tree_poplar", "tree_oak", "tree_linden_b"]), x, y)
    for _ in range(30):
        x, y = rng.randrange(2, W - 2), rng.randrange(8, 26)
        if mb.get(x, y) == GRASS and (x, y) not in mb.reserved:
            mb.prop(rng.choice(["weed_clump", "weed_dry"]), x, y, solid=False)
    mb.solid(0, 8, 1, H); mb.solid(W - 1, 2, 1, H); mb.solid(0, H - 1, W, 1)
    for y in (9.0, 13.0, 17.0, 21.0, 25.0):
        mb.prop("tree_poplar", 0.4, y, solid=False)
    mb.spawn = (25, 9)
    return mb


def generate(town_doors: dict[str, tuple[int, int]]) -> list[MapBuilder]:
    STORY_DOORS.update(town_doors)
    import maps_aquarium
    return [clinic_interior(), clinic_back_room(), barber_interior(), clothes_interior(), maps_aquarium.interior(STORY_DOORS), lena_interior(), admin_interior(), lost_property_interior(), cemetery(), terminus()]
