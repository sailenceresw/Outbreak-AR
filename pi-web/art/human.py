# Loads MakeHuman's public-domain (CC0) body and shapes it with its public-domain targets. Blender axes, metres.
import sys
from paths import OUT, ROOT
import gzip
import json
import os
import numpy as np

MH = os.environ.get('MAKEHUMAN', 'makehuman/makehuman/data')
TARGETS = os.environ.get('MPFB_TARGETS', 'mpfb2/src/mpfb/data/targets')


def load_base():
    verts, uvs, faces, face_uvs, groups, group = [], [], [], [], [], ''
    for line in open(f'{MH}/3dobjs/base.obj'):
        part = line.split()
        if not part:
            continue
        if part[0] == 'v':
            verts.append([float(v) for v in part[1:4]])
        elif part[0] == 'vt':
            uvs.append([float(v) for v in part[1:3]])
        elif part[0] in 'go':
            group = part[1]
        elif part[0] == 'f':
            pairs = [p.split('/') for p in part[1:]]
            faces.append([int(p[0]) - 1 for p in pairs])
            face_uvs.append([int(p[1]) - 1 for p in pairs])
            groups.append(group)
    return np.array(verts), np.array(uvs), faces, face_uvs, np.array(groups)


def apply(verts, name, weight):
    path = f'{TARGETS}/{name}.target.gz'
    rows = [l.split() for l in gzip.open(path, 'rt') if l.strip() and l[0] != '#']
    if not rows:
        return
    index = np.array([int(r[0]) for r in rows])
    move = np.array([[float(x) for x in r[1:4]] for r in rows])
    # MPFB keeps its targets in Blender axes at a tenth of the scale; this file is in MakeHuman's own
    np.add.at(verts, index, move * weight)


def both(verts, name, weight):
    folder, part = name.split('/')
    for side in 'lr':
        apply(verts, f'{folder}/{side}-{part}', weight)


def weights():
    data = json.load(open(f'{MH}/rigs/default_weights.mhw'))['weights']
    rig = json.load(open(f'{MH}/rigs/default.mhskel'))
    return data, rig


def joint(rig, verts, name):
    return verts[rig['joints'][name]].mean(0)


# ---------- noise, the same on every run ----------
def _hash(i, seed):
    h = (i[..., 0] * 374761393 + i[..., 1] * 668265263 + i[..., 2] * 2147483647 + seed * 1274126177) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0


def noise(p, scale, seed=0):
    p = np.asarray(p) * scale
    i = np.floor(p).astype(np.int64)
    f = p - i
    f = f * f * f * (f * (f * 6 - 15) + 10)
    out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[..., 0] if dx else 1 - f[..., 0]) * (f[..., 1] if dy else 1 - f[..., 1]) * (f[..., 2] if dz else 1 - f[..., 2])
                out = out + w * _hash(i + [dx, dy, dz], seed)
    return out


def fbm(p, scale, seed=0, octaves=4):
    out, amp, total = 0, 1, 0
    for o in range(octaves):
        out = out + noise(p, scale * 2**o, seed + o) * amp
        total += amp
        amp *= 0.5
    return out / total


def ease(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)
