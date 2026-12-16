"""Bespoke props for Malaya Sportivnaya Arena lobby & tactical battleground maps.

Generates:
  - arena_terminal: tactical match control desk with glowing map console
  - arena_armory_bench: loadout customization gunsmith workbench
  - arena_locker: quartermaster military outfit & helmet locker
  - arena_scoreboard: wall-mounted glowing digital scoreboard
  - arena_sandbags: 3-tile stacked sandbag bunker cover
  - arena_barrier_jersey: 2-tile concrete Jersey barrier with hazard stripes
  - arena_container_olive / _blue / _red: 4x2 corrugated steel shipping containers
  - arena_floodlight: tall stadium floodlight mast

Run: python3 props_arena.py [preview.png]
"""
from __future__ import annotations

from pathlib import Path

from pix import Canvas, bayer, hash2, write_prop
from shapes import text_center


def arena_terminal() -> tuple[Canvas, dict]:
    """Wider 60x32 tactical Match Control Desk with glowing radar screens, keyboard deck & Soviet trim."""
    cv = Canvas(60, 32)
    # Shadowed desk body
    cv.rect(2, 13, 56, 17, "graphite")
    cv.frame(2, 13, 56, 17, "coal")
    cv.rect(3, 14, 54, 4, "steel")
    cv.hline(3, 14, 54, "steelight")
    cv.rect(4, 19, 52, 10, "gunmetal")
    # Front Soviet crimson & brass emblem stripe + cooling vents
    cv.hline(4, 22, 52, "crimson")
    cv.hline(4, 23, 52, "oxblood")
    cv.rect(26, 21, 8, 4, "brass")
    cv.rect(27, 22, 6, 2, "crimson")
    for x in range(8, 24, 4):
        cv.vline(x, 25, 3, "coal")
    for x in range(38, 54, 4):
        cv.vline(x, 25, 3, "coal")
    # Twin larger tactical CRT monitors + center status pod
    for mx in (5, 37):
        cv.rect(mx, 2, 18, 12, "steeldark")
        cv.frame(mx, 2, 18, 12, "coal")
        cv.hline(mx + 1, 2, 16, "steelight")
        cv.rect(mx + 2, 4, 14, 7, "deepwater")
        cv.rect(mx + 3, 5, 12, 5, "lagoon")
        cv.hline(mx + 3, 7, 12, "neoncyan")
        cv.vline(mx + 9, 5, 5, "neoncyan")
        cv.set(mx + 6, 6, "signalred")
        cv.set(mx + 12, 8, "signalyellow")
    # Center match-launch console & glowing red button
    cv.rect(25, 5, 10, 9, "soot")
    cv.frame(25, 5, 10, 9, "coal")
    cv.rect(27, 7, 6, 3, "deepwater")
    cv.hline(28, 8, 4, "signalyellow")
    cv.rect(28, 11, 4, 2, "signalred")
    # Keyboard strip on tabletop
    cv.rect(18, 15, 24, 2, "coal")
    for kx in range(19, 41, 2):
        cv.set(kx, 15, "fog")
    return cv, {"anchor": (30, 31), "hitbox": (2, 20, 56, 11)}


def arena_armory_bench() -> tuple[Canvas, dict]:
    """54x30 gunsmithing Armory Loadout Bench with pegboard back, rifle on mat, vise & ammo cans."""
    cv = Canvas(54, 30)
    # Back pegboard panel with hanging magazine & pistol silhouettes
    cv.rect(4, 1, 46, 12, "steeldark")
    cv.frame(4, 1, 46, 12, "coal")
    cv.hline(5, 2, 44, "steel")
    for py in range(4, 11, 2):
        for px in range(7, 47, 4):
            cv.set(px, py, "coal")
    # Hanging rifle silhouette on pegboard
    cv.rect(9, 4, 16, 2, "coal")
    cv.rect(10, 5, 4, 2, "woodmid")
    cv.rect(18, 6, 2, 3, "graphite")
    # Hanging magazines & pistol
    for mx in (30, 34, 38):
        cv.rect(mx, 4, 2, 5, "coal")
        cv.set(mx, 4, "brass")
    cv.rect(43, 5, 4, 2, "coal")
    cv.rect(43, 7, 2, 2, "woodmid")
    # Heavy steel workbench tabletop & lower shelf
    cv.rect(2, 13, 50, 16, "pinedark")
    cv.frame(2, 13, 50, 16, "coal")
    cv.rect(3, 14, 48, 5, "woodmid")
    cv.hline(3, 14, 48, "woodlight")
    # Dark rubber gunsmith mat + rifle laid on tabletop
    cv.rect(7, 15, 24, 3, "graphite")
    cv.hline(9, 16, 18, "steelight")
    cv.rect(9, 16, 4, 2, "umber")
    cv.rect(20, 17, 3, 1, "coal")
    # Red tool chest + steel vise on right of bench
    cv.rect(36, 13, 11, 5, "crimson")
    cv.frame(36, 13, 11, 5, "oxblood")
    cv.hline(37, 15, 9, "brass")
    # Lower ammo cans
    cv.rect(5, 20, 44, 7, "soot")
    for ax in (7, 18, 29, 39):
        cv.rect(ax, 21, 8, 5, "olive")
        cv.frame(ax, 21, 8, 5, "pinedark")
        cv.hline(ax + 1, 22, 6, "sage")
        cv.set(ax + 3, 23, "brass")
    return cv, {"anchor": (27, 29), "hitbox": (2, 19, 50, 10)}


