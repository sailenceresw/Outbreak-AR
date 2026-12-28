"""Models what is behind the doors: a home, a shop and a small clinic, with everything in them that can be searched.

Writes public/models/room-*.bin for the picture and public/js/rooms.js for the walls you bump into, the places worth
searching and where something may be standing. Run after surfaces.py, then squeeze.py.
"""

import json
import struct

import bpy
import numpy as np

from paths import ROOT

MODELS = ROOT + 'pi-web/public/models/'
rng = np.random.default_rng(8)
TALL = 2.65
DARK, PINE, PALE, STEEL = (0.3, 0.22, 0.17), (0.6, 0.45, 0.32), (0.82, 0.78, 0.7), (0.62, 0.64, 0.64)


class Room:
    def __init__(s, name, wide, deep, lamp, lamp2):
        s.name, s.wide, s.deep = name, wide, deep
        s.parts, s.solid, s.search, s.spawn = {}, [], [], []
        s.lamps = [lamp, lamp2]

    # ---------- shapes ----------
    def face(s, mat, a, b, c, d, uv, tint, step=0.55):
        """A flat piece, cut small enough for the baked shadow in its corners to show."""
        a, b, c, d = (np.array(p, float) for p in (a, b, c, d))
        nx, ny = max(1, round(np.linalg.norm(b - a) / step)), max(1, round(np.linalg.norm(d - a) / step))
        u, v = np.meshgrid(np.linspace(0, 1, nx + 1), np.linspace(0, 1, ny + 1))
        u, v = u.ravel()[:, None], v.ravel()[:, None]
        p = a * (1 - u) * (1 - v) + b * u * (1 - v) + c * u * v + d * (1 - u) * v
        k = np.array([[j * (nx + 1) + i for i in range(nx)] for j in range(ny)]).ravel()
        f = np.concatenate([np.stack([k, k + 1, k + nx + 2], 1), np.stack([k, k + nx + 2, k + nx + 1], 1)])
        s.parts.setdefault(mat, []).append((p, np.hstack([u * uv[0], v * uv[1]]), f, np.tile(tint, (len(p), 1))))

    def box(s, mat, size, at, tint=PALE, turn=0.0, lean=0.0, scale=1.0):
        w, h, d = np.array(size) / 2
        c, n, cl, nl = np.cos(turn), np.sin(turn), np.cos(lean), np.sin(lean)

        def to(x, y, z):
            y, z = y * cl - z * nl, y * nl + z * cl
            return (at[0] + x * c + z * n, at[1] + y, at[2] - x * n + z * c)

        P = lambda *q: to(*q)
        W, H, D = np.array(size) * scale
        for quad, uv in (
            ((P(-w, -h, d), P(w, -h, d), P(w, h, d), P(-w, h, d)), (W, H)),
            ((P(w, -h, -d), P(-w, -h, -d), P(-w, h, -d), P(w, h, -d)), (W, H)),
            ((P(w, -h, d), P(w, -h, -d), P(w, h, -d), P(w, h, d)), (D, H)),
            ((P(-w, -h, -d), P(-w, -h, d), P(-w, h, d), P(-w, h, -d)), (D, H)),
            ((P(-w, h, d), P(w, h, d), P(w, h, -d), P(-w, h, -d)), (W, D)),
            ((P(-w, -h, -d), P(w, -h, -d), P(w, -h, d), P(-w, -h, d)), (W, D)),
        ):
            s.face(mat, *quad, uv, tint)

    # ---------- the building ----------
    def shell(s, wall, floor, floor_mat='floor'):
        w, d = s.wide / 2, s.deep / 2
        s.face(floor_mat, (-w, 0, d), (w, 0, d), (w, 0, -d), (-w, 0, -d), (s.wide * 0.6, s.deep * 0.6), floor)
        s.face('plaster', (-w, TALL, -d), (w, TALL, -d), (w, TALL, d), (-w, TALL, d), (s.wide * 0.4, s.deep * 0.4), (0.6, 0.58, 0.54))
        s.wall_tint = wall
        s.wall('x', -d, -w, w)
        s.wall('z', -w, -d, d)
        s.wall('z', w, -d, d)
        s.wall('x', d, -w, w, [(-0.55, 0.55)])
        # the front door, shut behind you
        s.box('door', (1.06, 2.06, 0.05), (0, 1.03, d + 0.03), (0.9, 0.82, 0.78), scale=1)
        q = s.parts['door'][-6]
        s.parts['door'][-6:] = [(p, np.stack([(p[:, 0] + 0.53) / 1.06, p[:, 1] / 2.06], 1), f, t) for p, _, f, t in s.parts['door'][-6:]]
        s.solid.append([0, d + 0.1, 1.2, 0.2, 0])

    def wall(s, axis, at, a, b, gaps=()):
        """A wall along x or z with doorways cut in it; the frames and skirting come with it."""
        thick, edges = 0.14, [a, *[v for g in gaps for v in g], b]
        place = (lambda along, y, off=0: (along, y, at + off)) if axis == 'x' else (lambda along, y, off=0: (at + off, y, along))
        size = (lambda long, h, t: (long, h, t)) if axis == 'x' else (lambda long, h, t: (t, h, long))
        for lo, hi in zip(edges[::2], edges[1::2]):
            if hi - lo < 0.02:
                continue
            mid, long = (lo + hi) / 2, hi - lo
            s.box('plaster', size(long, TALL, thick), place(mid, TALL / 2), s.wall_tint, scale=0.5)
            s.box('paint', size(long, 0.12, thick + 0.03), place(mid, 0.06), DARK)
            x, _, z = place(mid, 0)
            w, _, d = size(long, 0, thick)
            s.solid.append([x, z, w, d, 0])
        for lo, hi in gaps:
            s.box('plaster', size(hi - lo, TALL - 2.1, thick), place((lo + hi) / 2, 2.1 + (TALL - 2.1) / 2), s.wall_tint, scale=0.5)
            for edge in (lo, hi):
                s.box('wood', size(0.07, 2.1, thick + 0.06), place(edge, 1.05), DARK)
            s.box('wood', size(hi - lo + 0.14, 0.08, thick + 0.06), place((lo + hi) / 2, 2.12), DARK)

    def window(s, x, z, face, boards=False):
        """face: the way into the room, as (x, z)."""
        turn = np.arctan2(face[0], face[1])
        off = lambda k: (x + face[0] * k, z + face[1] * k)
        a, b = off(0.09), off(0.11)
        s.box('glass', (1.0, 1.05, 0.02), (a[0], 1.55, a[1]), turn=turn)
        side = (face[1], -face[0])
        for k in (-0.53, 0.53):
            s.box('paint', (0.07, 1.2, 0.06), (b[0] + side[0] * k, 1.55, b[1] + side[1] * k), PALE, turn)
        for y in (0.99, 1.55, 2.11):
            s.box('paint', (1.12, 0.06 if y != 1.55 else 0.04, 0.06), (b[0], y, b[1]), PALE, turn)
        if boards:
            c = off(0.16)
            for y in (1.2, 1.52, 1.86):
                s.box('wood', (1.35, 0.17, 0.03), (c[0], y + rng.normal(0, 0.03), c[1]), PINE, turn)

    # ---------- furniture: x, z on the floor; every solid thing also stops feet ----------
    def block(s, x, z, w, d, low=1):
        s.solid.append([x, z, w, d, low])

    def find(s, label, x, z, high=0.9):
        s.search.append([label, round(x, 2), round(z, 2), high])

    def table(s, x, z, w, d, h=0.75, tint=DARK):
        s.box('wood', (w, 0.05, d), (x, h, z), tint)
        for i in (-1, 1):
            for j in (-1, 1):
                s.box('wood', (0.06, h, 0.06), (x + i * (w / 2 - 0.06), h / 2, z + j * (d / 2 - 0.06)), tint)
        s.block(x, z, w, d)

    def chair(s, x, z, turn, down=False):
        c, n = np.cos(turn), np.sin(turn)
        at = lambda u, y, v: (x + u * c + v * n, y, z - u * n + v * c)
        if down:
            s.box('wood', (0.42, 0.42, 0.04), at(0, 0.24, 0), PINE, turn)
            s.box('wood', (0.42, 0.04, 0.46), at(0, 0.05, -0.24), PINE, turn)
            for u in (-0.18, 0.18):
                s.box('wood', (0.04, 0.04, 0.44), at(u, 0.4, 0.22), PINE, turn)
            return
        s.box('wood', (0.42, 0.04, 0.42), at(0, 0.45, 0), PINE, turn)
        s.box('wood', (0.42, 0.45, 0.03), at(0, 0.72, -0.2), PINE, turn)
        for u in (-0.18, 0.18):
            for v in (-0.18, 0.18):
                s.box('wood', (0.04, 0.45, 0.04), at(u, 0.22, v), PINE, turn)
        s.block(x, z, 0.4, 0.4)

    def cabinet(s, x, z, w, d, h, turn, rows, cols, mat='wood', tint=DARK, open_one=True):
        """Drawers or doors on the front, one of them left open. The front faces +z, then turn."""
        c, n = np.cos(turn), np.sin(turn)
        at = lambda u, y, v: (x + u * c + v * n, y, z - u * n + v * c)
        s.box(mat, (w, h, d), at(0, h / 2, 0), tint, turn)
        pick = int(rng.integers(rows * cols)) if open_one else -1
        for r in range(rows):
            for k in range(cols):
                out = 0.14 if r * cols + k == pick else 0.0
                fw, fh = w / cols - 0.03, (h - 0.08) / rows - 0.03
                u, y = -w / 2 + (k + 0.5) * w / cols, 0.06 + (r + 0.5) * (h - 0.08) / rows
                bright = tuple(np.clip(np.array(tint) * 1.25, 0, 1))
                s.box(mat, (fw, fh, 0.02 + out), at(u, y, d / 2 + 0.01 + out / 2), bright, turn)
                s.box('metal', (min(0.12, fw * 0.4), 0.02, 0.025), at(u, y + (fh * 0.25 if rows > 2 else 0), d / 2 + 0.035 + out), STEEL, turn)
        a, b = (w, d) if abs(c) > 0.7 else (d, w)
        s.block(x, z, a, b, 0 if h > 1.5 else 1)

    def shelves(s, x, z, long, turn, full, goods, h=1.9, deep=0.36):
        c, n = np.cos(turn), np.sin(turn)
        at = lambda u, y, v: (x + u * c + v * n, y, z - u * n + v * c)
        s.box('wood', (long, h, 0.03), at(0, h / 2, -deep / 2), DARK, turn)
        for k in (-1, 1):
            s.box('wood', (0.04, h, deep), at(k * long / 2, h / 2, 0), DARK, turn)
        for y in np.arange(0.12, h, 0.44):
            s.box('wood', (long, 0.03, deep), at(0, y, 0), PINE, turn)
            u = -long / 2 + 0.08
            while u < long / 2 - 0.12:
                w = rng.uniform(*goods[0])
                if rng.random() < full:
                    t = rng.uniform(*goods[1])
                    s.box('gloss' if rng.random() < 0.7 else 'cloth', (w, t, deep * 0.6), at(u + w / 2, y + t / 2 + 0.02, rng.uniform(-0.03, 0.05)), rng.uniform(0.1, 0.62, 3), turn)
                u += w + 0.015
        a, b = (long, deep) if abs(c) > 0.7 else (deep, long)
        s.block(x, z, a, b, 0)

    def bed(s, x, z, turn, cover, steel=False):
        c, n = np.cos(turn), np.sin(turn)
        at = lambda u, y, v: (x + u * c + v * n, y, z - u * n + v * c)
        frame = 'metal' if steel else 'wood'
        s.box(frame, (1.0, 0.1, 2.0), at(0, 0.36, 0), STEEL if steel else DARK, turn)
        s.box(frame, (1.0, 0.55 if steel else 0.75, 0.05), at(0, 0.62, -1.0), STEEL if steel else DARK, turn)
        for u in (-0.45, 0.45):
            for v in (-0.95, 0.95):
                s.box(frame, (0.05, 0.36, 0.05), at(u, 0.18, v), STEEL if steel else DARK, turn)
        s.box('cloth', (0.94, 0.17, 1.92), at(0, 0.49, 0), PALE, turn)
        s.box('cloth', (0.98, 0.07, 1.2), at(0.03, 0.6, 0.35), cover, turn + 0.03)
        s.box('cloth', (0.6, 0.12, 0.34), at(-0.04, 0.63, -0.72), PALE, turn - 0.1)
        a, b = (1.0, 2.0) if abs(c) > 0.7 else (2.0, 1.0)
        s.block(x, z, a, b)

    def carton(s, x, z, w, y=0.0, turn=0.0):
        s.box('cloth', (w, w * 0.8, w), (x, y + w * 0.4, z), (0.5, 0.36, 0.22), turn)
        s.box('gloss', (w * 0.2, w * 0.81, w * 1.005), (x, y + w * 0.4, z), (0.66, 0.55, 0.4), turn)
        if y == 0:
            s.block(x, z, w, w)

    def lamp(s, x, z, y=2.3):
        s.box('rubber', (0.015, TALL - y, 0.015), (x, (TALL + y) / 2, z), (0.5, 0.5, 0.5))
        s.box('metal', (0.3, 0.05, 0.3), (x, y + 0.05, z), (0.35, 0.33, 0.28))
        s.box('bulb', (0.1, 0.1, 0.1), (x, y - 0.03, z))

    def litter(s, n):
        for _ in range(n):
            x, z = rng.uniform(-s.wide / 2 + 0.4, s.wide / 2 - 0.4), rng.uniform(-s.deep / 2 + 0.4, s.deep / 2 - 0.4)
            s.box('gloss', (rng.uniform(0.1, 0.24), 0.006, rng.uniform(0.12, 0.3)), (x, 0.006, z), rng.uniform(0.4, 0.8) * np.array((1, 0.96, 0.88)), rng.uniform(0, 3))


