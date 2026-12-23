# Supply drops for Outbreak AR: a military ammo can with loose rounds beside it, and a first-aid case.
# blender -b --factory-startup -P props.py -- <output folder>
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *
from mathutils import Euler


# ---------- looks ----------

def olive_drab(nt, bsdf):
    # painted steel, chipped to bare metal at random and darker in the grime
    wear = noise(nt, 18.0, 8.0, 0.7)
    chips = ramp(nt, [(0.6, (0.055, 0.07, 0.03, 1)), (0.64, (0.16, 0.16, 0.15, 1))])
    nt.links.new(wear.outputs["Fac"], chips.inputs["Fac"])
    grime = noise(nt, 5.0)
    dark = ramp(nt, [(0.35, (1, 1, 1, 1)), (0.7, (0.55, 0.5, 0.42, 1))])
    nt.links.new(grime.outputs["Fac"], dark.inputs["Fac"])
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = 'RGBA'
    mul.blend_type = 'MULTIPLY'
    mul.inputs["Factor"].default_value = 1.0
    nt.links.new(chips.outputs["Color"], mul.inputs[6])
    nt.links.new(dark.outputs["Color"], mul.inputs[7])
    nt.links.new(mul.outputs[2], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.6


def dirty_plastic(nt, bsdf):
    # a white case that has been dragged through the outbreak: scuffs, dirt, a dried smear of blood
    dirt = noise(nt, 7.0)
    d = ramp(nt, [(0.4, (0.62, 0.62, 0.6, 1)), (0.72, (0.3, 0.27, 0.22, 1))])
    nt.links.new(dirt.outputs["Fac"], d.inputs["Fac"])
    smear = noise(nt, 2.5, 3.0, 0.5)
    s = ramp(nt, [(0.66, (0, 0, 0, 1)), (0.7, (1, 1, 1, 1))])
    nt.links.new(smear.outputs["Fac"], s.inputs["Fac"])
    red = nt.nodes.new("ShaderNodeRGB")
    red.outputs[0].default_value = (0.14, 0.012, 0.01, 1)
    nt.links.new(mix(nt, d.outputs["Color"], red.outputs[0], s.outputs["Color"]), bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.45


# ---------- models ----------

def box(size, location, material, bevel=0.004):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    obj = bpy.context.object
    obj.scale = size
    bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        b = obj.modifiers.new("b", 'BEVEL')
        b.width = bevel
        b.segments = 2
        bpy.ops.object.modifier_apply(modifier="b")
    obj.data.materials.append(material)
    return obj


def stencil(text, size, location, rotation, material):
    bpy.ops.object.text_add(location=location, rotation=rotation)
    t = bpy.context.object
    t.data.body = text
    t.data.size = size
    t.data.extrude = 0.0006
    t.data.align_x = 'CENTER'
    t.data.align_y = 'CENTER'
    bpy.ops.object.convert(target='MESH')
    t = bpy.context.object
    t.data.materials.append(material)
    return t


def bullet(location, turn, brass, copper):
    parts = []
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.0062, depth=0.05, location=location,
                                        rotation=(0, math.radians(90), turn))
    case = bpy.context.object
    case.data.materials.append(brass)
    parts.append(case)
    tip = Vector((0.033, 0, 0))
    tip.rotate(Euler((0, 0, turn)))
    bpy.ops.mesh.primitive_cone_add(vertices=10, radius1=0.0058, radius2=0.0012, depth=0.017,
                                    location=Vector(location) + tip, rotation=(0, math.radians(90), turn))
    point = bpy.context.object
    point.data.materials.append(copper)
    parts.append(point)
    return parts


def ammo_can():
    paint = node_material("olive", olive_drab)
    steel = node_material("steel", flat((0.18, 0.18, 0.19, 1), 0.4))
    yellow = node_material("stencil", flat((0.55, 0.42, 0.06, 1), 0.6))
    brass = node_material("brass", flat((0.5, 0.33, 0.08, 1), 0.3))
    copper = node_material("tip", flat((0.38, 0.13, 0.05, 1), 0.3))

    w, d, h = 0.28, 0.14, 0.18
    parts = [box((w, d, h), (0, 0, h / 2), paint)]
    # the lid overhangs a little, with the hinge along the back
    parts.append(box((w + 0.008, d + 0.008, 0.025), (0, 0, h + 0.012), paint))
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.007, depth=w * 0.9, location=(0, d / 2 + 0.006, h + 0.005), rotation=(0, math.radians(90), 0))
    hinge = bpy.context.object
    hinge.data.materials.append(steel)
    parts.append(hinge)
    # the folding carry handle on top
    bpy.ops.mesh.primitive_torus_add(major_radius=0.045, minor_radius=0.005, major_segments=20, minor_segments=6,
                                     location=(0, 0, h + 0.026), rotation=(math.radians(90), 0, 0))
    handle = bpy.context.object
    bpy.ops.object.mode_set(mode='EDIT')
    bm = bmesh.from_edit_mesh(handle.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y < -0.004], context='VERTS')
    bmesh.update_edit_mesh(handle.data)
    bpy.ops.object.mode_set(mode='OBJECT')
    handle.data.materials.append(steel)
    parts.append(handle)
    # the cam latch on the front end
    parts.append(box((0.02, 0.05, 0.07), (w / 2 + 0.01, 0, h - 0.02), steel, 0.003))
    # its markings
    parts.append(stencil("7.62 MM", 0.032, (0, -d / 2 - 0.0004, h * 0.62), (math.radians(90), 0, 0), yellow))
    parts.append(stencil("AMMO", 0.024, (0, -d / 2 - 0.0004, h * 0.38), (math.radians(90), 0, 0), yellow))
    # loose rounds that fell out beside it
    random.seed(4)
    for i in range(4):
        parts += bullet((0.06 + i * 0.03, -d / 2 - 0.05 - random.random() * 0.03, 0.0062), math.radians(random.uniform(-40, 40)), brass, copper)
    return parts