def arena_locker() -> tuple[Canvas, dict]:
    """36x36 olive military Quartermaster Locker with open right bay revealing camo BDU & helmet."""
    cv = Canvas(36, 36)
    cv.rect(2, 3, 32, 32, "olive")
    cv.frame(2, 3, 32, 32, "coal")
    cv.hline(3, 4, 30, "sage")
    # Left closed locker door with louvered vents & brass handle
    cv.rect(4, 6, 13, 27, "pinedark")
    cv.frame(4, 6, 13, 27, "coal")
    cv.hline(5, 7, 11, "olive")
    for vy in (9, 11, 13):
        cv.hline(6, vy, 9, "coal")
    cv.rect(14, 18, 2, 4, "brass")
    # Right open locker bay showing shelf, tactical helmet & hanging woodland BDU!
    cv.rect(18, 6, 14, 27, "night")
    cv.frame(18, 6, 14, 27, "coal")
    cv.hline(19, 14, 12, "steel")  # top shelf
    # Tactical helmet on shelf
    cv.ellipse(25, 11, 4, 3, "olive")
    cv.hline(23, 9, 4, "sage")
    cv.hline(22, 12, 6, "graphite")
    # Hanging military camo jacket inside
    cv.rect(21, 16, 8, 12, "pinedark")
    cv.rect(22, 17, 6, 10, "olive")
    cv.set(23, 19, "umber")
    cv.set(26, 21, "sage")
    cv.set(24, 24, "umber")
    cv.rect(21, 29, 3, 3, "coal")  # combat boots
    cv.rect(26, 29, 3, 3, "coal")
    # Steel helmet resting on top left of cabinet
    cv.ellipse(10, 3, 4, 2, "olive")
    cv.hline(8, 2, 4, "sage")
    return cv, {"anchor": (18, 35), "hitbox": (2, 26, 32, 9)}


def arena_scoreboard() -> tuple[Canvas, dict]:
    """Wall-mounted digital arena scoreboard."""
    cv = Canvas(56, 20)
    cv.rect(1, 1, 54, 18, "coal")
    cv.frame(1, 1, 54, 18, "steel")
    cv.hline(2, 2, 52, "graphite")
    cv.rect(3, 3, 22, 14, "night")
    cv.rect(31, 3, 22, 14, "night")
    text_center(cv, 14, 5, "ALP", "sky")
    text_center(cv, 42, 5, "BRV", "signalred")
    cv.hline(6, 13, 16, "neonblue")
    cv.hline(34, 13, 16, "crimson")
    cv.rect(26, 6, 4, 8, "soot")
    cv.set(27, 8, "signalyellow")
    cv.set(27, 11, "signalyellow")
    return cv, {"anchor": (28, 20), "hitbox": None}


def arena_sandbags() -> tuple[Canvas, dict]:
    """3-tile wide stacked sandbag chest-high cover wall."""
    cv = Canvas(48, 20)
    # 3 staggered rows of burlap sandbags
    bag_cols = [("umber", "toast", "tan"), ("sepia", "tan", "biscuit")]
    for row_i, y in enumerate((12, 7, 3)):
        offset = 4 if row_i == 1 else 0
        count = 4 if row_i != 1 else 3
        for bi in range(count):
            bx = 2 + offset + bi * 11
            d, b, l = bag_cols[(bi + row_i) % 2]
            cv.rect(bx, y, 10, 6, b)
            cv.hline(bx + 1, y, 8, l)
            cv.hline(bx, y + 5, 10, d)
            cv.vline(bx, y + 1, 4, d)
            cv.vline(bx + 9, y + 1, 4, d)
            cv.set(bx + 2, y + 2, d)
            cv.set(bx + 7, y + 3, d)
    cv.outline("coal")
    return cv, {"anchor": (24, 19), "hitbox": (2, 11, 44, 8)}


