import sys
from paths import OUT, ROOT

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
CAST['asha']['parts']['f153_stetoskop'] = (T + 'f153_stetoskop_color.png', None, 'extra')
