"""Packs the renders for the app and prints the table for ControllerArt.cs. Run: python pack.py <render folder> <app folder> <id ...>
With PAD_TONES=lit it packs only those pictures, in any size, and takes the boxes from ControllerArt.cs, since the shapes are the same."""
import json, os, sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ORDER = ["A", "B", "X", "Y", "LeftBumper", "RightBumper", "LeftTrigger", "RightTrigger", "View", "Menu", "LeftStick", "RightStick", "DPad"]
HEADROOM = 8
IDS = sys.argv[3:] or ("dualsense", "dualshock_4", "xbox", "xbox_360", "switch_pro", "joy_cons")


def shoulders(layers, boxes):
    """Finds the part of each shoulder button that nothing in front of it covers."""
    solid = {n: np.array(image)[..., 3] > 128 for n, image in layers.items()}
    for layer, name, front in (("bumpers", "Bumper", solid["body"]), ("triggers", "Trigger", solid["body"] | solid["bumpers"])):
        shown = solid[layer] & ~front
        for side, half in (("Left", np.s_[:, :620]), ("Right", np.s_[:, 620:])):
            rows, columns = np.where(shown[half])
            middle = int(columns.mean())
            near = rows[np.abs(columns - middle) < 3]
            boxes[side + name] = [(middle + (620 if side == "Right" else 0)) / 2, (near.min() + near.max()) / 4 - HEADROOM, np.ptp(columns) * .4, np.ptp(near) / 2]


def settle(parts, boxes):
    """Puts each box around what the render shows. The parts can be told apart because nothing touches."""
    solid = Image.fromarray((np.array(parts)[..., 3] > 128).astype(np.uint8))
    x, y, w, h = boxes["DPad"]
    seeds = {"DPad": [(x + a * w / 4, y + b * h / 4) for a, b in ((0, -1), (0, 1), (-1, 0), (1, 0))]}
    for name in ORDER:
        if "Bumper" in name or "Trigger" in name: continue
        found = solid.copy()
        for x, y in seeds.get(name, [boxes[name][:2]]):
            at = (round(x * 2), round((y + HEADROOM) * 2))
            assert found.getpixel(at), f"{name} is not at {at}"
            ImageDraw.floodfill(found, at, 2)
        rows, columns = np.where(np.array(found) == 2)
        left, right, top, bottom = columns.min() / 2, (columns.max() + 1) / 2, rows.min() / 2 - HEADROOM, (rows.max() + 1) / 2 - HEADROOM
        # Behind the cap of a stick its shaft can be seen. The cap is what counts.
        y = bottom - (right - left) / 2 * .82 if "Stick" in name else (top + bottom) / 2
        boxes[name] = [(left + right) / 2, y, right - left + 3, 2 * max(bottom - y, y - top) + 3]


def split(layers, boxes):
    """Buttons that PadShift does not use never move, so they become part of the body."""
    fixed = np.array(layers["parts"]); moving = np.zeros(fixed.shape[:2], bool)
    k = fixed.shape[1] / 620
    for name in ORDER:
        x, y, w, h = boxes[name]
        box = [round(v * k) for v in (y - h / 2 + HEADROOM, y + h / 2 + HEADROOM, x - w / 2, x + w / 2)]
        if "Bumper" not in name and "Trigger" not in name: moving[max(box[0], 0):box[1], box[2]:box[3]] = True
    rest = fixed.copy(); rest[~moving] = 0; fixed[moving] = 0
    layers["body"].alpha_composite(Image.fromarray(fixed)); layers["parts"] = Image.fromarray(rest)


def lit(image, light):
    pixels = np.array(image).astype(float)
    pixels[..., :3] += (255 - pixels[..., :3]) * light[..., None]
    return Image.fromarray(pixels.round().astype(np.uint8))


LIGHT_BARS = ("dualsense", "dualshock_4")


