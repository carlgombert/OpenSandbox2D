"""The State Bank, Moscow: a 60x46 interior laid out for the heist (docs/story.md, Chapter 6).

North to south (rows):

   3-10   vault level: safe-deposit room (W), the vault behind its round door (C), counting room (E)
  11-12   vault wall; doorways to the three rooms (the vault door is solid until opened)
  13-17   secure corridor with the vault guard's desk
  18-19   wall; the only way through is the barred day gate (solid)
  20-29   security office (W), back office behind the tellers (C), loading bay with the van (E)
  30-31   teller wall: eight counters; staff door at the west end into the security office
  32-44   manager's office (W), banking hall with the entrance vestibule and metal detector (C),
          deposits and loans (E)
     45   street door (south)

Route for a loud heist: street door, vestibule (guard), hall, staff door (west), security office
(monitors, guards), back office, day gate, secure corridor (vault guard), vault door. The vault,
counting room and deposit boxes all open off the secure corridor, and the loading bay's roller
door is the natural back exit when the mission system wants one.
"""
from __future__ import annotations

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, room

W, H = 60, 46
DOOR_X = 30


def _wall(mb: MapBuilder, x: int, y: int, w: int, h: int, tile: int) -> None:
    mb.rect(x, y, w, h, tile, solid=True)


def _open(mb: MapBuilder, x: int, y: int, w: int, h: int, floor: int) -> None:
    mb.rect(x, y, w, h, floor, solid=False)


def _on_wall(mb: MapBuilder, pid: str, x: float, wall_bottom_row: int) -> None:
    """A wall-mounted prop hung on the south face of a wall whose bottom row is wall_bottom_row - 1."""
    mb.prop_px(pid, x * T + T / 2, wall_bottom_row * T, solid=False)


