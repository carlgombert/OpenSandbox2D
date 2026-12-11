"""Como Tap: the neighborhood corner bar on the south lane of town_center and its big interior.

Town: 14x5 corner building at (43, 58) right where the central park path meets the south lane,
with a concrete sidewalk patio, red & blue umbrella tables, A-frame menu, red fire hydrant,
and corner STOP + transit bus sign.

Interior (`interior_como_tap`): 42x22 open neighborhood taproom with:
  - Cool slate-blue-grey painted plaster walls & golden oak baseboards (`WALL_COMO`)
  - West Dining Hall: vintage mural, photo gallery wall, beer-guitar neon, long black vinyl
    banquettes, mahogany & cream tables with condiment caddies, weathered forest-green chairs,
    structural dark wood column & entry half-wall railing
  - Center-North Tap Bar: long L-shaped oak bar with chrome draft towers, barstools, backlit
    bottle shelves, craft beer cooler, chalkboard menu & glowing burger kitchen pass-through
  - Center-South Lounge: green-felt pool table under a trio of glowing crimson tavern lamps
  - East Back Room: twin glowing electronic dartboards, high-back booth, draped warm fairy
    string lights, karaoke TV + rolling AV cart, and corner oak karaoke stage with mic & PA

No NPCs or employees yet — built out ready to explore and populate later.
"""
from __future__ import annotations

from mapkit import *  # noqa: F401,F403
from mapkit import MapBuilder, T, room

CX, CY = 43, 58        # building footprint top-left (14 x 5 tiles -> x 43..56, y 58..62)
DOOR_COL = 8           # recessed bar door at x = 51, y = 62 (apron at 51, 63)

HALL_W, HALL_H = 42, 22
HALL_DOOR = 14


def grounds(mb: MapBuilder) -> None:
    """Place Como Tap, its corner sidewalk patio, umbrella tables and street corner details."""
    # Clear grass lot north of the building (staying cleanly south of the park path at y=52)
    mb.rect(CX - 1, 53, 16, 10, GRASS)

    # Corner sidewalk & generous front patio joining the x=40 park path and row-64 south lane sidewalk
    mb.rect(41, 63, 17, 2, SIDEWALK)
    mb.rect(42, 60, 1, 3, SIDEWALK)

    # Stamp Como Tap building + nighttime glow overlay
    mb.building("bld_como_tap", CX, CY, {DOOR_COL: ("interior_como_tap", HALL_DOOR, HALL_H - 2)})
    mb.prop_px("bld_como_tap_glow", CX * T, (CY + 5) * T + 1, solid=False)

    # Front patio tables with red (folded) and blue (open) umbrellas (outside1.png)
    mb.prop("como_patio_table_red", 45.2, 63.3, solid=True)
    mb.prop("como_patio_table_blue", 48.4, 63.3, solid=True)
    mb.readable("como_aframe", 53.1, 63.2,
                "COMO TAP — FOOD & DRINK. Famous Burgers. 12 Taps. Karaoke nightly. "
                "Kitchen open until 1:30 AM. Patio seating out front.")
    mb.prop("planter_concrete", 55.6, 63.3, solid=True)
    mb.prop("trash_urn", 56.9, 63.2, solid=True)

    # Street corner details matching outside2.png: STOP + bus sign, red fire hydrant & west-wall shrub
    mb.prop("como_corner_sign", 42.0, 64.1, solid=True)
    mb.prop("como_hydrant", 41.1, 63.2, solid=True)
    mb.prop("bush_a", 42.1, 60.2, solid=False)

    # Flanking shade tree on the east buffer toward Block 9 (clear of roof & Block 9 bench)
    mb.prop("tree_birch", 58.6, 58.8)

    # Warm dusk/night sidewalk spill lights
    mb.light(46, 63.5, radius=54, color=(1.0, 0.8, 0.48), intensity=0.55, night=True)
    mb.light(51, 63.5, radius=56, color=(1.0, 0.78, 0.45), intensity=0.65, night=True)

    mb.mark(41, 53, 17, 12)


