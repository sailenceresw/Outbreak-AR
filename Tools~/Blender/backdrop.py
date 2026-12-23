# The home screen's backdrop: a quarantined street at night, cars burning, shapes moving far off in the smoke.
# The street runs away on the left, where the title sits; the buttons cover the right, and the game's own
# zombies (Resources/Art/HomeHorde, rendered in Unity) stand in front of it at the bottom left.
#   blender -b --factory-startup -P backdrop.py -- <out folder>      writes Backdrop.png
import bpy, bmesh, math, os, sys, random
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
W = int(os.environ.get("BACKDROP_W", "1920"))
H = int(os.environ.get("BACKDROP_H", "864"))
SAMPLES = int(os.environ.get("BACKDROP_SAMPLES", "96"))
rng = random.Random(13)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True
scene.cycles.max_bounces = 4
scene.render.resolution_x, scene.render.resolution_y = W, H
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Punchy'
scene.view_settings.exposure = -0.2


# ---------- materials ----------

def mat(name, color, rough=0.8, emit=None, strength=0.0, metal=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = strength
    return m


def noisy(name, a, b, scale, rough=0.85, rough_b=None, bump=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.inputs["Scale"].default_value = scale
    tex.inputs["Detail"].default_value = 8
    r = nt.nodes.new("ShaderNodeValToRGB")
    r.color_ramp.elements[0].color = (*a, 1)
    r.color_ramp.elements[1].color = (*b, 1)
    nt.links.new(tex.outputs["Fac"], r.inputs["Fac"])
    nt.links.new(r.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = rough
    if rough_b is not None:
        # wet patches shine
        rr = nt.nodes.new("ShaderNodeMapRange")
        rr.inputs["To Min"].default_value = rough_b
        rr.inputs["To Max"].default_value = rough
        rr.inputs["From Min"].default_value = 0.45
        rr.inputs["From Max"].default_value = 0.55
        t2 = nt.nodes.new("ShaderNodeTexNoise")
        t2.inputs["Scale"].default_value = scale * 0.25
        nt.links.new(t2.outputs["Fac"], rr.inputs["Value"])
        nt.links.new(rr.outputs["Result"], bsdf.inputs["Roughness"])
    if bump:
        bn = nt.nodes.new("ShaderNodeBump")
        bn.inputs["Strength"].default_value = bump
        nt.links.new(tex.outputs["Fac"], bn.inputs["Height"])
        nt.links.new(bn.outputs["Normal"], bsdf.inputs["Normal"])
    return m


def fog_card(name, color, density, scale):
    # a sheet of drifting smoke: see-through, glowing faintly in the firelight
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.blend_method = 'BLEND'
    nt = m.node_tree
    for n in list(nt.nodes):
        if n.type != 'OUTPUT_MATERIAL':
            nt.nodes.remove(n)
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.inputs["Scale"].default_value = scale
    tex.inputs["Detail"].default_value = 4
    tex.inputs["Distortion"].default_value = 1.5
    ramp = nt.nodes.new("ShaderNodeMapRange")
    ramp.inputs["From Min"].default_value = 0.35
    ramp.inputs["From Max"].default_value = 0.75
    ramp.inputs["To Max"].default_value = density
    nt.links.new(tex.outputs["Fac"], ramp.inputs["Value"])
    clear = nt.nodes.new("ShaderNodeBsdfTransparent")
    glow = nt.nodes.new("ShaderNodeEmission")
    glow.inputs["Color"].default_value = (*color, 1)
    glow.inputs["Strength"].default_value = 1.0
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(ramp.outputs["Result"], mix.inputs[0])
    nt.links.new(clear.outputs[0], mix.inputs[1])
    nt.links.new(glow.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    return m


asphalt = noisy("asphalt", (0.012, 0.012, 0.014), (0.035, 0.034, 0.033), 3.0, 0.75, 0.08, bump=0.15)
concrete = noisy("concrete", (0.012, 0.011, 0.011), (0.035, 0.032, 0.03), 1.5, bump=0.3)
brick = noisy("brick", (0.016, 0.008, 0.006), (0.04, 0.02, 0.014), 2.0, bump=0.3)
dark_glass = mat("glass", (0.005, 0.005, 0.006), 0.1)
lit_window = mat("lit", (0.1, 0.05, 0.02), 0.5, (1.0, 0.45, 0.12), 1.5)
cold_window = mat("cold", (0.05, 0.06, 0.08), 0.5, (0.45, 0.6, 1.0), 0.8)
car_paint = [mat("car%d" % i, c, 0.35, metal=0.4) for i, c in enumerate([(0.06, 0.01, 0.01), (0.02, 0.03, 0.05), (0.05, 0.05, 0.05)])]
burnt = noisy("burnt", (0.004, 0.003, 0.003), (0.03, 0.015, 0.008), 4.0)
flesh = mat("dead", (0.008, 0.008, 0.007), 0.9)
def fire_volume(seed):
    # flames: noise that thins out with height, glowing hot orange through to deep red
    m = bpy.data.materials.new("fire")
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        if n.type != 'OUTPUT_MATERIAL':
            nt.nodes.remove(n)
    coord = nt.nodes.new("ShaderNodeTexCoord")
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.noise_dimensions = '4D'
    tex.inputs["W"].default_value = seed
    tex.inputs["Scale"].default_value = 3.2
    tex.inputs["Detail"].default_value = 6
    tex.inputs["Distortion"].default_value = 0.8
    nt.links.new(coord.outputs["Generated"], tex.inputs["Vector"])
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(coord.outputs["Generated"], sep.inputs[0])
    # tongues: the noise has to beat a threshold that climbs with height
    up = nt.nodes.new("ShaderNodeMapRange")
    up.inputs["To Min"].default_value = 0.42
    up.inputs["To Max"].default_value = 0.78
    nt.links.new(sep.outputs["Z"], up.inputs["Value"])
    diff = nt.nodes.new("ShaderNodeMath")
    diff.operation = 'SUBTRACT'
    nt.links.new(tex.outputs["Fac"], diff.inputs[0])
    nt.links.new(up.outputs["Result"], diff.inputs[1])
    # and fade out towards the sides of the box
    sx = nt.nodes.new("ShaderNodeMath"); sx.operation = 'PINGPONG'; sx.inputs[1].default_value = 0.5
    nt.links.new(sep.outputs["X"], sx.inputs[0])
    sy = nt.nodes.new("ShaderNodeMath"); sy.operation = 'PINGPONG'; sy.inputs[1].default_value = 0.5
    nt.links.new(sep.outputs["Y"], sy.inputs[0])
    side = nt.nodes.new("ShaderNodeMath"); side.operation = 'MULTIPLY'
    nt.links.new(sx.outputs[0], side.inputs[0]); nt.links.new(sy.outputs[0], side.inputs[1])
    edge = nt.nodes.new("ShaderNodeMapRange")
    edge.inputs["From Max"].default_value = 0.1
    nt.links.new(side.outputs[0], edge.inputs["Value"])
    heat = nt.nodes.new("ShaderNodeMath"); heat.operation = 'MULTIPLY'; heat.use_clamp = True
    nt.links.new(diff.outputs[0], heat.inputs[0]); nt.links.new(edge.outputs["Result"], heat.inputs[1])
    gain = nt.nodes.new("ShaderNodeMath"); gain.operation = 'MULTIPLY'; gain.inputs[1].default_value = 6.0; gain.use_clamp = True
    nt.links.new(heat.outputs[0], gain.inputs[0])
    col = nt.nodes.new("ShaderNodeValToRGB")
    col.color_ramp.elements[0].color = (0.5, 0.03, 0.0, 1)
    col.color_ramp.elements[1].color = (1.0, 0.75, 0.3, 1)
    mid = col.color_ramp.elements.new(0.45)
    mid.color = (1.0, 0.28, 0.02, 1)
    nt.links.new(gain.outputs[0], col.inputs["Fac"])
    vol = nt.nodes.new("ShaderNodeVolumePrincipled")
    vol.inputs["Density"].default_value = 0.0
    nt.links.new(col.outputs["Color"], vol.inputs["Emission Color"])
    st = nt.nodes.new("ShaderNodeMath"); st.operation = 'MULTIPLY'; st.inputs[1].default_value = 30.0
    nt.links.new(gain.outputs[0], st.inputs[0])
    nt.links.new(st.outputs[0], vol.inputs["Emission Strength"])
    nt.links.new(vol.outputs[0], nt.nodes["Material Output"].inputs["Volume"])
    return m


def smoke_volume(seed):
    # a dark column rising off the fire, lit from below
    m = bpy.data.materials.new("smoke")
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        if n.type != 'OUTPUT_MATERIAL':
            nt.nodes.remove(n)
    coord = nt.nodes.new("ShaderNodeTexCoord")
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.noise_dimensions = '4D'
    tex.inputs["W"].default_value = seed
    tex.inputs["Scale"].default_value = 2.0
    tex.inputs["Detail"].default_value = 5
    nt.links.new(coord.outputs["Generated"], tex.inputs["Vector"])
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(coord.outputs["Generated"], sep.inputs[0])
    sx = nt.nodes.new("ShaderNodeMath"); sx.operation = 'PINGPONG'; sx.inputs[1].default_value = 0.5
    nt.links.new(sep.outputs["X"], sx.inputs[0])
    sy = nt.nodes.new("ShaderNodeMath"); sy.operation = 'PINGPONG'; sy.inputs[1].default_value = 0.5
    nt.links.new(sep.outputs["Y"], sy.inputs[0])
    side = nt.nodes.new("ShaderNodeMath"); side.operation = 'MULTIPLY'
    nt.links.new(sx.outputs[0], side.inputs[0]); nt.links.new(sy.outputs[0], side.inputs[1])
    shape = nt.nodes.new("ShaderNodeMath"); shape.operation = 'MULTIPLY'
    nt.links.new(side.outputs[0], shape.inputs[0]); nt.links.new(tex.outputs["Fac"], shape.inputs[1])
    dens = nt.nodes.new("ShaderNodeMapRange")
    dens.inputs["From Min"].default_value = 0.06
    dens.inputs["From Max"].default_value = 0.14
    dens.inputs["To Max"].default_value = 1.4
    nt.links.new(shape.outputs[0], dens.inputs["Value"])
    vol = nt.nodes.new("ShaderNodeVolumePrincipled")
    vol.inputs["Color"].default_value = (0.05, 0.045, 0.04, 1)
    nt.links.new(dens.outputs["Result"], vol.inputs["Density"])
    nt.links.new(vol.outputs[0], nt.nodes["Material Output"].inputs["Volume"])
    return m
tape_m = mat("tape", (0.5, 0.35, 0.01), 0.6)
barrier_m = noisy("barrier", (0.05, 0.048, 0.045), (0.12, 0.11, 0.1), 4.0, bump=0.4)
sign_m = mat("sign", (0.1, 0.01, 0.01), 0.5, (1.0, 0.04, 0.02), 0.6)
lamp_m = mat("lamp", (1, 1, 1), 0.5, (0.7, 0.85, 1.0), 25.0)
pole_m = mat("pole", (0.03, 0.03, 0.03), 0.5, metal=0.8)


# ---------- helpers ----------

def box(size, loc, material, rot=(0, 0, 0), bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.object
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    if bevel:
        b = o.modifiers.new("b", 'BEVEL')
        b.width = bevel
        b.segments = 2
    o.data.materials.append(material)
    return o


def light(kind, loc, energy, color, size=0.5, rot=(0, 0, 0)):
    d = bpy.data.lights.new(kind, kind)
    d.energy = energy
    d.color = color
    if kind in ('POINT', 'SPOT'):
        d.shadow_soft_size = size
    if kind == 'AREA':
        d.size = size
    o = bpy.data.objects.new(kind, d)
    o.location = loc
    o.rotation_euler = rot
    scene.collection.objects.link(o)
    return o


# ---------- the street ----------

box((60, 200, 0.2), (0, 80, -0.1), asphalt)
# kerbs and pavements
for side in (-1, 1):
    box((3.2, 200, 0.25), (side * 7.6, 80, 0.02), concrete)

# buildings both sides, uneven, with rows of windows facing the street; a few still lit
for side in (-1, 1):
    y = 2.0
    while y < 140:
        depth = rng.uniform(7, 14)
        height = rng.uniform(7, 24)
        face = side * 9.2
        b = box((6, depth - 0.4, height), (face + side * 3, y + depth / 2, height / 2), rng.choice([concrete, brick]))
        rows, cols = int(height / 3.0), max(2, int(depth / 2.4))
        for r in range(1, rows):
            for c in range(cols):
                wy = y + (c + 0.5) * depth / cols
                roll = rng.random()
                m = lit_window if roll < 0.04 else cold_window if roll < 0.055 else dark_glass
                if roll > 0.93:
                    continue
                if side == 1 and y < 40 and m is not dark_glass:
                    m = dark_glass      # the buttons sit over the near right; keep it quiet
                box((0.05, 1.1, 1.5), (face - side * 0.02, wy, r * 3.0), m)
        # a broken sign over a shop
        if side == -1 and rng.random() < 0.15:
            box((0.15, depth * 0.6, 0.8), (face - side * 0.3, y + depth / 2, 3.6), sign_m)
        y += depth


# ---------- wrecks, barricade, lamps ----------

def car(x, y, turn, paint, tilt=0.0, burning=False):
    parts = [box((1.9, 4.3, 0.75), (x, y, 0.55), paint, (tilt, 0, turn), 0.08),
             box((1.6, 2.2, 0.6), (x, y - 0.2, 1.15), dark_glass, (tilt, 0, turn), 0.08)]
    for dx in (-0.85, 0.85):
        for dy in (-1.4, 1.4):
            p = Vector((dx, dy, 0))
            p.rotate(__import__("mathutils").Euler((0, 0, turn)))
            bpy.ops.mesh.primitive_cylinder_add(radius=0.36, depth=0.25, location=(x + p.x, y + p.y, 0.36),
                                                rotation=(0, math.pi / 2, turn))
            bpy.context.object.data.materials.append(burnt)
    if burning:
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, 2.6))
        flame = bpy.context.object
        flame.scale = (2.6, 4.6, 3.6)
        flame.data.materials.append(fire_volume(rng.random() * 10))
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x + 0.5, y + 1.0, 7.5))
        smoke = bpy.context.object
        smoke.scale = (5, 6, 9)
        smoke.data.materials.append(smoke_volume(rng.random() * 10))
        light('POINT', (x, y, 2.4), 14000, (1.0, 0.38, 0.08), 1.5)


car(-3.2, 14, 0.35, burnt, burning=True)
car(3.4, 24, -0.2, car_paint[1])
car(-1.5, 38, 1.2, car_paint[0], tilt=0.2)
car(4.5, 55, 0.1, burnt, burning=True)
car(-2.5, 80, 0.6, burnt, burning=True)

# the quarantine barricade across the near street
for x in (-6.0, -3.6, -1.2):
    box((2.2, 0.6, 0.9), (x, 7.0, 0.45), barrier_m, (0, 0, rng.uniform(-0.15, 0.15)), 0.05)
box((7.5, 0.02, 0.08), (-3.4, 6.65, 1.0), tape_m, (0, 0.05, 0))
box((7.0, 0.02, 0.08), (-3.4, 6.65, 0.75), tape_m, (0, -0.04, 0))

for y in (20, 46, 72):
    for side in (-1, 1):
        box((0.12, 0.12, 6), (side * 6.6, y, 3), pole_m)
        box((1.2, 0.12, 0.12), (side * 6.1, y, 6), pole_m)
        on = (y == 46 and side == 1)
        if on:
            box((0.5, 0.3, 0.1), (side * 5.6, y, 5.95), lamp_m)
            light('SPOT', (side * 5.6, y, 5.8), 3000, (0.7, 0.85, 1.0), 0.3, (0, 0, 0))


# ---------- the dead ----------

def walker(x, y, turn, lean, arm):
    parts = []
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.13, location=(x, y + lean * 0.5, 1.68))
    parts.append(bpy.context.object)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.2, depth=0.7, location=(x, y + lean * 0.3, 1.22), rotation=(lean, 0, 0))
    parts.append(bpy.context.object)
    for s in (-1, 1):
        step = rng.uniform(-0.25, 0.25) * s
        bpy.ops.mesh.primitive_cylinder_add(radius=0.08, depth=0.9, location=(x + s * 0.11, y + step * 0.5, 0.45), rotation=(step, 0, 0))
        parts.append(bpy.context.object)
        reach = arm + rng.uniform(-0.3, 0.3)
        bpy.ops.mesh.primitive_cylinder_add(radius=0.055, depth=0.65, location=(x + s * 0.27, y - 0.2 + lean * 0.4, 1.3 - 0.1 * (1 - reach)),
                                            rotation=(math.pi / 2 * reach + lean, 0, s * 0.15))
        parts.append(bpy.context.object)
    for p in parts:
        p.data.materials.append(flesh)
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    o = bpy.context.object
    o.rotation_euler.z = turn
    return o


