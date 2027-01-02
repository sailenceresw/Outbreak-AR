# The starting pistol, drawn for this game: a compact 9 mm issued to Halden's guards, with a ported muzzle, a
# stippled grip and their number 7 on the slide. It isn't modelled on any real gun.
# Muzzle along -Y with +Z up, in metres, like the guns in guns.py.
# blender -b --factory-startup -P pistol.py -- <output folder>
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kit
from kit import *
from guns_view import side_view

REAR, FRONT, MUZZLE = 0.052, -0.118, -0.142     # slide back, slide front, end of the ported muzzle
SIDE = 0.0132                                    # half the slide's width


# ---------- looks ----------

def worn(dark, light, bare, edge, grain=70.0):
    """Paint that has rubbed off where hands and holsters touch: bare metal on the edges, dirt in the corners."""
    def build(nt, bsdf):
        n = noise(nt, grain, 8.0, 0.65)
        base = ramp(nt, [(0.35, dark), (0.7, light)])
        nt.links.new(n.outputs["Fac"], base.inputs["Fac"])

        # an edge is where the rounded normal leaves the true one
        bevel = nt.nodes.new("ShaderNodeBevel")
        bevel.samples = 8
        bevel.inputs["Radius"].default_value = 0.0015
        true = nt.nodes.new("ShaderNodeNewGeometry")
        dot = nt.nodes.new("ShaderNodeVectorMath")
        dot.operation = 'DOT_PRODUCT'
        nt.links.new(bevel.outputs["Normal"], dot.inputs[0])
        nt.links.new(true.outputs["Normal"], dot.inputs[1])
        rim = ramp(nt, [(0.86, (edge, edge, edge, 1)), (0.993, (0, 0, 0, 1))])
        nt.links.new(dot.outputs["Value"], rim.inputs["Fac"])
        patchy = noise(nt, 190.0, 3.0, 0.5)
        patches = ramp(nt, [(0.36, (0, 0, 0, 1)), (0.56, (1, 1, 1, 1))])
        nt.links.new(patchy.outputs["Fac"], patches.inputs["Fac"])
        rubbed = nt.nodes.new("ShaderNodeMath")
        rubbed.operation = 'MULTIPLY'
        nt.links.new(rim.outputs["Color"], rubbed.inputs[0])
        nt.links.new(patches.outputs["Color"], rubbed.inputs[1])
        metal = nt.nodes.new("ShaderNodeRGB")
        metal.outputs[0].default_value = bare
        painted = mix(nt, base.outputs["Color"], metal.outputs[0], rubbed.outputs[0])

        # a phone draws no shadows this small, so they are painted in
        corner = nt.nodes.new("ShaderNodeAmbientOcclusion")
        corner.samples = 16
        corner.inputs["Distance"].default_value = 0.012
        depth = ramp(nt, [(0.25, (0.22, 0.2, 0.19, 1)), (0.95, (1, 1, 1, 1))])
        nt.links.new(corner.outputs["AO"], depth.inputs["Fac"])
        shade_in = nt.nodes.new("ShaderNodeMix")
        shade_in.data_type = 'RGBA'
        shade_in.blend_type = 'MULTIPLY'
        shade_in.inputs["Factor"].default_value = 1.0
        nt.links.new(painted, shade_in.inputs[6])
        nt.links.new(depth.outputs["Color"], shade_in.inputs[7])
        nt.links.new(shade_in.outputs[2], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.42
    return build


def stippled(nt, bsdf):
    # thousands of melted dots, as on a grip worked over with a soldering iron
    worn((0.018, 0.019, 0.02, 1), (0.035, 0.036, 0.037, 1), (0.1, 0.1, 0.1, 1), 0.35)(nt, bsdf)
    smooth = bsdf.inputs["Base Color"].links[0].from_socket
    dots = nt.nodes.new("ShaderNodeTexVoronoi")
    dots.inputs["Scale"].default_value = 620.0
    d = ramp(nt, [(0.12, (1.9, 1.9, 1.9, 1)), (0.45, (0.55, 0.55, 0.55, 1))])
    nt.links.new(dots.outputs["Distance"], d.inputs["Fac"])
    both = nt.nodes.new("ShaderNodeMix")
    both.data_type = 'RGBA'
    both.blend_type = 'MULTIPLY'
    both.inputs["Factor"].default_value = 1.0
    nt.links.new(smooth, both.inputs[6])
    nt.links.new(d.outputs["Color"], both.inputs[7])
    nt.links.new(both.outputs[2], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85


# ---------- shapes ----------

def finish(obj, material, bevel, segments=2):
    bpy.context.view_layer.objects.active = obj
    if bevel > 0:
        b = obj.modifiers.new("b", 'BEVEL')
        b.width, b.segments, b.limit_method, b.angle_limit = bevel, segments, 'ANGLE', math.radians(30)
        bpy.ops.object.modifier_apply(modifier="b")
    obj.data.materials.clear()
    obj.data.materials.append(material)
    return obj


def solid(points, axis, low, high):
    """An outline pushed through: 'x' takes (y, z) points and runs across the gun, 'y' takes (x, z) and runs along it."""
    bm = bmesh.new()
    at = (lambda p, t: (t, p[0], p[1])) if axis == 'x' else (lambda p, t: (p[0], t, p[1]))
    a = [bm.verts.new(at(p, low)) for p in points]
    b = [bm.verts.new(at(p, high)) for p in points]
    bm.faces.new(a)
    bm.faces.new(b)
    for i in range(len(points)):
        j = (i + 1) % len(points)
        bm.faces.new((a[i], a[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("solid")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("solid", mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def block(size, centre, turn=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=centre, rotation=(turn, 0, 0))
    obj = bpy.context.object
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return obj


def pin(radius, length, centre, along='x', sides=18):
    turn = {'x': (0, math.pi / 2, 0), 'y': (math.pi / 2, 0, 0), 'z': (0, 0, 0)}[along]
    bpy.ops.mesh.primitive_cylinder_add(vertices=sides, radius=radius, depth=length, location=centre, rotation=turn)
    obj = bpy.context.object
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return obj


def cut(obj, tools):
    for tool in tools:
        m = obj.modifiers.new("cut", 'BOOLEAN')
        m.operation, m.solver, m.object = 'DIFFERENCE', 'EXACT', tool
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier="cut")
        bpy.data.objects.remove(tool)
    return obj


def smooth_loop(points, rounds=2):
    """Rounds an outline off by cutting its corners, twice."""
    for _ in range(rounds):
        out = []
        for i, p in enumerate(points):
            q = points[(i + 1) % len(points)]
            out.append((p[0] * 0.78 + q[0] * 0.22, p[1] * 0.78 + q[1] * 0.22))
            out.append((p[0] * 0.22 + q[0] * 0.78, p[1] * 0.22 + q[1] * 0.78))
        points = out
    return points


def lettering(text, size, centre, side, material):
    bpy.ops.object.text_add()
    t = bpy.context.object
    t.data.body, t.data.size, t.data.extrude = text, size, 0.00012
    t.data.align_x = t.data.align_y = 'CENTER'
    t.data.resolution_u = 2
    bpy.ops.object.convert(target='MESH')
    obj = bpy.context.object
    obj.rotation_euler = (math.pi / 2, 0, side * math.pi / 2)
    obj.location = centre
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    obj.data.materials.clear()
    obj.data.materials.append(material)
    return obj


# ---------- the gun ----------

def pistol():
    slide_paint = node_material("Slide", worn((0.042, 0.044, 0.047, 1), (0.075, 0.078, 0.082, 1), (0.42, 0.42, 0.43, 1), 0.95))
    frame_paint = node_material("Frame", worn((0.02, 0.022, 0.021, 1), (0.036, 0.039, 0.037, 1), (0.12, 0.12, 0.12, 1), 0.5, 160.0))
    grip_paint = node_material("Grip", stippled)
    steel = node_material("Steel", worn((0.2, 0.2, 0.21, 1), (0.34, 0.34, 0.35, 1), (0.6, 0.6, 0.6, 1), 0.7, 220.0))
    amber = node_material("Amber", worn((0.5, 0.17, 0.015, 1), (0.62, 0.24, 0.02, 1), (0.75, 0.45, 0.15, 1), 0.5))
    glow = node_material("Glow", flat((0.25, 0.9, 0.35, 1), 0.4))
    white = node_material("Paint", flat((0.5, 0.49, 0.45, 1), 0.7))
    black = node_material("Hole", flat((0.006, 0.006, 0.006, 1), 0.9))
    parts = []

    # slide: flat sides, shoulders cut at an angle, a lower nose
    top, low = 0.030, 0.003
    outline = [(-SIDE, low), (-SIDE, top - 0.007), (-SIDE + 0.0045, top), (SIDE - 0.0045, top), (SIDE, top - 0.007), (SIDE, low)]
    slide = solid(outline, 'y', FRONT, REAR)
    tools = [block((0.02, 0.034, 0.014), (0.010, -0.022, 0.0265))]             # ejection port, on the right
    for s in (-1, 1):
        for k in range(7):                                                      # grooves to grab it by
            tools.append(block((0.0022, 0.0019, 0.03), (s * SIDE, 0.046 - k * 0.0044, 0.0165), math.radians(-14)))
        for k in range(5):
            tools.append(block((0.0022, 0.0019, 0.03), (s * SIDE, -0.082 - k * 0.0044, 0.0165), math.radians(-14)))
        tools.append(block((0.004, 0.026, 0.0045), (s * SIDE, -0.058, 0.0235)))   # a window that shows the barrel
    tools.append(block((0.05, 0.02, 0.01), (0, FRONT - 0.002, low - 0.001), math.radians(28)))
    parts.append(finish(cut(slide, tools), slide_paint, 0.0006))

    # barrel seen through the port and windows, then the ported muzzle
    parts.append(finish(pin(0.0088, 0.13, (0, -0.052, 0.0185), 'y', 24), steel, 0))
    parts.append(finish(block((0.0165, 0.032, 0.013), (0.0018, -0.022, 0.0205)), steel, 0.0008))
    nose = [(-0.0118, 0.0065), (-0.0118, 0.0235), (-0.008, 0.0278), (0.008, 0.0278), (0.0118, 0.0235), (0.0118, 0.0065), (0.008, 0.0035), (-0.008, 0.0035)]
    muzzle = solid(nose, 'y', MUZZLE, FRONT - 0.0012)
    ports = [block((0.011, 0.0042, 0.02), (0, y, 0.0285)) for y in (-0.1262, -0.1342)]
    ports += [block((0.03, 0.0042, 0.006), (0, y, 0.0185)) for y in (-0.1262, -0.1342)]
    ports.append(pin(0.0058, 0.012, (0, MUZZLE, 0.0165), 'y', 24))
    parts.append(finish(cut(muzzle, ports), steel, 0.0005))
    parts.append(finish(pin(0.0056, 0.002, (0, MUZZLE + 0.0062, 0.0165), 'y', 24), black, 0))

    # frame under the slide, with a rail for a light and a tail over the thumb web
    side_line = [(-0.112, 0.0028), (-0.112, -0.0085), (-0.108, -0.0125), (-0.046, -0.0125), (-0.036, -0.0155), (0.030, -0.0165),
                 (0.044, -0.0165), (0.053, -0.0110), (0.0625, -0.0045), (0.0645, -0.0005), (0.060, 0.0028)]
    frame = solid(side_line, 'x', -0.0122, 0.0122)
    slots = []
    for s in (-1, 1):
        slots.append(block((0.004, 0.056, 0.0028), (s * 0.0125, -0.084, -0.0062)))
    for y in (-0.100, -0.088, -0.076):
        slots.append(block((0.04, 0.0045, 0.004), (0, y, -0.0135)))
    parts.append(finish(cut(frame, slots), frame_paint, 0.0008))

    # grip: raked, swelling at the palm, notched for the fingers
    g = [(-0.011, -0.008), (-0.009, -0.026), (-0.0035, -0.033), (0.0005, -0.044), (0.0065, -0.0515), (0.0095, -0.0625),
         (0.0155, -0.0705), (0.0195, -0.0805), (0.0225, -0.0975), (0.0605, -0.0975), (0.0600, -0.084), (0.0575, -0.068), (0.0520, -0.050),
         (0.0435, -0.032), (0.0385, -0.020), (0.0420, -0.006)]
    grip = solid(smooth_loop(g, 1), 'x', -0.0142, 0.0142)
    parts.append(finish(grip, frame_paint, 0.0042, 4))
    panel = [(0.0045, -0.036), (0.0120, -0.054), (0.0200, -0.073), (0.0265, -0.0925), (0.0560, -0.0925), (0.0530, -0.073), (0.0465, -0.054), (0.0375, -0.033)]
    for s in (-1, 1):
        parts.append(finish(solid(smooth_loop(panel), 'x', *sorted((s * 0.0125, s * 0.0153))), grip_paint, 0.0008))

    # magazine: its foot sticks out below
    foot = [(0.0200, -0.0955), (0.0165, -0.1035), (0.0190, -0.1065), (0.0625, -0.1065), (0.0650, -0.1030), (0.0625, -0.0955)]
    parts.append(finish(solid(foot, 'x', -0.0148, 0.0148), slide_paint, 0.0012))
    parts.append(finish(block((0.0302, 0.028, 0.0015), (0, 0.041, -0.1012)), amber, 0))

    # trigger guard as one strip bent round, then the trigger
    outer = smooth_loop([(-0.050, -0.0135), (-0.0505, -0.033), (-0.046, -0.0395), (-0.012, -0.0385), (-0.003, -0.030), (-0.006, -0.0135)], 2)
    inner = smooth_loop([(-0.0455, -0.010), (-0.0462, -0.031), (-0.043, -0.0352), (-0.014, -0.0345), (-0.0075, -0.028), (-0.009, -0.010)], 2)
    guard = solid(outer, 'x', -0.0052, 0.0052)
    parts.append(finish(cut(guard, [solid(inner, 'x', -0.02, 0.02)]), frame_paint, 0.0009))
    blade = smooth_loop([(-0.0215, -0.0135), (-0.0265, -0.022), (-0.0285, -0.0315), (-0.0255, -0.0322), (-0.0222, -0.024), (-0.0155, -0.0135)], 1)
    parts.append(finish(solid(blade, 'x', -0.0034, 0.0034), amber, 0.0006))

    # small things a hand knows: slide stop, takedown lever, magazine button, pins
    for s in (-1, 1):
        parts.append(finish(block((0.0022, 0.021, 0.0042), (s * 0.0131, 0.008, -0.0012), math.radians(-4)), steel, 0.0006))
        parts.append(finish(pin(0.0036, 0.0022, (s * 0.013, -0.041, -0.0035)), steel, 0.0004))
        parts.append(finish(pin(0.0036, 0.0016, (s * 0.0146, -0.0005, -0.0265)), amber, 0.0004))
        for y, z in ((-0.004, -0.0095), (0.036, -0.0075)):
            parts.append(finish(pin(0.0016, 0.001, (s * 0.0125, y, z), sides=12), steel, 0))

    # sights, with dots that glow in the dark
    rear = block((0.021, 0.0095, 0.0068), (0, 0.0425, 0.0333))
    parts.append(finish(cut(rear, [block((0.0042, 0.03, 0.008), (0, 0.0425, 0.0368))]), slide_paint, 0.0005))
    parts.append(finish(block((0.0036, 0.0085, 0.0066), (0, -0.109, 0.0331)), slide_paint, 0.0004))
    for x, y, z in ((-0.0064, 0.0474, 0.0341), (0.0064, 0.0474, 0.0341), (0, -0.1046, 0.0341)):
        parts.append(finish(pin(0.0012, 0.0006, (x, y, z), 'y', 12), glow, 0))

    # the hammer end, and Halden's markings
    parts.append(finish(pin(0.0042, 0.0012, (0, REAR + 0.0002, 0.0165), 'y'), steel, 0.0003))
    for s in (-1, 1):
        parts.append(lettering("7", 0.0125, (s * (SIDE + 0.00005), 0.006, 0.0128), s, amber))
        parts.append(lettering("HALDEN SECURITY", 0.0042, (s * (SIDE + 0.00005), -0.030, 0.0085), s, white))
    return parts


def pictures(obj, name):
    side_view(obj, name, light=14)


if __name__ == "__main__":
    run({"Pistol": pistol}, "PISTOL", pictures, size=1024)
