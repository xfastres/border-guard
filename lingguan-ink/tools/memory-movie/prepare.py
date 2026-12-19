#!/usr/bin/env python3
"""Create a clean scratch Godot project. Never edit the real source tree."""
import argparse
from pathlib import Path
import shutil

p = argparse.ArgumentParser()
p.add_argument("source", type=Path, help="existing lingguan-ink project")
p.add_argument("scratch", type=Path, help="new destination (outside source)")
a = p.parse_args()
source, target = a.source.resolve(strict=True), a.scratch.resolve()
if target.exists() or target == source or source in target.parents:
    raise SystemExit("scratch must be a new directory outside the source project")
if not (source / "project.godot").is_file():
    raise SystemExit("choose the lingguan-ink source directory")
f = source / "Code/InkGame.cs"
text = f.read_text(encoding="utf-8")
edits = [
    ('        var userArgs = OS.GetCmdlineUserArgs();',
     '\n        if (System.Array.IndexOf(userArgs, "--ink-memory-movie") >= 0) PrepareMemoryMovie();'),
    ('        if (_growthPreview >= 0) frame = GrowthPreviewInput();',
     '\n        if (_memoryMovie) frame = MemoryMovieFrame();'),
    ('        _journal?.Observe(Sim);',
     '\n        if (_memoryMovie) HearMemoryMovieFrame();'),
    ('        _hud.Refresh();\n        if (_shot >= 0)',
     '\n        if (_memoryMovie) ObserveMemoryMovieFrame();'),
]
for anchor, extra in edits:
    if text.count(anchor) != 1:
        raise SystemExit(f"scratch prep stopped: expected exactly one game hook: {anchor!r}")
    if 'if (_shot' in anchor:
        text = text.replace(anchor, '        _hud.Refresh();' + extra + '\n        if (_shot >= 0)')
    else:
        text = text.replace(anchor, anchor + extra)
controller = Path(__file__).with_name("InkMemoryMovie.cs.txt")
if not controller.is_file() or (source / "Code/InkMemoryMovie.cs").exists():
    raise SystemExit("missing controller, or source is already a review copy")
shutil.copytree(source, target, ignore=shutil.ignore_patterns(
    ".git", ".godot", "bin", "obj", "tools", "__pycache__", "ink-out"))
(target / "Code/InkGame.cs").write_text(text, encoding="utf-8")
shutil.copyfile(controller, target / "Code/InkMemoryMovie.cs")
print(target)