def home():
    r = Room('home', 10, 8, [-3.0, 2.2, 1.9], [3.0, 2.2, 2.1])
    r.shell((0.78, 0.66, 0.5), (0.62, 0.5, 0.4))
    r.wall('z', -1, -0.4, 4, [(1.2, 2.3)])
    r.wall('z', 1, -0.4, 4, [(1.5, 2.6)])
    r.wall('x', -0.4, -5, 5, [(-0.55, 0.55), (2.4, 3.5)])
    r.wall('z', 1.3, -4, -0.4)
    r.lamp(-3, 1.9)
    r.lamp(3, 2.1)
    # living room
    red = (0.36, 0.13, 0.11)
    r.box('cloth', (1.9, 0.42, 0.85), (-3.0, 0.23, 3.4), red)
    r.box('cloth', (1.9, 0.5, 0.22), (-3.0, 0.62, 3.74), red)
    for k in (-0.95, 0.95):
        r.box('cloth', (0.2, 0.6, 0.85), (-3.0 + k, 0.3, 3.4), red)
    for k in (-0.42, 0.42):
        r.box('cloth', (0.8, 0.14, 0.62), (-3.0 + k, 0.5, 3.3), (0.42, 0.16, 0.13))
    r.block(-3, 3.5, 2.15, 0.9)
    r.find('the sofa', -3, 2.75, 0.5)
    r.box('cloth', (2.4, 0.015, 1.7), (-3.0, 0.01, 1.7), (0.3, 0.2, 0.16))
    r.table(-3, 1.9, 0.95, 0.5, 0.4)
    r.cabinet(-3.1, -0.07, 1.5, 0.42, 0.55, 0, 1, 3)
    r.box('rubber', (0.95, 0.58, 0.06), (-3.1, 0.88, -0.1), (1.5, 1.5, 1.6))
    r.shelves(-4.75, 1.9, 1.9, np.pi / 2, 0.85, ((0.03, 0.08), (0.2, 0.33)))
    r.find('the bookshelf', -4.2, 1.9, 1.2)
    # kitchen
    r.cabinet(4.66, 2.2, 2.6, 0.55, 0.88, -np.pi / 2, 1, 4, 'gloss', (0.45, 0.52, 0.46))
    r.box('stone', (0.6, 0.04, 2.64), (4.64, 0.91, 2.2), (0.55, 0.53, 0.5))
    r.box('metal', (0.36, 0.03, 0.5), (4.66, 0.935, 2.0), STEEL)
    r.cabinet(4.78, 2.2, 2.2, 0.32, 0.62, -np.pi / 2, 1, 4, 'gloss', (0.45, 0.52, 0.46))
    r.parts_lift(-1, 1.45)
    r.find('the kitchen drawers', 4.05, 2.2)
    r.box('gloss', (0.62, 1.7, 0.64), (4.6, 0.85, 0.2), (0.8, 0.8, 0.76))
    r.box('metal', (0.03, 0.5, 0.03), (4.26, 1.1, 0.42), STEEL)
    r.box('rubber', (0.02, 0.015, 0.62), (4.285, 1.16, 0.2), (1, 1, 1))
    r.block(4.6, 0.2, 0.62, 0.64, 0)
    r.find('the fridge', 3.95, 0.25, 1.1)
    r.table(2.35, 3.2, 1.3, 0.8, tint=PINE)
    r.chair(2.35, 2.55, np.pi)
    r.chair(1.55, 2.95, 1.2, True)
    for k in range(3):
        r.box('gloss', (0.18, 0.02, 0.18), (1.95 + k * 0.38, 0.79, 3.2 + rng.uniform(-0.15, 0.15)), PALE)
    r.window(3, 4, (0, -1), True)
    r.window(-5, 0.35, (1, 0))
    # bedroom
    r.bed(-3.9, -2.9, 0, (0.2, 0.26, 0.36))
    r.cabinet(-2.95, -3.68, 0.5, 0.42, 0.55, 0, 2, 1)
    r.find('the bedside drawer', -2.8, -3.1, 0.6)
    r.cabinet(0.45, -3.65, 1.4, 0.55, 2.05, 0, 1, 2)
    r.find('the wardrobe', 0.4, -3.0, 1.2)
    r.box('cloth', (1.7, 0.015, 1.2), (-2.2, 0.01, -2.1), (0.24, 0.26, 0.3))
    r.window(-5, -2.2, (1, 0))
    r.window(-1.6, -4, (0, 1), True)
    # box room
    r.shelves(3.0, -3.75, 2.0, 0, 0.6, ((0.12, 0.3), (0.14, 0.3)))
    r.find('the shelves', 3.0, -3.2, 1.1)
    r.box('gloss', (0.62, 0.86, 0.6), (4.62, 0.43, -1.1), (0.78, 0.78, 0.76))
    r.box('rubber', (0.02, 0.4, 0.4), (4.3, 0.46, -1.1), (1.3, 1.3, 1.4))
    r.block(4.62, -1.1, 0.62, 0.6)
    for x, z, w, y in ((4.55, -2.6, 0.55, 0), (4.5, -3.2, 0.6, 0), (4.55, -2.9, 0.42, 0.46), (1.75, -1.0, 0.5, 0)):
        r.carton(x, z, w, y, rng.uniform(-0.2, 0.2))
    r.find('the boxes', 3.95, -2.7, 0.6)
    r.litter(16)
    r.spawn = [[-2.0, -1.6], [3.0, -1.9], [-2.2, 1.0], [2.2, 0.6]]
    return r


