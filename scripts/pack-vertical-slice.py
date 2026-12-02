"""Rebuild and check the V1.1 first-pass PNGs using Pillow and NumPy."""

from hashlib import sha256
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageOps


ROOT = Path(__file__).resolve().parents[1]
GUTTER = 2
# Contacts measured at the centers of the boot/paw sole edges on the masters.
CONTACTS = {
    "chr_hero": [(472, 1214), (765, 1080)],
    "chr_wolf": [(448, 560), (823, 491), (980, 676), (1452, 791)],
    "chr_slime": [(299, 880), (702, 805)],
    "chr_boss1": [(421, 991), (1038, 934)],
}
TARGET_HEIGHT = {
    "chr_hero": 122,
    "chr_slime": 92,
    "chr_boss1": 244,
}
ARC_START, ARC_END = (84, 361), (2081, 359)
HIT_CORE = (617, 944)


def clean_alpha(image, floor, solid):
    pixels = np.array(image)
    alpha = pixels[:, :, 3].astype(np.float32)
    pixels[:, :, 3] = np.rint(np.clip((alpha - floor) / (solid - floor), 0, 1) * 255)
    pixels[pixels[:, :, 3] == 0] = 0
    return Image.fromarray(pixels)


def align(image, source, anchor, size, scale):
    # Map pixel centers to pixel centers. Pad once so the virtual crop can go
    # past the master while still using a single alpha-aware Lanczos resample.
    x = source[0] + .5 - (anchor[0] + .5) / scale
    y = source[1] + .5 - (anchor[1] + .5) / scale
    right = x + size[0] / scale
    bottom = y + size[1] / scale
    left_pad = int(np.ceil(max(0, -x)))
    top_pad = int(np.ceil(max(0, -y)))
    pad = (left_pad, top_pad, int(np.ceil(max(0, right - image.width))),
           int(np.ceil(max(0, bottom - image.height))))
    padded = ImageOps.expand(image, border=pad)
    box = (x + left_pad, y + top_pad, right + left_pad, bottom + top_pad)
    return padded.resize(size, Image.Resampling.LANCZOS, box=box)


def bleed(image):
    """Extend the nearest edge colors two pixels through zero alpha."""
    pixels = np.array(image)
    occupied = pixels[:, :, 3] > 0
    for _ in range(GUTTER):
        previous = occupied.copy()
        padded = np.pad(pixels[:, :, :3], ((1, 1), (1, 1), (0, 0)))
        known = np.pad(previous, 1)
        height, width = previous.shape
        for dx, dy in [(0, -1), (-1, 0), (1, 0), (0, 1), (-1, -1), (1, -1), (-1, 1), (1, 1)]:
            neighbor = np.s_[1 + dy:1 + dy + height, 1 + dx:1 + dx + width]
            copy = known[neighbor] & ~occupied
            pixels[:, :, :3][copy] = padded[neighbor][copy]
            occupied[copy] = True
    return Image.fromarray(pixels)


def normalize(record, master):
    asset_id = record["asset_id"]
    size = tuple(record["dimensions"]["frame_px"])
    x, y = record["anchor"]["xy"]
    assert master.mode == "RGBA", f"{asset_id} master requires real alpha"
    # The image generator leaves isolated near-zero alpha in otherwise empty regions.
    matte = clean_alpha(master, 12, 242 if asset_id in CONTACTS else 255)
    if asset_id in CONTACTS:
        source = tuple(np.mean(CONTACTS[asset_id], axis=0))
        bbox = matte.getchannel("A").getbbox()
        if asset_id == "chr_wolf":
            scale = 84 / (1580 - 553)  # nose to root of tail, excluding the tail
        else:
            height = TARGET_HEIGHT[asset_id]
            scale = height / (bbox[3] - bbox[1])
        # Clamp scale so sprite stays cleanly inside the frame with >= 8px margin after resampling.
        margin = 10
        max_scale = min(
            (x - margin) / max(1.0, source[0] - bbox[0]),
            (size[0] - margin - x) / max(1.0, bbox[2] - source[0]),
            (y - margin) / max(1.0, source[1] - bbox[1]),
            (size[1] - margin - y) / max(1.0, bbox[3] - source[1]),
        )
        scale = min(scale, max_scale)
        frame = align(matte, source, (x, y), size, scale)
        # Enhance readability on dark slate-teal courtyard (preserve alpha channel).
        r, g, b, a = frame.split()
        rgb = Image.merge("RGB", (r, g, b))
        rgb = ImageEnhance.Contrast(rgb).enhance(1.12)
        rgb = ImageEnhance.Color(rgb).enhance(1.15)
        rgb = ImageEnhance.Brightness(rgb).enhance(1.08)
        rgb = rgb.filter(ImageFilter.UnsharpMask(radius=0.8, percent=70, threshold=3))
        frame = Image.merge("RGBA", (*rgb.split(), a))
    elif asset_id == "vfx_thunder_arc":
        end_x, end_y = record["anchor"]["end_xy"]
        slope = (ARC_END[1] - ARC_START[1]) / (ARC_END[0] - ARC_START[0])
        shear = (1, 0, 0, slope, 1, -slope * (ARC_START[0] + .5))
        level = matte.transform(matte.size, Image.Transform.AFFINE, shear, Image.Resampling.BICUBIC)
        frame = align(level, ARC_START, (x, y), size, (end_x - x) / (ARC_END[0] - ARC_START[0]))
        frame.paste((0, 0, 0, 0), (0, 0, x, frame.height))
        frame.paste((0, 0, 0, 0), (end_x + 1, 0, frame.width, frame.height))
        assert y == end_y
    else:
        assert asset_id == "vfx_thunder_hit"
        frame = align(matte, HIT_CORE, (x, y), size, .10)
    frame = clean_alpha(frame, 5, 255)
    if asset_id == "vfx_thunder_hit":
        # Restore the sampled contact core's peak after downsampling.
        assert min(frame.getpixel((x, y))) >= 230
        frame.putpixel((x, y), (255, 255, 255, 255))
    frame = bleed(frame)
    bounds = frame.getchannel("A").getbbox()
    assert bounds is not None
    assert min(bounds[0], bounds[1], size[0] - bounds[2], size[1] - bounds[3]) >= 8
    if asset_id in CONTACTS:
        for contact in CONTACTS[asset_id]:
            px, py = (np.array(contact) - source) * scale + (x, y)
            local = frame.getchannel("A").crop((int(px) - 1, int(py) - 2, int(px) + 2, int(py) + 2))
            assert local.getextrema()[1] >= 64, (asset_id, contact, px, py)
        support = np.mean([(np.array(pt) - source) * scale + (x, y) for pt in CONTACTS[asset_id]], axis=0)
        assert np.allclose(support, (x, y))
    elif asset_id == "vfx_thunder_arc":
        for column in (x, end_x):
            colors = np.asarray(frame)[:, column].astype(float)
            energy = np.min(colors[:, :3], axis=1) * colors[:, 3]
            assert y == np.argmax(energy) and energy[y] > 12000, (column, np.argmax(energy), energy[y])
    else:
        assert frame.getpixel((x, y)) == (255, 255, 255, 255)
    return frame


