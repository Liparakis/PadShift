"""Traces the edge of every button from the packed images, for the outlines in the app. Run after pack.py: python outline.py
Reads the boxes from ControllerArt.cs, and writes one line per button: the controller, the button, the box around it, and its path on the 620 by 400 sheet."""
import re
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

LAB = Path(__file__).resolve().parents[2] / "PadShift.Lab"
IMAGES = LAB / "assets/controllers"
ORDER = ["face", "a", "b", "x", "y", "left_bumper", "right_bumper", "left_trigger", "right_trigger", "view", "menu", "left_stick", "right_stick", "d_pad"]
IDS = {"DualSense": "dualsense", "DualShock4": "dualshock_4", "Xbox": "xbox", "Xbox360": "xbox_360", "SwitchPro": "switch_pro", "JoyCons": "joy_cons"}
HEADROOM, SIZE = 8, (816, 1240)
ROOM = 3  # Pixels between a button and its outline. A sheet unit is two pixels.
ROWS, COLUMNS = np.mgrid[:SIZE[0], :SIZE[1]]


def flood(solid, points):
    image = Image.fromarray(solid.astype(np.uint8)).copy()  # A picture made from an array cannot be painted on.
    for x, y in points:
        assert image.getpixel((x, y)), f"Nothing at {x}, {y}"
        ImageDraw.floodfill(image, (x, y), 2)
    return np.array(image) == 2


def largest(mask):
    """The thickest part of a mask, without the specks around it. It is found from what lasts longest while the mask shrinks."""
    core = mask
    while True:
        less = core & np.roll(core, 1, 0) & np.roll(core, -1, 0) & np.roll(core, 1, 1) & np.roll(core, -1, 1)
        if not less.any(): break
        core = less
    y, x = np.argwhere(core)[0]
    return flood(mask, [(int(x), int(y))])


def grow(mask, by):
    result = mask.copy()
    for dy in range(-by, by + 1):
        for dx in range(-by, by + 1):
            if dx * dx + dy * dy <= by * by + 1: result |= np.roll(mask, (dy, dx), (0, 1))
    return result


def edges(mask):
    """The closed edges around a mask, each with the inside on its right."""
    m = np.pad(mask, 1)
    after = {}
    for (dy, dx), (a, b) in {(-1, 0): ((0, 0), (0, 1)), (0, 1): ((0, 1), (1, 1)), (1, 0): ((1, 1), (1, 0)), (0, -1): ((1, 0), (0, 0))}.items():
        for y, x in np.argwhere(m & ~np.roll(m, (-dy, -dx), (0, 1))): after.setdefault((y + a[0], x + a[1]), []).append((y + b[0], x + b[1]))
    while after:
        start = at = next(iter(after))
        line = []
        while True:
            line.append(at)
            following = after[at]
            to = following.pop()
            if not following: del after[at]
            at = to
            if at == start: break
        yield np.array(line, float)[:, ::-1] - 1


def smooth(line, sigma=3.0):
    reach = np.arange(-9, 10)
    weights = np.exp(-reach ** 2 / (2 * sigma ** 2))
    return sum(np.roll(line, -r, 0) * w for r, w in zip(reach, weights)) / weights.sum()


def simple(line, off=.22):
    """Leaves out the points that a straight line comes close enough to."""
    if len(line) < 3: return line
    way = line[-1] - line[0]
    away = line - line[0]
    length = np.hypot(*way)
    far = np.hypot(*away.T) if length < 1e-6 else np.abs(way[0] * away[:, 1] - way[1] * away[:, 0]) / length
    i = int(far.argmax())
    return np.array([line[0], line[-1]]) if far[i] <= off else np.vstack([simple(line[:i + 1], off)[:-1], simple(line[i:], off)])


def path(mask, button):
    parts, box = [], []
    for line in edges(grow(mask, ROOM)):
        if len(line) < 60: continue
        line = simple(np.vstack([smooth(line), smooth(line)[:1]]))[:-1]
        box.append(line)
        parts.append("M" + "L".join(f"{x / 2:.1f} {y / 2 - HEADROOM:.1f}" for x, y in line) + "Z")
    assert parts
    (left, top), (right, bottom) = (f(np.vstack(box), 0) / 2 - (0, HEADROOM) for f in (np.min, np.max))
    # The D-pad goes from one box to the next. The points of its arms would lie so close that down from the top arm led to a side.
    if button.startswith("d_pad_"): left, top, right, bottom = left * .65 + right * .35, top * .65 + bottom * .35, left * .35 + right * .65, top * .35 + bottom * .65
    return f"{left:.1f} {top:.1f} {right - left:.1f} {bottom - top:.1f} {''.join(parts)}"


