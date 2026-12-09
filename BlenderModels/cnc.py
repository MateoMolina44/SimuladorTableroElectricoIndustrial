"""Adapta los modelos de cncelectric a las piezas del catálogo (medidas, bornes, palanca, display).
Uso: blender -b --factory-startup -P cnc.py -- <proyecto> <descargas> <salida_vistas> [export]"""
import bpy, bmesh, sys, os, json, math, hashlib
from mathutils import Vector, Matrix

PROJ, DL, VIEWS = sys.argv[sys.argv.index('--') + 1:][:3]
EXPORT = 'export' in sys.argv
exec(open(os.path.join(PROJ, 'BlenderModels', 'lib.py'), encoding='utf-8').read())
ART = os.path.join(PROJ, 'Assets', '_Project', 'Art', 'Models')
CNC = os.path.join(ART, 'Cnc')
TERMS = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'cnc_terms.json')))
SRC = {'mcb': 'ycb9-63_miniature_circuit_breaker.glb', 'rcd': 'ycb9rl-63b_rccb.glb', 'km': 'cjx2s_ac_contactor.glb',
       'th': 'jr28s_thermal_relay.glb', 'vfd': 'vfd/in/Sketchfab_2026_12_09_09_59_13.glb',
       'spd': 'ycs7n_series_surge_protection_device.glb'}
# nombre de la pieza: (fuente, giro en Z, ancho, alto, fondo [mm], copias, triángulos por copia)
PARTS = {
    'MCB_1P': ('mcb', -90, 18, 85, 70, 1, 9000),
    'MCB_3P': ('mcb', -90, 54, 85, 70, 3, 7000),
    'RCD_4P': ('rcd', 0, 72, 85, 70, 2, 9000),
    'Contactor': ('km', 0, 45, 74, 80, 1, 18000),
    'ThermalRelay': ('th', 0, 45, 70, 75, 1, 30000),
    'VFD': ('vfd', 0, 72, 140, 120, 1, 90000),
    # Borne de paso: no hay uno descargable, se usa el protector de sobretensión YCS7N achicado.
    'TerminalBlock': ('spd', 90, 6.2, 45, 45, 1, 5000),
    'TerminalBlock_PE': ('spd', 90, 6.2, 45, 45, 1, 5000),
    # Borneras fijas de red y de salida: un módulo por borne.
    'SupplyStrip': ('spd', 90, 40, 50, 45, 5, 3000),
    'OutputStrip': ('spd', 90, 32, 50, 45, 4, 3000),
}
materials_info = {}


def bounds(objs):
    pts = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    return (Vector([min(p[i] for p in pts) for i in range(3)]), Vector([max(p[i] for p in pts) for i in range(3)]))


def load(key, rot):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(DL, SRC[key]))
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == 'MESH']
    bpy.context.view_layer.update()
    turn = Matrix.Rotation(math.radians(rot), 4, 'Z')
    for o in meshes:
        if o.data.users > 1:
            o.data = o.data.copy()
        world = turn @ o.matrix_world
        o.parent = None
        o.data.transform(world)
        o.matrix_world = Matrix.Identity(4)
    for o in new:
        if o.type != 'MESH':
            bpy.data.objects.remove(o)
    return meshes


def prune(key, meshes):
    """Quita piezas sueltas que no van: cubierta, patas de cobre y letras flotando del relé."""
    if key != 'th':
        return meshes
    keep = []
    for o in meshes:
        if o.name.split('.')[0] in ('Object_13', 'Object_7'):
            bpy.data.objects.remove(o)
            continue
        bm = bmesh.new(); bm.from_mesh(o.data)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y < -9.25], context='VERTS')
        bm.to_mesh(o.data); bm.free()
        if len(o.data.vertices):
            keep.append(o)
    return keep


def decimate(o, tris):
    n = len(o.data.polygons)
    if n <= tris:
        return
    bpy.context.view_layer.objects.active = o
    mod = o.modifiers.new('d', 'DECIMATE'); mod.ratio = tris / n
    bpy.ops.object.modifier_apply(modifier=mod.name)


