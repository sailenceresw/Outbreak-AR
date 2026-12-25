# The street outside the door and the town round it, modelled here: houses, wreck, poles, trees, porch. Shadowing in the corners is baked.
import sys
from paths import OUT, ROOT
import bpy
import cv2
import numpy as np
import json
from human import fbm, noise, ease
from pack import D

rng = np.random.default_rng(7)
O = OUT
M = {}  # material: list of (points, uvs, faces, tint)


def put(mat, p, uv, f, tint=(1, 1, 1), smooth=False):
    M.setdefault(mat, []).append((np.array(p, float), np.array(uv, float), np.array(f, int), np.array(tint, float), smooth))


def turn(p, yaw=0, pitch=0, roll=0):
    p = np.array(p, float)
    c, s = np.cos(roll), np.sin(roll)
    p = p @ np.array([[c, s, 0], [-s, c, 0], [0, 0, 1]])
    c, s = np.cos(pitch), np.sin(pitch)
    p = p @ np.array([[1, 0, 0], [0, c, s], [0, -s, c]])
    c, s = np.cos(yaw), np.sin(yaw)
    return p @ np.array([[c, 0, -s], [0, 1, 0], [s, 0, c]])


class At:  # a place to build in: origin and heading
    def __init__(s, x=0, y=0, z=0, yaw=0):
        s.o = np.array([x, y, z], float)
        s.yaw = yaw

    def __call__(s, p):
        return turn(p, s.yaw) + s.o


W = At()


def box(mat, size, at, where=W, rot=(0, 0, 0), tint=(1, 1, 1), scale=1.0, grain=0, skip=''):
    w, h, d = np.array(size) / 2
    p, uv, f = [], [], []
    off = rng.random(2) * 3
    for name, n, u, v, a, b, c in (
        ('x', (1, 0, 0), (0, 0, -1), (0, 1, 0), w, d, h),
        ('X', (-1, 0, 0), (0, 0, 1), (0, 1, 0), w, d, h),
        ('y', (0, 1, 0), (1, 0, 0), (0, 0, -1), h, w, d),
        ('Y', (0, -1, 0), (1, 0, 0), (0, 0, 1), h, w, d),
        ('z', (0, 0, 1), (1, 0, 0), (0, 1, 0), d, w, h),
        ('Z', (0, 0, -1), (-1, 0, 0), (0, 1, 0), d, w, h),
    ):
        if name in skip:
            continue
        n, u, v = map(np.array, (n, u, v))
        i = len(p)
        nu, nv = max(1, int(np.ceil(b * 2 / 1.3))), max(1, int(np.ceil(c * 2 / 1.3)))
        for y in range(nv + 1):
            for x in range(nu + 1):
                s, t = x / nu * 2 - 1, y / nv * 2 - 1
                p.append(n * a + u * b * s + v * c * t)
                q = [(s + 1) * b * scale, (t + 1) * c * scale]
                uv.append((q[::-1] if (grain and c > b) else q) + off)
        for y in range(nv):
            for x in range(nu):
                k = i + y * (nu + 1) + x
                f += [[k, k + 1, k + nu + 2], [k, k + nu + 2, k + nu + 1]]
    put(mat, where(turn(p, *rot) + np.array(at, float)), uv, f, np.array(tint) * rng.uniform(0.88, 1.08))


def quad(mat, a, b, c, d, uv=((0, 0), (1, 0), (1, 1), (0, 1)), where=W, tint=(1, 1, 1)):
    put(mat, where([a, b, c, d]), uv, [[0, 1, 2], [0, 2, 3]], tint)


def tube(mat, a, b, r0, r1=None, sides=8, where=W, tint=(1, 1, 1), scale=1.0):
    a, b = np.array(a, float), np.array(b, float)
    r1 = r0 if r1 is None else r1
    d = b - a
    L = np.linalg.norm(d)
    d /= L
    u = np.cross(d, [0, 0, 1] if abs(d[2]) < 0.9 else [1, 0, 0])
    u /= np.linalg.norm(u)
    v = np.cross(d, u)
    p, uv, f = [], [], []
    for e, (c, r) in enumerate(((a, r0), (b, r1))):
        for s in range(sides + 1):
            t = s / sides * 2 * np.pi
            p.append(c + (u * np.cos(t) + v * np.sin(t)) * r)
            uv.append((s / sides * max(0.25, r * 6), e * L * scale))
    for s in range(sides):
        f += [[s, s + sides + 1, s + 1], [s + 1, s + sides + 1, s + sides + 2]]
    put(mat, where(p), uv, f, tint, True)


# ---------- one house ----------
def window(H, x, y, z, w, h, kind, trim):
    t = trim
    quad(
        {'dark': 'glass', 'lit': 'lit', 'dim': 'dim'}.get(kind, 'glass'),
        (x - w / 2, y - h / 2, z - 0.05),
        (x + w / 2, y - h / 2, z - 0.05),
        (x + w / 2, y + h / 2, z - 0.05),
        (x - w / 2, y + h / 2, z - 0.05),
        where=H,
    )
    for sx in (-1, 1):
        box('paint', (0.1, h + 0.2, 0.09), (x + sx * (w / 2 + 0.05), y, z + 0.02), H, tint=t, grain=1)
    box('paint', (w + 0.28, 0.13, 0.12), (x, y + h / 2 + 0.09, z + 0.03), H, tint=t)
    box('paint', (w + 0.34, 0.07, 0.2), (x, y - h / 2 - 0.06, z + 0.07), H, tint=t)
    box('paint', (0.05, h, 0.05), (x, y, z), H, tint=t, grain=1)
    box('paint', (w, 0.06, 0.05), (x, y + 0.02, z), H, tint=t)
    if kind == 'boards':
        for k in range(3):
            box(
                'wood',
                (w + 0.5, 0.19, 0.035),
                (x + rng.uniform(-0.06, 0.06), y - h * 0.34 + k * h * 0.33, z + 0.11),
                H,
                rot=(0, 0, rng.uniform(-0.14, 0.14)),
                tint=(0.8, 0.75, 0.7),
            )


