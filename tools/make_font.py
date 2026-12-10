"""Builds app/fonts/DoraPixel.ttf, an original 7-row pixel font, and its heavy cut DoraPixelBold.ttf.

Usage: python make_font.py OUT.ttf            (Dora Pixel)
       python make_font.py --bold OUT.ttf     (Dora Pixel Bold: the same letters with two-pixel strokes)
"""
import math
import struct
import sys

# Each glyph is rows of X / . separated by "/". Rows 0-6 sit above the baseline, 7-8 below it.
G = {
    ' ': '...', '!': 'X/X/X/X/X/./X', '"': 'X.X/X.X',
    '#': '.X.X./.X.X./XXXXX/.X.X./XXXXX/.X.X./.X.X.',
    '$': '..X../.XXXX/X.X../.XXX./..X.X/XXXX./..X..',
    '%': 'XX..X/XX..X/...X./..X../.X.../X..XX/X..XX',
    '&': '.XX../X..X./X.X../.X.../X.X.X/X..X./.XX.X',
    "'": 'X/X', '(': '.X/X./X./X./X./X./.X', ')': 'X./.X/.X/.X/.X/.X/X.',
    '*': '...../..X../X.X.X/.XXX./X.X.X/..X../.....',
    '+': '...../..X../..X../XXXXX/..X../..X../.....',
    ',': '../../../../../.X/.X/X.', '-': '.../.../.../XXX', '.': '././././././X',
    '/': '....X/....X/...X./..X../.X.../X..../X....',
    '0': '.XXX./X...X/X...X/X...X/X...X/X...X/.XXX.', '1': '.X./XX./.X./.X./.X./.X./XXX',
    '2': '.XXX./X...X/....X/...X./..X../.X.../XXXXX', '3': '.XXX./X...X/....X/..XX./....X/X...X/.XXX.',
    '4': '...X./..XX./.X.X./X..X./XXXXX/...X./...X.', '5': 'XXXXX/X..../XXXX./....X/....X/X...X/.XXX.',
    '6': '.XXX./X..../X..../XXXX./X...X/X...X/.XXX.', '7': 'XXXXX/....X/...X./...X./..X../..X../..X..',
    '8': '.XXX./X...X/X...X/.XXX./X...X/X...X/.XXX.', '9': '.XXX./X...X/X...X/.XXXX/....X/....X/.XXX.',
    ':': '././X/./././X', ';': '../../.X/../../../.X/X.',
    '<': '...X/..X./.X../X.../.X../..X./...X', '=': '..../..../XXXX/..../XXXX',
    '>': 'X.../.X../..X./...X/..X./.X../X...', '?': '.XXX./X...X/....X/...X./..X../...../..X..',
    '@': '.XXX./X...X/X.XXX/X.X.X/X.XXX/X..../.XXX.',
    'A': '.XXX./X...X/X...X/XXXXX/X...X/X...X/X...X', 'B': 'XXXX./X...X/X...X/XXXX./X...X/X...X/XXXX.',
    'C': '.XXX./X...X/X..../X..../X..../X...X/.XXX.', 'D': 'XXXX./X...X/X...X/X...X/X...X/X...X/XXXX.',
    'E': 'XXXXX/X..../X..../XXXX./X..../X..../XXXXX', 'F': 'XXXXX/X..../X..../XXXX./X..../X..../X....',
    'G': '.XXX./X...X/X..../X.XXX/X...X/X...X/.XXX.', 'H': 'X...X/X...X/X...X/XXXXX/X...X/X...X/X...X',
    'I': 'XXX/.X./.X./.X./.X./.X./XXX', 'J': '....X/....X/....X/....X/X...X/X...X/.XXX.',
    'K': 'X...X/X..X./X.X../XX.../X.X../X..X./X...X', 'L': 'X..../X..../X..../X..../X..../X..../XXXXX',
    'M': 'X...X/XX.XX/X.X.X/X.X.X/X...X/X...X/X...X', 'N': 'X...X/XX..X/XX..X/X.X.X/X..XX/X..XX/X...X',
    'O': '.XXX./X...X/X...X/X...X/X...X/X...X/.XXX.', 'P': 'XXXX./X...X/X...X/XXXX./X..../X..../X....',
    'Q': '.XXX./X...X/X...X/X...X/X.X.X/X..X./.XX.X', 'R': 'XXXX./X...X/X...X/XXXX./X.X../X..X./X...X',
    'S': '.XXXX/X..../X..../.XXX./....X/....X/XXXX.', 'T': 'XXXXX/..X../..X../..X../..X../..X../..X..',
    'U': 'X...X/X...X/X...X/X...X/X...X/X...X/.XXX.', 'V': 'X...X/X...X/X...X/X...X/X...X/.X.X./..X..',
    'W': 'X...X/X...X/X...X/X.X.X/X.X.X/XX.XX/X...X', 'X': 'X...X/X...X/.X.X./..X../.X.X./X...X/X...X',
    'Y': 'X...X/X...X/.X.X./..X../..X../..X../..X..', 'Z': 'XXXXX/....X/...X./..X../.X.../X..../XXXXX',
    '[': 'XX/X./X./X./X./X./XX', '\\': 'X..../X..../.X.../..X../...X./....X/....X', ']': 'XX/.X/.X/.X/.X/.X/XX',
    '^': '..X../.X.X./X...X', '_': '...../...../...../...../...../...../...../XXXXX', '`': 'X./.X',
    'a': '...../...../.XXX./....X/.XXXX/X...X/.XXXX', 'b': 'X..../X..../XXXX./X...X/X...X/X...X/XXXX.',
    'c': '..../..../.XXX/X.../X.../X.../.XXX', 'd': '....X/....X/.XXXX/X...X/X...X/X...X/.XXXX',
    'e': '...../...../.XXX./X...X/XXXXX/X..../.XXXX', 'f': '..XX/.X../XXXX/.X../.X../.X../.X..',
    'g': '...../...../.XXXX/X...X/X...X/X...X/.XXXX/....X/.XXX.', 'h': 'X..../X..../X.XX./XX..X/X...X/X...X/X...X',
    'i': 'X/./X/X/X/X/X', 'j': '..X/.../..X/..X/..X/..X/..X/..X/XX.', 'k': 'X.../X.../X..X/X.X./XX../X.X./X..X',
    'l': 'X./X./X./X./X./X./.X', 'm': '...../...../XX.X./X.X.X/X.X.X/X.X.X/X.X.X',
    'n': '...../...../X.XX./XX..X/X...X/X...X/X...X', 'o': '...../...../.XXX./X...X/X...X/X...X/.XXX.',
    'p': '...../...../XXXX./X...X/X...X/X...X/XXXX./X..../X....',
    'q': '...../...../.XXXX/X...X/X...X/X...X/.XXXX/....X/....X', 'r': '..../..../X.XX/XX../X.../X.../X...',
    's': '...../...../.XXXX/X..../.XXX./....X/XXXX.', 't': '.X../.X../XXXX/.X../.X../.X../..XX',
    'u': '...../...../X...X/X...X/X...X/X..XX/.XX.X', 'v': '...../...../X...X/X...X/X...X/.X.X./..X..',
    'w': '...../...../X...X/X...X/X.X.X/X.X.X/.X.X.', 'x': '...../...../X...X/.X.X./..X../.X.X./X...X',
    'y': '...../...../X...X/X...X/X...X/X...X/.XXXX/....X/.XXX.', 'z': '...../...../XXXXX/...X./..X../.X.../XXXXX',
    '{': '..X/.X./.X./X../.X./.X./..X', '|': 'X/X/X/X/X/X/X', '}': 'X../.X./.X./..X/.X./.X./X..',
    '~': '...../...../...../.X..X/X.X.X/X..X.',
    '‘': 'X/X', '’': 'X/X', '“': 'X.X/X.X', '”': 'X.X/X.X',
    '–': '..../..../..../XXXX', '—': '...../...../...../XXXXX',
    '…': '...../...../...../...../...../...../X.X.X',
    '·': './././X/X', '×': '...../...../X...X/.X.X./..X../.X.X./X...X',
    'é': '...X./..X../.XXX./X...X/XXXXX/X..../.XXXX',
    '♥': '...../.X.X./XXXXX/XXXXX/.XXX./..X..',
}
U = 100


