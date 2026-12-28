import sys
from paths import OUT, ROOT
import bpy
import cv2
import numpy as np
from human import *
from pack import write, picture, D, O

A = ROOT + 'Assets/NZ PT-9M Pistol/'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=A + 'Meshes/PT-9M Pistol.fbx')
SLIDE = ('FrontSlid', 'FrontSight', 'Detail', 'BarrelIntern')
parts = {'slide': [], 'mag': [], 'body': []}
allv = []
for o in bpy.data.objects:
    if o.type != 'MESH' or not len(o.data.polygons) or o.name.startswith(('Decal', 'RedDot')):
        continue
    n = len(o.data.polygons)
    keep = min(1, {'Detail.001': 0.34, 'Grip.001': 0.5, 'FrontSlid.001': 0.6}.get(o.name, 0.8))
    if keep < 1:
        d = o.modifiers.new('d', 'DECIMATE')
        d.ratio = keep
    m = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    m.calc_loop_triangles()
    L = np.empty(len(m.loop_triangles) * 3, int)
    m.loop_triangles.foreach_get('loops', L)
    vi = np.empty(len(m.loops), int)
    m.loops.foreach_get('vertex_index', vi)
    uv = np.empty(len(m.loops) * 2)
    m.uv_layers[0].data.foreach_get('uv', uv)
    uv = uv.reshape(-1, 2)
    co = np.empty(len(m.vertices) * 3)
    m.vertices.foreach_get('co', co)
    W = np.array(o.matrix_world)
    co = co.reshape(-1, 3) @ W[:3, :3].T + W[:3, 3]
    nn = np.empty(len(m.loops) * 3)
    m.corner_normals.foreach_get('vector', nn)
    nn = nn.reshape(-1, 3) @ np.linalg.inv(W[:3, :3])
    group = 'slide' if o.name.startswith(SLIDE) else 'mag' if o.name.startswith('Magazine') else 'body'
    parts[group].append((co[vi[L]], nn[L], uv[L]))
    allv.append(co)
    print(o.name, co.min(0).round(3), co.max(0).round(3))


def collect(tris):  # share corners that are the same
    p, n, u = (np.concatenate([t[i] for t in tris]) for i in range(3))
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    key = np.c_[(p * 1e5).round(), (n * 30).round(), (u * 8192).round()].astype(int)
    q, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    return p[first], n[first], u[first], inv.ravel().reshape(-1, 3)


flip = lambda p: np.stack([-p[:, 0], p[:, 2], p[:, 1]], 1)  # game axes: the barrel points down -z
for k, t in parts.items():
    p, n, u, f = collect(t)
    print(k, len(p), len(f), write('gun-' + k, dict(pos=flip(p), nor=flip(n), uv=u, tri=f, solid=len(f)), False))
tex = A + 'Textures/PT-9M Pistol/PT-9M Pistol_Skin01_'
side = 1024
small = lambda f, g=1: cv2.resize(cv2.imread(tex + f, g), (side, side), interpolation=cv2.INTER_AREA)
cv2.imwrite(O + 'gun-colour.png', small('Albedo.png'))
rm = np.dstack([small('Metalness.png', 0), small('Roughness.png', 0), np.full((side, side), 255, np.uint8)])
cv2.imwrite(O + 'gun-surface.png', rm)
cv2.imwrite(O + 'gun-normal.png', small('Normal.png'))
print(picture('gun-colour.png', 'gun', q=80), picture('gun-surface.png', 'gun-s', q=78), picture('gun-normal.png', 'gun-n', (512, 512), 78))

# ---------- hands ----------
V, UV, F, FU, G = load_base()
apply(V, 'macrodetails/universal-male-young-averagemuscle-averageweight', 1)
apply(V, 'macrodetails/asian-male-young', 1)
W, rig = weights()
P = np.stack([V[:, 0], -V[:, 2], V[:, 1]], 1) * 0.1 * (1.76 / 16.6 * 10)
B = {k: tuple(P[rig['joints'][b[e]]].mean(0) for e in ('head', 'tail')) for k, b in rig['bones'].items()}


