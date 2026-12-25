import sys
from paths import OUT, ROOT
import os
import bpy, cv2, numpy as np
from rig import *; from cast import CAST; from human import fbm, ease
name = sys.argv[1]; C = CAST[name]; pass
arm, table, rest, yup, M, owner = load(C['file'])
arm.data.pose_position = 'REST'; bpy.context.view_layer.update()
meshes = [o for o in bpy.data.objects if o.type == 'MESH']; total = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in meshes)
# where each source picture goes in the one picture this body uses: (x, y, width, height), y down
S = C['size']; slots = {'all': (0, 0, 1, 1), 'body': (0, 0, .5, 1), 'head': (.5, 0, .5, .56), 'hair': (.5, .56, .5, .44), 'extra': (.5, .97, .2, .03)}
kinds = {k: v for k, v in C['parts'].items()}
V, N, U, W, F, K = [], [], [], [], [], []; base = 0
for o in meshes:
    d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, C['tris'] / total); d.use_collapse_triangulate = True
    m = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()), preserve_all_data_layers=True, depsgraph=bpy.context.evaluated_depsgraph_get())
    m.calc_loop_triangles(); L = np.empty(len(m.loop_triangles) * 3, int); m.loop_triangles.foreach_get('loops', L); mi = np.empty(len(m.loop_triangles), int); m.loop_triangles.foreach_get('material_index', mi)
    vi = np.empty(len(m.loops), int); m.loops.foreach_get('vertex_index', vi); uv = np.empty(len(m.loops) * 2); m.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2) % 1.00001
    co = np.empty(len(m.vertices) * 3); m.vertices.foreach_get('co', co); mw = np.array(o.matrix_world); co = co.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]
    nn = np.empty(len(m.loops) * 3); m.corner_normals.foreach_get('vector', nn); nn = nn.reshape(-1, 3) @ np.linalg.inv(mw[:3, :3])
    w = np.zeros((len(co), len(BONES))); gi = [BONES.index(owner(g.name)) for g in o.vertex_groups]
    for v in m.vertices:
        for g in v.groups: w[v.index, gi[g.group]] += g.weight
    mats = [s.material.name if s.material else '' for s in o.material_slots]; part = np.repeat(mi, 3)
    for k in np.unique(mi):
        if mats[k] not in kinds: print('no picture for', mats[k]); continue
        kind = kinds[mats[k]][2]; x, y, sw, sh = slots[kind]; l = L[part == k]; u = uv[l].copy(); u[:, 0] = x + u[:, 0] * sw; u[:, 1] = 1 - (y + (1 - u[:, 1]) * sh)
        key = np.c_[vi[l], (u * 16384).round(), (nn[l] * 40 / np.linalg.norm(nn[l], axis=1, keepdims=True)).round()].astype(int); q, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); inv = inv.ravel()
        V.append(co[vi[l][first]] @ yup.T); N.append(nn[l][first] @ yup.T); U.append(u[first]); W.append(w[vi[l][first]]); F.append(inv.reshape(-1, 3) + base); K.append(np.full(len(inv) // 3, kind == 'hair')); base += len(q)
V, N, U, W, F, K = map(np.concatenate, (V, N, U, W, F, K)); N = np.nan_to_num(N, nan=.577)
if C.get('clean'):
    # the uniform's cap, collar tabs and medals carry insignia nobody should have to see: those pieces go
    c = U[F].mean(1) * [1600, -1600] + [0, 1600]; gone = np.zeros(len(F), bool)
    for x0, y0, x1, y1 in ((545, 0, 1048, 262), (715, 185, 918, 345), (980, 0, 1368, 192), (580, 200, 728, 425), (675, 345, 805, 428)): gone |= (c[:, 0] > x0) & (c[:, 0] < x1) & (c[:, 1] > y0) & (c[:, 1] < y1)
    F, K = F[~gone], K[~gone]
N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
floor = V[:, 1].min(); V[:, 1] -= floor; R = np.array([rest[b] for b in BONES]); R[:, 1] -= floor
mid = np.array([R[0][0], 0, R[0][2]]); V -= mid; R -= mid; EY = np.array([rest[e] - [0, floor, 0] - mid if e in rest else R[BONES.index('head')] + [x, .07, .09] for e, x in (('eyeL', .032), ('eyeR', -.032))]); W /= np.maximum(W.sum(1, keepdims=True), 1e-6); F = F[np.argsort(K, kind='stable')]
# ---------- pictures ----------
def read(path, w, h, alpha=False):
    im = cv2.imread(path, cv2.IMREAD_UNCHANGED); im = im if im.ndim == 3 else cv2.cvtColor(im, cv2.COLOR_GRAY2BGR)
    im = cv2.resize(im, (w, h), interpolation=cv2.INTER_AREA); return im.astype(np.float32) / 255
def grid(h, w, seed): y, x = np.mgrid[0:h, 0:w]; return np.stack([x / w, y / h, np.full((h, w), seed * 1.7)], -1)
def rot(im, kind, seed):
    h, w = im.shape[:2]; p = grid(h, w, seed); big, mid_, fine = fbm(p, 5, seed), fbm(p, 17, seed + 1), fbm(p, 70, seed + 2, 3); c = im[..., :3]; grey = c @ [.114, .587, .299]
    hsv = cv2.cvtColor(c, cv2.COLOR_BGR2HSV); skin = ease(4, 9, hsv[..., 0]) * ease(40, 30, hsv[..., 0]) * ease(.14, .24, hsv[..., 1]) * ease(.7, .55, hsv[..., 1]) * ease(.26, .4, hsv[..., 2])
    skin = cv2.GaussianBlur(skin.astype(np.float32), (0, 0), 1.5); blood = np.array([.035, .03, .2]); dry = np.array([.02, .02, .075])
    lay = lambda a, b, k: a + (b - a) * np.clip(k, 0, 1)[..., None]
    dead = grey[..., None] * np.array([.79, .85, .9]) * (.72 + .5 * mid_)[..., None]
    vein = ease(.95, .995, 1 - np.abs(fbm(p + (mid_[..., None] - .5) * .03, 11, seed + 5, 2) * 2 - 1)); dead = lay(dead, dead * [.75, .6, .55], vein * .8); dead = lay(dead, dead * [.55, .8, .8], ease(.55, .7, big)); dead = lay(dead, np.array([.12, .1, .24]), ease(.66, .8, fbm(p, 24, seed + 8, 3)) * .7)
    c = lay(c, grey[..., None] * np.array([.8, .9, 1.]) * .8, np.full((h, w), .52)); c = lay(c, dead, skin * .96); c = c * (.55 + .4 * mid_ + .2 * fine)[..., None]
    if kind == 'head':
        y, x = np.mgrid[0:h, 0:w]; x = x / w; y = y / h
        for ex in (.427, .573): c = lay(c, np.array([.05, .045, .075]), np.exp(-(((x - ex) / .058) ** 2 + ((y - .298) / .04) ** 2)) * 1.15)
        for ex in (.375, .625): c = lay(c, c * .35, np.exp(-(((x - ex) / .045) ** 2 + ((y - .39) / .05) ** 2)) * .9)
        d = np.hypot((x - .5) / .085, (y - .42) / .034) + (mid_ - .5) * 1.3; c = lay(c, blood * (.5 + mid_)[..., None], ease(1.25, .5, d) * .95)
        run = np.exp(-((x - .5) / (.045 + .05 * mid_)) ** 2) * ease(.4, .45, y) * ease(.72, .5, y) * ease(.36, .52, fbm(p * [7, 1, 1], 9, seed + 11, 3)); c = lay(c, dry + blood * .5 * mid_[..., None], run * 1.2)
        wx, wy = (.35, .37) if seed % 2 else (.66, .36); d = np.hypot((x - wx) / .05, (y - wy) / .045) + (mid_ - .5) * 1.5; c = lay(c, lay(np.broadcast_to(blood * 1.2, c.shape), dry * .7, ease(.4, .7, fine)), ease(1, .6, d)); c = lay(c, dry, np.exp(-((d - 1.05) / .2) ** 2) * .8)
        eye = np.hypot((x - .262) / .078, (y - .9) / .1); hide = ease(1.05, .95, eye) * (y > .8); milk = np.array([.5, .6, .62]); c = lay(c, milk * (.8 + .3 * mid_)[..., None], hide * ease(.75, .5, eye)); c = lay(c, np.array([.1, .1, .42]), hide * ease(.5, .9, eye) * .8); c = lay(c, np.array([.35, .4, .42]), hide * ease(.26, .2, eye) * .7)
    else:
        dirt = ease(.45, .72, big + (mid_ - .5) * .6); c = lay(c, c * .4 + np.array([.02, .035, .05]), dirt * .8); splash = ease(.62, .72, fbm(p, 8, seed + 21, 4)); c = lay(c, dry + blood * (.25 + .5 * mid_)[..., None], splash * .92)
        if kind == 'body': y = np.mgrid[0:h, 0:w][0] / h; x = np.mgrid[0:h, 0:w][1] / w; d = np.hypot((x - .5) / .16, (y - .1) / .2) + (mid_ - .5) * 1.1; c = lay(c, dry + blood * (.3 + .6 * mid_)[..., None], ease(1.2, .4, d) * .9)
    return np.dstack([np.clip(c, 0, 1), im[..., 3:]]) if im.shape[2] == 4 else np.clip(c, 0, 1)
colour = np.zeros((S, S, 4), np.float32); colour[..., 3] = 1; normal = np.full((S, S, 3), [1, .5, .5], np.float32); done = set()
H = S if S == 1024 else S // 2
colour, normal = colour[:H], normal[:H]
for diff, nrm, kind in kinds.values():
    if kind in done: continue
    done.add(kind); x, y, sw, sh = slots[kind]; px, py, pw, ph = int(x * S), int(y * H), int(sw * S), int(sh * H); im = read(diff, pw, ph)
    if C.get('dead') and not C.get('soft'): im = rot(im, kind, C['dead'])
    colour[py:py + ph, px:px + pw, :3] = im[..., :3]; colour[py:py + ph, px:px + pw, 3] = im[..., 3] if im.shape[2] == 4 and kind in ('hair', 'all') else 1
    if nrm and os.path.exists(nrm): normal[py:py + ph, px:px + pw] = read(nrm, pw, ph)[..., :3]
if C.get('clean'):
    f = S / 1600; mask = np.zeros((H, S), np.uint8); cv2.rectangle(mask, (int(978 * f), int(368 * f)), (int(1070 * f), int(424 * f)), 255, -1)
    colour[..., :3] = cv2.inpaint((colour[..., :3] * 255).astype(np.uint8), mask, 5, cv2.INPAINT_TELEA) / 255.; normal = cv2.inpaint((normal * 255).astype(np.uint8), mask, 5, cv2.INPAINT_TELEA) / 255.
    grain = np.random.default_rng(1).normal(0, .02, (H, S, 1)); colour[..., :3] += grain * (mask > 0)[..., None]
O = OUT
# hair edges: spread the colour under the transparent part, or it shows as a halo
a = colour[..., 3:]; k = (45, 45); bl = cv2.GaussianBlur(colour[..., :3] * a, k, 0) / np.maximum(cv2.GaussianBlur(a, k, 0).reshape(a.shape), .02); colour[..., :3] = np.where(a > .4, colour[..., :3], bl)
cv2.imwrite(O + f'{name}-colour.png', (colour * 255).round().clip(0, 255).astype(np.uint8)); cv2.imwrite(O + f'{name}-normal.png', (normal * 255).round().clip(0, 255).astype(np.uint8))
np.savez(O + f'{name}.npz', pos=V, nor=N, uv=U, sk=W, tri=F, solid=int((~K).sum()), eyes=EY, rest=R, names=BONES, parents=[-1 if PARENT[b] is None else BONES.index(PARENT[b]) for b in BONES])
print(name, 'verts', len(V), 'triangles', len(F), 'tall', V[:, 1].max().round(2))
