# Salvage for Outbreak AR's crafting: scrap metal, cloth, chemicals, wire.
# blender -b -P salvage.py -- <output folder>
# Each item: modelled here, its look baked to one 512px picture, exported as FBX for Unity,
# and rendered as a 256px icon with a see-through background.
import bpy, bmesh, math, os, sys, random
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out, exist_ok=True)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 24
    scene.cycles.use_denoising = True
    return scene


def node_material(name, build):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    build(nt, bsdf)
    return m


def noise(nt, scale, detail=6.0, rough=0.6):
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.inputs["Scale"].default_value = scale
    tex.inputs["Detail"].default_value = detail
    tex.inputs["Roughness"].default_value = rough
    return tex


def ramp(nt, stops):
    r = nt.nodes.new("ShaderNodeValToRGB")
    els = r.color_ramp.elements
    els[0].position, els[0].color = stops[0]
    els[1].position, els[1].color = stops[-1]
    for pos, col in stops[1:-1]:
        e = els.new(pos)
        e.color = col
    return r


def mix(nt, a, b, fac):
    m = nt.nodes.new("ShaderNodeMix")
    m.data_type = 'RGBA'
    nt.links.new(fac, m.inputs["Factor"])
    nt.links.new(a, m.inputs[6])
    nt.links.new(b, m.inputs[7])
    return m.outputs[2]


# ---------- looks ----------

