"""Executive offices behind owned businesses (content/data/business/companies.json).

One small office per in-town company plus the shared Regional Holdings suite. The door into each
office is NOT in these maps' parents: the game adds it at runtime (BusinessEngine.GetActiveOfficeDoors)
only once the player holds >50% of the company. Run directly: python3 maps_offices.py
"""
from __future__ import annotations

import json

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, room, CONTENT

WARM = (1.0, 0.88, 0.66)
COOL = (0.92, 0.98, 1.0)


def _office(mid: str, w: int, h: int, target: str, sx: int, sy: int, wide: bool = False) -> MapBuilder:
    mb = room(mid, w, h, PARQUET, WALL_PAPER, w // 2, target, sx, sy)
    mb.rect(2, 4, w - 4, h - 6, CARPET)
    cx = w / 2
    mb.wall_prop("window_wall", 3.0)
    mb.wall_prop("window_wall", w - 4.0)
    mb.wall_prop("clock_wall", cx)
    mb.wall_prop("picture_portrait", 5.6)
    mb.wall_prop("poster_work", w - 6.6)
    # the boss's desk and terminal
    mb.readable("desk_office", cx - 1.5, 4.6,
                "A clean blotter, a brass nameplate with nothing engraved on it yet, and a stack of "
                "quarterly forms waiting for a signature.")
    mb.prop("chair_back", cx - 1.5, 5.6, solid=False)
    mb.prop("computer_terminal", cx + 1.2, 3.9, use="computer")
    mb.prop("filing_cabinet", 1.8, 3.9)
    mb.prop("bookshelf", w - 2.2, 3.7)
    mb.prop("plant_pot", 1.6, h - 2.2)
    mb.prop("plant_pot", w - 2.4, h - 2.2)
    mb.prop("armchair", 3.4, 6.8, solid=False)
    mb.light(cx - 1, 5, radius=88, color=WARM, intensity=0.7)
    mb.light(cx + 3, 4, radius=60, color=COOL, intensity=0.45)
    if wide:
        mb.prop("table", cx - 1.5, 7.4)
        mb.prop("chair", cx - 2.6, 8.2, solid=False)
        mb.prop("chair", cx - 0.4, 8.2, solid=False)
    return mb


def generate() -> list[MapBuilder]:
    companies = json.loads((CONTENT / "data" / "business" / "companies.json").read_text())
    built: list[MapBuilder] = []
    for c in companies:
        if c.get("isRegional") or not c.get("sourceMapId"):
            continue
        built.append(_office(c["officeMapId"], 15, 10, c["sourceMapId"], c["returnSpawnX"], c["returnSpawnY"]))
    built.append(_office("office_holdings", 17, 11, "interior_admin", 17, 3, wide=True))
    return built


if __name__ == "__main__":
    for mb in generate():
        print("wrote", mb.write())
