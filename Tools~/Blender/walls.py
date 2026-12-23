# Things fixed to the ruined room's walls: rusty pipes, a boarded-up window, a quarantine notice and a
# bent air vent. Each is built with its back flat against a wall in Blender's XZ plane and its front
# facing -Y; the game stands them against the walls it measures.
# blender -b --factory-startup -P walls.py -- <output folder>
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *


# ---------- looks ----------

def old_wood(nt, bsdf):
    # weathered planks: grain along their length, grey where the sun got them, dirty at the ends
    wave = nt.nodes.new("ShaderNodeTexWave")
    wave.bands_direction = 'X'
    wave.inputs["Scale"].default_value = 6.0
    wave.inputs["Distortion"].default_value = 9.0
    wave.inputs["Detail"].default_value = 4.0
    grain = ramp(nt, [(0.0, (0.045, 0.028, 0.015, 1)), (0.5, (0.11, 0.075, 0.042, 1)), (1.0, (0.07, 0.048, 0.027, 1))])
    nt.links.new(wave.outputs["Fac"], grain.inputs["Fac"])
    weather = noise(nt, 4.0)
    grey = ramp(nt, [(0.4, (0, 0, 0, 1)), (0.7, (1, 1, 1, 1))])
    nt.links.new(weather.outputs["Fac"], grey.inputs["Fac"])
    faded = nt.nodes.new("ShaderNodeRGB")
    faded.outputs[0].default_value = (0.085, 0.08, 0.07, 1)
    wood = mix(nt, grain.outputs["Color"], faded.outputs[0], grey.outputs["Color"])
    # a bloody handprint smear across the boards
    smear = noise(nt, 3.0, 3.0, 0.5)
    s = ramp(nt, [(0.64, (0, 0, 0, 1)), (0.68, (1, 1, 1, 1))])
    nt.links.new(smear.outputs["Fac"], s.inputs["Fac"])
    red = nt.nodes.new("ShaderNodeRGB")
    red.outputs[0].default_value = (0.11, 0.006, 0.005, 1)
    nt.links.new(mix(nt, wood, red.outputs[0], s.outputs["Color"]), bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.9


def notice(nt, bsdf):
    # yellowed paper with a red band at the top, stained by damp
    coord = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(coord.outputs["Generated"], sep.inputs[0])
    band = ramp(nt, [(0.83, (0.62, 0.58, 0.45, 1)), (0.835, (0.42, 0.03, 0.02, 1))])
    nt.links.new(sep.outputs["Z"], band.inputs["Fac"])
    damp = noise(nt, 3.5, 6.0, 0.6)
    d = ramp(nt, [(0.45, (1, 1, 1, 1)), (0.75, (0.6, 0.5, 0.33, 1))])
    nt.links.new(damp.outputs["Fac"], d.inputs["Fac"])
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = 'RGBA'
    mul.blend_type = 'MULTIPLY'
    mul.inputs["Factor"].default_value = 1.0
    nt.links.new(band.outputs["Color"], mul.inputs[6])
    nt.links.new(d.outputs["Color"], mul.inputs[7])
    nt.links.new(mul.outputs[2], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.95


# ---------- parts ----------

def box(size, location, material, bevel=0.004, rotation=(0, 0, 0)):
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


def tube(radius, length, location, rotation, material, vertices=14):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=length, location=location, rotation=rotation)
    obj = bpy.context.object
    obj.data.materials.append(material)
    return obj


def words(text, size, location, material):
    bpy.ops.object.text_add(location=location, rotation=(math.radians(90), 0, 0))
    t = bpy.context.object
    t.data.body = text
    t.data.size = size
    t.data.extrude = 0.0005
    t.data.resolution_u = 2 if size > 0.04 else 1
    t.data.align_x = 'CENTER'
    t.data.align_y = 'CENTER'
    bpy.ops.object.convert(target='MESH')
    t = bpy.context.object
    t.data.materials.append(material)
    return t


# ---------- models ----------

def pipes():
    rust = node_material("rust", rusty_metal)
    paint = node_material("paint", flat((0.06, 0.08, 0.05, 1), 0.6))
    red = node_material("valve", flat((0.3, 0.02, 0.015, 1), 0.5))
    length = 1.6
    parts = []
    # two runs along the wall, the thick one a little proud of the thin one
    parts.append(tube(0.045, length, (0, -0.07, 0.18), (0, math.radians(90), 0), rust, 16))
    parts.append(tube(0.026, length, (0, -0.045, 0.04), (0, math.radians(90), 0), paint, 12))
    # wall brackets holding both
    for x in (-0.65, 0.0, 0.65):
        parts.append(box((0.03, 0.08, 0.26), (x, -0.04, 0.11), rust, 0.003))
    # couplings where sections join
    for x in (-0.33, 0.33):
        parts.append(tube(0.052, 0.05, (x, -0.07, 0.18), (0, math.radians(90), 0), rust, 16))
    # the thick pipe turns down into the floor at one end
    bpy.ops.mesh.primitive_torus_add(major_radius=0.09, minor_radius=0.045, major_segments=16, minor_segments=12,
                                     location=(length / 2, -0.07, 0.09), rotation=(math.radians(90), 0, 0))
    elbow = bpy.context.object
    bpy.ops.object.mode_set(mode='EDIT')
    bm = bmesh.from_edit_mesh(elbow.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.x < -0.01 or v.co.y < -0.01], context='VERTS')
    bmesh.update_edit_mesh(elbow.data)
    bpy.ops.object.mode_set(mode='OBJECT')
    elbow.data.materials.append(rust)
    parts.append(elbow)
    parts.append(tube(0.045, 0.6, (length / 2 + 0.09, -0.07, -0.21), (0, 0, 0), rust, 16))
    # a valve wheel on the thin pipe
    parts.append(tube(0.008, 0.08, (-0.45, -0.085, 0.04), (math.radians(90), 0, 0), rust, 8))
    bpy.ops.mesh.primitive_torus_add(major_radius=0.05, minor_radius=0.007, major_segments=18, minor_segments=6,
                                     location=(-0.45, -0.13, 0.04), rotation=(math.radians(90), 0, 0))
    wheel = bpy.context.object
    wheel.data.materials.append(red)
    parts.append(wheel)
    for a in (0, 60, 120):
        parts.append(box((0.1, 0.008, 0.008), (-0.45, -0.13, 0.04), red, 0.0, (0, math.radians(a), 0)))
    return parts


