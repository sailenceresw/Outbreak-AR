import sys
from paths import OUT, ROOT
import bpy
import numpy as np
import cv2
import glob
import os
from pack import write, D

A = ROOT + 'Assets/Resources/FX/Models/'
print(os.listdir(A + 'Textures'))
for f, n, h in (('Grenade', 'grenade', 0.1), ('Casing', 'casing', 0.019)):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=A + f + '.fbx')
    P, N, U = [], [], []
    for o in bpy.data.objects:
        if o.type != 'MESH':
            continue
        m = o.data
        m.calc_loop_triangles()
        W = np.array(o.matrix_world)
        L = [l for t in m.loop_triangles for l in t.loops]
        for l in L:
            v = W @ np.append(m.vertices[m.loops[l].vertex_index].co, 1)
            P.append(v[:3])
            N.append(np.linalg.inv(W[:3, :3]).T @ np.array(m.corner_normals[l].vector))
            U.append(m.uv_layers[0].data[l].uv[:])
        print(n, o.name, [s.material.name for s in o.material_slots if s.material])
    P, N, U = map(np.array, (P, N, U))
    P = P - (P.max(0) + P.min(0)) / 2
    P = P / np.ptp(P, axis=0).max() * h
    N /= np.linalg.norm(N, axis=1, keepdims=True)
    key = np.c_[(P * 1e5).round(), (N * 30).round(), (U * 4096).round()].astype(int)
    q, a, i = np.unique(key, axis=0, return_index=True, return_inverse=True)
    i = i.ravel()
    fl = lambda p: np.stack([p[:, 0], p[:, 2], -p[:, 1]], 1)
    print(len(a), len(i) // 3, write(n, dict(pos=fl(P[a]), nor=fl(N[a]), uv=U[a] % 1.00001, tri=i.reshape(-1, 3), solid=0), False))
