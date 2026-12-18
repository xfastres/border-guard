#!/usr/bin/env python3
"""Bounded and scrubbed evidence only. Not a launcher, exporter or pipeline gate replacement."""
import argparse
import hashlib
import json
import os
import re
import shutil
from pathlib import Path

from PIL import Image

PIN = "b126aff2a77120cf98ef081e70f402e83d371758"
TREE = "5d15cba3d68d5a1bf0b5202eed6a0e5dc87a6093"
PAIR = "511524ce9570fe41ee4dc758f9590d8a15717675f59c4040acb95c6fb7b68bea"
STROKE = "82f9be21138e682dea945c5e402323499c95a52ac907b095a676d8cc8feffa95"
ARMS = ("normal", "low", "bare")
LOGS = ("build", "import", "discover", *ARMS)
META = ("receipt.json", "selection.json")
ESC = re.compile(r"\x1b\[[0-?]*[ -/]*[@-~]")
MACHINE_PATH = re.compile(r"""(?<![\w:/])/(?:tmp|home|root|workspace|opt|usr|var|run|mnt)(?:/[^\s:'"(){}\[\]<>;,|]+)+""")
WINDOWS_PATH = re.compile(r"""(?<!\w)[A-Za-z]:[\\/](?:[^\s:'"(){}\[\]<>;,|]+)""")
NAME = re.compile(r"t\d{4}\.png\Z")
BUDGET = 32 * 1024 * 1024

def need(ok, reason):
    if not ok:
        raise ValueError(reason)

def regular(p):
    return p.is_file() and not p.is_symlink()

def scrub(s):
    s = ESC.sub("", s)
    s = "".join(c for c in s if c in "\n\t" or ord(c) >= 32)
    for name in ("RUNNER_TEMP", "GITHUB_WORKSPACE", "HOME", "DOTNET_ROOT"):
        var = os.environ.get(name, "")
        if var.startswith("/") and len(var) >= 4:
            s = s.replace(var, "<runner>")
    return WINDOWS_PATH.sub("<runner-path>", MACHINE_PATH.sub("<runner-path>", s))

