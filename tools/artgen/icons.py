"""Item icons (16x16) and small HUD glyphs for the inventory, hotbar and toasts.

Writes content/icons/<id>.sprite.json (loaded by SpriteFactory). Item icons are
named icon_<item id> (items.json may override with "icon"); HUD glyphs are ui_*.
Light from the upper left; every icon gets a dark selective outline so it reads
on the dark slot background.

Run:  python3 icons.py [preview.png]
"""
from __future__ import annotations

import math

from pix import CONTENT, Canvas, RAMPS, _dump, darker, lighter
from shapes import box
from icons_furniture import furniture_icons
from icons_fish import FISH_ICONS
from icons_story import STORY_ICONS

S = 16
OUT = CONTENT / "icons"

WOOD = ["trunkshadow", "bark", "barkmid", "wood", "woodmid", "woodlight", "plank"]
BRASS = ["brassdark", "golddark", "brass", "gold", "honey", "cream"]
KRAFT = ["umber", "sepia", "toast", "tan", "biscuit", "sawdust"]


def grid(rows: list[str], key: dict[str, str], w: int = S, h: int = S, ox: int = 0, oy: int = 0) -> Canvas:
    cv = Canvas(w, h)
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch not in ". ":
                cv.set(ox + x, oy + y, key[ch])
    return cv


def finish(cv: Canvas, outline: str | None = None) -> Canvas:
    """Dark outline on every side (selective unless a colour is given)."""
    cv.outline(color=outline, darken=3)
    return cv


# ---------------------------------------------------------------- weapons & tools
def pistol() -> Canvas:
    rows = [
        "................",
        "................",
        "................",
        "............h...",
        "..hhhhhhhhhhhhh.",
        ".hlllllllllllllk",
        ".lsssssssssssssk",
        ".kdddddddddddddk",
        "..kGGGkdddk.....",
        "..GRRGk.k.k.....",
        "..GRGGk..kk.....",
        ".GRRGk..........",
        ".GRGGk..........",
        "GRRGk...........",
        "kkkk............",
        "................",
    ]
    key = {"h": "chrome", "l": "steel", "s": "iron", "d": "lead", "k": "graphite",
           "G": "bark", "R": "barkmid"}
    return finish(grid(rows, key))


def shotgun() -> Canvas:
    rows = [
        "................",
        "............ho..",
        "...........lsko.",
        "..........lsk...",
        ".........lsk....",
        "........lsk.....",
        ".......Wwk......",
        "......Wwk.......",
        ".....lmd........",
        "....WwgD........",
        "...WWwkD........",
        "..WWWwk.........",
        ".WWWwk..........",
        ".WWwwk..........",
        "..kkk...........",
        "................",
    ]
    key = {"h": "chrome", "o": "soot", "l": "steelight", "s": "iron", "k": "graphite", "m": "lead",
           "d": "irondark", "W": "cinnamon", "w": "sienna", "g": "brass", "D": "brassdark"}
    return finish(grid(rows, key))


def rifle() -> Canvas:
    rows = [
        "...............h",
        "..............hk",
        ".............hk.",
        "........fk..hk..",
        ".......sKk.hk...",
        "......sKk.Wk....",
        ".....fKkmWk.....",
        "......mmWk......",
        ".....mmmk.......",
        "....WWmkDd......",
        "...WWwk.Dd......",
        "..WWwk...d......",
        ".WWwwk..........",
        ".Wwwk...........",
        "..kk............",
        "................",
    ]
    key = {"h": "steel", "k": "graphite", "f": "lagoon", "s": "gunmetal", "K": "soot", "m": "lead",
           "W": "woodlight", "w": "woodmid", "D": "irondark", "d": "soot"}
    return finish(grid(rows, key))


