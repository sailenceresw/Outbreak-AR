"""The other guns: revolver, shotgun, submachine gun and rifle by Quaternius (CC0), and this game's own crossbow.

Softens their edges, paints wood grain, scratches, bare metal and grime, and lines each grip up with the pistol's,
so the hands made by gun.py fit all of them. Run squeeze.py afterwards."""

from paths import OUT, ROOT
import bpy
import cv2
import numpy as np
from pack import O, picture, write

A = ROOT + 'Assets/Resources/Weapons/'
# where the hand holds it (forward, up) in the model's own units, and how many metres one unit is
GUNS = {
    'Revolver': ((-0.02, 0.06), 0.148),
    'Shotgun': ((0.0, -0.02), 0.142),
    'SMG': ((0.03, -0.08), 0.125),
    'Rifle': ((0.1, 0.02), 0.145),
    'Crossbow': ((-0.19, 0.045), 0.82),
}
HAND = np.array([0, -0.035, 0.045])  # the middle of the pistol's grip, in the game's axes
SIDE = 1024
# colour, metalness, roughness
STUFF = {
    'Wood': ('#7a4a2a', 0, 0.55), 'DarkWood': ('#5a3420', 0, 0.55),
    'Metal': ('#54575b', 1, 0.42), 'LightMetal': ('#8b8f94', 1, 0.34), 'DarkMetal': ('#3a3c40', 1, 0.48),
    'Grey': ('#2e3033', 0.6, 0.55), 'Black': ('#1b1c1e', 0, 0.7),
    'Main': ('#2b2f2c', 0.1, 0.62), 'MainDark': ('#202321', 0.1, 0.66), 'MainLight': ('#3f4540', 0.1, 0.58),
}
linear = lambda h: [(int(h[i : i + 2], 16) / 255) ** 2.2 for i in (1, 3, 5)] + [1]


def paint(name, own=None):
    """A material that shows either its colour or its metalness and roughness as light, ready to bake."""
    tint, metal, rough = STUFF.get(name, ('#54575b', 0.35, 0.55))
    m = bpy.data.materials.new('paint-' + name)
    m.use_nodes = True
    t, n = m.node_tree, m.node_tree.nodes
    n.clear()

    def node(kind, **values):
        x = n.new(kind)
        for k, v in values.items():
            setattr(x, k, v)
        return x

    def mix(a, b, factor, how='MIX'):
        x = node('ShaderNodeMix', data_type='RGBA', blend_type=how)
        for socket, value in ((x.inputs[6], a), (x.inputs[7], b), (x.inputs[0], factor)):
            if hasattr(value, 'links') or hasattr(value, 'is_output'):
                t.links.new(value, socket)
            else:
                socket.default_value = value
        return x.outputs[2]

    def ramp(value, low, high):
        x = node('ShaderNodeMapRange')
        t.links.new(value, x.inputs[0])
        x.inputs[1].default_value, x.inputs[2].default_value = low, high
        return x.outputs[0]

    def noise(scale, detail=4, stretch=(1, 1, 1)):
        c, g, x = node('ShaderNodeTexCoord'), node('ShaderNodeMapping'), node('ShaderNodeTexNoise')
        g.inputs['Scale'].default_value = stretch
        x.inputs['Scale'].default_value, x.inputs['Detail'].default_value = scale, detail
        t.links.new(c.outputs['Object'], g.inputs[0])
        t.links.new(g.outputs[0], x.inputs['Vector'])
        return x.outputs[0]

    def product(a, b):
        x = node('ShaderNodeMath', operation='MULTIPLY')
        t.links.new(a, x.inputs[0])
        if hasattr(b, 'links'):
            t.links.new(b, x.inputs[1])
        else:
            x.inputs[1].default_value = b
        return x.outputs[0]

    # edges: where the smoothed normal leaves the true one
    bevel, true = node('ShaderNodeBevel', samples=6), node('ShaderNodeNewGeometry')
    bevel.inputs[0].default_value = 0.006
    dot = node('ShaderNodeVectorMath', operation='DOT_PRODUCT')
    t.links.new(bevel.outputs[0], dot.inputs[0])
    t.links.new(true.outputs['Normal'], dot.inputs[1])
    edge = ramp(dot.outputs['Value'], 0.995, 0.86)
    worn = product(edge, ramp(noise(60), 0.42, 0.62))
    shade = node('ShaderNodeAmbientOcclusion', samples=12)
    shade.inputs['Distance'].default_value = 0.03
    dark = shade.outputs['AO']

    wood = 'Wood' in name
    base = linear(tint)
    if own:
        x = node('ShaderNodeTexImage', image=own)
        layer = node('ShaderNodeUVMap', uv_map='own')
        t.links.new(layer.outputs[0], x.inputs[0])
        base = x.outputs[0]
    if wood:
        grain = noise(26, 7, (0.18, 2.4, 2.4))
        base = mix([c * 0.42 for c in base[:3]] + [1], [min(1, c * 1.5) for c in base[:3]] + [1], ramp(grain, 0.34, 0.66))
    else:
        base = mix(base, mix(base, [0.35, 0.35, 0.35, 1], 1.0, 'MULTIPLY'), ramp(noise(9, 6), 0.42, 0.75))
    scratch = ramp(noise(90, 2, (0.12, 1, 1)), 0.66, 0.72)
    bare = linear('#b9a07c') if wood else linear('#a9adb2')
    colour = mix(base, bare, product(worn, 0.75 if not wood else 0.45))
    colour = mix(colour, bare, product(scratch, 0.16))
    grime = ramp(noise(14, 5), 0.5, 0.7)
    colour = mix(colour, linear('#1d1610'), product(grime, 0.38))
    blood = ramp(noise(7, 6), 0.66, 0.7)
    colour = mix(colour, linear('#2c0705'), product(blood, 0.7))
    ground = node('ShaderNodeMapRange')
    t.links.new(dark, ground.inputs[0])
    ground.inputs[3].default_value = 0.25
    colour = mix(colour, ground.outputs[0], 1.0, 'MULTIPLY')
    # blue is metalness and green is roughness, the way three.js reads them
    surface = mix([1, rough, metal, 1], [1, 0.3, 0 if wood else 1, 1], product(worn, 0.8))
    surface = mix(surface, [1, 0.92, 0.1, 1], product(grime, 0.6))

    glow, out = node('ShaderNodeEmission'), node('ShaderNodeOutputMaterial')
    t.links.new(glow.outputs[0], out.inputs[0])
    m['colour'], m['surface'] = colour.node.name, surface.node.name
    target = node('ShaderNodeTexImage')
    target.name = 'target'
    n.active = target
    return m


