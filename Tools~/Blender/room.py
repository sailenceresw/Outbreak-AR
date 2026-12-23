# Makes the ruined room's surfaces: Wall, Floor and Metal, each a colour picture and a normal map that
# tile without seams. Each is real geometry in a one-unit tile (bricks, chipped plaster, cracked
# concrete with debris, riveted rusty plates), copied into the eight tiles around it so anything that
# crosses an edge carries on at the other side, and rendered from straight above: once in soft sky
# light for the colour (gaps and cracks come out darker), once showing which way each point faces.
# Large patterns use noise that wraps round, so the edges meet.
#   blender -b --factory-startup -P room.py -- <out folder>
import bpy, bmesh, math, os, sys, random
import numpy as np
from mathutils import Matrix, Vector

out = sys.argv[sys.argv.index("--") + 1]
SIZE = int(os.environ.get("ROOM_SIZE", "1024"))
SAMPLES = int(os.environ.get("ROOM_SAMPLES", "48"))
ONLY = os.environ.get("ROOM_ONLY", "")
TAU = 2 * math.pi


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    tile = bpy.data.collections.new("tile")
    scene.collection.children.link(tile)
    return scene, tile


# ---------- noise that wraps round (numpy, for shapes) ----------

def value_noise(u, v, cx, cy, grid):
    x = (u % 1.0) * cx
    y = (v % 1.0) * cy
    x0 = np.floor(x).astype(int)
    y0 = np.floor(y).astype(int)
    fx, fy = x - x0, y - y0
    sx, sy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    x0, y0 = x0 % cx, y0 % cy
    x1, y1 = (x0 + 1) % cx, (y0 + 1) % cy
    a = grid[y0, x0] * (1 - sx) + grid[y0, x1] * sx
    b = grid[y1, x0] * (1 - sx) + grid[y1, x1] * sx
    return a * (1 - sy) + b * sy


def fbm(u, v, base, octaves, seed, stretch=1, gain=0.5):
    rng = np.random.default_rng(seed)
    total, amp, norm = 0.0, 1.0, 0.0
    for o in range(octaves):
        cx, cy = base * stretch * 2 ** o, base * 2 ** o
        total = total + amp * value_noise(u, v, cx, cy, rng.random((cy, cx)))
        norm += amp
        amp *= gain
    return total / norm


# ---------- noise that wraps round (shader nodes, for colour) ----------

