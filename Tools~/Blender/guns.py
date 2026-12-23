# New guns for Outbreak AR: a bolt-action sniper rifle and a crossbow.
# Each points its muzzle along -Y with +Z up, which comes out as forward and up in Unity.
# blender -b --factory-startup -P guns.py -- <output folder>
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *


# ---------- looks ----------

def walnut(nt, bsdf):
    # oiled wood with a long grain, darker where the hands have worn it
    coord = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (40.0, 2.0, 40.0)
    nt.links.new(coord.outputs["Object"], mapping.inputs["Vector"])
    grain = nt.nodes.new("ShaderNodeTexWave")
    grain.wave_type = 'BANDS'
    grain.bands_direction = 'X'
    grain.inputs["Scale"].default_value = 1.0
    grain.inputs["Distortion"].default_value = 6.0
    grain.inputs["Detail"].default_value = 4.0
    nt.links.new(mapping.outputs["Vector"], grain.inputs["Vector"])
    w = ramp(nt, [(0.2, (0.12, 0.05, 0.02, 1)), (0.8, (0.26, 0.12, 0.05, 1))])
    nt.links.new(grain.outputs["Fac"], w.inputs["Fac"])
    nt.links.new(w.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.45


def gunmetal(nt, bsdf):
    wear = noise(nt, 60.0, 10.0, 0.7)
    g = ramp(nt, [(0.45, (0.05, 0.05, 0.055, 1)), (0.75, (0.16, 0.16, 0.17, 1))])
    nt.links.new(wear.outputs["Fac"], g.inputs["Fac"])
    nt.links.new(g.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.35


def polymer(nt, bsdf):
    grit = noise(nt, 120.0, 4.0, 0.5)
    p = ramp(nt, [(0.4, (0.022, 0.023, 0.025, 1)), (0.7, (0.04, 0.042, 0.045, 1))])
    nt.links.new(grit.outputs["Fac"], p.inputs["Fac"])
    nt.links.new(p.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.7


def aluminium(nt, bsdf):
    brushed = noise(nt, 200.0, 2.0, 0.4)
    a = ramp(nt, [(0.4, (0.32, 0.33, 0.34, 1)), (0.7, (0.45, 0.46, 0.47, 1))])
    nt.links.new(brushed.outputs["Fac"], a.inputs["Fac"])
    nt.links.new(a.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.3


def olive_cord(nt, bsdf):
    bsdf.inputs["Base Color"].default_value = (0.09, 0.1, 0.05, 1)
    bsdf.inputs["Roughness"].default_value = 0.8


def red(nt, bsdf):
    bsdf.inputs["Base Color"].default_value = (0.5, 0.03, 0.02, 1)
    bsdf.inputs["Roughness"].default_value = 0.4


def lens(nt, bsdf):
    bsdf.inputs["Base Color"].default_value = (0.05, 0.12, 0.16, 1)
    bsdf.inputs["Roughness"].default_value = 0.1


# ---------- shapes ----------

def box(size, location, material, bevel=0.002, rotation=(0, 0, 0)):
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


def tube(radius, length, y, material, z=0.0, x=0.0, verts=16, radius2=None):
    # a cylinder lying along Y, centred at y
    if radius2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=length, location=(x, y, z),
                                            rotation=(math.radians(90), 0, 0))
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=radius, radius2=radius2, depth=length, location=(x, y, z),
                                        rotation=(math.radians(90), 0, 0))
    obj = bpy.context.object
    obj.data.materials.append(material)
    return obj


def rod(a, b, radius, material, verts=8):
    # a thin cylinder from point a to point b
    a, b = Vector(a), Vector(b)
    mid = (a + b) / 2
    d = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=d.length, location=mid)
    obj = bpy.context.object
    obj.rotation_euler = d.to_track_quat('Z', 'Y').to_euler()
    obj.data.materials.append(material)
    return obj


def sniper():
    wood = node_material("Wood", walnut)
    steel = node_material("Steel", gunmetal)
    black = node_material("Polymer", polymer)
    glass = node_material("Lens", lens)
    parts = []
    # stock: butt, wrist, fore-end, with a cheek riser; the gun runs from y = +0.55 (butt) to -0.6 (muzzle)
    parts.append(box((0.045, 0.24, 0.13), (0, 0.43, -0.025), wood, 0.012))
    parts.append(box((0.04, 0.16, 0.06), (0, 0.26, 0.0), wood, 0.01, rotation=(math.radians(-12), 0, 0)))
    parts.append(box((0.05, 0.42, 0.05), (0, -0.02, 0.0), wood, 0.012))
    parts.append(box((0.035, 0.14, 0.03), (0, 0.42, 0.05), wood, 0.008))
    # pistol grip and trigger guard
    parts.append(box((0.035, 0.05, 0.09), (0, 0.2, -0.06), wood, 0.01, rotation=(math.radians(18), 0, 0)))
    parts.append(box((0.01, 0.07, 0.006), (0, 0.15, -0.05), steel, 0.001))
    parts.append(box((0.006, 0.006, 0.02), (0, 0.155, -0.035), steel, 0))
    # receiver and bolt
    parts.append(tube(0.018, 0.22, 0.11, steel, z=0.035))
    parts.append(rod((0, 0.17, 0.04), (0.05, 0.17, 0.02), 0.004, steel))
    bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=6, radius=0.009, location=(0.052, 0.17, 0.019))
    knob = bpy.context.object
    knob.data.materials.append(black)
    parts.append(knob)
    # detachable magazine
    parts.append(box((0.03, 0.07, 0.045), (0, 0.08, -0.03), black, 0.004))
    # barrel with a muzzle brake
    parts.append(tube(0.011, 0.62, -0.28, steel, z=0.035))
    parts.append(tube(0.016, 0.06, -0.6, steel, z=0.035))
    for k in range(3):
        parts.append(box((0.034, 0.006, 0.012), (0, -0.585 - k * 0.014, 0.035), black, 0))
    # scope: tube, objective and eyepiece bells, turrets, two rings
    sz = 0.1
    parts.append(tube(0.016, 0.26, 0.05, black, z=sz))
    parts.append(tube(0.026, 0.08, -0.12, black, z=sz, radius2=0.016))
    parts.append(tube(0.022, 0.06, 0.2, black, z=sz, radius2=0.016))
    parts.append(tube(0.02, 0.004, -0.161, glass, z=sz))
    parts.append(tube(0.018, 0.004, 0.231, glass, z=sz))
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.01, depth=0.02, location=(0, 0.04, sz + 0.024))
    turret = bpy.context.object
    turret.data.materials.append(black)
    parts.append(turret)
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.01, depth=0.02, location=(0.024, 0.04, sz),
                                        rotation=(0, math.radians(90), 0))
    side = bpy.context.object
    side.data.materials.append(black)
    parts.append(side)
    for y in (-0.03, 0.14):
        parts.append(box((0.012, 0.018, 0.05), (0, y, 0.07), steel, 0.002))
    # folded bipod under the fore-end
    for x in (-0.014, 0.014):
        parts.append(rod((x, -0.2, -0.03), (x, 0.02, -0.035), 0.0045, steel))
    parts.append(box((0.04, 0.02, 0.02), (0, -0.21, -0.025), steel, 0.003))
    # sling
    parts.append(rod((0.03, 0.5, -0.07), (0.03, -0.18, -0.04), 0.005, node_material("Sling", olive_cord), 6))
    return parts


