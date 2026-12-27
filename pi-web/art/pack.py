import sys
from paths import OUT, ROOT
import json
import os
import shutil

import cv2
import numpy as np

from cast import SURVIVORS

O = OUT
D = ROOT + 'pi-web/public/models/'
os.makedirs(D, exist_ok=True)


def write(name, d, bones=True):
    p = d['pos']
    lo, hi = p.min(0), p.max(0)
    n = len(p)
    assert n < 65536
    arrays = [((p - lo) / (hi - lo) * 65535).round().astype('<u2'), (d['nor'] * 127).round().astype('i1'), (np.clip(d['uv'], 0, 1) * 65535).round().astype('<u2')]
    head = dict(verts=n, tris=len(d['tri']), low=lo.round(5).tolist(), size=(hi - lo).round(5).tolist(), solid=int(d['solid']))
    if bones:
        w = d['sk']
        idx = np.argsort(-w, 1)[:, :4]
        ww = np.take_along_axis(w, idx, 1)
        ww = ww / ww.sum(1, keepdims=True)
        q = np.floor(ww * 255).astype(int)
        q[:, 0] += 255 - q.sum(1)
        arrays += [idx.astype('u1'), q.astype('u1')]
        head.update(rest=d['rest'].round(4).tolist(), eyes=d['eyes'].round(4).tolist(), parents=[int(x) for x in d['parents']], names=[str(x) for x in d['names']])
    arrays.append(d['tri'].astype('<u2'))
    h = json.dumps(head, separators=(',', ':')).encode()
    h += b' ' * (-(len(h) + 4) % 4)
    b = len(h).to_bytes(4, 'little') + h
    for a in arrays:
        b += a.tobytes()
        b += b'\0' * (-len(b) % 4)
    open(D + name + '.bin', 'wb').write(b)
    return len(b)


def picture(src, name, size=None, q=82):
    im = cv2.imread(O + src, -1)
    im = cv2.resize(im, size, interpolation=cv2.INTER_AREA) if size else im
    cv2.imwrite(D + name + '.webp', im, [cv2.IMWRITE_WEBP_QUALITY, q])
    return os.path.getsize(D + name + '.webp')


if __name__ == '__main__':
    for n in ('girl', 'soldier', 'neighbour', 'shopkeeper', 'jogger', 'student', 'dinesh', 'mira', 'suraj', 'asha'):
        im = cv2.imread(O + n + '-colour.png', -1)
        h, w = im.shape[:2]
        print(n, write(n, np.load(O + n + '.npz', allow_pickle=True)), picture(n + '-colour.png', n), picture(n + '-normal.png', n + '-n', (w // 2, h // 2), 80))
    for a, b in (('town1', 'neighbour'), ('town2', 'shopkeeper'), ('town3', 'jogger'), ('town4', 'student')):
        print(a, picture(a + '-colour.png', b + '-alive'))
    for n in SURVIVORS:
        # smaller than the story's people: a player sees them from a few steps away
        print(n, write(n, np.load(O + n + '.npz', allow_pickle=True)), picture(n + '-colour.png', n, q=80), picture(n + '-normal.png', n + '-n', (1024, 512), 74))
        print(n, 'dead', picture(n + '-dead-colour.png', n + '-dead', (1024, 512), 78))
    for part in ('motion.json', 'motion.bin'):
        shutil.copy(O + part, D + part)
