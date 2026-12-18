#!/usr/bin/env python3
"""Materialize an opt-in genuine-fight + fresh-journal review, never edit source."""
from pathlib import Path
import re
import shutil
import sys

source, dest, size = Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve(), sys.argv[3]
if size not in {"1280x720", "960x540"} or dest.exists():
    raise SystemExit("usage: prepare.py <lingguan-ink> <new scratch directory> <1280x720|960x540>")
dest.mkdir(parents=True)
shutil.copytree(source / "Code", dest / "Code", ignore=shutil.ignore_patterns("bin", "obj", ".godot"))
for name in ("Main.tscn", "LingguanInk.csproj", "LingguanInk.sln", "project.godot"):
    shutil.copy2(source / name, dest / name)
width, height = size.split("x")
project = dest / "project.godot"
text = project.read_text()
for key, value in (("width", width), ("height", height)):
    text, count = re.subn(rf"^window/size/window_{key}_override=\d+$",
                          f"window/size/window_{key}_override={value}", text, flags=re.M)
    if count != 1:
        raise SystemExit("missing disposable window override")
project.write_text(text)

def inject(p, old, new):
    text = p.read_text()
    if text.count(old) != 1:
        raise SystemExit(f"unverified anchor in {p.name}: {old!r}")
    p.write_text(text.replace(old, new))

code = dest / "Code"
game = code / "InkGame.cs"
inject(game, "            _growthPreview = 0;", "            _growthPreview = 0;\n            PrepareDraftJournalReview();")
inject(game, "        if (_shot >= 0) AdvanceShots();",
       "        if (_draftJournalReview) ObserveDraftJournalReview();\n        if (_shot >= 0) AdvanceShots();")
preview = code / "InkGrowthPreview.cs"
inject(preview, "if (_run.AcceptGrowth(offer.Rows[0]))",
       "if (_draftJournalReview ? ClickDraftReviewReward(offer.Rows[0]) : _run.AcceptGrowth(offer.Rows[0]))")
shutil.copyfile(Path(__file__).with_name("InkDraftJournalReview.cs.txt"), code / "InkDraftJournalReview.cs")
