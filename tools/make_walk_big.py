"""Builds app/character/walk_big.png: Dora's walk drawings at twice the size, for the sign scenes.

Her sitting drawings (idle, hold, celebrate) are twice the scale of her walk drawings, so next to the sign she
seemed to shrink when she stood up to tow it and grow when she sat down. This doubles the walk strip with Scale2x
(EPX): every art pixel becomes four, and corners on diagonal edges take the neighbouring colour, so the edges stay
one pixel fine like the sitting drawings instead of turning into 2x2 blocks. walk.png itself is left alone (the
panel's little yard window still uses it at its own size).

Usage: python make_walk_big.py walk.png walk_big.png
"""
import sys
from PIL import Image


def scale2x(img):
    img = img.convert("RGBA")
    w, h = img.size
    src = img.load()
    out = Image.new("RGBA", (w * 2, h * 2))
    dst = out.load()

    def at(x, y):
        return src[min(max(x, 0), w - 1), min(max(y, 0), h - 1)]

    for y in range(h):
        for x in range(w):
            p = src[x, y]
            a, b, c, d = at(x, y - 1), at(x + 1, y), at(x - 1, y), at(x, y + 1)   # up, right, left, down
            e0 = a if c == a and c != d and a != b else p
            e1 = b if a == b and a != c and b != d else p
            e2 = c if d == c and d != b and c != a else p
            e3 = d if b == d and b != a and d != c else p
            dst[2 * x, 2 * y], dst[2 * x + 1, 2 * y] = e0, e1
            dst[2 * x, 2 * y + 1], dst[2 * x + 1, 2 * y + 1] = e2, e3
    return out


if __name__ == "__main__":
    scale2x(Image.open(sys.argv[1])).save(sys.argv[2])
