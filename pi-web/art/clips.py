# Motion for every body: world turns of the twenty bones away from their rest, fifteen a second.
import sys
from paths import OUT, ROCKETBOX, ROOT
import json
import bpy
import numpy as np
from mathutils import Matrix, Quaternion
from rig import *

A = ROOT + 'Assets/'
M_ = A + 'Mixamo/Animations/'
R_ = A + 'Resources/StoryAnimations/'
X_ = ROCKETBOX + 'Animations/all_animations_max_motextr_xy/'
I_ = ROCKETBOX + 'Animations/all_animations_max_motextr_static/'
CLIPS = {
    'walk': (M_ + 'zombie walk.fbx', 0, 1, 1),
    'run': (M_ + 'zombie run.fbx', 0, 1, 1),
    'crawl': (M_ + 'zombie crawl.fbx', 0, 1, 1),
    'dash': (M_ + 'running crawl.fbx', 0, 1, 1),
    'attack': (M_ + 'zombie attack.fbx', 0, 1, 0),
    'bite': (M_ + 'zombie biting (2).fbx', 0, 1, 0),
    'neck': (M_ + 'zombie neck bite.fbx', 0, 1, 0),
    'scream': (M_ + 'zombie scream.fbx', 0, 1, 0),
    'hit': (M_ + 'zombie reaction hit.fbx', 0, 1, 0),
    'death': (M_ + 'zombie death.fbx', 0, 1, 0),
    'dying': (M_ + 'zombie dying.fbx', 0, 1, 0),
    'idle': (M_ + 'zombie idle.fbx', 0, 1, 1),
    'nervous': (R_ + 'm_idle_nervous_01.fbx', 0, 7, 1),
    'nervousF': (R_ + 'f_idle_nervous_01.fbx', 0, 7, 1),
    'still': (R_ + 'm_idle_neutral_01.fbx', 0, 2.5, 1),
    'knock': (R_ + 'm_knock_door.fbx', 0, 6, 0),
    # the living on their feet
    'rest': (I_ + 'm_idle_breathe_01.max.fbx', 0, 6, 1),
    'restF': (I_ + 'f_idle_breathe_01.max.fbx', 0, 6, 1),
    'stroll': (X_ + 'm_walk_neutral.max.fbx', 0, 1, 1),
    'strollF': (X_ + 'f_walk_neutral.max.fbx', 0, 1, 1),
    'jog': (X_ + 'm_run_neutral.max.fbx', 0, 1, 1),
    'jogF': (X_ + 'f_run_neutral.max.fbx', 0, 1, 1),
    # acting: what hands and shoulders do while somebody speaks, and while they listen
    'talk': (I_ + 'm_gestic_talk_neutral_01.max.fbx', 0, 7, 1),
    'talkF': (I_ + 'f_gestic_talk_neutral_01.max.fbx', 0, 7, 1),
    'plead': (I_ + 'm_gestic_talk_nervous_01.max.fbx', 0, 6, 1),
    'pleadF': (I_ + 'f_gestic_talk_nervous_01.max.fbx', 0, 6, 1),
    'sad': (I_ + 'm_gestic_talk_sad_01.max.fbx', 0, 6, 1),
    'sadF': (I_ + 'f_gestic_talk_sad_01.max.fbx', 0, 6, 1),
    'gladF': (I_ + 'f_gestic_talk_excited_01.max.fbx', 0, 5, 1),
    'listen': (I_ + 'm_gestic_listen_neutral_01.max.fbx', 0, 6, 1),
    'listenF': (I_ + 'f_gestic_listen_neutral_01.max.fbx', 0, 6, 1),
    'phone': (I_ + 'm_cell_phone_talk_01.max.fbx', 0, 6, 1),
    'hears': (I_ + 'm_cell_phone_listen_01.max.fbx', 0, 6, 1),
    'sit': (I_ + 'm_sit_chair_idle_neutral_01.max.fbx', 0, 5, 1),
    'sitF': (I_ + 'f_sit_chair_idle_neutral_01.max.fbx', 0, 5, 1),
    'crouch': (I_ + 'm_crouch_idle.max.fbx', 0, 4, 1),
    'search': (I_ + 'm_idle_look_around_01.max.fbx', 0, 5, 1),
}
RATE = 15
out = {}
blob = []
at = 0
for name, (path, start, seconds, loops) in CLIPS.items():
    arm, table, rest, yup, M, owner = load(path)
    scene = bpy.context.scene
    fps = scene.render.fps / scene.render.fps_base
    act = arm.animation_data.action
    a, b = act.frame_range
    if seconds > 1:
        b = min(b, a + seconds * fps)
    count = max(2, int(round((b - a) / fps * RATE)) + 1)
    times = np.linspace(a, b, count)
    Y = Matrix(yup.tolist())
    base = {k: (Y @ (arm.matrix_world @ arm.data.bones[v].matrix_local).to_3x3().normalized()) for k, v in table.items()}
    floor = min(rest[f'toe{s}'][1] for s in 'LR')
    hip = rest['hips'][1] - floor
    # sitting files rest sitting down: measure against the legs, or everybody would sit on air
    reach = rest['footL'][1] - floor + np.linalg.norm(rest['thighL'] - rest['shinL']) + np.linalg.norm(rest['shinL'] - rest['footL']) + rest['hips'][1] - rest['thighL'][1]
    if hip < reach * 0.85:
        hip = reach
    turns = np.zeros((count, len(BONES), 4))
    hips = np.zeros((count, 3))
    for i, t in enumerate(times):
        scene.frame_set(int(t), subframe=float(t % 1))
        W = {}
        for k, v in table.items():
            W[k] = Y @ (arm.matrix_world @ arm.pose.bones[v].matrix).to_3x3().normalized() @ base[k].inverted()
        for j, k in enumerate(BONES):
            m = W.get(k) or W.get(PARENT[k]) or W.get(PARENT[PARENT[k]])
            q = m.to_quaternion()
            q = np.array([q.x, q.y, q.z, q.w])
            turns[i, j] = -q if i and (q * turns[i - 1, j]).sum() < 0 else q
        p = yup @ np.array(arm.matrix_world @ arm.pose.bones[table['hips']].head)
        hips[i] = (p - [rest['hips'][0], floor, rest['hips'][2]]) / hip
    travel = hips[-1] - hips[0]
    travel[1] = 0
    speed = float(np.linalg.norm(travel)) / ((count - 1) / RATE)
    if loops:  # walk on the spot; the game moves the body
        hips -= np.linspace(0, 1, count)[:, None] * travel
        hips[:, [0, 2]] -= hips[:, [0, 2]].mean(0)
        # ease the end back into the start
        n = min(5, count // 4)
        for i in range(n):
            k = (i + 1) / (n + 1)
            j = count - n + i
            hips[j] = hips[j] * (1 - k) + hips[0] * k
            f = np.where((turns[j] * turns[0]).sum(-1, keepdims=True) < 0, -1, 1)
            turns[j] = turns[j] * (1 - k) + turns[0] * f * k
            turns[j] /= np.linalg.norm(turns[j], axis=-1, keepdims=True)
    else:
        hips[:, [0, 2]] -= hips[0, [0, 2]]
    data = np.concatenate([(turns * 32767).round().astype('<i2').reshape(count, -1), np.zeros((count, 0), '<i2')], 1)
    h = (hips * 8192).round().clip(-32767, 32767).astype('<i2')
    pack = np.concatenate([data, h], 1)
    blob.append(pack.tobytes())
    kids = {'hips': 'spine', 'spine': 'chest', 'chest': 'neck', 'neck': 'head'}
    for s in 'LR':
        kids.update(
            {
                f'shoulder{s}': f'arm{s}',
                f'arm{s}': f'fore{s}',
                f'fore{s}': f'hand{s}',
                f'hand{s}': f'grip{s}',
                f'thigh{s}': f'shin{s}',
                f'shin{s}': f'foot{s}',
                f'foot{s}': f'toe{s}',
            }
        )
    aim = {k: (rest[c] - rest[k]).round(4).tolist() for k, c in kids.items() if k in rest and c in rest}
    out[name] = dict(at=at, frames=count, loop=bool(loops), speed=round(speed, 3), rest=aim)
    at += pack.size
    print(name, count, 'speed', round(speed, 2), 'low', hips[:, 1].min().round(2), 'high', hips[:, 1].max().round(2))
json.dump(dict(rate=RATE, bones=BONES, clips=out), open(OUT + 'motion.json', 'w'))
open(OUT + 'motion.bin', 'wb').write(b''.join(blob))
print(at * 2, 'bytes')
