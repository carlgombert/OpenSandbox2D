"""Cutscene sets: small maps that exist only to be filmed (docs/missions.md, "Sets").

They are never linked by doors and the player never walks them freely; a cutscene loads one with
`load_map`, stages the shot, and leaves. Run on its own; it writes only the set_* maps:

    cd tools/artgen && python3 maps_sets.py [preview_dir]

Coordinates are tiles. Rails follow the town convention: two RAIL rows with gravel between and around,
and a train sprite's feet 0.75 tiles into the lower rail row.
"""
from __future__ import annotations

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder


def _rails(mb: MapBuilder, top: int, x0: int = 0, x1: int | None = None) -> None:
    """Gravel bed rows top..top+4, rails on top+1 and top+3. Off-limits, like the town line."""
    x1 = mb.w if x1 is None else x1
    mb.rect(x0, top, x1 - x0, 5, GRAVEL)
    mb.rect(x0, top + 1, x1 - x0, 1, RAIL)
    mb.rect(x0, top + 3, x1 - x0, 1, RAIL)


def _sunflowers(mb: MapBuilder, x: int, y: int, w: int, h: int, crop: str = "crop_sunflower") -> None:
    mb.rect(x, y, w, h, DIRT)
    for yy in range(y, y + h, 2):
        for xx in range(x, x + w):
            mb.t(xx, yy, MUD)
            mb.prop(crop, xx, yy, solid=False)


def _weeds(mb: MapBuilder, n: int, x0: int, y0: int, x1: int, y1: int, on=(GRASS, TALLGRASS)) -> None:
    for _ in range(n):
        x, y = mb.rng.randrange(x0, x1), mb.rng.randrange(y0, y1)
        if mb.get(x, y) in on and (x, y) not in mb.reserved:
            mb.prop(mb.rng.choice(["weed_clump", "weed_dry", "weed_clump"]), x, y, solid=False)


# ====================================================================== shot 1: the breakdown
def breakdown() -> MapBuilder:
    """Open steppe. The 6:40 coasts in from the west and dies here; you climb down onto the grass."""
    W, H = 48, 26
    mb = MapBuilder("set_breakdown", W, H, fill=GRASS, seed=640)
    _rails(mb, 10)                                    # rails on rows 11 and 13; train feet at y 13.75
    mb.mark(0, 9, W, 7)

    # north: sunflowers to the horizon behind a telegraph line
    _sunflowers(mb, 0, 1, W, 6)
    mb.rect(0, 7, W, 3, TALLGRASS)
    for x in range(3, W, 7):
        mb.prop("power_pole", x, 9.2, solid=False)
    for x in (9.5, 30.5, 41):
        mb.prop("tree_poplar", x, 8.2, solid=False)

    # south: a farm track, a haystack, a scarecrow guarding nothing in particular
    mb.blob(12, 19, 7, 3, TALLGRASS)
    mb.blob(38, 21, 8, 3, TALLGRASS)
    mb.line(0, 22, W, 22, PATH)
    mb.prop("haystack", 33, 19)
    mb.prop("haystack", 36.5, 20.2)
    mb.prop("scarecrow", 9, 18.5)
    mb.prop("tree_oak", 44, 18)
    mb.prop("well", 4, 23.6)
    for (x, y) in ((27, 17.5), (28.2, 18.1), (15, 16.6)):
        mb.prop("crow", x, y, solid=False)
    mb.prop("signal_light", 18, 15.2)
    _weeds(mb, 40, 1, 15, W - 1, H - 1)
    mb.spawn = (24, 16)
    return mb


