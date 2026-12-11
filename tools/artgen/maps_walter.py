"""Walter Library: the forecourt on the south lane of Town Center and its four floors.

Carl's second side quest (Item Four, content/story/missions/71_item_four.json) happens here. Floors:

  1F interior_walter    the rotunda: circulation desk (Head Librarian Rimma), card catalog, coat check, the AXO
                        easel, the gate to the closed stacks in the basement (locked, a hook for later).
  2F interior_walter_2  the Reading Room: long oak tables under green lamps. Carl hides here.
  3F interior_walter_3  the stacks and study rooms 1-4. Study Room 3 is a glass box against the north wall; the
                        rolling stacks (content/data/stacks.json) run north-south right up to its glass, and three
                        return-air vents in that glass are where you listen in (content/data/casing.json).
  4F interior_walter_4  the Catalog Hall: green-screen terminals, printers, microfilm, the tube and the book lift.

Stairs: up through an arch in the back wall, down through the door in the bottom wall. The lift only goes up,
1 -> 2 -> 3 -> 4, and from 4 it goes to 1.

3F tiles: study rooms on rows 3..9 (glass south walls on row 9: Room 1 x 1-5, Room 2 x 7-12, Room 3 x 14-28,
Room 4 x 30-35; posts on x 6, 13, 29, 36). The stacks bank is x 8..27, rows 10..17: nine carriages two tiles wide
and one open aisle; slot s is x 8+2s..9+2s. Vents at the north tips of slots 4, 6 and 8 (x 16, 20, 24). The
corridor x 28-29 leads from the cross-aisle (rows 18..20) to Room 3's door (x 27-28); Kenzie stands at (30, 10), by
her sign-in desk, so the door tile itself stays clear to knock on.
"""
from __future__ import annotations

from mapkit import (CARPET, CARPET_SEA, DOOR, GRANITE, LINOLEUM, MARBLE, PARQUET, PATH, PLAZA, WALL_MARBLE,
                    WALL_PANEL, WALL_WOOD, WOODFLOOR, MapBuilder, T, room)

WARM = (1.0, 0.84, 0.58)
LAMP = (0.85, 1.0, 0.7)                     # banker's-lamp green-white
COOL = (0.92, 0.97, 1.0)

# the town lot: footprint top-left and the two middle door columns of the building
LOT_X, LOT_Y = 75, 54
DOOR_COLS = (8, 9)
SKIP_TREES = {(84, 58), (92, 61), (85, 53), (91, 53)}   # trees that stood on the lot (their rng draws are kept)

# stair and lift tiles on each floor's back wall, and where each floor's bottom door is
STAIRS_UP = {"interior_walter": 4, "interior_walter_2": 3, "interior_walter_3": 38}
LIFT = {"interior_walter": 35, "interior_walter_2": 36, "interior_walter_3": 41, "interior_walter_4": 32}
BOTTOM = {"interior_walter_2": (20, 23), "interior_walter_3": (22, 25), "interior_walter_4": (18, 19)}
FLOORS = ["interior_walter", "interior_walter_2", "interior_walter_3", "interior_walter_4"]

# the stacks bank on 3F (keep in step with content/data/stacks.json)
BANK_X, BANK_Y, BANK_SLOTS, BANK_DEPTH = 8, 10, 10, 8
VENT_SLOTS = (4, 6, 8)


def grounds(mb: MapBuilder) -> None:
    """Stamp the library on the south lane between Block 9 and the RecWell, with a stone forecourt."""
    doors = {c: ("interior_walter", 20, 20) for c in DOOR_COLS}
    mb.building("bld_walter", LOT_X, LOT_Y, doors)
    mb.prop_px("bld_walter_glow", LOT_X * T, (LOT_Y + 6) * T + 1, solid=False)
    fy = LOT_Y + 6                                              # first row in front of the facade
    mb.rect(LOT_X + 2, fy, 15, 4, PLAZA)
    mb.rect(LOT_X + 5, fy, 8, 1, GRANITE)                       # the landing in front of the doors
    mb.rect(LOT_X + 7, fy + 1, 4, 3, GRANITE)
    mb.line(93, 50, 93, 63, PATH, 1)                            # the alley to the lawn walk behind
    mb.readable("statue_bust", LOT_X + 3, fy + 1.4,
                "WALTER. The bronze plaque was stolen in 1997. The laminated sheet that replaced it says WALTER, "
                "in Comic Sans, and someone has added a moustache to that too.")
    for x in (LOT_X + 5, LOT_X + 12):
        mb.prop("lamp_msk", x, fy + 2.6)
        mb.light(x, fy + 2, radius=64, color=WARM, intensity=0.85, night=True)
    mb.prop("bench_park", LOT_X + 14.5, fy + 1.6)
    mb.prop("flowerbed_long", LOT_X + 3, fy + 3.4, solid=False)
    mb.prop("flowerbed_long", LOT_X + 15, fy + 3.4, solid=False)
    mb.prop("tree_linden_b", LOT_X + 1, fy + 2.4)
    mb.readable("sign_municipal", LOT_X + 16.4, fy + 2.4,
                "Walter Library. Open all night during finals. Four floors, one lift. The lift goes up.")
    mb.mark(LOT_X + 1, fy, 17, 4)
    mb.mark(93, 49, 1, 15)