def house(x, z, yaw, w, h, d, wall, tint, trim, roofs, kinds, porch=True, chimney=True):
    H = At(x, 0, z, yaw)
    f = d / 2
    two = h > 4
    box('stone', (w + 0.1, 0.5, d + 0.1), (0, 0.25, 0), H, tint=(0.7, 0.7, 0.7))
    box(wall, (w, h - 0.4, d), (0, h / 2 + 0.2, 0), H, tint=tint, skip='yY')
    for sx in (-1, 1):
        for sz in (-1, 1):
            box('paint', (0.16, h - 0.3, 0.16), (sx * w / 2, h / 2 + 0.2, sz * f), H, tint=trim, grain=1)
    # gable facing the street
    rise = w * 0.36
    over = 0.45
    top = h + rise
    p = [(-w / 2, h, f), (w / 2, h, f), (0, top, f)]
    put(wall, H(p), [(0, h), (w, h), (w / 2, top)], [[0, 1, 2]], tint)
    e = f + over
    sl = np.hypot(w / 2 + over, rise * (1 + over / (w / 2)))
    drop = rise * over / (w / 2)
    for sx in (-1, 1):
        a, b, c, g = (sx * (w / 2 + over), h - drop, e), (sx * (w / 2 + over), h - drop, -e), (0, top + 0.02, -e), (0, top + 0.02, e)
        n = 5
        pts, uv, fc = [], [], []
        for i in range(n + 1):
            for j in range(5):
                u, v = j / 4, i / n
                pts.append(
                    np.array(a) * (1 - u) * (1 - v)
                    + np.array(b) * u * (1 - v)
                    + np.array(c) * u * v
                    + np.array(g) * (1 - u) * v
                    + [0, 0.05 * np.sin(v * 3.1) * rng.uniform(-0.4, 0.2), 0]
                )
                uv.append((u * 2 * e, v * sl))
        for i in range(n):
            for j in range(4):
                k = i * 5 + j
                q = [[k, k + 1, k + 6], [k, k + 6, k + 5]]
                fc += q if sx > 0 else [t[::-1] for t in q]
        put('roof', H(pts), uv, fc, roofs)
        L = np.hypot(w / 2 + over, rise + drop)
        ang = np.arctan2(rise + drop, w / 2 + over)
        box('paint', (L, 0.2, 0.06), (sx * (w / 2 + over) / 2, (top + h - drop) / 2 - 0.06, e), H, rot=(0, 0, -sx * ang), tint=trim)
        tube(
            'metal',
            H.__call__([(sx * (w / 2 + over + 0.04), h - drop - 0.02, e)])[0],
            H.__call__([(sx * (w / 2 + over + 0.04), h - drop - 0.02, -e)])[0],
            0.06,
            tint=(0.5, 0.5, 0.5),
        )
        tube('metal', (sx * (w / 2 + 0.1), 0.1, f + 0.06), (sx * (w / 2 + 0.1), h - drop, f + 0.06), 0.04, where=H, tint=(0.5, 0.5, 0.5))
    if chimney:
        box('brick', (0.65, 1.7, 0.6), (w * 0.22, top - 0.15, -0.5), H, tint=(0.75, 0.7, 0.7))
        box('stone', (0.8, 0.12, 0.75), (w * 0.22, top + 0.72, -0.5), H)
    dx = rng.choice([-1, 1]) * w * 0.2
    quad('door', (dx - 0.5, 0.5, f + 0.03), (dx + 0.5, 0.5, f + 0.03), (dx + 0.5, 2.6, f + 0.03), (dx - 0.5, 2.6, f + 0.03), where=H, tint=rng.uniform(0.6, 1, 3))
    for sx in (-1, 1):
        box('paint', (0.12, 2.25, 0.1), (dx + sx * 0.56, 1.6, f + 0.03), H, tint=trim, grain=1)
    box('paint', (1.3, 0.15, 0.12), (dx, 2.7, f + 0.03), H, tint=trim)
    box('stone', (1.7, 0.25, 1.1), (dx, 0.37, f + 0.5), H, tint=(0.7, 0.7, 0.7))
    box('stone', (1.7, 0.2, 0.4), (dx, 0.12, f + 1.2), H, tint=(0.7, 0.7, 0.7))
    if porch:
        for sx in (-1, 1):
            box('paint', (0.11, 2.4, 0.11), (dx + sx * 0.95, 1.6, f + 1.05), H, tint=trim, grain=1)
        box('roof', (2.4, 0.09, 1.5), (dx, 2.95, f + 0.65), H, rot=(0, 0.2, 0), tint=roofs)
    spots = [(-dx * 1.35, 1.75, 1.35, 1.35)] + ([(-w * 0.25, h - 1.15, 1.0, 1.25), (w * 0.25, h - 1.15, 1.0, 1.25)] if two else []) + [(0, h + rise * 0.36, 0.6, 0.6)]
    for (wx, wy, ww, wh), k in zip(spots, kinds):
        window(H, wx, wy, f + 0.02, ww, wh, k, trim)


house(-15.5, -17.5, 0.62, 6.6, 5.2, 7, 'siding', (0.62, 0.68, 0.7), (0.85, 0.84, 0.8), (0.6, 0.62, 0.68), ['boards', 'dark', 'dim', 'dark'])
house(-7.6, -22.5, 0.22, 6.2, 3.4, 6.5, 'brick', (0.9, 0.85, 0.8), (0.7, 0.66, 0.58), (0.62, 0.5, 0.45), ['lit', 'dark'])
house(0.6, -23.5, -0.03, 7, 5.4, 7, 'siding', (0.8, 0.74, 0.6), (0.9, 0.88, 0.82), (0.5, 0.5, 0.55), ['dark', 'lit', 'boards', 'dark'])
house(9.4, -22, -0.3, 6.2, 5.2, 6.5, 'siding', (0.5, 0.4, 0.37), (0.8, 0.76, 0.7), (0.55, 0.55, 0.6), ['boards', 'dark', 'dim', 'dim'])
house(16.8, -16.8, -0.7, 6.4, 3.4, 7, 'brick', (0.72, 0.7, 0.72), (0.8, 0.78, 0.74), (0.5, 0.55, 0.55), ['dim', 'dark'], chimney=False)


# ---------- ground ----------
def sheet(mat, x0, x1, z0, z1, y, scale, n=2.2, bumps=0, tint=(1, 1, 1)):
    nx, nz = int((x1 - x0) / n) + 1, int((z1 - z0) / n) + 1
    X, Z = np.meshgrid(np.linspace(x0, x1, nx + 1), np.linspace(z0, z1, nz + 1))
    Y = y + (fbm(np.stack([X, X * 0, Z], -1), 0.5, 4) - 0.5) * bumps
    p = np.stack([X, Y, Z], -1).reshape(-1, 3)
    f = []
    for i in range(nz):
        for j in range(nx):
            k = i * (nx + 1) + j
            f += [[k, k + nx + 1, k + nx + 2], [k, k + nx + 2, k + 1]]
    put(mat, p, p[:, [0, 2]] * scale, f, tint)


sheet('asphalt', -40, 40, -14.5, -7.5, 0, 0.28)
sheet('grass', -40, 40, -44, -16.2, 0.1, 0.3, 3, 0.22)
sheet('grass', -40, 40, -5.9, 12, 0.06, 0.3, 1.5, 0.1)
sheet('stone', -40, 40, -7.5, -5.9, 0.12, 0.5)
sheet('stone', -40, 40, -16.2, -14.5, 0.12, 0.5)
for z in (-7.5, -14.5):
    box('stone', (80, 0.16, 0.16), (0, 0.06, z), tint=(0.85, 0.85, 0.85), scale=0.6)
sheet('grass', -60, 60, -60, 20, -0.06, 0.3, 9)
sheet('stone', -0.8, 0.8, -5.95, -1.7, 0.11, 0.6, 1, 0, (0.8, 0.8, 0.8))
for x in np.arange(-38, 39, 4.4):
    quad('line', (x, 0.012, -10.93), (x + 2.1, 0.012, -10.93), (x + 2.1, 0.012, -11.07), (x, 0.012, -11.07))


# ---------- street things ----------
def pole(x, z, lamp):
    tube('wood', (x, 0, z), (x + 0.05, 7.6, z), 0.14, 0.1, 9, tint=(0.6, 0.55, 0.5))
    box('wood', (2.0, 0.12, 0.12), (x, 7.0, z), tint=(0.6, 0.55, 0.5))
    [tube('metal', (x + k, 7.05, z), (x + k, 7.25, z), 0.035, 0.05, 6, tint=(0.3, 0.4, 0.4)) for k in (-0.85, -0.3, 0.3, 0.85)]
    if lamp:
        tube('metal', (x, 5.2, z), (x + 1.3, 5.75, z + 0.9), 0.035, tint=(0.45, 0.45, 0.45))
        box('metal', (0.26, 0.1, 0.55), (x + 1.42, 5.75, z + 1.05), rot=(0.6, 0, 0), tint=(0.5, 0.5, 0.5))
        box('bulb', (0.18, 0.03, 0.4), (x + 1.42, 5.69, z + 1.05), rot=(0.6, 0, 0))


