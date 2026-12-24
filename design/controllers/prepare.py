"""Turns a downloaded model into sources/<id>.glb: parts named by role, without textures or logos. Credits are in docs/CREDITS.md.

Run: blender -b --factory-startup --python prepare.py -- <id> <downloaded.glb> <output.glb>
In the output X is to the right, Z is up, and -Y is toward the viewer. Its size does not matter.
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import polish
import bpy
import numpy as np
from mathutils import Matrix, Vector


def read(turn=Matrix()):
    """All meshes as (name, points, triangles, corner normals)."""
    for o in [o for o in bpy.data.objects if o.type == "MESH"]:
        m = np.array(turn @ o.matrix_world); back = np.linalg.inv(m[:3, :3])
        o.data.calc_loop_triangles()
        points = np.array([v.co for v in o.data.vertices]) @ m[:3, :3].T + m[:3, 3]
        triangles = np.array([t.vertices for t in o.data.loop_triangles])
        yield o.name, points, triangles, np.array([[tuple(n) for n in t.split_normals] for t in o.data.loop_triangles]) @ back


def add(name, corners, normals):
    p, n = corners.reshape(-1, 3), normals.reshape(-1, 3)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(p.tolist(), [], np.arange(len(p)).reshape(-1, 3).tolist())
    mesh.normals_split_custom_set((n / np.linalg.norm(n, axis=1, keepdims=True)).tolist())
    bpy.context.scene.collection.objects.link(bpy.data.objects.new(name, mesh))


def by_role(role, turn=Matrix(), split=False):
    """Joins the triangles that have the same role. role gets an object's name and the bounds of an unconnected piece of it."""
    found = {}
    for name, points, triangles, normals in read(turn):
        number = pieces(points, triangles) if split else np.zeros(len(triangles), int)
        for n in np.unique(number):
            p = points[triangles[number == n]]
            to = role(name, p.reshape(-1, 3).min(0), p.reshape(-1, 3).max(0))
            if to: found.setdefault(to, []).append((p, normals[number == n]))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, parts in found.items(): add(name, *(np.concatenate(a) for a in zip(*parts)))


def pieces(points, triangles):
    """Numbers each triangle by the piece it is connected to. Points in the same place count as one."""
    _, same = np.unique(points.round(4), axis=0, return_inverse=True)
    corners = same.reshape(-1)[triangles]
    label = np.arange(corners.max() + 1)
    while True:
        lowest = label[corners].min(1); old = label.copy()
        for k in range(3): np.minimum.at(label, corners[:, k], lowest)
        if (label == old).all(): return label[corners[:, 0]]


def disc(name, middle, normal, radius, depth, round_=.1):
    """A plain round button, to cover the place of a logo. Its top is at the middle."""
    normal = Vector(normal).normalized()
    bpy.ops.mesh.primitive_cylinder_add(vertices=128, radius=radius, depth=depth)
    o = bpy.context.object; o.name = name
    edge = o.modifiers.new("Round", "BEVEL"); edge.width, edge.segments = radius * round_, 4
    o.matrix_world = Matrix.Translation(Vector(middle) - normal * depth / 2) @ normal.to_track_quat("Z", "Y").to_matrix().to_4x4()
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))


def dome(name, at, normal, radius, height, depth):
    """A round button with a curved top, from depth below the point to height above it."""
    side = [(radius, -depth), (radius, height * .35)]
    top = [(radius * math.cos(a) ** .55, height * (.35 + .65 * math.sin(a))) for a in np.linspace(0, math.pi / 2, 24)[1:-1]]
    n, rows = 128, side + top
    points = [(r * math.cos(i * math.tau / n), r * math.sin(i * math.tau / n), h) for r, h in rows for i in range(n)] + [(0, 0, height)]
    faces = [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for k in range(len(rows) - 1) for i in range(n)]
    faces += [((len(rows) - 1) * n + i, (len(rows) - 1) * n + (i + 1) % n, len(points) - 1) for i in range(n)]
    mesh = bpy.data.meshes.new(name); mesh.from_pydata(points, [], faces); mesh.shade_smooth()
    o = bpy.data.objects.new(name, mesh); bpy.context.scene.collection.objects.link(o)
    o.matrix_world = Matrix.Translation(at) @ normal.to_track_quat("Z", "Y").to_matrix().to_4x4()


