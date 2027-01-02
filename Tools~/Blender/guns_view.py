# The shop's side view of a gun, shared by guns.py and pistol.py.
import os
import bpy
from mathutils import Vector


def side_view(obj, name, light=0.0):
    # the shop's weapon picture: a side view on a clear background, muzzle to the right, like the others
    import kit
    scene = bpy.context.scene
    scene.render.resolution_x, scene.render.resolution_y = 512, 256
    scene.render.film_transparent = True
    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    centre = sum(corners, Vector()) / 8
    cam = bpy.data.cameras.new("side")
    cam.type = 'ORTHO'
    # twice as wide as it is tall, so a short, tall gun is fitted by its height
    cam.ortho_scale = max(obj.dimensions.y * 1.08, obj.dimensions.z * 2.16)
    cam.clip_start = 0.001
    c = bpy.data.objects.new("side", cam)
    c.location = centre + Vector((-2.0, 0, 0))
    c.rotation_euler = Vector((1, 0, 0)).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(c)
    if light > 0:
        # a small dark gun needs a lamp of its own on the side that shows
        lamp = bpy.data.lights.new("side", 'AREA')
        lamp.energy, lamp.size = light, 0.5
        l = bpy.data.objects.new("side lamp", lamp)
        l.location = centre + Vector((-0.55, -0.2, 0.5))
        l.rotation_euler = (centre - l.location).to_track_quat('-Z', 'Y').to_euler()
        scene.collection.objects.link(l)
    scene.camera = c
    scene.render.filepath = os.path.join(kit.out, name + "_side.png")
    bpy.ops.render.render(write_still=True)