# only far off, where the smoke turns them into shapes; the game's real zombies stand in front on the menu
spots = [(-2.6, 30, 0.1), (-0.8, 33, 0.0), (1.6, 36, -0.1), (-1.6, 44, 0.0), (0.9, 47, 0.2), (2.6, 52, 0.0),
         (-0.2, 60, 0.0), (2.0, 64, 0.0), (-2.2, 68, 0.1)]
for x, y, turn in spots:
    walker(x, y, turn + math.pi, rng.uniform(0.1, 0.35), rng.uniform(0.6, 1.0))


# ---------- smoke and sky ----------

# smoky air over the whole street, so the fires and the one working lamp glow through it
haze = bpy.data.materials.new("haze")
haze.use_nodes = True
hn = haze.node_tree
for n in list(hn.nodes):
    if n.type != 'OUTPUT_MATERIAL':
        hn.nodes.remove(n)
vol = hn.nodes.new("ShaderNodeVolumePrincipled")
vol.inputs["Density"].default_value = 0.0035
vol.inputs["Anisotropy"].default_value = 0.35
vol.inputs["Color"].default_value = (0.8, 0.75, 0.7, 1)
hn.links.new(vol.outputs[0], hn.nodes["Material Output"].inputs["Volume"])
bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 70, 12))
air = bpy.context.object
air.scale = (40, 150, 24)
air.data.materials.append(haze)
for y in (20, 45):
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, y, 5), rotation=(math.pi / 2, 0, 0))
    card = bpy.context.object
    card.scale = (60, 10, 1)
    card.data.materials.append(fog_card("smoke%d" % y, (0.05, 0.02, 0.012), 0.5, 0.07))