def interior(doors: dict[str, tuple[int, int]]) -> MapBuilder:
    ax, ay = doors["interior_como_tap"]
    mb = room("interior_como_tap", HALL_W, HALL_H, WOODFLOOR, WALL_COMO, HALL_DOOR, "town_center", ax, ay)

    # Cozy dim neighborhood taproom lighting: cool slate shadows + rich warm pools from lamps & neons
    mb.lighting = {"mode": "indoor", "ambient": [0.46, 0.44, 0.52], "intensity": 1.0}

    # --- Floor zones
    # Warm parquet accent under the pool floor & east back lounge (hardwood planks continue behind bar under rubber mats!)
    mb.rect(18, 11, 11, 8, PARQUET)
    mb.rect(31, 3, 10, 18, PARQUET)
    # Wood-paneled back wall on the east lounge (seen through the archway in inside3.png!)
    mb.rect(31, 0, 10, 3, WALL_WOOD, solid=True)

    # ================================================================== WEST WING: DINING HALL
    # North gallery wall (inside1.png & inside3.png)
    mb.wall_prop("como_mural", 3.0)
    mb.wall_prop("como_photo_gallery_a", 7.3)
    mb.wall_prop("como_neon_guitar", 10.4)
    mb.wall_prop("como_photo_gallery_b", 13.4)
    mb.wall_prop("como_string_lights", 3.8)

    # Seamless continuous black padded vinyl wall banquette (48px = 3.0 tiles exact!)
    for bx in (2.5, 5.5, 8.5, 11.5):
        mb.prop("como_banquette", bx, 3.8, solid=True)

    # Warm walnut tables along the banquette with condiment caddies & upright Como Tap menus
    for tx in (2.5, 5.7, 8.9, 12.1):
        mb.prop("como_table_wood", tx, 5.6, solid=True)
    # Iconic row of weathered forest-green slatted wood chairs facing the banquette tables!
    for cx in (1.8, 3.2, 5.0, 6.4, 8.2, 9.6, 11.4, 12.8):
        mb.prop("como_chair_green_n", cx, 6.9, solid=False)

    # Center dining floor: cream-topped square tables + green slatted chairs + central dark pillar (inside3.png)
    mb.prop("como_pillar", 8.0, 12.8, solid=True)
    for (tx, ty) in ((4.2, 10.8), (11.8, 10.8), (4.2, 15.8), (11.2, 15.8)):
        mb.prop("como_table_cream", tx, ty, solid=True)
        mb.prop("como_chair_green", tx - 0.7, ty - 1.1, solid=False)
        mb.prop("como_chair_green", tx + 0.7, ty - 1.1, solid=False)
        mb.prop("como_chair_green_n", tx - 0.7, ty + 1.2, solid=False)
        mb.prop("como_chair_green_n", tx + 0.7, ty + 1.2, solid=False)

    # Cozy entry vestibule: dark wood half-wall railing + glowing EXIT sign + corner plants (inside3.png)
    mb.prop("como_railing", 10.4, 19.0, solid=True)
    mb.prop("como_exit_sign", 14.0, 20.4, solid=False)
    mb.prop("plant_pot", 1.5, 8.8, solid=True)
    mb.prop("palm_pot", 1.6, 19.4, solid=True)
    mb.prop("como_aframe", 16.0, 19.4, solid=True)

    # ================================================================== CENTER-NORTH: LONG TAP BAR
    # Backbar wall: glowing burger kitchen pass-through, backlit bottle shelves, chalkboard menu
    mb.wall_prop("como_kitchen_pass", 18.2)
    mb.wall_prop("como_backbar_shelves", 23.2)
    mb.wall_prop("como_tap_board", 27.6)
    mb.readable("como_beer_cooler", 29.5, 4.4,
                "COLD CASE. Hamm's, Grain Belt, Surly Furious, Summit EPA, and three unlabeled cans "
                "from someone's cousin's brewery.")

    # Anti-fatigue black rubber bar mats behind the taps (top-anchored so actors walk on top!)
    for mx in (19.0, 22.5, 26.0):
        mb.prop("como_bar_mat", mx, 4.1, solid=False)

    # Long seamless L-shaped golden-oak tap bar (open east end at x=29..30 so you can walk behind!)
    mb.prop("como_bar_side", 16.5, 6.6, solid=True)
    mb.prop("como_bar_register", 18.5, 6.6, solid=True)
    mb.prop("como_bar_taps", 21.5, 6.6, solid=True)
    mb.prop("como_bar_taps", 24.5, 6.6, solid=True)
    mb.readable("como_bar_register_end", 27.5, 6.6,
                "COMO TAP MENU. Famous Tap Burger (double patty, American cheese, fried onions). "
                "Basket of tater tots. 12 rotating taps. Kitchen open until 1:30 AM.")

    # Classic chrome-and-black padded barstools lining the front & west return of the bar
    for sx in (17.8, 19.3, 20.8, 22.3, 23.8, 25.3, 26.8, 28.3):
        mb.prop("como_bar_stool", sx, 8.0, solid=False)
    for sy in (4.5, 6.0):
        mb.prop("como_bar_stool", 15.3, sy, solid=False)

    # ================================================================== CENTER-SOUTH: POOL & LOUNGE
    # Green-felt pool table bathed under the trio of glowing crimson-red tavern bell lamps!
    mb.prop("como_pool_table", 23.2, 15.0, solid=True)
    mb.prop("como_red_lamp", 23.2, 13.4, solid=False)

    # Structural pillar + newspaper/flyer stand marking the open threshold to the east back room
    mb.prop("como_pillar", 30.2, 12.6, solid=True)
    mb.prop("como_news_rack", 30.6, 5.2, solid=True)

    # High-top pub tables around the south lounge
    mb.prop("table_round", 18.6, 18.6, solid=True)
    mb.prop("como_bar_stool", 17.5, 18.8, solid=False)
    mb.prop("como_bar_stool", 19.7, 18.8, solid=False)
    mb.prop("table_round", 27.8, 18.6, solid=True)
    mb.prop("como_bar_stool", 26.7, 18.8, solid=False)
    mb.prop("como_bar_stool", 28.9, 18.8, solid=False)

    # ================================================================== EAST WING: DARTS & KARAOKE
    # Retro beach poster + cue rack + warm fairy string lights along the back lounge wall
    mb.wall_prop("como_poster_beach", 31.8)
    mb.wall_prop("como_cue_rack", 39.6)
    mb.wall_prop("como_string_lights", 35.5)

    # Twin glowing electronic dartboard arcade cabinets side-by-side (inside1.png & inside2.png!)
    mb.prop("como_dartboard", 34.4, 4.7, solid=True)
    mb.readable("como_dartboard", 36.0, 4.7,
                "ELECTRONIC DARTS — CRICKET / 501. High Score: 'DAVE' 412, 'M.K.' 388, 'COMO' 350. "
                "Drop four quarters to play.")

    # Cozy high-back wood/vinyl booth nook right beside the dartboards (inside2.png!)
    mb.prop("como_booth", 32.0, 7.0, solid=True)
    mb.prop("como_table_wood", 32.0, 8.7, solid=True)
    mb.prop("como_chair_green_n", 31.4, 10.0, solid=False)
    mb.prop("como_chair_green_n", 32.6, 10.0, solid=False)

    # Wall-mounted karaoke lyrics TV & rolling black metal AV cart (inside2.png!)
    mb.wall_prop("como_karaoke_tv", 38.2)
    mb.readable("como_av_cart", 38.2, 6.2,
                "KARAOKE SONGBOOK. Thick three-ring binder held together with duct tape. "
                "Pages 142-149 ('Don't Stop Believin'' through 'Friends in Low Places') are heavily worn.")

    # Trio of glowing crimson-red tavern lamps hanging over the open dart/karaoke floor (inside2.png!)
    mb.prop("como_red_lamp", 36.0, 11.2, solid=False)

    # Extra walnut lounge table in the east floor so the room feels lively & cozy
    mb.prop("como_table_wood", 32.2, 13.8, solid=True)
    mb.prop("como_chair_green", 31.6, 12.7, solid=False)
    mb.prop("como_chair_green_n", 32.8, 15.0, solid=False)

    # Corner golden-oak karaoke stage (walkable, top-anchored so actors & mic stand sort above it!)
    mb.prop("como_karaoke_stage", 36.8, 15.3, solid=False)
    mb.readable("como_mic_stand", 36.8, 17.0,
                "The house karaoke mic. Smells faintly of burgers and somebody's spirited rendition of Purple Rain.")
    mb.prop("como_speaker", 34.2, 16.0, solid=True)
    mb.prop("como_speaker", 39.4, 16.0, solid=True)

    # Audience green chairs angled near the karaoke floor
    mb.prop("como_chair_green", 32.2, 17.6, solid=False)
    mb.prop("como_chair_green", 33.4, 19.0, solid=False)
    mb.prop("palm_pot", 39.6, 19.6, solid=True)

    # ================================================================== LIGHTING POOLS
    # Warm dining hall pendant pools over banquette & cream tables
    for (lx, ly) in ((4.0, 6.2), (10.5, 6.2), (4.5, 13.5), (11.5, 13.5)):
        mb.light(lx, ly, radius=74, color=(1.0, 0.80, 0.52), intensity=0.78)
    # Warm glowing tap bar & kitchen pass-through
    mb.light(18.2, 4.6, radius=68, color=(1.0, 0.78, 0.42), intensity=0.85)
    mb.light(23.4, 5.2, radius=82, color=(1.0, 0.76, 0.44), intensity=0.88)
    mb.light(27.5, 7.2, radius=68, color=(1.0, 0.80, 0.50), intensity=0.72)
    # Pool table warm/crimson glow
    mb.light(23.2, 15.4, radius=88, color=(1.0, 0.62, 0.44), intensity=0.82)
    # East wing darts & karaoke glow
    mb.light(35.2, 6.2, radius=72, color=(1.0, 0.65, 0.78), intensity=0.72)
    mb.light(36.8, 16.4, radius=78, color=(1.0, 0.78, 0.54), intensity=0.80)
    # Entry door soft warm spill
    mb.light(14.0, 19.2, radius=60, color=(1.0, 0.76, 0.48), intensity=0.62)

    return mb