def rects(rows):
    def on(x, y):
        return y < len(rows) and x < len(rows[y]) and rows[y][x] == 'X'
    used, out = set(), []
    for y in range(len(rows)):
        for x in range(len(rows[y])):
            if not on(x, y) or (x, y) in used:
                continue
            x2 = x
            while on(x2 + 1, y) and (x2 + 1, y) not in used:
                x2 += 1
            y2 = y
            while all(on(i, y2 + 1) and (i, y2 + 1) not in used for i in range(x, x2 + 1)):
                y2 += 1
            used.update((i, j) for j in range(y, y2 + 1) for i in range(x, x2 + 1))
            out.append((x * U, (6 - y2) * U, (x2 + 1) * U, (7 - y) * U))
    return out


def glyph(rs):
    if not rs:
        return b''
    pts, ends = [], []
    for x0, y0, x1, y1 in rs:
        pts += [(x0, y0), (x0, y1), (x1, y1), (x1, y0)]
        ends.append(len(pts) - 1)
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    d = struct.pack('>hhhhh', len(rs), min(xs), min(ys), max(xs), max(ys))
    d += b''.join(struct.pack('>H', e) for e in ends) + struct.pack('>H', 0) + bytes([1] * len(pts))
    px = py = 0
    bx = by = b''
    for x, y in pts:
        bx += struct.pack('>h', x - px)
        by += struct.pack('>h', y - py)
        px, py = x, y
    d += bx + by
    return d + b'\0' * (-len(d) % 4)