def split_lever(key, meshes):
    """Separa la palanca roja del frente (no la traba del riel, que queda abajo)."""
    lever = []
    if key not in ('mcb', 'rcd'):
        return meshes, lever
    mn, mx = bounds(meshes)
    out = []
    for o in meshes:
        m = o.data.materials[0]
        c = m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value
        if not (c[0] > 0.8 and c[1] < 0.2 and c[2] < 0.2):
            out.append(o); continue
        bpy.ops.object.select_all(action='DESELECT')
        o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.remove_doubles(threshold=1e-4); bpy.ops.mesh.separate(type='LOOSE'); bpy.ops.object.mode_set(mode='OBJECT')
        for p in list(bpy.context.selected_objects):
            a, b = bounds([p])
            mid = (a + b) / 2
            front = (mid.y - mn.y) / (mx.y - mn.y) < 0.45
            height = (mid.z - mn.z) / (mx.z - mn.z)
            (lever if front and 0.2 < height < 0.75 else out).append(p)
    return out, lever


def mirror_labels(objs):
    """Las etiquetas de estos modelos vienen espejadas: se invierte la U de sus UV."""
    for o in objs:
        m = o.data.materials[0] if o.data.materials else None
        if m is None or not any(n.type == 'TEX_IMAGE' and n.image for n in m.node_tree.nodes) or not o.data.uv_layers:
            continue
        uv = o.data.uv_layers.active.data
        mid = min(d.uv.x for d in uv) + max(d.uv.x for d in uv)
        for d in uv:
            d.uv.x = mid - d.uv.x


def material_keys(objs, part):
    """Materiales con nombre propio; la textura y el color se anotan para armarlos en Unity."""
    for o in objs:
        for slot in o.material_slots:
            m = slot.material
            if m is None or m.name.startswith('cnc_'):
                continue
            bsdf = m.node_tree.nodes.get('Principled BSDF')
            color = list(bsdf.inputs['Base Color'].default_value)[:3]
            tex = next((n.image for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image), None)
            # El nombre sale del aspecto (color + textura): los nombres originales se repiten entre materiales distintos.
            sign = f"{[round(v, 3) for v in color]}{tex.name.split('.')[0] if tex else ''}"
            name = f"cnc_{PARTS[part][0]}_{hashlib.md5(sign.encode('utf-8')).hexdigest()[:6]}"
            if name in bpy.data.materials:
                slot.material = bpy.data.materials[name]
                continue
            m.name = name
            info = {'color': color, 'texture': None, 'cutout': False}
            if tex is not None:
                info['texture'] = name + '.png'
                px = tex.pixels[:]
                info['cutout'] = min(px[3::4]) < 0.5
                if EXPORT:
                    os.makedirs(CNC, exist_ok=True)
                    tex.filepath_raw = os.path.join(CNC, name + '.png'); tex.file_format = 'PNG'; tex.save()
            materials_info[name] = info


def front_y(meshes, x, z):
    """Superficie del frente justo en (x, z)."""
    hits = []
    deps = bpy.context.evaluated_depsgraph_get()
    for dx, dz in ((0, 0),):   # solo bajo el tornillo: los bordes salientes de alrededor lo dejaban flotando
        ok, loc, *_ = bpy.context.scene.ray_cast(deps, Vector(((x + dx) * MM, -1, (z + dz) * MM)), Vector((0, 1, 0)))
        if ok:
            hits.append(loc.y / MM)
    return min(hits) if hits else 0