# ---------------------------------------------------------------------- shared floor furniture
def stairs_up(mb: MapBuilder, to: str) -> None:
    x = STAIRS_UP[mb.id]
    mb.wall_prop("walter_stairs_up", x)
    mb.t(x, 2, DOOR, solid=True)
    bx, by = BOTTOM[to]
    mb.doors.append({"x": x, "y": 2, "target": to, "spawnX": bx, "spawnY": by - 1})


def lift(mb: MapBuilder) -> None:
    x = LIFT[mb.id]
    to = FLOORS[(FLOORS.index(mb.id) + 1) % len(FLOORS)]
    mb.wall_prop("walter_lift", x)
    mb.t(x, 2, DOOR, solid=True)
    mb.doors.append({"x": x, "y": 2, "target": to, "spawnX": LIFT[to], "spawnY": 3})
    mb.prop_px("walter_plaque", (x + 1.6) * T + T / 2, 3 * T, solid=False, readable=True, text={"en": (
        "THE LIFT GOES UP. From the fourth floor it goes to the first. It has never gone down. "
        "Please do not ask the desk how. - Mgmt.")})


def below(mid: str) -> tuple[str, int, int]:
    """Where the bottom (stairs down) door of floor `mid` lets you out on the floor below."""
    down = FLOORS[FLOORS.index(mid) - 1]
    return down, STAIRS_UP[down], 3


def stair_sign(mb: MapBuilder, x: float, y: float) -> None:
    mb.readable("walter_sign_warning", x, y, "STAIRS DOWN. Please walk. A pre-med fell down these in 2019 and "
                "now he is a pre-law.", solid=True)


# ---------------------------------------------------------------------- 1F: the rotunda
def lobby(doors: dict[str, tuple[int, int]]) -> MapBuilder:
    ax, ay = doors["interior_walter"]
    W, H = 40, 22
    mb = room("interior_walter", W, H, MARBLE, WALL_MARBLE, 20, "town_center", ax, ay)
    mb.rect(19, 16, 3, 5, CARPET)                                     # a red runner in from the doors
    stairs_up(mb, "interior_walter_2")
    lift(mb)
    mb.wall_prop("walter_stairs_basement", 9)
    mb.prop_px("walter_plaque", 11 * T + T / 2, 3 * T, solid=False, readable=True, text={"en": (
        "B - CLOSED STACKS. STAFF ONLY. Do not ask for the key. There is no key. "
        "If you hear typing down there, no you don't.")})
    mb.prop_px("walter_plaque", 6 * T + T / 2, 3 * T, solid=False, readable=True, text={"en": (
        "1 Circulation, Catalog, Coats.  2 Reading Room.  3 Stacks, Study Rooms 1-4.  "
        "4 Catalog Hall, Microfilm, Terminals.  B Staff.")})
    for x in (14, 26):
        mb.wall_prop("walter_window_arch", x)
    mb.wall_prop("walter_portrait", 20)
    mb.wall_prop("clock_wall", 30)

    # circulation: Rimma stands at (20, 4) behind the desk; you talk to her across it from row 6
    mb.readable("walter_circ_desk", 20, 5,
                "CIRCULATION. A date stamp set to today, a tray of cards, a brass bell with a note taped on it: "
                "'Ring once. Once.'")
    mb.prop("lamp_floor", 15.6, 4.4)
    mb.prop("lamp_floor", 24.4, 4.4)

    # the rotunda: a compass rose in the floor, ringed by columns
    mb.prop_px("walter_rotunda_inlay", 20 * T + T / 2, 13 * T + 31, solid=False, flat=True)
    for (x, y) in ((14, 9), (26, 9), (12, 12.4), (28, 12.4), (14, 15.6), (26, 15.6)):
        mb.prop("column_marble", x, y)
    for x in (18.4, 22.6):                                            # security gates inside the door
        mb.prop("walter_security_gate", x, 18.8)

    # west: the card catalog, the guest book, the bust, a globe
    for x in (2, 4, 6):
        mb.readable("walter_card_catalog", x, 6.0,
                    "The card catalog. Nobody has used it since the terminals came in 1989. Somebody still files "
                    "new cards in it, by hand, every week.")
    for x in (2, 4):
        mb.prop("walter_card_catalog", x, 9.0)
    mb.readable("walter_guest_book", 9, 17.4,
                "The guest book. Most recent entries: 'Finals szn', 'AXO <3 Room 3', "
                "'Carl was here (every night)', 'WHO KEEPS TAKING ROOM 3'.")
    mb.prop("walter_globe", 6, 13)
    mb.prop("armchair", 3, 13.6)
    mb.prop("armchair", 3, 16.6)
    mb.prop("table_round", 4.6, 15.2)

    # east: coat check, the AXO easel, a fountain
    mb.prop("counter", 33, 8.6)
    mb.readable("counter", 35, 8.6, "COAT CHECK. Unattended. Every coat on the rack is a navy crewneck.")
    mb.prop("coat_rack_full", 32.4, 6.4)
    mb.prop("coat_rack_full", 35.6, 6.4)
    mb.readable("walter_easel_axo", 24.6, 17.6,
                "ALPHA CHI OMEGA - FINALS STUDY HOURS. Study Room 3, every night, all week. Members only. "
                "Snacks provided. Item four: see Sadie.")
    mb.prop_px("walter_fountain", 28 * T + T / 2, 3 * T, solid=False, readable=True, text={"en": (
        "A drinking fountain. The water comes out the colour of weak tea. This is why people own Britas.")})
    mb.prop("bench_concrete", 33, 14.4)
    mb.prop("bench_concrete", 33, 17.4)
    for (x, y) in ((1.6, 19.4), (38.4, 19.4), (17.4, 19.6), (23.6, 19.6)):
        mb.prop("palm_pot", x, y)
    for (x, y) in ((20, 8), (10, 6), (30, 6), (20, 13), (8, 15), (32, 15), (20, 18)):
        mb.light(x, y, radius=76, color=WARM, intensity=0.85)
    return mb