P = [(-22, -15.4), (-5.2, -15.4), (12.5, -15.4), (30, -15.4)]
for i, (x, z) in enumerate(P):
    pole(x, z, i in (1, 2))
for (x0, z0), (x1, z1) in zip(P, P[1:]):
    for k in (-0.85, -0.3, 0.3, 0.85):
        pts = [(x0 + k + (x1 - x0) * t, 7.25 - 4 * 0.75 * t * (1 - t), z0) for t in np.linspace(0, 1, 11)]
        [tube('metal', a, b, 0.012, sides=3, tint=(0.1, 0.1, 0.1)) for a, b in zip(pts, pts[1:])]


def picket(x0, z0, x1, z1, gap=()):
    L = np.hypot(x1 - x0, z1 - z0)
    yaw = -np.arctan2(z1 - z0, x1 - x0)
    F = At(x0, 0, z0, yaw)
    for y in (0.32, 0.78):
        box('paint', (L, 0.08, 0.035), (L / 2, y, -0.03), F, tint=(0.7, 0.69, 0.65))
    for i, s in enumerate(np.arange(0.07, L, 0.155)):
        if rng.random() < 0.09:
            continue
        h = rng.uniform(0.95, 1.02)
        q = turn([(-0.045, 0, 0), (0.045, 0, 0), (0.045, h, 0), (0, h + 0.08, 0), (-0.045, h, 0)], 0, 0, rng.normal(0, 0.035) + (rng.random() < 0.06) * 0.4)
        put(
            'paint',
            F(q + [s, 0.05, 0]),
            np.c_[q[:, 1], q[:, 0]] + rng.random(2),
            [[0, 1, 2], [0, 2, 4], [4, 2, 3]],
            np.array([0.78, 0.77, 0.72]) * rng.uniform(0.75, 1.05),
        )


picket(-19, -5.75, -11.5, -5.75)
picket(11.5, -5.75, 19, -5.75)
picket(-24, -16.4, -11, -16.4)
picket(3.4, -16.4, 7.5, -16.4)


def tree(x, z, s, seed):
    r = np.random.default_rng(seed)

    def grow(a, d, L, rad, depth):
        n = 3 if depth > 1 else 2
        p = np.array(a, float)
        for i in range(n):
            q = p + d * L / n
            tube('bark', p, q, rad * (1 - 0.3 * i / n), rad * (1 - 0.3 * (i + 1) / n), 7 if rad > 0.05 else 4 if rad > 0.015 else 3, scale=0.8)
            p = q
            d = d + r.normal(0, 0.17, 3)
            d /= np.linalg.norm(d)
        if depth:
            for _ in range(3 if depth > 1 else 2):
                e = d + r.normal(0, 0.62, 3) + [0, 0.1, 0]
                e /= np.linalg.norm(e)
                grow(p, e, L * r.uniform(0.6, 0.82), rad * r.uniform(0.5, 0.68), depth - 1)

    grow((x, 0, z), np.array([0, 1.0, 0]), 1.9 * s, 0.19 * s, 4)


tree(-9.4, -8.6 + 3.6, 1.05, 3)
tree(6.8, -17.6, 1.25, 9)
tree(11.8, -4.4, 1.0, 21)
tree(-3.9, -19.2, 1.2, 14)


def bin_(x, z, yaw, tint, down=False):
    B = At(x, 0.1, z, yaw)
    p = []
    r = (0, 1.5, 0) if down else (0, 0, 0)
    y = 0.3 if down else 0.5
    box('metal', (0.55, 0.95, 0.6), (0, y, 0), B, rot=r, tint=tint)
    box('metal', (0.6, 0.07, 0.7), (0, y + 0.5, 0.02) if not down else (0, 0.35, 0.55), B, rot=(0, 1.2, 0) if down else (0, -0.12, 0), tint=np.array(tint) * 0.8)


bin_(-2.9, -6.6, 0.2, (0.18, 0.28, 0.2))
bin_(-3.9, -7.0, 1.1, (0.2, 0.22, 0.3), True)
bin_(5.2, -6.6, -0.3, (0.18, 0.28, 0.2))
box('metal', (0.24, 0.24, 0.45), (1.35, 1.15, -5.55), tint=(0.5, 0.12, 0.1))
box('wood', (0.09, 1.1, 0.09), (1.35, 0.55, -5.55))
for i in range(60):
    x, z = rng.uniform(-14, 14), rng.uniform(-14, -6)
    s = rng.uniform(0.04, 0.16)
    box(
        rng.choice(['stone', 'wood', 'metal']),
        (s * rng.uniform(1, 4), s * 0.3, s),
        (x, 0.03, z),
        rot=(rng.uniform(0, 6), 0, rng.uniform(-0.2, 0.2)),
        tint=(0.6, 0.55, 0.5),
    )
# barricade
for s in (-1, 1):
    box('wood', (0.1, 1.25, 0.1), (-7.6 + s * 0.95, 0.55, -9.6), rot=(0.35, 0.25, 0), tint=(0.8, 0.8, 0.8))
    box('wood', (0.1, 1.25, 0.1), (-7.6 + s * 0.95, 0.55, -9.6), rot=(0.35, -0.25, 0), tint=(0.8, 0.8, 0.8))
for y in (0.55, 0.98):
    box('tape', (2.7, 0.24, 0.04), (-7.6, y, -9.55), rot=(0.35, 0, 0.02), scale=0.5)


