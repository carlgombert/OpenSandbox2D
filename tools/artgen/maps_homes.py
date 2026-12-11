"""Homes: flats and back rooms so the cast has somewhere to sleep. Called from maps.py.

Each builder takes the exterior apron (map id, x, y) of the door that leads in, so the
exit door spawns the player back outside. Where a resident sleeps is set in
content/data/npcs.json; the comments here name the bedside tile each one uses.
"""
from __future__ import annotations

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, room

Apron = tuple[str, int, int]

WARM = (1.0, 0.85, 0.6)
COOL = (0.92, 0.98, 1.0)


def _room(mid: str, w: int, h: int, floor: int, wall: int, door_x: int, apron: Apron) -> MapBuilder:
    target, ax, ay = apron
    return room(mid, w, h, floor, wall, door_x, target, ax, ay)


def partition(mb: MapBuilder, x0: int, y0: int, x1: int, y1: int, wall: int, gaps=()) -> None:
    """Interior wall from (x0, y0) to (x1, y1) inclusive (one row or one column), with doorway gaps."""
    floor = mb.get(x0 - 1 if x0 == x1 else x0, y0 - 1 if y0 == y1 else y0)
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            if (x, y) in gaps:
                mb.t(x, y, floor, solid=False)
            else:
                mb.t(x, y, wall, solid=True)


# ====================================================================== Block 7: Nina
def nina(apron: Apron) -> MapBuilder:
    """Apartment 12, Block 7. Babushka Nina sleeps at (5, 5)."""
    mb = _room("interior_nina", 14, 11, PARQUET, WALL_PAPER, 7, apron)
    mb.rect(1, 3, 5, 4, CARPET)
    mb.wall_prop("wall_carpet", 2.6)
    mb.wall_prop("window_wall", 6.5)
    mb.wall_prop("picture_portrait", 9)
    mb.wall_prop("clock_wall", 11.5)
    mb.prop("bed", 2.6, 5.2)
    mb.prop("wardrobe", 6.8, 3.6)
    mb.readable("radiogram", 9.5, 3.4,
                "On the radiogram, a photograph of a man in a railway uniform. The frame gets dusted every day. "
                "On the back, in pencil: 'Kolya. Tiraspol, 1971.'")
    mb.readable("table", 9, 6.6,
                "Pigeon letters, tied in bundles with string, all addressed to the customs post at the "
                "Terminus. The one on top starts: 'Valera. The clinic is still open.'")
    mb.prop("chair", 8, 6.9, solid=False)
    mb.prop("chair", 10.2, 6.9, solid=False)
    mb.prop("stove", 11.4, 8.4)
    mb.prop("fridge", 12.5, 8.6)
    mb.prop("plant_pot", 1.5, 8.8)
    mb.prop("lamp_floor", 4.6, 3.4)
    mb.light(3, 5, radius=60, color=WARM, intensity=0.6)
    mb.light(9, 6, radius=70, color=(1.0, 0.9, 0.7), intensity=0.6)
    return mb


# ====================================================================== Block 3: Hopstein
def joffery(apron: Apron) -> MapBuilder:
    """Block 3, the only flat in it with a velvet sofa. Joffery Hopstein sleeps at (11, 5)."""
    mb = _room("interior_joffery", 16, 11, PARQUET, WALL_PAPER, 8, apron)
    mb.rect(2, 6, 6, 3, CARPET)
    mb.wall_prop("window_wall", 3)
    mb.wall_prop("picture_landscape", 6.5)
    mb.wall_prop("window_wall", 10)
    mb.wall_prop("clock_wall", 13.5)
    mb.prop("bookshelf", 1.6, 3.4)
    mb.readable("desk", 5.5, 4.2,
                "A rolodex the size of a hatbox. The name has been cut off the top of every card with "
                "scissors. The phone numbers are still there.")
    mb.prop("chair_back", 5.5, 5.0, solid=False)
    mb.prop("palm_pot", 8, 3.4)
    mb.prop("bed", 13.6, 5.2)
    mb.prop("lamp_floor", 14.6, 7.0)
    mb.prop("sofa_velvet", 4.0, 8.2)
    mb.prop("armchair", 6.6, 7.6, solid=False)
    mb.prop("table_round", 4.0, 6.6)
    mb.readable("radiogram", 10.6, 3.4,
                "A record on the turntable, still spinning with nothing playing. A sticky note on the lid: "
                "'Massage Thursday. Bring the young one from the kiosk?' The second line is crossed out.")
    mb.prop("fridge", 1.6, 9.4)
    mb.prop("plant_pot", 14.6, 9.4)
    mb.light(6, 6, radius=72, color=(1.0, 0.78, 0.5), intensity=0.7)
    mb.light(13, 5, radius=56, color=WARM, intensity=0.5)
    return mb


