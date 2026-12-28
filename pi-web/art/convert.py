import sys
from paths import OUT, ROOT
import os
import bpy
import cv2
import numpy as np
from PIL import Image
from rig import *
from cast import CAST
from human import fbm, ease

name = sys.argv[1]
C = CAST[name]
arm, table, rest, yup, M, owner = load(C['file'], C.get('fingers', False))
if C.get('fingers'):
    BONES = BONES + FINGERS
    PARENT.update({f: finger_parent(f) for f in FINGERS})
arm.data.pose_position = 'REST'
bpy.context.view_layer.update()
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
total = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in meshes)
# where each source picture goes in the one picture this body uses: (x, y, width, height), y down
S = C['size']
slots = {'all': (0, 0, 1, 1), 'body': (0, 0, 0.5, 1), 'head': (0.5, 0, 0.5, 0.56), 'hair': (0.5, 0.56, 0.5, 0.44), 'extra': (0.5, 0.97, 0.2, 0.03)}
slots.update(C.get('slots', {}))
kinds = {k: v for k, v in C['parts'].items()}
V, N, U, W, F, K = [], [], [], [], [], []
base = 0
for o in meshes:
    d = o.modifiers.new('d', 'DECIMATE')
    d.ratio = min(1, C['tris'] / total)
    d.use_collapse_triangulate = True
    m = bpy.data.meshes.new_from_object(
        o.evaluated_get(bpy.context.evaluated_depsgraph_get()), preserve_all_data_layers=True, depsgraph=bpy.context.evaluated_depsgraph_get()
    )
    m.calc_loop_triangles()
    L = np.empty(len(m.loop_triangles) * 3, int)
    m.loop_triangles.foreach_get('loops', L)
    mi = np.empty(len(m.loop_triangles), int)
    m.loop_triangles.foreach_get('material_index', mi)
    vi = np.empty(len(m.loops), int)
    m.loops.foreach_get('vertex_index', vi)
    uv = np.empty(len(m.loops) * 2)
    m.uv_layers[0].data.foreach_get('uv', uv)
    uv = uv.reshape(-1, 2) % 1.00001
    co = np.empty(len(m.vertices) * 3)
    m.vertices.foreach_get('co', co)
    mw = np.array(o.matrix_world)
    co = co.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]
    nn = np.empty(len(m.loops) * 3)
    m.corner_normals.foreach_get('vector', nn)
    nn = nn.reshape(-1, 3) @ np.linalg.inv(mw[:3, :3])
    w = np.zeros((len(co), len(BONES)))
    gi = [BONES.index(owner(g.name)) for g in o.vertex_groups]
    for v in m.vertices:
        for g in v.groups:
            w[v.index, gi[g.group]] += g.weight
    mats = [s.material.name if s.material else '' for s in o.material_slots]
    part = np.repeat(mi, 3)
    for k in np.unique(mi):
        if mats[k] not in kinds:
            print('no picture for', mats[k])
            continue
        kind = kinds[mats[k]][2]
        x, y, sw, sh = slots[kind]
        l = L[part == k]
        u = uv[l].copy()
        u[:, 0] = x + u[:, 0] * sw
        u[:, 1] = 1 - (y + (1 - u[:, 1]) * sh)
        key = np.c_[vi[l], (u * 16384).round(), (nn[l] * 40 / np.linalg.norm(nn[l], axis=1, keepdims=True)).round()].astype(int)
        q, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
        inv = inv.ravel()
        V.append(co[vi[l][first]] @ yup.T)
        N.append(nn[l][first] @ yup.T)
        U.append(u[first])
        W.append(w[vi[l][first]])
        F.append(inv.reshape(-1, 3) + base)
        K.append(np.full(len(inv) // 3, kind == 'hair'))
        base += len(q)
V, N, U, W, F, K = map(np.concatenate, (V, N, U, W, F, K))
N = np.nan_to_num(N, nan=0.577)
if C.get('clean'):
    # the uniform's cap, collar tabs and medals carry insignia nobody should have to see: those pieces go
    c = U[F].mean(1) * [1600, -1600] + [0, 1600]
    gone = np.zeros(len(F), bool)
    for x0, y0, x1, y1 in ((545, 0, 1048, 262), (715, 185, 918, 345), (980, 0, 1368, 192), (580, 200, 728, 425), (675, 345, 805, 428)):
        gone |= (c[:, 0] > x0) & (c[:, 0] < x1) & (c[:, 1] > y0) & (c[:, 1] < y1)
    F, K = F[~gone], K[~gone]
N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
floor = V[:, 1].min()
V[:, 1] -= floor
R = np.array([rest[b] for b in BONES])
R[:, 1] -= floor
mid = np.array([R[0][0], 0, R[0][2]])
V -= mid
R -= mid
EY = np.array([rest[e] - [0, floor, 0] - mid if e in rest else R[BONES.index('head')] + [x, 0.07, 0.09] for e, x in (('eyeL', 0.032), ('eyeR', -0.032))])
W /= np.maximum(W.sum(1, keepdims=True), 1e-6)
if C.get('fingers') and K.any():
    # hair is a pile of flat strips: lit as the round shape they make together, not one card at a time
    h = np.unique(F[K])
    N[h] = V[h] - (V[h].min(0) + V[h].max(0)) / 2
    N[h] /= np.maximum(np.linalg.norm(N[h], axis=1, keepdims=True), 1e-9)
F = F[np.argsort(K, kind='stable')]


# ---------- pictures ----------
def read(path, w, h, alpha=False):
    # OpenCV has never learnt TGA
    im = np.array(Image.open(path))[..., [2, 1, 0, 3][: len(Image.open(path).getbands())]] if path.endswith('.tga') else cv2.imread(path, cv2.IMREAD_UNCHANGED)
    im = im if im.ndim == 3 else cv2.cvtColor(im, cv2.COLOR_GRAY2BGR)
    im = cv2.resize(im, (w, h), interpolation=cv2.INTER_AREA)
    return im.astype(np.float32) / 255


def grid(h, w, seed):
    y, x = np.mgrid[0:h, 0:w]
    return np.stack([x / w, y / h, np.full((h, w), seed * 1.7)], -1)


def rot(im, kind, seed):
    h, w = im.shape[:2]
    p = grid(h, w, seed)
    big, mid_, fine = fbm(p, 5, seed), fbm(p, 17, seed + 1), fbm(p, 70, seed + 2, 3)
    c = im[..., :3]
    grey = c @ [0.114, 0.587, 0.299]
    hsv = cv2.cvtColor(c, cv2.COLOR_BGR2HSV)
    skin = ease(4, 9, hsv[..., 0]) * ease(40, 30, hsv[..., 0]) * ease(0.14, 0.24, hsv[..., 1]) * ease(0.7, 0.55, hsv[..., 1]) * ease(0.26, 0.4, hsv[..., 2])
    skin = cv2.GaussianBlur(skin.astype(np.float32), (0, 0), 1.5)
    blood = np.array([0.035, 0.03, 0.2])
    dry = np.array([0.02, 0.02, 0.075])
    lay = lambda a, b, k: a + (b - a) * np.clip(k, 0, 1)[..., None]
    dead = grey[..., None] * np.array([0.79, 0.85, 0.9]) * (0.72 + 0.5 * mid_)[..., None]
    vein = ease(0.95, 0.995, 1 - np.abs(fbm(p + (mid_[..., None] - 0.5) * 0.03, 11, seed + 5, 2) * 2 - 1))
    dead = lay(dead, dead * [0.75, 0.6, 0.55], vein * 0.8)
    dead = lay(dead, dead * [0.55, 0.8, 0.8], ease(0.55, 0.7, big))
    dead = lay(dead, np.array([0.12, 0.1, 0.24]), ease(0.66, 0.8, fbm(p, 24, seed + 8, 3)) * 0.7)
    c = lay(c, grey[..., None] * np.array([0.8, 0.9, 1.0]) * 0.8, np.full((h, w), 0.52))
    c = lay(c, dead, skin * 0.96)
    c = c * (0.55 + 0.4 * mid_ + 0.2 * fine)[..., None]
    if kind == 'head':
        y, x = np.mgrid[0:h, 0:w]
        x = x / w
        y = y / h
        for ex in (0.427, 0.573):
            c = lay(c, np.array([0.05, 0.045, 0.075]), np.exp(-(((x - ex) / 0.058) ** 2 + ((y - 0.298) / 0.04) ** 2)) * 1.15)
        for ex in (0.375, 0.625):
            c = lay(c, c * 0.35, np.exp(-(((x - ex) / 0.045) ** 2 + ((y - 0.39) / 0.05) ** 2)) * 0.9)
        d = np.hypot((x - 0.5) / 0.085, (y - 0.42) / 0.034) + (mid_ - 0.5) * 1.3
        c = lay(c, blood * (0.5 + mid_)[..., None], ease(1.25, 0.5, d) * 0.95)
        run = np.exp(-(((x - 0.5) / (0.045 + 0.05 * mid_)) ** 2)) * ease(0.4, 0.45, y) * ease(0.72, 0.5, y) * ease(0.36, 0.52, fbm(p * [7, 1, 1], 9, seed + 11, 3))
        c = lay(c, dry + blood * 0.5 * mid_[..., None], run * 1.2)
        wx, wy = (0.35, 0.37) if seed % 2 else (0.66, 0.36)
        d = np.hypot((x - wx) / 0.05, (y - wy) / 0.045) + (mid_ - 0.5) * 1.5
        c = lay(c, lay(np.broadcast_to(blood * 1.2, c.shape), dry * 0.7, ease(0.4, 0.7, fine)), ease(1, 0.6, d))
        c = lay(c, dry, np.exp(-(((d - 1.05) / 0.2) ** 2)) * 0.8)
        eye = np.hypot((x - 0.262) / 0.078, (y - 0.9) / 0.1)
        hide = ease(1.05, 0.95, eye) * (y > 0.8)
        milk = np.array([0.5, 0.6, 0.62])
        c = lay(c, milk * (0.8 + 0.3 * mid_)[..., None], hide * ease(0.75, 0.5, eye))
        c = lay(c, np.array([0.1, 0.1, 0.42]), hide * ease(0.5, 0.9, eye) * 0.8)
        c = lay(c, np.array([0.35, 0.4, 0.42]), hide * ease(0.26, 0.2, eye) * 0.7)
    else:
        dirt = ease(0.45, 0.72, big + (mid_ - 0.5) * 0.6)
        c = lay(c, c * 0.4 + np.array([0.02, 0.035, 0.05]), dirt * 0.8)
        splash = ease(0.62, 0.72, fbm(p, 8, seed + 21, 4))
        c = lay(c, dry + blood * (0.25 + 0.5 * mid_)[..., None], splash * 0.92)
        if kind == 'body':
            y = np.mgrid[0:h, 0:w][0] / h
            x = np.mgrid[0:h, 0:w][1] / w
            d = np.hypot((x - 0.5) / 0.16, (y - 0.1) / 0.2) + (mid_ - 0.5) * 1.1
            c = lay(c, dry + blood * (0.3 + 0.6 * mid_)[..., None], ease(1.2, 0.4, d) * 0.9)
    return np.dstack([np.clip(c, 0, 1), im[..., 3:]]) if im.shape[2] == 4 else np.clip(c, 0, 1)


H = S if S == 1024 else S // 2
colour = np.zeros((S, S, 4), np.float32)
colour[..., 3] = 1
normal = np.full((S, S, 3), [1, 0.5, 0.5], np.float32)
done = set()
colour, normal = colour[:H], normal[:H]
for diff, nrm, kind in kinds.values():
    if kind in done:
        continue
    done.add(kind)
    x, y, sw, sh = slots[kind]
    px, py, pw, ph = int(x * S), int(y * H), int(sw * S), int(sh * H)
    im = read(diff, pw, ph)
    if C.get('dead') and not C.get('soft'):
        im = rot(im, kind, C['dead'])
    colour[py : py + ph, px : px + pw, :3] = im[..., :3]
    colour[py : py + ph, px : px + pw, 3] = im[..., 3] if im.shape[2] == 4 and kind in ('hair', 'all') else 1
    if nrm and os.path.exists(nrm):
        normal[py : py + ph, px : px + pw] = read(nrm, pw, ph)[..., :3]
if C.get('clean'):
    f = S / 1600
    mask = np.zeros((H, S), np.uint8)
    cv2.rectangle(mask, (int(978 * f), int(368 * f)), (int(1070 * f), int(424 * f)), 255, -1)
    colour[..., :3] = cv2.inpaint((colour[..., :3] * 255).astype(np.uint8), mask, 5, cv2.INPAINT_TELEA) / 255.0
    normal = cv2.inpaint((normal * 255).astype(np.uint8), mask, 5, cv2.INPAINT_TELEA) / 255.0
    grain = np.random.default_rng(1).normal(0, 0.02, (H, S, 1))
    colour[..., :3] += grain * (mask > 0)[..., None]
O = OUT
# hair edges: spread the colour under the transparent part, or it shows as a halo
a = colour[..., 3:]
k = (45, 45)
bl = cv2.GaussianBlur(colour[..., :3] * a, k, 0) / np.maximum(cv2.GaussianBlur(a, k, 0).reshape(a.shape), 0.02)
colour[..., :3] = np.where(a > 0.4, colour[..., :3], bl)
cv2.imwrite(O + f'{name}-colour.png', (colour * 255).round().clip(0, 255).astype(np.uint8))
cv2.imwrite(O + f'{name}-normal.png', (normal * 255).round().clip(0, 255).astype(np.uint8))
np.savez(
    O + f'{name}.npz',
    pos=V,
    nor=N,
    uv=U,
    sk=W,
    tri=F,
    solid=int((~K).sum()),
    eyes=EY,
    rest=R,
    names=BONES,
    parents=[-1 if PARENT[b] is None else BONES.index(PARENT[b]) for b in BONES],
)
print(name, 'verts', len(V), 'triangles', len(F), 'tall', V[:, 1].max().round(2))
