# Reads any of the game's rigs (Mixamo or Rocketbox) into the same twenty bones: y up, facing +z, metres.
import sys
from paths import OUT, ROOT
import bpy
import numpy as np

BONES = [
    'hips',
    'spine',
    'chest',
    'neck',
    'head',
    'jaw',
    'shoulderL',
    'armL',
    'foreL',
    'handL',
    'gripL',
    'shoulderR',
    'armR',
    'foreR',
    'handR',
    'gripR',
    'thighL',
    'shinL',
    'footL',
    'thighR',
    'shinR',
    'footR',
]
PARENT = {'hips': None, 'spine': 'hips', 'chest': 'spine', 'neck': 'chest', 'head': 'neck', 'jaw': 'head'}
for s in 'LR':
    PARENT.update(
        {
            f'shoulder{s}': 'chest',
            f'arm{s}': f'shoulder{s}',
            f'fore{s}': f'arm{s}',
            f'hand{s}': f'fore{s}',
            f'grip{s}': f'hand{s}',
            f'thigh{s}': 'hips',
            f'shin{s}': f'thigh{s}',
            f'foot{s}': f'shin{s}',
        }
    )
MIX = {'hips': 'Hips', 'spine': 'Spine', 'chest': 'Spine2', 'neck': 'Neck', 'head': 'Head', 'eyeL': 'LeftEye', 'eyeR': 'RightEye'}
BIP = {'hips': 'Pelvis', 'spine': 'Spine', 'chest': 'Spine2', 'neck': 'Neck', 'head': 'Head', 'jaw': 'MJaw', 'eyeL': 'LEye', 'eyeR': 'REye'}
for s, side in (('L', 'Left'), ('R', 'Right')):
    MIX.update(
        {
            f'shoulder{s}': side + 'Shoulder',
            f'arm{s}': side + 'Arm',
            f'fore{s}': side + 'ForeArm',
            f'hand{s}': side + 'Hand',
            f'grip{s}': side + 'HandMiddle1',
            f'thigh{s}': side + 'UpLeg',
            f'shin{s}': side + 'Leg',
            f'foot{s}': side + 'Foot',
            f'toe{s}': side + 'ToeBase',
        }
    )
    BIP.update(
        {
            f'shoulder{s}': f'{s} Clavicle',
            f'arm{s}': f'{s} UpperArm',
            f'fore{s}': f'{s} Forearm',
            f'hand{s}': f'{s} Hand',
            f'grip{s}': f'{s} Finger2',
            f'thigh{s}': f'{s} Thigh',
            f'shin{s}': f'{s} Calf',
            f'foot{s}': f'{s} Foot',
            f'toe{s}': f'{s} Toe0',
        }
    )
# Three joints in each finger, thumb first. Only the survivors have them: a player sees their own hands round a gun.
FINGERS = [f'{s}{f}{j}' for s in 'LR' for f in range(5) for j in range(3)]
finger_bone = lambda n: f'Bip01 {n[0]} Finger{n[1]}' + (n[2] if n[2] != '0' else '')
finger_parent = lambda n: f'hand{n[0]}' if n[2] == '0' else n[:2] + str(int(n[2]) - 1)
clean = lambda k: 'head' if k.startswith('eye') else k.replace('toe', 'foot')


def load(path, fingers=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    mix = any('mixamorig' in b.name for b in arm.data.bones)
    pre = 'mixamorig:' if mix else 'Bip01 '
    table = {k: pre + v for k, v in (MIX if mix else BIP).items() if pre + v in arm.data.bones}
    M = np.array(arm.matrix_world)
    at = lambda n: (M @ np.append(arm.data.bones[n].head_local, 1))[:3]
    rest = {k: at(v) for k, v in table.items()}
    # turn to face -y in Blender, using the feet
    f = sum(rest[f'toe{s}'] - rest[f'foot{s}'] for s in 'LR')
    a = np.arctan2(f[0], -f[1])
    c, s_ = np.cos(-a), np.sin(-a)
    face = np.array([[c, -s_, 0], [s_, c, 0], [0, 0, 1]])
    yup = np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]]) @ face
    rest = {k: yup @ v for k, v in rest.items()}
    if 'jaw' not in rest:
        rest['jaw'] = rest['head'] + [0, 0.02, 0.02]
    for s in 'LR':
        if f'grip{s}' not in rest:
            rest[f'grip{s}'] = rest[f'hand{s}'] + (rest[f'hand{s}'] - rest[f'fore{s}']) * 0.35

    if fingers:
        rest.update({f: yup @ at(finger_bone(f)) for f in FINGERS})
    jointed = {finger_bone(f): f for f in FINGERS} if fingers else {}

    def owner(name):
        if name in jointed:
            return jointed[name]
        n = name[len(pre) :] if name.startswith(pre) else name
        back = {v[len(pre) :]: k for k, v in table.items()}
        if n in back:
            return clean(back[n])
        for s, side in (('L', 'Left'), ('R', 'Right')):
            if mix and n.startswith(side + 'Hand'):
                return f'hand{s}' if 'Thumb' in n else f'grip{s}'
            if not mix and n.startswith(f'{s} Finger'):
                return f'hand{s}' if n.startswith(f'{s} Finger0') else f'grip{s}'
            if n.startswith((side + 'Toe', f'{s} Toe')):
                return f'foot{s}'
        b = arm.data.bones.get(name)
        while b is not None and b.parent is not None:
            b = b.parent
            m = b.name[len(pre) :]
            if m in back:
                return clean(back[m])
        return 'hips'

    return arm, table, rest, yup, M, owner
