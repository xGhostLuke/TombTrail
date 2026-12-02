#!/usr/bin/env python3
"""Reduce a PNG to the TombTrail palette (Art/Palette.png).

usage: python -I Tools/Art/reduce_to_palette.py <input.png> <output.png>

Every non-transparent pixel is mapped to the nearest palette colour (distance in CIE Lab,
so greys, olive and brown keep their hue and lightness better than in plain RGB).
Alpha is hard: < 128 becomes 0 (RGB set to 0), otherwise 255. Deterministic: ties go to the
colour listed first in Palette.png (row by row). Needs only the standard library and Pillow.
"""
import os
import sys

from PIL import Image

PALETTE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Art", "Palette.png")


def _lin(c):
    c /= 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def to_lab(rgb):
    r, g, b = (_lin(c) for c in rgb)
    x = (0.4124564 * r + 0.3575761 * g + 0.1804375 * b) / 0.95047
    y = 0.2126729 * r + 0.7151522 * g + 0.0721750 * b
    z = (0.0193339 * r + 0.1191920 * g + 0.9503041 * b) / 1.08883

    def f(t):
        return t ** (1 / 3) if t > 216 / 24389 else (24389 / 27 * t + 16) / 116

    fx, fy, fz = f(x), f(y), f(z)
    return (116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz))


def load_palette(path=PALETTE):
    im = Image.open(path).convert("RGBA")
    colours = []
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = im.getpixel((x, y))
            if a >= 128 and (r, g, b) not in colours:
                colours.append((r, g, b))
    return colours


def reduce_image(im, palette):
    labs = [to_lab(c) for c in palette]
    cache = {}
    out = Image.new("RGBA", im.size, (0, 0, 0, 0))
    src = im.convert("RGBA")
    for y in range(src.height):
        for x in range(src.width):
            r, g, b, a = src.getpixel((x, y))
            if a < 128:
                continue
            key = (r, g, b)
            if key not in cache:
                lab = to_lab(key)
                best = min(range(len(palette)), key=lambda i: sum((p - q) ** 2 for p, q in zip(lab, labs[i])))
                cache[key] = palette[best]
            out.putpixel((x, y), cache[key] + (255,))
    return out


def main(argv):
    if len(argv) != 3:
        print(__doc__)
        return 2
    palette = load_palette()
    out = reduce_image(Image.open(argv[1]), palette)
    out.save(argv[2])
    colours = {out.getpixel((x, y))[:3] for y in range(out.height) for x in range(out.width) if out.getpixel((x, y))[3]}
    print("%s -> %s: %d colours of %d" % (argv[1], argv[2], len(colours), len(palette)))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
