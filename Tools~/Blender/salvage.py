# Salvage for Outbreak AR's crafting: scrap metal, cloth, chemicals, wire.
# blender -b --factory-startup -P salvage.py -- <output folder>
# Each item: modelled here, its look baked to one 512px picture, exported as FBX for Unity,
# and rendered as a 256px icon with a see-through background.
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *


def scrap():
    # a bent, torn steel plate with a bolt through it, and a short pipe
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=14, y_subdivisions=10, size=1)
    plate = bpy.context.object
    plate.scale = (0.17, 0.12, 1)
    bpy.ops.object.transform_apply(scale=True)
    me = plate.data
    bm = bmesh.new()
    bm.from_mesh(me)
    random.seed(3)
    for v in bm.verts:
        x, y = v.co.x, v.co.y
        v.co.z = 0.035 * math.sin(x * 9.0) + 0.012 * random.random() + 0.05 * max(0.0, x - 0.03) * 2.2
        # ragged corner torn away
        if x > 0.05 and y > 0.03:
            v.co.x -= (x - 0.05) * 0.6
    bm.to_mesh(me)
    bm.free()
    solid = plate.modifiers.new("thick", 'SOLIDIFY')
    solid.thickness = 0.006
    bpy.ops.object.modifier_apply(modifier="thick")
    plate.data.materials.append(node_material("rust", rusty_metal))

    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.022, depth=0.2, location=(-0.02, -0.03, 0.04), rotation=(0, math.radians(90), math.radians(25)))
    pipe = bpy.context.object
    sol = pipe.modifiers.new("hollow", 'SOLIDIFY')
    sol.thickness = 0.004
    bpy.ops.object.modifier_apply(modifier="hollow")
    pipe.data.materials.append(bpy.data.materials["rust"])

    bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.011, depth=0.012, location=(-0.07, 0.04, 0.02))
    bolt = bpy.context.object
    bolt.data.materials.append(node_material("steel", flat((0.45, 0.46, 0.48, 1), 0.4)))
    return [plate, pipe, bolt]


def cloth():
    # a rolled bandage with its loose end hanging off, tied with a strip
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.045, depth=0.09, rotation=(math.radians(90), 0, 0), location=(0, 0, 0.045))
    roll = bpy.context.object
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.subdivide(number_cuts=3)
    bpy.ops.object.mode_set(mode='OBJECT')
    random.seed(5)
    for v in roll.data.vertices:
        v.co += v.normal * 0.003 * random.random()
    roll.data.materials.append(node_material("cloth", dirty_cloth))

    bpy.ops.mesh.primitive_grid_add(x_subdivisions=16, y_subdivisions=3, size=1)
    tail = bpy.context.object
    tail.scale = (0.16, 0.085, 1)
    bpy.ops.object.transform_apply(scale=True)
    for v in tail.data.vertices:
        x = v.co.x
        v.co.z = 0.002 + 0.01 * math.sin(x * 40.0) * (x + 0.08)
        v.co.y += 0.012 * math.sin(x * 25.0)
    tail.location = (0.1, 0, 0)
    sol = tail.modifiers.new("t", 'SOLIDIFY')
    sol.thickness = 0.002
    bpy.ops.object.modifier_apply(modifier="t")
    tail.data.materials.append(bpy.data.materials["cloth"])
    return [roll, tail]


def chemicals():
    # a scratched plastic bottle of something nasty, with a hazard label
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.04, depth=0.15, location=(0, 0, 0.075))
    bottle = bpy.context.object
    bpy.ops.object.mode_set(mode='EDIT')
    bm = bmesh.from_edit_mesh(bottle.data)
    top = [f for f in bm.faces if f.normal.z > 0.9]
    bmesh.ops.inset_region(bm, faces=top, thickness=0.022)
    r = bmesh.ops.extrude_face_region(bm, geom=top)
    verts = [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, verts=verts, vec=Vector((0, 0, 0.03)))
    bmesh.update_edit_mesh(bottle.data)
    bpy.ops.object.mode_set(mode='OBJECT')
    bev = bottle.modifiers.new("b", 'BEVEL')
    bev.width = 0.006
    bev.segments = 2
    bpy.ops.object.modifier_apply(modifier="b")
    bottle.data.materials.append(node_material("plastic", flat((0.035, 0.11, 0.04, 1), 0.45)))

    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.0412, depth=0.06, location=(0, 0, 0.07))
    label = bpy.context.object
    label.data.materials.append(node_material("label", hazard_label))

    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.02, depth=0.022, location=(0, 0, 0.19))
    cap = bpy.context.object
    cap.data.materials.append(node_material("cap", flat((0.36, 0.03, 0.02, 1), 0.5)))
    return [bottle, label, cap]


def wire():
    # copper wire wound round a black plastic spool
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.05, depth=0.008, location=(0, 0, 0.004))
    a = bpy.context.object
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.05, depth=0.008, location=(0, 0, 0.066))
    b = bpy.context.object
    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.016, depth=0.07, location=(0, 0, 0.035))
    core = bpy.context.object
    spool = node_material("spool", flat((0.04, 0.04, 0.045, 1), 0.5))
    for o in (a, b, core):
        o.data.materials.append(spool)

    copper = node_material("copper", flat((0.4, 0.15, 0.055, 1), 0.35))
    curve = bpy.data.curves.new("coil", 'CURVE')
    curve.dimensions = '3D'
    curve.bevel_depth = 0.0028
    curve.bevel_resolution = 0
    spline = curve.splines.new('POLY')
    turns, per = 9, 12
    pts = []
    for layer in range(2):
        rad = 0.022 + layer * 0.0065
        for i in range(turns * per):
            t = i / per
            z = 0.012 + (t / turns) * 0.046 if layer % 2 == 0 else 0.058 - (t / turns) * 0.046
            ang = t * math.pi * 2
            pts.append((rad * math.cos(ang), rad * math.sin(ang), z))
    # the loose end sticking out
    last = pts[-1]
    for k in range(1, 12):
        pts.append((last[0] + k * 0.008, last[1] + k * 0.002, last[2] + math.sin(k * 0.6) * 0.01))
    spline.points.add(len(pts) - 1)
    for p, co in zip(spline.points, pts):
        p.co = (*co, 1)
    coil = bpy.data.objects.new("coil", curve)
    bpy.context.collection.objects.link(coil)
    bpy.context.view_layer.objects.active = coil
    bpy.ops.object.select_all(action='DESELECT')
    coil.select_set(True)
    bpy.ops.object.convert(target='MESH')
    coil = bpy.context.object
    coil.data.materials.append(copper)
    return [a, b, core, coil]


run({"Scrap": scrap, "Cloth": cloth, "Chemicals": chemicals, "Wire": wire}, "SALVAGE")
