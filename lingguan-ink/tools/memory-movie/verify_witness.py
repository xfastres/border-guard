#!/usr/bin/env python3
"""Fail on missing proof, not merely on a nonzero game process exit."""
import argparse
import csv
import re
from pathlib import Path

p = argparse.ArgumentParser()
p.add_argument("frames", type=Path)
p.add_argument("log", type=Path)
a = p.parse_args()
log = a.log.read_text(encoding="utf-8")
def need(condition, why):
    if not condition:
        raise SystemExit("MEMORY WITNESS FAILED: " + why)

need(not re.search(r"^(ERROR:|SCRIPT ERROR:|FATAL:|Unhandled exception)", log, re.M), "engine emitted an error")
earned = [tuple(map(int, m)) for m in re.findall(r"^MEMORY MOVIE earned=(\d+) ticks=(\d+) kills=(\d+)", log, re.M)]
need([x[0] for x in earned] == [1, 2, 3] and 0 < earned[0][1] < earned[1][1] < earned[2][1]
     and 0 < earned[0][2] <= earned[1][2] <= earned[2][2], "three sand were not earned before rolling")
start = re.search(r"^MEMORY MOVIE start seed=(\d+) ticks=(\d+) hidden=(\d+) xp=([0-9.]+) kills=(\d+) sand=3", log, re.M)
need(start and int(start[2]) >= earned[-1][1], "initial visible frame did not follow organic preroll")
rows = list(csv.DictReader(a.frames.open(encoding="utf-8"), delimiter="\t"))
need([int(x["frame"]) for x in rows] == list(range(1, 901)), "frame numbers not contiguous from 1 to 900")
ticks = [int(x["ticks"]) for x in rows]
need(min(ticks) >= int(start[2]) and all(0 <= b-a <= 1 for a,b in zip(ticks,ticks[1:])), "battle clock jumped")
buy = re.search(r"^MEMORY MOVIE paid frame=(\d+) ticks=(\d+) sand=3->0 intent=([0-9.]+)->([0-9.]+) xpOrb=12(?:\.0+)? ", log, re.M)
drop = re.search(r"^MEMORY MOVIE collected frame=(\d+) ticks=(\d+) totalXP=([0-9.]+)->([0-9.]+)", log, re.M)
need(buy and drop, "no paid key or ordinary pickup")
pay, collect = int(buy[1]), int(drop[1])
need(132 <= pay < collect < 900 and 12 <= float(buy[4])-float(buy[3]) <= 45.01, "no clear, valid intent change")
need(float(drop[4])-float(drop[3]) >= 11.99, "ordinary XP never reached the player")
before = rows[:pay-1]
paid = rows[pay-1]
collected = rows[collect-1]
need(all(x["sand"] == "3" and x["claimed"] == "False" for x in before), "site paid before visible deliberate key")
need(paid["sand"] == "0" and paid["claimed"] == "True" and paid["near"] == "True" and paid["marker"] == "True" 
     and paid["xp_orb_live"] == "True", "no on-camera paid orb and intent")
need(collected["xp_orb_live"] == "False" and collected["claimed"] == "True", "did not gather the actual orb")
need("灵砂 3→0" in paid["hint"] and "剑意 +45" in paid["hint"],
     "debit receipt not visible in the paid player's HUD")

compass = [r for r in before if r["marker"] == "True" and r["near"]=="False" and "残简" in r["hint"]]
offers = [r for r in before if r["marker"] == "True" and r["near"]=="True" and "F 收拢灵魄" in r["hint"]
          and "Shift+F" in r["hint"] and "砂→剑意" in r["hint"]]
need(len(compass) >= 10 and len(offers) >= 60, "insufficient compass or readable offer frames")
need(max(float(r["hint_width"]) for r in compass + offers) <= 284, "witnessed area text overflows")
end = re.search(r"^MEMORY MOVIE finish frames=900 pass=True .*?chime=1 afterQ=(\d+)", log, re.M)
need(end, "clip finish/sound gate")
print(f"MEMORY WITNESS PASS seed={start[1]} frames=900 shutter={ticks[0]}..{ticks[-1]} "
      f"compass={len(compass)} hint={len(offers)} widest={max(float(r['hint_width']) for r in compass + offers):.1f}/284 "
      f"paid={pay} collected={collect} afterQ={end[1]}")