def boarded_window():
    frame = node_material("frame", flat((0.09, 0.085, 0.08, 1), 0.6))
    wood = node_material("boards", old_wood)
    glass = node_material("glass", flat((0.008, 0.012, 0.016, 1), 0.15))
    nail = node_material("nail", flat((0.12, 0.11, 0.1, 1), 0.4))
    w, h, d = 0.9, 1.1, 0.06
    parts = []
    # the frame around a dark, broken pane
    parts.append(box((w, d, 0.06), (0, -d / 2, h - 0.03), frame))
    parts.append(box((w, d, 0.06), (0, -d / 2, 0.03), frame))
    parts.append(box((0.06, d, h), (-w / 2 + 0.03, -d / 2, h / 2), frame))
    parts.append(box((0.06, d, h), (w / 2 - 0.03, -d / 2, h / 2), frame))
    parts.append(box((0.03, d * 0.8, h - 0.1), (0, -d / 2, h / 2), frame))
    parts.append(box((w - 0.1, 0.01, h - 0.1), (0, -0.01, h / 2), glass, 0.0))
    # a sill sticking out below
    parts.append(box((w + 0.1, 0.12, 0.04), (0, -0.07, -0.01), frame))
    # planks nailed across, not quite level, one hanging loose
    random.seed(7)
    planks = [(0.86, 3), (0.62, -4), (0.38, 2), (0.15, -2)]
    for z, tilt in planks:
        length = w + 0.16 + random.uniform(-0.04, 0.06)
        parts.append(box((length, 0.025, 0.14), (random.uniform(-0.03, 0.03), -d - 0.02, z), wood, 0.004,
                         (0, math.radians(tilt), 0)))
        for side in (-1, 1):
            x = side * (w / 2 - 0.03)
            parts.append(tube(0.006, 0.01, (x, -d - 0.035, z + math.tan(math.radians(-tilt)) * x), (math.radians(90), 0, 0), nail, 8))
    parts.append(box((w * 0.8, 0.025, 0.13), (0.12, -d - 0.045, 0.52), wood, 0.004, (0, math.radians(-24), 0)))
    return parts


