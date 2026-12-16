"""The footbridge over the town tracks and the North Meadow above them.

town_footbridge(mb)  opens the fence line in town and lays the bridge over the tracks, east of Lost Property.
meadow()             the meadow map: path up from the bridge, birch grove, spruces, a pond, and an overlook at
                     the crest where the ground stops and the sky and mountains (content/data/backdrops.json)
                     take over.

Walking onto the last row of the bridge changes map (a warp), no key press.
"""
from __future__ import annotations

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder

# --- town end: the bridge spans cols 132..135 (railing, two walkable tiles, railing), rows 0..9
TOWN_BRIDGE_X = 132          # first (west railing) column
TOWN_WALK = (133, 134)       # walkable columns
TOWN_STAIRS_FOOT = 9         # last stair row; grass from row 10
TOWN_ARRIVE = (133, 1)       # where you land coming back down from the meadow

# --- meadow
MEADOW_ID = "north_meadow"
W, H = 52, 38
HORIZON = 9                  # rows 0..8 are sky
BRIDGE_X = 24                # landing columns 24..27, walkable 25..26
MEADOW_ARRIVE = (25, 35)


def town_footbridge(mb: MapBuilder) -> None:
    """Call last in town(): uses no rng, so nothing else in the town moves."""
    x0 = TOWN_BRIDGE_X
    # Take out the two fence panels the bridge passes through (panel centres at 16*col + 16 px).
    gap = {16 * x0 + 16, 16 * (x0 + 2) + 16}
    mb.objects = [o for o in mb.objects
                  if not (o["prop"] == "fence_concrete" and o["x"] in gap and o["y"] == 31)]
    # Deck and stairs: two walkable columns between solid railing columns.
    mb.solid(x0, 0, 4, TOWN_STAIRS_FOOT + 1)
    for x in TOWN_WALK:
        mb.solid(x, 0, 1, TOWN_STAIRS_FOOT + 1, v=False)
    mb.prop_px("footbridge_span", 16 * (x0 + 2), 16 * (TOWN_STAIRS_FOOT + 1) - 1, solid=False, flat=True)
    # A trodden path from the stairs to the car park.
    for y in range(TOWN_STAIRS_FOOT + 1, 15):
        for x in TOWN_WALK:
            mb.t(x, y, PATH)
    mb.prop("lamp_post", x0 - 0.7, TOWN_STAIRS_FOOT + 0.4)   # lights the stairs at night
    mb.readable("sign_municipal", 136.6, 9.2,
                "North Meadow, over the bridge. Grass, trees, a view of the mountains. Free of charge for now.")
    mb.warp(TOWN_WALK[0], 0, 2, 1, MEADOW_ID, *MEADOW_ARRIVE)