# ====================================================================== Block 9, entrance 1: communal flat
def kommunalka(apron: Apron) -> MapBuilder:
    """Block 9 communal flat: four rooms off one corridor and a shared kitchen.

    Olga sleeps at (3, 5), Dusya at (9, 5), Boris at (15, 5). The fourth room is empty since Peter
    and Morrie moved to Block 11.
    """
    W, H = 30, 13
    mb = _room("interior_kommunalka", W, H, PARQUET, WALL_PAPER, 14, apron)
    # rooms along the back wall, corridor along the front
    for x in (6, 12, 18, 24):
        partition(mb, x, 3, x, 7, WALL_PAPER)
    partition(mb, 1, 8, W - 2, 8, WALL_PAPER, gaps={(3, 8), (9, 8), (15, 8), (21, 8), (26, 8), (27, 8)})
    mb.rect(1, 9, W - 2, 3, LINOLEUM)
    mb.rect(25, 3, 4, 5, LINOLEUM)

    # Each room is five tiles wide from x0: bed flush to the west wall (x0..x0+1), bedside at
    # (x0+2, 5), doorway at (x0+2, 8), belongings on the east side.
    # Olga: curtains drawn, bottles in a crate
    mb.wall_prop("window_wall", 3)
    mb.prop("bed", 1.6, 5.2)
    mb.readable("crate", 4.4, 3.8,
                "Empty bottles in a crate, sorted by brand. Under them, an envelope stamped "
                "'BARBU - THIRD NOTICE'. The first and second notices are not here.")
    mb.prop("armchair", 4.4, 6.6, solid=False)

    # Dusya: neat, smells of yeast, a photo by the bed
    mb.wall_prop("window_wall", 9)
    mb.prop("bed", 7.6, 5.2)
    mb.readable("table_round", 10.4, 4.0,
                "A framed photo of Sergei with his shirt off, leaning on a tractor. A doily under the frame. "
                "A second, smaller doily under the doily.")
    mb.prop("plant_pot", 10.8, 7.0)

    # Boris: a ruler, a lamp, and a list
    mb.wall_prop("window_wall", 15)
    mb.prop("bed", 13.6, 5.2)
    mb.readable("desk", 16.4, 3.6,
                "A list headed 'THINGS TO SAY IF THE AUDITOR ASKS'. The first line has been rubbed out and "
                "rewritten so many times the paper has gone soft there.")
    mb.prop("filing_cabinet", 17.2, 7.0)

    # Peter's old room, empty since he and Morrie moved to Block 11
    mb.wall_prop("poster_sport", 21)
    mb.prop("bed", 19.6, 5.2)
    mb.readable("crate_stack", 22.4, 4.0,
                "Peter's old room. He left the poster. Somebody has already put a sack of potatoes on the bed "
                "and a note on the sack: 'DUSYA'S. DO NOT.'")

    # shared kitchen (right)
    mb.wall_prop("clock_wall", 26.5)
    mb.prop("stove", 25.6, 3.4)
    mb.prop("fridge", 27.4, 3.6)
    mb.readable("table", 26.5, 6.0,
                "Kitchen rota, in four handwritings. OLGA: crossed out. DUSYA: Mon, Wed, Fri. "
                "BORIS: Tue (sorry in advance). PETER: crossed out, with an arrow to 'Block 11!!'")

    # corridor: coats, shoes, the one lamp
    mb.prop("coat_rack_full", 2.0, 10.6)
    mb.prop("coat_rack_full", 26.4, 10.6)
    mb.prop("plant_pot", 28.4, 11.0)
    mb.prop("umbrella_stand", 11.2, 11.0)
    for x in (4, 10, 16, 22, 27):
        mb.light(x, 5, radius=48, color=WARM, intensity=0.5)
    mb.light(14, 10, radius=80, color=(1.0, 0.92, 0.72), intensity=0.6)
    return mb


