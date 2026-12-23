"""Turn the painted sheets in this folder into the game's textures.

    pip install pillow numpy scipy
    python art_src/build_art.py
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

SRC = Path(__file__).parent
OUT = SRC.parent / "assets"
FRAME = (384, 320)
FEET_Y = 304

# body height in px inside a frame; one scale per sheet keeps the four poses consistent
ENEMIES = {"blade": 200, "mage": 210, "charger": 200, "bomber": 190, "elite": 220, "boss": 220}


def cut_out(path):
    rgb = np.asarray(Image.open(path).convert("RGB")).astype(np.float32)
    bg = np.median(np.concatenate([rgb[:8].reshape(-1, 3), rgb[-8:].reshape(-1, 3)]), axis=0)
    dist = np.linalg.norm(rgb - bg, axis=2)
    alpha = np.clip((dist - 46) / 70, 0, 1)
    # remove the backdrop colour that bled into soft edge pixels
    a = np.maximum(alpha, 0.05)[..., None]
    clean = np.clip((rgb - bg * (1 - a)) / a, 0, 255)
    key = np.argmax(bg)
    others = [c for c in range(3) if c != key]
    edge = ndimage.minimum_filter(alpha, 5) < 0.98
    if key == 1:
        cap = clean[..., others].max(axis=2)
        clean[..., 1] = np.where(edge, np.minimum(clean[..., 1], cap), clean[..., 1])
    else:
        grey = clean.mean(axis=2, keepdims=True)
        pink = edge & (clean[..., 0] > clean[..., 1] + 60) & (clean[..., 2] > clean[..., 1] + 25)
        clean = np.where(pink[..., None], grey * 0.55, clean)
    return np.dstack([clean, alpha * 255]).astype(np.uint8)


def split_poses(img, count=4):
    labels, n = ndimage.label(img[..., 3] > 60)
    size = ndimage.sum(np.ones_like(labels), labels, range(1, n + 1))
    boxes = ndimage.find_objects(labels)
    main = sorted(np.argsort(size)[-count:], key=lambda i: boxes[i][1].start)
    centres = [(boxes[i][1].start + boxes[i][1].stop) / 2 for i in main]
    owner = np.full(n + 1, -1)
    for i in range(n):
        if size[i] < 12:
            continue
        c = (boxes[i][1].start + boxes[i][1].stop) / 2
        gap = [max(boxes[m][1].start - c, c - boxes[m][1].stop, 0) for m in main]
        owner[i + 1] = int(np.argmin([g * 1000 + abs(c - k) for g, k in zip(gap, centres)]))
    near = ndimage.distance_transform_edt(labels == 0, return_distances=False, return_indices=True)
    spread = owner[labels[near[0], near[1]]]
    for p in range(count):
        pose = img.copy()
        pose[..., 3] = np.where(spread == p, pose[..., 3], 0)
        yield pose, boxes[main[p]]


def place(pose, box, scale, canvas, bottom):
    """Scale one pose and centre it on the torso, so swinging weapons do not shift the body."""
    a = pose[..., 3].astype(np.float32)
    top, h = box[0].start, box[0].stop - box[0].start
    torso = a[int(top + h * 0.35):int(top + h * 0.7), box[1]]
    cx = box[1].start + (torso.sum(axis=0) * np.arange(torso.shape[1])).sum() / torso.sum()
    full = Image.fromarray(pose)
    full = full.resize((round(full.width * scale), round(full.height * scale)), Image.LANCZOS)
    frame = Image.new("RGBA", canvas)
    frame.paste(full, (round(canvas[0] / 2 - cx * scale), round(FEET_Y - bottom * scale)))
    return frame


def enemy_frames(name, height):
    img = cut_out(SRC / f"{name}_sheet.jpg")
    poses = list(split_poses(img))
    walk_box = poses[0][1]
    scale = height / (walk_box[0].stop - walk_box[0].start)
    for i, (pose, box) in enumerate(poses):
        frame = place(pose, box, scale, FRAME, box[0].stop)
        frame.save(OUT / "sprites/enemies" / f"{name}_{i}.png", optimize=True)


def brush(name, shift_x=0, size=512):
    lum = Image.open(SRC / f"{name}_brush.jpg").convert("L").resize((size, size), Image.LANCZOS)
    a = np.clip((np.asarray(lum).astype(np.float32) - 14) / 225, 0, 1)
    a = np.roll(a, shift_x, axis=1)
    out = np.dstack([np.full((size, size, 3), 255, np.uint8), (a * 255).astype(np.uint8)])
    Image.fromarray(out).save(OUT / "vfx" / f"brush_{name}.png", optimize=True)


def fire():
    img = Image.open(SRC / "fire_lotus.jpg").convert("RGB").resize((384, 384), Image.LANCZOS)
    rgb = np.asarray(img).astype(np.float32)
    a = np.clip((rgb.max(axis=2) - 16) / 90, 0, 1)
    out = np.dstack([np.clip(rgb * 1.15, 0, 255), a * 255]).astype(np.uint8)
    Image.fromarray(out).save(OUT / "vfx/fire_lotus.png", optimize=True)


def ground(size=1024, seam=160):
    big = np.asarray(Image.open(SRC / "ground_court.jpg").convert("RGB").resize((size + seam, size + seam))).astype(np.float32)
    ramp = np.linspace(0, 1, seam)
    x = big[:, :size].copy()
    x[:, :seam] = big[:, :seam] * ramp[None, :, None] + big[:, size:] * (1 - ramp)[None, :, None]
    y = x[:size].copy()
    y[:seam] = x[:seam] * ramp[:, None, None] + x[size:] * (1 - ramp)[:, None, None]
    grey = y.mean(axis=2, keepdims=True)
    y = grey + (y - grey) * 0.55
    # quiet the slab contrast so dark enemies and the white hero both stand clear of it
    y = y.mean() + (y - y.mean()) * 0.62
    y = y * np.array([0.80, 0.90, 0.95]) * 0.84
    Image.fromarray(np.clip(y, 0, 255).astype(np.uint8)).save(OUT / "env/ground_court.png", optimize=True)


def wash(size=512):
    """Large soft light/dark patches laid over the ground to hide the tiling."""
    rng = np.random.default_rng(7)
    n = ndimage.gaussian_filter(rng.standard_normal((size, size)), 46, mode="wrap")
    n += 0.35 * ndimage.gaussian_filter(rng.standard_normal((size, size)), 14, mode="wrap") * (n.std() / 0.02)
    n = (n - n.min()) / (n.max() - n.min())
    a = np.clip((n - 0.42) * 2.2, 0, 1) * 150
    out = np.dstack([np.full((size, size), 18), np.full((size, size), 26), np.full((size, size), 32), a]).astype(np.uint8)
    Image.fromarray(out).filter(ImageFilter.GaussianBlur(2)).save(OUT / "env/ground_wash.png", optimize=True)


if __name__ == "__main__":
    for name, height in ENEMIES.items():
        enemy_frames(name, height)
    brush("slash", shift_x=36)
    brush("ring")
    brush("burst")
    brush("vortex")
    fire()
    ground()
    wash()