def rusty_metal(nt, bsdf):
    n = noise(nt, 9.0)
    r = ramp(nt, [(0.38, (0.16, 0.16, 0.17, 1)), (0.5, (0.17, 0.065, 0.022, 1)), (0.7, (0.07, 0.028, 0.012, 1))])
    nt.links.new(n.outputs["Fac"], r.inputs["Fac"])
    scratches = noise(nt, 60.0, 2.0, 0.3)
    s = ramp(nt, [(0.62, (0, 0, 0, 1)), (0.66, (1, 1, 1, 1))])
    nt.links.new(scratches.outputs["Fac"], s.inputs["Fac"])
    bright = nt.nodes.new("ShaderNodeBrightContrast")
    bright.inputs["Bright"].default_value = 0.12
    nt.links.new(r.outputs["Color"], bright.inputs["Color"])
    final = mix(nt, r.outputs["Color"], bright.outputs["Color"], s.outputs["Color"])
    nt.links.new(final, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.65


def dirty_cloth(nt, bsdf):
    weave = nt.nodes.new("ShaderNodeTexWave")
    weave.inputs["Scale"].default_value = 90.0
    weave.inputs["Distortion"].default_value = 1.5
    w = ramp(nt, [(0.0, (0.3, 0.28, 0.24, 1)), (1.0, (0.45, 0.43, 0.38, 1))])
    nt.links.new(weave.outputs["Fac"], w.inputs["Fac"])
    dirt = noise(nt, 14.0)
    d = ramp(nt, [(0.4, (1, 1, 1, 1)), (0.62, (0.45, 0.36, 0.24, 1))])
    nt.links.new(dirt.outputs["Fac"], d.inputs["Fac"])
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = 'RGBA'
    mul.blend_type = 'MULTIPLY'
    mul.inputs["Factor"].default_value = 1.0
    nt.links.new(w.outputs["Color"], mul.inputs[6])
    nt.links.new(d.outputs["Color"], mul.inputs[7])
    blood = noise(nt, 9.0, 4.0, 0.7)
    b = ramp(nt, [(0.56, (0, 0, 0, 1)), (0.6, (1, 1, 1, 1))])
    nt.links.new(blood.outputs["Fac"], b.inputs["Fac"])
    red = nt.nodes.new("ShaderNodeRGB")
    red.outputs[0].default_value = (0.16, 0.012, 0.01, 1)
    final = mix(nt, mul.outputs[2], red.outputs[0], b.outputs["Color"])
    nt.links.new(final, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.95


def flat(color, rough):
    def build(nt, bsdf):
        bsdf.inputs["Base Color"].default_value = color
        bsdf.inputs["Roughness"].default_value = rough
    return build


def hazard_label(nt, bsdf):
    # yellow label with black diagonal stripes along its bottom edge
    wave = nt.nodes.new("ShaderNodeTexWave")
    wave.wave_type = 'BANDS'
    wave.bands_direction = 'DIAGONAL'
    wave.wave_profile = 'SAW'
    wave.inputs["Scale"].default_value = 5.0
    stripes = ramp(nt, [(0.49, (0.62, 0.42, 0.02, 1)), (0.51, (0.015, 0.015, 0.015, 1))])
    nt.links.new(wave.outputs["Fac"], stripes.inputs["Fac"])
    nt.links.new(stripes.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.5


# ---------- models ----------

def shade(obj, angle=40):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.shade_auto_smooth(angle=math.radians(angle))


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


# ---------- bake, export, icon ----------

def join(parts, name):
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    obj = bpy.context.object
    obj.name = name
    obj.data.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    shade(obj)
    return obj


def bake(obj, name, size=512):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    uv = obj.data.uv_layers.new(name="bake")
    obj.data.uv_layers.active = uv
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')
    # older UV maps from the primitives would confuse the export: keep only ours
    for layer in list(obj.data.uv_layers):
        if layer.name != "bake":
            obj.data.uv_layers.remove(layer)

    image = bpy.data.images.new(name + "_color", size, size)
    for slot in obj.material_slots:
        nt = slot.material.node_tree
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = image
        nt.nodes.active = node
    scene = bpy.context.scene
    scene.cycles.samples = 8
    scene.render.bake.use_pass_direct = False
    scene.render.bake.use_pass_indirect = False
    scene.render.bake.use_pass_color = True
    scene.render.bake.margin = 6
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'})
    image.filepath_raw = os.path.join(out, name + "_color.png")
    image.file_format = 'PNG'
    image.save()

    # one simple material wearing the baked picture, for the FBX
    baked = bpy.data.materials.new(name)
    baked.use_nodes = True
    tex = baked.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = image
    baked.node_tree.links.new(tex.outputs["Color"], baked.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    obj.data.materials.clear()
    obj.data.materials.append(baked)
    return baked


def export(obj, name):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + ".fbx"), use_selection=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, path_mode='STRIP', mesh_smooth_type='FACE',
                             use_mesh_modifiers=True, add_leaf_bones=False)


def icon(obj, name):
    scene = bpy.context.scene
    scene.render.resolution_x = scene.render.resolution_y = 256
    scene.render.film_transparent = True
    scene.cycles.samples = 48
    scene.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.5, 0.5, 0.55, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.35
    scene.world = world
    key = bpy.data.lights.new("key", 'AREA')
    key.energy = 7
    key.size = 0.4
    k = bpy.data.objects.new("key", key)
    k.location = (0.35, -0.3, 0.5)
    k.rotation_euler = (math.radians(45), 0, math.radians(50))
    scene.collection.objects.link(k)
    rim = bpy.data.lights.new("rim", 'AREA')
    rim.energy = 5
    rim.size = 0.3
    r = bpy.data.objects.new("rim", rim)
    r.location = (-0.3, 0.35, 0.35)
    r.rotation_euler = (math.radians(-50), 0, math.radians(220))
    scene.collection.objects.link(r)

    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    centre = sum(corners, Vector()) / 8
    radius = max((c - centre).length for c in corners)
    cam = bpy.data.cameras.new("cam")
    cam.lens = 70
    c = bpy.data.objects.new("cam", cam)
    direction = Vector((0.55, -0.75, 0.6)).normalized()
    c.location = centre + direction * radius * 4.3
    c.rotation_euler = (centre - c.location).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(c)
    scene.camera = c
    scene.render.filepath = os.path.join(out, name + "_icon.png")
    bpy.ops.render.render(write_still=True)


ITEMS = {"Scrap": scrap, "Cloth": cloth, "Chemicals": chemicals, "Wire": wire}
for name, make in ITEMS.items():
    reset()
    obj = join(make(), name)
    # sit on the floor, centred
    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    low = min(c.z for c in corners)
    mid = sum(corners, Vector()) / 8
    obj.location -= Vector((mid.x, mid.y, low))
    bpy.ops.object.transform_apply(location=True)
    bake(obj, name)
    export(obj, name)
    icon(obj, name)
    dims = obj.dimensions
    print("SALVAGE %s: %d tris, %.3f x %.3f x %.3f m" % (name, sum(len(p.vertices) - 2 for p in obj.data.polygons), dims.x, dims.y, dims.z))
print("SALVAGE done")