def dualsense():
    logo = next(p for name, p, _, _ in read() if name == "Object_44")
    frame = "Object_5 Object_12 Object_7 Object_8 Object_18 Object_40 Object_42 Object_55 Object_63 Object_14".split()
    contacts = [f"Object_{n}" for n in (20, 22, 24, 26, 28, 30, 32, 34, 36, 38, 49)]

    def role(name, low, high):
        x, y, z = (low + high) / 2
        side = "Left" if x < 0 else "Right"
        if name in ("Object_44", "Object_61"): return None  # The logo and its rim.
        if name in frame: return "Frame"
        if name in contacts: return "Metal"
        if name in ("Object_46", "Object_47"): return "Glow"
        if name == "Object_16": return side + "Stick"
        if name == "Object_51": return "View" if x < 0 else "Menu"
        if name == "Object_59": return side + ("Bumper" if y < 0 else "Trigger")
        if name in ("Object_53", "Object_66", "Object_68", "Object_70", "Object_72"):
            return "Y" if z > 1 else "A" if z < .5 else "X" if x < 1.6 else "B"
        if name == "Object_10":
            if abs(x) > .9: return "Shell"
            if high[0] - low[0] > 1: return "Touchpad"
            return None if low[2] < 0 < high[2] else "Frame"
        return "DPad"  # Everything that is left is one of its arms.

    by_role(role, split=True)
    middle = (logo.min(0) + logo.max(0)) / 2
    normal = np.linalg.svd(logo - logo.mean(0), full_matrices=False)[2][2]
    normal = normal if normal[1] < 0 else -normal
    disc("Home", middle + normal * (((logo - middle) @ normal).max() + .015), normal, .185, .1)


def dualshock4():
    names = {"Button_Cross": "A", "Button_Circle": "B", "Button_Square": "X", "Button_Triangle": "Y", "Button_Share": "View", "Button_Options": "Menu",
             "Button_L1": "LeftBumper", "Button_R1": "RightBumper", "Trigger_L2": "LeftTrigger", "Trigger_R2": "RightTrigger", "Stick_L": "LeftStick",
             "Stick_R": "RightStick", "Button_PS": "Home", "Lightbar": "Glow", "Touchpad": "Touchpad", "Shell_Front": "Shell", "Shell_Back": "Shell"}
    by_role(lambda name, low, high: "DPad" if name.startswith("Dpad") else names.get(name, "Frame"), Matrix.Rotation(math.radians(90), 4, "X"))


def prism(outline, at, normal, front, depth):
    """A solid with this outline, from front above the point to depth below it."""
    n = len(outline)
    points = [(x, y, z) for z in (-depth, front) for x, y in outline]
    mesh = bpy.data.meshes.new("Cutter")
    mesh.from_pydata(points, [], [tuple(range(n))[::-1], tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)])
    o = bpy.data.objects.new("Cutter", mesh); bpy.context.scene.collection.objects.link(o)
    normal = Vector(normal).normalized()
    # The outline's second direction is up on the controller.
    up = (Vector((0, 0, 1)) - normal * normal.z).normalized() if abs(normal.z) < .9 else Vector((0, 1, 0))
    o.matrix_world = Matrix.Translation(at) @ Matrix((up.cross(normal), up, normal)).transposed().to_4x4()
    return o


def ring(radius, n=96): return [(radius * math.cos(i * math.tau / n), radius * math.sin(i * math.tau / n)) for i in range(n)]


def eyes(x, y, z, width, height):
    """Where PadShift's eyes go on a controller without a place for them. It lies below the surface, so it is never seen."""
    mesh = bpy.data.meshes.new("Eyes")
    mesh.from_pydata([(x + a * width / 2, y, z + b * height / 2) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [], [(0, 1, 2, 3)])
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("Eyes", mesh))


def cross(half, arm, corner=.8):
    """The outline of a D-pad in one piece, with rounded ends."""
    out, bend = [], [(math.cos(a), math.sin(a)) for a in np.linspace(0, math.pi / 2, 6)]
    for q in range(4):
        c, s = round(math.cos(q * math.pi / 2)), round(math.sin(q * math.pi / 2))
        quarter = [(half - corner + corner * a, -arm + corner - corner * b) for a, b in bend[::-1]] + [(half - corner + corner * a, arm - corner + corner * b) for a, b in bend] + [(arm, arm)]
        out += [(x * c - y * s, x * s + y * c) for x, y in quarter]
    return out


