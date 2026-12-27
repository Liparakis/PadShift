"""Renders PadShift's controllers. Run: blender -b --factory-startup --python render.py -- <full path of out folder> <id ...>

Each controller becomes four images per theme: triggers, bumpers, body, and parts (buttons and sticks).
The app stacks them, so every part can still move. The view is tilted to show the shoulder buttons. Brand marks are left out on purpose.
"""
import json, math, os, sys
import bpy
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from imported import SOURCES, load

args = sys.argv[sys.argv.index("--") + 1:]
OUT, IDS = args[0], args[1:] or list(SOURCES)
TILT = math.radians(float(os.environ.get("PAD_TILT", 30)))  # How far the top edge leans toward the viewer.
WIDTH, HEIGHT, HEADROOM = 620, 400, 8  # The app's sheet.
DENSITY = int(os.environ.get("PAD_DENSITY", 2))  # Pixels per unit. The lit pictures are shown larger, so they take 3.
TONES = os.environ.get("PAD_TONES", "dark light").split()  # Or "lit": nearly black, with a thin bright edge.
LAYERS = ["triggers", "bumpers", "body", "parts"]
WANTED = os.environ.get("PAD_LAYERS", " ".join(LAYERS)).split()  # To render only what changed.


def setup():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "HIP"; prefs.refresh_devices()
    for d in prefs.devices: d.use = d.type == "HIP"
    scene.cycles.device = "GPU"
    scene.cycles.samples, scene.cycles.use_denoising, scene.cycles.max_bounces = 96, True, 5
    scene.render.resolution_x, scene.render.resolution_y = WIDTH * DENSITY, (HEIGHT + HEADROOM) * DENSITY
    scene.render.film_transparent = True
    scene.render.image_settings.file_format, scene.render.image_settings.color_mode = "PNG", "RGBA"
    scene.view_settings.view_transform = "Standard"
    cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    cam.data.type, cam.data.ortho_scale, cam.data.clip_end = "ORTHO", WIDTH, 3000
    middle = 398 - 189 / math.cos(TILT)  # Puts the grips near the bottom of the sheet.
    cam.location = (WIDTH / 2, -middle + 900 * math.sin(TILT), 900 * math.cos(TILT))
    cam.rotation_euler = (-TILT, 0, 0)
    scene.collection.objects.link(cam); scene.camera = cam
    scene.world = bpy.data.worlds.new("World"); scene.world.use_nodes = True
    return scene


def light(scene, name, place, size, power):
    data = bpy.data.lights.new(name, "AREA")
    data.shape, data.size, data.size_y, data.energy = "RECTANGLE", *size, power
    o = bpy.data.objects.new(name, data); o.location = place
    from mathutils import Vector
    o.rotation_euler = (Vector((WIDTH / 2, -210, 0)) - o.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(o)


def light_up(scene, tone):
    is_dark = tone == "dark"
    for o in [o for o in scene.objects if o.type == "LIGHT"]: bpy.data.objects.remove(o)
    bg = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    if tone == "lit":
        light(scene, "Top", (310, 430, 330), (640, 70), 4e6)
        light(scene, "Left", (-160, 140, 420), (60, 260), 9e5)
        light(scene, "Right", (780, 140, 420), (60, 260), 9e5)
        bg.inputs[0].default_value, bg.inputs[1].default_value = (1, 1, 1, 1), .03
        return
    k = 1e6 * (.95 if is_dark else .43)
    light(scene, "Top", (310, 420, 330), (700, 130), (10 if is_dark else 7.5) * k)
    light(scene, "Left", (-460, -120, 150), (110, 460), (5 if is_dark else 2.6) * k)
    light(scene, "Right", (1080, -120, 150), (110, 460), (5 if is_dark else 2.6) * k)
    light(scene, "Front", (310, -500, 900), (700, 300), (.5 if is_dark else 2.6) * k)
    bg.inputs[0].default_value, bg.inputs[1].default_value = (1, 1, 1, 1), .035 if is_dark else .16


def edge(m):
    """Darkens the plastic, and lets what turns away from the viewer glow, so every controller gets the same thin bright edge."""
    t = m.node_tree; b = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
    def join(operation, x, y):
        n = t.nodes.new("ShaderNodeMath"); n.operation = operation
        for value, socket in zip((x, y), n.inputs):
            if isinstance(value, float): socket.default_value = value
            else: t.links.new(value, socket)
        return n.outputs[0]
    def source(name): return next(l.from_socket for l in t.links if l.to_socket == b.inputs[name])
    away = t.nodes.new("ShaderNodeLayerWeight"); away.inputs["Blend"].default_value = .5
    thin = t.nodes.new("ShaderNodeMapRange"); thin.interpolation_type = "SMOOTHSTEP"
    t.links.new(away.outputs["Facing"], thin.inputs[0]); thin.inputs[1].default_value = .84
    t.links.new(join("ADD", source("Emission Strength"), join("MULTIPLY", thin.outputs[0], 1.5)), b.inputs["Emission Strength"])
    t.links.new(join("MULTIPLY", source("Base Color"), .45), b.inputs["Base Color"])
    return m


def material():
    m = bpy.data.materials.new("Plastic"); m.use_nodes = True
    t = m.node_tree; b = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
    def attr(name):
        n = t.nodes.new("ShaderNodeAttribute"); n.attribute_name = name; return n.outputs["Fac"]
    t.links.new(attr("gray"), b.inputs["Base Color"]); t.links.new(attr("rough"), b.inputs["Roughness"])
    b.inputs["Emission Color"].default_value = (1, 1, 1, 1); t.links.new(attr("glow"), b.inputs["Emission Strength"])
    grain = t.nodes.new("ShaderNodeTexNoise"); grain.inputs["Scale"].default_value = .9
    place = t.nodes.new("ShaderNodeTexCoord"); t.links.new(place.outputs["Object"], grain.inputs["Vector"])
    bump = t.nodes.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = .10; bump.inputs["Distance"].default_value = .5
    t.links.new(grain.outputs[0], bump.inputs["Height"]); t.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    return m


def shoot(scene, objects, name, path):
    for other, pieces in objects.items():
        for o in pieces:
            # Hidden pieces still cast their shadow on the body, so the buttons sit in it.
            # The body cuts off what it covers of the parts. The rest is stacked by the app.
            o.hide_render = other != name and (name, other) not in (("body", "parts"), ("parts", "body"))
            o.visible_camera = other == name or name == "parts"
            o.is_holdout = name == "parts" and other == "body"
            # The app draws the body over the shoulder buttons, so it gets a hole there.
            if name == "body" and other in ("bumpers", "triggers"): o.hide_render, o.visible_camera, o.is_holdout = False, True, True
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


for id in IDS:
    for tone in TONES:
        scene = setup(); light_up(scene, tone)
        objects, boxes = load(id, tone != "light", TILT, edge(material()) if tone == "lit" else material())
        for n in WANTED: shoot(scene, objects, n, os.path.join(OUT, f"{id}-{tone}-{n}.png"))
        json.dump(boxes, open(os.path.join(OUT, f"{id}.json"), "w"))
        print("DONE", id, tone, flush=True)