# ---------------------------------------------------------------------- 2F: the reading room
def reading_tables(mb: MapBuilder, x0: float, ty: int) -> None:
    """One oak table between tiles x0 and x0+4, three chairs either side."""
    mb.prop("walter_reading_table", x0 + 1.5, ty)
    for dx in (-0.6, 0.8, 2.2):
        mb.prop("chair", x0 + dx + 0.5, ty - 1.3)
        mb.prop("chair_back", x0 + dx + 0.5, ty + 0.6, solid=False)


def reading_room() -> MapBuilder:
    W, H = 40, 24
    down, sx, sy = below("interior_walter_2")
    bx, _ = BOTTOM["interior_walter_2"]
    mb = room("interior_walter_2", W, H, PARQUET, WALL_WOOD, bx, down, sx, sy)
    mb.rect(1, 3, 2, H - 4, MARBLE)
    mb.rect(W - 3, 3, 2, H - 4, MARBLE)
    mb.rect(1, H - 2, W - 2, 1, MARBLE)
    mb.rect(19, 4, 2, H - 6, CARPET)                                  # the red runner
    stairs_up(mb, "interior_walter_3")
    lift(mb)
    mb.prop_px("walter_frieze", 20 * T, 48, solid=False)
    for tx in (5, 7, 9, 11, 13, 25, 27, 29, 31, 33):
        mb.prop("bookshelf", tx + 0.5, 2.6)
    mb.wall_prop("walter_window_arch", 17.5)
    mb.wall_prop("walter_window_arch", 22.5)
    mb.wall_prop("clock_wall", 20)
    mb.readable("hotel_desk", 20, 4.4,
                "REFERENCE. A bell with no clapper. A sign: SILENCE IS A RESOURCE. A sticky note under it: "
                "'Rimma is on the first floor. Rimma is always on the first floor.'")
    mb.prop("lamp_floor", 16.6, 4.2)
    mb.prop("lamp_floor", 23.4, 4.2)
    for ty in (4, 9, 14, 19):
        mb.prop("column_marble", 6.5, ty)
        mb.prop("column_marble", 32.5, ty)
    for ty in (6, 10, 14, 18):
        mb.prop("archive_shelf", 3, ty)
        mb.prop("archive_shelf", 36, ty)
    for ty in (7, 11, 15, 19):
        for x0 in (8.5, 13.5, 24.5, 29.5):
            reading_tables(mb, x0, ty)
    for ty in (8, 16):
        mb.prop("radiator", 1.3, ty)
        mb.prop("radiator", 38.2, ty)
    mb.prop("plant_pot", 17, 21)
    mb.prop("plant_pot", 23, 21)
    stair_sign(mb, 22.2, 21.6)
    for ty in (7, 11, 15, 19):
        for x in (10.5, 15.5, 26.5, 31.5):
            mb.light(x, ty - 0.6, radius=40, color=LAMP, intensity=0.75)
    for (x, y) in ((20, 6), (20, 12), (20, 18), (4, 12), (36, 12)):
        mb.light(x, y, radius=72, color=WARM, intensity=0.6)
    return mb


