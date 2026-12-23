# Small things that fly about in a fight in Outbreak AR: a spent 9 mm casing, a spent shotgun shell,
# the frag grenade the player throws, and the capture trap thrown at a weakened zombie.
# They replace plain Unity shapes, which drew pink on the phone. Only colour is baked; the game sets how
# metallic each one is.
# blender -b --factory-startup -P fx.py -- <output folder>
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *


# ---------- looks ----------

def brass(nt, bsdf):
    # fired brass: warm yellow, darker where the powder burnt it
    burn = noise(nt, 40.0, 6.0, 0.6)
    b = ramp(nt, [(0.35, (0.62, 0.43, 0.13, 1)), (0.75, (0.36, 0.22, 0.07, 1))])
    nt.links.new(burn.outputs["Fac"], b.inputs["Fac"])
    nt.links.new(b.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.35


def red_hull(nt, bsdf):
    # ribbed red plastic, scuffed
    coord = nt.nodes.new("ShaderNodeTexCoord")
    wave = nt.nodes.new("ShaderNodeTexWave")
    wave.wave_type = 'BANDS'
    wave.bands_direction = 'X'
    wave.inputs["Scale"].default_value = 60.0
    nt.links.new(coord.outputs["Object"], wave.inputs["Vector"])
    ribs = ramp(nt, [(0.3, (0.34, 0.02, 0.015, 1)), (0.7, (0.2, 0.01, 0.01, 1))])
    nt.links.new(wave.outputs["Fac"], ribs.inputs["Fac"])
    nt.links.new(ribs.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.45


def olive_frag(nt, bsdf):
    # cast iron painted olive, worn to dark metal on the raised squares' edges
    wear = noise(nt, 30.0, 8.0, 0.7)
    w = ramp(nt, [(0.55, (0.075, 0.09, 0.035, 1)), (0.68, (0.05, 0.05, 0.045, 1))])
    nt.links.new(wear.outputs["Fac"], w.inputs["Fac"])
    nt.links.new(w.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.6


def steel(nt, bsdf):
    scratches = noise(nt, 50.0, 10.0, 0.7)
    s = ramp(nt, [(0.4, (0.25, 0.25, 0.26, 1)), (0.7, (0.12, 0.12, 0.13, 1))])
    nt.links.new(scratches.outputs["Fac"], s.inputs["Fac"])
    nt.links.new(s.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.35


def dark_casing(nt, bsdf):
    # the trap's body: dark grey composite with yellow hazard bands
    wave = nt.nodes.new("ShaderNodeTexWave")
    wave.wave_type = 'BANDS'
    wave.bands_direction = 'DIAGONAL'
    wave.wave_profile = 'SAW'
    wave.inputs["Scale"].default_value = 9.0
    stripes = ramp(nt, [(0.49, (0.035, 0.037, 0.04, 1)), (0.51, (0.05, 0.052, 0.056, 1))])
    nt.links.new(wave.outputs["Fac"], stripes.inputs["Fac"])
    nt.links.new(stripes.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.5


def cyan_panel(nt, bsdf):
    # the field emitter: bright cyan, so it reads as lit even before the game adds its glow
    bsdf.inputs["Base Color"].default_value = (0.2, 0.85, 1.0, 1)
    bsdf.inputs["Roughness"].default_value = 0.2


# ---------- shapes ----------

def cylinder(radius, depth, z, material, verts=16, x=0.0, y=0.0, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=(x, y, z), rotation=rotation)
    obj = bpy.context.object
    obj.data.materials.append(material)
    return obj


def hollow_top(obj, wall, depth):
    # open the top face into a tube mouth
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode='EDIT')
    bm = bmesh.from_edit_mesh(obj.data)
    top = max(bm.faces, key=lambda f: f.calc_center_median().z)
    bm.faces.ensure_lookup_table()
    res = bmesh.ops.inset_region(bm, faces=[top], thickness=wall, depth=0)
    bmesh.ops.translate(bm, vec=(0, 0, -depth), verts=top.verts)
    bmesh.update_edit_mesh(obj.data)
    bpy.ops.object.mode_set(mode='OBJECT')
    return obj


def casing():
    b = node_material("Brass", brass)
    body = hollow_top(cylinder(0.0048, 0.0175, 0.0012 + 0.0175 / 2, b), 0.0006, 0.012)
    rim = cylinder(0.0049, 0.0012, 0.0006, b)
    groove = cylinder(0.0042, 0.0012, 0.0012 + 0.0006, b)
    body.location.z += 0.0006
    return [body, rim, groove]


def shotgun_shell():
    b = node_material("Brass", brass)
    h = node_material("Hull", red_hull)
    head = cylinder(0.0108, 0.012, 0.0015 + 0.006, b, 20)
    rim = cylinder(0.0113, 0.0015, 0.00075, b, 20)
    hull = cylinder(0.0103, 0.052, 0.0135 + 0.026, h, 20)
    # the folded crimp on top: a shallow dimple
    crimp = cylinder(0.0098, 0.003, 0.0135 + 0.052 + 0.0015, h, 20)
    bpy.context.view_layer.objects.active = crimp
    bpy.ops.object.mode_set(mode='EDIT')
    bm = bmesh.from_edit_mesh(crimp.data)
    top = max(bm.faces, key=lambda f: f.calc_center_median().z)
    bmesh.ops.inset_region(bm, faces=[top], thickness=0.004, depth=-0.002)
    bmesh.update_edit_mesh(crimp.data)
    bpy.ops.object.mode_set(mode='OBJECT')
    return [head, rim, hull, crimp]


def grenade():
    o = node_material("Olive", olive_frag)
    s = node_material("Steel", steel)
    # the body: an egg of raised squares, cut by grooves (a real bump of rings and ribs, not just paint)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=0.03, location=(0, 0, 0.038))
    body = bpy.context.object
    body.scale = (1, 1, 1.22)
    bpy.ops.object.transform_apply(scale=True)
    bpy.ops.object.mode_set(mode='EDIT')
    bm = bmesh.from_edit_mesh(body.data)
    middle = [f for f in bm.faces if len(f.verts) == 4]
    bmesh.ops.inset_individual(bm, faces=middle, thickness=0.0012, depth=0.0016)
    bmesh.update_edit_mesh(body.data)
    bpy.ops.object.mode_set(mode='OBJECT')
    body.data.materials.append(o)
    top = 0.038 + 0.03 * 1.22
    neck = cylinder(0.0075, 0.012, top + 0.004, s, 12)
    fuze = cylinder(0.0095, 0.008, top + 0.013, s, 12)
    # the spoon: a strip from the fuze down along the body's shoulder
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0.021, 0, top - 0.01), rotation=(0, math.radians(-21), 0))
    lever = bpy.context.object
    lever.scale = (0.0025, 0.009, 0.05)
    bpy.ops.object.transform_apply(scale=True)
    lever.data.materials.append(s)
    # the pin ring on the other side of the fuze
    bpy.ops.mesh.primitive_torus_add(major_radius=0.009, minor_radius=0.0011, major_segments=16, minor_segments=6,
                                     location=(-0.017, 0, top + 0.012), rotation=(math.radians(90), 0, 0))
    ring = bpy.context.object
    ring.data.materials.append(s)
    return [body, neck, fuze, lever, ring]


def trap():
    d = node_material("Casing", dark_casing)
    s = node_material("Steel", steel)
    c = node_material("Field", cyan_panel)
    base = cylinder(0.06, 0.022, 0.011, d, 24)
    bpy.context.view_layer.objects.active = base
    bev = base.modifiers.new("b", 'BEVEL')
    bev.width = 0.004
    bev.segments = 2
    bpy.ops.object.modifier_apply(modifier="b")
    band = cylinder(0.0605, 0.005, 0.016, c, 24)
    dome = cylinder(0.034, 0.01, 0.027, s, 24)
    lens = cylinder(0.022, 0.004, 0.0335, c, 24)
    parts = [base, band, dome, lens]
    # three prongs that throw the containment field
    for k in range(3):
        a = k * math.tau / 3
        bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.006, radius2=0.002, depth=0.04,
                                        location=(math.cos(a) * 0.045, math.sin(a) * 0.045, 0.04))
        prong = bpy.context.object
        prong.data.materials.append(s)
        tip = cylinder(0.003, 0.004, 0.061, c, 8, math.cos(a) * 0.045, math.sin(a) * 0.045)
        parts += [prong, tip]
    return parts


run({"Casing": casing, "ShotgunShell": shotgun_shell, "Grenade": grenade, "Trap": trap}, "FX")
