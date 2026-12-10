"""Moscow interiors: Central Terminal's booking hall, Casino Troika, the hotel lobby and the Registry.
The State Bank has its own file (maps_moscow_bank.py)."""
from __future__ import annotations

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, room


STATION_W, STATION_H = 40, 26
STATION_GATE_X = 19          # the turnstiles: two tiles, x 19-20, row 12; the only way between hall and platform
STATION_PLATFORM_X = 20      # stations.json platformX / arriveX


def station_hall(doors) -> MapBuilder:
    """Central Terminal: the Express platform under the train shed (north), a marble partition with the ticket
    windows on its hall side and one pair of turnstiles through it, then the booking hall and the street door.

    rows 0-1   shed wall          rows 2-6   tracks (rails at 3 and 5, as on every platform map)
    rows 7-9   the platform       rows 10-12 partition (turnstiles at x 19-20)
    rows 13-24 booking hall       row 25     street door
    """
    ax, ay = doors["interior_moscow_station"]
    W, H = STATION_W, STATION_H
    gx = STATION_GATE_X
    mb = room("interior_moscow_station", W, H, MARBLE, WALL_MARBLE, gx + 1, "moscow", ax, ay)
    # --- the shed: tracks run out through both end walls (the train comes in from off the map)
    mb.rect(0, 0, W, 2, WALL_BRICK, solid=True)
    mb.rect(0, 2, W, 5, GRAVEL, solid=True)
    mb.rect(0, 3, W, 1, RAIL, solid=True)
    mb.rect(0, 5, W, 1, RAIL, solid=True)
    mb.rect(1, 7, W - 2, 3, PLATFORM)
    mb.rect(1, 9, W - 2, 1, TILEFLOOR)
    for x in (6, 33):
        mb.prop("platform_canopy", x, 7.4, solid=False)
    for x in (9, 30):
        mb.prop("bench_station", x, 8)
    for x in (3, 14, 26, 37):
        mb.prop("lamp_msk", x, 8.2)
    mb.prop("suitcase_stack", 35, 9)
    mb.prop("signal_light", 38, 7)
    mb.readable("sign_metal", 23, 8.6, "PLATFORM 1. The Moscow Express to the Terminus, Rîbniţa line. "
                "Stand behind the line until the train has stopped.", solid=False)
    # --- the partition, with the turnstiles in the middle
    mb.rect(1, 10, W - 2, 3, WALL_MARBLE, solid=True)
    mb.rect(gx, 10, 2, 3, TILEFLOOR, solid=False)
    for x in (gx, gx + 1):
        mb.prop("turnstile", x, 12, solid=False)
    mb.readable("sign_municipal", gx - 2, 12.6, "TO THE TRAINS. Have your ticket ready for inspection.", solid=False)
    # --- the booking hall (the old hall, moved down under the partition)
    hy = 10                                              # rows the old hall layout moved down by
    hx = 6                                               # and across
    mb.rect(1, 3 + hy, W - 2, 2, TILEFLOOR)
    mb.rect(11 + hx, 9 + hy, 7, 4, CARPET)
    mb.wall_prop("ticket_window", 3.5 + hx, wall_rows=13)
    mb.wall_prop("ticket_window", 7.5 + hx, wall_rows=13)
    mb.wall_prop("departures_board", 27, wall_rows=13)
    mb.wall_prop("clock_wall", 31.5, wall_rows=13)
    mb.wall_prop("mosaic_panel", 35.5, wall_rows=13)
    mb.wall_prop("poster_train", 4, wall_rows=13)
    mb.prop("velvet_rope", 6.5 + hx, 5 + hy, solid=False)
    mb.prop("velvet_rope", 9.5 + hx, 5 + hy, solid=False)
    mb.prop("queue_machine", 1.6 + 6, 4 + hy)
    for x in (5 + hx - 2, 23 + hx + 2):
        for y in (8 + hy, 10 + hy):
            mb.prop("bench_station", x, y)
    for (x, y) in ((10 + hx, 7.6 + hy), (18 + hx, 7.6 + hy), (10 + hx, 11.6 + hy), (18 + hx, 11.6 + hy)):
        mb.prop("column_marble", x, y)
    mb.prop("statue_bust", 14 + hx, 6.2 + hy)
    mb.prop("kiosk_press", 36, 4.6 + hy)
    mb.prop("palm_pot", 1.6, 12 + hy)
    mb.prop("palm_pot", W - 1.6, 12 + hy)
    mb.prop("trash_urn", 12 + hx, 12.4 + hy)
    mb.prop("suitcase_stack", 37.2, 8 + hy)
    mb.readable("sign_municipal", 26, 12 + hy, "Moscow Express to the Terminus, Rîbniţa line: tickets at window 2. "
                "Window 1: enquiries. Trains leave from Platform 1, through the turnstiles.")
    for (x, y) in ((8, 15), (20, 15), (32, 15), (12, 20), (28, 20), (10, 8), (30, 8)):
        mb.light(x, y, radius=72, color=(1.0, 0.86, 0.62), intensity=0.85)
    return mb


