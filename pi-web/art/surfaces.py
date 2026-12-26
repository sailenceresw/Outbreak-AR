"""Paints every surface of the street: colour and bumps, all repeating without a seam.

Stains, drips and puddles are not painted here. They would show up again every metre, so the game's
shader lays them down across the whole street instead (public/js/surface.js).
Run after street.py, then squeeze.py.
"""

import cv2
import numpy as np
from scipy.spatial import cKDTree

from paths import ROOT

OUT = ROOT + 'pi-web/public/models/'


def ease(low, high, v):
    t = np.clip((v - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


class Tile:
    """A square of repeating noise, n pixels wide."""

    def __init__(self, n):
        self.n = n
        self.y, self.x = np.mgrid[0:n, 0:n].astype(np.float32) / n

    def value(self, fx, fy, seed, warp=0):
        grid = np.random.default_rng(seed).random((fy, fx)).astype(np.float32)
        u, v = (self.x + warp) * fx, (self.y + warp) * fy
        i, j = np.floor(u).astype(int), np.floor(v).astype(int)
        a, b = u - i, v - j
        a, b = a * a * a * (a * (a * 6 - 15) + 10), b * b * b * (b * (b * 6 - 15) + 10)
        at = lambda p, q: grid[(j + q) % fy, (i + p) % fx]
        return (at(0, 0) * (1 - a) + at(1, 0) * a) * (1 - b) + (at(0, 1) * (1 - a) + at(1, 1) * a) * b

    def noise(self, fx, fy, seed, octaves=4, warp=0):
        total, weight = 0, 0
        for o in range(octaves):
            if max(fx, fy) << o > self.n:
                break
            total = total + self.value(fx << o, fy << o, seed * 31 + o, warp) * 0.5**o
            weight += 0.5**o
        return total / weight

    def cells(self, count, seed, warp=0):
        """For each pixel: distance to the nearest grain, to the edge between grains, and the grain's own number."""
        points = np.random.default_rng(seed).random((count, 2))
        at = np.stack([(self.x + warp) % 1, (self.y + warp) % 1], -1).reshape(-1, 2).astype(np.float64) % 1
        far, who = cKDTree(points, boxsize=1).query(at, k=2, workers=-1)
        size = 1 / np.sqrt(count)
        shape = (self.n, self.n)
        own = np.random.default_rng(seed + 1).random(count)
        return (far[:, 0] / size).reshape(shape), ((far[:, 1] - far[:, 0]) / size).reshape(shape), own[who[:, 0]].reshape(shape)


def tint(v, colour):
    return v[..., None] * np.array(colour, np.float32)


def over(under, colour, k):
    return under + (np.array(colour, np.float32) - under) * np.clip(k, 0, 1)[..., None]


def save(name, colour, high, depth, wide=512, bumps=256, quality=82):
    """depth is how tall the bumps are, in widths of the picture."""
    n = high.shape[0]
    high = cv2.GaussianBlur(np.tile(high.astype(np.float32), (3, 3))[n - 8 : 2 * n + 8, n - 8 : 2 * n + 8], (0, 0), n / bumps * 0.45)[8:-8, 8:-8]
    gx = (np.roll(high, -1, 1) - np.roll(high, 1, 1)) * n / 2 * depth
    gy = (np.roll(high, -1, 0) - np.roll(high, 1, 0)) * n / 2 * depth
    normal = np.dstack([-gx, gy, np.ones_like(high)])
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    to = lambda v, size: cv2.resize((np.clip(v[..., ::-1], 0, 1) * 255).round().astype(np.uint8), (size, size), interpolation=cv2.INTER_AREA)
    cv2.imwrite(OUT + f's-{name}.webp', to(colour, wide), [cv2.IMWRITE_WEBP_QUALITY, quality])
    cv2.imwrite(OUT + f's-{name}-n.webp', to(normal * 0.5 + 0.5, bumps), [cv2.IMWRITE_WEBP_QUALITY, 84])


def cracks(t, count, seed, wide, broken):
    """Thin wandering cracks along the edges of big cells, broken off where the ground held."""
    warp = (t.noise(5, 5, seed + 3, 5) - 0.5) * 0.16 + (t.noise(40, 40, seed + 4, 3) - 0.5) * 0.012
    _, edge, _ = t.cells(count, seed, warp)
    held = ease(broken, broken + 0.12, t.noise(3, 3, seed + 5, 3))
    return (1 - ease(wide * 0.35, wide, edge)) * held


def asphalt():  # 3.6 m across: stones in tar, worn by tyres, with one old repair
    t = Tile(1024)
    far, edge, own = t.cells(52000, 1)
    stone = ease(0.05, 0.5, edge)
    worn = t.noise(2, 2, 2, 4)
    dust = t.noise(9, 9, 3, 5)
    c = tint(0.13 + own * 0.12 * stone + (own > 0.93) * stone * 0.14 + dust * 0.07 + worn * 0.06, (1, 0.985, 0.96))
    crack = cracks(t, 14, 11, 0.022, 0.46)
    fine = cracks(t, 90, 17, 0.03, 0.62)
    c = over(c, (0.022, 0.022, 0.024), crack * 0.92)
    c = over(c, (0.05, 0.048, 0.046), fine * 0.6)
    c = over(c, (0.055, 0.055, 0.06), ease(0.6, 0.68, t.noise(4, 4, 5, 5)) * 0.45)
    save('asphalt', c, (1 - far) * 0.35 * (0.5 + own * 0.5) - crack * 1.3 - fine * 0.5 + dust * 0.5, 0.004, 1024, 512, 76)


def stone():  # one paving slab, 2 m, cast concrete with an open joint
    t = Tile(1024)
    wobble = (t.noise(30, 30, 1, 3) - 0.5) * 0.006
    rim = np.minimum(np.minimum(t.x, 1 - t.x), np.minimum(t.y, 1 - t.y)) + wobble
    joint = ease(0.004, 0.009, rim)
    far, _, own = t.cells(26000, 3)
    pits = ease(0.32, 0.1, far) * (own > 0.8)
    cloud, fine = t.noise(3, 3, 5, 6), t.noise(120, 120, 6, 3)
    c = tint(0.24 + cloud * 0.2 + fine * 0.07, (1, 0.975, 0.93))
    crack = cracks(t, 4, 23, 0.008, 0.5)
    c = over(c, (0.06, 0.055, 0.05), pits * 0.5)
    c = over(c, (0.05, 0.047, 0.042), crack * 0.8)
    c = over(c, (0.1, 0.105, 0.07), ease(0.045, 0.0, rim) * ease(0.35, 0.7, t.noise(14, 14, 8, 4)) * 0.85)
    c = over(c, (0.035, 0.034, 0.03), 1 - joint)
    save('stone', c, joint * 1.6 + fine * 0.3 - pits * 0.45 - crack * 0.6 + cloud * 0.6, 0.0035, 1024, 512, 76)


def siding():  # eight painted boards to the metre
    t = Tile(1024)
    board = np.floor(t.y * 8)
    b = (t.y * 8) % 1
    own = np.random.default_rng(4).random(8)[board.astype(int)]
    grain = t.noise(3, 90, 5, 4, (own * 7) % 1)
    lip = ease(0.0, 0.07, b)
    chalk = t.noise(6, 6, 7, 5)
    worn = ease(0.63, 0.7, t.noise(5, 40, 8, 4) * 0.55 + t.noise(26, 60, 9, 3) * 0.45 + (1 - lip) * 0.05)
    c = tint(0.56 + own * 0.1 + chalk * 0.16 - grain * 0.06, (1, 0.985, 0.95))
    c = over(c, (0.27, 0.235, 0.2), worn * (0.6 + grain * 0.4))
    c *= (0.28 + 0.72 * lip)[..., None] * (0.93 + 0.07 * ease(0.1, 0.9, b))[..., None]
    nail = (np.hypot(((t.x * 2) % 1 - 0.5) / 2, (b - 0.82) / 8) < 0.0035).astype(np.float32)
    c = over(c, (0.2, 0.13, 0.09), nail)
    save('siding', c, lip * 1.1 + b * 1.3 - worn * 0.12 + grain * 0.12, 0.008, 512, 512, 82)


def brick():  # twelve courses to the metre, every brick fired a little differently
    t = Tile(1024)
    warp = (t.noise(36, 36, 1, 3) - 0.5) * 0.007
    u, v = t.x + warp, t.y + warp
    row = np.floor(v * 12) % 12
    shift = u * 6 + (row % 2) * 0.5
    bx, by = shift % 1, (v * 12) % 1
    pick = (row * 6 + np.floor(shift) % 6).astype(int)
    r = np.random.default_rng(6)
    tone, heat, lean = r.random(72)[pick], r.random(72)[pick], (r.random(72) - 0.5)[pick]
    face = np.minimum(np.minimum(bx, 1 - bx) * 2.0, np.minimum(by, 1 - by))
    solid = ease(0.045, 0.12, face + (t.noise(90, 90, 7, 2) - 0.5) * 0.05)
    sand = t.noise(150, 150, 8, 2)
    c = tint(0.6 + tone * 0.35, (0.46, 0.235, 0.17))
    c = over(c, (0.17, 0.115, 0.11), ease(0.7, 1, heat) * 0.75)
    c = over(c, (0.42, 0.29, 0.21), ease(0.25, 0, heat) * 0.6)
    c *= (0.78 + sand * 0.42)[..., None]
    c = over(c, (0.33, 0.31, 0.28), (1 - solid) * (0.7 + sand * 0.3))
    c = over(c, (0.45, 0.43, 0.4), ease(0.66, 0.78, t.noise(7, 9, 9, 5)) * 0.25)
    save('brick', c, solid * (1.1 + lean * 0.5) + sand * 0.22, 0.007, 512, 512, 80)


def roof():
    t = Tile(512)
    row = np.floor(t.y * 10)
    shift = t.x * 8 + (row % 2) * 0.5
    bx, by = shift % 1, (t.y * 10) % 1
    tone = np.random.default_rng(3).random(80)[(row * 8 + np.floor(shift) % 8).astype(int)]
    grit = t.noise(170, 170, 4, 2)
    gap = 1 - ease(0, 0.05, bx) * ease(1, 0.95, bx) * ease(0, 0.1, by)
    c = tint(0.24 + tone * 0.18 + grit * 0.18, (0.95, 0.95, 1)) * (1 - gap * 0.75)[..., None]
    c = over(c, (0.12, 0.15, 0.08), ease(0.58, 0.72, t.noise(4, 4, 6, 5)) * 0.6)
    save('roof', c, by * -0.9 + (1 - gap) * 0.7 + grit * 0.35, 0.009, 512, 256, 80)


def wood():
    t = Tile(512)
    bend = (t.noise(2, 5, 1, 4) - 0.5) * 0.12
    ring = 0.5 + 0.5 * np.cos((t.y + bend) * np.pi * 2 * 14 + t.noise(2, 8, 3, 3) * 9)
    fibre = t.noise(5, 150, 4, 3)
    split = ease(0.74, 0.8, t.noise(3, 70, 5, 3))
    c = tint(0.26 + fibre * 0.26 + ring * 0.09, (0.86, 0.74, 0.62))
    c = over(c, (0.05, 0.04, 0.035), split * 0.85)
    save('wood', c, fibre * 0.6 + ring * 0.2 - split * 1.2, 0.006, 512, 256, 80)


def paint():  # old gloss on trim, lifting in flakes
    t = Tile(512)
    fibre = t.noise(4, 110, 1, 3)
    flake = ease(0.635, 0.665, t.noise(6, 22, 2, 4) * 0.6 + t.noise(40, 60, 3, 3) * 0.4)
    lift = ease(0.6, 0.635, t.noise(6, 22, 2, 4) * 0.6 + t.noise(40, 60, 3, 3) * 0.4) - flake
    c = tint(0.6 + t.noise(5, 5, 4, 5) * 0.2 - fibre * 0.05, (1, 0.985, 0.94))
    c = over(c, (0.27, 0.225, 0.18), flake * (0.65 + fibre * 0.35))
    c = c * (1 - lift * 0.25)[..., None]
    save('paint', c, (1 - flake) * 0.6 + lift * 0.4 + fibre * flake * 0.4, 0.004, 512, 256, 80)


def grass():
    t = Tile(1024)
    rng = np.random.default_rng(5)
    c = (tint(0.09 + t.noise(6, 6, 1, 5) * 0.12, (1, 0.82, 0.62)) * 255).astype(np.float32)
    high = np.zeros((1024, 1024), np.float32)
    dead = t.noise(3, 3, 2, 4)
    # thousands of short blades, dry over living, drawn at every side so the edges meet
    for i in range(26000):
        x, y = rng.random(2) * 1024
        if dead[int(y), int(x)] > 0.56 and rng.random() < 0.75:
            continue
        a, long = rng.normal(-1.57, 0.75), rng.uniform(14, 44)
        dry = rng.random() < 0.45
        k = 0.45 + 0.55 * i / 26000
        shade = np.array((0.34, 0.29, 0.16) if dry else (0.13, 0.2, 0.07)) * rng.uniform(0.7, 1.35) * k * 255
        p = np.array([[x, y], [x + np.cos(a) * long * 0.55, y + np.sin(a) * long * 0.55], [x + np.cos(a + 0.4) * long, y + np.sin(a + 0.4) * long]])
        for ox in (-1024, 0, 1024) if x < 60 or x > 964 else (0,):
            for oy in (-1024, 0, 1024) if y < 60 or y > 964 else (0,):
                line = [((p + (ox, oy)) * 16).astype(np.int32)]
                cv2.polylines(c, line, False, shade.tolist(), 2, cv2.LINE_AA, 4)
                cv2.polylines(high, line, False, float(k), 2, cv2.LINE_AA, 4)
    save('grass', c / 255, high, 0.006, 512, 256, 80)


def metal():
    t = Tile(512)
    fine = t.noise(90, 90, 1, 3)
    spread = t.noise(4, 4, 2, 6) * 0.7 + fine * 0.3
    rust = ease(0.54, 0.62, spread)
    c = tint(0.5 + fine * 0.12 + t.noise(5, 5, 4, 4) * 0.12, (1, 1, 1.01))
    c = over(c, (0.33, 0.27, 0.22), ease(0.5, 0.56, spread) * 0.6)
    c = over(c, (0.2, 0.095, 0.05), rust)
    c = over(c, (0.36, 0.17, 0.07), rust * ease(0.45, 0.75, fine) * 0.8)
    save('metal', c, fine * 0.25 + rust * (0.4 + fine * 0.8), 0.004, 512, 256, 82)


def bark():
    t = Tile(512)
    ridge = 1 - np.abs(t.noise(20, 5, 1, 5, (t.noise(4, 4, 2, 3) - 0.5) * 0.1) * 2 - 1)
    ridge = ease(0.35, 1, ridge)
    c = tint(0.07 + ridge * 0.24 + t.noise(80, 60, 3, 2) * 0.07, (1, 0.89, 0.77))
    save('bark', c, ridge * 1.3, 0.014, 512, 256, 78)


def door():  # four sunk panels, a brass handle and a letterbox
    t = Tile(512)
    y = 1 - t.y
    fibre = t.noise(130, 4, 1, 3)
    dark, light, sunk = np.zeros_like(y), np.zeros_like(y), np.zeros_like(y)
    for x0, x1, y0, y1 in ((0.13, 0.46, 0.08, 0.42), (0.54, 0.87, 0.08, 0.42), (0.13, 0.46, 0.52, 0.93), (0.54, 0.87, 0.52, 0.93)):
        inside = np.minimum(np.minimum(t.x - x0, x1 - t.x) * 1.0, np.minimum(y - y0, y1 - y) * 2.1)
        sunk = np.maximum(sunk, ease(0, 0.025, inside) - 0.7 * ease(0.045, 0.075, inside))
        dark = np.maximum(dark, ease(0, 0.006, inside) * ease(0.03, 0.012, inside))
    c = tint(0.4 + fibre * 0.14 + t.noise(4, 4, 3, 5) * 0.14, (0.8, 0.6, 0.5))
    c = c * (1 - dark * 0.6)[..., None]
    c = over(c, (0.17, 0.12, 0.09), ease(0.62, 0.7, t.noise(40, 8, 5, 4) * 0.6 + t.noise(60, 60, 6, 2) * 0.4) * 0.8)
    c = c * (0.45 + 0.55 * ease(0, 0.18, y))[..., None]
    brass = ease(0.031, 0.026, np.hypot(t.x - 0.915, (y - 0.47) * 2.1))
    slot = ease(0, 0.006, np.minimum(np.minimum(t.x - 0.38, 0.62 - t.x), np.minimum(y - 0.458, 0.488 - y) * 2.1))
    c = over(c, (0.5, 0.36, 0.17), np.maximum(brass, slot))
    c = over(c, (0.12, 0.08, 0.04), slot * (np.abs(y - 0.462) < 0.003))
    save('door', c, -sunk * 1.2 + fibre * 0.12 + brass * 1.4 + slot * 0.5, 0.012, 512, 256, 84)


def tape():
    t = Tile(512)
    stripe = ease(0.0, 0.02, np.abs(((t.x + t.y) * 6) % 1 - 0.5) - 0.25 + 0.01)
    dirt = t.noise(6, 6, 1, 5)
    c = over(tint(np.ones_like(t.x), (0.78, 0.5, 0.05)), (0.035, 0.033, 0.03), stripe)
    c = c * (0.55 + dirt * 0.7)[..., None]
    c = over(c, (0.27, 0.24, 0.2), ease(0.63, 0.68, t.noise(30, 30, 3, 4)) * 0.8)
    save('tape', c, t.noise(60, 60, 4, 2) * 0.3, 0.003, 256, 256, 80)


def plaster():  # painted walls, rubbed and hairline-cracked
    t = Tile(512)
    trowel, fine = t.noise(5, 5, 1, 6), t.noise(110, 110, 2, 2)
    line = cracks(t, 7, 9, 0.007, 0.56)
    c = tint(0.68 + trowel * 0.2 + fine * 0.05, (1, 0.985, 0.96))
    bare = ease(0.77, 0.79, t.noise(6, 6, 4, 5))
    c = over(c, (0.5, 0.46, 0.4), bare * 0.7)
    c = over(c, (0.2, 0.18, 0.16), line * 0.6)
    save('plaster', c, trowel * 0.9 + fine * 0.12 - bare * 0.25 - line * 0.6, 0.004, 512, 256, 80)


def floor():  # boards, six to the metre and a bit
    t = Tile(512)
    row = np.floor(t.x * 6).astype(int)
    b = (t.x * 6) % 1
    own = np.random.default_rng(2).random(6)[row]
    end = ease(0.0, 0.006, np.abs(((t.y + own * 3.7) % 1) - 0.5) - 0.0)
    gap = ease(0, 0.045, b) * ease(1, 0.955, b) * end
    fibre = t.noise(120, 4, 3, 4, 0)
    worn = t.noise(3, 3, 5, 5)
    c = tint(0.34 + own * 0.16 + fibre * 0.2 + worn * 0.12, (0.95, 0.72, 0.52))
    c = c * (0.2 + 0.8 * gap)[..., None]
    save('floor', c, gap * 0.9 + fibre * 0.25, 0.005, 512, 256, 80)


def tile():  # square floor tiles, some chipped
    t = Tile(512)
    bx, by = (t.x * 4) % 1, (t.y * 4) % 1
    pick = np.random.default_rng(7).random((4, 4))[np.floor(t.y * 4).astype(int), np.floor(t.x * 4).astype(int)]
    rim = np.minimum(np.minimum(bx, 1 - bx), np.minimum(by, 1 - by)) + (t.noise(50, 50, 3, 3) - 0.5) * 0.02
    face = ease(0.018, 0.035, rim)
    smear = t.noise(4, 4, 5, 6)
    c = tint(0.55 + pick * 0.12 + smear * 0.2, (1, 0.99, 0.95))
    c = over(c, (0.25, 0.23, 0.2), ease(0.6, 0.75, smear) * 0.45)
    c = over(c, (0.13, 0.12, 0.1), 1 - face)
    save('tile', c, face * 1.1 + smear * 0.1, 0.005, 512, 256, 80)


def cloth():
    t = Tile(256)
    weave = 0.5 + 0.25 * np.sin(t.x * np.pi * 2 * 64) + 0.25 * np.sin(t.y * np.pi * 2 * 64)
    fold = t.noise(4, 4, 1, 5)
    c = tint(0.62 + weave * 0.16 + fold * 0.22, (1, 1, 1))
    c = over(c, (0.2, 0.16, 0.12), ease(0.62, 0.75, t.noise(5, 5, 3, 4)) * 0.4)
    save('cloth', c, fold * 2.6 + weave * 0.12, 0.012, 256, 256, 80)


if __name__ == '__main__':
    for paint_one in (asphalt, stone, siding, brick, roof, wood, paint, grass, metal, bark, door, tape, plaster, floor, tile, cloth):
        paint_one()
        print(paint_one.__name__)