class Scan:
    """One closed surface. Parts are cut out of it, and leave a hole in the shell."""

    def __init__(self, turn=Matrix(), keep=1, solver="MANIFOLD"):
        """keep is the share of the triangles to keep. A surface with small holes needs the slower EXACT solver."""
        self.solver = solver
        self.wells = []
        points, triangles, count = [], [], 0
        for _, p, t, _ in read(turn): points.append(p); triangles.append(t + count); count += len(p)
        points, triangles = np.concatenate(points), np.concatenate(triangles)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mesh = bpy.data.meshes.new("Shell"); mesh.from_pydata(points.tolist(), [], triangles.tolist())
        self.shell = bpy.data.objects.new("Shell", mesh); bpy.context.scene.collection.objects.link(self.shell)
        self.apply(self.shell, "WELD", merge_threshold=1e-3)
        if keep < 1: self.apply(self.shell, "DECIMATE", ratio=keep)
        self.shell.data.shade_smooth()

    def apply(self, o, kind, **settings):
        m = o.modifiers.new(kind, kind)
        for k, v in settings.items(): setattr(m, k, v)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.modifier_apply(modifier=m.name)

    def surface(self, x, z, inner, outer):
        """The middle and direction of the front around a point, measured on a ring."""
        p = np.array([v.co for v in self.shell.data.vertices]); n = np.array([v.normal for v in self.shell.data.vertices])
        r = np.hypot(p[:, 0] - x, p[:, 2] - z); near = (r > inner) & (r < outer) & (n[:, 1] < -.6)
        (a, b, c), *_ = np.linalg.lstsq(np.column_stack([p[near, 0] - x, p[near, 2] - z, np.ones(near.sum())]), p[near, 1], rcond=None)
        return Vector((x, c, z)), Vector((a, -1, b)).normalized()

    def cut(self, name, *cutters):
        part = self.shell.copy(); part.data = self.shell.data.copy(); part.name = name; bpy.context.scene.collection.objects.link(part)
        first, *rest = cutters
        for c in rest: self.apply(first, "BOOLEAN", operation="UNION", object=c, solver=self.solver)
        self.apply(part, "BOOLEAN", operation="INTERSECT", object=first, solver=self.solver)
        self.apply(self.shell, "BOOLEAN", operation="DIFFERENCE", object=first, solver=self.solver)
        for c in cutters: bpy.data.objects.remove(c)
        assert len(part.data.polygons) > 50, f"{name} is empty"

    def smooth(self, *places, iterations=400):
        """Irons out raised names and stickers. A place says which points are in it."""
        p = np.array([v.co for v in self.shell.data.vertices]).T
        group = self.shell.vertex_groups.new(name="Smooth")
        for place in places: group.add(np.where(place(*p))[0].tolist(), 1, "REPLACE")
        self.apply(self.shell, "SMOOTH", factor=.5, iterations=iterations, vertex_group="Smooth")
        self.shell.vertex_groups.clear()

    def button(self, name, x, z, radius, depth=2, height=None):
        """A scan is too rough for something this small and shiny, so a smooth button of the same size and height takes its place."""
        at, normal = self.surface(x, z, radius + .3, radius + 1.8)
        self.cut(name, prism(ring(radius), at, normal, 6, depth))
        part = bpy.data.objects[name]
        height = height or np.percentile([(v.co - at) @ normal for v in part.data.vertices], 98)
        bpy.data.objects.remove(part)
        dome(name, at, normal, radius - .12, height, depth)

    def stick(self, name, x, z, cap, shaft, under, base):
        """under is the depth between the cap and the shell, and base the depth where the shaft ends."""
        toward = (0, -1, 0)
        self.cut(name, prism(ring(cap), (x, under, z), toward, 30, 0), prism(ring(shaft), (x, base, z), toward, base - under + 1, 0))

    # Profiles contain (radius, depth along Y) pairs in the scan frame.
    def socket(self, name, x, z, radius, base, rim, profile):
        """Cut past the fused cap and well. Blend the new circular lip into the shell."""
        self.cut(name, prism(ring(radius), (x, base, z), (0, -1, 0), 30, 0))
        bpy.data.objects.remove(bpy.data.objects[name])

        def lip(a, y, b):
            d = np.hypot(a-x, b-z) - radius
            slope = .45 if rim < -30 else .26
            return rim + slope*d, ((6-d)/4) * (y < base-.1)

        polish.blend_face(self.shell.data, lip)
        self.wells.append((x, z, radius, rim))
        polish.turned(name, x, z, profile)

    def pad(self, outline, at, normal, height, depth, drop):
        self.cut("DPad", prism(outline, at, normal, 6, depth))
        bpy.data.objects.remove(bpy.data.objects["DPad"])
        o = prism([(x*.989, z*.989) for x, z in outline], at, normal, height, depth)
        o.name = "DPad"
        self.apply(o, "BEVEL", width=.64, segments=8, use_clamp_overlap=False, angle_limit=math.radians(40))
        polish.dish(o.data, drop)

    # Capture the normals before cutting. The extra 6 mm covers the front seam.
    def fair(self, low, high, steps, spread):
        polish.relax(self.shell.data, low, high, steps)
        self.shoulders = polish.ShoulderNormals(self.shell.data, low-6, spread)

    def top(self, name, outline, low):
        """A part of the top edge, seen from above."""
        self.cut(name, prism([(x, y) for x, y in outline], (0, 0, low), (0, 0, 1), 60, 0))

    def finish(self):
        for x, z, radius, rim in self.wells:
            def around(a, y, b):
                d = np.hypot(a-x, b-z) - radius
                return (d > 1) & (d < 6.2) & (y < rim+7)
            self.smooth(around, iterations=12)
        for o in bpy.context.scene.objects:
            if o.type != "MESH" or o.name in ("Home", "Eyes"): continue
            bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action="DESELECT"); o.select_set(True)
            bpy.ops.object.shade_smooth_by_angle(angle=math.radians(50))
            if o == self.shell or "Bumper" in o.name or "Trigger" in o.name:
                self.shoulders.apply(o.data, o != self.shell)
        for x, z, radius, rim in self.wells:
            # The fixed bowl closes the recess under the moving cap.
            bowl = [(-.12, .4), (-.04, .12), (.12, .05), (.28, .09), (.45, .26),
                    (.63, .78), (.86, 1.22), (1.2, 1.46), (1.6, 1.5), (2.4, 1.23), (4.6, -.15)]
            insert = polish.turned("Well", x, z, [(radius-d, rim+h) for d, h in bowl])
            polish.join(self.shell, insert)