def revolver() -> Canvas:
    rows = [
        "................",
        "................",
        "............h...",
        "...h.hhhhhhhhhh.",
        "..hllllllllllllk",
        "..lsddsssssssssk",
        "..lsddskkkkkkkk.",
        "..kddddk.k......",
        "..kWwk.kk.......",
        ".kWWwk..........",
        ".kWwwk..........",
        "kWwwk...........",
        "kwwk............",
        "kbk.............",
        ".k..............",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "d": "iron", "k": "graphite",
           "W": "woodlight", "w": "woodmid", "b": "bark"}
    return finish(grid(rows, key))


def smg() -> Canvas:
    rows = [
        "................",
        ".............h..",
        "............lsk.",
        "...........lsk..",
        "..........lsk...",
        ".........lsk....",
        "........lsk.....",
        ".......sddk.....",
        "......sddllk....",
        ".....WWdllslk...",
        "....WWwklsddk...",
        "...WWwk..kddk...",
        "..WWwk....kk....",
        ".Wwwk...........",
        "..kk............",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "iron", "d": "lead", "k": "graphite",
           "W": "woodlight", "w": "woodmid"}
    return finish(grid(rows, key))


def sawed_off() -> Canvas:
    rows = [
        "................",
        "................",
        "................",
        "..........hh....",
        ".........hlsk...",
        "........hlsk....",
        ".......hlsk.....",
        "......Wwgk......",
        ".....WWggk......",
        "....WWWwk.......",
        "...WWwwk........",
        "..WWwwk.........",
        "..Wbbk..........",
        "...kk...........",
        "................",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "iron", "k": "graphite",
           "g": "brass", "W": "cinnamon", "w": "sienna", "b": "bark"}
    return finish(grid(rows, key))


def sniper() -> Canvas:
    rows = [
        "..............h.",
        ".............hl.",
        "............hlk.",
        "......ffk..hlk..",
        ".....fcsk.hlk...",
        "....ffkk.sWk....",
        ".....kk.sWk.....",
        ".......sWk......",
        "......sddk......",
        "....WWdmd.......",
        "...W.wkmd.......",
        "..W.wk..k.......",
        ".WWwk...........",
        ".Wwk............",
        "..k.............",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "d": "iron", "m": "lead", "k": "graphite",
           "f": "lagoon", "c": "neoncyan", "W": "woodlight", "w": "woodmid"}
    return finish(grid(rows, key))


def lmg() -> Canvas:
    rows = [
        "..............h.",
        ".............hlk",
        "............hlk.",
        "...........hlk..",
        "..........hlsk..",
        ".........hlskk..",
        "........sddk.k..",
        ".......sddllk...",
        "......sddlsllk..",
        ".....WWddssddk..",
        "....WWwk.kdddk..",
        "...WWwk...kkk...",
        "..WWwk..........",
        ".WWwk...........",
        "..kk............",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "d": "irondark", "k": "graphite",
           "W": "woodlight", "w": "woodmid"}
    return finish(grid(rows, key))


def burst_rifle() -> Canvas:
    rows = [
        "...............h",
        "..............hk",
        ".............hlk",
        ".......ffk..hlk.",
        "......fssk.hlk..",
        ".....aallkslk...",
        ".....assssmk....",
        ".....aassmk.....",
        "....aaggmmk.....",
        "...aaagksskk....",
        "..aaagk..ssk....",
        ".aaagk....sk....",
        ".aagk......k....",
        ".agk............",
        "..k.............",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "m": "steeldark",
           "a": "slate", "g": "gunmetal", "f": "lagoon", "k": "graphite"}
    return finish(grid(rows, key))


def battle_rifle() -> Canvas:
    rows = [
        "...............h",
        "..............hk",
        ".............hlk",
        "............hlk.",
        "...........hlkh.",
        "..........slkhk.",
        ".........sWlk...",
        "........sWWk....",
        ".......sWWmk....",
        ".....WWWwmmk....",
        "....WWWwwk......",
        "...WWWwwk.......",
        "..WWWwbk........",
        ".WWwwbk.........",
        ".Wbbkk..........",
        "..kk............",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "m": "steeldark", "k": "graphite",
           "W": "woodlight", "w": "woodmid", "b": "bark"}
    return finish(grid(rows, key))


