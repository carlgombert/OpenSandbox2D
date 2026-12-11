"""The RecWell: a rec centre on the south lane of Town Center, and its gym floor inside.

Carl calls it "the rec". His first side quest (Leg Day, content/story/missions/70_leg_day.json) happens here:
every machine is taken, the regulars come from content/data/encounters.json (recwell), and once the floor is
clear the middle squat rack at tile (8, 7) opens the leg-day minigame.

Gym floor layout (tiles): squat racks at x 4, 8, 12 against the mirrors; benches at 17 and 20; cable tower 23;
leg press 27; dumbbell rack at 5 and a row of treadmills (17..25) in the middle; front desk and lockers by the
door at (15, 15).
"""
from __future__ import annotations

from mapkit import (FACTORY, PATH, PLAZA, SIDEWALK, TILEFLOOR, WALL_PANEL, MapBuilder, room)

WARM_WHITE = (0.95, 0.97, 1.0)


def grounds(mb: MapBuilder) -> None:
    """Stamp the building on the south lane, facing the street, with a small forecourt to the door."""
    mb.building("bld_recwell", 94, 55, {8: ("interior_recwell", 15, 14)})
    mb.rect(97, 60, 11, 2, PLAZA)
    mb.rect(102, 60, 2, 4, PATH)
    mb.prop("bench_concrete", 98.5, 61.2)
    mb.prop("trash_urn", 106.6, 61.0)
    mb.readable("sign_municipal", 108.4, 61.4,
                "RecWell. Recreation and Wellness. Weights, cardio, courts. Open early, closes late. "
                "Someone has scratched 'LEG DAY' into the paint.")
    mb.mark(96, 60, 13, 2)


def interior(doors: dict[str, tuple[int, int]]) -> MapBuilder:
    ax, ay = doors["interior_recwell"]
    W, H = 30, 16
    mb = room("interior_recwell", W, H, FACTORY, WALL_PANEL, 15, "town_center", ax, ay)
    mb.rect(11, 12, 9, 3, TILEFLOOR)                              # lobby by the door
    mb.rect(14, 3, 1, 9, SIDEWALK)                                # a pale walkway down the middle

    # back wall: mirrors behind the racks, the banner, a clock, windows on the cardio side
    for x in (4, 8, 12):
        mb.wall_prop("gym_mirror", x)
    mb.wall_prop("gym_banner", 16)
    mb.wall_prop("clock_wall", 18.5)
    mb.wall_prop("poster_sport", 21)
    mb.wall_prop("window_wall", 25)
    mb.wall_prop("window_wall", 27.5)

    # the weight floor
    for x in (4, 8, 12):
        mb.prop("gym_squat_rack", x, 4.6)
    for x in (17, 20):
        mb.prop("gym_bench_press", x, 5.0)
    mb.prop("gym_cable_tower", 23, 4.4)
    mb.prop("gym_leg_press", 27, 5.0)
    mb.prop("gym_dumbbell_rack", 5, 8.6)
    mb.prop("plates_lean", 1.6, 7.4, solid=False)
    mb.prop("plates_lean", 9.2, 8.8, solid=False)
    for x in (17, 19, 21, 23, 25):
        mb.prop("gym_treadmill", x, 8.8)

    # lobby: front desk, lockers, water, a bench to sit and pretend to stretch on
    mb.readable("counter", 21, 12.6,
                "RecWell front desk. A sign-in sheet nobody signs. A laminated card taped to the counter: "
                "'PLEASE RE-RACK YOUR WEIGHTS. NO CURLING IN THE SQUAT RACK.' Someone drew a crying face under it.")
    mb.prop("water_cooler", 1.6, 12.4)
    for x in (3.6, 6.2):
        mb.prop("lockers", x, 13.6)
    mb.prop("bench_station", 9.4, 13.4)
    mb.prop("plant_pot", 28.4, 13.6)

    for (x, y) in ((5, 6), (12, 6), (19, 6), (26, 6), (8, 11), (22, 11), (15, 13)):
        mb.light(x, y, radius=80, color=WARM_WHITE, intensity=0.55)
    return mb