def xbox():
    s = Scan()
    s.fair(72, 78, 7, 4.5)
    for name, x, z in (("A", 40, 45.2), ("B", 50.6, 55.4), ("X", 29.7, 55.5), ("Y", 40.2, 66)): s.button(name, x, z, 5.25)
    s.button("View", -10.3, 55.7, 3.35); s.button("Menu", 11.9, 55.6, 3.35)
    s.stick("LeftStick", -38.1, 55.9, 9, 5.2, -49, -45.5); s.stick("RightStick", 21, 32.5, 9, 5.2, -49, -45.5)
    at, normal = s.surface(-19.2, 30.8, 13, 16)
    s.pad(cross(11.4, 3.8), at, normal, 2.2, 3.5, 1.32)
    trigger = [(33.3, -26), (54.4, -29.8), (54, -15), (50, -8.5), (44, -5), (38.5, -4.7), (36, -8)]
    bumper = [(24, -27.5), (24, -42.2), (30, -42.2), (38, -41.6), (45, -40.4), (50.6, -38.4), (54.6, -34.5), (56.4, -30), (54.4, -29.9), (33.3, -26.2)]
    for side, k in (("Left", -1), ("Right", 1)):
        for name, outline, low in (("Trigger", trigger, 68), ("Bumper", bumper, 72.5)):
            s.top(side + name, [(k * x + .8, y) for x, y in outline][::k], low)
    at, normal = s.surface(.6, 71.5, 6.5, 8)
    disc("Home", at + normal * .5, normal, 6.1, 3)
    s.finish()


