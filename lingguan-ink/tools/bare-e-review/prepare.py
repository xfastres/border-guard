#!/usr/bin/env python3
"""Only edits a disposable project created by run.sh. Requires the exact R10 core option."""
from pathlib import Path
import sys
src=Path(sys.argv[1]).resolve()
from_dir=Path(__file__).resolve().parent
stamp=src/".bare-review-scratch"
if not stamp.is_file(): raise SystemExit("refusing to touch a working project")
game=src/"Code"/"InkGame.cs"
s=game.read_text()
if "CombatSimulation.BareFlightOption" not in s or not (src/"Code"/"InkBareFlight.cs").is_file():
    raise SystemExit("apply the audited four-file R10 core option to the source copy first")
def insert(within,extra):
    global s
    if s.count(within)!=1: raise SystemExit(f"capture hook drift: {within!r}")
    s=s.replace(within,within+"\n"+extra)
insert("        var userArgs = OS.GetCmdlineUserArgs();", """        if (System.Array.IndexOf(userArgs, "--ink-bare-e-raster") >= 0)
            PrepareBareFlightReview(userArgs);""")
insert("        if (view.X > 2f && view.Y > 2f) Sim.VisibleHalf = view * 0.5f;",
       "        if (_bareReviewReference != null) frame = BareFlightReviewInput(dt);")
insert("        _camera.GlobalPosition = Sim.World.CameraPos + Sim.World.ShakeOffset;",
       "        if (_bareReviewReference != null) ObserveBareFlightReview();")
game.write_text(s)
(src/"Code"/"InkBareFlightReview.cs").write_bytes((from_dir/"InkBareFlightReview.cs.txt").read_bytes())