# ---------------------------------------------------------------------- 3F: the stacks and study rooms
ROOMS = [  # (number, x0, x1 inclusive, door x, post after)
    (1, 1, 5, 2, 6),
    (2, 7, 12, 9, 13),
    (3, 14, 28, 27, 29),
    (4, 30, 35, 32, 36),
]


def study_rooms(mb: MapBuilder) -> None:
    vents = {BANK_X + 2 * s for s in VENT_SLOTS}
    for (n, x0, x1, dx, post) in ROOMS:
        mb.rect(x0, 3, x1 - x0 + 1, 7, WOODFLOOR)                  # the rooms: oak floors under the glass
        x = x0
        while x <= x1:
            if x == dx:
                mb.prop("glass_door_%d" % n, x + 0.5, 9, solid=False)
                x += 2
                continue
            mb.prop("glass_wall_vent" if n == 3 and x in vents else "glass_wall", x, 9)
            x += 1
        for y in range(3, 10):                                     # partitions between rooms: solid, see-through
            mb.prop("glass_post", post, y, solid=False)
        mb.solid(post, 3, 1, 7)


def stacks_floor() -> MapBuilder:
    W, H = 44, 26
    down, sx, sy = below("interior_walter_3")
    bx, _ = BOTTOM["interior_walter_3"]
    mb = room("interior_walter_3", W, H, LINOLEUM, WALL_PANEL, bx, down, sx, sy)
    stairs_up(mb, "interior_walter_4")
    lift(mb)
    study_rooms(mb)

    # Study Room 3: the AXO table, the agenda; Sadie presents from (22, 4)
    mb.prop_px("walter_whiteboard", 21.5 * T + T / 2, 3 * T, solid=False, readable=True, text={"en": (
        "AGENDA. 1 Philanthropy. 2 Formal. 3 Snacks. 4 - covered by a pink sticky note. "
        "In the corner, in Sadie's handwriting: NO BOYS IN ROOM 3.")})
    reading_tables(mb, 16.5, 7)
    reading_tables(mb, 22.5, 7)
    mb.prop("water_cooler", 15, 3.6)
    # the other rooms: one desk each, someone's laptop, nobody home
    for (x, y) in ((3, 5), (10, 5), (32.5, 5)):
        mb.prop("desk", x, y)
        mb.prop("chair_back", x, y + 1.0, solid=False)
    mb.readable("walter_plaque", 4.6, 3.0, "STUDY ROOM 1. Book at the desk on the first floor. "
                "Two-hour limit. The limit is not enforced.", solid=False)

    # Kenzie's sign-in desk by Room 3's door; she stands at (30, 10)
    mb.readable("desk", 31, 10.8, "STUDY ROOM SIGN-IN. Room 3: AXO, AXO, AXO, AXO, AXO. "
                "Every night since April, before AXO: 'H. Moore'. The handwriting is not a girl's.")

    # the rolling stacks run here (drawn by the game, not the map); the floor under them, and the rails
    mb.rect(BANK_X, BANK_Y, BANK_SLOTS * 2, BANK_DEPTH, LINOLEUM)
    mb.prop("stacks_panel", 29.5, 18.4)
    mb.readable("walter_sign_warning", 6.6, 18.6,
                "CAUTION: MOBILE SHELVING. THE SAFETY SWEEP IS OUT OF ORDER. LOOK DOWN THE AISLE BEFORE YOU CRANK. "
                "- Facilities, 2019. Below, in pen: 'still'.")

    # west: the fixed stacks (Bea hides between them, at (3, 14))
    for (x, y) in ((2, 12.6), (5, 12.6), (2, 16.6), (5, 16.6)):
        mb.prop("archive_shelf", x, y)
    mb.prop("walter_book_cart", 6.4, 14.6)
    # east: more fixed stacks, a copier corner, a carrel
    for (x, y) in ((33, 13.6), (36.5, 13.6), (40, 13.6), (33, 16.8), (36.5, 16.8), (40, 16.8)):
        mb.prop("archive_shelf", x, y)
    mb.prop("walter_book_cart", 38.6, 19.4)
    mb.prop("water_cooler", 42.2, 10.6)
    # south: carrels along the bottom wall
    for x in (3, 6, 9, 13, 16, 27, 30, 33, 37, 40):
        mb.prop("walter_carrel", x, 22.4)
    stair_sign(mb, 20.2, 23.6)
    for (x, y) in ((4, 5), (10, 5), (21, 5), (32, 5), (40, 6), (12, 19), (24, 19), (36, 19), (4, 15), (37, 15),
                   (8, 23), (22, 23), (34, 23)):
        mb.light(x, y, radius=64, color=COOL, intensity=0.62)
    return mb