def med_kit():
    shell = node_material("shell", dirty_plastic)
    red = node_material("cross", flat((0.42, 0.02, 0.02, 1), 0.4))
    grey = node_material("grey", flat((0.08, 0.08, 0.085, 1), 0.5))

    w, d, h = 0.32, 0.22, 0.1
    parts = [box((w, d, h * 0.55), (0, 0, h * 0.275), shell, 0.012)]
    parts.append(box((w, d, h * 0.45), (0, 0, h * 0.55 + h * 0.225 + 0.002), shell, 0.012))
    # the dark seam between the halves
    parts.append(box((w - 0.004, d - 0.004, 0.006), (0, 0, h * 0.55), grey, 0.0))
    # the cross on the lid and on the front: one bar and two half bars, never overlapping
    # (where pieces overlap the bake sees inside them and paints black)
    top = h + 0.002
    for size, loc in (((0.1, 0.03, 0.003), (0, 0, top)), ((0.03, 0.035, 0.003), (0, 0.0325, top)), ((0.03, 0.035, 0.003), (0, -0.0325, top))):
        parts.append(box(size, loc, red, 0.0))
    front, mid = -d / 2 - 0.0012, h * 0.7
    for size, loc in (((0.06, 0.003, 0.018), (0, front, mid)), ((0.018, 0.003, 0.021), (0, front, mid + 0.0195)), ((0.018, 0.003, 0.021), (0, front, mid - 0.0195))):
        parts.append(box(size, loc, red, 0.0))
    # handle and two latches on the front
    bpy.ops.mesh.primitive_torus_add(major_radius=0.04, minor_radius=0.007, major_segments=18, minor_segments=6,
                                     location=(0, -d / 2 - 0.012, h * 0.5), rotation=(0, 0, 0))
    handle = bpy.context.object
    bpy.ops.object.mode_set(mode='EDIT')
    bm = bmesh.from_edit_mesh(handle.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y > 0.002], context='VERTS')
    bmesh.update_edit_mesh(handle.data)
    bpy.ops.object.mode_set(mode='OBJECT')
    handle.data.materials.append(grey)
    parts.append(handle)
    for x in (-0.1, 0.1):
        parts.append(box((0.03, 0.01, 0.035), (x, -d / 2 - 0.004, h * 0.55), grey, 0.002))
    return parts


run({"AmmoCan": ammo_can, "MedKit": med_kit}, "PROPS")
