"""The Town Aquarium: its grounds at the east end of the town and the exhibition hall inside.

Town: the building's 21x7 footprint sits south of the main street (x 118..138), with a
paved forecourt that joins the administration plaza, and a visitor car park across the
street. Hall: a 63x24 room with a five-row back wall. The Whale Hall (west) and Shark
Reef each have a huge viewing panel on the back wall; the octopus tank stands in the
middle of the lobby. The east wing is the Curiosities gallery: the round Jellyfish Theater
on the back wall, a garden eel tank and an electric eel tank on the floor. Panels and
tanks are the exhibits players can watch (content/data/aquarium.json maps their prop ids
to the viewing screens).

Coordinates are tiles. Called from maps_story (civic_quarter and generate).
"""
from __future__ import annotations

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, T, room

QX, QY = 118, 33          # building footprint top-left (21 x 7 tiles)
DOOR_COL = 10             # door at x = QX + 10, apron one row below the footprint
HALL_W, HALL_H, HALL_DOOR = 63, 24, 19
WALL_ROWS = 5


def grounds(mb: MapBuilder) -> None:
    """The building, its forecourt and the car park across the street."""
    mb.rect(QX - 2, 27, 25, 6, GRASS)
    mb.building("bld_aquarium", QX, QY, {DOOR_COL: ("interior_aquarium", HALL_DOOR, HALL_H - 2)})
    mb.prop_px("bld_aquarium_glow", QX * T, (QY + 7) * T + 1, solid=False)

    # forecourt: plaza with a cobbled processional strip to the doors and a path south to the park
    fy = QY + 7
    mb.rect(QX - 2, fy, 25, 7, PLAZA)
    mb.rect(QX + DOOR_COL - 2, fy, 5, 7, COBBLE)
    mb.rect(QX + DOOR_COL - 2, fy + 7, 5, 2, PATH)
    mb.line(108, 49, QX + DOOR_COL + 2, 49, PATH, 2)
    for x in (QX + 6.4, QX + 13.6):
        mb.prop("planter_concrete", x, fy + 0.4)
    for x in (QX + 2, QX + 17):
        mb.prop("bench_concrete", x, fy + 3.4)
    for (x, y) in ((QX - 1.4, fy + 6.6), (QX + 21.4, fy + 6.6), (QX + 7, fy + 6.6), (QX + 13, fy + 6.6)):
        mb.prop("lamp_post", x, y)
    for (x, y) in ((QX - 1, fy + 2), (QX + 21, fy + 2)):
        mb.prop("tree_spruce", x + 0.5, y)
    mb.readable("sign_municipal", QX + 15.4, fy + 6.4,
                "Town Aquarium. Whales, a shark reef, one octopus, Dniester fish people, a jellyfish theater, "
                "garden eels and an electric eel. Open daily. Walk up to a tank and watch. "
                "DO NOT TAP ON THE GLASS.")
    mb.mark(QX - 2, 27, 25, 22)

    # north of the street: visitor car park under a row of poplars
    mb.rect(127, 15, 17, 7, ASPHALT)
    for x in range(129, 143, 4):
        mb.rect(x, 15, 1, 3, SIDEWALK)                 # painted bay dividers
    mb.prop("car_lada_blue", 130.6, 16.6, solid=True)
    mb.prop("car_lada_white", 138.6, 16.6, solid=True)
    for x in (127, 131, 135, 139, 143):
        mb.prop("tree_poplar", x, 12.5)
    for x in (126.4, 144.6):
        mb.prop("lamp_post", x, 21.6)
    mb.readable("sign_municipal", 134.5, 21.4,
                "Aquarium visitor parking. Two hours. Whales may not be parked here.")
    mb.mark(125, 8, 21, 14)