# ====================================================================== Block 9, entrance 2: Gruzin
def gruzin(apron: Apron) -> MapBuilder:
    """Notary Gruzin's flat: forty years of carbon copies. Gruzin sleeps at (10, 5)."""
    mb = _room("interior_gruzin", 14, 11, PARQUET, WALL_PANEL, 7, apron)
    mb.wall_prop("window_wall", 4)
    mb.wall_prop("portrait_tractor", 7)
    mb.wall_prop("clock_wall", 9.5)
    mb.prop("archive_shelf", 1.6, 3.6)
    mb.prop("archive_shelf", 3.8, 3.6)
    mb.prop("filing_cabinet", 6.0, 3.8)
    mb.prop("filing_cabinet", 7.0, 3.8)
    mb.readable("desk_office", 4.5, 6.6,
                "Carbon copies in stacks by year. 1987 has a drawer to itself. Inside: one fountain pen, "
                "cracked down the barrel, in a velvet case. A magnifying glass rests on top.")
    mb.prop("chair_back", 4.5, 7.4, solid=False)
    mb.prop("bed", 11.6, 5.2)
    mb.prop("lamp_floor", 9.8, 3.4)
    mb.prop("armchair", 11.6, 8.4, solid=False)
    mb.prop("radiogram", 9.0, 8.6)
    mb.prop("plant_pot", 12.6, 9.4)
    mb.light(5, 6, radius=64, color=(1.0, 0.88, 0.6), intensity=0.6)
    mb.light(11, 5, radius=56, color=WARM, intensity=0.5)
    return mb


# ====================================================================== farm: Sergei
def farmhouse(apron: Apron) -> MapBuilder:
    """The farmhouse Sergei sleeps in when he is not in the shed. Sergei sleeps at (5, 5)."""
    mb = _room("interior_farmhouse", 14, 10, WOODFLOOR, WALL_WOOD, 7, apron)
    mb.rect(1, 3, 5, 4, CARPET)
    mb.wall_prop("window_wall", 3)
    mb.wall_prop("poster_sport", 6)
    mb.wall_prop("window_wall", 10)
    mb.prop("bed", 2.6, 5.2)
    mb.prop("wardrobe", 7.4, 3.6)
    mb.readable("table", 10, 5.6,
                "A shaving mirror propped against a jar, three tubs of face cream, and a printed chart of jaw "
                "exercises. Every day this month is ticked.")
    mb.prop("chair", 9, 5.9, solid=False)
    mb.prop("stove", 11.6, 3.4)
    mb.prop("water_barrel", 12.6, 3.6)
    mb.prop("crate_stack", 12.0, 8.2)
    mb.prop("tire_stack", 1.8, 8.4)
    mb.light(4, 5, radius=56, color=WARM, intensity=0.6)
    mb.light(10, 5, radius=64, color=WARM, intensity=0.6)
    return mb


# ====================================================================== cemetery: Gleb
def hut(apron: Apron) -> MapBuilder:
    """Gleb's hut by the cemetery wall: a cot, a stove, the still. Gleb sleeps at (4, 5)."""
    mb = _room("interior_hut", 11, 9, WOODFLOOR, WALL_WOOD, 5, apron)
    mb.wall_prop("window_wall", 6)
    mb.prop("bed", 2.0, 5.2)
    mb.prop("stove", 8.4, 3.4)
    mb.prop("barrels", 8.8, 6.4)
    mb.readable("table", 5.6, 5.6,
                "A jar of plum brandy, half full, and the burial book. The last three entries all say "
                "'G. Valkov', in the same hand, a week apart.")
    mb.prop("chair", 5.6, 6.0, solid=False)
    mb.prop("crate", 1.6, 7.2)
    mb.light(5, 5, radius=48, color=(1.0, 0.75, 0.45), intensity=0.7)
    return mb


# ====================================================================== terminus: Valera
def customs(apron: Apron) -> MapBuilder:
    """Customs post barracks behind door 4. Valera sleeps at (4, 5)."""
    mb = _room("interior_customs", 14, 10, LINOLEUM, WALL_PANEL, 7, apron)
    mb.wall_prop("window_wall", 4)
    mb.wall_prop("poster_work", 7.5)
    mb.wall_prop("clock_wall", 10)
    mb.prop("bed", 2.0, 5.2)
    mb.prop("lockers", 11.2, 3.6)
    mb.readable("guard_desk", 7.5, 5.6,
                "A pile of opened letters. None of them are addressed to the customs post. "
                "There is a grey pigeon feather stuck to the top one.")
    mb.prop("chair_back", 7.5, 6.4, solid=False)
    mb.prop("water_cooler", 12.4, 7.0)
    mb.prop("crate_stack", 2.0, 8.2)
    mb.light(7, 5, radius=80, color=COOL, intensity=0.6)
    return mb


