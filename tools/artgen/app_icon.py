"""App icon: a beetle on a dusk sky over panel blocks, drawn on a 32x32 grid in palette colours.

Writes
  src/<game>/Icon.ico            16..256, Windows exe + window icon
  src/<game>/Icon.bmp            256x256, window icon MonoGame loads on macOS/Linux
  packaging/icon.png             1024x1024 full-bleed (itch.io, README)
  packaging/macos/AppIcon.icns   macOS bundle icon, inset on Apple's 824/1024 grid (needs iconutil)

Run from anywhere: python3 tools/artgen/app_icon.py [preview.png]
"""
from __future__ import annotations

import json
import math
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image

REPO = Path(__file__).resolve().parents[2]
PAL = {c["name"]: (c["r"], c["g"], c["b"], 255) for c in json.loads((REPO / "content/data/palette.json").read_text())}
N = 32
CLEAR = (0, 0, 0, 0)

BAYER4 = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]
SKY = ["indigo", "twilight", "violet", "mauve", "coral", "salmon", "afterglow", "apricot"]
SHELL = ["peat", "umber", "sienna", "cinnamon", "caramel", "toast"]   # dark .. light
LIT = ["amber", "lamplight", "honey"]


def plate_mask(x: int, y: int, r: float = 5.0) -> int:
    """0 outside, 1 border, 2 inside of a rounded square filling the grid."""
    def inside(px: float, py: float) -> bool:
        cx = min(max(px, r), N - r)
        cy = min(max(py, r), N - r)
        return (px - cx) ** 2 + (py - cy) ** 2 <= r * r
    if not inside(x + 0.5, y + 0.5):
        return 0
    edge = any(not inside(x + 0.5 + dx, y + 0.5 + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
    return 1 if edge else 2


def background() -> list[list[tuple]]:
    g = [[CLEAR] * N for _ in range(N)]
    horizon = 25
    for y in range(N):
        for x in range(N):
            m = plate_mask(x, y)
            if m == 0:
                continue
            if m == 1:
                g[y][x] = PAL["void"]
                continue
            t = min(1.0, max(0.0, (y - 1) / (horizon - 1)))
            v = t ** 1.25 * (len(SKY) - 1)
            i = int(v)
            frac = v - i
            if frac * 16 > BAYER4[y % 4][x % 4] and i + 1 < len(SKY):
                i += 1
            g[y][x] = PAL[SKY[i]]

    # moon, upper right, with a dark bite taken out (a crescent)
    for y in range(N):
        for x in range(N):
            if plate_mask(x, y) != 2:
                continue
            if math.hypot(x - 6.0, y - 6.5) <= 2.8:
                g[y][x] = PAL["moon"]
                if math.hypot(x - 7.4, y - 5.4) <= 2.3:
                    g[y][x] = g[y][x + 4] if x + 4 < N else PAL["indigo"]

    # panel blocks: left tall, right lower, a low one behind; lit windows in a grid
    blocks = [(1, 8, 20, "ink", 0), (25, 31, 21, "ink", 1), (6, 27, 24, "night", 2)]
    for x0, x1, top, col, seed in blocks:
        for y in range(top, N):
            for x in range(x0, x1):
                if plate_mask(x, y) != 2:
                    continue
                g[y][x] = PAL[col]
                wx, wy = x - x0, y - top
                if y < 28 and wy >= 2 and wy % 3 == 2 and wx % 2 == 1 and x < x1 - 1:
                    h = (x * 7 + y * 13 + seed * 5) % 11
                    if h < 5:
                        g[y][x] = PAL[LIT[h % len(LIT)]]
                    elif h < 8:
                        g[y][x] = PAL["windowdark"]
    for y in range(28, N):
        for x in range(N):
            if plate_mask(x, y) == 2:
                g[y][x] = PAL["soot"]
    return g


def beetle(g: list[list[tuple]]) -> None:
    body: dict[tuple[int, int], tuple] = {}

    def shade(nx: float, ny: float, base: int) -> tuple:
        lit = -nx * 0.55 - ny * 0.75            # light from upper left
        k = max(0, min(len(SHELL) - 1, round(base + lit * 2.2)))
        return PAL[SHELL[k]]

    def ellipse(cx: float, cy: float, rx: float, ry: float, base: int) -> None:
        for y in range(N):
            for x in range(N):
                dx, dy = (x + 0.5 - cx) / rx, (y + 0.5 - cy) / ry
                if dx * dx + dy * dy <= 1.0:
                    body[(x, y)] = shade(dx, dy, base)

    ellipse(15.5, 20.0, 6.6, 8.2, 3)   # wing cases
    ellipse(15.5, 10.8, 4.8, 2.8, 2)   # pronotum
    ellipse(15.5, 7.0, 2.6, 1.9, 1)    # head

    # seam between the wing cases, and the gap under the pronotum
    for y in range(13, 29):
        if (15, y) in body:
            body[(15, y)] = PAL["peat"]
    for x in range(10, 22):
        if (x, 13) in body:
            body[(x, 13)] = PAL["peat"]

    # gloss: a bright streak on each wing case
    for x, y in ((12, 15), (12, 16), (12, 17), (18, 15), (18, 16)):
        body[(x, y)] = PAL["peach"] if x < 15 else PAL["toast"]
    body[(14, 9)] = PAL["toast"]

    # legs and feelers: one-pixel strokes, mirrored. Joints bend back like a real beetle's.
    paths = [
        [(10, 10), (9, 9), (8, 8), (7, 7), (7, 6), (6, 5)],               # front
        [(9, 17), (8, 17), (7, 16), (6, 16), (5, 17), (4, 18), (4, 19)],  # middle
        [(10, 24), (9, 25), (8, 26), (7, 27), (7, 28)],                   # hind
        [(15, 5), (14, 4), (13, 3), (12, 2), (11, 2)],                    # feeler
    ]
    strokes: set[tuple[int, int]] = set()
    for p in paths:
        for x, y in p:
            strokes.add((x, y))
            strokes.add((N - 2 - x, y))   # mirror about the seam at x = 15

    outline: set[tuple[int, int]] = set()
    for (x, y) in list(body):
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            q = (x + dx, y + dy)
            if q not in body and 0 <= q[0] < N and 0 <= q[1] < N:
                outline.add(q)
    for (x, y) in strokes - outline:
        if plate_mask(x, y) == 2 and (x, y) not in body:
            g[y][x] = PAL["void"]
    for (x, y) in outline:
        if plate_mask(x, y) == 2:
            g[y][x] = PAL["void"]
    for (x, y), c in body.items():
        g[y][x] = c


def render() -> Image.Image:
    g = background()
    beetle(g)
    img = Image.new("RGBA", (N, N))
    img.putdata([c for row in g for c in row])
    return img


def scaled(img: Image.Image, size: int) -> Image.Image:
    if size % N == 0:
        return img.resize((size, size), Image.NEAREST)
    big = img.resize((N * 32, N * 32), Image.NEAREST)
    return big.resize((size, size), Image.BOX)


def mac_inset(img: Image.Image) -> Image.Image:
    # Apple's grid: an 824x824 body centred on 1024. 26 px per grid cell gives 832.
    canvas = Image.new("RGBA", (1024, 1024), CLEAR)
    body = img.resize((N * 26, N * 26), Image.NEAREST)
    canvas.alpha_composite(body, ((1024 - body.width) // 2, (1024 - body.height) // 2))
    return canvas


def write_icns(img: Image.Image, out: Path) -> None:
    if shutil.which("iconutil") is None:
        print("iconutil not found (macOS only); skipped", out)
        return
    master = mac_inset(img)
    with tempfile.TemporaryDirectory() as tmp:
        iconset = Path(tmp) / "AppIcon.iconset"
        iconset.mkdir()
        for s in (16, 32, 128, 256, 512):
            master.resize((s, s), Image.LANCZOS).save(iconset / f"icon_{s}x{s}.png")
            master.resize((s * 2, s * 2), Image.LANCZOS).save(iconset / f"icon_{s}x{s}@2x.png")
        out.parent.mkdir(parents=True, exist_ok=True)
        subprocess.run(["iconutil", "-c", "icns", str(iconset), "-o", str(out)], check=True)


def main() -> None:
    img = render()
    src = next(REPO.glob("src/*/*.csproj")).parent
    sizes = [16, 24, 32, 48, 64, 128, 256]
    frames = [scaled(img, s) for s in sizes]
    frames[-1].save(src / "Icon.ico", format="ICO", sizes=[(s, s) for s in sizes], append_images=frames[:-1])
    frames[-1].save(src / "Icon.bmp", format="BMP")
    (REPO / "packaging").mkdir(exist_ok=True)
    scaled(img, 1024).save(REPO / "packaging/icon.png")
    write_icns(img, REPO / "packaging/macos/AppIcon.icns")
    if len(sys.argv) > 1:
        sheet = Image.new("RGBA", (1024 + 256 + 64 + 48, 1024), PAL["paper"])
        sheet.alpha_composite(scaled(img, 1024), (0, 0))
        x = 1024 + 16
        for s in (256, 64, 32, 16):
            sheet.alpha_composite(scaled(img, s), (x, 16))
            x += 0 if s == 256 else 0
            sheet.alpha_composite(scaled(img, s), (1040, 300 + {256: 0, 64: 280, 32: 360, 16: 410}[s]))
        sheet.save(sys.argv[1])
    print("icon written")


if __name__ == "__main__":
    main()