def store():
    r = Room('store', 11, 9, [-2.0, 2.35, 1.2], [3.2, 2.35, -3.4])
    r.shell((0.6, 0.66, 0.62), (0.6, 0.6, 0.58), 'tile')
    r.wall('x', -2.3, -5.5, 5.5, [(1.6, 2.7)])
    r.lamp(-2, 1.2, 2.4)
    r.lamp(3.2, -3.4, 2.4)
    tins = ((0.07, 0.2), (0.1, 0.3))
    for x in (-2.6, 0.2):
        for turn, off in ((np.pi / 2, 0.19), (-np.pi / 2, -0.19)):
            r.shelves(x + off, 0.5, 3.4, turn, 0.42, tins, 1.55)
    r.find('the tins', -1.75, 0.6, 1.0)
    r.find('the shelves', 1.05, 0.2, 1.0)
    r.shelves(-5.2, 0.4, 3.6, np.pi / 2, 0.3, tins)
    r.find('the bottom shelf', -4.6, 0.4, 0.4)
    # the till
    r.cabinet(-4.2, 3.35, 2.0, 0.6, 1.0, np.pi, 1, 3, 'wood', PINE)
    r.box('metal', (0.4, 0.2, 0.36), (-3.8, 1.1, 3.35), (0.3, 0.31, 0.33))
    r.box('gloss', (0.34, 0.16, 0.03), (-3.8, 1.27, 3.42), (0.2, 0.22, 0.2))
    r.find('under the counter', -4.2, 2.7)
    # cold cabinets, long since warm
    for z in (-1.3, 0.1, 1.5):
        r.box('metal', (0.65, 2.0, 1.32), (5.12, 1.0, z), (0.5, 0.52, 0.53))
        r.box('glass', (0.02, 1.6, 1.16), (4.785, 1.1, z))
        r.box('metal', (0.04, 0.7, 0.03), (4.76, 1.1, z + 0.5), STEEL)
        r.block(5.12, z, 0.65, 1.32, 0)
    r.find('the cold cabinet', 4.4, 0.1, 1.2)
    r.window(3.2, 4.5, (0, -1), True)
    r.window(-2.0, 4.5, (0, -1), True)
    r.box('cloth', (0.5, 0.6, 0.4), (3.6, 0.3, 3.9), (0.24, 0.25, 0.2), 0.3)
    r.find('a backpack', 3.5, 3.3, 0.4)
    # the storeroom
    r.shelves(-3.6, -4.25, 3.2, 0, 0.55, ((0.15, 0.34), (0.16, 0.32)), 2.1, 0.42)
    r.find('the stockroom shelves', -3.6, -3.6, 1.1)
    for x, z, w, y in ((4.7, -3.9, 0.7, 0), (4.8, -3.15, 0.6, 0), (4.72, -3.6, 0.5, 0.56), (0.2, -4.0, 0.65, 0), (0.85, -4.1, 0.5, 0), (0.45, -4.05, 0.45, 0.52)):
        r.carton(x, z, w, y, rng.uniform(-0.25, 0.25))
    r.find('the crates', 4.0, -3.5, 0.6)
    r.box('metal', (0.6, 0.7, 0.55), (2.6, 0.35, -4.15), (0.22, 0.24, 0.24))
    r.box('metal', (0.1, 0.1, 0.05), (2.5, 0.42, -3.86), STEEL)
    r.block(2.6, -4.15, 0.6, 0.55)
    r.find('the safe', 2.6, -3.5, 0.4)
    r.litter(26)
    r.spawn = [[-1.2, -1.6], [-4.2, -3.2], [2.9, 1.6], [3.4, -1.7]]
    return r