# ====================================================================== beach: Mitya
def pavilion(apron: Apron) -> MapBuilder:
    """The kvas pavilion, with the lifeguard's back room behind it. Mitya sleeps at (11, 5)."""
    mb = _room("interior_pavilion", 16, 10, TILEFLOOR, WALL_TILE, 4, apron)
    partition(mb, 10, 3, 10, 8, WALL_TILE, gaps={(10, 7)})
    # cafe front
    mb.wall_prop("window_wall", 3)
    mb.wall_prop("poster_sport", 7)
    mb.prop("counter", 3.0, 4.4)
    mb.prop("kvass_barrel", 6.4, 4.0)
    for x in (3, 7):
        mb.prop("table_round", x, 7.0)
    for x in (2.2, 3.8, 6.2, 7.8):
        mb.prop("stool", x, 7.2, solid=False)
    # Mitya's back room
    mb.rect(11, 3, 4, 6, WOODFLOOR)
    mb.wall_prop("window_wall", 12.5)
    mb.prop("bed", 13.6, 5.2)
    mb.readable("crate", 11.6, 8.2,
                "A rescue log. Every entry since June reads 'No incidents.' The newest one adds, underlined "
                "twice: 'WHISTLE STILL MISSING. GULL SEEN AGAIN.'")
    mb.light(5, 5, radius=80, color=(1.0, 0.95, 0.8), intensity=0.6)
    mb.light(13, 5, radius=48, color=WARM, intensity=0.5)
    return mb


# ====================================================================== pressworks: Tamara
def factory_office(apron: Apron) -> MapBuilder:
    """Pressworks admin block. Tamara's desk at (6, 6), her bed behind the cabinets; she sleeps at (10, 5)."""
    mb = _room("interior_factory_office", 15, 10, LINOLEUM, WALL_PANEL, 4, apron)
    mb.wall_prop("poster_work", 2.5)
    mb.wall_prop("window_wall", 6)
    mb.wall_prop("clock_wall", 9)
    mb.readable("desk_office", 6.0, 4.6,
                "Shift sheets, filled in and on time. A phone on a little tripod is pointed at the window "
                "onto the press line.")
    mb.prop("chair_back", 6.0, 5.4, solid=False)
    mb.prop("filing_cabinet", 1.6, 3.8)
    mb.prop("filing_cabinet", 9.4, 6.6)
    mb.prop("filing_cabinet", 9.4, 7.8)
    mb.rect(11, 3, 3, 6, CARPET)
    mb.prop("bed", 12.4, 5.2)
    mb.prop("plant_pot", 13.4, 8.4)
    mb.prop("lockers", 1.9, 8.2)
    mb.light(6, 5, radius=80, color=COOL, intensity=0.7)
    mb.light(12, 5, radius=48, color=(1.0, 0.8, 0.9), intensity=0.5)
    return mb


# ====================================================================== Block 11 (south lane, east end)
def vika(apron: Apron) -> MapBuilder:
    """Entrance 1: Vika's flat, with the balcony. Vika sleeps at (4, 5)."""
    mb = _room("interior_vika", 14, 10, PARQUET, WALL_PAPER, 7, apron)
    mb.rect(1, 3, 6, 4, CARPET)
    mb.wall_prop("window_wall", 3.5)
    mb.wall_prop("poster_sport", 7)
    mb.wall_prop("window_wall", 10.5)
    mb.prop("bed", 1.6, 5.2)
    mb.prop("coat_rack_full", 6.0, 4.0)
    mb.prop("wardrobe", 8.2, 3.6)
    mb.readable("desk", 11.0, 4.0,
                "Cardigans from the shop over the chair, tags still on. A phone face down on the desk. The balcony "
                "door is propped open with one boot, and there is a dent in the railing.")
    mb.prop("chair_back", 11.0, 4.8, solid=False)
    mb.prop("armchair", 5.4, 7.4, solid=False)
    mb.prop("plant_pot", 12.6, 8.4)
    mb.prop("fridge", 1.6, 8.6)
    mb.light(3, 5, radius=56, color=(1.0, 0.75, 0.85), intensity=0.6)
    mb.light(10, 5, radius=64, color=WARM, intensity=0.5)
    return mb


