"""Item icons for the Moscow chapters (Ch. 4-6) and their side missions.

Same rules as icons.py: 16x16, light from the upper left, a dark selective outline.
Merged into icons.ICONS so `python3 icons.py` keeps them.
"""
from __future__ import annotations

from pix import Canvas


def _grid(rows, key):
    cv = Canvas(16, 16)
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch not in ". ":
                cv.set(x, y, key[ch])
    cv.outline(darken=3)
    return cv


def envelope_white():
    return _grid([
        "................",
        "................",
        "................",
        ".wwwwwwwwwwwwwf.",
        ".wpwwwwwwwwwpwf.",
        ".wwpwwwwwwwpwrf.",
        ".wwwppwwwppwrrf.",
        ".wwwwwpppwwwwwf.",
        ".wwwwwwwwwwwwwf.",
        ".ww##########wf.",
        ".ww#######wwwwf.",
        ".ww#########wwf.",
        ".wwwwwwwwwwwwwf.",
        ".fffffffffffffg.",
        "................",
        "................",
    ], {"w": "white", "p": "fog", "f": "silver", "g": "warmgrey", "#": "slate", "r": "signalred"})


def envelope_kraft():
    return _grid([
        "................",
        "................",
        "................",
        ".bbbbbbbbbbbbbu.",
        ".bsbbbbbbbbbsbu.",
        ".bbsbbbbbbbsbbu.",
        ".bbbssbbbssbbbu.",
        ".bbbbbsrsbbbbbu.",
        ".bbbbbbrbbbbbbu.",
        ".bbkkkkbbbbbbbu.",
        ".bbbbbbbbbbbbbu.",
        ".bbkkkkkkbbbbbu.",
        ".bbbbbbbbbbbbbu.",
        ".uuuuuuuuuuuuuu.",
        "................",
        "................",
    ], {"b": "biscuit", "s": "tan", "u": "sepia", "k": "umber", "r": "crimson"})


def deed():
    return _grid([
        "................",
        "..ppppppppppp...",
        "..pwwwwwwwwwwf..",
        "..pw###w####wf..",
        "..pwwwwwwwwwwf..",
        "..pwnnnnnnnwwf..",
        "..pwnwwwwwnwwf..",
        "..pwnwPPwwnwwf..",
        "..pwnwPwPwnwwf..",
        "..pwnwPPwwnwwf..",
        "..pwnwPwwwnrrf..",
        "..pwnnnnnnrcrf..",
        "..pwwwwwwwwrrf..",
        "..pwwwwwwwwwwf..",
        "...ffffffffff...",
        "................",
    ], {"p": "paper", "w": "ivory", "f": "fog", "#": "slate", "n": "denimmid", "P": "navy", "r": "crimson", "c": "signalred"})


def key_tag():
    return _grid([
        "................",
        "........ooo.....",
        ".......o...o....",
        "......dwwwwwd...",
        "......wbbbbbd...",
        "......wb#b#bd...",
        "......wbbbbbd...",
        "......wb###bd...",
        "......wbbbbbd...",
        "......dddddd....",
        "..yyy...........",
        ".yhhyy..........",
        ".yh.yyyyyyyyy...",
        ".yyyy....y.y.y..",
        "..yy............",
        "................",
    ], {"o": "brassdark", "d": "bark", "w": "woodlight", "b": "wood", "#": "cream", "y": "brass", "h": "honey"})


def keyring():
    return _grid([
        "................",
        ".....sssss......",
        "....s.....s.....",
        "...s.......s....",
        "...s.......s....",
        "....s.....s.....",
        ".....sssyss.....",
        "......y.yy......",
        ".....hy..yh.....",
        ".....yy..yy.....",
        ".....yh..hy.....",
        ".....yy..yy.....",
        "....yyy..yyy....",
        ".....y....y.....",
        "....yy....yy....",
        "................",
    ], {"s": "steel", "y": "brass", "h": "honey"})


def suitcase():
    return _grid([
        "................",
        "................",
        "......dddd......",
        ".....d....d.....",
        "..ttttttttttttt.",
        "..tccccccccccct.",
        "..tccccccccccct.",
        "..tssssssssssst.",
        "..tccccbbcccccu.",
        "..tccccbbcccccu.",
        "..tssssssssssst.",
        "..tccccccccccct.",
        "..tcccccccccccu.",
        "..uuuuuuuuuuuuu.",
        "...k.........k..",
        "................",
    ], {"d": "umber", "t": "caramel", "c": "cinnamon", "s": "sienna", "u": "umber", "b": "brass", "k": "coal"})


