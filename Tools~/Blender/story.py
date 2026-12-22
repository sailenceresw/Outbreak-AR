# Story items found during fights in Outbreak AR: a Halden Biotech keycard, a sealed acid sample,
# and Dinesh Karki's trial diary.
# blender -b --factory-startup -P story.py -- <output folder>
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *


def blood_on(base_color, scale=3.0, cut=0.68):
    # a plain colour with dried blood here and there
    def build(nt, bsdf):
        dirt = noise(nt, 9.0)
        d = ramp(nt, [(0.4, base_color), (0.75, tuple(c * 0.6 for c in base_color[:3]) + (1,))])
        nt.links.new(dirt.outputs["Fac"], d.inputs["Fac"])
        smear = noise(nt, scale, 3.0, 0.5)
        s = ramp(nt, [(cut, (0, 0, 0, 1)), (cut + 0.04, (1, 1, 1, 1))])
        nt.links.new(smear.outputs["Fac"], s.inputs["Fac"])
        red = nt.nodes.new("ShaderNodeRGB")
        red.outputs[0].default_value = (0.13, 0.01, 0.008, 1)
        nt.links.new(mix(nt, d.outputs["Color"], red.outputs[0], s.outputs["Color"]), bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.5
    return build


def leather(nt, bsdf):
    grain = noise(nt, 60.0, 4.0, 0.6)
    g = ramp(nt, [(0.3, (0.09, 0.045, 0.02, 1)), (0.7, (0.05, 0.025, 0.012, 1))])
    nt.links.new(grain.outputs["Fac"], g.inputs["Fac"])
    nt.links.new(g.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.7


def box(size, location, material, bevel=0.0, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location, rotation=rotation)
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


def words(text, size, location, material, rotation=(0, 0, 0), align='CENTER'):
    bpy.ops.object.text_add(location=location, rotation=rotation)
    t = bpy.context.object
    t.data.body = text
    t.data.size = size
    t.data.extrude = 0.0002
    # few curve steps: small lettering doesn't need round letters, and they cost thousands of triangles
    t.data.resolution_u = 1
    t.data.align_x = align
    t.data.align_y = 'CENTER'
    bpy.ops.object.convert(target='MESH')
    t = bpy.context.object
    t.data.materials.append(material)
    return t


def keycard():
    card = node_material("card", blood_on((0.62, 0.62, 0.6, 1), 4.0, 0.7))
    red = node_material("stripe", flat((0.35, 0.02, 0.02, 1), 0.4))
    ink = node_material("ink", flat((0.02, 0.02, 0.025, 1), 0.5))
    photo = node_material("photo", flat((0.16, 0.14, 0.12, 1), 0.6))
    chip = node_material("chip", flat((0.45, 0.33, 0.1, 1), 0.3))
    strap = node_material("strap", flat((0.03, 0.05, 0.12, 1), 0.8))

    w, d, t = 0.086, 0.054, 0.003
    parts = [box((w, d, t), (0, 0, t / 2), card, 0.002)]
    top = t + 0.0002
    parts.append(box((w, 0.012, 0.0004), (0, d / 2 - 0.009, top), red))
    parts.append(words("HALDEN BIOTECH", 0.0065, (0, d / 2 - 0.009, top + 0.0003), node_material("white", flat((0.8, 0.8, 0.8, 1), 0.4))))
    parts.append(box((0.022, 0.026, 0.0004), (-w / 2 + 0.016, -0.004, top), photo))
    parts.append(words("SECURITY", 0.007, (0.012, 0.003, top), ink))
    parts.append(words("LAB B7  ACCESS", 0.0055, (0.012, -0.008, top), ink))
    parts.append(box((0.011, 0.009, 0.0004), (0.03, -0.019, top), chip))
    # the broken lanyard still clipped on
    bpy.ops.mesh.primitive_torus_add(major_radius=0.006, minor_radius=0.0012, location=(0, d / 2 + 0.004, t / 2), rotation=(0, 0, 0))
    ring = bpy.context.object
    ring.data.materials.append(chip)
    parts.append(ring)
    parts.append(box((0.012, 0.06, 0.0012), (0.01, d / 2 + 0.036, 0.0006), strap, 0.0, (0, 0, math.radians(18))))
    return parts


def acid_sample():
    liquid = node_material("acid", flat((0.18, 0.55, 0.03, 1), 0.15))
    glass = node_material("glass", flat((0.5, 0.56, 0.52, 1), 0.08))
    cap = node_material("cap", flat((0.4, 0.03, 0.02, 1), 0.45))
    label = node_material("label", hazard_label)
    foam = node_material("foam", flat((0.035, 0.035, 0.04, 1), 0.9))
    ink = node_material("ink", flat((0.02, 0.02, 0.02, 1), 0.5))

    # a padded transport case, open, with one sealed tube lying in it
    parts = [box((0.16, 0.07, 0.03), (0, 0, 0.015), foam, 0.006)]
    r, length = 0.011, 0.11
    y, z = 0.0, 0.03 + r * 0.7
    rot = (0, math.radians(90), 0)
    # the acid fills most of the tube; clear glass shows only past the top of it
    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=r, depth=length * 0.3, location=(length * 0.35, y, z), rotation=rot)
    tube = bpy.context.object
    tube.data.materials.append(glass)
    parts.append(tube)
    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=r * 0.99, depth=length * 0.7, location=(-length * 0.15, y, z), rotation=rot)
    acid = bpy.context.object
    acid.data.materials.append(liquid)
    parts.append(acid)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, radius=r * 0.99, location=(-length / 2, y, z))
    end = bpy.context.object
    end.data.materials.append(liquid)
    parts.append(end)
    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=r * 1.2, depth=0.022, location=(length / 2 + 0.008, y, z), rotation=rot)
    lid = bpy.context.object
    lid.data.materials.append(cap)
    parts.append(lid)
    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=r * 1.04, depth=0.03, location=(-0.02, y, z), rotation=rot)
    band = bpy.context.object
    band.data.materials.append(label)
    parts.append(band)
    parts.append(words("SPECIMEN", 0.012, (0, -0.03, 0.0302), ink))
    return parts