def arena_barrier_jersey() -> tuple[Canvas, dict]:
    """2-tile concrete Jersey tactical barrier with hazard stripe."""
    cv = Canvas(32, 18)
    # Tapered concrete top & flared base
    cv.rect(2, 3, 28, 4, "fog")
    cv.hline(2, 3, 28, "silver")
    cv.rect(1, 7, 30, 6, "concrete")
    cv.rect(0, 13, 32, 4, "pavement")
    cv.hline(0, 16, 32, "graphite")
    # Diagonal hazard stripes on top face
    for x in range(4, 28, 6):
        cv.rect(x, 4, 3, 2, "signalyellow")
        cv.rect(x + 3, 4, 2, 2, "coal")
    # Weathering chips
    for x in (6, 15, 24):
        cv.set(x, 10, "cinder")
        cv.set(x + 1, 14, "coal")
    cv.outline("coal")
    return cv, {"anchor": (16, 17), "hitbox": (1, 10, 30, 7)}


def arena_container(ramp: tuple[str, str, str, str], accent: str) -> tuple[Canvas, dict]:
    """4x2 tile corrugated steel shipping container (64x44 px, 3/4 view)."""
    d, b, l, hi = ramp
    cv = Canvas(64, 44)
    # Roof (top 22px)
    for y in range(2, 22):
        for x in range(2, 62):
            rib = (x % 4 == 0)
            c = d if rib else (hi if (x % 4 == 1) else l)
            if y == 2:
                c = hi
            elif y == 21:
                c = d
            cv.set(x, y, c)
    # Front corrugated wall (y=22..41)
    for y in range(22, 42):
        for x in range(2, 62):
            rib = (x % 4 == 0)
            c = d if rib else (l if x % 4 == 1 else b)
            if y == 22:
                c = d
            elif y >= 40:
                c = d
            if y >= 36 and hash2(x, y, 91) < 0.08:
                c = "bark" if b != "crimson" else "coal"
            cv.set(x, y, c)
    # Corner castings & frame rails
    cv.frame(1, 1, 62, 42, "coal")
    for cx in (2, 58):
        for cy in (2, 19, 38):
            cv.rect(cx, cy, 4, 4, "graphite")
            cv.set(cx + 1, cy + 1, "steelight")
    # Center painted tactical stripe / code mark
    cv.rect(24, 28, 16, 5, accent)
    cv.frame(24, 28, 16, 5, d)
    cv.hline(26, 30, 12, "ivory")
    return cv, {"anchor": (32, 43), "hitbox": (2, 25, 60, 18), "extra": {"fadeBehind": True}}


def arena_floodlight() -> tuple[Canvas, dict]:
    """Tall galvanized stadium floodlight mast with quad lamp bank."""
    cv = Canvas(16, 48)
    # Concrete base plinth
    cv.rect(4, 42, 8, 5, "concrete")
    cv.frame(4, 42, 8, 5, "coal")
    cv.hline(5, 43, 6, "silver")
    # Lattice mast pole
    cv.rect(7, 10, 2, 32, "steel")
    cv.vline(7, 10, 32, "steelight")
    cv.vline(8, 10, 32, "graphite")
    for y in range(14, 40, 6):
        cv.hline(6, y, 4, "steeldark")
    # Quad floodlamp housing
    cv.rect(2, 2, 12, 8, "graphite")
    cv.frame(2, 2, 12, 8, "coal")
    cv.hline(3, 3, 10, "steelight")
    for lx in (4, 8):
        cv.rect(lx, 5, 3, 3, "lamplight")
        cv.hline(lx, 5, 3, "white")
    return cv, {"anchor": (8, 47), "hitbox": (4, 41, 8, 6), "extra": {"fadeBehind": True}}


def generate() -> list[tuple[str, Canvas]]:
    specs = [
        ("arena_terminal", *arena_terminal()),
        ("arena_armory_bench", *arena_armory_bench()),
        ("arena_locker", *arena_locker()),
        ("arena_scoreboard", *arena_scoreboard()),
        ("arena_sandbags", *arena_sandbags()),
        ("arena_barrier_jersey", *arena_barrier_jersey()),
        ("arena_container_olive", *arena_container(("pinedark", "olive", "sage", "thicket"), "brass")),
        ("arena_container_blue", *arena_container(("navy", "denim", "denimmid", "sky"), "sky")),
        ("arena_container_red", *arena_container(("oxblood", "maroon", "crimson", "coral"), "signalred")),
        ("arena_floodlight", *arena_floodlight()),
    ]
    out = []
    for pid, cv, meta in specs:
        write_prop(cv, pid, anchor=meta["anchor"], hitbox=meta["hitbox"], **meta.get("extra", {}))
        out.append((pid, cv))
    return out


if __name__ == "__main__":
    import sys
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/props_arena.png")
    sheet(items, out, scale=3, cols=3)
    print("wrote", len(items), "->", out)
