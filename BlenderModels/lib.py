# Librería de modelado para las piezas del tablero (Blender 5.x, unidades en metros).
# Convenciones (las lee ComponentFactory en Unity):
#   - Raíz: Empty con el nombre de la pieza, en el origen. Ancho = X, alto = Z, frente hacia -Y.
#   - Bornes: objetos "Terminal_T_<label>" (arriba) y "Terminal_B_<label>" (abajo); su eje mira al frente.
#   - Partes móviles: "Lever" (palanca / START), "Cap" (pulsador, hongo), "Lens" (lente del piloto),
#     "Accent" (franja que Unity tiñe con el color de la definición).
import bpy
import math
from mathutils import Vector

MM = 0.001


def clear_collection(name):
    col = bpy.data.collections.get(name)
    if col:
        for o in list(col.all_objects):
            bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.collections.remove(col)
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def mat(name, rgb, metallic=0.0, rough=0.5, alpha=1.0, emission=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Alpha"].default_value = alpha
    if emission is not None:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = 0.0
    if alpha < 1.0:
        m.surface_render_method = "BLENDED"
    m.diffuse_color = (*rgb, alpha)
    return m


class Model:
    """Construye una pieza dentro de una colección, colgando todo de un Empty raíz."""

    def __init__(self, name, col):
        self.col = col
        self.root = bpy.data.objects.new(name, None)
        self.root.empty_display_size = 0.02
        col.objects.link(self.root)

    def _link(self, obj, parent):
        self.col.objects.link(obj)
        obj.parent = parent or self.root
        return obj

    def box(self, name, w, d, h, x=0, y=0, z=0, material=None, bevel=0.6, parent=None, rot=(0, 0, 0)):
        """Caja de w×d×h mm centrada en (x, y, z) mm, con bisel opcional (mm)."""
        mesh = bpy.data.meshes.new(name)
        hw, hd, hh = w * MM / 2, d * MM / 2, h * MM / 2
        v = [(-hw, -hd, -hh), (hw, -hd, -hh), (hw, hd, -hh), (-hw, hd, -hh),
             (-hw, -hd, hh), (hw, -hd, hh), (hw, hd, hh), (-hw, hd, hh)]
        f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        mesh.from_pydata(v, [], f)
        obj = bpy.data.objects.new(name, mesh)
        obj.location = (x * MM, y * MM, z * MM)
        obj.rotation_euler = [math.radians(a) for a in rot]
        if material:
            mesh.materials.append(material)
        self._link(obj, parent)
        if bevel > 0:
            b = obj.modifiers.new("Bevel", "BEVEL")
            b.width = bevel * MM
            b.segments = 2
            b.limit_method = "ANGLE"
        return obj

    def cyl(self, name, r, depth, x=0, y=0, z=0, material=None, axis="Y", verts=24, parent=None, r2=None, bevel=0.0):
        """Cilindro (o cono si r2) de radio r mm y largo depth mm, eje 'X'|'Y'|'Z'."""
        mesh = bpy.data.meshes.new(name)
        r1, rr2 = r * MM, (r if r2 is None else r2) * MM
        hd = depth * MM / 2
        v, f = [], []
        for i in range(verts):
            a = 2 * math.pi * i / verts
            v.append((r1 * math.cos(a), r1 * math.sin(a), -hd))
        for i in range(verts):
            a = 2 * math.pi * i / verts
            v.append((rr2 * math.cos(a), rr2 * math.sin(a), hd))
        for i in range(verts):
            j = (i + 1) % verts
            f.append((i, j, verts + j, verts + i))
        f.append(tuple(reversed(range(verts))))
        f.append(tuple(range(verts, 2 * verts)))
        mesh.from_pydata(v, [], f)
        obj = bpy.data.objects.new(name, mesh)
        obj.location = (x * MM, y * MM, z * MM)
        if axis == "Y":
            obj.rotation_euler = (math.radians(90), 0, 0)
        elif axis == "X":
            obj.rotation_euler = (0, math.radians(90), 0)
        if material:
            mesh.materials.append(material)
        self._link(obj, parent)
        for p in mesh.polygons:
            p.use_smooth = len(p.vertices) == 4
        if bevel > 0:
            b = obj.modifiers.new("Bevel", "BEVEL")
            b.width = bevel * MM
            b.segments = 2
            b.limit_method = "ANGLE"
        return obj

    def empty(self, name, x=0, y=0, z=0, parent=None):
        e = bpy.data.objects.new(name, None)
        e.empty_display_size = 0.005
        e.location = (x * MM, y * MM, z * MM)
        return self._link(e, parent)

    def screw(self, side, label, x, y, z, r=3.2, recess=True):
        """Tornillo de borne con ranura cruzada, mirando a -Y, con cavidad oscura detrás."""
        if recess:
            self.box(f"Recess_{side}_{label}", r * 2.6, 4, r * 2.6, x, y + 1.6, z, M["hole"], bevel=0.4)
        head = self.cyl(f"Terminal_{side}_{label}", r, 1.6, x, y - 0.2, z, M["screw"], verts=20, bevel=0.3)
        # Ranura en cruz (hija del tornillo para que gire con él). Coordenadas locales del cilindro: eje Z = -Y mundo.
        for i, rz in enumerate((0, 90)):
            s = bpy.data.objects.new(f"Slot{i}", bpy.data.meshes.new(f"Slot{i}"))
            hw, hd, hh = r * 1.5 * MM / 2, 0.5 * MM / 2, 0.5 * MM / 2
            v = [(-hw, -hd, -hh), (hw, -hd, -hh), (hw, hd, -hh), (-hw, hd, -hh),
                 (-hw, -hd, hh), (hw, -hd, hh), (hw, hd, hh), (-hw, hd, hh)]
            fc = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
            s.data.from_pydata(v, [], fc)
            s.data.materials.append(M["hole"])
            self.col.objects.link(s)
            s.parent = head
            s.location = (0, 0, -0.85 * MM)
            s.rotation_euler = (0, 0, math.radians(rz + 45))
        return head


def init_materials():
    return {
        "white": mat("Plastic White", (0.86, 0.87, 0.86), rough=0.45),
        "grey_light": mat("Plastic Light Grey", (0.72, 0.74, 0.75), rough=0.5),
        "grey": mat("Plastic Grey", (0.42, 0.45, 0.47), rough=0.5),
        "grey_teal": mat("Plastic Grey Teal", (0.33, 0.40, 0.41), rough=0.5),
        "dark": mat("Plastic Dark", (0.12, 0.12, 0.13), rough=0.55),
        "black": mat("Plastic Black", (0.04, 0.04, 0.045), rough=0.6),
        "blue_grey": mat("Plastic Blue Grey", (0.20, 0.27, 0.36), rough=0.45),
        "hole": mat("Hole Dark", (0.01, 0.01, 0.01), rough=0.9),
        "screw": mat("Screw Steel", (0.78, 0.78, 0.76), metallic=1.0, rough=0.3),
        "chrome": mat("Chrome", (0.9, 0.9, 0.9), metallic=1.0, rough=0.12),
        "copper": mat("Copper", (0.85, 0.47, 0.25), metallic=1.0, rough=0.3),
        "red": mat("Plastic Red", (0.75, 0.06, 0.05), rough=0.35),
        "green": mat("Plastic Green", (0.05, 0.5, 0.2), rough=0.35),
        "blue": mat("Plastic Blue", (0.08, 0.3, 0.8), rough=0.35),
        "orange": mat("Plastic Orange", (0.95, 0.45, 0.05), rough=0.35),
        "yellow": mat("Plastic Yellow", (0.95, 0.78, 0.05), rough=0.4),
        "accent": mat("Accent", (0.15, 0.35, 0.75), rough=0.4),
        "cardboard": mat("Cardboard", (0.62, 0.45, 0.26), rough=0.8),
        "abrasive": mat("Abrasive Disc", (0.18, 0.17, 0.16), rough=0.9),
        "water": mat("Water", (0.1, 0.4, 0.85), rough=0.1, alpha=0.75),
        "tape": mat("Packing Tape", (0.75, 0.62, 0.38), rough=0.3),
        "element": mat("Heater Element", (0.35, 0.33, 0.31), metallic=0.6, rough=0.45),
        "glass": mat("Glass", (0.85, 0.9, 0.92), rough=0.05, alpha=0.35),
        "lens_green": mat("Lens Green", (0.1, 0.55, 0.2), rough=0.15, alpha=0.85, emission=(0.2, 1.0, 0.35)),
        "lens_red": mat("Lens Red", (0.65, 0.05, 0.04), rough=0.15, alpha=0.85, emission=(1.0, 0.15, 0.1)),
        "motor_blue": mat("Motor Blue", (0.05, 0.2, 0.55), metallic=0.3, rough=0.35),
        "steel": mat("Steel", (0.55, 0.56, 0.58), metallic=1.0, rough=0.35),
        "label": mat("Label Silver", (0.7, 0.7, 0.68), metallic=0.5, rough=0.4),
    }


M = {}