def light_bar(layers):
    """Takes the light out of the body, with a soft glow around it. PadShift draws it in the user's color."""
    body = np.array(layers["body"]).astype(float)
    bright = np.clip((body[..., :3].min(-1) - 90) / 130, 0, 1) * (body[..., 3] / 255)
    # Only the light itself, not what shines beside it.
    near = Image.fromarray(((bright > .98) * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(9))
    bright *= np.array(near) > 0
    body[..., :3] *= (1 - bright)[..., None]; layers["body"] = Image.fromarray(body.round().astype(np.uint8))
    mask = Image.fromarray((bright * 255).astype(np.uint8))
    halo = np.array(mask.filter(ImageFilter.GaussianBlur(16)), float) / 255 * .8 * (body[..., 3] / 255)
    alpha = np.maximum(bright, halo); alpha[alpha < .012] = 0
    return Image.fromarray(np.dstack([np.full((*alpha.shape, 3), 255, np.uint8), (alpha * 255).astype(np.uint8)]))


def soft(alpha, radius):
    return np.array(Image.fromarray((np.clip(alpha, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius)), float) / 255


def rim(alpha, width, reach=1.0):
    """The light on the edge of a shape: bright where it faces the lamp above it, and nearly gone below."""
    solid = alpha / 255
    near = soft(solid, width)
    # An edge drawn from a smoother shape, or every step of the picture would show in it.
    down, right = np.gradient(soft(solid, width * 3))
    length = np.hypot(down, right) + 1e-6
    facing = np.clip((down * .92 + right * .12) / length, -1, 1)
    line = np.clip((1 - near) * 2.6, 0, 1) ** 1.4 * solid
    return line * (.3 + .7 * np.clip(facing * 1.15 + .1, 0, 1)) * reach


def tone(image, gain, lift, fall):
    """More of the shape of a dark material: its lights get brighter, and its shadows stay black."""
    pixels = np.array(image).astype(float)
    value = pixels[..., :3] / 255
    height = np.linspace(1, fall, len(pixels))[:, None, None]
    pixels[..., :3] = np.clip(value * gain * height + lift * height * np.clip(value * 6, 0, 1), 0, 1) * 255
    return Image.fromarray(pixels.round().astype(np.uint8))


def pack_lit(job):
    renders, app, id = job
    from outline import IDS as NAMES, boxes_of
    boxes = next(boxes_of()[name] for name in NAMES if NAMES[name] == id)
    layers = {n: Image.open(f"{renders}/{id}-lit-{n}.png").convert("RGBA") for n in ("triggers", "bumpers", "body", "parts")}
    if id in LIGHT_BARS: light_bar(layers).save(f"{app}/{id}-lit-glow.webp", quality=90, method=6)
    whole = np.max([np.array(i)[..., 3] for i in layers.values()], 0)
    # Buttons are a little lighter than what they sit in, and throw a shadow on it, so each one can be told apart.
    layers["body"] = tone(layers["body"], 1.3, .012, .72)
    for n in ("triggers", "bumpers"): layers[n] = tone(layers[n], 1.25, .02, .9)
    layers["parts"] = tone(layers["parts"], 1.45, .045, .92)
    k = whole.shape[1] / 1240
    solid = np.array(layers["parts"])[..., 3] / 255
    shadow = np.maximum(soft(solid, 9 * k) * .75, np.roll(soft(solid, 5 * k), round(5 * k), 0)) * .62
    body = np.array(layers["body"]).astype(float)
    body[..., :3] *= (1 - shadow)[..., None]
    layers["body"] = Image.fromarray(body.round().astype(np.uint8))
    for n, image in layers.items():
        own = np.array(image)[..., 3]
        light = rim(whole, 1.7 * k, .95)
        if n != "body": light = np.maximum(light, rim(own, 1.3 * k, .55))
        layers[n] = lit(image, light)
    split(layers, dict(zip(ORDER, list(boxes.values())[1:])))
    for n, image in layers.items(): image.save(f"{app}/{id}-lit-{n}.webp", quality=90, method=6)
    return f"{id} lit"


def pack(job):
    renders, app, id = job
    boxes = json.load(open(f"{renders}/{id}.json"))
    for tone in ("dark", "light"):
        layers = {n: Image.open(f"{renders}/{id}-{tone}-{n}.png").convert("RGBA") for n in ("triggers", "bumpers", "body", "parts")}
        assert layers["body"].size == (1240, 816), "Render at full size first."
        if tone == "dark":
            shoulders(layers, boxes)
            settle(layers["parts"], boxes)
        split(layers, boxes)
        for n, image in layers.items(): image.save(f"{app}/{id}-{tone}-{n}.webp", quality=90, method=6)
    cells = ", ".join("At({:g}, {:g}, {:g}, {:g})".format(*(round(v, 1) for v in boxes[n])) for n in ["Face"] + ORDER)
    return f"{id}: [{cells}]"


if __name__ == "__main__":
    with ProcessPoolExecutor(4) as pool:
        for line in pool.map(pack_lit if os.environ.get("PAD_TONES") == "lit" else pack, [(*sys.argv[1:3], id) for id in IDS]): print(line)