def trace(job):
    name, boxes = job
    id = IDS[name]
    image = {n: np.array(Image.open(IMAGES / f"{id}-dark-{n}.webp").convert("RGBA")) for n in ("triggers", "bumpers", "body", "parts")}
    solid = {n: i[..., 3] > 128 for n, i in image.items()}
    # Pixels from the middle of a box.
    away = lambda box: (COLUMNS + .5 - box[0] * 2, ROWS + .5 - (box[1] + HEADROOM) * 2)
    at = lambda x, y: (round(x * 2), round((y + HEADROOM) * 2))
    masks = {}
    for button in ("a", "b", "x", "y", "view", "menu"): masks[button] = flood(solid["parts"], [at(*boxes[button][:2])])
    for layer, front in (("bumper", solid["body"]), ("trigger", solid["body"] | solid["bumpers"])):
        for side, half in (("left", COLUMNS < 620), ("right", COLUMNS >= 620)): masks[f"{side}_{layer}"] = largest(grow(~grow(~(solid[layer + "s"] & ~front & half), 4), 4))
    # The arms of a cross are cut along its diagonals. Four separate buttons are not changed by that.
    x, y, w, h = boxes["d_pad"]
    whole = masks["d_pad"] = flood(solid["parts"], [at(x + a * w / 4, y + b * h / 4) for a, b in ((0, -1), (0, 1), (-1, 0), (1, 0))])
    dx, dy = away(boxes["d_pad"])
    dx, dy = dx / w, dy / h
    ways = lambda dx, dy: {"up": -dy > abs(dx), "down": dy > abs(dx), "left": -dx > abs(dy), "right": dx > abs(dy)}
    for way, part in ways(dx, dy).items(): masks["d_pad_" + way] = largest(whole & part)
    # Only the cap of a stick, without the shaft that is seen behind it. Its directions are the rim of the cap.
    for stick in ("left_stick", "right_stick"):
        dx, dy = away(boxes[stick])
        radius = boxes[stick][2] - 3
        dx, dy = dx / radius, dy / radius / .82
        far = np.hypot(dx, dy)
        masks[stick] = far < 1
        for way, part in ways(dx, dy).items(): masks[f"{stick}_{way}"] = part & (far < 1) & (far > .52)
    dx, dy = away(boxes["face"])
    _, _, w, h = boxes["face"]
    if id == "dualsense":
        # The light runs down both sides of the touchpad and along the bottom. The top edge is open.
        light = (image["body"][..., :3].min(2) > 215) & (np.abs(dx) < w * 1.35) & (np.abs(dy) < h * 1.6)
        masks["face"] = np.logical_or.accumulate(light, 1) & np.logical_or.accumulate(light[:, ::-1], 1)[:, ::-1]
    elif id == "dualshock_4": masks["face"] = (np.abs(dx) < 163) & (ROWS > 292) & (ROWS < 479)
    elif id.startswith("xbox"): masks["face"] = np.hypot(dx / w, dy / h) < 1
    masks["body"] = largest(solid["body"])
    return [f"{id} {button} {path(mask, button)}" for button, mask in masks.items()]


def boxes_of():
    """The boxes in ControllerArt.cs, by the ID of each controller."""
    source = (LAB / "src/Shell/ControllerArt.cs").read_text("utf-8-sig")
    boxes = {}
    for name in IDS:
        text = source.split(f"ControllerArt {name} = new(")[1].split("\n    );")[0]
        found = [tuple(map(float, b)) for b in re.findall(r"At\(([\d.]+), ([\d.]+), ([\d.]+), ([\d.]+)\)", text)]
        assert len(found) == len(ORDER), name
        boxes[name] = dict(zip(ORDER, found))
    return boxes


if __name__ == "__main__":
    with ProcessPoolExecutor(3) as pool: lines = [line for part in pool.map(trace, boxes_of().items()) for line in part]
    (IMAGES / "outlines.txt").write_text("\n".join(lines) + "\n", "utf-8", newline="\n")
    print(len(lines), "outlines")
