# Shared Blender toolkit for Outbreak AR's models: materials, baking, export and icons.
# Scripts next to it import it; each builds its items and calls run(items, tag).
import bpy, bmesh, math, os, sys, random
from mathutils import Vector

out = None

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



def shade(obj, angle=40):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.shade_auto_smooth(angle=math.radians(angle))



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
    cam.clip_start = 0.001      # small things like a 2 cm casing sit closer than the default 10 cm
    c = bpy.data.objects.new("cam", cam)
    direction = Vector((0.55, -0.75, 0.6)).normalized()
    c.location = centre + direction * radius * 4.3
    c.rotation_euler = (centre - c.location).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(c)
    scene.camera = c
    scene.render.filepath = os.path.join(out, name + "_icon.png")
    bpy.ops.render.render(write_still=True)



def run(items, tag, after=None, size=512):
    """Builds, bakes, exports and draws every item: items maps a name to a function returning its parts.
    after(obj, name), if given, runs last for each item, e.g. to draw another picture."""
    global out
    out = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out, exist_ok=True)
    for name, make in items.items():
        reset()
        obj = join(make(), name)
        # sit on the floor, centred
        corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
        low = min(c.z for c in corners)
        mid = sum(corners, Vector()) / 8
        obj.location -= Vector((mid.x, mid.y, low))
        bpy.ops.object.transform_apply(location=True)
        bake(obj, name, size)
        export(obj, name)
        icon(obj, name)
        if after is not None:
            after(obj, name)
        dims = obj.dimensions
        print("%s %s: %d tris, %.3f x %.3f x %.3f m" % (tag, name, sum(len(p.vertices) - 2 for p in obj.data.polygons), dims.x, dims.y, dims.z))
    print(tag + " done")