def ward():
    r = Room('ward', 9, 12, [0, 2.35, 2.4], [0, 2.35, -4.4])
    r.shell((0.62, 0.72, 0.68), (0.74, 0.76, 0.72), 'tile')
    r.wall('x', -2.6, -4.5, 4.5, [(-0.6, 0.6)])
    r.lamp(0, 2.4, 2.4)
    r.lamp(0, -4.4, 2.4)
    sheet = (0.5, 0.62, 0.6)
    for x, turn in ((-3.35, np.pi / 2), (3.35, -np.pi / 2)):
        for z in (-1.5, 0.9, 3.3):
            r.bed(x, z, turn, sheet, True)
            inner = x - np.sign(x) * 1.0
            # half-drawn curtains between the beds
            if z < 3:
                for k in range(7):
                    r.box('cloth', (0.24, 1.75, 0.05), (x + (k - 3) * 0.24 - np.sign(x) * 0.1, 1.15, z + 1.2 + 0.05 * (-1) ** k), (0.42, 0.55, 0.5), 0.5 * (-1) ** k)
                r.box('metal', (1.9, 0.025, 0.025), (x, 2.05, z + 1.2), STEEL)
                r.solid.append([x, z + 1.2, 1.75, 0.12, 0])
            r.cabinet(np.sign(x) * 4.25, z - 0.78, 0.36, 0.36, 0.6, -np.sign(x) * np.pi / 2, 2, 1, 'metal', (0.66, 0.68, 0.66))
            r.box('metal', (0.02, 1.7, 0.02), (np.sign(x) * 4.2, 0.85, z + 0.65), STEEL)
            r.box('glass', (0.1, 0.16, 0.04), (np.sign(x) * 4.2, 1.6, z + 0.65))
    r.find('a bedside locker', -2.6, 0.2, 0.6)
    r.find('under the pillow', 2.1, 0.9, 0.6)
    r.find('a bedside locker', 2.6, 2.6, 0.6)
    # a trolley left in the aisle
    r.box('metal', (0.5, 0.03, 0.8), (0.9, 0.85, -0.6), STEEL, 0.4)
    r.box('metal', (0.5, 0.03, 0.8), (0.9, 0.35, -0.6), STEEL, 0.4)
    for u in (-0.22, 0.22):
        for v in (-0.36, 0.36):
            r.box('metal', (0.025, 0.85, 0.025), (0.9 + u * 0.92 + v * 0.39, 0.42, -0.6 - u * 0.39 + v * 0.92), STEEL)
    r.block(0.9, -0.6, 0.6, 0.8)
    r.find('the trolley', 0.35, -0.1)
    # the office behind
    r.table(-2.4, -4.9, 1.7, 0.8, tint=PINE)
    r.chair(-2.4, -5.45, 0)
    r.find('the desk', -2.4, -4.2)
    r.cabinet(3.4, -5.65, 1.7, 0.45, 1.95, 0, 2, 3, 'gloss', (0.75, 0.78, 0.76))
    r.box('gloss', (0.34, 0.1, 0.02), (3.4, 1.55, -5.4), (0.66, 0.07, 0.05))
    r.box('gloss', (0.1, 0.34, 0.02), (3.4, 1.55, -5.4), (0.66, 0.07, 0.05))
    r.find('the medicine cabinet', 3.4, -5.0, 1.3)
    r.cabinet(-4.2, -3.6, 1.4, 0.45, 1.4, np.pi / 2, 4, 1, 'metal', (0.4, 0.43, 0.42))
    r.find('the files', -3.6, -3.6)
    r.window(2.2, 6, (0, -1), True)
    r.window(-2.2, 6, (0, -1))
    r.litter(22)
    r.spawn = [[1.8, -4.0], [0.0, -3.4], [-1.2, 1.6], [1.4, 1.9]]
    return r


