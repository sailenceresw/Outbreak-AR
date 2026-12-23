# Gear the new zombie kinds wear in Outbreak AR, attached to their bones by the game:
#   RiotHelmet - a police riot helmet with its visor down (the Riot zombie; the visor is cracked, so headshots go through)
#   RiotVest   - a black stab vest with front and back plates (soaks most body shots until it breaks off)
#   BloaterSac - the swollen, glowing belly and pustules of the Bloater, which bursts when it dies
# The model's front is Blender -Y (Unity +Z after export).
# blender -b --factory-startup -P zombie_gear.py -- <output folder>
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *


# ---------- looks ----------

def scuffed_black(nt, bsdf):
    # matte black polymer, scuffed grey where it has been dragged along the ground
    wear = noise(nt, 18.0, 8.0, 0.7)
    w = ramp(nt, [(0.58, (0.022, 0.023, 0.026, 1)), (0.72, (0.09, 0.09, 0.095, 1))])
    nt.links.new(wear.outputs["Fac"], w.inputs["Fac"])
    nt.links.new(w.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.6


def visor(nt, bsdf):
    # smoked clear plastic with dried blood smeared across it
    smear = noise(nt, 6.0, 4.0, 0.5)
    s = ramp(nt, [(0.55, (0.08, 0.1, 0.12, 1)), (0.7, (0.2, 0.02, 0.015, 1))])
    nt.links.new(smear.outputs["Fac"], s.inputs["Fac"])
    nt.links.new(s.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.15


def cloth(nt, bsdf):
    # dark navy vest fabric, stained
    dirt = noise(nt, 12.0, 6.0, 0.6)
    d = ramp(nt, [(0.45, (0.025, 0.03, 0.045, 1)), (0.75, (0.06, 0.045, 0.03, 1))])
    nt.links.new(dirt.outputs["Fac"], d.inputs["Fac"])
    nt.links.new(d.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85


def reflective(nt, bsdf):
    bsdf.inputs["Base Color"].default_value = (0.55, 0.55, 0.5, 1)
    bsdf.inputs["Roughness"].default_value = 0.35


def bloated_skin(nt, bsdf):
    # stretched, sickly skin: yellow-green with dark veins running over it
    coord = nt.nodes.new("ShaderNodeTexCoord")
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.feature = 'DISTANCE_TO_EDGE'
    vor.inputs["Scale"].default_value = 9.0
    nt.links.new(coord.outputs["Object"], vor.inputs["Vector"])
    veins = ramp(nt, [(0.0, (0.12, 0.05, 0.08, 1)), (0.05, (0.42, 0.45, 0.16, 1)), (0.5, (0.58, 0.6, 0.22, 1))])
    nt.links.new(vor.outputs["Distance"], veins.inputs["Fac"])
    blotch = noise(nt, 5.0, 4.0, 0.5)
    b = ramp(nt, [(0.4, (1, 1, 1, 1)), (0.75, (0.55, 0.45, 0.35, 1))])
    nt.links.new(blotch.outputs["Fac"], b.inputs["Fac"])
    m = nt.nodes.new("ShaderNodeMix")
    m.data_type = 'RGBA'
    m.blend_type = 'MULTIPLY'
    m.inputs["Factor"].default_value = 1.0
    nt.links.new(veins.outputs["Color"], m.inputs["A"])
    nt.links.new(b.outputs["Color"], m.inputs["B"])
    nt.links.new(m.outputs["Result"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.3


def pustule(nt, bsdf):
    # glowing yellow-green boils; the game adds the glow on top
    bsdf.inputs["Base Color"].default_value = (0.75, 0.95, 0.2, 1)
    bsdf.inputs["Roughness"].default_value = 0.2


# ---------- shapes ----------

def box(size, location, material, bevel=0.006, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location, rotation=rotation)
    obj = bpy.context.object
    obj.scale = size
    bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        b = obj.modifiers.new("b", 'BEVEL')
        b.width = bevel
        b.segments = 2
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier="b")
    obj.data.materials.append(material)
    return obj


def blob(radius, location, material, scale=(1, 1, 1), subdiv=2, lumpy=0.0, seed=0):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=radius, location=location)
    obj = bpy.context.object
    obj.scale = scale
    bpy.ops.object.transform_apply(scale=True)
    if lumpy > 0:
        random.seed(seed)
        for v in obj.data.vertices:
            v.co += v.normal * random.uniform(-lumpy, lumpy) * radius
    obj.data.materials.append(material)
    shade(obj, 70)
    return obj


def shell(radius, location, material, cut_z, scale=(1, 1, 1), thickness=0.008, segments=24):
    # the part of a sphere above cut_z (in its own space), given a wall
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=segments // 2, radius=radius)
    obj = bpy.context.object
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, cut_z),
                           plane_no=(0, 0, 1), clear_inner=True)
    bm.to_mesh(obj.data)
    bm.free()
    obj.scale = scale
    obj.location = location
    bpy.ops.object.transform_apply(location=True, scale=True)
    s = obj.modifiers.new("s", 'SOLIDIFY')
    s.thickness = thickness
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier="s")
    obj.data.materials.append(material)
    return obj


# ---------- items ----------