class Nodes:
    def __init__(self, material):
        self.nt = material.node_tree
        self.coord = self.nt.nodes.new("ShaderNodeTexCoord")
        self.sep = self.nt.nodes.new("ShaderNodeSeparateXYZ")
        self.nt.links.new(self.coord.outputs["Object"], self.sep.inputs[0])

    def math(self, op, a, b=None):
        n = self.nt.nodes.new("ShaderNodeMath")
        n.operation = op
        for i, x in enumerate([a, b]):
            if x is None:
                continue
            if isinstance(x, (int, float)):
                n.inputs[i].default_value = x
            else:
                self.nt.links.new(x, n.inputs[i])
        return n.outputs[0]

    # 4D noise on a torus: going once across the tile goes once round, so both edges are the same
    def tnoise(self, scale, detail=6.0, rough=0.55, sy=None, seed=0.0):
        sy = scale if sy is None else sy
        ax = self.math('MULTIPLY', self.sep.outputs["X"], TAU)
        ay = self.math('MULTIPLY', self.sep.outputs["Y"], TAU)
        rx, ry = scale / TAU, sy / TAU
        comb = self.nt.nodes.new("ShaderNodeCombineXYZ")
        self.nt.links.new(self.math('ADD', self.math('MULTIPLY', self.math('COSINE', ax), rx), seed * 7.3), comb.inputs[0])
        self.nt.links.new(self.math('MULTIPLY', self.math('SINE', ax), rx), comb.inputs[1])
        self.nt.links.new(self.math('MULTIPLY', self.math('COSINE', ay), ry), comb.inputs[2])
        tex = self.nt.nodes.new("ShaderNodeTexNoise")
        tex.noise_dimensions = '4D'
        tex.inputs["Scale"].default_value = 1.0
        tex.inputs["Detail"].default_value = detail
        tex.inputs["Roughness"].default_value = rough
        self.nt.links.new(comb.outputs[0], tex.inputs["Vector"])
        self.nt.links.new(self.math('MULTIPLY', self.math('SINE', ay), ry), tex.inputs["W"])
        return tex.outputs["Fac"]

    # small objects don't need to wrap: every copy of them is the same mesh
    def noise(self, scale, detail=4.0):
        tex = self.nt.nodes.new("ShaderNodeTexNoise")
        tex.inputs["Scale"].default_value = scale
        tex.inputs["Detail"].default_value = detail
        self.nt.links.new(self.coord.outputs["Object"], tex.inputs["Vector"])
        return tex.outputs["Fac"]

    def attr(self, name):
        a = self.nt.nodes.new("ShaderNodeAttribute")
        a.attribute_name = name
        return a.outputs["Fac"]

    def ramp(self, fac, stops):
        r = self.nt.nodes.new("ShaderNodeValToRGB")
        els = r.color_ramp.elements
        els[0].position, els[0].color = stops[0][0], (*stops[0][1], 1)
        els[1].position, els[1].color = stops[-1][0], (*stops[-1][1], 1)
        for pos, col in stops[1:-1]:
            e = els.new(pos)
            e.color = (*col, 1)
        self.nt.links.new(fac, r.inputs["Fac"])
        return r.outputs["Color"]

    def mix(self, a, b, fac, mode='MIX'):
        m = self.nt.nodes.new("ShaderNodeMix")
        m.data_type = 'RGBA'
        m.blend_type = mode
        for sock, x in ((m.inputs["Factor"], fac), (m.inputs[6], a), (m.inputs[7], b)):
            if isinstance(x, (int, float)):
                sock.default_value = x
            elif isinstance(x, tuple):
                sock.default_value = (*x, 1)
            else:
                self.nt.links.new(x, sock)
        return m.outputs[2]

    # 0 below lo, 1 above hi
    def step(self, x, lo, hi):
        m = self.nt.nodes.new("ShaderNodeMapRange")
        m.interpolation_type = 'SMOOTHSTEP'
        self.nt.links.new(x, m.inputs["Value"])
        m.inputs["From Min"].default_value = lo
        m.inputs["From Max"].default_value = hi
        return m.outputs["Result"]

    # dried blood in a few patches, running down in drips (the tile's +Y is up on a wall)
    def blood(self, color, seed, drips=True, amount=0.6):
        patch = self.step(self.tnoise(2.6, 3.0, 0.5, seed=seed), amount, amount + 0.05)
        if drips:
            runs = self.step(self.tnoise(38.0, 2.0, 0.4, sy=2.5, seed=seed + 1), 0.6, 0.64)
            below = self.step(self.tnoise(2.6, 3.0, 0.5, seed=seed), amount - 0.12, amount - 0.06)
            patch = self.math('MAXIMUM', patch, self.math('MULTIPLY', runs, below))
        speck = self.step(self.noise(300.0, 2.0), 0.62, 0.66)
        patch = self.math('MAXIMUM', patch, self.math('MULTIPLY', speck, self.step(self.tnoise(5.0, seed=seed + 2), 0.55, 0.6)))
        dark = self.mix((0.10, 0.006, 0.005), (0.04, 0.003, 0.003), self.tnoise(24.0, seed=seed + 3))
        return self.mix(color, dark, self.math('MULTIPLY', patch, 0.92))

    def finish(self, color, rough=0.85):
        bsdf = self.nt.nodes["Principled BSDF"]
        self.nt.links.new(color, bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Specular IOR Level"].default_value = 0.15


def material(name, build):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n = Nodes(m)
    build(n)
    return m


# ---------- meshes ----------

def grid_mesh(name, n, height, keep=None, attrs=None, collection=None, mat=None):
    lin = np.linspace(0.0, 1.0, n + 1)
    U, V = np.meshgrid(lin, lin)
    u, v = U.ravel(), V.ravel()
    z = height(u, v)
    i = np.arange(n)
    I, J = np.meshgrid(i, i)
    a = (J * (n + 1) + I).ravel()
    faces = np.column_stack([a, a + 1, a + n + 2, a + n + 1])
    if keep is not None:
        cu = (I.ravel() + 0.5) / n
        cv = (J.ravel() + 0.5) / n
        faces = faces[keep(cu, cv)]
    mesh = bpy.data.meshes.new(name)
    mesh.vertices.add(len(u))
    mesh.vertices.foreach_set("co", np.column_stack([u, v, z]).astype(np.float32).ravel())
    mesh.loops.add(len(faces) * 4)
    mesh.loops.foreach_set("vertex_index", faces.astype(np.int32).ravel())
    mesh.polygons.add(len(faces))
    mesh.polygons.foreach_set("loop_start", np.arange(0, len(faces) * 4, 4, dtype=np.int32))
    mesh.polygons.foreach_set("loop_total", np.full(len(faces), 4, dtype=np.int32))
    mesh.update(calc_edges=True)
    mesh.validate()
    for key, values in (attrs or {}).items():
        mesh.attributes.new(key, 'FLOAT', 'POINT').data.foreach_set("value", values(u, v).astype(np.float32))
    mesh.shade_smooth()
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    if mat:
        obj.data.materials.append(mat)
    return obj


def boxes(name, items, collection, mat, bevel=0.003):
    """items: (centre, size, z rotation, value) per box; value goes into the 'pick' attribute."""
    bm = bmesh.new()
    layer = bm.verts.layers.float.new("pick")
    for centre, size, rot, value in items:
        geom = bmesh.ops.create_cube(bm, size=1.0)
        verts = geom["verts"]
        m = Matrix.Translation(Vector(centre)) @ Matrix.Rotation(rot, 4, 'Z') @ Matrix.Diagonal((*size, 1))
        bmesh.ops.transform(bm, matrix=m, verts=verts)
        for vert in verts:
            vert[layer] = value
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    obj.data.materials.append(mat)
    if bevel:
        b = obj.modifiers.new("bevel", 'BEVEL')
        b.width = bevel
        b.segments = 2
        b.limit_method = 'NONE'
    return obj


def rough_up(obj, strength, scale, levels=2):
    """chips and dents: subdivide, then push the surface in and out."""
    s = obj.modifiers.new("subd", 'SUBSURF')
    s.levels = s.render_levels = levels
    s.subdivision_type = 'SIMPLE'
    tex = bpy.data.textures.new(obj.name + "_dents", 'CLOUDS')
    tex.noise_scale = scale
    tex.noise_depth = 3
    d = obj.modifiers.new("dents", 'DISPLACE')
    d.texture = tex
    d.texture_coords = 'OBJECT'
    d.strength = strength
    d.mid_level = 0.5


def surround(scene, tile):
    """the eight neighbouring tiles, so whatever crosses an edge shows at the other side too."""
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            if dx == 0 and dy == 0:
                continue
            e = bpy.data.objects.new("copy", None)
            e.instance_type = 'COLLECTION'
            e.instance_collection = tile
            e.location = (dx, dy, 0)
            scene.collection.objects.link(e)


# ---------- rendering ----------

def render(scene, name):
    cam = bpy.data.cameras.new("cam")
    cam.type = 'ORTHO'
    cam.ortho_scale = 1.0
    c = bpy.data.objects.new("cam", cam)
    c.location = (0.5, 0.5, 2.0)
    scene.collection.objects.link(c)
    scene.camera = c
    scene.render.resolution_x = scene.render.resolution_y = SIZE
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'
    scene.render.image_settings.color_depth = '8'

    # the colour: soft light from the whole sky, so only gaps and cracks get shade
    world = bpy.data.worlds.new("sky")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    scene.world = world
    scene.view_settings.view_transform = 'Standard'
    scene.view_settings.look = 'None'
    scene.cycles.samples = SAMPLES
    scene.cycles.use_denoising = True
    scene.render.filepath = os.path.join(out, name + ".png")
    bpy.ops.render.render(write_still=True)

    # which way each point faces, as the colour itself: x, y and up into red, green and blue
    m = bpy.data.materials.new("facing")
    m.use_nodes = True
    nt = m.node_tree
    for node in list(nt.nodes):
        if node.type != 'OUTPUT_MATERIAL':
            nt.nodes.remove(node)
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    half = nt.nodes.new("ShaderNodeVectorMath")
    half.operation = 'MULTIPLY_ADD'
    half.inputs[1].default_value = (0.5, 0.5, 0.5)
    half.inputs[2].default_value = (0.5, 0.5, 0.5)
    nt.links.new(geo.outputs["Normal"], half.inputs[0])
    emit = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(half.outputs[0], emit.inputs["Color"])
    nt.links.new(emit.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    scene.view_layers[0].material_override = m
    scene.view_settings.view_transform = 'Raw'
    scene.cycles.samples = 16
    scene.cycles.use_denoising = False
    scene.render.filepath = os.path.join(out, name + "_normal.png")
    bpy.ops.render.render(write_still=True)
    scene.view_layers[0].material_override = None
    print("made", name, SIZE)


# ---------- the wall: bricks under chipped, stained plaster (one tile is 1.4 m) ----------

def wall():
    scene, tile = reset()
    rng = random.Random(4)
    cm = 1 / 140.0

    def mortar_look(n):
        base = n.ramp(n.tnoise(40.0), [(0.3, (0.16, 0.15, 0.13)), (0.7, (0.27, 0.25, 0.22))])
        n.finish(n.blood(base, 1.0))

    def brick_look(n):
        base = n.ramp(n.attr("pick"), [(0.0, (0.30, 0.085, 0.05)), (0.5, (0.42, 0.15, 0.085)), (1.0, (0.25, 0.10, 0.07))])
        speck = n.ramp(n.noise(90.0), [(0.35, (0.75, 0.72, 0.7)), (0.65, (1.1, 1.05, 1.0))])
        base = n.mix(base, speck, 1.0, 'MULTIPLY')
        soot = n.ramp(n.tnoise(3.0, seed=5.0), [(0.4, (1, 1, 1)), (0.75, (0.35, 0.33, 0.32))])
        n.finish(n.blood(n.mix(base, soot, 1.0, 'MULTIPLY'), 1.0))

    def plaster_look(n):
        base = n.ramp(n.tnoise(7.0, 8.0, 0.6), [(0.3, (0.22, 0.235, 0.2)), (0.7, (0.34, 0.35, 0.3))])
        streaks = n.ramp(n.tnoise(22.0, 4.0, 0.55, sy=1.5, seed=2.0), [(0.5, (1, 1, 1)), (0.78, (0.72, 0.68, 0.6))])
        base = n.mix(base, streaks, 1.0, 'MULTIPLY')
        grime = n.ramp(n.tnoise(2.0, seed=3.0), [(0.3, (0.55, 0.5, 0.42)), (0.65, (1, 1, 1))])
        base = n.mix(base, grime, 1.0, 'MULTIPLY')
        # older paint showing at the broken edges
        edge = n.step(n.attr("edge"), 0.2, 0.8)
        base = n.mix(base, (0.15, 0.16, 0.14), edge)
        n.finish(n.blood(base, 1.0))

    mortar_m, brick_m, plaster_m = material("mortar", mortar_look), material("brick", brick_look), material("plaster", plaster_look)
    grid_mesh("mortar", 64, lambda u, v: (fbm(u, v, 8, 3, 11) - 0.5) * 0.4 * cm, collection=tile, mat=mortar_m)

    rows, per_row = 18, 6
    course, length, gap = 1.0 / rows, 1.0 / per_row, 1.0 * cm
    items = []
    for r in range(rows):
        shift = length / 2 if r % 2 else 0.0
        for k in range(per_row):
            if rng.random() < 0.04:
                continue
            x = k * length + shift + length / 2
            y = r * course + course / 2
            long = length - gap - (rng.uniform(0, 3) * cm if rng.random() < 0.15 else 0)
            depth = rng.uniform(1.0, 1.6) * cm
            items.append(((x + rng.uniform(-0.15, 0.15) * cm, y, depth / 2 - 0.3 * cm),
                          (long, course - gap + rng.uniform(-0.1, 0.1) * cm, depth),
                          rng.uniform(-0.6, 0.6) * math.pi / 180, rng.random()))
    bricks = boxes("bricks", items, tile, brick_m, bevel=0.25 * cm)
    rough_up(bricks, 0.35 * cm, 0.02, levels=2)

    # plaster with holes broken through to the bricks, a few bullet holes, ragged edges
    holes = []
    for _ in range(7):
        holes.append((rng.random(), rng.random(), rng.uniform(0.8, 1.3) * cm))

    def cover(u, v):
        m = fbm(u, v, 3, 5, 21) + (fbm(u, v, 24, 2, 22) - 0.5) * 0.12
        for hx, hy, hr in holes:
            dx = (u - hx + 0.5) % 1 - 0.5
            dy = (v - hy + 0.5) % 1 - 0.5
            m = np.where(dx * dx + dy * dy < hr * hr, 0.0, m)
        return m

    def edge(u, v):
        return np.clip(1.0 - np.abs(cover(u, v) - 0.5) * 25, 0, 1)

    plaster = grid_mesh("plaster", 640, lambda u, v: 2.2 * cm + (fbm(u, v, 6, 4, 23) - 0.5) * 0.6 * cm + (fbm(u, v, 40, 2, 24) - 0.5) * 0.25 * cm,
                        keep=lambda u, v: cover(u, v) > 0.5, attrs={"edge": edge}, collection=tile, mat=plaster_m)
    solid = plaster.modifiers.new("thick", 'SOLIDIFY')
    solid.thickness = 0.8 * cm
    solid.offset = -1
    surround(scene, tile)
    render(scene, "Wall")


# ---------- the floor: cracked concrete with blood, dust and debris (one tile is 1.6 m) ----------

def floor():
    scene, tile = reset()
    rng = random.Random(9)
    cm = 1 / 160.0

    # cracks: wandering lines that branch, measured with wrap-round distances
    segments = []
    for c in range(6):
        x, y = rng.random(), rng.random()
        angle = rng.uniform(0, TAU)
        for s in range(rng.randint(18, 34)):
            angle += rng.uniform(-0.35, 0.35)
            step = rng.uniform(0.012, 0.03)
            nx, ny = x + math.cos(angle) * step, y + math.sin(angle) * step
            width = 0.7 * cm * (1.0 - s / 45)
            segments.append((x, y, nx, ny, width))
            if rng.random() < 0.12:
                bx, by, ba = nx, ny, angle + rng.choice([-1, 1]) * rng.uniform(0.6, 1.2)
                for t in range(rng.randint(4, 10)):
                    ba += rng.uniform(-0.5, 0.5)
                    ex, ey = bx + math.cos(ba) * 0.015, by + math.sin(ba) * 0.015
                    segments.append((bx, by, ex, ey, width * 0.5))
                    bx, by = ex, ey
            x, y = nx, ny

    def crack(u, v):
        near = np.zeros_like(u)
        for ax, ay, bx, by, w in segments:
            dx, dy = bx - ax, by - ay
            px = (u - ax + 0.5) % 1 - 0.5
            py = (v - ay + 0.5) % 1 - 0.5
            t = np.clip((px * dx + py * dy) / (dx * dx + dy * dy + 1e-9), 0, 1)
            d = np.hypot(px - t * dx, py - t * dy)
            near = np.maximum(near, np.clip(1 - d / (w + 0.6 * cm), 0, 1))
        return near

    def height(u, v):
        return (fbm(u, v, 4, 5, 31) - 0.5) * 0.8 * cm - crack(u, v) ** 1.5 * 1.2 * cm

    def concrete_look(n):
        base = n.ramp(n.tnoise(9.0, 8.0, 0.6), [(0.3, (0.075, 0.072, 0.068)), (0.7, (0.15, 0.145, 0.138))])
        pits = n.ramp(n.noise(400.0, 1.0), [(0.6, (1, 1, 1)), (0.72, (0.6, 0.6, 0.6))])
        base = n.mix(base, pits, 1.0, 'MULTIPLY')
        stain = n.ramp(n.tnoise(2.2, 5.0, 0.6, seed=4.0), [(0.35, (1, 1, 1)), (0.72, (0.42, 0.36, 0.28))])
        base = n.mix(base, stain, 1.0, 'MULTIPLY')
        base = n.mix(base, (0.015, 0.013, 0.012), n.attr("crack"))
        n.finish(n.blood(base, 7.0, drips=False, amount=0.63))

    slab = material("concrete", concrete_look)
    grid_mesh("slab", 360, height, attrs={"crack": crack}, collection=tile, mat=slab)

    def rubble_look(n):
        base = n.ramp(n.attr("pick"), [(0.0, (0.05, 0.048, 0.045)), (0.6, (0.11, 0.105, 0.1)), (1.0, (0.12, 0.05, 0.035))])
        n.finish(n.mix(base, n.ramp(n.noise(60.0), [(0.3, (0.7, 0.7, 0.7)), (0.7, (1.1, 1.1, 1.1))]), 1.0, 'MULTIPLY'))

    rubble = []
    # most of the rubble has fallen along the cracks
    for i in range(170):
        size = rng.uniform(0.4, 2.2) * cm
        if i % 3 and segments:
            ax, ay, bx, by, w = rng.choice(segments)
            x, y = ax + rng.uniform(-2, 2) * cm, ay + rng.uniform(-2, 2) * cm
        else:
            x, y = rng.random(), rng.random()
        rubble.append(((x % 1, y % 1, size * 0.3),
                       (size * rng.uniform(0.8, 1.6), size * rng.uniform(0.7, 1.3), size * rng.uniform(0.5, 0.9)),
                       rng.uniform(0, TAU), rng.random()))
    for _ in range(6):
        size = rng.uniform(2.5, 4.5) * cm
        rubble.append(((rng.random(), rng.random(), size * 0.25),
                       (size * 1.4, size, size * 0.6), rng.uniform(0, TAU), rng.random()))
    stones = boxes("rubble", rubble, tile, material("rubble", rubble_look), bevel=0.15 * cm)
    rough_up(stones, 0.9 * cm, 0.004, levels=3)

    def brass_look(n):
        n.finish(n.ramp(n.noise(80.0), [(0.3, (0.45, 0.32, 0.10)), (0.7, (0.62, 0.48, 0.18))]), rough=0.4)
    brass = material("brass", brass_look)
    for i in range(6):
        bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.34 * cm, depth=2.4 * cm)
        shell = bpy.context.active_object
        shell.rotation_euler = (math.pi / 2, 0, rng.uniform(0, TAU))
        shell.location = (rng.random(), rng.random(), 0.34 * cm)
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        for col in shell.users_collection:
            col.objects.unlink(shell)
        tile.objects.link(shell)
        shell.data.materials.append(brass)
    surround(scene, tile)
    render(scene, "Floor")


# ---------- metal over tables: rusty riveted plates (one tile is 0.8 m) ----------

def metal():
    scene, tile = reset()
    cm = 1 / 80.0

    def seams(u, v):
        su = np.clip(1 - np.minimum(u % 0.5, 0.5 - u % 0.5) / (0.25 * cm), 0, 1)
        sv = np.clip(1 - np.minimum(v % 0.5, 0.5 - v % 0.5) / (0.25 * cm), 0, 1)
        return np.maximum(su, sv)

    def height(u, v):
        dents = (fbm(u, v, 3, 4, 41) - 0.5) * 0.6 * cm
        return dents - seams(u, v) * 0.35 * cm

    def plate_look(n):
        steel = n.ramp(n.noise(30.0), [(0.3, (0.09, 0.09, 0.095)), (0.7, (0.15, 0.15, 0.155))])
        paint = n.step(n.tnoise(6.0, 6.0, 0.6, seed=1.0), 0.5, 0.53)
        base = n.mix(steel, (0.06, 0.075, 0.045), paint)
        rust = n.tnoise(4.0, 8.0, 0.65, seed=2.0)
        rusty = n.ramp(n.tnoise(30.0, seed=3.0), [(0.3, (0.17, 0.06, 0.02)), (0.7, (0.08, 0.03, 0.012))])
        base = n.mix(base, rusty, n.step(rust, 0.48, 0.6))
        scratch = n.step(n.tnoise(90.0, 2.0, 0.3, sy=6.0, seed=4.0), 0.71, 0.73)
        base = n.mix(base, (0.26, 0.26, 0.27), n.math('MULTIPLY', scratch, 0.5))
        base = n.mix(base, (0.06, 0.05, 0.045), n.attr("seam"))
        n.finish(n.blood(base, 9.0, drips=False, amount=0.7), rough=0.6)

    plate = material("plate", plate_look)
    grid_mesh("plate", 260, height, attrs={"seam": seams}, collection=tile, mat=plate)

    def rivet_look(n):
        n.finish(n.ramp(n.noise(40.0), [(0.3, (0.18, 0.08, 0.035)), (0.7, (0.28, 0.27, 0.27))]), rough=0.5)
    rivet = material("rivet", rivet_look)
    spots = []
    for k in range(16):
        t = k / 16 + 1 / 32
        for line in (0.0, 0.5):
            spots += [(line + 1.2 * cm, t), (t, line + 1.2 * cm)]
    bm = bmesh.new()
    for x, y in spots:
        geom = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=0.45 * cm)
        bmesh.ops.transform(bm, matrix=Matrix.Translation((x, y, 0)) @ Matrix.Diagonal((1, 1, 0.5, 1)), verts=geom["verts"])
    mesh = bpy.data.meshes.new("rivets")
    bm.to_mesh(mesh)
    bm.free()
    mesh.shade_smooth()
    obj = bpy.data.objects.new("rivets", mesh)
    tile.objects.link(obj)
    obj.data.materials.append(rivet)
    surround(scene, tile)
    render(scene, "Metal")


for name, make in (("Wall", wall), ("Floor", floor), ("Metal", metal)):
    if not ONLY or name in ONLY.split(","):
        make()