def interior(doors: dict[str, tuple[int, int]]) -> MapBuilder:
    ax, ay = doors["interior_aquarium"]
    mb = room("interior_aquarium", HALL_W, HALL_H, TILEFLOOR, WALL_TILE, HALL_DOOR, "town_center", ax, ay,
              wall_rows=WALL_ROWS)
    mb.lighting = {"mode": "indoor", "ambient": [0.36, 0.46, 0.66], "intensity": 1.0}
    top = WALL_ROWS

    # two exhibition halls along the back wall, on deep-blue carpet, a marble column between them
    mb.rect(1, top, HALL_W - 2, 8, CARPET_SEA)
    mb.prop("column_marble", 19, top + 1.2)
    mb.prop("column_marble", 19, top + 7.2)

    # Whale Hall (west): the great panel, its lightbox and a bench to sit and stare
    mb.wall_prop("aq_panel_whale", 10.5, WALL_ROWS)
    mb.wall_prop("aq_info_whale", 1.75, WALL_ROWS)
    for x in (6.5, 14.5):
        mb.prop("aq_bench", x, top + 5)
    mb.readable("aq_plaque", 2.2, top + 4,
                "THE WHALE TANK. Two humpback whales, their calf and a pod of belugas. "
                "Humpbacks sing songs that change every year. Belugas are called the canaries of the sea. "
                "Nobody has asked the whales what they call us.")
    for x in (4, 8, 12, 16):
        mb.light(x, top + 0.6, radius=76, color=(0.28, 0.58, 1.0), intensity=0.95)

    # Shark Reef (east): reef panel, lightbox, bench
    mb.wall_prop("aq_panel_shark", 26.75, WALL_ROWS)
    mb.wall_prop("aq_info_shark", 35.25, WALL_ROWS)
    for x in (24, 31):
        mb.prop("aq_bench", x, top + 5)
    mb.readable("aq_plaque", 36.6, top + 4,
                "SHARK REEF. Hammerheads, blacktip reef sharks and one great white, among hundreds of reef fish "
                "and living coral. Sharks have been around longer than trees. They are not in a hurry.")
    for x in (23, 27, 31):
        mb.light(x, top + 0.6, radius=72, color=(0.3, 0.86, 0.95), intensity=0.9)
    mb.light(35.5, top + 0.4, radius=36, color=(0.5, 0.7, 1.0), intensity=0.6)
    mb.light(1.8, top + 0.4, radius=36, color=(0.5, 0.7, 1.0), intensity=0.6)

    # lobby: the octopus tank in the middle of the floor, ticket desk, plants, a bench
    mb.prop("aq_tank_octopus", HALL_DOOR, 16)
    mb.readable("aq_plaque", HALL_DOOR + 3.6, 17.2,
                "THE OCTOPUS. Eight arms, three hearts, blue blood and a brain in every arm. "
                "She can change colour in a blink and squeeze through a gap the size of a coin. "
                "If she is not in her den, check the jar.")
    mb.light(HALL_DOOR, 15, radius=60, color=(0.95, 0.55, 0.5), intensity=0.55)
    mb.light(HALL_DOOR, 14, radius=44, color=(0.4, 0.9, 0.95), intensity=0.6)
    mb.prop("aq_ticket_desk", 11, 19)
    mb.readable("aq_plaque", 15.4, 21,
                "Welcome to the Town Aquarium. Admission free. Whale Hall to the left, Shark Reef ahead, "
                "Exhibit 7 (Dniester Fish People) in the main hall, and the Curiosities gallery to the east. "
                "Do not tap on the glass.")
    mb.prop("aq_tank_fishpeople", 31, 16.5)
    mb.readable("aq_plaque", 36.2, 17.8,
                "EXHIBIT 7: DNIESTER FISH PEOPLE. Found downstream of the power station in 1993. "
                "They do not like visitors. DO NOT TAP ON THE GLASS.")
    mb.light(31, 14.8, radius=62, color=(0.35, 0.92, 0.58), intensity=0.62)
    mb.prop("aq_bench", 26.5, 20.8)
    for (x, y) in ((1.6, 21.6), (1.6, 13.6), (37.4, 21.6)):
        mb.prop("palm_pot", x, y)
    for x in (16, 22):
        mb.light(x, 20.5, radius=70, color=(1.0, 0.86, 0.62), intensity=0.5)
    mb.light(11, 18.5, radius=50, color=(1.0, 0.82, 0.55), intensity=0.45)
    curiosities(mb)
    return mb


def curiosities(mb: MapBuilder) -> None:
    """The east wing: the Jellyfish Theater on the back wall, two eel tanks on the floor."""
    top = WALL_ROWS
    mb.prop("column_marble", 39, top + 1.2)
    mb.prop("column_marble", 39, top + 7.2)

    # Jellyfish Theater: the round window, its lightbox, benches facing it, violet light
    mb.wall_prop("aq_panel_jelly", 50.5, WALL_ROWS)
    mb.wall_prop("aq_info_jelly", 41.25, WALL_ROWS)
    for x in (46.5, 54.5):
        mb.prop("aq_bench", x, top + 5)
    mb.readable("aq_plaque", 42.6, top + 4,
                "JELLYFISH THEATER. After the jellyfish room of a small aquarium in Kamo, Japan, which saved "
                "itself from closing by keeping more kinds of jellyfish than anywhere else. Jellyfish have no "
                "brain, no heart and no bones, and have outlived the dinosaurs.")
    for x in (45, 50.5, 56):
        mb.light(x, top + 0.6, radius=72, color=(0.62, 0.45, 1.0), intensity=0.9)
    mb.light(41.3, top + 0.4, radius=36, color=(0.7, 0.55, 1.0), intensity=0.6)

    # Garden eels and the electric eel, out on the gallery floor
    mb.wall_prop("aq_info_eels", 61.25, WALL_ROWS)
    mb.prop("aq_tank_eels", 45, 17)
    mb.readable("aq_plaque", 41, 18.2,
                "GARDEN EELS. A colony living in burrows in the sand. They stand up into the current to catch "
                "plankton and vanish when frightened. In 2020 the eels of an aquarium in Tokyo forgot about "
                "people, so the public was asked to video-call them.")
    mb.light(45, 15.6, radius=56, color=(0.5, 0.9, 1.0), intensity=0.6)
    mb.prop("aq_tank_electric", 56, 17)
    mb.readable("aq_plaque", 60.4, 18.2,
                "THE ELECTRIC EEL. Not an eel at all, but a knifefish. It breathes air and can stun its prey "
                "with up to 860 volts. An eel in Tennessee once lit up a Christmas tree.")
    mb.light(56, 15.4, radius=54, color=(1.0, 0.78, 0.4), intensity=0.65)
    mb.light(56, 14.4, radius=28, color=(0.6, 0.95, 1.0), intensity=0.45)

    mb.prop("aq_bench", 50.5, 20)
    for (x, y) in ((61.4, 21.6), (61.4, 13.6), (40.6, 21.6)):
        mb.prop("palm_pot", x, y)
    for x in (44, 51, 58):
        mb.light(x, 20.5, radius=66, color=(0.85, 0.8, 1.0), intensity=0.45)