def battery_crate():
    return _grid([
        "................",
        "................",
        "....rr....kk....",
        "...rccr..kssk...",
        "..ttttttttttttt.",
        "..tlllllllllllo.",
        "..tgggggggggggo.",
        "..tgaagggggaago.",
        "..tgaagggggaago.",
        "..tggggyyggggg o".replace(" ", ""),
        "..tgggyyyygggo.",
        "..tggggyygggggo.",
        "..tgggggggggggo.",
        "..ooooooooooooo.",
        "................",
        "................",
    ], {"r": "crimson", "c": "signalred", "k": "coal", "s": "graphite", "t": "olive", "l": "sage",
        "g": "mossdark", "a": "steeldark", "y": "signalyellow", "o": "thicket"})


def drill():
    return _grid([
        "................",
        "................",
        "....yyyyyyyy....",
        "...yhhhhhhhyysss",
        "...yhyyyyyyyykk.",
        "...yyyyyyyyyy...",
        "....ooo..ky.....",
        ".....yy..k......",
        ".....yyy........",
        ".....yhy........",
        ".....yyy........",
        "....kkkkk.......",
        "....kgggk.......",
        "....kkkkk.......",
        "................",
        "................",
    ], {"y": "mustard", "h": "saffron", "s": "steel", "k": "graphite", "o": "amber", "g": "steeldark"})


def bolt_cutters():
    return _grid([
        "................",
        "..ss............",
        ".sws............",
        "..sss...........",
        "...ssa..........",
        "....aaa.........",
        ".....a.a........",
        "......rr.r......",
        ".......rr.r.....",
        "........rr.r....",
        ".........rr.r...",
        "..........cc.c..",
        "...........cc.c.",
        "............cc..",
        "................",
        "................",
    ], {"s": "steel", "w": "steelight", "a": "steeldark", "r": "signalred", "c": "crimson"})


def cash_brick():
    return _grid([
        "................",
        "................",
        "................",
        "...mmmmmmmmmm...",
        "..mllllllllllm..",
        ".mllllpppllllld.",
        ".mggggpppggggd..",
        ".mlllllpppllld..",
        ".mggggpppgggdd..",
        ".mllllpppllldd..",
        ".mggggpppgggd...",
        ".ddddddddddd....",
        "................",
        "................",
        "................",
        "................",
    ], {"m": "mint", "l": "seafoam", "g": "jade", "p": "paper", "d": "emerald"})


def velvet_pouch():
    return _grid([
        "................",
        "......y..y......",
        ".......yy.......",
        "......vvvv......",
        ".....vyyyyv.....",
        "......vvvv......",
        ".....vlvvvvv....",
        "....vlvvvvvvv...",
        "...vlvvvvvvvvw..",
        "...vlvvvvvvvvw..",
        "...vvvvvvvvvvw..",
        "...vvvvvvvvvww..",
        "....wwwwwwwww...",
        "................",
        "................",
        "................",
    ], {"y": "gold", "v": "velvet", "l": "magenta", "w": "aubergine"})


def dressing():
    return _grid([
        "................",
        "................",
        "....kkkkkkkk....",
        "...kllllllllo...",
        "...klllrrlllo...",
        "...kllrrrrllo...",
        "...klllrrlllo...",
        "...kllllllllo...",
        "...ooooooooooo..",
        ".....wwwwww.....",
        "....wbwwwwbw....",
        "....wwwwwwww....",
        "....wbwwwwbw....",
        ".....bbbbbb.....",
        "................",
        "................",
    ], {"k": "olive", "l": "khaki", "o": "mossdark", "r": "signalred", "w": "linen", "b": "bone"})


def _vial(fill: str, fill_hi: str, label: str):
    return _grid([
        "................",
        "......cccc......",
        "......cCCc......",
        "......cccc......",
        ".......gg.......",
        "......gwhg......",
        "......gwhg......",
        "......gLLg......",
        "......gLLg......",
        "......gffg......",
        "......gFfg......",
        "......gffg......",
        "......gFfg......",
        ".......ff.......",
        "................",
        "................",
    ], {"c": "crimson", "C": "salmon", "g": "silver", "w": "white", "h": "frost",
        "L": label, "f": fill, "F": fill_hi})


