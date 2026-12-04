# Exporta cada pieza (raíz + jerarquía) a FBX para Unity. Variable esperada: OUT_DIR.
import bpy, os
os.makedirs(OUT_DIR, exist_ok=True)
exported = []
for name in BUILDERS:
    root = bpy.data.objects[name]
    root.location = (0, 0, 0)
    root.rotation_euler = (0, 0, 0)
    bpy.ops.object.select_all(action="DESELECT")
    for o in [root] + list(root.children_recursive):
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    path = os.path.join(OUT_DIR, name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"EMPTY", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", use_mesh_modifiers=True, mesh_smooth_type="FACE",
        add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
    exported.append(name)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_DIR, "..", "..", "..", "..", "BlenderModels", "piezas_tablero.blend"))
print("exported", len(exported), exported)
