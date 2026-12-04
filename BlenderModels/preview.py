# Render de previsualización de una colección. Variables esperadas: COLLECTION, OUT, DIST.
import bpy, math
from mathutils import Vector

scene = bpy.context.scene
for c in scene.collection.children:
    c.hide_render = c.name != COLLECTION
cam = bpy.data.objects.get("PreviewCam")
if cam is None:
    cam = bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam"))
    scene.collection.objects.link(cam)
cam.data.lens = 85
target = Vector(TARGET) if "TARGET" in globals() else Vector((0, 0, 0))
d = DIST
cam.location = target + Vector((d * 0.55, -d, d * 0.45))
cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
scene.camera = cam

for nm, loc, energy in (("KeyLight", (0.4, -0.6, 0.7), 14), ("FillLight", (-0.6, -0.3, 0.2), 5)):
    l = bpy.data.objects.get(nm)
    if l is None:
        l = bpy.data.objects.new(nm, bpy.data.lights.new(nm, "AREA"))
        scene.collection.objects.link(l)
    l.data.energy = energy * (d / 0.3) ** 2
    l.data.size = 0.3
    l.location = target + Vector(loc) * (d / 0.3)
    l.rotation_euler = (target - l.location).to_track_quat("-Z", "Y").to_euler()

if scene.world is None:
    scene.world = bpy.data.worlds.new("World")
scene.world.use_nodes = True
scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.32, 0.33, 0.35, 1)
scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
for o in ("Cube", "Light", "Camera"):
    if o in bpy.data.objects:
        bpy.data.objects[o].hide_render = True
scene.render.engine = "BLENDER_EEVEE"
scene.render.resolution_x = 900
scene.render.resolution_y = 700
scene.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("rendered", OUT)