def as_val() -> Canvas:
    rows = [
        ".............ss.",
        "............sslk",
        "...........ssmk.",
        "..........ssmk..",
        ".........ssmk...",
        "........ssmk....",
        ".......hllk.....",
        "......hsmk......",
        ".....gammk......",
        "....g.gk.pk.....",
        "...g.gk..pk.....",
        "..g.gk....k.....",
        ".gggk...........",
        "..kk............",
        "................",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "m": "steeldark",
           "a": "slate", "g": "gunmetal", "p": "burgundy", "k": "graphite"}
    return finish(grid(rows, key))


def auto_shotgun() -> Canvas:
    rows = [
        "..............hh",
        ".............hlk",
        "............hlsk",
        "...........hlsk.",
        "..........hlsk..",
        ".........assk...",
        "........assmk...",
        ".......aammk....",
        "......aagmk.....",
        ".....aaagksrk...",
        "....aaagk.sgk...",
        "...aaggk..sgk...",
        "..aaggk....k....",
        ".aagk...........",
        "..kk............",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "m": "steeldark",
           "a": "slate", "g": "gunmetal", "r": "crimson", "k": "graphite"}
    return finish(grid(rows, key))


def bolt_sniper() -> Canvas:
    rows = [
        "..............h.",
        ".............hl.",
        "............hlk.",
        "......ffk..hlk..",
        ".....fcsk.hlk...",
        "....ffkk.sak....",
        ".....kk.sak.....",
        ".......sok......",
        "......sddk......",
        "....aaomd.......",
        "...a.okmd.......",
        "..a.pk..k.......",
        ".aopk...........",
        ".opk............",
        "..k.............",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "d": "iron", "m": "lead", "k": "graphite",
           "f": "lagoon", "c": "neoncyan", "a": "sage", "o": "olive", "p": "pinedark"}
    return finish(grid(rows, key))


def crossbow() -> Canvas:
    rows = [
        "................",
        "......hh........",
        ".....hlsk....h..",
        "......fsk...hl..",
        ".......fsk.hsk..",
        "........fsWsk...",
        "........rWWk....",
        ".......wWWksk...",
        "......wWWkf.sk..",
        ".....wWWk.ffhsk.",
        "....wWWk....hlk.",
        "...wbbk......h..",
        "..wbbk..........",
        ".wbbk...........",
        "..kk............",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "f": "fog", "r": "crimson", "k": "graphite",
           "W": "woodlight", "w": "woodmid", "b": "bark"}
    return finish(grid(rows, key))


def stechkin() -> Canvas:
    rows = [
        "................",
        "................",
        ".............h..",
        ".hhhhhhhhhhhhhh.",
        ".hlllllllllllllk",
        ".lsssssssssssssk",
        ".kdddddddddddddk",
        "..kWWWkdddk.....",
        "..kWwwk.k.k.....",
        "..kWwwk..kk.....",
        ".kWwwk..........",
        ".kWwwk..........",
        "kWbbk...........",
        "kslk............",
        "kkk.............",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "d": "iron", "k": "graphite",
           "W": "woodlight", "w": "woodmid", "b": "bark"}
    return finish(grid(rows, key))


def pb_pistol() -> Canvas:
    rows = [
        "................",
        "................",
        "................",
        ".hhhhhsssssssss.",
        ".hllllgggggggggk",
        ".lsssmmmmmmmmmmk",
        ".kddddgggggggggk",
        "..kgggkddk......",
        "..kgagk.kk......",
        ".kgagk..........",
        ".kgagk..........",
        "kgagk...........",
        "kggk............",
        "kkk.............",
        "................",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "m": "steeldark", "d": "iron",
           "a": "slate", "g": "gunmetal", "k": "graphite"}
    return finish(grid(rows, key))