world = bpy.data.worlds.new("sky")
world.use_nodes = True
nt = world.node_tree
bg = nt.nodes["Background"]
grad = nt.nodes.new("ShaderNodeTexGradient")
coord = nt.nodes.new("ShaderNodeTexCoord")
sep = nt.nodes.new("ShaderNodeSeparateXYZ")
nt.links.new(coord.outputs["Generated"], sep.inputs[0])
ramp = nt.nodes.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].position = 0.5
ramp.color_ramp.elements[0].color = (0.25, 0.04, 0.012, 1)
e = ramp.color_ramp.elements.new(0.56)
e.color = (0.05, 0.015, 0.02, 1)
ramp.color_ramp.elements[1].position = 0.75
ramp.color_ramp.elements[1].color = (0.004, 0.005, 0.012, 1)
nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
bg.inputs["Strength"].default_value = 0.35
scene.world = world

# a low cold moon behind the smoke, and a faint fill so the near street isn't black
bpy.ops.mesh.primitive_uv_sphere_add(radius=4, location=(-30, 160, 30))
bpy.context.object.data.materials.append(mat("moon", (1, 1, 1), 1.0, (0.8, 0.85, 1.0), 3.0))
light('SUN', (0, 0, 20), 0.25, (0.5, 0.6, 1.0), rot=(math.radians(60), 0, math.radians(200)))



# ---------- camera: low, down the street, the vanishing point on the left third ----------

cam = bpy.data.cameras.new("cam")
cam.lens = 30
cam.shift_x = 0.17
c = bpy.data.objects.new("cam", cam)
c.location = (1.2, -1.5, 1.35)
c.rotation_euler = (math.radians(88), 0, math.radians(-4))
scene.collection.objects.link(c)
scene.camera = c

scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGB'
scene.render.filepath = os.path.join(out, "Backdrop.png")
bpy.ops.render.render(write_still=True)
print("made Backdrop", W, H)
