"""Gun Store on the south lane of town_center and its compact shop interior (`interior_gunshop`).

Town: 10x4 fortified surplus armory at (26, 59) along the south lane between the allotments
(x 4..18, path at x=20) and the central park path (x=40) / Como Tap (x 43..56).

Interior (`interior_gunshop`): 16x10 wood-floor & brick-wall gun shop with:
  - Glass display counter (`gun_counter`, bound to vendors.json `gun_store`)
  - Plain store clerk (`gun_clerk`) standing behind the counter at (7, 4)
  - Wall-mounted long-gun & pistol racks, heavy steel gun safe, surplus ammo crates & range target
"""
from __future__ import annotations

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, T, room

GX, GY = 26, 59        # building footprint top-left (10 x 4 tiles -> x 26..35, y 59..62)
DOOR_COL = 5           # reinforced steel door at x = 31, y = 62 (apron at 31, 63)

SHOP_W, SHOP_H = 16, 10
SHOP_DOOR = 8


def grounds(mb: MapBuilder) -> None:
    """Place the Gun Store on the south lane with sidewalk apron and subtle street props."""
    # Clear grass yard north of building (roof top sits around y=56.5, cleanly south of y=52 park path)
    mb.rect(GX - 1, 55, 12, 8, GRASS)
    # Concrete apron joining the door row (y=63) into the south-lane sidewalk (row 64)
    mb.rect(GX, 63, 10, 2, SIDEWALK)

    # Stamp building + nighttime emissive glow
    mb.building("bld_gunshop", GX, GY, {DOOR_COL: ("interior_gunshop", SHOP_DOOR, SHOP_H - 2)})
    mb.prop_px("bld_gunshop_glow", GX * T, (GY + 4) * T + 1, solid=False)

    # Sidewalk street details flanking the storefront
    mb.prop("trash_urn", GX - 0.8, 63.2, solid=True)
    mb.prop("planter_concrete", GX + 10.6, 63.3, solid=True)
    mb.prop("bench_concrete", GX + 11.8, 63.4, solid=True)

    # Flanking shade trees outside the lot
    mb.prop("tree_birch", GX - 2.0, 58.2)
    mb.prop("tree_oak", GX + 11.5, 58.5)

    # Warm dusk/night window & doorway spill lights
    mb.light(GX + 2.5, 63.4, radius=44, color=(1.0, 0.82, 0.5), intensity=0.5, night=True)
    mb.light(GX + 5.5, 63.4, radius=48, color=(1.0, 0.85, 0.55), intensity=0.55, night=True)
    mb.light(GX + 8.0, 63.4, radius=40, color=(1.0, 0.82, 0.5), intensity=0.45, night=True)

    mb.mark(GX - 2, 55, 14, 10)


def interior(doors: dict[str, tuple[int, int]]) -> MapBuilder:
    ax, ay = doors["interior_gunshop"]
    mb = room("interior_gunshop", SHOP_W, SHOP_H, WOODFLOOR, WALL_BRICK, SHOP_DOOR, "town_center", ax, ay)

    # Warm utilitarian tungsten indoor lighting
    mb.lighting = {"mode": "indoor", "ambient": [0.58, 0.56, 0.54], "intensity": 1.0}

    # Worn entrance runner leading up to the counter
    mb.rect(5, 6, 6, 2, CARPET)

    # North display wall behind the clerk
    mb.wall_prop("gun_rack_wall", 4.5)
    mb.wall_prop("gun_rack_pistols", 8.0)
    mb.wall_prop("gun_rack_wall", 11.5)
    mb.wall_prop("target_poster", 2.0)
    mb.wall_prop("clock_wall", 14.0)

    # Central glass weapons counter (vendor prop in vendors.json; clerk works behind it at (7, 4))
    mb.prop("gun_counter", 7.8, 5.6, solid=True)

    # Armory storage along west & east walls (leaving clean passage around counter & exit)
    mb.prop("gun_safe", 2.1, 4.5, solid=True)
    mb.prop("ammo_crates", 2.2, 7.6, solid=True)
    mb.prop("ammo_crates", 13.6, 3.8, solid=True)
    mb.prop("crate_stack", 13.8, 7.5, solid=True)
    mb.prop("trash_urn", 11.4, 8.3, solid=True)

    # Overhead warm shop fixtures
    mb.light(7.8, 4.5, radius=110, color=(1.0, 0.94, 0.82), intensity=0.72)
    mb.light(3.0, 6.5, radius=72, color=(1.0, 0.9, 0.75), intensity=0.45)
    mb.light(13.0, 6.5, radius=72, color=(1.0, 0.9, 0.75), intensity=0.45)

    return mb
