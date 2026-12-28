"""Faces that speak: the lips, lids and brows Rocketbox modelled for each head, moved onto the game's lighter meshes.

Writes public/models/NAME-face.bin. Run after convert.py and pack.py: the points must be in the packed order."""

import json
import sys

import bpy
import numpy as np
from scipy.spatial import cKDTree

from cast import CAST, SURVIVORS
from paths import OUT, ROCKETBOX, ROOT
from rig import load

D = ROOT + 'pi-web/public/models/'
# what the game calls it: the source shapes that make it, added together
SHAPES = {
    'PP': ['AA_VI_01_PP'],
    'FF': ['AA_VI_02_FF'],
    'DD': ['AA_VI_04_DD'],
    'SS': ['AA_VI_07_SS'],
    'aa': ['AA_VI_10_aa'],
    'E': ['AA_VI_11_E'],
    'O': ['AA_VI_13_O'],
    'U': ['AA_VI_14_U'],
    'blink': ['AK_09_EyeBlinkLeft', 'AK_10_EyeBlinkRight'],
    'worry': ['AK_03_BrowInnerUp'],
    'stern': ['AK_01_BrowDownLeft', 'AK_02_BrowDownRight'],
    'smile': ['AK_44_MouthSmileLeft', 'AK_45_MouthSmileRight', 'AK_07_CheekSquintLeft', 'AK_08_CheekSquintRight'],
    'frown': ['AK_30_MouthFrownLeft', 'AK_31_MouthFrownRight'],
    'wide': ['AK_21_EyeWideLeft', 'AK_22_EyeWideRight'],
    'left': ['AU_61_EyesTurnLeft'],
    'right': ['AU_62_EyesTurnRight'],
    'up': ['AU_63_EyesUp'],
    'down': ['AU_64_EyesDown'],
}
# body in the game: whose file
FACIAL = {'neighbour': 'Adults/Female_Adult_05', 'shopkeeper': 'Adults/Female_Adult_03', 'student': 'Adults/Male_Adult_01'}
HEADS = {'mira': 'mira', 'suraj': 'suraj', 'asha': 'asha', 'neighbour': 'town1', 'shopkeeper': 'town2', 'student': 'town4', 'dinesh': 'dinesh', **{n: n for n in SURVIVORS}}


def export(name, source):
    C = CAST[source]
    d = np.load(OUT + f'{name}.npz', allow_pickle=True)
    # most bodies are kept without a face that moves; the same people with one are beside them in Rocketbox
    folder = FACIAL.get(name)
    file = ROCKETBOX + f'Avatars/{folder}/Export/{folder.split("/")[1]}_facial.fbx' if folder else C['file'].replace('.fbx', '_facial.fbx') if name in SURVIVORS else C['file']
    arm, table, rest, yup, M, owner = load(file)
    arm.data.pose_position = 'REST'
    shift = d['rest'][0] - rest['hips']
    slots = {'head': (0.5, 0, 0.5, 0.56), **C.get('slots', {})}
    kinds = {k: v[2] for k, v in C['parts'].items()}
    at, uvs, moves = [], [], []
    for o in [o for o in bpy.data.objects if o.type == 'MESH' and o.data.shape_keys]:
        m, keys = o.data, o.data.shape_keys.key_blocks
        mw = np.array(o.matrix_world)
        read = lambda k: np.array([v.co for v in k.data]) @ mw[:3, :3].T @ yup.T
        base = read(keys['Basis']) + (yup @ mw[:3, 3]) + shift
        move = np.stack([sum(read(keys[s]) - read(keys['Basis']) for s in parts) for parts in SHAPES.values()], 1)
        # one point for every corner, so a seam keeps both its places on the picture
        kind = [kinds.get(s.material.name if s.material else '') for s in o.material_slots]
        for p in m.polygons:
            if kind[p.material_index] != 'head':
                continue
            for l in p.loop_indices:
                x, y, w, h = slots['head']
                u, v = m.uv_layers[0].data[l].uv
                i = m.loops[l].vertex_index
                at.append(base[i])
                uvs.append((x + (u % 1.00001) * w, 1 - (y + (1 - v % 1.00001) * h)))
                moves.append(move[i])
    at, uvs, moves = map(np.array, (at, uvs, moves))
    x, y, w, h = slots['head']
    U = d['uv']
    mine = np.flatnonzero((U[:, 0] >= x - 1e-4) & (U[:, 0] <= x + w + 1e-4) & (1 - U[:, 1] <= y + h + 1e-4) & (1 - U[:, 1] >= y - 1e-4))
    # near in space and near on the picture: closed lips touch, but they are painted apart
    tree = cKDTree(np.c_[at, uvs * 0.5])
    far, near = tree.query(np.c_[d['pos'][mine], U[mine] * 0.5], k=6)
    k = 1 / (far + 1e-4) ** 2
    out = (moves[near] * (k / k.sum(1, keepdims=True))[..., None, None]).sum(1)
    # ears, collars and the like have no partner there, and stay still
    out[far[:, 0] > 0.03] = 0
    keep = np.abs(out).max((1, 2)) > 2e-4
    mine, out = mine[keep], out[keep]
    scale = np.abs(out).max((0, 2)).clip(1e-6)
    packed = (out / scale[None, :, None] * 127).round().astype('i1').transpose(1, 0, 2)
    head = json.dumps(dict(points=len(mine), shapes=list(SHAPES), scale=scale.round(6).tolist()), separators=(',', ':')).encode()
    head += b' ' * (-(len(head) + 4) % 4)
    blob = len(head).to_bytes(4, 'little') + head
    for a in (mine.astype('<u2'), packed):
        blob += a.tobytes()
        blob += b'\0' * (-len(blob) % 4)
    open(D + f'{name}-face.bin', 'wb').write(blob)
    print('##', name, 'points', len(mine), 'fit', far[:, 0].max().round(4), dict(zip(SHAPES, (scale * 1000).round(1).tolist())), len(blob))


for name in sys.argv[1:] or HEADS:
    export(name, HEADS[name])