def xbox360():
    s = Scan(Matrix.Rotation(math.radians(90), 4, "X") @ Matrix.Translation((6.1, 439.4, 0)), keep=.15)
    s.smooth(lambda x, y, z: (np.abs(x) < 3.5) & (z > -15) & (z < 14) & (y < -30),  # Stickers.
             lambda x, y, z: (np.hypot(x, z - 23.7) > 8) & (np.hypot(x, z - 23.7) < 13) & (np.abs(z - 23.7) > 5.5) & (np.abs(x) > 4.5) & (y < -36),  # Lights.
             lambda x, y, z: (np.abs(np.abs(x) - 17.5) < 6) & (z > 26.6) & (z < 33) & (y < -36),  # Back and Start.
             *(lambda x, y, z, a=a, b=b: (np.hypot(x - a, z - b) < 8.5) & (y < -34) for a, b in ((41.8, 13.2), (53.8, 24.5), (30.8, 24.5), (42, 35.5))),
             lambda x, y, z: (np.abs(x) < 9) & (y > -35.5) & (y < -30.5) & (z > 38))  # Microsoft.
    polish.battery_seam(s.shell.data)
    s.fair(39, 43, 12, 3)
    for name, x, z in (("A", 41.8, 13.2), ("B", 53.8, 24.5), ("X", 30.8, 24.5), ("Y", 42, 35.5)): s.button(name, x, z, 5.5)
    polish.blend_face(s.shell.data, polish.guide)
    s.button("View", -15.3, 23.6, 3.8, height=1.6); s.button("Menu", 15.5, 23.4, 3.8, height=1.6)
    s.button("Home", 0, 23.7, 7.6, height=2.22)
    for side, x, z, offset in (("Left", -42.8, 25, 0), ("Right", 19.9, -.2, .4)):
        profile = [(5, -44), (5, -46.8), (5.3, -47.3), (7.7, -48.4), (8.5, -48.95), (9, -49.45),
                   (9.3, -50), (9.3, -50.5), (9.1, -51.3), (8.7, -51.9), (8, -52.25),
                   (7.3, -52.35), (6.6, -52.28), (5.7, -52), (4.5, -51.55), (3, -51.2), (1, -51)]
        s.socket(side+"Stick", x, z, 9.45, -39.7+offset, -44.25+offset, [(r, y+offset) for r, y in profile])
    at, normal = s.surface(-22.3, -.6, 12.4, 14.5)
    s.cut("DPad", prism(ring(11.8), at, normal, 6, 3))
    trigger = [(35.1, -2.4), (35.1, -23.8), (44.1, -23.8), (44.1, -2.4)]
    bumper = [(29.4, -26.5), (29.4, -37.3), (40, -36.8), (50, -36), (54, -34.6), (56.4, -31.5), (56.4, -28.5), (54.6, -26.5)]
    for side, k in (("Left", -1), ("Right", 1)):
        for name, outline, low in (("Trigger", trigger, 43), ("Bumper", bumper, 42.5)):
            s.top(side + name, [(k * x + .4, y) for x, y in outline][::k], low)
    s.finish()


