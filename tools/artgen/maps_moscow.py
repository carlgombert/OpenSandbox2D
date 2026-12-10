"""Moscow: the capital at the far end of the express line, with its terminal hall, casino and bank.

Rows, north to south (every building faces south, so a block's roof rises over
the ground north of its footprint; that ground is made solid and dressed):

   0-8    fence, tracks, the express platform (east of the terminal)
   9-21   hotel, terminal, concourse + metro, Registry, telegraph office
  22-35   station square: fountain, taxi rank
  36-43   the avenue (six lanes, two crossings)
  44-48   the garden: eternal flame, flowerbeds, hedges
  49-63   the Kremlin: palace and domes behind a red wall with a clock-tower gate
  64-82   the red square: department store, gate, cathedral
  83-87   a street
  88-104  the terrace: flats, casino, state bank, theatre; Poet's Square
 105-111  the boulevard
 112-120  the park and embankment: wheel, carousel
 121-127  parapet and river
"""
from __future__ import annotations

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, room

W, H = 176, 128
PLATFORM_X = 78                     # the goods platform (the Express stops inside Central Terminal)
DOORS: dict[str, tuple[int, int]] = {}


def _flat(mb: MapBuilder, pid: str, px: float, py: float) -> None:
    mb.prop_px(pid, px, py, solid=False, flat=True)


def _glow(mb: MapBuilder, pid: str, x: int, y: int, d: int) -> None:
    mb.prop_px(pid, x * T, (y + d) * T + 1, solid=False)


def _hidden(mb: MapBuilder, x: int, y: int, w: int, h: int, tile: int = GRASS) -> None:
    """Ground that a roof covers: painted, then made solid so nobody walks about unseen."""
    mb.rect(x, y, w, h, tile, solid=True)


def _road(mb: MapBuilder, y0: int, lanes: int, crossings: list[int], cars: list[tuple[str, float, float]]) -> None:
    """Sidewalk, `lanes` rows of asphalt, sidewalk. Markings are flat props; crossings are 4 tiles wide."""
    mb.rect(0, y0, W, 1, SIDEWALK)
    mb.rect(0, y0 + 1, W, lanes, ASPHALT)
    mb.rect(0, y0 + lanes + 1, W, 1, SIDEWALK)
    mb.solid(0, y0, 2, lanes + 2)
    mb.solid(W - 2, y0, 2, lanes + 2)
    mid = (y0 + 1 + lanes / 2) * T

    def crossing(x):
        return any(c - 1 <= x <= c + 4 for c in crossings)
    for x in range(2, W - 2):
        if crossing(x):
            continue
        _flat(mb, "center_line", x * T + 8, mid + 2)
        if lanes >= 4 and x % 2 == 0:
            _flat(mb, "lane_dash", x * T + 8, mid - lanes / 4 * T)
            _flat(mb, "lane_dash", x * T + 8, mid + lanes / 4 * T)
    for c in crossings:
        for r in range(y0 + 1, y0 + 1 + lanes):
            _flat(mb, "crosswalk", c * T + 16, (r + 1) * T - 1)
            _flat(mb, "crosswalk", (c + 2) * T + 16, (r + 1) * T - 1)
    for x in range(9, W - 9, 23):
        _flat(mb, "manhole", x * T + 5, (y0 + 1 + (x % 3)) * T + 10)
    for (pid, x, y) in cars:
        mb.prop(pid, x, y, solid=True)