def embolden(rows):
    """Two-pixel strokes: first widen every one-pixel gap between two strokes (so m, w and # stay open),
    then draw each row again one pixel to the right."""
    w = max(len(r) for r in rows)
    rows = [r.ljust(w, '.') for r in rows]
    gaps = {c for r in rows for c in range(1, w - 1) if r[c] == '.' and r[c - 1] == 'X' and r[c + 1] == 'X'}
    rows = [''.join(ch * (2 if i in gaps else 1) for i, ch in enumerate(r)) for r in rows]
    out = []
    for r in rows:
        o = ['.'] * (len(r) + 1)
        for i, ch in enumerate(r):
            if ch == 'X':
                o[i] = o[i + 1] = 'X'
        out.append(''.join(o))
    return out


def checksum(b):
    b += b'\0' * (-len(b) % 4)
    return sum(struct.unpack('>%dI' % (len(b) // 4), b)) & 0xFFFFFFFF


def build(bold=False):
    chars = sorted(G)
    gl, adv, lsb = [glyph([(0, 0, 400, 700)])], [500], [0]
    max_pts, max_con = 4, 1
    for c in chars:
        rows = G[c].split('/')
        if bold and c != ' ':
            rows = embolden(rows)
        rs = rects(rows)
        gl.append(glyph(rs))
        adv.append(4 * U if c == ' ' else (max(len(r) for r in rows) + 1) * U)
        lsb.append(min([r[0] for r in rs] or [0]))
        max_pts, max_con = max(max_pts, 4 * len(rs)), max(max_con, len(rs))
    loca = [0]
    for g in gl:
        loca.append(loca[-1] + len(g))
    n = len(gl)

    segs = []
    for i, c in enumerate(chars):
        o = ord(c)
        if segs and o == segs[-1][1] + 1:
            segs[-1][1] = o
        else:
            segs.append([o, o, i + 1 - o])
    segs.append([0xFFFF, 0xFFFF, 1])
    sc, p2 = len(segs), 1
    while p2 * 2 <= sc:
        p2 *= 2
    cm = struct.pack('>HHHHHHH', 4, 16 + 8 * sc, 0, sc * 2, p2 * 2, int(math.log2(p2)), sc * 2 - p2 * 2)
    cm += b''.join(struct.pack('>H', s[1]) for s in segs) + b'\0\0'
    cm += b''.join(struct.pack('>H', s[0]) for s in segs)
    cm += b''.join(struct.pack('>H', s[2] & 0xFFFF) for s in segs) + b'\0\0' * sc

    asc, desc = 800, 200
    tables = {
        b'cmap': struct.pack('>HHHHI', 0, 1, 3, 1, 12) + cm,
        b'glyf': b''.join(gl),
        b'head': struct.pack('>IIIIHHqqhhhhHHhhh', 0x10000, 0x10000, 0, 0x5F0F3CF5, 0x000B, 1000,
                             3600000000, 3600000000, 0, -desc, 600, asc, 0, 8, 2, 1, 0),
        b'hhea': struct.pack('>IhhhHhhhhhhhhhhhH', 0x10000, asc, -desc, 0, max(adv), 0, 0, 600,
                             1, 0, 0, 0, 0, 0, 0, 0, n),
        b'hmtx': b''.join(struct.pack('>Hh', a, l) for a, l in zip(adv, lsb)),
        b'loca': b''.join(struct.pack('>I', x) for x in loca),
        b'maxp': struct.pack('>IHHHHHHHHHHHHHH', 0x10000, n, max_pts, max_con, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0),
        b'post': struct.pack('>IIhhIIIII', 0x30000, 0, -100, 50, 0, 0, 0, 0, 0),
    }
    os2 = struct.pack('>HhHHHhhhhhhhhhhh', 4, 500, 400, 5, 0, 650, 700, 0, 140, 650, 700, 0, 480, 50, 260, 0)
    os2 += bytes(10) + struct.pack('>IIII', 1, 0, 0, 0) + b'DORA'
    os2 += struct.pack('>HHHhhhHHII', 0x40, 32, 0x2665, asc, -desc, 0, asc, desc, 1, 0)
    os2 += struct.pack('>hhHHH', 500, 700, 0, 32, 1)
    tables[b'OS/2'] = os2
    name = 'Dora Pixel Bold' if bold else 'Dora Pixel'
    strings = {1: name, 2: 'Regular', 3: name + ' 1.0', 4: name, 5: 'Version 1.0', 6: name.replace(' ', '')}
    rec = st = b''
    for k in sorted(strings):
        b = strings[k].encode('utf-16-be')
        rec += struct.pack('>HHHHHH', 3, 1, 0x409, k, len(b), len(st))
        st += b
    tables[b'name'] = struct.pack('>HHH', 0, len(strings), 6 + len(rec)) + rec + st

    k = len(tables)
    p2 = 8
    hdr = struct.pack('>IHHHH', 0x10000, k, p2 * 16, 3, k * 16 - p2 * 16)
    start, body, head_off = 12 + 16 * k, b'', 0
    for t in sorted(tables):
        b = tables[t]
        if t == b'head':
            head_off = start + len(body)
        hdr += t + struct.pack('>III', checksum(b), start + len(body), len(b))
        body += b + b'\0' * (-len(b) % 4)
    f = bytearray(hdr + body)
    f[head_off + 8:head_off + 12] = struct.pack('>I', (0xB1B0AFBA - checksum(bytes(f))) & 0xFFFFFFFF)
    return bytes(f), n


if __name__ == '__main__':
    bold = '--bold' in sys.argv
    out = [a for a in sys.argv[1:] if a != '--bold'][0]
    data, count = build(bold)
    with open(out, 'wb') as fh:
        fh.write(data)
    print('glyphs', count, 'bytes', len(data))
