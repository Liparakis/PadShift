"""Places a real 3D model of a controller on PadShift's sheet, in PadShift's own colors. Its parts are named by role, see prepare.py."""
import math, os
import bpy
import numpy as np
from mathutils import Matrix

FOLDER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "sources")
# Width on the sheet, how low the grips reach on the tilted sheet, and whether the buttons are dark in both themes.
SOURCES = {"dualsense": (500, 352, False), "dualshock_4": (500, 352, False), "xbox": (500, 352, True),
           "xbox_360": (500, 352, False),
           "switch_pro": (500, 352, True), "joy_cons": (330, 352, True)}
CONTROLS = ["A", "B", "X", "Y", "View", "Menu", "LeftStick", "RightStick", "DPad"]
# Gray, roughness and glow, dark and light. Shoulders are light in the light theme, so that their labels can be read.
LOOKS = {"Shell": ((.035, .42, 0), (.78, .42, 0)), "Touchpad": ((.028, .55, 0), (.78, .55, 0)), "Frame": ((.014, .45, 0), (.028, .45, 0)),
         "Glow": ((.8, .4, 1.6), (.8, .4, .9)), "Metal": ((.3, .35, 0), (.3, .35, 0)), "Home": ((.03, .3, 0), (.05, .3, 0)),
         "Stick": ((.035, .5, 0), (.05, .5, 0)), "Shoulder": ((.03, .35, 0), (.55, .35, 0)), "Button": ((.035, .22, 0), (.7, .22, 0))}


def look(name):
    if "Stick" in name: return "Stick"
    if "Bumper" in name or "Trigger" in name: return "Shoulder"
    if name == "Middle": return "Frame"
    if "Half" in name or name == "Eyes": return "Shell"
    return "Button" if name in CONTROLS else name


def tilted(points, tilt):
    """Where points are on the sheet, as the tilted camera sees them."""
    x, up, z = points.T
    return np.stack([x, 385 + (-up - 398) * math.cos(tilt) + z * math.sin(tilt)], -1)


def points_of(o):
    p = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get("co", p)
    return p.reshape(-1, 3)


def load(id, dark, tilt, mat):
    """The objects of each layer, and a box around each control and the touchpad."""
    width, bottom, has_dark_buttons = SOURCES[id]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(FOLDER, id + ".glb"))
    parts = {o.name: o for o in set(bpy.data.objects) - before if o.type == "MESH"}
    for o in parts.values():
        o.data.transform(o.matrix_world); o.parent = None; o.matrix_world = Matrix()
    every = np.concatenate([points_of(o) for o in parts.values()])
    k = width / np.ptp(every[:, 0])
    # The model stands upright and faces -Y. The sheet lies flat and faces up.
    place = Matrix(((k, 0, 0, 310), (0, 0, k, 0), (0, -k, 0, 0), (0, 0, 0, 1)))
    for o in parts.values(): o.data.transform(place)
    low = max(tilted(points_of(o), tilt)[:, 1].max() for o in parts.values())
    lift = Matrix.Translation((0, (low - bottom) / math.cos(tilt), 0))
    objects, boxes = {n: [] for n in ("triggers", "bumpers", "body", "parts")}, {}
    for name, o in parts.items():
        o.data.transform(lift)
        for a, v in zip(("gray", "rough", "glow"), LOOKS[look(name)][not (dark or has_dark_buttons and look(name) == "Button")]):
            o.data.attributes.new(a, "FLOAT", "POINT").data.foreach_set("value", np.full(len(o.data.vertices), v, np.float32))
        o.data.materials.clear(); o.data.materials.append(mat)
        layer = "triggers" if "Trigger" in name else "bumpers" if "Bumper" in name else "parts" if name in CONTROLS else "body"
        objects[layer].append(o)
        if name in CONTROLS: boxes[name] = box(o, tilt)
    # PadShift's eyes sit on the touchpad, on the middle button, or on a place of their own.
    x, y, w, h = box(parts.get("Eyes") or parts.get("Touchpad") or parts["Home"], tilt)
    boxes["Face"] = [x, y, w * .85, h * .7] if "Touchpad" in parts else [x, y, w, h]
    return objects, boxes


def box(o, tilt):
    """Around all of a part, also what cannot be seen. pack.py cuts it down to what the render shows."""
    flat = tilted(points_of(o), tilt); low, high = flat.min(0), flat.max(0)
    return [float(v) for v in (*(low + high) / 2, *high - low)]
