"""Furniture bag icons, shrunk from each piece's front-view prop sprite.

Every furniture.json item gets icon_<id> unless icons.py draws one by hand. The prop is
cropped to its opaque pixels, reduced to fit 14x14 by taking the most common colour in
each cell (keeps palette colours, no blending), centred, and given the usual outline.
"""
from __future__ import annotations

import collections
import json

from pix import CONTENT, Canvas

S = 16
BOX = 14


def load_prop(pid: str) -> Canvas:
    path = next((CONTENT / "props").rglob(f"{pid}.prop.json"))
    d = json.loads(path.read_text())
    cv = Canvas(d["width"], d["height"])
    for y, row in enumerate(d["pixels"]):
        for x, ch in enumerate(row):
            name = d["chars"].get(ch, "")
            if name:
                cv.set(x, y, name)
    return cv


def crop(cv: Canvas) -> Canvas:
    pts = [(x, y) for y in range(cv.h) for x in range(cv.w) if cv.get(x, y)]
    x0, x1 = min(p[0] for p in pts), max(p[0] for p in pts)
    y0, y1 = min(p[1] for p in pts), max(p[1] for p in pts)
    out = Canvas(x1 - x0 + 1, y1 - y0 + 1)
    for y in range(out.h):
        for x in range(out.w):
            out.set(x, y, cv.get(x0 + x, y0 + y))
    return out


def shrink(cv: Canvas, box: int = BOX) -> Canvas:
    f = max(cv.w, cv.h) / box
    if f <= 1:
        return cv
    w, h = max(1, round(cv.w / f)), max(1, round(cv.h / f))
    out = Canvas(w, h)
    for ty in range(h):
        for tx in range(w):
            x0, y0 = int(tx * cv.w / w), int(ty * cv.h / h)
            x1, y1 = max(x0 + 1, int((tx + 1) * cv.w / w)), max(y0 + 1, int((ty + 1) * cv.h / h))
            cells = [cv.get(x, y) for y in range(y0, y1) for x in range(x0, x1)]
            solid = [c for c in cells if c]
            if len(solid) * 2 >= len(cells):
                out.set(tx, ty, collections.Counter(solid).most_common(1)[0][0])
    return out


def prop_icon(pid: str) -> Canvas:
    small = shrink(crop(load_prop(pid)))
    cv = Canvas(S, S)
    ox, oy = (S - small.w) // 2, (S - small.h) // 2
    for y in range(small.h):
        for x in range(small.w):
            cv.put(ox + x, oy + y, small.get(x, y))
    cv.outline(darken=3)
    return cv


def furniture_icons() -> dict:
    items = json.loads((CONTENT / "data" / "furniture.json").read_text())["items"]
    return {f"icon_{f['id']}": (lambda pid=f["prop"]: prop_icon(pid)) for f in items}
