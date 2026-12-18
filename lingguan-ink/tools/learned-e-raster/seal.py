#!/usr/bin/env python3
"""Exact allowlist: four untouched camera stills and a bounded numeric receipt."""
import hashlib
import io
import json
import shutil
import sys
from pathlib import Path

from PIL import Image

BASE = "9a3d4487deb3e395ba2fbe4dda01245f42b6ffe0"
SEED = 20261217
# school, arm, matched pivot, selected tick, first new E, first direct J, swords, earned tick
TAKES = (
    ("Lantern", "base", 467, 478, 468, -1, 5, 60),
    ("Lantern", "wait", 467, 478, -1, 478, 0, 60),
    ("ReturnEdge", "base", 8295, 8307, 8296, -1, 8, 8193),
    ("ReturnEdge", "wait", 8295, 8307, -1, 8307, 0, 8193),
)
SIZE = (1280, 720)


def require(condition, message):
    if not condition:
        raise ValueError(message)


def record(log, token):
    prefix = token + " "
    rows = [line[len(prefix):] for line in log.splitlines() if line.startswith(prefix)]
    require(len(rows) == 1, "missing or duplicated native witness")
    return json.loads(rows[0])


def checked_receipt(log, case):
    school, mode, anchor, tick, e, j, swords, learned = case
    require(not any(line.startswith(("ERROR:", "SCRIPT ERROR:", "FATAL:"))
                    for line in log.splitlines()), "game error at capture")
    c, end = record(log, "LEARNED_E_CAMERA"), record(log, "LEARNED_E_END")
    require((c["t"], c["originalPivot"], c["firstNewE"], c["firstNewDirectJ"], c["swords"])
            == (tick, anchor, e, j, swords) and c["raster"] is True, "wrong native frame tuple")
    require((end["seed"], end["school"], end["mode"], end["learn"], end["anchor"], end["endedAt"],
             end["openingBare"], end["openingBareSwords"]) ==
            (SEED, school, "auto-" + mode, learned, anchor, tick, 1, 1), "wrong earned route")
    # All values are pinned here, not copied from raw logs.
    return dict(school=school, arm=mode, tick=tick, pivot=anchor, learnedAt=learned,
                firstNewE=e, firstDirectJ=j, visibleSwords=swords)


def png_hash(raw):
    require(0 < len(raw) <= 4 * 1024 * 1024, "frame byte bound failed")
    try:
        with Image.open(io.BytesIO(raw)) as image:
            require(image.format == "PNG" and image.size == SIZE and not image.is_animated,
                    "not one 1280×720 PNG")
            image.verify()
        with Image.open(io.BytesIO(raw)) as image:
            require(any(a < b for a, b in image.convert("RGB").getextrema()), "flat framebuffer")
    except (OSError, SyntaxError, Image.DecompressionBombError) as exc:
        raise ValueError("invalid PNG data") from exc
    return hashlib.sha256(raw).hexdigest()


def seal(raw, output):
    input_frames = raw / "frames"
    expected = {
        f"{SEED}-{case[0]}-{case[1]}-t{case[3]}.png": case
        for case in TAKES
    }
    require({p.name for p in input_frames.iterdir()} == set(expected), "four-frame roster differs")
    rows = []
    for name, case in expected.items():
        p = input_frames / name
        require(p.is_file() and not p.is_symlink() and p.stat().st_size <= 4 * 1024 * 1024,
                "invalid source frame")
        evidence = checked_receipt((raw / f"{case[0]}-{case[1]}.log").read_text(), case)
        rows.append(dict(evidence, png=name, sha256=png_hash(p.read_bytes())))
    require(len({e["sha256"] for e in rows}) == 4, "matched raster arms produced identical images")
    output.mkdir()
    for name in expected:
        shutil.copyfile(input_frames / name, output / name)
    (output / "receipt.json").write_text(json.dumps({
        "game": BASE, "seed": SEED, "native": True, "size": SIZE,
        "captures": rows,
    }, indent=2) + "\n", encoding="utf-8")
    print("R15 native frame gate: 4 × 1280×720, source/ticks/roster verified; visual judgment still pending.")


if __name__ == "__main__":
    try:
        seal(*(Path(p) for p in sys.argv[1:]))
    except (OSError, ValueError, KeyError, TypeError):
        # Exclude raw logs, variable values, and runner paths from CI stdout/artifacts.
        raise SystemExit("R15 native frame gate rejected the evidence.")