# ---------- the wreck ----------
def car(x, z, yaw, tint):
    C = At(x, 0.0, z, yaw)
    st = [
        (-2.12, 0.42, 0.62, 0.72),
        (-2.02, 0.36, 0.74, 0.8),
        (-1.55, 0.3, 0.9, 0.86),
        (-1.3, 0.3, 0.96, 0.87),
        (-0.55, 0.3, 1.43, 0.88),
        (0.35, 0.3, 1.47, 0.88),
        (1.05, 0.3, 1.0, 0.88),
        (1.35, 0.3, 0.95, 0.87),
        (1.85, 0.32, 0.82, 0.83),
        (2.1, 0.42, 0.66, 0.74),
    ]
    ring = []
    for s, (l, lo, top, hw) in enumerate(st):
        belt = min(top, 0.93 - 0.05 * (l > 1))
        glass = top > 1.05
        rw = hw * (0.76 if glass else 0.93)
        ring.append(
            [
                (l, lo, hw * 0.9),
                (l, 0.52, hw),
                (l, belt - 0.06, hw * 0.985),
                (l, belt, hw * 0.95),
                (l, (belt + top) / 2 if glass else top - 0.005, (hw * 0.95 + rw) / 2),
                (l, top - (0.05 if glass else 0.0), rw),
                (l, top, rw * 0.75),
                (l, top + 0.015, 0),
            ]
        )
    R = np.array(ring)
    R[..., 0] *= -1
    for side in (1, -1):
        for s in range(len(st) - 1):
            for k in range(7):
                q = np.array([R[s, k], R[s + 1, k], R[s + 1, k + 1], R[s, k + 1]])
                q[:, 2] *= side
                l = -(q[:, 0].mean())
                glassy = (k in (3, 4) and -0.95 < l < 0.75) or (k in (6, 5) and (-1.3 < l < -0.5 or 0.3 < l < 1.05))
                f = [[0, 1, 2], [0, 2, 3]] if side > 0 else [[2, 1, 0], [3, 2, 0]]
                put('glass' if glassy else 'car', C(q), np.c_[q[:, 0], q[:, 1] + q[:, 2]] * 0.5, f, tint, not glassy)
    for l in (-1.32, 1.32):
        for sd in (-1, 1):
            c = np.array([-l, 0.33, sd * 0.8])
            flat = l > 0 and sd > 0
            c[1] -= flat * 0.06
            tube('rubber', c - [0, 0, 0.1], c + [0, 0, 0.1], 0.33, sides=18, where=C)
            a = np.linspace(0, 2 * np.pi, 19)[:-1]
            face = c + np.stack([np.cos(a) * 0.33, np.sin(a) * 0.33, np.full(18, sd * 0.1)], 1)
            put(
                'rubber',
                C(np.r_[face, [c + [0, 0, sd * 0.1]]]),
                np.r_[np.stack([np.cos(a), np.sin(a)], 1) * 0.3, [[0, 0]]],
                [[i, (i + 1) % 18, 18] if sd > 0 else [(i + 1) % 18, i, 18] for i in range(18)],
            )
            hub = c + np.stack([np.cos(a) * 0.19, np.sin(a) * 0.19, np.full(18, sd * 0.115)], 1)
            put(
                'metal',
                C(np.r_[hub, [c + [0, 0, sd * 0.09]]]),
                np.r_[np.stack([np.cos(a), np.sin(a)], 1) * 0.2, [[0, 0]]],
                [[i, (i + 1) % 18, 18] if sd > 0 else [(i + 1) % 18, i, 18] for i in range(18)],
                (0.5, 0.5, 0.5),
            )
            arch = [(-l + np.cos(t) * 0.4, 0.33 + np.sin(t) * 0.4, sd * 0.885) for t in np.linspace(0, np.pi, 9)]
            [tube('rubber', p, q, 0.035, sides=5, where=C) for p, q in zip(arch, arch[1:])]
    for sd in (-1, 1):
        box('metal', (0.05, 0.13, 0.3), (2.05, 0.66, sd * 0.55), C, tint=(0.9, 0.9, 0.85))
        box('blink', (0.05, 0.1, 0.14), (2.03, 0.64, sd * 0.76), C)
        box('tail', (0.05, 0.16, 0.26), (-2.07, 0.68, sd * 0.62), C)
        box('car', (0.12, 0.11, 0.16), (0.72, 0.98, sd * 0.95), C, tint=tint)
    box('rubber', (0.1, 0.16, 1.5), (2.1, 0.42, 0), C)
    box('rubber', (0.1, 0.16, 1.5), (-2.1, 0.42, 0), C)
    box('metal', (0.03, 0.1, 0.42), (2.17, 0.47, 0), C, tint=(0.85, 0.8, 0.6))


car(5.2, -10.4, 0.5, (0.55, 0.2, 0.16))
car(-12.5, -12.6, 3.0, (0.3, 0.36, 0.42))

# ---------- the player's porch ----------
for i in range(26):
    a = -1.62 + i * 0.13
    box('wood', (0.215, 0.05, 3.2), (np.sin(a) * 0 + (i - 12.5) * 0.225, 0.08, 0.15), tint=(0.75, 0.72, 0.7), grain=1)
for i in range(12):
    a = -1.32 + i * 0.24
    s, c = np.sin(a) * 1.5, -np.cos(a) * 1.5
    tall = i in (1, 10)
    box(
        'paint',
        (0.085 if tall else 0.05, 2.9 if tall else 0.84, 0.085 if tall else 0.05),
        (s, 1.5 if tall else 0.48, c),
        rot=(-a, rng.normal(0, 0.02), rng.normal(0, 0.025)),
        tint=(0.42, 0.4, 0.37),
        grain=1,
    )
    if i < 11:
        m = a + 0.12
        s, c = np.sin(m) * 1.5, -np.cos(m) * 1.5
        for y, h, d in ((0.9, 0.06, 0.11), (0.3, 0.06, 0.05)):
            if y < 0.5 and i in (3, 7):
                continue
            box('paint', (0.385, h, d), (s, y, c), rot=(-m, 0, rng.normal(0, 0.012)), tint=(0.42, 0.4, 0.37))
box('wood', (1.3, 0.16, 0.03), (-0.75, 0.62, -1.38), rot=(0.5, 0, 0.16), tint=(0.8, 0.7, 0.6))
box('wood', (1.1, 0.16, 0.03), (0.95, 0.55, -1.24), rot=(-0.65, 0, -0.2), tint=(0.8, 0.7, 0.6))
box('roof', (4.4, 0.1, 2.6), (0, 3.05, -0.5), rot=(0, 0.12, 0))


# ---------- the rest of the town: only needed by somebody on foot, so it goes in a file of its own ----------
STREET, M = M, {}
kept, rng = rng, np.random.default_rng(11)
DARK, PALE = (0.32, 0.24, 0.2), (0.82, 0.78, 0.7)

house(0, 5.05, np.pi, 7.2, 5.2, 6.4, 'siding', (0.6, 0.57, 0.52), (0.8, 0.77, 0.7), (0.5, 0.5, 0.55), ['boards', 'dim', 'lit', 'dark'], porch=False)
house(-19.5, 4.2, np.pi - 0.2, 6.4, 5.2, 6.4, 'brick', (0.8, 0.74, 0.7), (0.7, 0.68, 0.62), (0.55, 0.5, 0.5), ['dark', 'boards', 'dark', 'dark'])
house(19.5, 4.4, np.pi + 0.2, 6.4, 3.4, 6.4, 'siding', (0.55, 0.62, 0.66), (0.8, 0.78, 0.72), (0.5, 0.52, 0.55), ['dark', 'dark'])

house(-31, -4.5, 1.45, 6.4, 5.2, 7, 'brick', (0.8, 0.7, 0.65), (0.75, 0.72, 0.66), (0.6, 0.5, 0.5), ['dark', 'boards', 'dark', 'dark'])
house(-32, -16, 1.6, 6.4, 5.4, 7, 'siding', (0.52, 0.6, 0.52), (0.82, 0.8, 0.74), (0.55, 0.55, 0.6), ['dark', 'dark', 'lit', 'dark'])