def switch_pro():
    s = Scan(Matrix.Scale(76, 4), keep=.5, solver="EXACT")
    s.fair(37, 43, 8, 1.1)
    for name, x, z in (("A", 38.3, 11.9), ("B", 50.8, 22), ("X", 26.7, 21.5), ("Y", 38.3, 31.6)): s.button(name, x, z, 6.1)
    s.button("View", -18.8, 32.8, 3.1, height=.73); s.button("Menu", 18.7, 32.5, 3.1, height=.73)
    for side, x, z, radius in (("Left", -41.2, 22.14, 8.85), ("Right", 19, 1.55, 8.56)):
        profile = [(5, -20), (5, -23.4), (5.4, -23.8), (8, -24), (8.6, -24.3), (8.85, -25),
                   (8.85, -25.9), (8.6, -26.7), (8.1, -27.3), (7.4, -27.75), (6.7, -27.92),
                   (6.1, -27.8), (5.7, -27.5), (5.5, -27), (5.25, -26.84), (5, -27.1),
                   (4.6, -27.33), (3.4, -27.6), (2, -27.8), (1, -27.85)]
        s.socket(side+"Stick", x, z, 9.1, -18.9, -23.45, [(r*radius/8.85, y) for r, y in profile])
    at, normal = s.surface(-20.4, 1.6, 12, 14)
    s.pad([(x * .92, y) for x, y in cross(10.9, 3.6)], at, normal, 1.64, 2.5, .6)
    trigger = [(30, 3.6), (40, 2), (54, .2), (54, 12), (51, 19), (46, 23), (41, 24.4), (36.5, 23.2), (33.5, 18)]
    bumper = [(23, -11.8), (40, -10.4), (55, -10.2), (58, -9), (58.3, -1.8), (50, -.4), (40, 1.8), (29, 3.4), (27, 1.5), (24.5, -6)]
    for side, k in (("Left", -1), ("Right", 1)):
        for name, outline, low in (("Trigger", trigger, 38), ("Bumper", bumper, 43)):
            s.top(side + name, [(k * x - .3, y) for x, y in outline][::k], low)
    at, normal = s.surface(11.8, 21.5, 0, 4)  # The scan does not show this button.
    disc("Home", at + normal * .4, normal, 4.2, 2)
    polish.blend_face(s.shell.data, polish.cross_seat)
    polish.blend_face(s.shell.data, polish.switch_face)
    eyes(0, s.surface(0, 32, 0, 5)[0].y + 2, 32, 23, 11)
    s.finish()
    capture = polish.turned("Capture", -11.9, 21.5, [(3, -20), (3, -21), (2.94, -21.15),
                             (2.8, -21.22), (2.6, -21.24), (2.15, -21.24), (2, -21.2), (1.85, -21.08), (1.6, -21.06)], 5)
    polish.join(s.shell, capture)


def joy_cons():
    """The two halves of a Switch console, joined by a plain middle. In millimetres."""
    names = {n: "Frame" for n in (3, 4, 10, 11, 12, 13, 14, 53, 54, 60, 73)} | {n: "Shell" for n in (5, 6)} | {n: "Stick" for n in (52, 55, 56, 57, 58, 59)}
    names |= {n: "DPad" for n in (64, 65, 66, 67)} | {1: "Trigger", 2: "Trigger", 15: "Bumper", 16: "Bumper", 61: "View", 62: "Menu", 68: "A", 76: "B", 75: "X", 74: "Y"}

    def role(name, low, high):
        to = names.get(int(name.split("_")[1])) if name.startswith("Object_") else None
        return ("Left" if low[0] < 0 else "Right") + to if to in ("Stick", "Trigger", "Bumper", "Shell") else to

    by_role(role, Matrix.Scale(1000, 4) @ Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Translation((-.1215, 0, .2015)))
    for o in bpy.context.scene.objects:
        p = np.array([v.co for v in o.data.vertices])
        p[:, 0] -= np.sign(p[:, 0]) * 64
        o.data.vertices.foreach_set("co", p.astype(np.float32).ravel()); o.data.update()
        if o.name.endswith("Shell"):
            o.name = o.name.replace("Shell", "Half")
            polish.joy_edge(o)
        elif "Bumper" in o.name or "Trigger" in o.name:
            polish.joy_edge(o, shoulder=True)
    capture = polish.joy_buttons()
    polish.join(bpy.data.objects["Frame"], capture)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 5.4, -1)); o = bpy.context.object; o.name = "Middle"
    o.scale = (45, 9, 95); bpy.ops.object.transform_apply(scale=True)
    edge = o.modifiers.new("Round", "BEVEL"); edge.width, edge.segments = 2.5, 6
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    eyes(0, 3, 6, 32, 19)


if __name__ == "__main__":
    id, raw, output = sys.argv[sys.argv.index("--") + 1:]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=raw)
    {"dualsense": dualsense, "dualshock_4": dualshock4, "xbox": xbox, "xbox_360": xbox360, "switch_pro": switch_pro, "joy_cons": joy_cons}[id]()
    for o in bpy.context.scene.objects: print("PART", o.name, len(o.data.polygons), [round(v, 2) for v in o.dimensions])
    bpy.ops.export_scene.gltf(filepath=output, export_materials="NONE", export_apply=True, export_texcoords=False)
