import sys
from paths import OUT, ROCKETBOX, ROOT

S = ROOT + 'Assets/Resources/'
T = S + 'StoryCharacters/Textures/'
Z = S + 'ZombieModels/Textures/'


def town(f, n, dead=None, tris=6200, size=1024, **k):
    return dict(
        file=S + f'StoryCharacters/{f}.fbx',
        tris=tris,
        size=size,
        dead=dead,
        parts={
            f'{n}_body': (T + f'{n}_body_color.png', T + f'{n}_body_normal.png', 'body'),
            f'{n}_head': (T + f'{n}_head_color.png', T + f'{n}_head_normal.png', 'head'),
            f'{n}_opacity': (T + f'{n}_opacity_color.png', None, 'hair'),
        },
        **k,
    )


CAST = {
    'girl': dict(
        file=S + 'ZombieModels/Zombiegirl.fbx',
        tris=7600,
        size=1024,
        parts={
            k: (Z + 'Zombiegirl/zombie_diffuse.png', Z + 'Zombiegirl/zombie_normal.png', 'all')
            for k in ('ZombieGirl_body_Material', 'ZombieGirl_Material', 'ZombieGirl_Material.001')
        },
    ),
    'soldier': dict(
        file=S + 'ZombieModels/Warzombie.fbx',
        tris=8000,
        size=1024,
        clean=True,
        parts={'WorldWar_zombie_material': (Z + 'Warzombie/world_war_zombie_diffuse.png', Z + 'Warzombie/world_war_zombie_normal.png', 'all')},
    ),
    'neighbour': town('Town1', 'f005', dead=11),
    'shopkeeper': town('Town2', 'f003', dead=23),
    'jogger': town('Town3', 'm011', dead=37),
    'student': town('Town4', 'm002', dead=52),
    'dinesh': dict(
        file=S + 'BossModels/Dinesh.fbx',
        tris=7500,
        size=1024,
        dead=61,
        soft=True,
        parts={
            'm152_body': (S + 'BossModels/Textures/m152_body_dead.png', T + 'm152_body_normal.png', 'body'),
            'm152_head': (S + 'BossModels/Textures/m152_head_dead.png', T + 'm152_head_normal.png', 'head'),
            'm152_opacity': (T + 'm152_opacity_color.png', None, 'hair'),
        },
    ),
    'mira': town('Mira', 'f012', size=2048, tris=8000),
    'suraj': town('Suraj', 'm006', size=2048, tris=8000),
    'asha': town('Asha', 'f153', size=2048, tris=8600),
    'town1': town('Town1', 'f005'),
    'town2': town('Town2', 'f003'),
    'town3': town('Town3', 'm011'),
    'town4': town('Town4', 'm002'),
}
# Dinesh before the fever, for the days his diary tells of
CAST['karki'] = dict(
    CAST['dinesh'],
    dead=None,
    parts={'m152_body': (T + 'm152_body_color.png', T + 'm152_body_normal.png', 'body'), 'm152_head': (T + 'm152_head_color.png', T + 'm152_head_normal.png', 'head'), 'm152_opacity': (T + 'm152_opacity_color.png', None, 'hair')},
)
CAST['asha']['parts']['f153_stetoskop'] = (T + 'f153_stetoskop_color.png', None, 'extra')


# The survivors a player can be, straight from Microsoft Rocketbox. gear names what gets a corner of the picture beside
# the head: helmets, masks, belts. Glass is left out, because the game's skin is either there or not.
def survivor(folder, n, dead, gear=(), body='body_color', hair=False, group='Professions'):
    at = ROCKETBOX + f'Avatars/{group}/{folder}/'
    t = at + f'Textures/{n}_'
    parts = {
        f'{n}_body': (t + body + '.tga', t + 'body_normal.tga', 'body'),
        f'{n}_head': (t + 'head_color.tga', t + 'head_normal.tga', 'head'),
    }
    if hair:
        parts[f'{n}_opacity'] = (t + 'opacity_color.tga', None, 'hair')
    slots, x = {}, 0.5
    for name, wide in gear:
        slots[name] = (x, 0.56, wide, 0.44)
        parts[f'{n}_{name}'] = (t + f'{name}_color.tga', t + f'{name}_normal.tga', name)
        x += wide
    return dict(file=at + f'Export/{folder}.fbx', tris=16000, size=2048 if dead else 3072, dead=dead, parts=parts, slots=slots, fingers=True)


SURVIVORS = {
    'seven': ('Male_Adult_06', 'm011', dict(hair=True, group='Adults')),
    'gardener': ('Gardener_Male_01', 'm106', dict(hair=True)),
    'medic': ('Medical_Female_03', 'f154', dict(hair=True, body='body_color_blue')),
    'builder': ('Construction_Male_08', 'm108', dict(gear=(('helmet', 0.5),))),
    'lumber': ('Delivery_Male_01', 'm112', {}),
    'fire': ('Fire_Male_07', 'm139', dict(gear=(('helmet', 0.2), ('mask', 0.25), ('flashlight', 0.05)))),
    'riot': ('Police_Female_01', 'm157', dict(gear=(('helmet', 0.25), ('equipment', 0.25)))),
}
for i, (name, (folder, n, more)) in enumerate(SURVIVORS.items()):
    CAST[name] = survivor(folder, n, None, **more)
    # and how the others meet them if they fall
    CAST[name + '-dead'] = survivor(folder, n, 59 + i * 12, **more)