def stage(raw, console, output, exit_code):
    need(not output.exists() and raw != output and raw not in output.parents, "sealed output must be fresh and separate")
    output.mkdir()
    included = {}
    pic_hashes = {arm: {} for arm in ARMS}
    status = {"result": "capture_failed" if exit_code else "pending", "capture_exit": exit_code}
    receipt = None

    for name in [f"{k}.log" for k in LOGS] + ["console.log"]:
        path = console if name == "console.log" else raw / name
        if not regular(path):
            continue
        need(path.stat().st_size <= 512 * 1024, "diagnostic log above 512 KiB")
        dest = output / name
        dest.write_text(scrub(path.read_text(encoding="utf-8", errors="replace")), encoding="utf-8")
        included[name] = dest

    for name in META:
        path = raw / name
        if not regular(path):
            continue
        need(path.stat().st_size <= 512 * 1024, "diagnostic JSON above 512 KiB")
        original = path.read_text(encoding="utf-8")
        need(scrub(original) == original, "machine path or control character in evidence JSON")
        parsed = json.loads(original)
        need(isinstance(parsed, dict), "diagnostic JSON is not an object")
        if name == "receipt.json":
            receipt = parsed
        dest = output / name
        shutil.copyfile(path, dest)
        included[name] = dest

    for arm in ARMS:
        source_dir = raw / arm
        if not source_dir.is_dir() or source_dir.is_symlink():
            continue
        pictures = [p for p in sorted(source_dir.iterdir()) if NAME.fullmatch(p.name) and regular(p)]

        need(len(pictures) <= (20 if arm=="normal" else 6), "too many native frames for this arm")
        if pictures:
            (output / arm).mkdir()
        for p in pictures:
            need(0 < p.stat().st_size <= 4 * 1024 * 1024, "PNG is empty or excessive")
            with Image.open(p) as image:
                need(image.format == "PNG" and image.size == (1280, 720), "unexpected original PNG dimensions")
                need(not getattr(image, "is_animated", False), "unexpected APNG")
                image.verify()
            # In PIL, reading .text loads the PNG; preserve verify-before-load semantics.
            with Image.open(p) as image:
                need(not getattr(image, "text", {}), "unexpected PNG textual metadata")
            dest = output / arm / p.name
            shutil.copyfile(p, dest)  # Exact original framebuffer bytes, no crop or retiming.
            key = str(dest.relative_to(output))
            included[key] = dest
            pic_hashes[arm][p.stem[1:]] = hashlib.sha256(dest.read_bytes()).hexdigest()

    if not exit_code:
        need(receipt is not None and receipt.get("checkout") == PIN and receipt.get("tree") == TREE and
             receipt.get("source_blobs") == 115 and receipt.get("paid_pair_patch") == PAIR and
             receipt.get("stroke_sha") == STROKE, "exact frozen CI source/art receipt absent")
        chosen = receipt["selection"]["selected"]

        actual=chosen["cross_ticks"]
        first=actual[0];late=next((t for t in actual if t>3304),None)
        need(chosen["mode"] == "ordinary" and chosen["order"] == 3301 and chosen["launch"] == 3302 and
             first<=3307 and late is not None and late<=3316 and chosen["prior_heavy"] == 0,
             "original natural corridor geometry/wind input changed")
        still={3302,3307,3308,3316,first,late}
        need(set(receipt["arms"]) == set(ARMS) and set(map(int,pic_hashes["normal"]))==set(range(3301,3321)) and
             all(set(map(int,pic_hashes[arm]))==still for arm in ("low","bare")), "actual normal roll or matched still roster absent")
        for arm in ARMS:
            r = receipt["arms"][arm]
            need(r["raster"] and r["mute"] and not r["numbers"] and r["png_sha"] == pic_hashes[arm],
                 "capture altered, audible, or damage numbers present")
        original=receipt["retained_original_red"]

        real=receipt["actual_ash_red"]
        need(set(original)=={"3302","3307"} and set(real)=={str(first),str(late)},
             "required original/actual ash red comparisons absent")
        for t,x in original.items():
            need(x["t"]==int(t) and x["transforms_equal"] and x["hero_foot_equal"] and
                 all(x[k]==8 for k in ("local_edge_probes","normal","bare","low","matched")),
                 "both original warning crops must retain exactly 8 of 8")
        for t,x in real.items():
            need(x["t"]==int(t) and x["transforms_equal"] and x["hero_foot_equal"] and
                 min(x["normal"],x["bare"],x["low"],x["matched"]) >= 2 and 4*x["matched"] >= 3*x["bare"],
                 "the actual volume crossing did not pass the unchanged red gate")
        status["result"] = "native_machine_checks_passed_human_review_pending"

    status["pngs"] = sum(len(x) for x in pic_hashes.values())
    status["bytes"] = sum(p.stat().st_size for p in included.values())
    status_bytes = (json.dumps(status, indent=2) + chr(10)).encode("utf-8")
    need(status["bytes"] + len(status_bytes) <= BUDGET and status["pngs"] <= 32, "proof is above 32 MiB / 32 stills")
    (output / "status.json").write_bytes(status_bytes)
    print(f"Ash body native review: {status['result']}; {status['pngs']} original PNGs; {status['bytes']} bytes")
    return status

if __name__ == "__main__":
    a = argparse.ArgumentParser(description=__doc__)
    a.add_argument("raw", type=Path)
    a.add_argument("console", type=Path)
    a.add_argument("output", type=Path)
    a.add_argument("exit", type=int)
    q = a.parse_args()
    stage(q.raw.resolve(), q.console.resolve(), q.output.resolve(), q.exit)
