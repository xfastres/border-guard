#!/usr/bin/env python3
import argparse
from pathlib import Path
def main():
    p=argparse.ArgumentParser()
    p.add_argument("project",type=Path)
    a=p.parse_args()
    code=a.project/"Code"
    q=code/"InkGame.cs"
    s=q.read_text()
    anchors=[
        ("        var userArgs = OS.GetCmdlineUserArgs();","        PixelFxBegin(userArgs);"),
        ("        if (_growthPreview >= 0) frame = GrowthPreviewInput();","        if (_pxLive) frame=MovieHand(_run);"),
        ("        _journal?.Observe(Sim);","        if (_pxLive) { Sim.World.AudioEvents.Clear(); PixelFxAfter(); }"),
    ]
    for a,b in anchors:
        if s.count(a)!=1: raise SystemExit(f"snapshot anchor drifted: {a}")
        s=s.replace(a,a+"\n"+b)
    r=code/"InkPixelFxProbe.cs"
    if r.exists(): raise SystemExit("refusing existing probe file")
    r.write_bytes(Path(__file__).with_name("InkPixelFxProbe.cs.txt").read_bytes())
    q.write_text(s)
if __name__=="__main__": main()