def rpg() -> Canvas:
    rows = [
        ".............a..",
        "...........aaoo.",
        "..........aoooo.",
        ".........pooooo.",
        "........kppooo..",
        ".......slkppk...",
        "......WWslk.....",
        ".....WWWwk......",
        "....WWwwk.......",
        "...slwwk.k......",
        "..slkgg..k......",
        ".slk..k.........",
        "kslk............",
        "kkk.............",
        "................",
        "................",
    ]
    key = {"a": "sage", "o": "olive", "p": "pinedark", "l": "steelight", "s": "steel", "g": "gunmetal",
           "k": "graphite", "W": "woodlight", "w": "woodmid"}
    return finish(grid(rows, key))


def ballistic_knife() -> Canvas:
    rows = [
        "..............h.",
        ".............hh.",
        "............hll.",
        "...........hlls.",
        "..........hlls..",
        ".........hlls...",
        "........hlls....",
        ".......hlls.....",
        "......kssk......",
        ".....kaoak......",
        "....kaopk.......",
        "...kaopk........",
        "..koopk.........",
        ".kpppk..........",
        "..kkk...........",
        "................",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel",
           "a": "sage", "o": "olive", "p": "pinedark", "k": "graphite"}
    return finish(grid(rows, key))


def combat_knife() -> Canvas:
    rows = [
        "..............h.",
        ".............hh.",
        "............hll.",
        "...........hllsk",
        "..........hllsk.",
        ".........hllsk..",
        "........hllsk...",
        ".......hllsk....",
        ".....bbllsk.....",
        "......bbbk......",
        ".....kWWbb......",
        "....kWwk........",
        "...kWwk.........",
        "..kWwk..........",
        ".kbbk...........",
        "..kk............",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "b": "brass",
           "W": "woodlight", "w": "woodmid", "k": "graphite"}
    return finish(grid(rows, key))


def wrench() -> Canvas:
    rows = [
        "................",
        "..........hh.hh.",
        ".........hll.lsk",
        ".........lss.ssk",
        "..........sssssk",
        ".........lsssk..",
        "........lsk.....",
        ".......lsk......",
        "......lsk.......",
        ".....lsk........",
        "....lsk.........",
        "..hlsk..........",
        ".hlsssk.........",
        ".lsk.sk.........",
        ".lssssk.........",
        "..kkkk..........",
    ]
    key = {"h": "chrome", "l": "steelight", "s": "steel", "k": "lead"}
    return finish(grid(rows, key))


# ---------------------------------------------------------------- food & things
def bread() -> Canvas:
    rows = [
        "................",
        "................",
        "................",
        "................",
        "....hhhhhhhh....",
        "..hhTTTTTTTThh..",
        ".hTTcTTTcTTTcTh.",
        ".TTTTcTTTcTTTcT.",
        ".tTTTTTTTTTTTTt.",
        ".ttttttttttttts.",
        ".fffffffffffffs.",
        ".fFfffFfffFfffs.",
        ".ffffffffffffss.",
        "..ssssssssssss..",
        "................",
        "................",
    ]
    key = {"h": "caramel", "T": "cinnamon", "c": "sienna", "t": "sepia", "f": "umber", "F": "sepia",
           "s": "peat"}
    return finish(grid(rows, key))


def kvass() -> Canvas:
    """Glass mug of dark bread kvass with a foam head; handle on the right."""
    rows = [
        "................",
        "...ooOOoOo......",
        "..oOOOOOOOOo....",
        "..gOOoOOOoOg....",
        "..gwkkkkkkkgmm..",
        "..gwKKkkkkkg..m.",
        "..gwKkkkkkdg..m.",
        "..gwKkkkkkdg..m.",
        "..gwkkkkkkdg..m.",
        "..gwkkkkkddgmm..",
        "..gwdkkkkddg....",
        "..gwddddddDg....",
        "..GggggggggG....",
        "...GGGGGGGG.....",
        "................",
        "................",
    ]
    key = {"o": "cream", "O": "ivory", "g": "mist", "w": "frost", "k": "sienna", "K": "caramel",
           "d": "umber", "D": "peat", "m": "mist", "G": "fog"}
    return finish(grid(rows, key, oy=1))


