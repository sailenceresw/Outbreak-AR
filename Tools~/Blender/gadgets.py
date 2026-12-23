# Gadgets the player crafts at the workbench and sets down in a fight in Outbreak AR:
#   TurretBase + TurretHead - a scrap-built sentry gun; the game turns the head towards zombies
#   Mine                    - a proximity mine with a red arming light
#   Decoy                   - an alarm clock taped to a gas canister: it rings, draws the horde, then blows
#   Wire                    - a coil of barbed wire on two crossed stakes; slows and cuts what walks through
# Fronts and muzzles point along Blender -Y (Unity +Z after export).
# blender -b --factory-startup -P gadgets.py -- <output folder>
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *


# ---------- looks ----------

def gunmetal(nt, bsdf):
    scratches = noise(nt, 45.0, 10.0, 0.7)
    s = ramp(nt, [(0.4, (0.12, 0.125, 0.13, 1)), (0.7, (0.05, 0.05, 0.055, 1))])
    nt.links.new(scratches.outputs["Fac"], s.inputs["Fac"])
    nt.links.new(s.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.4


def olive_paint(nt, bsdf):
    # army olive, chipped to bare metal
    wear = noise(nt, 22.0, 8.0, 0.7)
    w = ramp(nt, [(0.6, (0.11, 0.13, 0.06, 1)), (0.72, (0.2, 0.19, 0.17, 1))])
    nt.links.new(wear.outputs["Fac"], w.inputs["Fac"])
    nt.links.new(w.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.6


def rust(nt, bsdf):
    rusty_metal(nt, bsdf)


def red_light(nt, bsdf):
    bsdf.inputs["Base Color"].default_value = (0.9, 0.05, 0.03, 1)
    bsdf.inputs["Roughness"].default_value = 0.2


def red_canister(nt, bsdf):
    wear = noise(nt, 18.0, 8.0, 0.7)
    w = ramp(nt, [(0.6, (0.45, 0.04, 0.03, 1)), (0.75, (0.18, 0.12, 0.1, 1))])
    nt.links.new(wear.outputs["Fac"], w.inputs["Fac"])
    nt.links.new(w.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.45


def tape(nt, bsdf):
    # grey duct tape
    bsdf.inputs["Base Color"].default_value = (0.32, 0.33, 0.34, 1)
    bsdf.inputs["Roughness"].default_value = 0.7


def brass_bell(nt, bsdf):
    bsdf.inputs["Base Color"].default_value = (0.6, 0.42, 0.12, 1)
    bsdf.inputs["Roughness"].default_value = 0.35


def clock_face(nt, bsdf):
    bsdf.inputs["Base Color"].default_value = (0.85, 0.82, 0.72, 1)
    bsdf.inputs["Roughness"].default_value = 0.5


def wood(nt, bsdf):
    grain = noise(nt, 30.0, 6.0, 0.5)
    g = ramp(nt, [(0.3, (0.22, 0.14, 0.08, 1)), (0.7, (0.12, 0.075, 0.04, 1))])
    nt.links.new(grain.outputs["Fac"], g.inputs["Fac"])
    nt.links.new(g.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.8


# ---------- shapes ----------

def box(size, location, material, bevel=0.004, rotation=(0, 0, 0)):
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


def cyl(radius, depth, location, material, verts=16, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=location, rotation=rotation)
    obj = bpy.context.object
    obj.data.materials.append(material)
    return obj


def rod(a, b, radius, material, verts=8):
    a, b = Vector(a), Vector(b)
    d = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=d.length, location=(a + b) / 2)
    obj = bpy.context.object
    obj.rotation_euler = d.to_track_quat('Z', 'Y').to_euler()
    obj.data.materials.append(material)
    return obj


def sphere(radius, location, material, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, radius=radius, location=location)
    obj = bpy.context.object
    obj.scale = scale
    obj.data.materials.append(material)
    return obj


# ---------- items ----------

def turret_base():
    metal = node_material("Gunmetal", gunmetal)
    olive = node_material("Olive", olive_paint)
    parts = []
    # three splayed legs from a hub, with feet
    hub_z = 0.32
    for i in range(3):
        a = math.radians(90 + i * 120)
        foot = (math.cos(a) * 0.26, math.sin(a) * 0.26, 0.012)
        parts.append(rod((0, 0, hub_z - 0.02), foot, 0.012, metal))
        parts.append(cyl(0.025, 0.012, foot, metal))
    parts.append(cyl(0.04, 0.08, (0, 0, hub_z), olive))
    # the turning ring the head sits on
    parts.append(cyl(0.055, 0.02, (0, 0, hub_z + 0.05), metal, 24))
    # an ammo box hung on one leg
    parts.append(box((0.1, 0.06, 0.08), (0.11, 0.05, 0.16), olive, 0.005, rotation=(0, 0, math.radians(30))))
    return parts


def turret_head():
    metal = node_material("Gunmetal", gunmetal)
    olive = node_material("Olive", olive_paint)
    red = node_material("Light", red_light)
    parts = []
    # receiver with the barrel out the front (-Y), a feed cover and a sensor on top
    parts.append(box((0.08, 0.2, 0.08), (0, 0.0, 0.05), olive, 0.008))
    parts.append(cyl(0.013, 0.32, (0, -0.25, 0.055), metal, 12, rotation=(math.radians(90), 0, 0)))
    parts.append(cyl(0.022, 0.12, (0, -0.12, 0.055), metal, 12, rotation=(math.radians(90), 0, 0)))
    parts.append(cyl(0.02, 0.04, (0, -0.4, 0.055), metal, 12, rotation=(math.radians(90), 0, 0)))
    parts.append(box((0.06, 0.1, 0.02), (0, 0.03, 0.1), metal, 0.004))
    parts.append(box((0.05, 0.035, 0.035), (0, -0.07, 0.115), metal, 0.004))
    parts.append(sphere(0.01, (0, -0.09, 0.115), red))
    # the yoke the gun rests in
    parts.append(box((0.11, 0.04, 0.02), (0, 0.0, 0.0), metal, 0.004))
    for x in (-0.05, 0.05):
        parts.append(box((0.012, 0.04, 0.06), (x, 0.0, 0.03), metal, 0.003))
    return parts


def mine():
    olive = node_material("Olive", olive_paint)
    metal = node_material("Gunmetal", gunmetal)
    red = node_material("Light", red_light)
    parts = []
    parts.append(cyl(0.1, 0.045, (0, 0, 0.0225), olive, 32))
    parts.append(cyl(0.09, 0.01, (0, 0, 0.05), metal, 32))
    parts.append(cyl(0.035, 0.018, (0, 0, 0.062), olive, 20))
    parts.append(cyl(0.012, 0.012, (0.055, -0.03, 0.058), red, 10))
    # carry handle and ridges round the side
    parts.append(box((0.07, 0.012, 0.012), (0, 0.08, 0.06), metal, 0.003))
    for i in range(12):
        a = math.radians(i * 30)
        parts.append(box((0.012, 0.02, 0.035), (math.cos(a) * 0.1, math.sin(a) * 0.1, 0.022), olive, 0.002,
                         rotation=(0, 0, a)))
    return parts


def decoy():
    can = node_material("Canister", red_canister)
    grey = node_material("Tape", tape)
    bell = node_material("Bell", brass_bell)
    face = node_material("Face", clock_face)
    metal = node_material("Gunmetal", gunmetal)
    red = node_material("Light", red_light)
    parts = []
    # a small gas canister lying on its side
    parts.append(cyl(0.045, 0.16, (0, 0, 0.045), can, 20, rotation=(0, math.radians(90), 0)))
    parts.append(cyl(0.015, 0.03, (0.095, 0, 0.045), metal, 12, rotation=(0, math.radians(90), 0)))
    # an alarm clock taped on top, facing out the front
    parts.append(cyl(0.045, 0.03, (0, -0.005, 0.13), face, 24, rotation=(math.radians(90), 0, 0)))
    parts.append(cyl(0.048, 0.02, (0, 0.02, 0.13), metal, 24, rotation=(math.radians(90), 0, 0)))
    for x in (-0.03, 0.03):
        parts.append(sphere(0.02, (x, 0.005, 0.18), bell, scale=(1, 1, 0.7)))
        parts.append(rod((x * 1.4, 0.01, 0.09), (x * 1.7, 0.01, 0.075), 0.004, metal))
    # two wraps of tape and a wire to a blinking light
    for x in (-0.04, 0.04):
        parts.append(cyl(0.05, 0.02, (x, 0, 0.06), grey, 20, rotation=(0, math.radians(90), 0)))
    parts.append(sphere(0.008, (0.03, -0.03, 0.105), red))
    parts.append(rod((0.03, -0.03, 0.1), (0.07, -0.02, 0.07), 0.002, red))
    return parts


def wire():
    metal = node_material("Rust", rust)
    stake = node_material("Wood", wood)
    parts = []
    # a coil of wire along X, sagging a little between two crossed stakes
    length, radius, turns = 1.1, 0.16, 11
    pts = []
    steps = turns * 16
    for i in range(steps + 1):
        u = i / steps
        a = u * turns * math.pi * 2
        x = -length / 2 + u * length
        sag = 0.03 * math.sin(u * math.pi)
        pts.append((x, math.cos(a) * radius, 0.2 + math.sin(a) * radius - sag))
    curve = bpy.data.curves.new("coil", 'CURVE')
    curve.dimensions = '3D'
    curve.bevel_depth = 0.004
    curve.bevel_resolution = 1
    spline = curve.splines.new('POLY')
    spline.points.add(len(pts) - 1)
    for p, c in zip(spline.points, pts):
        p.co = (c[0], c[1], c[2], 1)
    coil = bpy.data.objects.new("coil", curve)
    bpy.context.scene.collection.objects.link(coil)
    bpy.context.view_layer.objects.active = coil
    coil.select_set(True)
    bpy.ops.object.convert(target='MESH')
    coil = bpy.context.object
    coil.data.materials.append(metal)
    parts.append(coil)
    # barbs along the coil
    random.seed(4)
    for i in range(0, len(pts), 6):
        c = Vector(pts[i])
        d = Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-1, 1))).normalized() * 0.018
        parts.append(rod(c - d, c + d, 0.002, metal, 4))
    # crossed stakes at each end
    for x in (-0.5, 0.5):
        for s in (-1, 1):
            parts.append(rod((x, s * 0.17, 0.0), (x, -s * 0.12, 0.42), 0.014, stake, 6))
    return parts


run({"TurretBase": turret_base, "TurretHead": turret_head, "Mine": mine, "Decoy": decoy, "Wire": wire}, "GADGETS")