def lab():
    """The science lab Mira and her class are locked in. Nobody walks here: the camera does."""
    r = Room('lab', 10, 9, [-1.6, 2.35, 0.6], [2.6, 2.35, -2.6])
    r.shell((0.66, 0.7, 0.6), (0.7, 0.68, 0.62), 'tile')
    r.lamp(-1.6, 0.6, 2.4)
    r.lamp(2.6, -2.6, 2.4)
    # the board, with thirteen names on it and a line through none of them
    r.box('wood', (3.7, 1.5, 0.05), (0, 1.55, -4.4), PINE)
    r.box('rubber', (3.5, 1.32, 0.05), (0, 1.55, -4.37), (0.62, 0.86, 0.72))
    for k in range(13):
        x, y = -1.5 + (k % 5) * 0.68, 2.02 - (k // 5) * 0.34
        for j in range(3):
            r.box('gloss', (rng.uniform(0.08, 0.16), 0.022, 0.01), (x + j * 0.15, y + rng.normal(0, 0.012), -4.34), (0.95, 0.95, 0.9), 0, 0)
    r.box('wood', (3.7, 0.05, 0.12), (0, 0.85, -4.34), PINE)
    # benches: dark tops, taps, stools, and what a class leaves on them
    for x, z in ((-2.7, -1.7), (2.2, -1.2), (-3.0, 1.7), (2.5, 1.9)):
        r.box('wood', (2.1, 0.8, 0.8), (x, 0.42, z), PINE)
        r.box('stone', (2.2, 0.06, 0.92), (x, 0.86, z), (0.2, 0.21, 0.22))
        r.block(x, z, 2.2, 0.92)
        r.box('metal', (0.03, 0.34, 0.03), (x + 0.7, 1.05, z), STEEL)
        r.box('metal', (0.03, 0.03, 0.2), (x + 0.7, 1.21, z + 0.09), STEEL)
        for _ in range(4):
            h = rng.uniform(0.1, 0.24)
            r.box('glass', (0.07, h, 0.07), (x + rng.uniform(-0.9, 0.5), 0.89 + h / 2, z + rng.uniform(-0.3, 0.3)), (1, 1, 1), rng.uniform(0, 1))
        for _ in range(3):
            r.box('gloss', (0.21, 0.02, 0.29), (x + rng.uniform(-0.8, 0.5), 0.9, z + rng.uniform(-0.2, 0.2)), rng.uniform(0.2, 0.8, 3), rng.uniform(-1, 1))
        for k in (-0.6, 0.35):
            r.box('wood', (0.32, 0.04, 0.32), (x + k, 0.6, z + 0.78), DARK, rng.uniform(0, 1))
            r.box('metal', (0.05, 0.58, 0.05), (x + k, 0.3, z + 0.78), STEEL)
    # shelves of bottles, a skeleton of a chart, blankets on the floor
    r.shelves(-4.72, -0.4, 3.4, np.pi / 2, 0.75, ((0.06, 0.14), (0.12, 0.3)), 2.1, 0.36)
    r.find('the bottles', -4.1, -0.4, 1.1)
    r.cabinet(4.7, -2.4, 1.8, 0.42, 1.95, -np.pi / 2, 2, 2, 'gloss', (0.66, 0.68, 0.62))
    r.find('the chemical cupboard', 4.0, -2.4, 1.1)
    for x, col in ((-3.2, (0.62, 0.3, 0.24)), (3.1, (0.3, 0.42, 0.52))):
        r.box('gloss', (0.9, 1.2, 0.015), (x, 1.6, -4.41), (0.8, 0.78, 0.7))
        for k in range(12):
            r.box('gloss', (0.15, 0.13, 0.012), (x - 0.3 + (k % 4) * 0.2, 1.98 - (k // 4) * 0.2, -4.395), np.array(col) * rng.uniform(0.7, 1.3))
    for x, z, t, col in ((-0.7, 3.4, 0.2, (0.42, 0.2, 0.18)), (0.35, 3.0, -0.4, (0.24, 0.3, 0.42)), (0.1, 1.4, 1.2, (0.36, 0.4, 0.26))):
        r.box('cloth', (0.75, 0.05, 1.7), (x, 0.03, z), col, t)
        r.box('cloth', (0.4, 0.12, 0.26), (x + 0.1, 0.09, z - 0.65), PALE, t)
    r.window(-5, 2.9, (1, 0), True)
    r.window(5, 0.6, (-1, 0), True)
    r.window(5, 2.8, (-1, 0))
    r.litter(20)
    r.spawn = [[-0.4, -2.8], [0.3, 0.4], [4.0, 0.4], [-4.0, 3.6]]
    return r


def parts_lift(self, count, up):
    """Moves the last cabinet up the wall, and lets feet pass under it."""
    for mat, items in self.parts.items():
        self.parts[mat] = [((p + [0, up, 0]) if k in self.fresh.get(mat, ()) else p, u, f, t) for k, (p, u, f, t) in enumerate(items)]
    self.solid.pop()


Room.parts_lift = parts_lift
# remember which pieces the last cabinet was made of
plain = Room.cabinet


def cabinet(self, *a, **k):
    before = {m: len(v) for m, v in self.parts.items()}
    plain(self, *a, **k)
    self.fresh = {m: set(range(before.get(m, 0), len(v))) for m, v in self.parts.items()}


Room.cabinet = cabinet


def write(room):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.samples = 40
    s.world = bpy.data.worlds.new('w')
    s.world.light_settings.distance = 1.1
    s.render.bake.target = 'VERTEX_COLORS'
    made = {}
    for mat, items in room.parts.items():
        count, F = 0, []
        for p, _, f, _ in items:
            F.append(f + count)
            count += len(p)
        P, U, T, F = np.concatenate([i[0] for i in items]), np.concatenate([i[1] for i in items]), np.concatenate([i[3] for i in items]), np.concatenate(F)
        m = bpy.data.meshes.new(mat)
        m.from_pydata(np.stack([P[:, 0], -P[:, 2], P[:, 1]], 1).tolist(), [], F.tolist())
        m.color_attributes.active_color = m.color_attributes.new('ao', 'FLOAT_COLOR', 'POINT')
        m.materials.append(bpy.data.materials.new(mat))
        o = bpy.data.objects.new(mat, m)
        s.collection.objects.link(o)
        made[mat] = (o, P, U, F, T)
    index, blob = [], b''
    for mat, (o, P, U, F, T) in made.items():
        shade = np.ones(len(P))
        if mat != 'bulb':
            bpy.ops.object.select_all(action='DESELECT')
            o.select_set(True)
            bpy.context.view_layer.objects.active = o
            bpy.ops.object.bake(type='AO')
            a = np.empty(len(P) * 4)
            o.data.color_attributes['ao'].data.foreach_get('color', a)
            shade = np.clip(a.reshape(-1, 4)[:, 0], 0, 1) ** 1.2 * 0.88 + 0.12
        n = np.empty(len(P) * 3)
        o.data.vertex_normals.foreach_get('vector', n)
        n = n.reshape(-1, 3)
        n = np.stack([n[:, 0], n[:, 2], -n[:, 1]], 1)
        big = len(P) > 65535
        start = len(blob)
        for a in (P.astype('<f4'), U.astype('<f4'), (n * 127).round().astype('i1'), (np.clip(T * shade[:, None], 0, 1) * 255).round().astype('u1'), F.astype('<u4' if big else '<u2')):
            blob += a.tobytes()
            blob += b'\0' * (-len(blob) % 4)
        index.append({'m': mat, 'v': len(P), 't': len(F), 'at': start, 'big': big})
    head = json.dumps(index).encode()
    head += b' ' * (-len(head) % 4)
    open(MODELS + f'room-{room.name}.bin', 'wb').write(struct.pack('<I', len(head)) + head + blob)
    print(room.name, sum(i['t'] for i in index), 'triangles', len(blob), 'bytes')


if __name__ == '__main__':
    rooms = {}
    for make in (home, store, ward, lab):
        r = make()
        write(r)
        tidy = lambda rows: [[round(float(v), 2) if not isinstance(v, str) else v for v in row] for row in rows]
        rooms[r.name] = {'wide': r.wide, 'deep': r.deep, 'lamps': r.lamps, 'solid': tidy(r.solid), 'search': r.search, 'spawn': r.spawn}
    lines = ',\n'.join(f'  {name}: {json.dumps(v)}' for name, v in rooms.items())
    open(ROOT + 'pi-web/public/js/rooms.js', 'w').write(
        '// Written by art/rooms.py: what stops you in each room (x, z, width, depth, low), what can be searched and where something may stand.\n'
        f'export const ROOMS = {{\n{lines},\n}};\n'
    )
