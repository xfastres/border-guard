#!/usr/bin/env python3
"""Exercise the ordinary Godot entry point in separate scratch-profile processes."""

import argparse
import hashlib
import os
import re
import subprocess
from pathlib import Path
from tempfile import TemporaryDirectory


def envelope(text: str) -> str:
    return hashlib.sha256(text.encode()).hexdigest().upper() + "\n" + text


def content(path: Path) -> str:
    wrapped = path.read_text()
    assert envelope(wrapped[65:]) == wrapped, "invalid journal envelope"
    return wrapped[65:]


def runid(path: Path) -> str:
    return re.search(r'(?m)^run="([0-9a-f]{32})"$', content(path))[1]


def suite(godot: str, project: Path) -> None:
    def start(stage: str, xdg: Path) -> None:
        env = dict(os.environ)
        env.update(
            XDG_DATA_HOME=str(xdg),
            LINGGUAN_VOW_FIXTURE_HOME=str(xdg / "Lingguan"),
            LC_ALL="C.UTF-8",
        )
        p = subprocess.run(
            [godot, "--headless", "--path", str(project), "res://Tests/VowTrial.tscn",
             "--quit-after", "120", "--", stage],
            env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
            timeout=35,
        )
        print(p.stdout, end="")
        assert p.returncode == 0 and f"VOW LIVE {stage} PASS" in p.stdout
        assert not re.search(r"(?m)^(?:SCRIPT )?ERROR:", p.stdout), "fixture error"

    with TemporaryDirectory(prefix="lingguan-vow-") as base:
        root = Path(base)
        focus, spread, legacy = (root / n for n in ("focus", "spread", "legacy"))
        old = "d" * 32
        for xdg in (focus, spread, legacy):
            (xdg / "Lingguan").mkdir(parents=True)

        def paths(xdg: Path) -> tuple[Path, Path]:
            return (xdg / "Lingguan/lingguan-lineage-v1.txt", xdg / "Lingguan/lingguan-road-1.sav")

        life, road = paths(focus)
        initial_lineage=envelope(f"1|1|{old}")
        life.write_text(initial_lineage)
        start("focus", focus)
        assert life.read_text() == initial_lineage, "choosing spent or granted ash"
        before, first = road.read_bytes(), runid(road)
        start("resume", focus)
        assert before == road.read_bytes(), "resume unexpectedly rewrote the paid state"
        start("restart", focus)
        assert first != runid(road) and "opening_vow=" not in content(road), "restart carried selected vow"

        life, road = paths(spread)
        life.write_text(f"1|1|{old}")  # early, unwrapped lineage format
        start("spread", spread)
        selected = runid(road)
        # Model the real crash boundary: profile committed, checkpoint not retired.
        settled = envelope(f"1|4|{selected}")
        life.write_text(settled)
        start("settled", spread)
        assert selected != runid(road) and life.read_text() == settled, "stale run banked or overwritten"
        assert not Path(str(road) + ".prev").exists(), "stale backup survived retirement"

        life, road = paths(legacy)
        start("fresh", legacy)
        start_id = runid(road)
        assert "opening_vow=" not in content(road), "neutral run changed v1 format"
        life.write_text(envelope(f"1|1|{old}"))
        start("legacy", legacy)
        assert start_id == runid(road), "legacy checkpoint was replaced"
    print("VOW CROSS-PROCESS PASS 7 launches / old lineage + v1 road / stale settlement / explicit restart")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--engine", default=os.environ.get("GODOT_MONO"))
    options = cli.parse_args()
    if not options.engine:
        cli.error("set GODOT_MONO or provide --engine")
    suite(options.engine, Path(__file__).resolve().parents[1])