def casino_interior(doors) -> MapBuilder:
    """The big casino: marble lobby, gaming floor, a bar, and the director's office."""
    ax, ay = doors["interior_moscow_casino"]
    mb = room("interior_moscow_casino", 30, 17, CARPET, WALL_WOOD, 14, "moscow", ax, ay)
    mb.rect(10, 12, 10, 4, TILEFLOOR)                    # marble lobby by the door
    mb.wall_prop("neon_casino", 9.5)
    mb.prop("cashier_cage", 3, 4.2)
    for x in (7, 8.2, 9.4, 10.6, 11.8, 13):
        mb.prop("slot_machine", x, 3.6)
    for y in (6.6, 9.6):
        mb.prop("slot_machine", 1.6, y)
    mb.prop("casino_blackjack_table", 5, 8.2)
    mb.prop("casino_blackjack_table", 5, 12.2)
    mb.prop("casino_roulette_table", 13, 8.6)
    for (x, y) in ((9, 6.2), (17, 6.2), (9, 11.4), (20, 11.4)):
        mb.prop("column_marble", x, y)
    # bar along the east of the floor
    mb.rect(18, 3, 4, 4, PARQUET)
    mb.wall_prop("bottle_shelf", 19.5)
    mb.prop("bar", 18.5, 5)
    mb.prop("bar", 20.5, 5)
    for x in (18, 19.5, 21):
        mb.prop("stool", x, 6.2, solid=False)
    mb.prop("table_round", 16, 9.6)
    mb.prop("table_round", 21, 9.2)
    # the director's office, top right, behind a panelled partition
    mb.rect(23, 3, 6, 6, PARQUET)
    mb.rect(22, 3, 1, 7, WALL_PANEL, solid=True)
    mb.rect(22, 9, 7, 1, WALL_PANEL, solid=True)
    mb.t(25, 9, PARQUET, solid=False)
    mb.prop("desk_barbu", 25.5, 4.6)
    mb.prop("ledger_lectern", 23.6, 7.2)
    mb.prop("safe_big", 27.7, 7.6)
    mb.wall_prop("portrait_horse", 25.5)
    mb.wall_prop("clock_wall", 27.8)
    mb.prop("palm_pot", 23.5, 3.8)
    # lobby
    mb.prop("velvet_rope", 12.4, 13.4, solid=False)
    mb.prop("velvet_rope", 16.6, 13.4, solid=False)
    mb.prop("sofa_velvet", 24.5, 14.2)
    mb.prop("sofa_velvet", 4.5, 15.2)
    for (x, y) in ((1.6, 14.6), (28.4, 14.6), (21.6, 12.6)):
        mb.prop("palm_pot", x, y)
    mb.readable("sign_municipal", 18.5, 14.6, "Chips are bought and cashed at the cage. The house is not responsible for lost property.")
    for (x, y) in ((4, 6), (12, 6), (5, 11), (13, 11), (20, 6), (25, 5), (24, 13)):
        mb.light(x, y, radius=70, color=(1.0, 0.72, 0.42), intensity=0.9)
    return mb


