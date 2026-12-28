# The dog, from Microsoft Rocketbox (MIT): its mesh and bones, y up and facing +z. dog.js moves it; it has no clips.
import sys
from paths import OUT, ROCKETBOX, ROOT
import bpy
import numpy as np
from PIL import Image
from pack import picture, write

A = ROCKETBOX + 'Animals/Dog_GermanShepard_01/'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=A + 'Export/Dog_GermanShepard_01.fbx')
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
o = next(o for o in bpy.data.objects if o.type == 'MESH')
arm.data.pose_position = 'REST'
bpy.context.view_layer.update()
YUP = np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]])
names = [b.name.replace('dog ', '').replace('Xtra ', '').replace(' ', '') for b in arm.data.bones]
index = {b.name: i for i, b in enumerate(arm.data.bones)}
M = np.array(arm.matrix_world)
rest = np.array([(M @ np.append(b.head_local, 1))[:3] for b in arm.data.bones]) @ YUP.T
m = o.data
m.calc_loop_triangles()
loops = np.array([t.loops[:] for t in m.loop_triangles]).ravel()
vert = np.array([l.vertex_index for l in m.loops])
mw = np.array(o.matrix_world)
co = (np.array([v.co[:] for v in m.vertices]) @ mw[:3, :3].T + mw[:3, 3]) @ YUP.T
nor = np.array([n.vector[:] for n in m.corner_normals]) @ np.linalg.inv(mw[:3, :3]) @ YUP.T
nor /= np.maximum(np.linalg.norm(nor, axis=1, keepdims=True), 1e-9)
uv = np.array([d.uv[:] for d in m.uv_layers[0].data]) % 1.00001
w = np.zeros((len(co), len(names)))
for v in m.vertices:
    for g in v.groups:
        name = o.vertex_groups[g.group].name
        if name in index:
            w[v.index, index[name]] += g.weight
key = np.c_[vert[loops], (uv[loops] * 8192).round(), (nor[loops] * 30).round()].astype(int)
_, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
l = loops[first]
floor = co[:, 1].min()
co[:, 1] -= floor
rest[:, 1] -= floor
eyes = np.array([rest[names.index('EyeL')], rest[names.index('EyeR')]])
parents = [-1 if b.parent is None else index[b.parent.name] for b in arm.data.bones]
print(len(l), 'verts', len(inv) // 3, 'triangles', 'low', co.min(0).round(2), 'high', co.max(0).round(2), 'head', rest[names.index('Head')].round(2))
write('dog', dict(pos=co[vert[l]], nor=nor[l], uv=uv[l], sk=w[vert[l]] / np.maximum(w[vert[l]].sum(1, keepdims=True), 1e-6), tri=inv.reshape(-1, 3), solid=len(inv) // 3, eyes=eyes, rest=rest, parents=parents, names=names))
Image.open(A + 'Textures/shepherd_dog_color.tga').save(OUT + 'dog-colour.png')
print(picture('dog-colour.png', 'dog', (512, 512), 84))
