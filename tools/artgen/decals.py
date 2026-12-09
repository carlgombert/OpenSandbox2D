"""Ground decals: small opaque details scattered per terrain (render_fx.json).

Decals are drawn on top of the baked ground with no blending, so every decal
uses colours from the ramp of the terrain it is listed for (grass bits in the
grass ramp, sand bits in the sand ramp...). Shadows fall to the lower right.
Each decal must fit inside one 16px tile.

Run:  python3 decals.py [preview.png]
"""
from __future__ import annotations

import random

from pix import CONTENT, Canvas, hash2, write_decal


def cv_from(rows: list[str], key: dict[str, str]) -> Canvas:
    h, w = len(rows), max(len(r) for r in rows)
    cv = Canvas(w, h)
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch != ".":
                cv.set(x, y, key[ch])
    return cv


# ---------------------------------------------------------------- grass
def tuft(big: bool) -> Canvas:
    rows = ([
        "..l...l..",
        ".lm..lm.l",
        ".mm.lmmlm",
        "dmmdmmdmd",
        ".ddmdddd.",
        "..sssss..",
    ] if big else [
        ".l..l.",
        "lm.lm.",
        "mmdmml",
        "dddmd.",
        ".ssss.",
    ])
    return cv_from(rows, {"l": "leaflight", "m": "meadow", "d": "mossmid", "s": "mossdark"})


def daisy() -> Canvas:
    return cv_from([
        ".w...",
        "wyw.w",
        ".w.wyw",
        ".g..w.",
        ".gs.g.",
    ], {"w": "white", "y": "honey", "g": "lawn", "s": "mossmid"})


def dandelion() -> Canvas:
    return cv_from([
        ".yy..",
        "yoyy.",
        ".yy..",
        "lgl.g",
        "lsgls",
    ], {"y": "signalyellow", "o": "gold", "g": "meadow", "l": "leaflight", "s": "mossmid"})


def clover() -> Canvas:
    return cv_from([
        ".ll.ll",
        "lmmlmm",
        ".mmdm.",
        "..dd..",
    ], {"l": "leaflight", "m": "meadow", "d": "mossmid"})


def leaf() -> Canvas:
    # fallen birch leaf with a stem
    return cv_from([
        ".hy..",
        "hyyo.",
        "yyoob",
        ".oo.b",
        "..s..",
    ], {"h": "cream", "y": "leafyellow", "o": "ochre", "b": "barkmid", "s": "mossmid"})


def molehill() -> Canvas:
    return cv_from([
        "...lls...",
        ".lmmmms..",
        "lmmdmmds.",
        "smddddsss",
    ], {"l": "soillight", "m": "soil", "d": "mud", "s": "soildark"})


# ---------------------------------------------------------------- loose stuff
def pebbles() -> Canvas:
    return cv_from([
        ".lm.....",
        "lmmd..l.",
        ".dds.lmd",
        "......ds",
    ], {"l": "silver", "m": "coolgrey", "d": "stone", "s": "gunsmoke"})


def stone() -> Canvas:
    return cv_from([
        ".llm.",
        "lmmmd",
        "mmmdd",
        ".ddds",
        "..ss.",
    ], {"l": "stucco", "m": "putty", "d": "grout", "s": "mortardark"})


def twig() -> Canvas:
    return cv_from([
        "....l.....",
        "lm..lm....",
        ".bmmmbbm.l",
        "..ss.bbbmb",
        ".......ss.",
    ], {"l": "woodmid", "m": "barkmid", "b": "bark", "s": "trunkshadow"})


def husks() -> Canvas:
    # sunflower seed shells: the courtyard bench classic
    return cv_from([
        "b......",
        "sk..bk.",
        "...sk..",
        ".bk...b",
        "..s..sk",
    ], {"b": "bone", "k": "soot", "s": "graphite"})


def litter() -> Canvas:
    # crumpled newspaper
    return cv_from([
        ".wpw.",
        "wpfpw",
        "pfwfp",
        ".pps.",
    ], {"w": "white", "p": "paper", "f": "fog", "s": "stone"})


def butt() -> Canvas:
    return cv_from([
        "a.....",
        ".wwwoo",
        "..ss..",
    ], {"a": "ash", "w": "bone", "o": "saffron", "s": "pavement"})


def cap() -> Canvas:
    return cv_from([
        ".rc",
        "rcm",
        "ms.",
    ], {"r": "coral", "c": "crimson", "m": "maroon", "s": "pavement"})