def riot_helmet():
    black = node_material("Polymer", scuffed_black)
    glass = node_material("Visor", visor)
    parts = []
    # the dome, slightly longer front to back than across
    parts.append(shell(0.13, (0, 0, 0), black, -0.02, scale=(0.95, 1.08, 0.95), thickness=0.012))
    # a padded rim around the bottom edge
    bpy.ops.mesh.primitive_torus_add(major_radius=0.122, minor_radius=0.012, location=(0, 0, -0.018))
    rim = bpy.context.object
    rim.scale = (0.95, 1.08, 1)
    bpy.ops.object.transform_apply(scale=True)
    rim.data.materials.append(black)
    parts.append(rim)
    # the visor: a curved sheet of the front half of a bigger sphere, hinged at the temples
    v = shell(0.145, (0, 0, 0), glass, -0.2, scale=(0.98, 1.05, 1.0), thickness=0.005, segments=28)
    bm = bmesh.new()
    bm.from_mesh(v.data)
    # keep only the front lower band, where a visor sits over the face
    doomed = [f for f in bm.faces if f.calc_center_median().y > -0.035 or f.calc_center_median().z > 0.03
              or f.calc_center_median().z < -0.1]
    bmesh.ops.delete(bm, geom=doomed, context='FACES')
    bm.to_mesh(v.data)
    bm.free()
    parts.append(v)
    # visor hinges and the brow ridge it folds up under
    for x in (-0.128, 0.128):
        bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.018, depth=0.014, location=(x, -0.02, 0.0),
                                            rotation=(0, math.radians(90), 0))
        h = bpy.context.object
        h.data.materials.append(black)
        parts.append(h)
    # the neck guard flap at the back
    parts.append(box((0.2, 0.012, 0.07), (0, 0.13, -0.06), black, 0.004, rotation=(math.radians(-15), 0, 0)))
    return parts


def riot_vest():
    navy = node_material("Vest", cloth)
    plate = node_material("Plate", scuffed_black)
    band = node_material("Band", reflective)
    parts = []
    # front and back panels, curved a little round the body by angled side pieces
    parts.append(box((0.3, 0.04, 0.42), (0, -0.14, 0), navy, 0.012))
    parts.append(box((0.3, 0.04, 0.44), (0, 0.14, 0.01), navy, 0.012))
    for x in (-1, 1):
        parts.append(box((0.04, 0.2, 0.3), (x * 0.18, 0, -0.04), navy, 0.012))
        parts.append(box((0.07, 0.07, 0.04), (x * 0.155, -0.11, 0.0), navy, 0.01, rotation=(0, 0, math.radians(x * 30))))
        parts.append(box((0.07, 0.07, 0.04), (x * 0.155, 0.11, 0.0), navy, 0.01, rotation=(0, 0, math.radians(-x * 30))))
        # shoulder straps over the top
        parts.append(box((0.07, 0.3, 0.03), (x * 0.1, 0, 0.215), navy, 0.01))
    # hard plates over the chest and back, and a reflective band across both
    parts.append(box((0.24, 0.025, 0.26), (0, -0.168, 0.05), plate, 0.01))
    parts.append(box((0.24, 0.025, 0.28), (0, 0.168, 0.05), plate, 0.01))
    parts.append(box((0.305, 0.045, 0.035), (0, -0.142, -0.15), band, 0.004))
    parts.append(box((0.305, 0.045, 0.035), (0, 0.142, -0.15), band, 0.004))
    # pouches on the front
    for x in (-0.09, 0, 0.09):
        parts.append(box((0.07, 0.035, 0.08), (x, -0.175, -0.13), navy, 0.01))
    return parts


def bloater_sac():
    skin = node_material("Skin", bloated_skin)
    boil = node_material("Boil", pustule)
    parts = []
    # the swollen belly, pushed out in front and sagging low
    parts.append(blob(0.2, (0, -0.08, -0.05), skin, scale=(1.05, 0.8, 1.0), subdiv=3, lumpy=0.06, seed=3))
    # a second, smaller swelling over one side of the chest
    parts.append(blob(0.11, (0.09, -0.06, 0.17), skin, scale=(1.0, 0.8, 0.9), subdiv=3, lumpy=0.08, seed=5))
    # boils over the belly and shoulders
    # boils sit half sunk into the swellings, on the side that faces out
    random.seed(11)
    swellings = [((0, -0.08, -0.05), (0.21, 0.16, 0.2), 7), ((0.09, -0.06, 0.17), (0.11, 0.088, 0.099), 3)]
    i = 0
    for centre, radii, count in swellings:
        for _ in range(count):
            d = Vector((random.uniform(-0.9, 0.9), random.uniform(-1.0, -0.35), random.uniform(-0.8, 0.8))).normalized()
            p = Vector(centre) + Vector((d.x * radii[0], d.y * radii[1], d.z * radii[2])) * 0.97
            parts.append(blob(random.uniform(0.02, 0.036), tuple(p), boil, subdiv=2, lumpy=0.1, seed=20 + i))
            i += 1
    return parts


run({"RiotHelmet": riot_helmet, "RiotVest": riot_vest, "BloaterSac": bloater_sac}, "GEAR")