def of(b):
    w = np.zeros(len(V))
    [w.__setitem__(int(i), x) for i, x in W.get(b, [])]
    return w


unit = lambda v: v / np.linalg.norm(v)


def spin(p, pivot, axis, angle):
    q = p - pivot
    k = unit(axis)
    c, s = np.cos(angle), np.sin(angle)
    return pivot + q * c + np.cross(k, q) * s + np.outer(q @ k, k) * (1 - c)


def hand(side, curls, thumb, forward, up, palm_at, elbow, spread=0):
    s = '.' + side
    sgn = -1 if side == 'R' else 1
    p = P.copy()
    joints = {k: [np.array(a), np.array(b)] for k, (a, b) in B.items() if k.endswith(s)}
    wrist = joints['wrist' + s][0]
    knuck = [joints[f'finger{i}-1{s}'][0] for i in (2, 3, 4, 5)]
    a = unit(np.mean(knuck, 0) - wrist)
    b = unit(knuck[0] - knuck[3])
    b = unit(b - a * (a @ b))
    n = np.cross(a, b) * -sgn  # palm normal
    if (joints['finger1-3' + s][1] - wrist) @ n < 0:
        n = -n
    # curl each finger, tip joint first so every pivot is still where it was
    parts_ = {k: of(k) for k in B if k.endswith(s)}
    for f, angles in curls.items():
        axis = np.cross(a, n)
        for j in (3, 2, 1):
            w = sum(parts_[f'finger{f}-{i}{s}'] for i in range(j, 4))
            q = spin(p, joints[f'finger{f}-{j}{s}'][0], axis, np.radians(angles[j - 1]))
            p = p + (q - p) * w[:, None]
    for j, (ax, ang) in thumb.items():
        w = sum(parts_[f'finger1-{i}{s}'] for i in range(j, 4))
        axis = {'n': n * -sgn, 'b': b * -sgn, 'a': a}[ax]
        q = spin(p, joints[f'finger1-{j}{s}'][0], axis, np.radians(ang))
        p = p + (q - p) * w[:, None]
    # turn the whole hand onto the grip, and the forearm towards the elbow
    fwd = unit(np.array(forward, float))
    u = np.array(up, float)
    u = unit(u - fwd * (u @ fwd))
    m = np.cross(fwd, u)
    m = m * np.sign(m @ np.array([sgn * -1.0, 0, 0]))
    R = np.stack([fwd, u, m]).T @ np.stack([a, b, n])
    centre = wrist + a * 0.052 + n * 0.012
    turned = (p - centre) @ R.T + palm_at
    wr = (wrist - centre) @ R.T + palm_at
    arm = sum(parts_[k] for k in parts_ if k.startswith('lowerarm'))
    now = unit((joints['lowerarm01' + s][0] - centre) @ R.T + palm_at - wr)
    want = unit(np.array(elbow) - wr)
    axis = np.cross(now, want)
    bent = spin(turned, wr, axis, np.arccos(np.clip(now @ want, -1, 1)))
    turned = turned + (bent - turned) * smooth_(arm)[:, None]
    keep = sum(parts_[k] for k in parts_ if k.startswith(('lowerarm', 'wrist', 'metacarpal', 'finger'))) > 0.5
    reach = np.linalg.norm((P - wrist) @ np.outer(a, a), axis=1) * (((P - wrist) @ a) < 0)
    return turned, keep, reach, arm


smooth_ = lambda x: np.clip(x, 0, 1) ** 1.0
grip_up = unit(np.array([0, -0.042, 0.1]))
right = hand(
    'R',
    {2: (28, 38, 22), 3: (62, 78, 40), 4: (64, 80, 42), 5: (62, 80, 42)},
    {1: ('n', 8), 2: ('b', -18), 3: ('b', -22)},
    (0.2, -0.97, 0.06),
    grip_up,
    np.array([-0.030, 0.046, -0.038]),
    (-0.16, 0.42, -0.2),
)
left = hand(
    'L',
    {2: (58, 62, 30), 3: (60, 66, 34), 4: (62, 66, 34), 5: (60, 62, 32)},
    {1: ('n', 14), 2: ('b', -8), 3: ('b', -6)},
    (-0.35, -0.92, -0.12),
    unit(np.array([0.1, -0.05, 0.1])),
    np.array([0.043, 0.022, -0.05]),
    (0.2, 0.4, -0.23),
)
body = np.where(G == 'body')[0]
sc = bpy.context.scene
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.samples = 1
sc.render.bake.margin = 5