def notice_poster():
    paper = node_material("paper", notice)
    ink = node_material("ink", flat((0.02, 0.018, 0.016, 1), 0.8))
    white = node_material("white", flat((0.7, 0.68, 0.6, 1), 0.8))
    tape = node_material("tape", flat((0.45, 0.4, 0.28, 1), 0.5))
    w, h = 0.5, 0.7
    # the sheet, curling away from the wall at the bottom corner, its top corner torn off
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=10, y_subdivisions=14, size=1, location=(0, 0, h / 2), rotation=(math.radians(90), 0, 0))
    sheet = bpy.context.object
    sheet.scale = (w, h, 1)
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    for v in sheet.data.vertices:
        x, z = v.co.x / w + 0.5, v.co.z / h
        v.co.y = -0.003 - 0.05 * max(0.0, (x - 0.55) / 0.45) ** 2 * max(0.0, (0.35 - z) / 0.35) ** 1.5
    bpy.ops.object.mode_set(mode='EDIT')
    bm = bmesh.from_edit_mesh(sheet.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().x < -w / 2 + 0.12 and f.calc_center_median().z > h - 0.1], context='FACES')
    bmesh.update_edit_mesh(sheet.data)
    bpy.ops.object.mode_set(mode='OBJECT')
    sol = sheet.modifiers.new("s", 'SOLIDIFY')
    sol.thickness = 0.002
    bpy.ops.object.modifier_apply(modifier="s")
    sheet.data.materials.append(paper)
    parts = [sheet]
    front = -0.008
    parts.append(words("NOTICE", 0.045, (0, front, h - 0.06), white))
    parts.append(words("QUARANTINE", 0.065, (0, front, h - 0.19), ink))
    parts.append(words("HALDEN DISTRICT", 0.038, (0, front, h - 0.27), ink))
    parts.append(words("STAY INDOORS", 0.042, (0, front, h - 0.38), ink))
    parts.append(words("DO NOT APPROACH", 0.03, (0, front, h - 0.47), ink))
    parts.append(words("THE INFECTED", 0.03, (0, front, h - 0.52), ink))
    parts.append(words("EMERGENCY ORDER 7", 0.022, (0, front, 0.07), ink))
    for x in (-0.2, 0.22):
        parts.append(box((0.08, 0.004, 0.03), (x, -0.006, h - 0.01), tape, 0.0, (0, math.radians(30 if x > 0 else -20), 0)))
    return parts


def air_vent():
    steel = node_material("vent", rusty_metal)
    dark = node_material("inside", flat((0.004, 0.004, 0.004, 1), 0.9))
    w, h = 0.46, 0.3
    parts = [box((w - 0.04, 0.02, h - 0.04), (0, -0.005, h / 2), dark, 0.0)]
    # the frame, with its slats angled down
    parts.append(box((w, 0.03, 0.025), (0, -0.02, h - 0.0125), steel, 0.003))
    parts.append(box((w, 0.03, 0.025), (0, -0.02, 0.0125), steel, 0.003))
    parts.append(box((0.025, 0.03, h), (-w / 2 + 0.0125, -0.02, h / 2), steel, 0.003))
    parts.append(box((0.025, 0.03, h), (w / 2 - 0.0125, -0.02, h / 2), steel, 0.003))
    for i in range(7):
        z = 0.045 + i * 0.033
        # the last three slats are bent out where something pulled at them
        bend = math.radians(35 + (25 if i >= 4 else 0))
        y = -0.02 - (0.02 * (i - 3) if i >= 4 else 0)
        parts.append(box((w - 0.05 - (0.08 if i >= 5 else 0), 0.003, 0.03), (0.04 if i >= 5 else 0, y, z), steel, 0.0, (bend, 0, 0)))
    # one screw left of four
    parts.append(tube(0.008, 0.006, (-w / 2 + 0.0125, -0.038, h - 0.0125), (math.radians(90), 0, 0), steel, 8))
    return parts


run({"Pipes": pipes, "BoardedWindow": boarded_window, "Poster": notice_poster, "Vent": air_vent}, "walls")