# ====================================================================== shot 2: along the line
def tracks() -> MapBuilder:
    """Walking the shoulder beside the line, east toward town, under a birch grove."""
    W, H = 40, 22
    mb = MapBuilder("set_tracks", W, H, fill=GRASS, seed=641)
    _rails(mb, 6)                                     # rails on rows 7 and 9
    mb.rect(0, 11, W, 1, PATH)                        # the walked shoulder
    mb.mark(0, 5, W, 7)

    # north: birches and poplars, telegraph poles leaning a little toward town
    mb.rect(0, 0, W, 5, TALLGRASS)
    for x in range(2, W, 6):
        mb.prop("power_pole", x, 5.2, solid=False)
    x = 0.5
    while x < W:
        mb.prop(mb.rng.choice(["tree_birch", "tree_birch_b", "tree_poplar"]), x + mb.rng.uniform(-0.4, 0.4),
                mb.rng.uniform(2.2, 3.6), solid=False)
        x += mb.rng.uniform(2.2, 3.4)

    # south: meadow, an old fence, a kilometre post, the town's water tower far off
    mb.blob(10, 16, 9, 3, TALLGRASS)
    mb.blob(31, 17, 8, 3, TALLGRASS)
    for x in range(22, 30):
        if x != 26:                                   # a gap; somebody took a section home
            mb.prop("fence_section", x, 14, solid=False)
    mb.prop("sign_metal", 19, 12.2)                   # kilometre post
    mb.prop("water_tower", 35, 18)
    mb.prop("tire_stack", 6, 13.4)
    mb.prop("concrete_block", 13.5, 19)
    for (x, y) in ((24.5, 10.2), (8, 15), (30, 13.2)):
        mb.prop("crow", x, y, solid=False)
    _weeds(mb, 36, 1, 12, W - 1, H - 1)
    mb.spawn = (6, 11)
    return mb


# ====================================================================== shot 3: the road in
def road() -> MapBuilder:
    """A dirt road north into town between sunflower fields, with a bus stop for a bus that is not coming."""
    W, H = 34, 40
    mb = MapBuilder("set_road", W, H, fill=GRASS, seed=642)
    rx = 15                                           # road: columns 15..17
    mb.rect(rx, 0, 3, H, DIRT)
    mb.rect(rx - 1, 0, 1, H, PATH)
    mb.rect(rx + 3, 0, 1, H, PATH)
    mb.mark(rx - 2, 0, 7, H)

    # fields, set back behind grass verges
    _sunflowers(mb, 1, 2, 10, 15)
    _sunflowers(mb, 22, 6, 11, 13, crop="crop_corn")
    _sunflowers(mb, 2, 24, 9, 13)
    _sunflowers(mb, 23, 26, 10, 12)
    mb.blob(17, 20, 15, 2, TALLGRASS, only=(GRASS,))

    # the verge: telegraph poles, a signpost, the bus stop, a tractor resting in the furrows
    for y in range(3, H, 6):
        mb.prop("power_pole", rx + 4.6, y, solid=False)
    mb.prop("sign_metal", rx - 2, 15.2)               # "Rîbniţa 2"
    mb.prop("bus_stop", rx + 6.5, 21)
    mb.prop("bench_concrete", rx + 6.5, 22.6)
    mb.prop("tractor", 6.5, 19.6)
    mb.prop("haystack", 27, 22.2)
    for (x, y) in ((12.2, 11), (20, 30.4), (19.4, 30.9), (8, 21.4)):
        mb.prop("crow", x, y, solid=False)
    for y in (4.0, 9.5, 33.0):
        mb.prop("tree_poplar", rx - 3.4, y, solid=False)
    mb.prop("tree_oak", 29, 3)
    _weeds(mb, 40, 1, 0, W - 1, H)
    mb.spawn = (16, 37)
    return mb


def generate() -> list[MapBuilder]:
    built = [breakdown(), tracks(), road()]
    for mb in built:
        mb.write()
    return built


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from preview_map import render
    built = generate()
    outdir = Path(sys.argv[1]) if len(sys.argv) > 1 else None
    if outdir is not None:
        for mb in built:
            render(mb.id, outdir / f"map_{mb.id}.png")
    print("sets:", [m.id for m in built])