def build(part):
    key, rot, W, H, D, copies, tris = PARTS[part]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    global M
    M = init_materials()
    col = bpy.context.scene.collection
    model = Model(part, col)
    body, lever = [], []
    for i in range(copies):
        meshes = prune(key, load(key, rot))
        for o in meshes:
            decimate(o, max(300, int(tris * len(o.data.polygons) / sum(len(q.data.polygons) for q in meshes))))
        mn, mx = bounds(meshes)
        size, center = mx - mn, (mx + mn) / 2
        wc = W / copies
        fit = Matrix.Diagonal((wc * MM / size.x, D * MM / size.y, H * MM / size.z, 1)) @ Matrix.Translation(-center)
        shift = Matrix.Translation(((-W / 2 + wc * (i + 0.5)) * MM, 0, 0))
        for o in meshes:
            o.data.transform(shift @ fit)
        meshes, lv = split_lever(key, meshes)
        if key in ('mcb', 'rcd', 'spd'):
            mirror_labels(meshes + lv)
        material_keys(meshes + lv, part)
        body += meshes
        lever += lv
    bpy.context.view_layer.update()

    # Al separar piezas sueltas quedan restos sin caras: Unity avisa que no tienen normales.
    for group in (body, lever):
        for o in [o for o in group if not o.data.polygons]:
            group.remove(o)
            bpy.data.objects.remove(o)
    for j, o in enumerate(body):
        o.name = f"Body{j}"
        o.parent = model.root
    if lever:
        pivot = model.empty('Lever', 0, 0, 3.5)
        bpy.context.view_layer.update()
        for j, o in enumerate(lever):
            o.name = f"Toggle{j}"
            o.data.transform(Matrix.Translation((0, 0, -3.5 * MM)))
            o.parent = pivot

    t = TERMS.get(part, {})
    for label, (x, z) in t.get('T', {}).items():
        model.screw('T', label, x, front_y(body, x, z) - 0.2, z, r=min(2.8, W * 0.38), recess=False)
        bpy.context.view_layer.update()
    for label, (x, z) in t.get('B', {}).items():
        model.screw('B', label, x, front_y(body, x, z) - 0.2, z, r=min(2.8, W * 0.38), recess=False)
        bpy.context.view_layer.update()
    if 'accent' in t:
        x, z, w = t['accent']
        model.box('Accent', w, 0.6, t.get('accent_h', 2.2), x, front_y(body, x, z) - 0.2, z, M['accent'], bevel=0)
    for x, z, key in t.get('stripes', []):
        model.box(f"Stripe {key} {x}", PARTS[part][2] / PARTS[part][5] - 0.6, 0.6, 5, x, front_y(body, x, z) - 0.15, z, M[key], bevel=0)
    if 'display' in t:
        x, z = t['display']
        model.empty('Display', x, front_y(body, x, z) - 0.6, z)
    bpy.context.view_layer.update()
    return model


def render(part):
    H = PARTS[part][3]
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'TEXTURE'
    cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = H * 1.1 * MM
    co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
    co.location = (0, -1, 0); co.rotation_euler = (math.radians(90), 0, 0)
    sc.render.resolution_x = sc.render.resolution_y = 700
    sc.render.filepath = os.path.join(VIEWS, f'fit_{part}.png')
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(co)


ONLY = os.environ.get('CNC_ONLY')
for part in [p for p in PARTS if not ONLY or p in ONLY.split(',')]:
    model = build(part)
    if EXPORT:
        bpy.ops.object.select_all(action='DESELECT')
        for o in [model.root] + list(model.root.children_recursive):
            o.select_set(True)
        bpy.context.view_layer.objects.active = model.root
        bpy.ops.export_scene.fbx(
            filepath=os.path.join(ART, part + '.fbx'), use_selection=True, object_types={"EMPTY", "MESH"},
            apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
            axis_forward="-Z", axis_up="Y", use_mesh_modifiers=True, mesh_smooth_type="FACE",
            add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
    render(part)
    print('CNC', part, sum(len(o.data.polygons) for o in model.root.children_recursive if o.type == 'MESH'))

if EXPORT:
    with open(os.path.join(PROJ, 'AgentScripts', 'materials.txt'), 'w') as f:
        for n, i in materials_info.items():
            f.write(f"{n};{i['color'][0]};{i['color'][1]};{i['color'][2]};{i['texture'] or ''};{int(i['cutout'])}" + chr(10))