# ---------------------------------------------------------------------- 4F: the catalog hall
def catalog_hall() -> MapBuilder:
    W, H = 36, 20
    down, sx, sy = below("interior_walter_4")
    bx, _ = BOTTOM["interior_walter_4"]
    mb = room("interior_walter_4", W, H, LINOLEUM, WALL_PANEL, bx, down, sx, sy)
    mb.rect(12, 4, 12, 13, CARPET_SEA)                                # the terminals stand on old blue carpet
    lift(mb)
    mb.wall_prop("walter_tube_station", 6)
    mb.prop_px("walter_plaque", 8 * T, 3 * T, solid=False, readable=True, text={"en": (
        "PNEUMATIC TUBE. A carrier sits in the basket. Inside, a note: "
        "'PLEASE STOP SENDING SANDWICHES. - B'.")})
    mb.wall_prop("walter_book_lift", 12)
    mb.wall_prop("walter_window_arch", 18)
    mb.wall_prop("clock_wall", 22)
    mb.wall_prop("walter_window_arch", 26)
    terminals = [
        "CATALOG. ENTER SEARCH: You type CHIPOTLE. 0 RESULTS. DID YOU MEAN: CHIPOTLE (BY TRAIN)?",
        "PATRON RECORD. ACCESS DENIED. Someone has left a sticky note on the screen: 'Moore, H. - FROZEN??'",
        "CATALOG. ENTER SEARCH: Somebody typed HOW TO GET OVER YOUR EX and left. 4 RESULTS. ALL CHECKED OUT.",
        "CATALOG. ENTER SEARCH: CRACKING THE CODING INTERVIEW. 3 COPIES. 3 OVERDUE. SINCE APRIL.",
        "SYSTEM MESSAGE: THE BASEMENT TERMINAL HAS BEEN LOGGED IN SINCE 1994. DO NOT LOG IT OUT.",
        "CATALOG. The cursor blinks. The screen smells like 1989.",
    ]
    for i, (x, y) in enumerate(((13, 7), (16, 7), (19, 7), (13, 11), (16, 11), (19, 11))):
        mb.readable("walter_terminal", x, y, terminals[i])
        mb.prop("chair_back", x, y + 1.0, solid=False)
    for (x, y) in ((24, 7), (24, 11)):
        mb.prop("walter_printer", x, y)
    mb.readable("walter_microfilm", 29, 7,
                "Microfilm: Tiraspol Pravda, 1974. Front page: THE TRACTOR STILL WAITS. Page two: a recipe for "
                "kasha that has been circled, hard, by someone.")
    mb.prop("walter_microfilm", 32, 7)
    mb.prop("filing_cabinet", 29, 11)
    mb.prop("filing_cabinet", 30, 11)
    for (x, y) in ((2, 6), (4, 6), (2, 10), (4, 10)):
        mb.prop("walter_card_catalog", x, y)
    mb.prop("walter_book_cart", 7.6, 9.6)
    for x in (3, 6, 9, 27, 30, 33):
        mb.prop("walter_carrel", x, 16.4)
    stair_sign(mb, 16.2, 17.6)
    for (x, y) in ((6, 6), (16, 9), (24, 9), (30, 9), (6, 14), (18, 15), (30, 15)):
        mb.light(x, y, radius=70, color=COOL, intensity=0.6)
    for (x, y) in ((13, 7), (16, 7), (19, 7), (13, 11), (16, 11), (19, 11)):
        mb.light(x, y - 0.4, radius=28, color=(0.55, 1.0, 0.6), intensity=0.6)
    return mb


def generate(doors: dict[str, tuple[int, int]]) -> list[MapBuilder]:
    return [lobby(doors), reading_room(), stacks_floor(), catalog_hall()]
