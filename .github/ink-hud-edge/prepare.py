#!/usr/bin/env python3
"""Create a scratch exact-subtree run; branch and caller checkout remain read-only."""
import argparse, io, subprocess, tarfile
from pathlib import Path
p=argparse.ArgumentParser()
p.add_argument("repository",type=Path); p.add_argument("ref"); p.add_argument("scratch",type=Path); p.add_argument("--patch",type=Path)
a=p.parse_args()
assert not a.scratch.exists() and a.repository.resolve() not in a.scratch.resolve().parents
git=lambda *args: subprocess.check_output(["git","-C",str(a.repository.resolve()),*args])
inkhud="lingguan-ink/Code/InkHud.cs"
assert git("rev-parse",f"{a.ref}:{inkhud}").decode().strip()=="f46eab4ff7077bd64b0f0caf54b5140b585d0a04"
with tarfile.open(fileobj=io.BytesIO(git("archive","--format=tar",a.ref,"lingguan-ink")),mode="r:") as tar:
    tar.extractall(a.scratch,filter="data")
if a.patch:
    for check in (["--check"],[]):
        subprocess.run(["git","apply",*check,str(a.patch.resolve())],cwd=a.scratch,check=True)
src=a.scratch/"lingguan-ink"/"Code"
(src/"InkJourneyHudWitness.cs").write_bytes(Path(__file__).with_name("InkJourneyHudWitness.cs.txt").read_bytes())
game=src/"InkGame.cs"
text=game.read_text(encoding="utf-8")
for before,after in [
    ("        var userArgs = OS.GetCmdlineUserArgs();","\n        PrepareJourneyHudWitness(userArgs);"),
    ("        if (_growthPreview >= 0) frame = GrowthPreviewInput();","\n        if (_hwEnabled) frame = JourneyHudInput(ref dt);"),
    ("        _hud.Refresh();\n        if (_shot >= 0)",None),
]:
    assert text.count(before)==1,before
    if after is None: text=text.replace(before,"        _hud.Refresh();\n        ObserveJourneyHudWitness();\n        if (_shot >= 0)")
    else: text=text.replace(before,before+after)
game.write_text(text,encoding="utf-8")
print(git("rev-parse",a.ref).decode().strip(),a.scratch/"lingguan-ink")