def diary():
    cover = node_material("leather", leather)
    paper = node_material("paper", blood_on((0.62, 0.58, 0.48, 1), 2.0, 0.74))
    ink = node_material("ink", flat((0.03, 0.04, 0.09, 1), 0.6))
    gold = node_material("gold", flat((0.45, 0.32, 0.08, 1), 0.35))

    # an open notebook, its pages fanned a little, the last entry showing
    w, d = 0.105, 0.15
    parts = []
    for side in (-1, 1):
        tilt = math.radians(6 * side)
        x = side * (w / 2 + 0.002)
        parts.append(box((w + 0.006, d + 0.008, 0.004), (x, 0, 0.002), cover, 0.0015, (0, -tilt, 0)))
        parts.append(box((w - 0.004, d - 0.006, 0.012), (x, 0, 0.01), paper, 0.002, (0, -tilt, 0)))
    parts.append(box((0.008, d + 0.008, 0.006), (0, 0, 0.003), cover, 0.002))
    lines = [("Day 14", 0.011), ("The fever won't break.", 0.0075), ("If I change, keep me", 0.0075),
             ("away from the school.", 0.0075), ("Tell Asha it's not", 0.0075), ("her fault.   - D.K.", 0.0075)]
    for i, (text, size) in enumerate(lines):
        parts.append(words(text, size, (w / 2 + 0.002, 0.05 - i * 0.019, 0.0172 + 0.0035), ink, (0, -math.radians(6), 0)))
    # the left page: rough ruled lines of older entries
    for i in range(7):
        parts.append(box((w * 0.7, 0.0008, 0.0002), (-w / 2 - 0.002, 0.055 - i * 0.017, 0.0172 + 0.0035), ink, 0.0, (0, math.radians(6), 0)))
    parts.append(words("TRIAL  H-1", 0.008, (-w / 2, -0.06, 0.0172 + 0.0035), gold, (0, math.radians(6), 0)))
    return parts


run({"Keycard": keycard, "AcidSample": acid_sample, "Diary": diary}, "STORY")