def peter_morrie(apron: Apron) -> MapBuilder:
    """Entrance 2: Peter and Morrie's two-room flat with a kitchen between.

    Peter sleeps at (3, 5), Morrie at (21, 5). Morrie hangs around the kitchen table at (12, 6).
    Carl crashes on the kitchen sofa and sleeps beside it at (11, 8).
    """
    W, H = 24, 11
    mb = _room("interior_flat_peter_morrie", W, H, PARQUET, WALL_PAPER, 12, apron)
    partition(mb, 7, 3, 7, 7, WALL_PAPER, gaps={(7, 6)})
    partition(mb, 16, 3, 16, 7, WALL_PAPER, gaps={(16, 6)})
    mb.rect(8, 3, 8, 5, LINOLEUM)
    # Peter (west room): climbing gear, the fez
    mb.wall_prop("poster_sport", 4)
    mb.prop("bed", 1.6, 5.2)
    mb.readable("crate_stack", 5.4, 4.0,
                "Climbing shoes, a chalk bag, a rec-league basketball schedule, and his grandpa's fez on top of "
                "the pile. The phone is on charge. Hinge: no new likes.")
    # kitchen (middle)
    mb.wall_prop("clock_wall", 11.5)
    mb.prop("stove", 9.0, 3.4)
    mb.readable("fridge", 14.6, 3.6,
                "In the fridge door, between the ketchup and the milk, a row of little vials with handwritten "
                "labels. A note taped above them: 'DONT MIX W THE BLUE ONES'.")
    mb.readable("table", 11.5, 5.2,
                "Two shaker bottles, a pizza box, and a bus timetable with one stop circled in red pen. "
                "Someone has written 'HER STOP' next to it.")
    mb.prop("chair", 10.4, 5.6, solid=False)
    mb.readable("sofa", 9.0, 7.6,
                "A sagging sofa with a pillow, a folded blanket, and a gym bag on the floor next to it. A half "
                "bottle of vodka in the bag's side pocket. A library card is tucked into the cushions.")
    # Morrie (east room): the costume, the vials
    mb.wall_prop("window_wall", 19)
    mb.prop("bed", 22.4, 5.2)
    mb.readable("coat_rack_full", 17.4, 4.0,
                "A full-body hotdog costume on a hanger, washed and still damp. A second one, dry, behind it.")
    mb.readable("crate", 18.0, 7.2,
                "Three tubs of protein powder, a lifting belt, and a shaker that has not been washed.")
    # front hall
    mb.prop("coat_rack_full", 2.0, 9.4)
    mb.prop("plant_pot", 21.6, 9.4)
    for x in (3, 12, 20):
        mb.light(x, 5, radius=56, color=WARM, intensity=0.5)
    return mb


def arkady(apron: Apron) -> MapBuilder:
    """Entrance 3: Arkady's flat, which looks like a dressing room. Arkady sleeps at (10, 5)."""
    mb = _room("interior_arkady", 14, 10, PARQUET, WALL_PAPER, 7, apron)
    mb.rect(1, 5, 7, 3, CARPET)
    mb.wall_prop("picture_portrait", 3)
    mb.wall_prop("window_wall", 6)
    mb.wall_prop("picture_landscape", 9)
    mb.readable("table", 3.6, 4.2,
                "A dressing table crowded with combs, a tin of pomade the size of a cake, and three empty wig "
                "stands. Tucked in the mirror frame, a programme: Carmen, Tiraspol Regional Theatre. 'Wigs: Arkady.'")
    mb.prop("sofa_velvet", 4.0, 7.4)
    mb.prop("lamp_floor", 7.0, 3.4)
    mb.prop("bed", 12.4, 5.2)
    mb.prop("wardrobe", 12.2, 8.4)
    mb.prop("radiogram", 9.0, 8.6)
    mb.prop("palm_pot", 1.6, 8.6)
    mb.light(4, 5, radius=64, color=(1.0, 0.85, 0.65), intensity=0.7)
    mb.light(11, 5, radius=48, color=WARM, intensity=0.5)
    return mb


def generate(outdoor: list[MapBuilder]) -> list[MapBuilder]:
    """Build every home whose door exists on one of `outdoor`'s maps."""
    aprons: dict[str, Apron] = {}
    for mb in outdoor:
        for d in mb.doors:
            aprons.setdefault(d["target"], (mb.id, d["x"], d["y"] + 1))
    builders = {
        "interior_nina": nina, "interior_joffery": joffery, "interior_kommunalka": kommunalka,
        "interior_gruzin": gruzin, "interior_farmhouse": farmhouse, "interior_hut": hut,
        "interior_customs": customs, "interior_pavilion": pavilion, "interior_factory_office": factory_office,
        "interior_vika": vika, "interior_flat_peter_morrie": peter_morrie, "interior_arkady": arkady,
    }
    missing = [k for k in builders if k not in aprons]
    assert not missing, f"no outdoor door leads to {missing}"
    return [fn(aprons[k]) for k, fn in builders.items()]