# ---------------------------------------------------------------- hard ground
def crack(seed: int, w: int, h: int, dark: str, mid: str, fade: str) -> Canvas:
    rng = random.Random(seed)
    cv = Canvas(w, h)
    x, y = 0, rng.randrange(h // 3, h - h // 3)
    path = []
    while x < w:
        path.append((x, y))
        x += 1
        if rng.random() < 0.45:
            y = max(0, min(h - 1, y + rng.choice((-1, 1))))
    for i, (px, py) in enumerate(path):
        end = i < 2 or i > len(path) - 3
        cv.set(px, py, fade if end else dark)
        if not end and rng.random() < 0.3:
            cv.set(px, py + 1, mid)
    # one branch
    bx, by = path[len(path) // 2]
    for i in range(1, min(4, h)):
        ny = by - i if by > h // 2 else by + i
        if 0 <= ny < h:
            cv.set(bx + i // 2, ny, mid if i < 3 else fade)
    return cv


def weed_crack() -> Canvas:
    return cv_from([
        "..l.l.",
        ".lmlm.",
        "..mm..",
        "ccdmcc",
        "....c.",
    ], {"l": "leaflight", "m": "mossmid", "d": "mossdark", "c": "graphite"})


def stain() -> Canvas:
    return cv_from([
        "..mmm...",
        ".mddmm..",
        "mdddddm.",
        ".mddmm.m",
        "..mm....",
    ], {"m": "cement", "d": "pavement"})


def puddle() -> Canvas:
    return cv_from([
        "...rrrrr...",
        ".rrbsssbrr.",
        "rbsswwssbbr",
        ".rbbssbbbr.",
        "...rrrrr...",
    ], {"r": "gunmetal", "b": "harbor", "s": "skymid", "w": "waterlight"})


def puddle_mud() -> Canvas:
    return cv_from([
        "..ssmmms..",
        ".smbbsbbm.",
        "smbswwsbbm",
        ".mmbbbbmm.",
        "...mmmm...",
    ], {"s": "soildark", "m": "mud", "b": "harbor", "w": "skymid"})


def oil() -> Canvas:
    return cv_from([
        "..kkk....",
        ".kccckk..",
        "kcavcck.k",
        ".kcccck..",
        "...kk....",
    ], {"k": "soot", "c": "coal", "a": "aubergine", "v": "teal"})


def tar_crack() -> Canvas:
    return cv_from([
        "kk..........",
        ".kkk......kk",
        "...kckk.kkc.",
        "......kkk...",
    ], {"k": "coal", "c": "soot"})


def patch() -> Canvas:
    cv = Canvas(12, 8)
    for y in range(8):
        for x in range(12):
            edge = x in (0, 11) or y in (0, 7)
            cv.set(x, y, "soot" if edge else ("charcoal" if hash2(x, y, 4) < 0.12 else "graphite"))
    for x, y in ((0, 0), (11, 0), (0, 7), (11, 7)):
        cv.set(x, y, None)
    return cv


# ---------------------------------------------------------------- sand
def shell() -> Canvas:
    return cv_from([
        ".wp.",
        "wpps",
        "pss.",
    ], {"w": "ivory", "p": "peach", "s": "salmon"})


def seaweed() -> Canvas:
    return cv_from([
        "..g....g",
        ".gdg..gd",
        "gd.dggd.",
        "t..tt.t.",
    ], {"g": "seagreen", "d": "pinedark", "t": "tan"})


def footprints() -> Canvas:
    return cv_from([
        ".tt......",
        "tdt......",
        "tdt...tt.",
        ".t...tdt.",
        "....tdt..",
        ".....t...",
    ], {"t": "tan", "d": "toast"})


# ---------------------------------------------------------------- dry / factory
def weed_dry() -> Canvas:
    return cv_from([
        "h..r..h",
        ".r.rhr.",
        "rorror.",
        ".oowoo.",
        "..www..",
    ], {"h": "hay", "r": "reed", "o": "olive", "w": "weed"})


def bolt() -> Canvas:
    return cv_from([
        ".ll..",
        "lmmd.",
        "lmkd.",
        ".dds.",
        "...s.",
    ], {"l": "steelight", "m": "steel", "d": "iron", "k": "lead", "s": "gunsmoke"})


def scuff() -> Canvas:
    return cv_from([
        "gg.gggg..gg...",
        "..ssg.sgggsgg.",
        "...........ss.",
    ], {"g": "gunsmoke", "s": "lead"})


DECALS = {
    "tuft": tuft(True),
    "tuft_small": tuft(False),
    "daisy": daisy(),
    "dandelion": dandelion(),
    "clover": clover(),
    "leaf": leaf(),
    "molehill": molehill(),
    "pebble": pebbles(),
    "stone": stone(),
    "twig": twig(),
    "husks": husks(),
    "litter": litter(),
    "butt": butt(),
    "cap": cap(),
    "crack": crack(5, 11, 6, "graphite", "pavement", "cement"),
    "crack_b": crack(9, 8, 7, "graphite", "pavement", "cement"),
    "weed_crack": weed_crack(),
    "stain": stain(),
    "puddle": puddle(),
    "puddle_mud": puddle_mud(),
    "oil": oil(),
    "tar_crack": tar_crack(),
    "patch": patch(),
    "shell": shell(),
    "seaweed": seaweed(),
    "footprints": footprints(),
    "weed_dry": weed_dry(),
    "bolt": bolt(),
    "scuff": scuff(),
}


def generate() -> list[tuple[str, Canvas]]:
    out_dir = CONTENT / "decals"
    keep = {f"{k}.decal.json" for k in DECALS}
    for p in out_dir.glob("*.decal.json"):
        if p.name not in keep:
            p.unlink()
    for did, cv in DECALS.items():
        assert cv.w <= 16 and cv.h <= 16, did
        write_decal(cv, did)
    return list(DECALS.items())


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/decals.png")
    sheet(items, out, scale=6, cols=8, bg=(150, 146, 136))
    print(f"wrote {len(items)} -> {out}")