# ====================================================================== the city
def moscow() -> MapBuilder:
    mb = MapBuilder("moscow", W, H, fill=GRANITE, seed=41)
    rng = mb.rng

    # --- tracks and the platform ---------------------------------------------------------------
    mb.rect(0, 0, W, 2, GRASS, solid=True)
    mb.rect(0, 2, W, 5, GRAVEL)
    mb.rect(0, 3, W, 1, RAIL)
    mb.rect(0, 5, W, 1, RAIL)
    mb.solid(0, 2, W, 5)
    for x in range(0, W, 2):
        mb.prop("fence_concrete", x + 0.5, 1, solid=False)
    _hidden(mb, 0, 7, 58, 10, GRANITE)                  # behind the hotel and the terminal
    _hidden(mb, 101, 7, W - 101, 10, GRAVEL)            # behind the ministry and the telegraph
    mb.rect(58, 7, 43, 2, PLATFORM)
    mb.prop("platform_canopy", 66, 7.4, solid=False)
    mb.prop("platform_canopy", 91, 7.4, solid=False)
    mb.prop("bench_station", 63, 8)
    mb.prop("bench_station", 94, 8)
    mb.prop("lamp_msk", 59, 8)
    mb.prop("lamp_msk", 71, 8)
    mb.prop("lamp_msk", 86, 8)
    mb.prop("lamp_msk", 99, 8)
    mb.prop("signal_light", 100, 7)
    mb.prop("suitcase_stack", 83, 8)
    # the Express stops inside Central Terminal now; this is the goods platform, fenced off from the concourse
    mb.solid(58, 7, 43, 2)
    for x in range(58, 101, 2):
        mb.prop("fence_concrete", x + 0.5, 8.4, solid=False)

    # --- north blocks: hotel, terminal, concourse, metro, Registry, telegraph -------------------
    mb.solid(0, 17, 2, 5); mb.solid(20, 17, 1, 5)
    mb.building("bld_msk_hotel", 2, 17, {9: ("interior_moscow_hotel", 15, 14)})
    mb.building("bld_msk_terminal", 21, 16, {18: ("interior_moscow_station", 14, 12)})
    _glow(mb, "bld_msk_hotel_glow", 2, 17, 5)
    _glow(mb, "bld_msk_terminal_glow", 21, 16, 6)
    # concourse between the terminal and the ministry
    mb.rect(58, 9, 43, 13, GRANITE)
    mb.rect(58, 9, 43, 1, PLAZA)
    mb.prop("kiosk_press", 62, 11)
    mb.prop("flower_stall", 74, 11)
    mb.prop("street_clock", 80, 12)
    mb.prop("bench_park", 67, 14)
    mb.prop("bench_park", 86, 14)
    mb.prop("trash_urn", 70, 14)
    mb.prop("lamp_msk", 60, 16)
    mb.prop("lamp_msk", 76, 17)
    mb.readable("job_board", 70, 19.6, "JOBS. Porters wanted at Central Terminal, paid per bag. Courier, "
                "must know the city. Queue-holder for the Registry, by the hour. Ask at the hotel desk.")
    mb.readable("sign_municipal", 64, 18, "Moscow, Central Terminal. The Moscow Express to the Terminus, Rîbniţa line, from Platform 1 inside the terminal. Tickets in the booking hall. Goods platform: staff only.")
    mb.building("bld_msk_metro", 90, 18)
    _glow(mb, "bld_msk_metro_glow", 90, 18, 3)
    mb.prop("metro_sign", 99, 20)
    mb.prop("tree_spruce_blue", 88, 17)
    # east
    mb.solid(101, 17, 3, 5); mb.solid(126, 17, 3, 5); mb.solid(145, 17, 2, 5); mb.solid(165, 17, W - 165, 5)
    mb.building("bld_msk_ministry", 104, 17, {11: ("interior_moscow_registry", 20, 22)})
    mb.building("bld_msk_post", 129, 17)
    mb.building("bld_msk_stalinka_c", 147, 17)
    # Tolik's lockup: a row of garages backing on to the sidings; his is number 04
    mb.building("bld_garages", 164, 18, {6: ("interior_moscow_garage", 9, 10)})
    mb.solid(164, 21, 12, 1)
    mb.solid(170, 21, 1, 1, v=False)
    mb.prop("tire_stack", 175.2, 21.6, solid=False)
    mb.readable("sign_metal", 172.6, 21.4, "Garages 01-06. Private. No parking in front of the doors. "
                "04: TOLIK, repairs.", solid=False)

    # --- station square ------------------------------------------------------------------------
    mb.rect(2, 22, W - 4, 14, GRANITE)
    mb.solid(0, 22, 2, 14); mb.solid(W - 2, 22, 2, 14)
    mb.rect(30, 24, 19, 10, COBBLE)                     # the fountain's setts
    mb.prop("fountain_big", 39, 30)
    for x in (24, 54):
        mb.prop("flowerbed_round", x, 28)
        mb.prop("bench_park", x, 32)
    for x in (31, 47):
        mb.prop("bench_park", x, 34.4)
    mb.prop("pigeons", 35, 33.5, solid=False)
    mb.prop("pigeons", 45, 25.5, solid=False)
    mb.prop("cart_icecream", 57, 24)
    mb.prop("tree_spruce_blue", 17, 23)
    # the west rail underpass: a road ramp diving north under the sidings (Tolik waits here on the day)
    mb.rect(2, 24, 12, 11, ASPHALT)
    mb.prop("underpass_ramp", 7.5, 33, solid=False, flat=True)
    mb.solid(2, 24, 12, 3)                               # portal and bridge
    mb.solid(2, 27, 1, 7); mb.solid(12, 27, 2, 7)        # kerb walls
    mb.readable("sign_metal", 14.4, 33.6, "Underpass closed to pedestrians. Vehicles only. Height 3.2 m.",
                solid=False)
    for x in (15, 22, 58, 68, 80, 96, 112, 126, 136, 153):
        mb.prop("lamp_msk", x, 34.6)
    for x in (26, 52):
        mb.prop("lamp_msk", x, 23)
    # taxi rank
    mb.rect(62, 31, 22, 4, ASPHALT)
    for x in (62, 72, 82):
        _flat(mb, "lane_dash", x * T + 8, 31 * T + 1)
    mb.prop("car_volga_taxi", 65, 33.4)
    mb.prop("car_volga_taxi", 70.5, 33.4)
    mb.prop("car_volga_cream", 77, 33.4)
    mb.readable("sign_metal", 61, 30.6, "TAXI. Licensed taxis only. Agree the fare before you get in.")
    # ministry and telegraph forecourts
    for x in (106, 123):
        mb.prop("banner_red", x, 22.6)
    for x in (110, 119):
        mb.prop("banner_red", x, 22.6)
    mb.readable("sign_municipal", 114.5, 23, "State Registry. Wills, deeds, pensions, permits. Take a number inside. Rîbniţa matters: ask at the Representation desk, east corridor.")
    mb.prop("phone_booth", 131, 22.6)
    mb.prop("phone_booth", 133, 22.6)
    mb.prop("kiosk_press", 142, 23)
    mb.readable("sign_municipal", 137, 23, "Central Telegraph. Telegrams, parcels, long-distance calls. Calls to Rîbniţa from booth 4, booked by the hour.")
    mb.prop("flower_stall", 151, 23)
    for x in (92, 116, 140):                             # planted strip across the east of the square
        mb.prop("flowerbed_long", x, 28.6)
    for x in (86, 98, 104, 110, 122, 128, 134, 146, 152):
        mb.prop("tree_spruce_blue", x, 28.6)
    for x in (92, 116, 140):
        mb.prop("bench_park", x - 1.5, 31)
        mb.prop("bench_park", x + 1.5, 31)
        mb.prop("trash_urn", x, 31)
    mb.prop("billboard_bank", 146, 34.4)
    mb.prop("bus_stop", 90, 35.2)
    mb.readable("sign_metal", 87, 35, "Trolleybus 12: Station Square, the Avenue, the Boulevard, the Embankment. Every 8 minutes, 6:00 to 0:30.")
    mb.prop("gai_booth", 103, 30)

    # Dolgov's lot: fifteen numbered spaces in three rows; a long black car in space 14
    lx, ly = 154, 23
    mb.rect(lx, ly, 20, 12, ASPHALT)
    for row, by in enumerate((24, 28, 32)):
        for b in range(6):
            _flat(mb, "bay_line", (lx + b * 4) * T, (by + 2) * T - 1)
        for b in range(5):
            _flat(mb, f"bay_num_{row * 5 + b + 1}", (lx + b * 4 + 2) * T, (by + 2) * T - 3)
    mb.prop("car_chaika", 167.6, 33.6)                   # space 14
    mb.prop("car_volga_black", 159.6, 25.6)              # space 2
    mb.prop("car_volga_cream", 171.6, 29.6)              # space 10
    mb.prop("car_volga_taxi_w", 155.6, 33.6)             # space 11
    mb.readable("sign_parking", 153, 23.6, "Parking for residents and visitors. Spaces 1 to 15. Park in your "
                "own numbered space only.")
    mb.prop("lamp_msk", 173, 34.6)

    # --- the avenue ----------------------------------------------------------------------------
    _road(mb, 36, 6, [36, 132], [
        ("car_chaika", 96, 41.6), ("car_volga_black", 120, 41.6), ("trolleybus", 20, 42.0),
        ("car_volga_cream_w", 58, 38.6), ("car_volga_taxi_w", 150, 38.6), ("trolleybus_w", 106, 39.0),
        ("car_volga_black_w", 160, 38.6),
    ])
    for x in (35, 41, 131, 137):
        mb.prop("traffic_light", x, 36.4 if x in (35, 131) else 43.4)
    for x in (12, 26, 50, 64, 78, 92, 106, 120, 146, 160):
        mb.prop("lamp_msk", x, 43.6)

    # --- the garden ----------------------------------------------------------------------------
    mb.rect(2, 44, 137, 5, GRASS)
    _hidden(mb, 139, 44, W - 139, 15)                    # behind the cathedral and the flats
    mb.rect(2, 46, 137, 1, GRANITE)
    mb.rect(36, 44, 4, 5, GRANITE)
    mb.rect(130, 44, 9, 5, GRANITE)
    mb.rect(55, 44, 11, 5, GRANITE)                      # the flame's terrace
    mb.rect(57, 45, 7, 3, MARBLE)
    mb.prop("eternal_flame", 60, 46.6)
    mb.prop("wreath", 57.5, 47.6, solid=False)
    mb.prop("wreath", 62.5, 47.6, solid=False)
    for x in (55.6, 64.4):
        mb.prop("tree_spruce_blue", x, 47.8)
    mb.readable("sign_municipal", 66, 47.6, "Eternal Flame. Remove your hat. No smoking, no sitting on the slab.")
    for (pid, x, y) in (("flowerbed_long", 20, 45.4), ("flowerbed_long", 92, 45.4), ("flowerbed_long", 115, 45.4),
                        ("flowerbed_round", 46, 47.8), ("flowerbed_round", 76, 47.8), ("flowerbed_round", 104, 47.8)):
        mb.prop(pid, x, y)
    for x in (11, 28, 71, 84, 98, 123):
        mb.prop("bench_park", x, 47.8)
    for x in range(3, 137, 2):                           # hedge along the Kremlin side
        if 35 <= x <= 40 or 54 <= x <= 66 or x >= 129:
            continue
        mb.prop("hedge_low", x + 0.5, 48.6, solid=False)
    mb.solid(2, 48, 34, 1); mb.solid(41, 48, 13, 1); mb.solid(67, 48, 62, 1)

    # --- the Kremlin -----------------------------------------------------------------------------
    _hidden(mb, 0, 49, W, 15)
    _hidden(mb, 0, 49, 36, 15, PLAZA)
    mb.rect(36, 49, 4, 15, GRANITE, solid=False)         # west passage, past the department store
    mb.rect(130, 49, 9, 15, GRANITE, solid=False)        # east passage, past the cathedral
    mb.building("bld_msk_gum", 1, 58)
    mb.building("bld_msk_palace", 44, 58)
    mb.building("bld_msk_domes", 92, 58)
    mb.building("bld_msk_domes", 110, 58)
    for x in (67, 71, 75, 79, 102, 106, 120, 124):
        mb.prop("tree_spruce_blue", x + 0.5, 57, solid=False)
    for x in range(42, 129, 5):
        if not 80 <= x <= 89:
            mb.prop("tree_spruce_blue", x + rng.uniform(-0.5, 0.5), 51.5, solid=False)
    mb.building("bld_msk_ktower", 40, 62)
    for x in (43, 47, 51, 55, 59):
        mb.building("bld_msk_kwall", x, 63)
    mb.building("bld_msk_ktower", 63, 62)
    for x in (66, 70, 74, 78):
        mb.building("bld_msk_kwall", x, 63)
    mb.building("bld_msk_clocktower", 82, 61)
    _glow(mb, "bld_msk_clocktower_glow", 82, 61, 3)
    for x in (88, 92, 96, 100):
        mb.building("bld_msk_kwall", x, 63)
    mb.building("bld_msk_ktower", 104, 62)
    for x in (107, 111, 115, 119, 123):
        mb.building("bld_msk_kwall", x, 63)
    mb.building("bld_msk_ktower", 127, 62)
    mb.building("bld_msk_cathedral", 139, 58)
    mb.building("bld_msk_stalinka_b", 156, 59)
    mb.prop("tree_spruce_blue", 154, 62.5, solid=False)

    # --- the red square -------------------------------------------------------------------------
    mb.rect(2, 64, W - 4, 19, GRANITE)
    mb.solid(0, 64, 2, 19); mb.solid(W - 2, 64, 2, 19)
    mb.rect(2, 64, W - 4, 1, PLAZA)                      # kerb along the wall
    for x in range(44, 132, 8):                          # floodlights washing the wall at night
        mb.light(x, 64.5, radius=96, color=(1.0, 0.78, 0.5), intensity=0.75, night=True)
    for x in (18, 146, 164):
        mb.light(x, 64.5, radius=96, color=(1.0, 0.86, 0.62), intensity=0.6, night=True)
    for x in range(14, W - 4, 12):                       # marble bands through the setts
        mb.rect(x, 65, 1, 18, PLAZA)
    for y in (70, 77):
        mb.rect(2, y, W - 4, 1, PLAZA)
    for x in list(range(45, 80, 6)) + [81, 88] + list(range(93, 128, 6)):
        mb.prop("banner_red", x, 65.4)
    mb.rect(78, 71, 14, 5, COBBLE)                       # the parade ground before the gate
    for x in (76, 94):
        mb.prop("banner_red", x, 73.5)
    for x in (66, 104):
        mb.prop("flowerbed_long", x, 74)
    mb.prop("flower_stall", 8, 65.4)
    mb.prop("souvenir_stall", 24, 66)
    mb.prop("cart_icecream", 31, 65.4)
    mb.readable("sign_municipal", 15, 65, "State Department Store. Open 8:00 to 21:00, closed Sundays. Imported goods on the second floor, by coupon.")
    mb.readable("sign_municipal", 146, 65, "Cathedral. Closed for restoration. Keep clear of the scaffolding.")
    mb.readable("sign_municipal", 92, 65, "The gate clock keeps the official time of the capital. Set your watch here.")
    for x in (10, 24, 46, 60, 74, 96, 110, 124, 142, 158, 170):
        mb.prop("lamp_msk", x, 81.6)
    for x in (52, 118):
        mb.prop("flowerbed_round", x, 73)
    mb.prop("souvenir_stall", 160, 70)
    mb.prop("cart_icecream", 135, 76)
    for _ in range(9):
        mb.prop("pigeons", rng.uniform(20, 160), rng.uniform(68, 80), solid=False)

    # --- a street ------------------------------------------------------------------------------
    _road(mb, 83, 3, [60, 140], [("car_volga_black_w", 30, 84.6), ("car_volga_taxi", 100, 86.6),
                                 ("car_volga_cream", 168, 86.6)])

    # --- the terrace: flats, casino, bank, theatre; Poet's Square --------------------------------
    _hidden(mb, 0, 88, 60, 17, PLAZA)
    _hidden(mb, 65, 88, 64, 17, PLAZA)
    mb.solid(0, 88, 2, 17); mb.solid(W - 2, 88, 2, 17)
    for i, x in enumerate(list(range(3, 59, 3)) + list(range(66, 128, 3))):
        mb.prop("bush_lilac" if i % 2 else "bush_a", x, 88.2, solid=False)
    mb.building("bld_msk_stalinka_a", 2, 100)
    mb.building("bld_casino", 21, 100, {7: ("interior_moscow_casino", 14, 15)})
    _glow(mb, "bld_casino_glow", 21, 100, 5)
    mb.building("bld_msk_bank", 37, 99, {11: ("interior_moscow_bank", 30, 44)})
    mb.rect(60, 88, 5, 17, GRANITE, solid=False)         # passage to the boulevard
    mb.prop("lamp_msk", 60, 96)
    # the service gate (story props swap it open once the chain is cut) and Slava's van parked across it
    mb.prop("alley_gate_chained", 62, 89)
    mb.prop("van_liquor", 62, 93.4)
    mb.prop("crate_stack", 64.2, 95.4)
    mb.prop("dumpster", 60.4, 101.2)
    mb.building("bld_msk_theatre", 65, 98)
    mb.building("bld_msk_stalinka_b", 91, 100, {9: ("interior_moscow_surplus", 4, 12)})
    mb.prop("sign_tackle", 98.4, 104.6, solid=False)
    mb.building("bld_msk_stalinka_c", 110, 100)
    # Poet's Square
    mb.rect(129, 88, 45, 17, GRANITE, solid=False)
    mb.rect(141, 91, 21, 11, COBBLE)
    mb.prop("statue_poet", 151, 97)
    for (x, y) in ((144, 93), (158, 93), (144, 100), (158, 100)):
        mb.prop("bench_park", x, y)
    for x in (134, 168):
        mb.prop("flowerbed_long", x, 95)
    for (x, y) in ((131, 89.5), (171, 89.5), (131, 103), (171, 103)):
        mb.prop("tree_spruce_blue", x, y)
    for (x, y) in ((141, 90), (161, 90), (141, 103.6), (161, 103.6)):
        mb.prop("lamp_msk", x, y)
    mb.prop("kiosk_press", 166, 103.4)
    mb.prop("pigeons", 148, 101, solid=False)
    mb.readable("sign_municipal", 154.5, 97.6, "To the poet, from a grateful people. Flowers may be laid at the plinth. Do not climb the plinth.")

    # --- the boulevard -------------------------------------------------------------------------
    _road(mb, 105, 4, [60, 150], [("car_chaika_w", 52, 106.6), ("car_volga_black_w", 22, 106.6),
                                  ("car_volga_taxi_w", 33, 106.6), ("trolleybus", 100, 109.0),
                                  ("car_volga_cream", 136, 108.6)])
    for x in (8, 18, 40, 56, 74, 88, 104, 120, 136, 164):
        mb.prop("lamp_msk", x, 105.2)
    mb.readable("sign_municipal", 33, 104.6, "CASINO TROIKA. Open all night. Over 18s only. No tracksuits.")
    mb.readable("sign_municipal", 55, 104.6, "STATE BANK. Deposits, transfers, currency exchange. Monday to Friday, 9:00 to 17:00.")

    # --- the park and embankment ---------------------------------------------------------------
    mb.rect(2, 111, W - 4, 8, GRASS)
    mb.solid(0, 111, 2, 11); mb.solid(W - 2, 111, 2, 11)
    for x in range(4, W - 4, 5):
        if not (58 <= x <= 66 or 148 <= x <= 156):
            mb.prop("tree_linden_b", x + rng.uniform(-0.4, 0.4), 111.4)
    mb.rect(2, 115, W - 4, 1, PATH)
    mb.rect(60, 111, 5, 5, PATH)
    mb.rect(150, 111, 5, 5, PATH)
    mb.rect(2, 119, W - 4, 2, GRANITE)                   # embankment walk
    mb.rect(30, 116, 3, 3, PATH); mb.rect(96, 116, 3, 3, PATH)
    mb.prop("bus_stop_dacha", 156.5, 111.6)
    mb.readable("sign_metal", 158.6, 111.6, "Bus 459: the ring road, the Dacha Settlement. Hourly, more or less.",
                solid=False)
    mb.prop("ferris_wheel", 120, 118)
    mb.prop("carousel", 84, 117.6)
    mb.prop("cart_icecream", 70, 114)
    mb.prop("flower_stall", 140, 117.6)
    for x in (12, 42, 106, 160):
        mb.prop("flowerbed_round", x, 117.6)
    for x in (22, 52, 76, 136, 166):
        mb.prop("bench_park", x, 114.4)
    for x in (9, 27, 47, 57, 101, 145, 170):
        mb.prop("hedge_low", x, 117.6)
    # parapet and river
    mb.rect(0, 121, W, 1, GRANITE, solid=True)
    for x in range(0, W, 2):
        mb.prop("parapet_granite", x + 0.5, 121, solid=False)
    mb.rect(0, 122, W, H - 122, WATER, solid=True)
    mb.prop("river_boat", 44, 125.4, solid=False)
    mb.prop("river_boat", 132, 126.2, solid=False)
    for x in (6, 24, 46, 68, 90, 112, 134, 156, 170):
        mb.prop("lamp_msk", x, 120.2)

    mb.spawn = (39, 22)                                 # the terminal's front steps
    for d in mb.doors:                                   # interiors send the player back to these aprons
        DOORS[d["target"]] = (d["x"], d["y"] + 1)
    return mb


def generate() -> list[MapBuilder]:
    import maps_moscow_bank
    import maps_moscow_interiors
    DOORS.clear()
    built = [moscow()]
    built += maps_moscow_interiors.generate(DOORS)
    built += [maps_moscow_bank.bank(DOORS)]
    import maps_endgame
    built += maps_endgame.generate(DOORS)
    return built