def save(image, relative_path):
    path = ROOT / relative_path
    path.parent.mkdir(parents=True, exist_ok=True)
    image.save(path, format="PNG")


def build():
    manifest = json.loads((ROOT / "ASSET_MANIFEST.json").read_text(encoding="utf-8"))
    pages, layouts, checks, sprites = {}, {}, [], []
    for record in manifest["assets"]:
        asset_id = record["asset_id"]
        path = "godot/" + record["runtime_path"].removeprefix("res://")
        size = tuple(record["dimensions"]["atlas_px"])
        with Image.open(ROOT / record["source_image"]) as image:
            master = image.copy()
        clips = record["animation"]["clips"]
        if not clips:
            assert master.mode == "RGB"
            if asset_id == "env_floor":
                # Keep all four corner bronze braziers and carved meander curbs inside the courtyard.
                page = master.resize(size, Image.Resampling.LANCZOS)
            else:
                page = ImageOps.fit(master, size, Image.Resampling.LANCZOS)
            pages[path] = page
            continue

        page = pages.setdefault(path, Image.new("RGBA", size))
        assert page.size == size
        frame = normalize(record, master)
        sprites.append((asset_id, frame, tuple(record["anchor"]["xy"])))
        tile = Image.fromarray(np.pad(np.asarray(frame), ((GUTTER, GUTTER), (GUTTER, GUTTER), (0, 0)), mode="edge"))
        for clip in clips:
            assert len(clip["frames"]) == 1
            slot = clip["frames"][0]
            x, y, w, h = slot["rect"]
            outer = (x - GUTTER, y - GUTTER, x + w + GUTTER, y + h + GUTTER)
            assert min(outer[:2]) >= 0 and outer[2] <= size[0] and outer[3] <= size[1]
            for other in layouts.setdefault(path, []):
                assert outer[2] <= other[0] or outer[0] >= other[2] or outer[3] <= other[1] or outer[1] >= other[3]
            layouts[path].append(outer)
            assert frame.size == (w, h)
            save(frame, slot["source"])
            page.paste(tile, outer[:2])
            checks.append((path, slot["source"], (x, y, x + w, y + h), outer, tile))
    for path, page in pages.items():
        save(page, path)
        with Image.open(ROOT / path) as read_back:
            assert read_back.mode == page.mode and read_back.size == page.size
            if page.mode == "RGBA":
                assert all(read_back.getpixel(pt)[3] == 0 for pt in
                           [(0, 0), (page.width - 1, 0), (0, page.height - 1), (page.width - 1, page.height - 1)])
        print(path, page.mode, page.size, sha256((ROOT / path).read_bytes()).hexdigest())
    for path, source, rect, outer, tile in checks:
        with Image.open(ROOT / path) as page, Image.open(ROOT / source) as frame:
            assert frame.mode == "RGBA" and page.crop(rect).tobytes() == frame.tobytes()
            assert page.crop(outer).tobytes() == tile.tobytes()
            print(source, rect, "visible", frame.getchannel("A").getbbox())
    return sprites


def inspection(sprites, target):
    sheet = Image.new("RGB", (840, sum(frame.height + 27 for _, frame, _ in sprites)), "#535d60")
    draw = ImageDraw.Draw(sheet)
    y = 0
    for asset_id, frame, anchor in sprites:
        draw.text((12, y + 5), f"{asset_id}  {frame.size}  contact {anchor}", fill="white")
        for i, backdrop in enumerate(("#000000", "#ffffff", "#203c42")):
            x = 12 + 276 * i
            bg = Image.new("RGBA", frame.size, backdrop)
            bg.alpha_composite(frame)
            sheet.paste(bg, (x, y + 23))
            if i == 2:
                px, py = x + anchor[0], y + 23 + anchor[1]
                draw.line((px - 5, py, px - 2, py), fill="#ff8850")
                draw.line((px + 2, py, px + 5, py), fill="#ff8850")
                draw.line((px, py - 5, px, py - 2), fill="#ff8850")
                draw.line((px, py + 2, px, py + 5), fill="#ff8850")
        y += frame.height + 27
    sheet.save(target)


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--inspection", type=Path, help="optional contact sheet on black, white and stone")
    args = parser.parse_args()
    result = build()
    if args.inspection:
        inspection(result, args.inspection)