def meadow() -> MapBuilder:
    mb = MapBuilder(MEADOW_ID, W, H, fill=GRASS, seed=1109)
    rng = mb.rng
    mb.backdrop = {"id": "ridge", "horizon": HORIZON}

    # --- sky and the crest: nothing to walk on above the horizon, and you stop a row short of the edge
    mb.solid(0, 0, W, HORIZON + 1)

    # --- borders: forest down both sides, the rail embankment's scrub along the bottom
    mb.solid(0, 0, 2, H)
    mb.solid(W - 2, 0, 2, H)
    mb.solid(0, H - 2, W, 2)

    # --- the bridge arriving from town
    bx = BRIDGE_X
    mb.solid(bx, H - 4, 4, 4)
    mb.solid(bx + 1, H - 4, 2, 4, v=False)
    mb.prop_px("footbridge_landing", 16 * (bx + 2), 16 * H - 1, solid=False, flat=True)
    mb.warp(bx + 1, H - 1, 2, 1, "town_center", *TOWN_ARRIVE)
    mb.prop("lamp_post", bx - 0.7, H - 4.4)  # arm hangs east, over the stairs
    mb.spawn = MEADOW_ARRIVE

    # --- ground: a worn path from the bridge up to the overlook, tall grass, a pond
    for y in range(H - 5, H - 3):
        mb.rect(bx + 1, y, 2, 1, PATH)
    path = [(25.5, 33), (24.5, 30), (22.5, 27), (22, 24), (23.5, 21), (26, 18), (27, 15), (26.5, 12.5)]
    for (ax, ay), (bxx, byy) in zip(path, path[1:]):
        mb.line(round(ax), round(ay), round(bxx), round(byy), PATH, width=2)
    mb.blob(26.5, 11.6, 6.5, 1.6, PATH, jitter=0.15)            # the overlook clearing
    mb.line(23, 24, 34, 21, PATH, width=1)                       # side path to the pond
    for (cx, cy, rx, ry) in ((10, 19, 4, 3), (7, 27, 3.5, 2.5), (43, 30, 4, 2.5), (33, 31, 3, 2), (16, 33, 3, 1.6)):
        mb.blob(cx, cy, rx, ry, TALLGRASS, jitter=0.35, only={GRASS})
    pond = (39.5, 21.5, 4.6, 2.7)
    mb.blob(*pond, WATER, jitter=0.12, solid=True)
    mb.blob(pond[0] + 0.6, pond[1] + 0.4, pond[2] + 0.6, pond[3] + 0.5, MUD, jitter=0.3, only={GRASS, TALLGRASS})
    mb.blob(*pond, WATER, jitter=0.12, solid=True)

    # --- the overlook at the crest: rail, bench, telescope, a sign
    for x in range(20, 34):
        if x in (26, 27):
            continue  # a gap to stand at the edge and look
        mb.prop("fence_section", x, HORIZON + 1, solid=False)
    mb.solid(20, HORIZON + 1, 14, 1)
    mb.prop("bench_park", 23.0, 11.6)
    mb.prop("bench_park", 30.0, 11.6)
    mb.prop("view_telescope", 27.4, 11.0)
    mb.readable("sign_municipal", 33.6, 12.4,
                "The overlook. On a clear day you can see the mountains. On other days, imagine them.")

    # --- crest trees: crowns against the sky either side of the overlook
    for x, kind in ((2.6, "tree_spruce"), (5.4, "tree_birch"), (8.0, "tree_spruce_blue"), (11.2, "tree_birch_b"),
                    (14.6, "tree_pine"), (17.4, "tree_birch"), (36.6, "tree_birch_b"), (39.8, "tree_spruce"),
                    (43.0, "tree_birch"), (46.0, "tree_spruce_blue"), (48.8, "tree_pine")):
        mb.prop(kind, x + rng.uniform(-0.3, 0.3), HORIZON + 0.6 + rng.uniform(0, 0.8))
    for x in (4.0, 9.6, 13.0, 16.0, 38.2, 41.6, 44.6, 47.4):
        mb.prop(rng.choice(["bush_a", "bush_b", "bush_lilac"]), x, HORIZON + 1.6 + rng.uniform(0, 0.5), solid=False)

    # --- side forests
    y = HORIZON + 2.8
    while y < H - 2:
        mb.prop(rng.choice(["tree_spruce", "tree_birch", "tree_pine", "tree_birch_b"]), 0.6 + rng.uniform(-0.2, 0.3), y,
                solid=False)
        mb.prop(rng.choice(["tree_spruce", "tree_spruce_blue", "tree_birch", "tree_pine"]), W - 1.6 + rng.uniform(-0.3, 0.2),
                y + 0.7, solid=False)
        y += 1.7 + rng.uniform(0, 0.6)

    # --- birch grove (west) and spruce stand (east), clear of the path and the pond
    def free(x, y, r=1.6):
        if abs(x - 24.5) < 3.2 and y > 10:       # the path corridor
            if not (y < 22 and abs(x - 22) > 3):
                return False
        if (x - pond[0]) ** 2 / (pond[2] + 2) ** 2 + (y - pond[1]) ** 2 / (pond[3] + 2) ** 2 < 1:
            return False
        if bx - 1 <= x <= bx + 5 and y > H - 7:
            return False
        if 19 <= x <= 35 and y < 14.5:          # keep the overlook open
            return False
        return all((x - ox) ** 2 + (y - oy) ** 2 > r * r for ox, oy in placed)

    placed: list[tuple[float, float]] = []
    for _ in range(40):
        x, y = rng.uniform(3.5, 18), rng.uniform(13.5, 34)
        if free(x, y, 2.1):
            mb.prop(rng.choice(["tree_birch", "tree_birch", "tree_birch_b"]), x, y)
            placed.append((x, y))
    for _ in range(28):
        x, y = rng.uniform(41.5, 49), rng.uniform(13, 34.5)
        if free(x, y, 2.3):
            mb.prop(rng.choice(["tree_spruce", "tree_spruce_blue", "tree_pine", "tree_spruce"]), x, y)
            placed.append((x, y))
    for (x, y) in ((31.5, 27.5), (35.5, 15.0), (17.5, 14.5), (36.5, 31.0), (30.0, 16.8)):
        if free(x, y, 2.0):
            mb.prop(rng.choice(["tree_oak", "tree_linden_b"]), x, y)
            placed.append((x, y))
    for _ in range(16):
        x, y = rng.uniform(28, 41), rng.uniform(14.5, 34)
        if free(x, y, 3.0):
            mb.prop(rng.choice(["tree_birch", "tree_linden_b", "tree_spruce", "bush_a", "bush_lilac"]), x, y)
            placed.append((x, y))
    for _ in range(18):
        x, y = rng.uniform(4, 48), rng.uniform(14, 34)
        if free(x, y, 1.6):
            mb.prop(rng.choice(["bush_a", "bush_b", "bush_lilac"]), x, y, solid=False)
            placed.append((x, y))

    # --- small things
    for (x, y, kind) in ((12.4, 24.0, "birch_stump"), (8.4, 31.6, "woodpile"), (19.0, 29.4, "bush_lilac"),
                         (30.0, 33.2, "bush_a"), (35.2, 24.6, "bush_b"), (46.0, 26.0, "birch_stump")):
        if free(x, y, 1.4):
            mb.prop(kind, x, y)
            placed.append((x, y))
    for (x, y) in ((35.2, 20.4), (34.8, 22.8), (44.2, 20.0), (43.9, 23.4), (38.0, 24.4), (41.6, 18.8)):
        mb.prop("reeds", x, y, solid=False)
    for _ in range(10):
        x, y = rng.uniform(4, 48), rng.uniform(13, 34)
        if free(x, y, 1.2):
            mb.prop(rng.choice(["weed_clump", "weed_clump", "weed_dry"]), x, y, solid=False)

    # --- the embankment scrub along the bottom edge, gap for the bridge
    x = 2.2
    while x < W - 2:
        if not (bx - 0.8 <= x <= bx + 4.2):
            mb.prop(rng.choice(["bush_a", "bush_b", "hedge_low", "bush_a"]), x, H - 1.2, solid=False)
        x += 2.0 + rng.uniform(0, 0.6)
    return mb


def generate() -> list[MapBuilder]:
    return [meadow()]


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from preview_map import render
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp")
    for mb in generate():
        mb.write()
        render(mb.id, out / f"map_{mb.id}.png")
        print("wrote", mb.id)