def bank(doors) -> MapBuilder:
    ax, ay = doors["interior_moscow_bank"]
    mb = room("interior_moscow_bank", W, H, MARBLE, WALL_MARBLE, DOOR_X, "moscow", ax, ay)

    # --- floors -------------------------------------------------------------------------------
    mb.rect(1, 3, 19, 8, PARQUET)            # safe-deposit room
    mb.rect(21, 3, 18, 8, FACTORY)           # vault
    mb.rect(40, 3, 19, 8, LINOLEUM)          # counting room
    mb.rect(1, 13, 58, 5, TILEFLOOR)         # secure corridor
    mb.rect(1, 20, 14, 10, LINOLEUM)         # security office
    mb.rect(16, 20, 28, 10, LINOLEUM)        # back office
    mb.rect(45, 20, 14, 10, FACTORY)         # loading bay
    mb.rect(49, 20, 7, 2, HAZARD)
    mb.rect(1, 32, 10, 13, PARQUET)          # manager
    mb.rect(49, 32, 10, 13, CARPET)          # deposits and loans
    mb.rect(29, 33, 3, 7, CARPET)            # runner from the vestibule to the counters
    mb.rect(25, 41, 11, 4, TILEFLOOR)        # vestibule

    # --- walls --------------------------------------------------------------------------------
    _wall(mb, 1, 0, 19, 3, WALL_PANEL)       # back walls of the vault level
    _wall(mb, 20, 0, 20, 3, WALL_TILE)
    _wall(mb, 40, 0, 19, 3, WALL_TILE)
    _wall(mb, 20, 3, 1, 8, WALL_TILE)
    _wall(mb, 39, 3, 1, 8, WALL_TILE)
    _wall(mb, 1, 11, 58, 2, WALL_TILE)       # vault wall
    _open(mb, 9, 11, 2, 2, PARQUET)          # to the deposit room
    _open(mb, 28, 11, 4, 2, FACTORY)         # the vault doorway (the door prop blocks it)
    _open(mb, 48, 11, 2, 2, LINOLEUM)        # to the counting room
    _wall(mb, 1, 18, 58, 2, WALL_TILE)       # day-gate wall
    _open(mb, 29, 18, 3, 2, TILEFLOOR)       # the day gate (the gate prop blocks it)
    _wall(mb, 15, 20, 1, 10, WALL_PANEL)
    _open(mb, 15, 23, 1, 2, LINOLEUM)
    _wall(mb, 44, 20, 1, 10, WALL_PANEL)
    _open(mb, 44, 26, 1, 2, FACTORY)
    _wall(mb, 1, 30, 58, 2, WALL_MARBLE)     # teller wall
    _open(mb, 12, 30, 2, 2, MARBLE)          # staff door, hall <-> security office
    _wall(mb, 11, 32, 1, 13, WALL_PANEL)
    _open(mb, 11, 38, 1, 2, PARQUET)
    _wall(mb, 48, 32, 1, 13, WALL_PANEL)
    _open(mb, 48, 38, 1, 2, CARPET)
    _wall(mb, 24, 40, 13, 1, WALL_MARBLE)    # vestibule
    _wall(mb, 24, 41, 1, 4, WALL_MARBLE)
    _wall(mb, 36, 41, 1, 4, WALL_MARBLE)
    _open(mb, 29, 40, 3, 1, TILEFLOOR)

    # --- safe-deposit room --------------------------------------------------------------------
    for x in (3, 7, 11, 15):
        mb.wall_prop("deposit_boxes", x)
    mb.wall_prop("cctv", 18.5)
    mb.prop("deposit_box_bank", 5.5, 7.8)
    mb.prop("deposit_box_bank", 14.5, 7.8)
    mb.prop("table", 18, 9.6)
    mb.prop("chair", 18, 8.2, solid=False)

    # --- the vault ----------------------------------------------------------------------------
    for x in (23.5, 27, 33, 36.5):
        mb.prop("cash_cage", x, 4.6)
    mb.prop("vault_rack", 22.4, 9)
    mb.prop("vault_rack", 37.6, 9)
    mb.prop("money_pallet", 26.6, 8.4)
    mb.prop("money_pallet", 33.4, 8.4)
    mb.prop("gold_trolley", 30, 6.8)
    mb.wall_prop("cctv", 30)
    mb.prop_px("vault_door_big", 30 * T, 13 * T - 1)

    # --- counting room ------------------------------------------------------------------------
    mb.wall_prop("alarm_panel", 41.5)
    mb.wall_prop("cctv", 57.5)
    mb.prop("counting_table", 45, 6.4)
    mb.prop("counting_table", 53, 6.4)
    for x in (43.6, 46.4, 51.6, 54.4):
        mb.prop("stool", x, 7.6, solid=False)
    mb.prop("cash_cart", 42.4, 9.6)
    mb.prop("cash_cart", 56.4, 9.6)
    mb.prop("safe_big", 57.6, 4.4)

    # --- secure corridor ----------------------------------------------------------------------
    _on_wall(mb, "cctv", 21.5, 13)
    _on_wall(mb, "cctv", 38.5, 13)
    _on_wall(mb, "alarm_panel", 26, 13)
    mb.prop("guard_desk", 24.5, 15.8)
    mb.prop("chair", 24.5, 14.6, solid=False)
    mb.prop("lockers", 4, 14.6)
    mb.prop("lockers", 6.6, 14.6)
    mb.prop("bench_station", 52, 15)
    mb.prop("water_cooler", 57.6, 14)
    mb.readable("sign_municipal", 34, 16.8, "Vault time lock: opens 09:00, closes 17:00. Two keys and form "
                "V-3 in triplicate.")
    mb.prop_px("vault_gate", 30.5 * T, 20 * T - 1)

    # --- security office ----------------------------------------------------------------------
    _on_wall(mb, "monitor_wall", 6.5, 20)
    _on_wall(mb, "alarm_panel", 12.5, 20)
    mb.prop("guard_desk", 6.5, 23.6)
    mb.prop("chair", 6.5, 22.4, solid=False)
    mb.prop("lockers", 2.4, 26.6)
    mb.prop("lockers", 2.4, 29.4)
    mb.prop("table", 10, 27.4)
    mb.prop("chair_side", 8.6, 27.4, solid=False)
    mb.prop("water_cooler", 13.6, 21.4)

    # --- back office --------------------------------------------------------------------------
    for x in (17, 19.2, 21.4, 38.6, 40.8, 43):
        mb.prop("archive_shelf", x, 20.8)
    _on_wall(mb, "poster_work", 25, 20)
    _on_wall(mb, "clock_wall", 35, 20)
    for x in (20, 25, 35, 40):
        mb.prop("desk_office", x, 24.2)
        mb.prop("chair", x, 25.4, solid=False)
    mb.prop("cash_cart", 26, 28)
    mb.prop("cash_cart", 34, 28)
    mb.prop("filing_cabinet", 17, 27.6)
    mb.prop("water_cooler", 42.8, 27.6)

    # --- loading bay --------------------------------------------------------------------------
    _on_wall(mb, "roller_door", 51.5, 20)
    _on_wall(mb, "cctv", 46, 20)
    mb.prop("armored_van", 52, 25.8)
    mb.prop("cash_cart", 47, 28.4)
    mb.prop("money_pallet", 56.6, 28.6)
    mb.prop("warning_tripod", 46, 22, solid=False)

    # --- teller wall: eight counters, the rates board in the middle ---------------------------
    for n, x in enumerate((16.5, 20, 23.5, 27, 33, 36.5, 40, 43.5), start=1):
        mb.prop(f"bank_counter_{n}", x, 31.4)
    _on_wall(mb, "exchange_board", 29.5, 32)
    _on_wall(mb, "clock_wall", 46.5, 32)

    # --- manager's office ---------------------------------------------------------------------
    _on_wall(mb, "portrait_tractor", 5.5, 32)
    _on_wall(mb, "clock_wall", 9, 32)
    mb.prop("desk_office", 5.5, 34.8)
    mb.prop("chair", 5.5, 33.4, solid=False)
    mb.prop("safe_big", 9.4, 34.2)
    mb.prop("flag_stand", 1.8, 34.6, solid=False)
    mb.prop("filing_cabinet", 1.8, 38.2)
    mb.prop("sofa_velvet", 5, 42.6)
    mb.prop("palm_pot", 9.6, 43.8)

    # --- banking hall -------------------------------------------------------------------------
    for x in list(range(15, 28, 3)) + list(range(33, 46, 3)):
        mb.prop("velvet_rope", x, 34.6, solid=False)
    for (x, y) in ((14.5, 38.6), (45.5, 38.6), (20.5, 38.6), (39.5, 38.6), (14.5, 43.6), (45.5, 43.6)):
        mb.prop("column_marble", x, y)
    mb.prop("statue_bust", 30.5, 37.4)
    mb.prop("queue_machine", 27, 39.4)
    mb.prop("stamp_desk", 35, 38.6)
    mb.prop("brochure_rack", 12.6, 41)
    for (x, y) in ((18, 41.2), (42, 41.2), (18, 43.8), (42, 43.8)):
        mb.prop("bench_station", x, y)
    for (x, y) in ((12.6, 33.6), (47.4, 33.6), (12.6, 44), (47.4, 44)):
        mb.prop("palm_pot", x, y)
    mb.readable("sign_municipal", 22.5, 39.6, "Take a number from the machine and wait to be called. "
                "Non-resident accounts: counter 4.")

    # --- vestibule: metal detector and the door guard ------------------------------------------
    mb.prop("security_arch", 30, 40.2, solid=False)
    mb.prop("guard_desk", 33.4, 42.8)
    mb.readable("sign_municipal", 26, 43.6, "No weapons beyond this point. Bags are searched.")

    # --- deposits and loans -------------------------------------------------------------------
    _on_wall(mb, "poster_work", 53.5, 32)
    for y in (34.8, 38.8, 42.8):
        mb.prop("desk_office", 54, y)
        mb.prop("chair", 54, y + 1.2, solid=False)
    mb.prop("brochure_rack", 57.6, 41)
    mb.prop("palm_pot", 49.6, 43.8)

    # --- light ----------------------------------------------------------------------------------
    for (x, y) in ((8, 6), (30, 6), (49, 6), (12, 15), (30, 15), (48, 15), (7, 25), (22, 24), (38, 24),
                   (51, 25), (6, 38), (18, 36), (30, 36), (42, 36), (30, 42), (53, 38)):
        warm = y >= 32
        mb.light(x, y, radius=76, color=(1.0, 0.88, 0.66) if warm else (0.86, 0.92, 1.0), intensity=0.85)
    return mb