def coin(size: int = S, r: float = 6.3, digit: bool = True) -> Canvas:
    cv = Canvas(size, size)
    c = size / 2
    for y in range(size):
        for x in range(size):
            dx, dy = x + 0.5 - c, y + 0.5 - c
            d = math.hypot(dx, dy)
            if d > r:
                continue
            rim = d > r - 1.2
            lit = -(dx + dy) / (r * 1.4)
            i = 2.6 + lit * 2.2 + (0.8 if rim else 0)
            if rim and dx + dy > 0:
                i -= 1.4
            cv.set(x, y, BRASS[max(0, min(5, int(round(i))))])
    if digit:
        five = ["###", "#..", "##.", "..#", "##."]
        ox, oy = int(c) - 2, int(c) - 3
        for yy, row in enumerate(five):
            for xx, ch in enumerate(row):
                if ch == "#":
                    cv.set(ox + xx + 1, oy + yy + 1, "honey")
        for yy, row in enumerate(five):
            for xx, ch in enumerate(row):
                if ch == "#":
                    cv.set(ox + xx, oy + yy, "golddark")
    cv.set(int(c) - 3, int(c) - 4, "cream")
    return finish(cv)


def parcel() -> Canvas:
    cv = Canvas(S, S)
    box(cv, 2, 4, 12, 4, 8, KRAFT, top_i=4.4, front_i=2.6, outline=False)
    # twine across the top and down the front
    for x in range(2, 14):
        cv.set(x, 6, "bone")
    for y in range(4, 8):
        cv.set(8, y, "bone")
    for y in range(8, 16 - 4):
        cv.set(8, y, "linen")
    for x in range(2, 14):
        cv.set(x, 10, "linen")
    # wax seal
    for x, y, c in ((7, 9, "crimson"), (8, 9, "signalred"), (9, 9, "crimson"), (7, 10, "maroon"),
                    (8, 10, "crimson"), (9, 10, "maroon"), (8, 11, "maroon"), (8, 8, "coral")):
        cv.set(x, y, c)
    cv.set(4, 13, "sepia")
    cv.set(11, 12, "sepia")
    return finish(cv)


def unknown() -> Canvas:
    rows = [
        "................",
        "................",
        "...pppppppppp...",
        "...pwwwwwwwwf...",
        "...pww####wwf...",
        "...pw##ww##wf...",
        "...pwwwww##wf...",
        "...pwwww##wwf...",
        "...pwww##wwwf...",
        "...pwww##wwwf...",
        "...pwwwwwwwwf...",
        "...pwww##wwwf...",
        "...pwwwwwwwwf...",
        "...ffffffffff...",
        "................",
        "................",
    ]
    return finish(grid(rows, {"p": "paper", "w": "white", "f": "fog", "#": "slate"}))