def mesh(label, pts, keep, detail):
    fs = [k for k in body if keep[F[k]].all()]
    used = np.unique(np.concatenate([F[k] for k in fs]))
    re = {v: i for i, v in enumerate(used)}
    m = bpy.data.meshes.new(label)
    m.from_pydata(pts[used].tolist(), [], [[re[v] for v in F[k]] for k in fs])
    m.uv_layers.new(name='uv').data.foreach_set('uv', UV[np.concatenate([FU[k] for k in fs])].ravel())
    m.attributes.new('src', 'FLOAT_VECTOR', 'POINT').data.foreach_set('vector', P[used].ravel())
    m.polygons.foreach_set('use_smooth', [True] * len(m.polygons))
    o = bpy.data.objects.new(label, m)
    sc.collection.objects.link(o)
    if detail:
        q = o.modifiers.new('s', 'SUBSURF')
        q.levels = q.render_levels = detail
        q.uv_smooth = 'NONE'
        m2 = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        o.modifiers.clear()
        o.data = m2
    return o


get = lambda o, w: (lambda a: (getattr(o.data, w[0]).foreach_get(w[1], a), a.reshape(-1, 3))[1])(np.empty(len(o.data.vertices) * 3))
rgb = lambda h: np.array([int(h[i : i + 2], 16) / 255 for i in (1, 3, 5)]) ** 2.2
img = {k: bpy.data.images.new(k, 1024, 1024, float_buffer=True) for k in ('c', 'n')}
img['n'].colorspace_settings.name = 'Non-Color'
tris = []
for side, (pts, keep, reach, arm) in (('R', right), ('L', left)):
    # sleeve: the forearm grows a loose cuff
    cuffed = ease(0.035, 0.05, reach) * (arm > 0.4)
    ax = pts.copy()
    axis_c = pts[(arm > 0.6) & keep].mean(0)
    d = unit(axis_c - pts[(np.abs(reach) < 0.02) & keep].mean(0))
    rel = pts - axis_c
    radial = rel - np.outer(rel @ d, d)
    r = np.linalg.norm(radial, axis=1, keepdims=True)
    pts = pts + radial / np.maximum(r, 1e-5) * (cuffed * (0.013 + 0.012 * ease(0.05, 0.2, reach)))[:, None]
    lo, hi = mesh(side, pts, keep, 0), mesh(side + 'h', pts, keep, 3)
    co, nn = get(hi, ('vertices', 'co')), get(hi, ('vertex_normals', 'vector'))
    src = np.empty(len(hi.data.vertices) * 3)
    hi.data.attributes['src'].data.foreach_get('vector', src)
    src = src.reshape(-1, 3)
    w0 = np.array(B['wrist.' + side][0])
    el = np.array(B['lowerarm01.' + side][0])
    back = (src - w0) @ unit(el - w0)
    sleeve = ease(0.036, 0.041, back)
    big, mid, fine = fbm(src, 28, 1), fbm(src, 110, 2), fbm(src, 700, 3, 2)
    crease = 1 - np.abs(fbm(src * [1, 1, 1], 260, 7, 2) * 2 - 1)
    col = np.tile(rgb('#8a5f47'), (len(co), 1)) * (0.68 + big * 0.4 + (mid - 0.5) * 0.3)[:, None] * (0.85 + fine * 0.3)[:, None]
    col = col + (rgb('#7d3a2c') - col) * (ease(0.5, 0.75, mid) * 0.45)[:, None]
    dirt = ease(0.52, 0.72, fbm(src, 45, 9))
    col = col + (rgb('#1c130d') - col) * (dirt * 0.6)[:, None]
    blood = ease(0.64, 0.72, fbm(src, 38, 12, 3))
    col = col + (rgb('#3a0c08') - col) * (blood * 0.85)[:, None]
    fold = 0.5 + 0.5 * np.cos((fbm(src, 24, 21, 2) - 0.5) * 15 + back * 90)
    rib = 0.5 + 0.5 * np.cos(back * 0 + fbm(src, 2, 1) * 0 + np.arctan2(*(src - w0)[:, [1, 2]].T) * 34)
    cuff = ease(0.085, 0.08, back)
    knit = np.tile(rgb('#2f3a35'), (len(co), 1)) * (0.55 + fold * 0.4 + rib * cuff * 0.35)[:, None] * (0.7 + fine * 0.6)[:, None]
    col = col + (knit - col) * sleeve[:, None]
    move = (crease - 0.75) * 0.0009 * (1 - sleeve) + (mid - 0.5) * 0.001 + sleeve * ((fold - 0.5) * 0.009 * (1 - cuff) + rib * cuff * 0.0016 + (fine - 0.5) * 0.0006)
    hi.data.vertices.foreach_set('co', (co + nn * move[:, None]).ravel())
    hi.data.update()
    hi.data.color_attributes.new('col', 'FLOAT_COLOR', 'POINT').data.foreach_set('color', np.c_[np.clip(col, 0, 1), np.ones(len(col))].ravel())
    mt = bpy.data.materials.new('h')
    mt.use_nodes = True
    t = mt.node_tree
    t.nodes.clear()
    vc = t.nodes.new('ShaderNodeVertexColor')
    vc.layer_name = 'col'
    em = t.nodes.new('ShaderNodeEmission')
    ou = t.nodes.new('ShaderNodeOutputMaterial')
    t.links.new(vc.outputs[0], em.inputs[0])
    t.links.new(em.outputs[0], ou.inputs[0])
    hi.data.materials.append(mt)
    ml = bpy.data.materials.new('l')
    ml.use_nodes = True
    node = ml.node_tree.nodes.new('ShaderNodeTexImage')
    ml.node_tree.nodes.active = node
    lo.data.materials.append(ml)
    b = sc.render.bake
    b.use_clear = False
    b.use_selected_to_active = True
    b.cage_extrusion = 0.004
    b.max_ray_distance = 0.012
    for kind, i in (('EMIT', 'c'), ('NORMAL', 'n')):
        node.image = img[i]
        for o in sc.objects:
            o.hide_render = o not in (lo, hi)
        bpy.ops.object.select_all(action='DESELECT')
        hi.select_set(True)
        lo.select_set(True)
        bpy.context.view_layer.objects.active = lo
        bpy.ops.object.bake(type=kind)
    m = lo.data
    m.calc_loop_triangles()
    L = np.empty(len(m.loop_triangles) * 3, int)
    m.loop_triangles.foreach_get('loops', L)
    vi = np.empty(len(m.loops), int)
    m.loops.foreach_get('vertex_index', vi)
    u = np.empty(len(m.loops) * 2)
    m.uv_layers[0].data.foreach_get('uv', u)
    tris.append((get(lo, ('vertices', 'co'))[vi[L]], get(lo, ('vertex_normals', 'vector'))[vi[L]], u.reshape(-1, 2)[L]))


def px(i):
    a = np.empty(1024 * 1024 * 4, np.float32)
    img[i].pixels.foreach_get(a)
    return a.reshape(1024, 1024, 4)[::-1]


c, n = px('c'), px('n')
cv2.imwrite(O + 'hands-colour.png', (np.clip(c[..., 2::-1], 0, 1) ** (1 / 2.2) * 255).astype(np.uint8))
n = np.where(n[..., 3:] > 0, n[..., :3], [0.5, 0.5, 1])
cv2.imwrite(O + 'hands-normal.png', (n[..., ::-1] * 255).astype(np.uint8))
p, n, u, f = collect(tris)
print(
    'hands',
    len(p),
    len(f),
    write('hands', dict(pos=flip(p), nor=flip(n), uv=u, tri=f, solid=len(f)), False),
    picture('hands-colour.png', 'hands', q=80),
    picture('hands-normal.png', 'hands-n', (512, 512), 78),
)