def crossbow():
    black = node_material("Polymer", polymer)
    alu = node_material("Alu", aluminium)
    steel = node_material("Steel", gunmetal)
    cord = node_material("Cord", olive_cord)
    tip = node_material("Red", red)
    parts = []
    # skeleton stock, grip and rail; runs from y = +0.38 (butt) to -0.42 (front of the riser)
    parts.append(box((0.035, 0.18, 0.1), (0, 0.3, -0.03), black, 0.01))
    parts.append(box((0.03, 0.12, 0.03), (0, 0.17, 0.02), black, 0.006))
    parts.append(box((0.032, 0.05, 0.1), (0, 0.13, -0.035), black, 0.008, rotation=(math.radians(15), 0, 0)))
    parts.append(box((0.03, 0.62, 0.035), (0, -0.12, 0.02), alu, 0.004))
    parts.append(box((0.04, 0.2, 0.05), (0, -0.25, -0.015), black, 0.006))
    # riser across the front, and two limbs swept back from it
    parts.append(box((0.12, 0.04, 0.05), (0, -0.42, 0.02), black, 0.006))
    tips = []
    for s in (-1, 1):
        limb = box((0.25, 0.022, 0.012), (s * 0.18, -0.39, 0.02), alu, 0.003, rotation=(0, 0, math.radians(-s * 14)))
        parts.append(limb)
        end = Vector((s * 0.3, -0.36, 0.02))
        tips.append(end)
        bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.018, depth=0.02, location=end)
        cam = bpy.context.object
        cam.data.materials.append(steel)
        parts.append(cam)
    # the drawn string, from each limb tip back to the latch
    latch = Vector((0, 0.06, 0.04))
    for end in tips:
        parts.append(rod(end, latch, 0.0018, cord, 6))
    parts.append(box((0.03, 0.04, 0.03), (0, 0.07, 0.045), steel, 0.003))
    # the loaded bolt: shaft, fletching, broadhead
    parts.append(rod((0, 0.05, 0.045), (0, -0.48, 0.045), 0.0035, black, 8))
    for a in (0, 120, 240):
        r = math.radians(a)
        parts.append(box((0.002, 0.05, 0.012), (math.sin(r) * 0.008, 0.02, 0.045 + math.cos(r) * 0.008), tip, 0,
                         rotation=(0, r, 0)))
    bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.009, radius2=0.0, depth=0.035, location=(0, -0.5, 0.045),
                                    rotation=(math.radians(90), 0, 0))
    head = bpy.context.object
    head.data.materials.append(steel)
    parts.append(head)
    # a red-dot sight
    parts.append(box((0.03, 0.05, 0.035), (0, 0.0, 0.065), black, 0.004))
    parts.append(tube(0.014, 0.006, -0.026, node_material("Lens", lens), z=0.07))
    # foot stirrup at the front
    parts.append(rod((-0.035, -0.44, 0.0), (-0.035, -0.5, -0.04), 0.004, steel))
    parts.append(rod((0.035, -0.44, 0.0), (0.035, -0.5, -0.04), 0.004, steel))
    parts.append(rod((-0.035, -0.5, -0.04), (0.035, -0.5, -0.04), 0.004, steel))
    return parts


def side_view(obj, name):
    # the shop's weapon picture: a side view on a clear background, muzzle to the right, like the others
    import kit
    scene = bpy.context.scene
    scene.render.resolution_x, scene.render.resolution_y = 512, 256
    scene.render.film_transparent = True
    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    centre = sum(corners, Vector()) / 8
    cam = bpy.data.cameras.new("side")
    cam.type = 'ORTHO'
    cam.ortho_scale = obj.dimensions.y * 1.08
    cam.clip_start = 0.001
    c = bpy.data.objects.new("side", cam)
    c.location = centre + Vector((-2.0, 0, 0))
    c.rotation_euler = Vector((1, 0, 0)).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(c)
    scene.camera = c
    scene.render.filepath = os.path.join(kit.out, name + "_side.png")
    bpy.ops.render.render(write_still=True)


run({"Sniper": sniper, "Crossbow": crossbow}, "GUNS", side_view)