# ---------------------------------------------------------------- furniture
def crate() -> Canvas:
    cv = Canvas(S, S)
    box(cv, 2, 3, 12, 4, 8, WOOD, top_i=5.2, front_i=3.4, outline=False)
    for x in range(2, 14):
        cv.set(x, 5, "barkmid")          # plank seam on top
        cv.set(x, 10, "barkmid")         # plank seam on front
    for i in range(8):
        cv.set(3 + i * 10 // 7, 14 - i, "woodmid")  # diagonal brace
        cv.set(4 + i * 10 // 7, 14 - i, "barkmid")
    for y in range(7, 15):
        cv.set(2, y, "woodlight")
        cv.set(13, y, "bark")
    return finish(cv)


def bed() -> Canvas:
    cv = Canvas(S, S)
    # iron headboard
    for x in range(1, 15):
        cv.set(x, 2, "indigo")
    for x in (1, 4, 7, 10, 14):
        for y in range(2, 8):
            cv.set(x, y, "navy" if x != 1 else "indigo")
    # mattress + blanket
    plaid = lambda x, y: "crimson" if (x % 4 == 1 or y % 3 == 1) else "maroon"
    box(cv, 1, 6, 14, 6, 3, RAMPS["red"], outline=False, top_tex=plaid)
    for x in range(2, 8):
        for y in range(5, 8):
            cv.set(x, y, "white" if y == 5 or x < 4 else "bone")
    cv.set(7, 7, "linen")
    for x in range(1, 15):
        cv.set(x, 12, "ivory" if x < 8 else "bone")
        cv.set(x, 13, "oxblood")
    cv.set(1, 14, "navy")
    cv.set(14, 14, "navy")
    return finish(cv)


def table() -> Canvas:
    cv = Canvas(S, S)
    check = lambda x, y: "white" if (x // 2 + y // 2) % 2 == 0 else "coral"
    box(cv, 1, 4, 14, 6, 2, ["oxblood", "maroon", "crimson", "coral", "salmon", "white"],
        outline=False, top_tex=check)
    for x in range(1, 15):
        cv.set(x, 10, "crimson" if x % 2 else "salmon")
        cv.set(x, 11, "maroon")
    for x in (2, 13):
        for y in range(12, 15):
            cv.set(x, y, "barkmid" if x == 2 else "bark")
    for x in (4, 11):
        for y in range(12, 13):
            cv.set(x, y, "trunkshadow")
    return finish(cv)


def counter() -> Canvas:
    cv = Canvas(S, S)
    box(cv, 1, 6, 14, 3, 6, WOOD, top_i=5.6, front_i=2.4, outline=False)
    for x in range(1, 15):
        cv.set(x, 11, "barkmid")
    for y in range(9, 15):
        cv.set(5, y, "bark")
        cv.set(10, y, "bark")
    # cash register
    box(cv, 8, 2, 6, 2, 3, ["graphite", "lead", "iron", "steel", "steelight"], outline=False)
    cv.set(9, 5, "signalgreen")
    cv.set(10, 5, "graphite")
    cv.set(12, 5, "graphite")
    cv.set(9, 1, "paper")
    cv.set(10, 1, "paper")
    return finish(cv)


def home_bar() -> Canvas:
    cv = Canvas(S, S)
    for x0, col, h in ((3, "seagreen", 5), (6, "amber", 4), (9, "wine", 6), (12, "jade", 4)):
        top = 8 - h
        for y in range(top, 8):
            w = 1 if y < top + 2 else 2
            for x in range(x0, x0 + w):
                cv.set(x, y, col if x == x0 else darker(col))
        cv.set(x0, top + 2, lighter(col, 2))
    box(cv, 1, 8, 14, 2, 5, RAMPS["darkwood"], top_i=5.5, front_i=2.5, outline=False)
    for x in range(1, 15):
        cv.set(x, 10, "brass" if x % 3 else "gold")
    return finish(cv)


def planter() -> Canvas:
    cv = Canvas(S, S)
    leaves = [(5, 4, "leafmid"), (6, 3, "leaflight"), (7, 2, "leaflight"), (8, 3, "leafmid"), (9, 2, "leaflight"),
              (10, 4, "leafmid"), (4, 6, "mossmid"), (5, 5, "leaflight"), (6, 5, "leafmid"), (7, 4, "leafbright"),
              (8, 5, "mossmid"), (9, 4, "leafmid"), (10, 5, "leaflight"), (11, 6, "mossmid"), (6, 7, "mossmid"),
              (7, 6, "leafmid"), (8, 6, "leafmid"), (9, 6, "mossmid"), (5, 7, "mossdark"), (10, 7, "mossdark"),
              (7, 3, "leafmid"), (8, 4, "leaflight"), (6, 4, "leafmid"), (9, 5, "leafmid"), (11, 5, "leafmid"),
              (4, 5, "leafmid"), (3, 6, "mossmid"), (12, 6, "mossmid"), (7, 7, "mossdark"), (8, 7, "mossdark")]
    for x, y, c in leaves:
        cv.set(x, y, c)
    box(cv, 3, 8, 10, 2, 5, RAMPS["concrete"], top_i=5.2, front_i=3.4, outline=False)
    for x in range(4, 12):
        cv.set(x, 8, "soil")
    return finish(cv)


# ---------------------------------------------------------------- HUD glyphs
HEART = [
    ".xx...xx.",
    "xhhx.xxxx",
    "xhxxxxxxx",
    "xxxxxxxxx",
    ".xxxxxxx.",
    "..xxxxx..",
    "...xxx...",
    "....x....",
]


def heart(kind: str) -> Canvas:
    cv = Canvas(9, 8)
    for y, row in enumerate(HEART):
        for x, ch in enumerate(row):
            if ch == ".":
                continue
            full = kind == "full" or (kind == "half" and x <= 4)
            if full:
                c = "coral" if ch == "h" else "crimson"
                if y >= 4 or x >= 7:
                    c = "maroon" if ch != "h" else c
                if y == 3 and x >= 6:
                    c = "maroon"
            else:
                c = "gunsmoke" if ch == "h" else "graphite"
            cv.set(x, y, c)
    big = Canvas(11, 10)
    big.blit(cv, 1, 1)
    big.outline(color="soot")
    return big


def sun() -> Canvas:
    cv = Canvas(11, 11)
    cv.ellipse(5.5, 5.5, 3.0, 3.0, lambda x, y, dx, dy: "honey" if dx + dy < -0.3 else "gold")
    for x, y in ((5, 0), (5, 10), (0, 5), (10, 5), (2, 2), (8, 2), (2, 8), (8, 8)):
        cv.set(x, y, "signalyellow")
    cv.set(4, 4, "cream")
    return cv


def moon() -> Canvas:
    cv = Canvas(11, 11)
    cv.ellipse(5.5, 5.5, 4.0, 4.0, lambda x, y, dx, dy: "frost" if dx + dy < 0 else "mist")
    cv.ellipse(7.3, 4.3, 3.3, 3.3, None)
    for y in range(11):
        for x in range(11):
            if math.hypot(x + 0.5 - 7.3, y + 0.5 - 4.3) <= 3.3:
                cv.set(x, y, None)
    cv.set(8, 8, "white")
    return cv


def bag_glyph() -> Canvas:
    rows = [
        "...kkkk...",
        "..k....k..",
        ".bbbbbbbb.",
        "bBBBBBBBbb",
        "bBBBBBBBbb",
        "bBBggBBBbb",
        "bBBBBBBBbb",
        "bbbbbbbbbb",
    ]
    cv = grid(rows, {"k": "bark", "b": "sienna", "B": "cinnamon", "g": "brass"}, 10, 8)
    return cv


def star_glyph(kind: str) -> Canvas:
    """5-pointed Soviet militia star (11x10, upper-left lit, chunky silhouette matching ui_heart_full)."""
    pal = {
        "full": ("lamplight", "gold", "brassdark", "soot"),
        "empty": ("gunsmoke", "graphite", "soot", "coal"),
        "red": ("coral", "signalred", "maroon", "soot"),
        "blue": ("ice", "neonblue", "navy", "soot"),
    }[kind]
    hi, mid, sh, out = pal
    inner = Canvas(9, 8)
    # Chunky 9x8 symmetrical 5-pointed star with upper-left specular highlight & solid points
    shape = [
        "....h....",
        "...hmb...",
        "hhmmmmmbb",
        ".hhmmmmb.",
        "..hmmmb..",
        "..mmmmm..",
        ".mmb.mbb.",
        ".mb...bb.",
    ]
    cmap = {"h": hi, "m": mid, "b": sh}
    for y, row in enumerate(shape):
        for x, ch in enumerate(row):
            if ch != ".":
                inner.set(x, y, cmap[ch])
    big = Canvas(11, 10)
    big.blit(inner, 1, 1)
    big.outline(color=out)
    return big


def badge_glyph() -> Canvas:
    """Militsiya shield emblem (11x11) for wanted toasts: 1px brass bevel, deep navy enamel, crimson top bar & gold star."""
    rows = [
        ".hgggggd.",
        "hRRRRRRRd",
        "gNNNsNNNd",
        "gNNsssNNd",
        "gNsssssNd",
        ".gNsssNd.",
        ".gNsNsnd.",
        "..gNNnd..",
        "...ddd...",
    ]
    cmap = {
        "h": "lamplight",
        "g": "gold",
        "d": "brassdark",
        "R": "signalred",
        "N": "navy",
        "n": "coatdark",
        "s": "signalyellow",
    }
    inner = grid(rows, cmap, 9, 9)
    big = Canvas(11, 11)
    big.blit(inner, 1, 1)
    big.outline(color="coal")
    return big


ICONS = {
    **furniture_icons(),
    **STORY_ICONS,
    "icon_pistol": pistol,
    "icon_shotgun": shotgun,
    "icon_rifle": rifle,
    "icon_revolver": revolver,
    "icon_smg": smg,
    "icon_sawed_off": sawed_off,
    "icon_sniper": sniper,
    "icon_lmg": lmg,
    "icon_burst_rifle": burst_rifle,
    "icon_battle_rifle": battle_rifle,
    "icon_as_val": as_val,
    "icon_auto_shotgun": auto_shotgun,
    "icon_bolt_sniper": bolt_sniper,
    "icon_crossbow": crossbow,
    "icon_stechkin": stechkin,
    "icon_pb_pistol": pb_pistol,
    "icon_rpg": rpg,
    "icon_ballistic_knife": ballistic_knife,
    "icon_combat_knife": combat_knife,
    "icon_bread": bread,
    "icon_kvass": kvass,
    "icon_coin": coin,
    "icon_sealed_parcel": parcel,
    "icon_wrench": wrench,
    "icon_bed": bed,
    "icon_table": table,
    "icon_crate": crate,
    "icon_counter": counter,
    "icon_bar": home_bar,
    "icon_planter": planter,
    "icon_unknown": unknown,
    **{k: (lambda fn=fn: finish(fn())) for k, fn in FISH_ICONS.items()},
    "ui_heart_full": lambda: heart("full"),
    "ui_heart_half": lambda: heart("half"),
    "ui_heart_empty": lambda: heart("empty"),
    "ui_coin": lambda: coin(9, 3.9, digit=False),
    "ui_sun": sun,
    "ui_moon": moon,
    "ui_bag": bag_glyph,
    "ui_star_full": lambda: star_glyph("full"),
    "ui_star_empty": lambda: star_glyph("empty"),
    "ui_star_red": lambda: star_glyph("red"),
    "ui_star_blue": lambda: star_glyph("blue"),
    "ui_badge": badge_glyph,
}


def write_icon(cv: Canvas, sid: str) -> None:
    chars, rows = cv.rows()
    _dump(OUT / f"{sid}.sprite.json", {"id": sid, "width": cv.w, "height": cv.h, "chars": chars, "pixels": rows})


def generate() -> list[tuple[str, Canvas]]:
    OUT.mkdir(parents=True, exist_ok=True)
    keep = {f"{k}.sprite.json" for k in ICONS}
    for p in OUT.glob("*.sprite.json"):
        # hand-drawn story icons (icon_<item>) predate this generator and stay
        if p.name not in keep and p.name.startswith("ui_"):
            p.unlink()
    out = []
    for sid, fn in ICONS.items():
        cv = fn()
        write_icon(cv, sid)
        out.append((sid, cv))
    return out


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/icons.png")
    sheet(items, out, scale=6, cols=7, bg=(34, 32, 44))
    print(f"wrote {len(items)} -> {out}")