def open_house(x, z, wall, tint, trim, roofs, kinds):
    """A bungalow you can walk into, door towards the road. Returns its frame: front is +z, the doorway is at x 0."""
    H = At(x, 0, z, np.pi)
    w, h, d, f = 6.2, 2.85, 6.4, 3.2
    gap = 0.62
    side = w / 2 - gap
    inside = dict(tint=(0.95, 0.86, 0.68), scale=0.35)  # old plaster
    box('wood', (w, 0.1, d), (0, 0.07, 0), H, tint=(0.62, 0.5, 0.42), grain=1)
    box('paint', (w, 0.08, d), (0, h, 0), H, tint=(0.5, 0.48, 0.44))
    for sx in (-1, 1):
        box(wall, (0.1, h, d), (sx * w / 2, h / 2, 0), H, tint=tint)
        box('stone', (0.05, h, d - 0.1), (sx * (w / 2 - 0.08), h / 2, 0), H, **inside)
        box(wall, (side, h, 0.1), (sx * (gap + side / 2), h / 2, f), H, tint=tint)
        box('stone', (side, h, 0.05), (sx * (gap + side / 2), h / 2, f - 0.08), H, **inside)
        box('paint', (0.12, 2.3, 0.26), (sx * (gap + 0.03), 1.15, f - 0.02), H, tint=trim, grain=1)
        box('paint', (0.16, h, 0.16), (sx * w / 2, h / 2, f), H, tint=trim, grain=1)
    box(wall, (w, h, 0.1), (0, h / 2, -f), H, tint=tint)
    box('stone', (w - 0.1, h, 0.05), (0, h / 2, -f + 0.08), H, **inside)
    box(wall, (gap * 2, h - 2.25, 0.1), (0, 2.25 + (h - 2.25) / 2, f), H, tint=tint)
    box('stone', (gap * 2, h - 2.25, 0.05), (0, 2.25 + (h - 2.25) / 2, f - 0.08), H, **inside)
    box('paint', (1.5, 0.14, 0.28), (0, 2.3, f - 0.02), H, tint=trim)
    # the door stands open
    box('wood', (1.05, 2.1, 0.05), (0, 0, 0), At(*H([(-gap + 0.04, 1.15, f - 0.62)])[0], np.pi + 1.35), tint=DARK, grain=1)
    rise = 1.5
    for sz in (f, -f):
        p = [(-w / 2, h, sz), (w / 2, h, sz), (0, h + rise, sz)]
        put(wall, H(p), [(0, 0), (w, 0), (w / 2, rise)], [[0, 1, 2]] if sz > 0 else [[2, 1, 0]], tint)
    long = np.hypot(w / 2 + 0.4, rise * (1 + 0.8 / w))
    for sx in (-1, 1):
        box('roof', (long, 0.1, d + 0.8), (sx * (w / 4 + 0.2), h + rise / 2 - 0.05, 0), H, rot=(0, 0, -sx * np.arctan2(rise, w / 2)), tint=roofs)
    for sx, kind in zip((-1, 1), kinds):
        window(H, sx * 1.95, 1.55, f + 0.06, 1.1, 1.1, kind, trim)
    box('stone', (1.6, 0.1, 1.3), (0, 0.06, f + 0.6), H, tint=(0.7, 0.7, 0.7))
    return H


def table(H, x, z, w, d, h=0.76, tint=DARK):
    box('wood', (w, 0.05, d), (x, h, z), H, tint=tint, grain=1)
    for sx in (-1, 1):
        for sz in (-1, 1):
            box('wood', (0.06, h - 0.1, 0.06), (x + sx * (w / 2 - 0.06), (h - 0.1) / 2 + 0.1, z + sz * (d / 2 - 0.06)), H, tint=tint, grain=1)


def chair(H, x, z, yaw, down=False):
    C = At(*H([(x, 0.12, z)])[0], np.pi + yaw)
    r = (0, -1.5, 0) if down else (0, 0, 0)
    for size, at in [((0.42, 0.04, 0.42), (0, 0.45, 0)), ((0.42, 0.5, 0.04), (0, 0.75, -0.2))] + [
        ((0.04, 0.45, 0.04), (sx * 0.18, 0.22, sz * 0.18)) for sx in (-1, 1) for sz in (-1, 1)
    ]:
        q = turn([at], *r)[0] + ([0, 0.25, 0.3] if down else [0, 0, 0])
        box('wood', size, q, C, rot=r, tint=(0.42, 0.32, 0.26), grain=1)


def lamp(H, x, y, z):
    tube('metal', (x, y, z), (x, y + 0.3, z), 0.05, 0.02, 8, where=H, tint=(0.4, 0.34, 0.2))
    tube('bulb', (x, y + 0.26, z), (x, y + 0.48, z), 0.13, 0.08, 10, where=H)


def shelves(H, x, z, length, full):
    for y in (0.5, 0.95, 1.4, 1.85):
        box('wood', (0.3, 0.035, length), (x, y, z), H, tint=DARK, grain=1)
        at = -length / 2 + 0.06
        while at < length / 2 - 0.1:
            thick, tall = rng.uniform(0.025, 0.07), rng.uniform(0.2, 0.33)
            if rng.random() < full:
                box('paint', (0.2, tall, thick), (x, y + tall / 2 + 0.02, z + at), H, tint=rng.uniform(0.12, 0.6, 3))
            at += thick + 0.005
    for s in (-1, 1):
        box('wood', (0.3, 2.0, 0.04), (x, 1.1, z + s * length / 2), H, tint=DARK, grain=1)


# Kamala's: a kitchen, a bed for two, and the cabinet she nursed the street from
K = open_house(-10.5, 2.4, 'brick', (0.95, 0.85, 0.78), PALE, (0.62, 0.45, 0.4), ['lit', 'dim'])
table(K, 1.3, -0.9, 1.3, 0.85)
chair(K, 1.3, -0.2, np.pi)
chair(K, 0.35, -1.7, 0.5, True)
lamp(K, 1.7, 0.78, -1.1)
tube('paint', (1.05, 0.785, -0.75), (1.05, 0.875, -0.75), 0.035, 0.042, 10, where=K, tint=(0.8, 0.78, 0.7))
box('wood', (1.5, 0.35, 2.05), (-2.1, 0.3, -2.0), K, tint=DARK, grain=1)
box('paint', (1.42, 0.2, 1.95), (-2.1, 0.55, -1.98), K, tint=(0.62, 0.6, 0.56))
box('paint', (1.44, 0.06, 1.2), (-2.1, 0.67, -1.62), K, tint=(0.35, 0.13, 0.12))
for sx in (-0.36, 0.36):
    box('paint', (0.55, 0.13, 0.35), (-2.1 + sx, 0.7, -2.7), K, tint=PALE)
box('paint', (1.0, 1.75, 0.4), (1.6, 0.98, -2.9), K, tint=(0.72, 0.74, 0.7))
box('metal', (0.03, 0.2, 0.03), (1.55, 1.1, -2.68), K, tint=(0.6, 0.6, 0.6))
box('paint', (0.3, 0.09, 0.02), (1.85, 1.5, -2.69), K, tint=(0.6, 0.08, 0.06))
box('paint', (0.09, 0.3, 0.02), (1.85, 1.5, -2.69), K, tint=(0.6, 0.08, 0.06))
box('metal', (0.6, 0.85, 1.9), (2.72, 0.5, 1.3), K, tint=(0.5, 0.5, 0.48))
box('paint', (1.8, 0.012, 1.3), (-0.2, 0.128, 0.9), K, tint=(0.4, 0.16, 0.12))

