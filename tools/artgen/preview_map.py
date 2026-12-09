"""Approximate whole-map preview (flat terrain colours + prop sprites, Y-sorted)."""
from __future__ import annotations

import json
import sys
from pathlib import Path

from PIL import Image

from pix import CONTENT, PAL

KIND_COL = {}
for k in json.loads((CONTENT / "data" / "tile_kinds.json").read_text()):
    KIND_COL[k["Id"]] = PAL.get(k["Palette"], (255, 0, 255))
KIND_COL.update({1: PAL["lawn"], 3: PAL["putty"], 11: PAL["sidewalk"], 33: PAL["fog"], 12: PAL["asphalt"]})

_SPR = {}


def sprite(pid):
    if pid not in _SPR:
        p = next((CONTENT / "props").rglob(f"{pid}.prop.json"))
        d = json.loads(p.read_text())
        im = Image.new("RGBA", (d["width"], d["height"]), (0, 0, 0, 0))
        px = im.load()
        for y, row in enumerate(d["pixels"]):
            for x, ch in enumerate(row):
                n = d["chars"].get(ch, "")
                if n:
                    px[x, y] = PAL[n] + (255,)
        _SPR[pid] = (d, im)
    return _SPR[pid]


def render(mid: str, out: Path, scale: int = 1):
    m = json.loads((CONTENT / "maps" / f"{mid}.json").read_text())
    W, H, ts = m["width"], m["height"], m["tileSize"]
    im = Image.new("RGBA", (W * ts, H * ts), (0, 0, 0, 255))
    px = im.load()
    for ty in range(H):
        for tx in range(W):
            c = KIND_COL.get(m["tiles"][ty * W + tx], (255, 0, 255))
            if m["collision"][ty * W + tx]:
                c = tuple(int(v * 0.8) for v in c)
            for y in range(ts):
                for x in range(ts):
                    px[tx * ts + x, ty * ts + y] = c + (255,)
    for o in sorted(m["objects"], key=lambda o: o["y"]):
        d, s = sprite(o["prop"])
        im.alpha_composite(s, (max(0, o["x"] - d["anchorX"]), max(0, o["y"] - d["anchorY"])))
    for dd in m["doors"]:
        for x in range(ts):
            px[dd["x"] * ts + x, dd["y"] * ts + ts - 1] = (255, 0, 255, 255)
    if scale != 1:
        im = im.resize((im.width * scale, im.height * scale), Image.NEAREST)
    im.convert("RGB").save(out)


if __name__ == "__main__":
    render(sys.argv[1], Path(sys.argv[2]), int(sys.argv[3]) if len(sys.argv) > 3 else 1)