def dna_vial_empty():
    return _vial("frost", "white", "fog")


def dna_vial_morrie():
    return _vial("bone", "ivory", "signalyellow")


def library_card():
    """Hailey's Walter Library card: navy header, her photo (navy crewneck), a barcode, a sticky smear."""
    return _grid([
        "................",
        "................",
        "................",
        ".nnnnnnnnnnnnnn.",
        ".ngnggngnnnnnnn.",
        ".iiiiiiiiiiiiic.",
        ".ihhhiiffffffic.",
        ".isssiiiiiiiiic.",
        ".isssiiffffoiic.",
        ".innniiiiiooiic.",
        ".iiiiiiiiiiiiic.",
        ".ikikkikikkikic.",
        ".ikikkikikkikic.",
        ".ccccccccccccccc",
        "................",
        "................",
    ], {"n": "navy", "g": "gold", "i": "ivory", "c": "cream", "h": "hairdark", "s": "skinfair", "f": "fog",
        "k": "ink", "o": "honey"})


def brita():
    """A Brita pitcher: white lid with a pink H, the filter, and something pale blue that is not water."""
    return _grid([
        "................",
        "....wwwwwwww....",
        "...wwppwwwwww...",
        "..ffffffffffff..",
        "..giwwwwiiiig.k.",
        "...iwwwwiiiig..k",
        "...iiwwiiiiig..k",
        "...gbbbbbbbbg..k",
        "...gbcbbbbbbg..k",
        "...gbbbbbbbbg.k.",
        "...gbbbbbcbbgk..",
        "...gbbbbbbbbg...",
        "...gggggggggg...",
        "................",
        "................",
        "................",
    ], {"w": "white", "p": "pink", "f": "fog", "g": "frost", "i": "ice", "b": "lagoon", "c": "neoncyan",
        "k": "silver"})


def chicken():
    """One of Sergei's hens, side on, facing right: red comb and wattle, wing in shade, yellow legs."""
    return _grid([
        "................",
        ".........r.r....",
        ".........rrr....",
        "........wwwww...",
        "........wwkwyy..",
        ".gg.....wwwwy...",
        ".ggw...wwwwr....",
        ".gwwwwwwwwww....",
        "..wwwhhhhwwww...",
        "..wwhhhhhhwww...",
        "..wwwhhhhwwww...",
        "...wwwwwwwww....",
        "....ffwwwff.....",
        "......y..y......",
        ".....yy.yy......",
        "................",
    ], {"w": "white", "h": "frost", "g": "fog", "f": "fog", "r": "signalred", "k": "ink", "y": "saffron"})


def burrito_bowl():
    """A foil-rimmed kraft bowl from above and in front: rice, chicken, beans, salsa, lettuce, cheese, guac."""
    return _grid([
        "................",
        "................",
        "................",
        "...ssssssssss...",
        "..siiicccbbggs..",
        ".siitcccqbbgggs.",
        ".sittlcqqbbgggs.",
        ".siiilllqqiiits.",
        "..siiiiiiiiiis..",
        ".ssssssssssssss.",
        ".BBBBBBBBBBBBBB.",
        "..BBBBBBBBBBBB..",
        "..DDBBBBBBBBDD..",
        "...DDDDDDDDDD...",
        "................",
        "................",
    ], {"s": "silver", "i": "ivory", "c": "caramel", "b": "umber", "g": "applegreen", "t": "signalred",
        "l": "leaflight", "q": "honey", "B": "biscuit", "D": "tan"})


STORY_ICONS = {
    "icon_dna_vial_empty": dna_vial_empty,
    "icon_dna_vial_morrie": dna_vial_morrie,
    "icon_field_dressing": dressing,
    "icon_pavel_complaint_letter": envelope_white,
    "icon_courier_envelope": envelope_kraft,
    "icon_deed_space_14": deed,
    "icon_key_room_304": key_tag,
    "icon_dacha_keys": keyring,
    "icon_porter_suitcases": suitcase,
    "icon_battery_crate": battery_crate,
    "icon_heist_drill_kit": drill,
    "icon_bolt_cutters": bolt_cutters,
    "icon_cash_brick": cash_brick,
    "icon_barbu_pouch": velvet_pouch,
    "icon_library_card_hailey": library_card,
    "icon_brita_pitcher": brita,
    "icon_chicken": chicken,
    "icon_burrito_bowl": burrito_bowl,
}
