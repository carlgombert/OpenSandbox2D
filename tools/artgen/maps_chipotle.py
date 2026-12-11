"""Chipotle: a request stop on the local line. The train runs straight into the building through roll-up doors at
both ends and stops at a platform inside the restaurant. There is no street door: you come and go by train.

Item Six (content/story/missions/72_item_six.json) happens here and at the farm. Layout (40 x 25):

  rows 0-1    corrugated tin back wall, the CHIPOTLE / REQUEST STOP board over the tracks
  rows 2-6    tracks (rails at 3 and 5, as on every platform map), solid
  rows 7-8    the platform: ticket kiosk (x 31), the station sign, benches
  rows 9-11   the kitchen, x 6-29 on red quarry tile: steel partition on row 9, grill/rice/prep on row 10, the crew
              stand on row 11. Steel end panels at x 5 and x 30 close it off.
  row 12      the serving line (x 6-25) and the register (x 26-29): one-tile hitboxes, so you talk across them
  rows 13-14  the queue lane; stanchions on row 15 from x 4 to x 28. LINE STARTS HERE at the west end.
  rows 16-23  dining: plywood two-tops on rows 18 and 21, drinks and bins on the east side, the restroom box
"""
from __future__ import annotations

from mapkit import GRAVEL, PLATFORM, POLISHED, QUARRY, RAIL, WALL_TIN, MapBuilder

MAP_ID = "interior_chipotle"
W, H = 40, 25
KIOSK = (31, 7)
SPAWN = (20, 8)
PLATFORM_X = 20.0

# where the crew and the party stand (npcs.json places): (x, y) in tiles
ZOYA = (27, 11)
GRILL_COOK = (8, 11)
LINE_COOK = (16, 11)
COUNTER_FRONT = (27, 13)           # the register, customer side: the bowls beat fires near here

BULB = (1.0, 0.8, 0.52)
TUBE = (0.9, 0.97, 1.0)


def build() -> MapBuilder:
    mb = MapBuilder(MAP_ID, W, H, fill=POLISHED)
    # --- shell: tin back wall, side walls below the track doors, bottom wall
    mb.rect(0, 0, W, 2, WALL_TIN, solid=True)
    mb.rect(0, 7, 1, H - 7, WALL_TIN, solid=True)
    mb.rect(W - 1, 7, 1, H - 7, WALL_TIN, solid=True)
    mb.rect(0, H - 1, W, 1, WALL_TIN, solid=True)
    # --- the tracks run out through both end walls (the train comes in from off the map)
    mb.rect(0, 2, W, 5, GRAVEL, solid=True)
    mb.rect(0, 3, W, 1, RAIL, solid=True)
    mb.rect(0, 5, W, 1, RAIL, solid=True)
    mb.wall_prop("chipotle_sign", 19.5, wall_rows=2)
    # --- platform
    mb.rect(1, 7, W - 2, 2, PLATFORM)
    mb.prop("station_kiosk", *KIOSK)
    mb.prop("chipotle_platform_sign", 19.5, 8, solid=False)
    mb.prop("bench_station", 12, 8)
    mb.prop("bench_station", 35, 8)
    mb.prop("trash_urn", 9.6, 8)
    mb.prop("signal_light", 38, 7)
    # --- kitchen
    mb.rect(6, 9, 24, 3, QUARRY)
    for x in (7.5, 11.5, 15.5, 19.5, 23.5, 27.5):
        mb.prop("chipotle_partition", x, 9)
    mb.prop("chipotle_grill", 8, 10)
    mb.prop("chipotle_rice", 13.5, 10)
    mb.prop("chipotle_prep", 19, 10)
    mb.prop("chipotle_rice", 24.5, 10)
    mb.prop("chipotle_end_panel", 5, 12)
    mb.prop("chipotle_end_panel", 30, 12)
    # --- the line and the register (row 12)
    mb.prop("chipotle_line", 15.5, 12)
    mb.prop("chipotle_register", 27.5, 12)
    # --- the queue: in at the west end, along the line, out to the tables past the register
    mb.prop("chipotle_line_sign", 2, 12)
    for x in range(4, 28, 2):
        mb.prop("chipotle_stanchion", x, 15)
    mb.prop("chipotle_stanchion_end", 28, 15)
    # --- east side: drinks, the old ZIL fridge for bottles, water, pickup, bins
    mb.prop("chipotle_drinks", 33.5, 10)
    mb.prop("fridge", 36, 10)
    mb.prop("water_cooler", 37.5, 10)
    mb.prop("chipotle_pickup", 32, 13)
    mb.prop("chipotle_bins", 36.5, 14)
    # --- dining
    for ty in (18, 21):
        for i, tx in enumerate((3, 8, 13, 22, 27)):
            mb.prop(f"chipotle_table_{'a' if (i + ty) % 2 else 'b'}", tx + 0.5, ty)
            for sx in (tx, tx + 1):
                mb.prop("stool", sx, ty - 1, solid=False)
                mb.prop("stool", sx, ty + 1, solid=False)
    for ty in (18, 21):
        for tx in (3, 8, 13, 22, 27):
            mb.prop_px("bulb_hanging", (tx + 1) * 16, ty * 16 + 30, solid=False)
    mb.readable("chipotle_wc", 35.5, 18, "Locked. A keypad, and a strip of tape across the tin: CODE ON RECEIPT.")
    mb.prop("plant_pot", 18, 22)
    mb.prop("plant_pot", 37.5, 22)
    mb.prop("plant_pot", 1.6, 22)
    # --- light: warm bulbs over the tables, cold tubes over the kitchen, the platform lit from the doors
    for tx in (3, 8, 13, 22, 27):
        mb.light(tx + 0.5, 19.5, radius=60, color=BULB, intensity=0.85)
    for x in (9, 17, 25):
        mb.light(x, 11, radius=72, color=TUBE, intensity=0.75)
    for x in (6, 20, 34):
        mb.light(x, 7.5, radius=70, color=TUBE, intensity=0.55)
    mb.light(34, 12, radius=56, color=BULB, intensity=0.6)
    mb.lighting = {"mode": "indoor", "ambient": [0.5, 0.48, 0.46], "intensity": 1.0}
    mb.spawn = SPAWN
    return mb


def farm_yard(mb: MapBuilder) -> None:
    """Sergei's hens live in the yard south of the fence (critters.json farm_chickens). Called after the farm's
    random draws, so nothing else on the farm moves."""
    mb.prop("chicken_coop", 11, 22.4)
    mb.prop("feed_trough", 14.5, 23)
    mb.prop("feed_trough", 9, 25)


def generate() -> list[MapBuilder]:
    return [build()]


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from preview_map import render
    mb = build()
    mb.write()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp")
    render(MAP_ID, out / f"map_{MAP_ID}.png", 2)
    print("wrote", MAP_ID)
