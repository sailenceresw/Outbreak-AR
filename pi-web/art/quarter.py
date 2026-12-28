"""The back road, north of the first street: a fuel station, a market, Rekha's shop, a playground and Halden's field station.

street.py builds and bakes it with the rest. What stops a player there is written to public/js/quarter.js, from the same
numbers, so nobody walks through anything they can see."""

import json

import cv2
import numpy as np

from pack import D
from paths import ROOT

ROAD = (-41.0, -34.0)
SIGNS = ['FUEL', "REKHA'S", 'OPEN TILL NINE', 'FIELD STATION 2']


def raise_quarter(g):
    box, quad, tube, put, house, window, pole, tree, car, sheet, picket, bin_, At, turn = (
        g[k] for k in ('box', 'quad', 'tube', 'put', 'house', 'window', 'pole', 'tree', 'car', 'sheet', 'picket', 'bin_', 'At', 'turn')
    )
    rng = g['rng']
    solid, round_, doors, spots = [], [], [], []
    stop = lambda x, z, yaw, w, d, low=0: solid.append([round(float(v), 2) for v in (x, z, yaw, w, d)] + [low])
    post = lambda x, z, r: round_.append([round(float(x), 2), round(float(z), 2), r])

    def home(x, z, yaw, w, h, d, *rest, room=None, **more):
        house(x, z, yaw, w, h, d, *rest, **more)
        stop(x, z, yaw, w + 0.2, d + 0.2)
        if room:
            doors.append(g['WAYS_IN'][-1] + [room])

    # ---------- ground ----------
    sheet('asphalt', -44, 44, *ROAD, 0, 0.28)
    sheet('stone', -44, 44, ROAD[1], -32.4, 0.12, 0.5)
    sheet('stone', -44, 44, -42.6, ROAD[0], 0.12, 0.5)
    sheet('grass', -44, 44, -66, -42.6, 0.1, 0.3, 3, 0.16)
    for z in ROAD:
        box('stone', (88, 0.16, 0.16), (0, 0.06, z), tint=(0.85, 0.85, 0.85), scale=0.6)
    for x in np.arange(-42, 43, 4.4):
        quad('line', (x, 0.012, -37.43), (x + 2.1, 0.012, -37.43), (x + 2.1, 0.012, -37.57), (x, 0.012, -37.57))
    # a crossing, outside the playground
    for k in range(7):
        z = ROAD[0] + 0.5 + k * 0.95
        quad('line', (5.8, 0.013, z + 0.5), (8.6, 0.013, z + 0.5), (8.6, 0.013, z), (5.8, 0.013, z))
    # forecourt and market floor
    sheet('asphalt', -34, -20.5, -52, -42.6, 0.13, 0.28)
    sheet('stone', -19.5, -7.4, -52.5, -42.6, 0.13, 0.5)

    # ---------- the ways through, and what closes them in ----------
    def tin(x0, z0, x1, z1):
        L = np.hypot(x1 - x0, z1 - z0)
        F = At(x0, 0, z0, -np.arctan2(z1 - z0, x1 - x0))
        for s in np.arange(0, L, 1.1):
            lean = rng.normal(0, 0.025)
            box('metal', (1.14, 2.1 + rng.uniform(-0.12, 0.15), 0.04), (s + 0.55, 1.1, rng.uniform(-0.03, 0.03)), F, rot=(0, lean, rng.normal(0, 0.012)), tint=rng.choice([0.42, 0.52, 0.6]) * np.array([1, 0.96, 0.92]))
        for y in (0.6, 1.7):
            box('wood', (L, 0.09, 0.06), (L / 2, y, -0.07), F, tint=(0.6, 0.55, 0.5), grain=1)

    tin(-23.5, -32.4, -23.5, -14.8)
    tin(-38, -32.3, -23.5, -32.3)
    box('brick', (0.3, 2.0, 12.4), (24.2, 1.0, -26.2), tint=(0.8, 0.68, 0.62))
    tin(24.3, -32.3, 38, -32.3)

    def container(x, z, yaw, tint, y=0.0):
        C = At(x, y, z, yaw)
        box('metal', (6.0, 2.5, 2.4), (0, 1.3, 0), C, tint=tint)
        for s in np.arange(-2.8, 2.9, 0.35):
            for f in (-1, 1):
                box('metal', (0.13, 2.3, 0.06), (s, 1.3, f * 1.21), C, tint=np.array(tint) * 0.85)
        for sx in (-1, 1):
            for sz in (-1, 1):
                box('metal', (0.14, 2.6, 0.14), (sx * 3.0, 1.3, sz * 1.2), C, tint=np.array(tint) * 0.6)
        if not y:
            stop(x, z, yaw, 6.1, 2.6)

    container(-37.0, -36.4, 1.5, (0.5, 0.24, 0.16))
    container(-36.6, -41.4, 1.72, (0.2, 0.34, 0.4))
    container(-37.2, -37.4, 1.38, (0.36, 0.38, 0.3), 2.6)
    container(37.0, -36.0, 1.62, (0.24, 0.32, 0.24))
    container(36.8, -41.6, 1.42, (0.52, 0.42, 0.2))
    # three strokes, then two, on the one everybody passes
    for i, s in enumerate((-0.62, -0.38, -0.14, 0.34, 0.58)):
        box('line', (0.09, 0.8 + 0.06 * (i % 2), 0.02), (0.0, 1.5, 0), At(-35.7, 0, -36.4 + s, 1.5 + np.pi / 2 - np.pi), rot=(0, 0, rng.normal(0, 0.05)), tint=(2.2, 2.2, 2.1))

    # ---------- fuel ----------
    F = At(-27.4, 0, -47.2)
    box('paint', (9.6, 0.5, 6.4), (0, 4.35, 0), F, tint=(0.75, 0.72, 0.66))
    for s in (-1, 1):
        box('paint', (9.64, 0.18, 0.04), (0, 4.35, s * 3.22), F, tint=(0.62, 0.16, 0.1))
        box('bulb', (1.6, 0.04, 0.3), (s * 2.4, 4.08, 0), F)
        for sz in (-1, 1):
            box('metal', (0.24, 4.1, 0.24), (s * 3.9, 2.1, sz * 2.4), F, tint=(0.62, 0.62, 0.6))
            post(-27.4 + s * 3.9, -47.2 + sz * 2.4, 0.2)
        box('stone', (0.9, 0.18, 3.0), (s * 2.2, 0.2, 0), F, tint=(0.8, 0.8, 0.78))
        for z in (-0.75, 0.75):
            box('paint', (0.5, 1.5, 0.85), (s * 2.2, 1.0, z), F, tint=(0.62, 0.16, 0.1) if s > 0 else (0.72, 0.7, 0.66))
            box('glass', (0.52, 0.3, 0.55), (s * 2.2, 1.45, z), F)
            box('rubber', (0.1, 0.26, 0.1), (s * 2.2 + 0.3, 1.1, z + 0.2), F)
            hose = [(s * 2.2 + 0.3, 1.1 - np.sin(t * np.pi) * 0.7, z + 0.2 - t * 0.45) for t in np.linspace(0, 1, 7)]
            [tube('rubber', a, b, 0.018, sides=5, where=F) for a, b in zip(hose, hose[1:])]
        stop(-27.4 + s * 2.2, -47.2, 0, 0.95, 3.0, 1)
    # one car was never filled
    car(-24.0, -47.0, 1.62, (0.24, 0.3, 0.24))
    stop(-24.0, -47.0, 1.62, 4.3, 1.8, 1)
    S = At(-27.4, 0, -53.4)
    box('brick', (8.4, 3.1, 4), (0, 1.6, 0), S, tint=(0.86, 0.82, 0.78))
    box('roof', (8.9, 0.22, 4.5), (0, 3.2, 0), S, tint=(0.4, 0.4, 0.42))
    window(S, -2.1, 1.6, 2.02, 3.0, 1.5, 'lit', (0.7, 0.68, 0.62))
    window(S, 3.0, 1.7, 2.02, 1.3, 1.1, 'boards', (0.7, 0.68, 0.62))
    quad('door', (0.4, 0.12, 2.03), (1.4, 0.12, 2.03), (1.4, 2.25, 2.03), (0.4, 2.25, 2.03), where=S, tint=(0.7, 0.75, 0.8))
    box('paint', (1.3, 0.14, 0.12), (0.9, 2.32, 2.05), S, tint=(0.7, 0.68, 0.62))
    stop(-27.4, -53.4, 0, 8.5, 4.1)
    doors.append([-26.5, -50.4, 0, 'store'])
    tube('metal', (-20.6, 0, -43.4), (-20.6, 5.2, -43.4), 0.1, where=At(), tint=(0.5, 0.5, 0.5))
    post(-20.6, -43.4, 0.16)

    def sign(i, w, h, x, y, z, yaw=0.0, both=False):
        n = len(SIGNS)
        P = At(x, y, z, yaw)
        uv = ((0, 1 - (i + 1) / n), (1, 1 - (i + 1) / n), (1, 1 - i / n), (0, 1 - i / n))
        box('metal', (w + 0.12, h + 0.12, 0.1), (0, 0, -0.06), P, tint=(0.3, 0.3, 0.3))
        for s in (1, -1) if both else (1,):
            quad('sign', (-w / 2, -h / 2, 0), (w / 2, -h / 2, 0), (w / 2, h / 2, 0), (-w / 2, h / 2, 0), uv, At(x, y, z, yaw) if s > 0 else At(x, y, z - 0.13, yaw + np.pi))

    sign(0, 2.4, 0.9, -20.6, 5.4, -43.4, 0.0, True)

    # ---------- the market ----------
    awnings = [(0.62, 0.2, 0.14), (0.24, 0.42, 0.4), (0.72, 0.5, 0.16), (0.3, 0.36, 0.22), (0.5, 0.3, 0.42), (0.66, 0.62, 0.55)]
    for i, (x, z) in enumerate([(-17.4, -45.8), (-13.5, -45.4), (-9.6, -45.9), (-17.2, -50.4), (-13.3, -50.8), (-9.7, -50.2)]):
        yaw = rng.uniform(-0.12, 0.12)
        T, c = At(x, 0.12, z, yaw), np.array(awnings[i]) * 0.8
        for sx in (-1, 1):
            for sz, h in ((-1, 2.55), (1, 2.15)):
                box('wood', (0.07, h, 0.07), (sx * 1.25, h / 2, sz * 0.75), T, tint=(0.62, 0.52, 0.44), grain=1)
        n = 9
        for k in range(n):
            # striped cloth, and one that has come down at a corner
            a, b = -1.4 + 2.8 * k / n, -1.4 + 2.8 * (k + 1) / n
            sag = lambda t: -0.1 * np.sin((t + 1.4) / 2.8 * np.pi) - (0.7 * max(0, t) if i == 3 else 0)
            tint = c if k % 2 else np.array([0.5, 0.47, 0.42])
            q = [(a, 2.1 + sag(a), 1.05), (b, 2.1 + sag(b), 1.05), (b, 2.62 + sag(b), -0.95), (a, 2.62 + sag(a), -0.95)]
            quad('gloss', *q, where=T, tint=tint)
            quad('gloss', *q[::-1], where=T, tint=tint * 0.6)
            quad('gloss', (a, 1.86 + sag(a), 1.06), (b, 1.86 + sag(b), 1.06), (b, 2.1 + sag(b), 1.05), (a, 2.1 + sag(a), 1.05), where=T, tint=tint)
        box('wood', (2.5, 0.06, 1.1), (0, 0.86, 0.1), T, tint=(0.6, 0.5, 0.42), grain=1)
        box('wood', (2.4, 0.8, 0.04), (0, 0.42, 0.62), T, tint=(0.5, 0.42, 0.35))
        for k in range(4):
            bx, col = -0.9 + k * 0.6, [(0.66, 0.3, 0.1), (0.5, 0.12, 0.08), (0.24, 0.36, 0.12), (0.62, 0.5, 0.2)][(k + i) % 4]
            box('wood', (0.5, 0.14, 0.7), (bx, 0.96, 0.12), T, tint=(0.7, 0.6, 0.5))
            for _ in range(0 if (i + k) % 5 == 0 else 7):
                p = np.array([bx + rng.uniform(-0.18, 0.18), 1.05, 0.12 + rng.uniform(-0.26, 0.26)])
                tube('paint', p - [0, 0.045, 0], p + [0, 0.045, 0], 0.05, 0.03, 6, where=T, tint=col)
        for k in range(2):
            box('wood', (0.55, 0.4, 0.4), (rng.uniform(-1, 1), 0.2 + 0.41 * (k and rng.random() < 0.5), -0.95 + rng.uniform(-0.1, 0.1)), T, rot=(rng.uniform(-0.4, 0.4), 0, 0), tint=(0.62, 0.52, 0.42))
        stop(x, z + 0.1, yaw, 2.6, 1.3, 1)
    # a string of bulbs, corner to corner, still lit
    for a, b in (((-19.2, 3.3, -43.6), (-7.8, 3.3, -47.8)), ((-7.8, 3.3, -47.8), (-19.2, 3.3, -52.0))):
        a, b = map(np.array, (a, b))
        pts = [a + (b - a) * t - [0, 1.2 * t * (1 - t) * 2, 0] for t in np.linspace(0, 1, 15)]
        [tube('rubber', p, q, 0.012, sides=3) for p, q in zip(pts, pts[1:])]
        [tube('bulb', p - [0, 0.13, 0], p - [0, 0.02, 0], 0.045, 0.025, 6) for p in pts[1:-1]]
    for x, z in ((-19.2, -43.6), (-7.8, -47.8), (-19.2, -52.0)):
        tube('wood', (x, 0, z), (x, 3.4, z), 0.07, tint=(0.6, 0.52, 0.44))
        post(x, z, 0.12)
    # a handcart
    H = At(-15.4, 0.12, -48.2, 0.5)
    box('wood', (1.9, 0.07, 1.0), (0, 0.72, 0), H, tint=(0.4, 0.5, 0.42), grain=1)
    for sz in (-1, 1):
        rim = [(0.1 + np.sin(t) * 0.36, 0.38 + np.cos(t) * 0.36, sz * 0.56) for t in np.linspace(0, 2 * np.pi, 15)]
        [tube('rubber', a, b, 0.025, sides=5, where=H) for a, b in zip(rim, rim[1:])]
        [tube('wood', (0.1, 0.38, sz * 0.56), p, 0.012, sides=4, where=H, tint=(0.5, 0.42, 0.34)) for p in rim[::2]]
        tube('wood', (0.9, 0.72, sz * 0.4), (1.9, 0.9, sz * 0.36), 0.03, where=H, tint=(0.6, 0.5, 0.4))
    for k in range(3):
        box('grass', (0.6, 0.32, 0.7), (-0.6 + k * 0.6, 0.9, 0), H, rot=(rng.uniform(-0.2, 0.2), 0, 0), tint=(1.1, 0.95, 0.6))
    stop(-15.4, -48.2, 0.5, 2.0, 1.2, 1)

    # ---------- Rekha's, and the houses ----------
    home(-3.2, -47.6, 0.0, 6.6, 5.2, 7, 'brick', (0.92, 0.84, 0.74), (0.6, 0.2, 0.15), (0.55, 0.5, 0.5), ['lit', 'dim', 'dark', 'dark'], porch=False, room='store')
    sign(1, 3.0, 0.62, -3.2, 3.25, -43.98)
    sign(2, 1.1, 0.24, -5.3, 2.75, -43.98)
    home(31.2, -48.2, -0.12, 6.4, 5.2, 7, 'siding', (0.62, 0.52, 0.42), (0.84, 0.8, 0.72), (0.5, 0.42, 0.4), ['dim', 'boards', 'dark', 'dark'], room='home')
    for x, z, yaw, tint, k in ((-17, -61, 0.1, (0.5, 0.55, 0.6), 'siding'), (-6.5, -62, -0.08, (0.8, 0.72, 0.66), 'brick'), (4.5, -61.5, 0.05, (0.62, 0.6, 0.5), 'siding'), (27, -62, -0.1, (0.76, 0.7, 0.68), 'brick')):
        house(x, z, yaw, 6.6, 5.2, 6.5, k, tint, (0.75, 0.72, 0.66), (0.5, 0.5, 0.52), ['dark', 'dim' if x == 4.5 else 'dark', 'dark', 'dark'], porch=False)

    # ---------- the playground ----------
    P = At(7.4, 0.1, -47.4)
    blue, red, sun = (0.2, 0.34, 0.5), (0.56, 0.16, 0.12), (0.7, 0.5, 0.12)
    for s in (-1, 1):
        for f in (-1, 1):
            tube('metal', (-2.6 + s * 1.6, 0, 2.0 + f * 0.75), (-2.6 + s * 1.6, 2.3, 2.0), 0.04, where=P, tint=blue)
        post(7.4 - 2.6 + s * 1.6, -45.4, 0.35)
    tube('metal', (-4.3, 2.3, 2.0), (-0.9, 2.3, 2.0), 0.045, where=P, tint=blue)
    for x, swing in ((-3.3, 0.5), (-1.9, 0.0)):
        a, b = np.array([x, 2.28, 2.0]), np.array([x, 0.55 + 0.2 * swing, 2.0 + swing])
        for d in (-0.22, 0.22):
            tube('metal', a + [d, 0, 0], b + [d, 0, 0], 0.012, sides=4, where=P, tint=(0.5, 0.5, 0.5))
        box('rubber', (0.5, 0.05, 0.2), b, P, rot=(0, -swing * 0.5, 0))
    # the slide
    for s in (-1, 1):
        tube('metal', (2.6 + s * 0.3, 0, -1.6), (2.6 + s * 0.3, 2.7, -1.5), 0.035, where=P, tint=red)
        tube('metal', (2.6 + s * 0.3, 1.85, -1.5), (2.6 + s * 0.3, 0.35, 1.5), 0.03, where=P, tint=red)
    for k in range(6):
        tube('metal', (2.3, 0.3 + k * 0.3, -1.58), (2.9, 0.3 + k * 0.3, -1.58), 0.025, where=P, tint=red)
    quad('metal', (2.3, 0.3, 1.5), (2.9, 0.3, 1.5), (2.9, 1.8, -1.5), (2.3, 1.8, -1.5), where=P, tint=(0.8, 0.8, 0.8))
    quad('metal', (2.3, 1.78, -1.5), (2.9, 1.78, -1.5), (2.9, 0.28, 1.5), (2.3, 0.28, 1.5), where=P, tint=(0.4, 0.4, 0.4))
    stop(10.0, -47.4, 0, 0.8, 3.2, 1)
    # the roundabout
    a = np.linspace(0, 2 * np.pi, 21)[:-1]
    disc = lambda r, y: np.stack([np.cos(a) * r - 2.4, np.full(20, y), np.sin(a) * r - 2.0], 1)
    put('metal', P(np.r_[disc(1.25, 0.3), [[-2.4, 0.32, -2.0]]]), np.r_[np.stack([np.cos(a), np.sin(a)], 1), [[0, 0]]], [[(i + 1) % 20, i, 20] for i in range(20)], sun)
    tube('metal', (-2.4, 0.14, -2.0), (-2.4, 0.3, -2.0), 1.25, sides=20, where=P, tint=np.array(sun) * 0.7)
    for t in a[::4]:
        x, z = np.cos(t) * 1.05 - 2.4, np.sin(t) * 1.05 - 2.0
        tube('metal', (x, 0.3, z), (x, 1.05, z), 0.025, where=P, tint=red)
        tube('metal', (x, 1.05, z), (-2.4, 1.05, -2.0), 0.022, where=P, tint=red)
    post(5.0, -49.3, 1.35)
    picket(3.2, -42.9, 5.6, -42.9)
    picket(8.8, -42.9, 12.0, -42.9)
    stop(4.4, -42.9, 0, 2.4, 0.12, 1)
    stop(10.4, -42.9, 0, 3.2, 0.12, 1)

    # ---------- Halden's field station ----------
    def tent(x, z, yaw, w, d, h, open_=False):
        T = At(x, 0.1, z, yaw)
        cloth, dim_ = np.array([0.5, 0.52, 0.5]), np.array([0.36, 0.38, 0.37])
        top = h + w * 0.3
        for s in (-1, 1):
            n = 4
            for k in range(n):
                z0, z1 = -d / 2 + d * k / n, -d / 2 + d * (k + 1) / n
                wall = [(s * w / 2, 0, z0), (s * w / 2, 0, z1), (s * w / 2, h, z1), (s * w / 2, h, z0)]
                roof_ = [(s * w / 2 * 1.04, h - 0.04, z0), (s * w / 2 * 1.04, h - 0.04, z1), (0, top - 0.05 * np.sin(k), z1), (0, top - 0.05 * np.sin(k - 1), z0)]
                for q in (wall, roof_):
                    quad('gloss', *(q[::-1] if s > 0 else q), where=T, tint=cloth if q is roof_ else dim_)
        for f in (-1, 1):
            gap = 0.75 if open_ and f > 0 else 0
            for s in (-1, 1):
                q = [(s * w / 2, 0, f * d / 2), (s * gap, 0, f * d / 2 + f * 0.12 * (gap > 0)), (s * gap * 0.4, 2.1, f * d / 2), (s * w / 2, h, f * d / 2)]
                quad('gloss', *(q if (s < 0) == (f > 0) else q[::-1]), where=T, tint=dim_)
                q = [(s * w / 2, h, f * d / 2), (s * gap * 0.4, 2.1, f * d / 2), (0, 2.1, f * d / 2), (0, top, f * d / 2)]
                quad('gloss', *(q if (s < 0) == (f > 0) else q[::-1]), where=T, tint=dim_)
            if gap:
                quad('dim', (-0.8, 0.03, f * d / 2 - 0.12), (0.8, 0.03, f * d / 2 - 0.12), (0.8, 2.12, f * d / 2 - 0.12), (-0.8, 2.12, f * d / 2 - 0.12), where=T, tint=(1, 1, 1))
        # a green band, as on their van
        for s in (-1, 1):
            box('gloss', (0.02, 0.24, d), (s * (w / 2 + 0.012), 1.5, 0), T, tint=(0.1, 0.34, 0.3))
        stop(x, z, yaw, w, d)

    tent(17.4, -48.4, 0.05, 5.0, 7.0, 2.2, True)
    tent(24.0, -49.4, -0.1, 4.0, 5.6, 2.0)
    doors.append([17.6, -44.0, 0.05, 'ward'])
    sign(3, 2.6, 0.5, 17.6, 2.75, -44.72, 0.05)
    for x, z, yaw in ((13.6, -44.2, 0.7), (21.0, -43.8, -0.6)):
        tube('metal', (x, 0, z), (x, 4.6, z), 0.06, tint=(0.5, 0.5, 0.45))
        for s in (-1, 1):
            tube('metal', (x, 0.9, z), (x + s * 0.7, 0.05, z + 0.4), 0.03, tint=(0.5, 0.5, 0.45))
        box('metal', (1.1, 0.4, 0.16), (x, 4.6, z), rot=(yaw, 0.5, 0), tint=(0.3, 0.3, 0.3))
        box('bulb', (0.95, 0.28, 0.04), (x + np.sin(yaw) * 0.1, 4.55, z + np.cos(yaw) * 0.1), rot=(yaw, 0.5, 0))
        post(x, z, 0.35)
    for x, z, yaw, h in ((21.2, -46.0, 0.2, 0.7), (21.4, -46.9, -0.1, 0.7), (21.25, -46.35, 0.5, 1.3), (13.8, -46.4, 0.1, 0.7)):
        box('paint', (0.95, 0.62, 0.7), (x, h - 0.28, z), rot=(yaw, 0, 0), tint=(0.62, 0.64, 0.6))
        box('paint', (0.97, 0.1, 0.72), (x, h - 0.28, z), rot=(yaw, 0, 0), tint=(0.1, 0.34, 0.3))
    stop(21.3, -46.4, 0, 1.2, 1.8, 1)
    stop(13.8, -46.4, 0.1, 1.0, 0.8, 1)
    G = At(26.6, 0.1, -45.0, 0.4)
    box('metal', (1.7, 1.1, 0.9), (0, 0.7, 0), G, tint=(0.5, 0.42, 0.14))
    for s in (-1, 1):
        box('rubber', (0.3, 0.3, 1.0), (s * 0.6, 0.16, 0), G)
    stop(26.6, -45.0, 0.4, 1.8, 1.0, 1)
    for x0, x1 in ((12.6, 15.6), (19.4, 27.6)):
        for y in (0.6, 0.95):
            box('tape', (x1 - x0, 0.12, 0.02), ((x0 + x1) / 2, y, -42.9), scale=0.5)
        for x in np.linspace(x0, x1, 3):
            tube('metal', (x, 0, -42.9), (x, 1.1, -42.9), 0.025, tint=(0.5, 0.5, 0.5))
        stop((x0 + x1) / 2, -42.9, 0, x1 - x0, 0.1, 1)

    # ---------- the road itself ----------
    for i, x in enumerate((-33.0, -20.0, -6.4, 12.4, 28.0)):
        pole(x, -42.0, i in (2, 4))
        post(x, -42.0, 0.18)
    for x, z, yaw, tint in ((-2.6, -36.1, 1.15, (0.5, 0.46, 0.38)), (18.6, -39.2, -0.2, (0.42, 0.14, 0.12)), (-30.6, -37.4, 0.35, (0.3, 0.34, 0.4)), (27.8, -36.0, 2.8, (0.6, 0.6, 0.56))):
        car(x, z, yaw, tint)
        stop(x, z, yaw, 4.3, 1.8, 1)
    # a bus shelter
    B = At(2.0, 0.12, -33.2, np.pi)
    for s in (-1, 1):
        box('metal', (0.08, 2.3, 0.08), (s * 1.5, 1.15, -0.55), B, tint=(0.35, 0.38, 0.38))
        box('glass', (0.03, 1.6, 1.0), (s * 1.5, 1.2, 0), B)
    box('glass', (3.0, 1.6, 0.03), (0, 1.2, -0.55), B)
    box('metal', (3.3, 0.08, 1.4), (0, 2.34, 0), B, tint=(0.35, 0.38, 0.38))
    box('wood', (2.4, 0.06, 0.36), (0, 0.48, -0.3), B, tint=(0.6, 0.5, 0.42), grain=1)
    stop(2.0, -32.75, 0, 3.1, 0.5)
    # behind the first houses: sheds, washing nobody took in, somebody's beans
    X = At(-15.6, 0, -29.6, 0.15)
    box('wood', (2.6, 2.1, 2.2), (0, 1.1, 0), X, tint=(0.52, 0.44, 0.38), grain=1)
    box('roof', (3.0, 0.1, 2.7), (0, 2.25, 0), X, rot=(0, 0.14, 0), tint=(0.5, 0.45, 0.42))
    stop(-15.6, -29.6, 0.15, 2.7, 2.3)
    for x in (-9.8, -5.2):
        tube('wood', (x, 0, -29.8), (x, 2.0, -29.8), 0.045, tint=(0.6, 0.55, 0.5))
        post(x, -29.8, 0.1)
    tube('rubber', (-9.8, 1.95, -29.8), (-5.2, 1.95, -29.8), 0.008, sides=3)
    for k, (x, w, h, c) in enumerate(((-9.0, 1.1, 1.3, (0.7, 0.68, 0.62)), (-7.6, 0.7, 0.8, (0.5, 0.16, 0.14)), (-6.5, 0.9, 1.1, (0.24, 0.32, 0.44)))):
        for f in (1, -1):
            q = [(x - w / 2, 1.94 - h, -29.8 + 0.06 * f), (x + w / 2, 1.9 - h, -29.8 - 0.04 * f), (x + w / 2, 1.94, -29.8), (x - w / 2, 1.94, -29.8)]
            quad('gloss', *(q if f > 0 else q[::-1]), tint=c)
    for k in range(3):
        box('wood', (3.0, 0.24, 0.9), (10.2, 0.18, -28.6 - k * 1.25), tint=(0.42, 0.34, 0.28))
        for x in np.arange(8.95, 11.6, 0.36):
            tube('wood', (x, 0.2, -28.6 - k * 1.25), (x + rng.normal(0, 0.05), 1.2, -28.6 - k * 1.25), 0.012, sides=4, tint=(0.5, 0.55, 0.34))
    stop(10.2, -29.85, 0, 3.1, 3.4, 1)
    for x, z, s, seed in ((-21.6, -29.0, 1.1, 41), (16.4, -28.4, 1.25, 52), (1.2, -44.6, 1.0, 63), (12.4, -52.6, 1.3, 74), (-7.0, -54.2, 1.1, 85), (28.6, -29.6, 1.2, 96)):
        tree(x, z, s, seed)
        post(x, z, 0.26)
    bin_(-0.2, -42.2, 0.2, (0.18, 0.28, 0.2))
    bin_(-20.0, -33.2, -0.4, (0.2, 0.22, 0.3), True)
    # the water tower: seen from everywhere on a clear night
    for sx in (-1, 1):
        for sz in (-1, 1):
            tube('metal', (12.6 + sx * 1.9, 0, -59 + sz * 1.9), (12.6 + sx * 1.2, 9.4, -59 + sz * 1.2), 0.12, 0.09, tint=(0.42, 0.36, 0.32))
        for y in (3.2, 6.4):
            r = 1.9 - 0.7 * y / 9.4
            tube('metal', (12.6 - r, y, -59 + sx * r), (12.6 + r, y + 0.4 * sx, -59 + sx * r), 0.05, tint=(0.42, 0.36, 0.32))
    tube('metal', (12.6, 9.4, -59), (12.6, 12.6, -59), 2.3, 2.3, 20, tint=(0.52, 0.44, 0.38))
    tube('roof', (12.6, 12.6, -59), (12.6, 13.7, -59), 2.45, 0.1, 20, tint=(0.4, 0.38, 0.36))
    tube('metal', (12.6, 9.35, -59), (12.6, 9.4, -59), 0.2, 2.3, 20, tint=(0.4, 0.34, 0.3))

    # ---------- the signs ----------
    n, W, Hh = len(SIGNS), 512, 128
    art = np.zeros((Hh * n, W, 3), np.float32)
    looks = [((0.1, 0.16, 0.62), (0.75, 0.9, 1)), ((0.1, 0.12, 0.5), (0.6, 0.86, 1)), ((0.03, 0.03, 0.03), (0.3, 0.55, 1)), ((0.28, 0.33, 0.1), (0.85, 0.95, 0.9))]
    for i, (words, (back, ink)) in enumerate(zip(SIGNS, looks)):
        part = np.full((Hh, W, 3), np.array(back) * 255, np.uint8)
        size = 3.4 if len(words) < 9 else 1.75
        (w, h), _ = cv2.getTextSize(words, cv2.FONT_HERSHEY_DUPLEX, size, 9 if size > 2 else 5)
        cv2.putText(part, words, ((W - w) // 2, (Hh + h) // 2), cv2.FONT_HERSHEY_DUPLEX, size, [c * 255 for c in ink], 9 if size > 2 else 5, cv2.LINE_AA)
        part = part.astype(np.float32) / 255
        part *= 0.75 + 0.35 * cv2.resize(np.random.default_rng(i).random((8, 32)).astype(np.float32), (W, Hh), interpolation=cv2.INTER_CUBIC)[..., None]
        art[i * Hh : (i + 1) * Hh] = part
    cv2.imwrite(D + 's-sign.webp', (art * 255).clip(0, 255).astype(np.uint8), [cv2.IMWRITE_WEBP_QUALITY, 84])

    # ---------- what the game needs to know ----------
    spots += [['the fuel pump', -28.6, -45.9, 1.1], ['the car boot', -24.1, -44.5, 0.8], ['the market stall', -13.5, -44.4, 0.9], ['the baskets', -9.7, -49.1, 0.9], ['the handcart', -15.0, -47.1, 0.9], ['the medical crates', 20.3, -46.4, 0.8], ['the shed', -14.0, -31.1, 0.9], ['the wreck', 18.4, -37.7, 0.8], ['under the slide', 9.1, -47.0, 0.4]]
    names = dict(solid=solid, round=round_, doors=[[round(float(x), 2), round(float(z), 2), round(float(o), 2), r] for x, z, o, r in doors], spots=spots)
    lines = ',\n'.join(f'  {k}: {json.dumps(v)}' for k, v in names.items())
    open(ROOT + 'pi-web/public/js/quarter.js', 'w').write(
        '// Written by art/quarter.py. solid: x, z, heading, width, depth, low. round: x, z, radius. doors: x, z, heading, room. spots: name, x, z, height.\n'
        f'export const QUARTER = {{\n{lines},\n}};\n'
    )