def show(m, what):
    n = m.node_tree.nodes
    glow = next(x for x in n if x.type == 'EMISSION')
    m.node_tree.links.new(n[m[what]].outputs[2], glow.inputs[0])


def make(name):
    (forward, up), size = GUNS[name]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=A + name + '.fbx')
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.samples = 12
    s.render.bake.margin = 6
    s.view_settings.view_transform = 'Standard'
    o = next(x for x in bpy.data.objects if x.type == 'MESH')
    for x in list(bpy.data.objects):
        if x is not o:
            bpy.data.objects.remove(x)
    # metres, the grip in the hand, and the barrel along the same axis for all of them (blender -y)
    c = np.array([o.matrix_world @ v.co for v in o.data.vertices])
    if name != 'Crossbow':
        c = np.stack([c[:, 1], -c[:, 0], c[:, 2]], 1)  # its muzzle points along +x
    c = (c - [0, -forward, up]) * size + [0, HAND[2], HAND[1]]
    o.parent = None
    o.matrix_world.identity()
    o.data.vertices.foreach_set('co', c.ravel())
    o.data.update()
    own = None
    if name == 'Crossbow':
        own = bpy.data.images.load(A + 'Textures/Crossbow_color.png')
        o.data.uv_layers[0].name = 'own'
    for i, slot in enumerate(o.material_slots):
        slot.material = paint(slot.material.name.split('.')[0], own)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    weld = o.modifiers.new('w', 'WELD')
    weld.merge_threshold = 0.00005
    b = o.modifiers.new('b', 'BEVEL')
    b.width, b.segments, b.limit_method, b.angle_limit, b.harden_normals = 0.0011, 2, 'ANGLE', np.radians(28), True
    for mod in ('w', 'b'):
        bpy.ops.object.modifier_apply(modifier=mod)
    bpy.ops.object.shade_smooth_by_angle(angle=np.radians(40))
    layer = o.data.uv_layers.new(name='bake')
    o.data.uv_layers.active = layer
    layer.active_render = True
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=np.radians(60), island_margin=0.004)
    bpy.ops.object.mode_set(mode='OBJECT')
    low = name.lower()
    for what, end in (('colour', ''), ('surface', '-s')):
        image = bpy.data.images.new(what, SIDE, SIDE, float_buffer=True)
        image.colorspace_settings.name = 'Non-Color'
        for slot in o.material_slots:
            show(slot.material, what)
            slot.material.node_tree.nodes['target'].image = image
        bpy.ops.object.bake(type='EMIT')
        a = np.empty(SIDE * SIDE * 4, np.float32)
        image.pixels.foreach_get(a)
        a = np.clip(a.reshape(SIDE, SIDE, 4)[::-1, :, 2::-1], 0, 1)
        if what == 'colour':
            a = a ** (1 / 2.2)
        cv2.imwrite(f'{O}{low}-{what}.png', (a * 255).astype(np.uint8))
        picture(f'{low}-{what}.png', 'arm-' + low + end, None if not end else (512, 512), 80)
    m = o.data
    m.calc_loop_triangles()
    loops = np.empty(len(m.loop_triangles) * 3, int)
    m.loop_triangles.foreach_get('loops', loops)
    index = np.empty(len(m.loops), int)
    m.loops.foreach_get('vertex_index', index)
    uv = np.empty(len(m.loops) * 2)
    m.uv_layers['bake'].data.foreach_get('uv', uv)
    co = np.empty(len(m.vertices) * 3)
    m.vertices.foreach_get('co', co)
    nor = np.empty(len(m.loops) * 3)
    m.corner_normals.foreach_get('vector', nor)
    p, n, u = co.reshape(-1, 3)[index[loops]], nor.reshape(-1, 3)[loops], uv.reshape(-1, 2)[loops]
    key = np.c_[(p * 1e5).round(), (n * 30).round(), (u * 8192).round()].astype(int)
    _, first, inverse = np.unique(key, axis=0, return_index=True, return_inverse=True)
    flip = lambda v: np.stack([-v[:, 0], v[:, 2], v[:, 1]], 1)  # game axes: the barrel points down -z
    pos = flip(p[first])
    u = u[first]
    u[:, 1] = u[:, 1] if FLIP is False else 1 - u[:, 1]
    faces = inverse.ravel().reshape(-1, 3)
    print(name, len(first), 'corners', len(faces), 'faces', write('arm-' + low, dict(pos=pos, nor=flip(n[first]), uv=u, tri=faces, solid=len(faces)), False), pos.min(0).round(3), pos.max(0).round(3))


FLIP = True
if __name__ == '__main__':
    for gun in GUNS:
        make(gun)