def hotel_lobby(doors) -> MapBuilder:
    """The hotel: a tall, cold lobby with a long desk, two lifts and a lounge bar. Rooms are upstairs."""
    ax, ay = doors["interior_moscow_hotel"]
    mb = room("interior_moscow_hotel", 30, 16, MARBLE, WALL_PANEL, 15, "moscow", ax, ay)
    mb.rect(9, 8, 12, 6, CARPET)
    mb.rect(22, 3, 7, 5, PARQUET)                       # lounge bar
    mb.wall_prop("lift_doors", 3.5)
    mb.wall_prop("lift_doors", 6.5)
    mb.wall_prop("key_rack", 15)
    mb.wall_prop("door_stairs", 10)
    mb.t(10, 2, DOOR, solid=True)
    mb.doors.append({"x": 10, "y": 2, "target": "interior_moscow_hotel_room", "spawnX": 3, "spawnY": 8})
    mb.wall_prop("clock_wall", 19)
    mb.wall_prop("bottle_shelf", 25)
    mb.prop("hotel_desk", 15, 5.2)
    mb.prop("bar", 23.5, 5)
    mb.prop("bar", 25.5, 5)
    for x in (23, 24.5, 26):
        mb.prop("stool", x, 6.2, solid=False)
    mb.prop("table_round", 27.4, 7.6)
    for (x, y) in ((9, 7.6), (21, 7.6), (9, 13.4), (21, 13.4)):
        mb.prop("column_marble", x, y)
    mb.prop("sofa_velvet", 5, 10.6)
    mb.prop("sofa_velvet", 25, 11.6)
    mb.prop("table_round", 5, 12.4)
    mb.prop("armchair", 3, 12.6)
    mb.prop("armchair", 7, 12.6)
    mb.prop("luggage_cart", 11.4, 13.8)
    mb.prop("coat_rack", 1.6, 7)
    for (x, y) in ((1.6, 14.4), (28.4, 14.4), (12.4, 5.2), (19.4, 7)):
        mb.prop("palm_pot", x, y)
    mb.readable("sign_municipal", 18.5, 14.4, "Rooms by the night or by the week, paid in advance at the desk. "
                "Guests only above the ground floor.")
    for (x, y) in ((4, 6), (15, 7), (25, 6), (6, 12), (24, 12), (15, 12)):
        mb.light(x, y, radius=70, color=(1.0, 0.82, 0.58), intensity=0.85)
    return mb


def registry(doors) -> MapBuilder:
    """The Registry: a hall with a counter in every wall, a numbering machine, and, down the east
    corridor, the Rîbniţa Representation (one desk, one man)."""
    ax, ay = doors["interior_moscow_registry"]
    W, H = 40, 24
    mb = room("interior_moscow_registry", W, H, TILEFLOOR, WALL_PANEL, 20, "moscow", ax, ay)
    # back wall: numbered windows, the state clock in the middle
    for num, x in ((3, 2.5), (7, 5.5), (12, 8.5), (19, 11.5), (23, 14.5), (31, 17.5), (40, 24.5), (44, 27.5)):
        mb.wall_prop(f"registry_window_{num}", x)
    mb.wall_prop("clock_wall", 21)
    # an island of counters in the middle of the hall, windows on its south face
    mb.rect(5, 10, 21, 2, WALL_PANEL, solid=True)
    for pid, x in (("window_forms", 7.5), ("window_stamps", 12.5), ("window_notary", 17.5), ("window_forms", 22.5)):
        mb.prop_px(pid, x * T + 8, 12 * T, solid=False)
    mb.prop("queue_machine", 1.6, 13)
    for y in (15, 18):
        for x in (6, 12, 18, 24):
            mb.prop("bench_station", x, y)
    for (x, y) in ((3, 8.6), (28, 8.6), (3, 20.6), (28, 20.6)):
        mb.prop("column_marble", x, y)
    mb.prop("trash_urn", 29.4, 13)
    mb.prop("plant_pot", 1.6, 21.4)
    mb.readable("sign_municipal", 16, 21.6, "Take a number. Windows close 13:00 to 14:00 for lunch, and at "
                "17:00 for the day. Wills: window 7.")
    # the east corridor and the Representation
    mb.rect(31, 3, 1, 16, WALL_PANEL, solid=True)
    mb.rect(32, 3, 7, 20, PARQUET)
    mb.prop("desk_office", 35, 6.6)
    mb.prop("rep_placard", 35, 6.9, solid=False)
    mb.prop("flag_stand", 37.8, 5.4, solid=False)
    mb.prop("chair", 35, 4.4, solid=False)
    mb.prop("coat_rack", 32.6, 4.6)
    mb.wall_prop("picture_landscape", 33)
    mb.wall_prop("poster_work", 37)
    mb.prop("bench_station", 35, 12)
    mb.prop("filing_cabinet", 38.2, 9)
    mb.prop("plant_pot", 38.2, 16)
    mb.readable("sign_municipal", 33, 19.6, "Rîbniţa Representation. Open when Mr Tkach is at his desk. "
                "Mr Tkach is usually at his desk.")
    for (x, y) in ((6, 6), (15, 6), (24, 6), (8, 16), (22, 16), (35, 8), (35, 16)):
        mb.light(x, y, radius=72, color=(0.95, 0.92, 0.8), intensity=0.8)
    return mb


def generate(doors) -> list[MapBuilder]:
    return [station_hall(doors), casino_interior(doors), hotel_lobby(doors), registry(doors)]