# Karki Sir's: books to the ceiling, a blackboard, and a wheelchair nobody needs
S = open_house(10.5, 2.4, 'siding', (0.5, 0.56, 0.5), (0.75, 0.72, 0.62), (0.45, 0.45, 0.5), ['dim', 'boards'])
shelves(S, -2.85, -0.9, 3.6, 0.93)
shelves(S, 2.85, -1.7, 2.4, 0.8)
box('paint', (2.5, 1.35, 0.05), (0, 1.65, -3.08), S, tint=(0.36, 0.26, 0.18))
box('rubber', (2.36, 1.2, 0.05), (0, 1.65, -3.06), S, tint=(0.5, 0.62, 0.55))
for i in range(9):
    # four strokes and a line through: he counted stairs
    for k in range(4):
        box('paint', (0.012, 0.16, 0.01), (-0.95 + (i % 5) * 0.42 + k * 0.05, 1.95 - (i // 5) * 0.36, -3.03), S, rot=(0, 0, rng.normal(0, 0.06)), tint=(0.9, 0.9, 0.86))
    box('paint', (0.012, 0.26, 0.01), (-0.875 + (i % 5) * 0.42, 1.95 - (i // 5) * 0.36, -3.03), S, rot=(0, 0, 1.15), tint=(0.9, 0.9, 0.86))
table(S, 0.2, -1.5, 1.6, 0.8)
lamp(S, 0.75, 0.78, -1.65)
for i in range(7):
    box(
        'paint',
        (0.21, 0.012 + 0.03 * (i % 3), 0.29),
        (-0.4 + i * 0.13, 0.8, -1.5 + rng.uniform(-0.2, 0.2)),
        S,
        rot=(rng.uniform(-1, 1), 0, 0),
        tint=PALE if i % 2 else (0.3, 0.2, 0.16),
    )
R = At(*S([(1.7, 0.12, 0.9)])[0], np.pi - 0.7)
for sx in (-0.3, 0.3):
    ring = [(sx, 0.31 + np.cos(t) * 0.3, np.sin(t) * 0.3) for t in np.linspace(0, 2 * np.pi, 17)]
    [tube('rubber', a, b, 0.018, sides=5, where=R) for a, b in zip(ring, ring[1:])]
    [tube('metal', (sx, 0.31, 0), p, 0.004, sides=3, where=R, tint=(0.6, 0.6, 0.6)) for p in ring[::2]]
    tube('metal', (sx, 0.31, -0.2), (sx, 0.95, -0.28), 0.014, where=R, tint=(0.6, 0.6, 0.6))
    tube('metal', (sx, 0.68, -0.22), (sx, 0.68, 0.24), 0.016, where=R, tint=(0.6, 0.6, 0.6))
    tube('metal', (sx, 0.68, 0.22), (sx, 0.12, 0.45), 0.014, where=R, tint=(0.6, 0.6, 0.6))
box('rubber', (0.56, 0.04, 0.46), (0, 0.48, 0), R, tint=(1.4, 1.4, 1.5))
box('rubber', (0.56, 0.45, 0.03), (0, 0.75, -0.24), R, rot=(0, -0.12, 0), tint=(1.4, 1.4, 1.5))


def wheel(C, x, z, r=0.4):
    tube('rubber', (x, r, z - 0.13), (x, r, z + 0.13), r, sides=18, where=C)
    for s in (-1, 1):
        a = np.linspace(0, 2 * np.pi, 19)[:-1]
        rim = np.stack([x + np.cos(a) * r, r + np.sin(a) * r, np.full(18, z + s * 0.13)], 1)
        put(
            'rubber',
            C(np.r_[rim, [[x, r, z + s * 0.13]]]),
            np.r_[np.stack([np.cos(a), np.sin(a)], 1) * 0.3, [[0, 0]]],
            [[i, (i + 1) % 18, 18] if s > 0 else [(i + 1) % 18, i, 18] for i in range(18)],
        )
        tube('metal', (x, r, z + s * 0.12), (x, r, z + s * 0.15), 0.2, 0.16, 12, where=C, tint=(0.5, 0.5, 0.5))


# Halden's van, stopped across the west end with its back doors open
V = At(-19.0, 0, -10.7, 0.45)
white = (0.78, 0.8, 0.78)
box('car', (3.4, 0.1, 1.95), (-0.9, 0.62, 0), V, tint=white)
for sd in (-1, 1):
    box('car', (3.4, 1.65, 0.06), (-0.9, 1.45, sd * 0.97), V, tint=white)
    box('paint', (3.4, 0.2, 0.02), (-0.9, 1.15, sd * 1.005), V, tint=(0.1, 0.34, 0.3))
    box('car', (0.05, 1.6, 0.92), (-2.95, 1.45, sd * 1.32), V, rot=(sd * 0.55, 0, 0), tint=white)
    box('glass', (0.75, 0.5, 0.03), (1.45, 1.62, sd * 0.95), V)
    wheel(V, 1.75, sd * 0.86)
    wheel(V, -1.75, sd * 0.86)
    box('blink', (0.12, 0.09, 0.3), (0.75, 2.36, sd * 0.45), V)
    box('metal', (0.05, 0.16, 0.3), (2.72, 0.75, sd * 0.68), V, tint=(0.9, 0.9, 0.85))
box('car', (3.4, 0.07, 1.98), (-0.9, 2.28, 0), V, tint=white)
box('car', (0.07, 1.65, 1.9), (0.8, 1.45, 0), V, tint=white)
box('car', (1.1, 0.75, 1.92), (1.4, 1.0, 0), V, tint=white)
box('car', (0.8, 0.5, 1.86), (2.3, 0.84, 0), V, tint=white)
box('glass', (0.05, 0.75, 1.7), (1.98, 1.66, 0), V, rot=(0, 0, 0.42))
box('car', (1.0, 0.06, 1.86), (1.25, 2.05, 0), V, tint=white)
box('metal', (2.0, 0.08, 0.6), (-1.3, 0.95, 0.45), V, tint=(0.7, 0.7, 0.7))
box('paint', (1.9, 0.1, 0.55), (-1.3, 1.04, 0.45), V, tint=(0.75, 0.75, 0.72))
box('metal', (0.5, 0.9, 0.35), (0.45, 1.12, -0.7), V, tint=(0.5, 0.55, 0.55))
for i, z in enumerate((-13.6, -12.0, -10.4, -8.8, -7.2)):
    box('stone', (0.55, 0.85, 1.45), (-23.4, 0.42, z), rot=(rng.normal(0, 0.08), 0, 0), tint=(0.8, 0.8, 0.78))
for y in (1.25, 1.6):
    box('tape', (0.03, 0.16, 8), (-23.4, y, -10.4), scale=0.5)
for z in (-14.4, -10.4, -6.4):
    box('metal', (0.06, 1.8, 0.06), (-23.4, 0.9, z), tint=(0.5, 0.5, 0.5))

# the school at the east end, its gate chained, and the bus that never left
for z in (-15.2, -6.6):
    box('brick', (0.7, 2.7, 0.7), (24.2, 1.35, z), tint=(0.85, 0.72, 0.66))
    box('stone', (0.86, 0.14, 0.86), (24.2, 2.76, z))
for z in np.arange(-14.75, -6.95, 0.17):
    tube('metal', (24.2, 0.1, z), (24.2, 2.25 + 0.3 * np.sin((z + 14.9) / 8.0 * np.pi), z), 0.014, sides=5, tint=(0.24, 0.25, 0.26))
for y in (0.35, 1.9):
    box('metal', (0.05, 0.06, 7.9), (24.2, y, -10.9), tint=(0.24, 0.25, 0.26))
[
    tube('metal', (24.12, 1.05 + 0.08 * np.sin(k), -11.1 + k * 0.06), (24.12, 1.05 + 0.08 * np.sin(k + 1), -11.04 + k * 0.06), 0.022, sides=5, tint=(0.6, 0.6, 0.55))
    for k in range(7)
]
for z0, z1 in ((-20, -15.6), (-6.2, 0)):
    box('brick', (0.3, 1.9, z1 - z0), (24.2, 0.95, (z0 + z1) / 2), tint=(0.8, 0.68, 0.62))
B = At(34, 0, -11, -np.pi / 2)
box('brick', (24, 8.6, 8), (0, 4.3, 0), B, tint=(0.82, 0.72, 0.66), skip='Y')
box('stone', (24.4, 0.3, 8.4), (0, 8.7, 0), B, tint=(0.7, 0.7, 0.7))
box('stone', (24.1, 0.25, 8.1), (0, 4.5, 0), B, tint=(0.75, 0.75, 0.75))
for i, x in enumerate(np.arange(-10.5, 11, 3)):
    for y in (2.5, 6.4):
        window(B, x, y, 4.02, 1.7, 1.7, 'lit' if (i, y) == (5, 6.4) else 'boards' if (i, y) in ((1, 2.5), (4, 2.5)) else 'dark', (0.7, 0.68, 0.6))
Y = At(17.6, 0, -8.95, np.pi - 0.05)
sun = (0.72, 0.42, 0.06)
box('car', (6.2, 1.0, 2.1), (-0.2, 0.95, 0), Y, tint=sun)
box('car', (6.2, 0.32, 2.1), (-0.2, 2.42, 0), Y, tint=sun)
box('car', (6.1, 0.1, 1.9), (-0.2, 2.62, 0), Y, tint=sun)
box('car', (1.0, 0.62, 1.8), (3.35, 0.95, 0), Y, tint=sun)
box('glass', (6.1, 0.84, 1.98), (-0.2, 1.86, 0), Y, skip='yY')
for x in np.arange(-3.2, 3.0, 0.88):
    for sd in (-1, 1):
        box('car', (0.09, 0.84, 0.05), (x, 1.86, sd * 1.02), Y, tint=sun)
for sd in (-1, 1):
    box('rubber', (6.2, 0.09, 0.03), (-0.2, 1.05, sd * 1.06), Y)
    wheel(Y, 2.1, sd * 0.94, 0.46)
    wheel(Y, -2.1, sd * 0.94, 0.46)
    box('blink', (0.05, 0.12, 0.2), (-3.33, 2.4, sd * 0.7), Y)
    box('tail', (0.05, 0.2, 0.2), (-3.33, 0.95, sd * 0.8), Y)
picket(-8.0, -5.75, -3.4, -5.75)
picket(3.4, -5.75, 8.0, -5.75)
TOWN, M, rng = M, {}, kept


# ---------- pictures: colour and bumps for each surface, all repeating ----------
def tile(p):
    return p


def wrap(scale, seed, n=512, oct=4, sx=1, sy=1):  # noise that repeats, by blending across the edge
    y, x = np.mgrid[0:n, 0:n] / n
    f = lambda u, v: fbm(np.stack([u * sx, v * sy, np.full_like(u, seed * 3.3)], -1), scale, seed, oct)
    return f(x, y) * (1 - x) * (1 - y) + f(x - 1 + 1 / 1e9, y) * x * (1 - y) * 1 + f(x, y - 1) * (1 - x) * y + f(x - 1, y - 1) * x * y


def save(name, col, high, strength=2.0, rough=None):
    high = high.astype(np.float32)
    gx = np.roll(high, -1, 1) - np.roll(high, 1, 1)
    gy = np.roll(high, -1, 0) - np.roll(high, 1, 0)
    n = np.dstack([-gx * strength * 8, gy * strength * 8, np.ones_like(high)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    cv2.imwrite(D + f's-{name}.webp', (np.clip(col[..., ::-1], 0, 1) * 255).astype(np.uint8), [cv2.IMWRITE_WEBP_QUALITY, 78])
    cv2.imwrite(
        D + f's-{name}-n.webp', cv2.resize(((n[..., ::-1] * 0.5 + 0.5) * 255).astype(np.uint8), (256, 256), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_WEBP_QUALITY, 80]
    )


y, x = np.mgrid[0:512, 0:512] / 512
g = lambda v, c: np.array(c) * v[..., None]
mixc = lambda a, b, k: a + (np.array(b) - a) * np.clip(k, 0, 1)[..., None]
n1, n2, n3 = wrap(5, 1), wrap(18, 2), wrap(70, 3, oct=3)
streak = wrap(3, 4, sx=1, sy=14)
drip = wrap(10, 5, sx=2.4, sy=0.35)
b = (y * 8) % 1
lap = ease(0, 0.1, b)
h = lap * 0.5 + b * 0.3
c = g(0.62 + n2 * 0.3, (1, 0.98, 0.94))
c = c * (0.55 + 0.45 * lap)[..., None]
c = mixc(c, (0.23, 0.18, 0.14), ease(0.6, 0.7, n1 * 0.6 + n3 * 0.45))
c = mixc(c, (0.16, 0.13, 0.1), ease(0.52, 0.8, drip) * 0.7)
save('siding', c, h + n3 * 0.1 - ease(0.6, 0.7, n1 * 0.6 + n3 * 0.45) * 0.12)
row = np.floor(y * 12)
bx = (x * 6 + (row % 2) * 0.5) % 1
by = (y * 12) % 1
idn = noise(np.stack([np.floor(x * 6 + (row % 2) * 0.5) % 6, row, row * 0], -1) * 1.0, 1.0, 9)
mortar = 1 - ease(0.02, 0.07, bx) * ease(1, 0.95, bx) * ease(0.05, 0.14, by) * ease(1, 0.92, by)
c = g(0.55 + idn * 0.5, (0.55, 0.3, 0.23)) * (0.65 + n3 * 0.6)[..., None]
c = mixc(c, (0.42, 0.39, 0.35), mortar)
c = mixc(c, (0.09, 0.08, 0.07), ease(0.5, 0.75, drip) * 0.75)
save('brick', c, (1 - mortar) * 0.6 + n3 * 0.35)
row = np.floor(y * 10)
bx = (x * 8 + (row % 2) * 0.5 + 0) % 1
by = (y * 10) % 1
idn = noise(np.stack([np.floor(x * 8 + (row % 2) * 0.5) % 8, row, row * 0 + 4], -1), 1.0, 5)
gap = 1 - ease(0, 0.05, bx) * ease(1, 0.95, bx) * ease(0, 0.12, by)
c = g(0.32 + idn * 0.3 + n3 * 0.22, (0.9, 0.88, 0.92))
c = c * (1 - gap * 0.7)[..., None]
c = mixc(c, (0.2, 0.25, 0.12), ease(0.6, 0.75, n1) * 0.8)
save('roof', c, by * -0.5 + (1 - gap) * 0.4 + n3 * 0.25)
grainy = wrap(4, 11, sx=1, sy=22, oct=5)
ring_ = 0.5 + 0.5 * np.cos((wrap(1.6, 12, sx=1, sy=6) - 0.5) * 70)
c = g(0.32 + grainy * 0.45 + ring_ * 0.12, (0.78, 0.62, 0.47))
c = mixc(c, (0.12, 0.09, 0.07), ease(0.55, 0.75, n1) * 0.6)
save('wood', c, grainy * 0.6 + ring_ * 0.25)
peel = ease(0.56, 0.62, n1 * 0.55 + n3 * 0.35 + grainy * 0.15)
c = g(0.74 + n2 * 0.22, (1, 0.99, 0.95))
c = mixc(c, (0.34, 0.27, 0.2), peel)
c = mixc(c, (0.2, 0.17, 0.13), ease(0.5, 0.8, wrap(9, 13, sx=0.6, sy=2)) * 0.55)
save('paint', c, (1 - peel) * 0.35 + grainy * peel * 0.5 + n3 * 0.1)
ra = wrap(3, 21, oct=5)
crack = ease(0.984, 0.999, 1 - np.abs(wrap(4.5, 22, oct=3) * 2 - 1))
patch = ease(0.6, 0.62, wrap(2.2, 23, oct=2))
c = g(0.17 + n3 * 0.2 + n2 * 0.09, (1, 1, 1.03))
c = c * (1 - patch * 0.3)[..., None]
c = c * (1 - crack * 0.8)[..., None]
c = mixc(c, (0.05, 0.05, 0.055), ease(0.55, 0.75, ra) * 0.6)
save('asphalt', c, n3 * 0.8 - crack * 1.2 + patch * 0.1, 1.6)
joint = np.minimum.reduce([ease(0, 0.012, x), ease(1, 0.988, x), ease(0, 0.012, y), ease(1, 0.988, y)])
c = g(0.36 + n3 * 0.2 + n2 * 0.16, (1, 0.98, 0.94))
c = c * (0.35 + 0.65 * joint)[..., None]
c = mixc(c, (0.12, 0.13, 0.09), ease(0.54, 0.75, n1) * 0.75)
c = c * (1 - crack * 0.6)[..., None]
save('stone', c, joint * 0.7 + n3 * 0.3 - crack * 0.7)
blade = wrap(34, 31, oct=3, sx=1.6, sy=0.6)
c = g(0.2 + blade * 0.5, (0.5, 0.55, 0.28))
c = mixc(c, (0.24, 0.18, 0.12), ease(0.42, 0.62, n1 * 0.6 + blade * 0.3))
c = c * (0.55 + n3 * 0.7)[..., None]
save('grass', c, blade * 1.1 + n3 * 0.4)
ru = ease(0.52, 0.68, n1 * 0.6 + n3 * 0.4)
c = g(0.62 + n3 * 0.2, (1, 1, 1))
c = mixc(c, (0.34, 0.18, 0.1), ru)
c = mixc(c, (0.12, 0.1, 0.09), ease(0.55, 0.8, drip) * 0.5)
save('metal', c, n3 * 0.25 + ru * 0.35)
ba = 1 - np.abs(wrap(6, 41, sx=3.2, sy=0.7, oct=4) * 2 - 1)
c = g(0.14 + ba * 0.3, (0.95, 0.85, 0.75))
save('bark', c, ba * 1.4)
# door: four panels, handle, letterbox
px = lambda a, b_, c_, d_: ease(a, a + 0.012, x) * ease(b_, b_ - 0.012, x) * ease(c_, c_ + 0.008, 1 - y) * ease(d_, d_ - 0.008, 1 - y)
pan = sum(px(*q) for q in ((0.13, 0.46, 0.08, 0.42), (0.54, 0.87, 0.08, 0.42), (0.13, 0.46, 0.52, 0.93), (0.54, 0.87, 0.52, 0.93)))
c = g(0.55 + n2 * 0.2, (0.75, 0.62, 0.55))
c = c * (1 - pan * 0.22 - (pan > 0.02) * (pan < 0.9) * 0.4)[..., None]
c = mixc(c, (0.12, 0.09, 0.08), ease(0.5, 0.75, drip) * 0.6)
knob = np.hypot(x - 0.91, (1 - y - 0.47) * 2.1) < 0.03
c[knob] = (0.75, 0.6, 0.3)
c = mixc(c, (0.55, 0.45, 0.25), px(0.38, 0.62, 0.455, 0.49))
save('door', c, -pan * 0.6 + n3 * 0.1)
# windows at night: dirty glass, and warm rooms with curtains and somebody's shelves
c = g(0.05 + n1 * 0.05, (0.8, 1, 1.15))
c = mixc(c, (0.18, 0.19, 0.18), ease(0.45, 0.8, n2) * 0.35)
save('glass', c, n2 * 0.05)
fold = 0.5 + 0.5 * np.sin(x * 95 + n1 * 5)
cur = ease(0.3, 0.27, np.abs(x - 0.5) * -1 + 0.5) + 0
cur = np.clip(ease(0.3, 0.26, x) + ease(0.7, 0.74, x), 0, 1)
glow = np.exp(-(((x - 0.55) / 0.4) ** 2) - ((y - 0.35) / 0.5) ** 2)
c = g(0.35 + glow * 0.8, (1, 0.66, 0.3))
shelf = (((1 - y) * 5 % 1) < 0.07) * (y > 0.35) * (x > 0.45)
c = c * (1 - shelf * 0.7)[..., None]
c = mixc(c, (0.62, 0.3, 0.12), cur * (0.65 + 0.35 * fold))
c = c * (0.75 + n2 * 0.4)[..., None]
save('lit', c, n2 * 0)
stripe = (x + y) * 6 % 1 < 0.5
c = np.where(stripe[..., None], (0.85, 0.62, 0.1), (0.08, 0.07, 0.06)) * (0.6 + n2 * 0.6)[..., None]
save('tape', c, n3 * 0.1)

# ---------- one mesh per surface, corners darkened by a Blender bake ----------
bpy.ops.wm.read_factory_settings(use_empty=True)
s = bpy.context.scene
s.render.engine = 'CYCLES'
s.cycles.samples = 48
made = {}
for mat, items in [(m, i) for m, i in STREET.items()] + [(m + '+', i) for m, i in TOWN.items()]:
    P_, U_, F_, T_ = [], [], [], []
    n = 0
    for p, uv, f, t, sm in items:
        P_.append(p)
        U_.append(uv)
        F_.append(f + n)
        T_.append(np.tile(t, (len(p), 1)))
        n += len(p)
    P_, U_, F_, T_ = map(np.concatenate, (P_, U_, F_, T_))
    smooth_ = np.concatenate([np.full(len(i[2]), i[4]) for i in items])
    m = bpy.data.meshes.new(mat)
    m.from_pydata(np.stack([P_[:, 0], -P_[:, 2], P_[:, 1]], 1).tolist(), [], F_.tolist())
    m.polygons.foreach_set('use_smooth', smooth_.tolist())
    a = m.color_attributes.new('ao', 'FLOAT_COLOR', 'POINT')
    m.color_attributes.active_color = a
    m.materials.append(bpy.data.materials.new(mat))
    o = bpy.data.objects.new(mat, m)
    s.collection.objects.link(o)
    made[mat] = (o, P_, U_, F_, T_)
w = bpy.data.worlds.new('w')
s.world = w
w.light_settings.distance = 1.6
s.render.bake.target = 'VERTEX_COLORS'
for file, mine in (('street', [m for m in made if not m.endswith('+')]), ('town', [m for m in made if m.endswith('+')])):
    index, blob = [], b''
    for key in mine:
        mat = key.rstrip('+')
        o, P_, U_, F_, T_ = made[key]
        ao = np.ones(len(P_))
        if mat not in ('lit', 'dim', 'bulb', 'blink', 'tail', 'line'):
            bpy.ops.object.select_all(action='DESELECT')
            o.select_set(True)
            bpy.context.view_layer.objects.active = o
            bpy.ops.object.bake(type='AO')
            a = np.empty(len(P_) * 4)
            o.data.color_attributes['ao'].data.foreach_get('color', a)
            ao = np.clip(a.reshape(-1, 4)[:, 0], 0, 1) ** 1.3 * 0.9 + 0.1
        nn = np.empty(len(P_) * 3)
        o.data.vertex_normals.foreach_get('vector', nn)
        nn = nn.reshape(-1, 3)
        nn = np.stack([nn[:, 0], nn[:, 2], -nn[:, 1]], 1)
        big = len(P_) > 65535
        arr = [
            P_.astype('<f4'),
            U_.astype('<f4'),
            (nn * 127).round().astype('i1'),
            (np.clip(T_ * ao[:, None], 0, 1) * 255).round().astype('u1'),
            F_.astype('<u4' if big else '<u2'),
        ]
        start = len(blob)
        for a in arr:
            blob += a.tobytes()
            blob += b'\0' * (-len(blob) % 4)
        index.append(dict(m=mat, v=len(P_), t=len(F_), at=start, big=big))
    h = json.dumps(index, separators=(',', ':')).encode()
    h += b' ' * (-(len(h) + 4) % 4)
    open(D + file + '.bin', 'wb').write(len(h).to_bytes(4, 'little') + h + blob)
    print(file, 'triangles', sum(i['t'] for i in index), 'bytes', len(blob))
    print({i['m']: i['t'] for i in index})
