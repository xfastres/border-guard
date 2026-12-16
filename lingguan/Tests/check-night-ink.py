"""Pair complete --snow-campaign --campaign-tape logs (ordinary / --low-fx --no-numbers).
Checks C# receipts and playback selection, not image quality, hearing or native FPS.
Usage: python3 Tests/check-night-ink.py full.log low.log
"""
import argparse
import collections
import hashlib
from pathlib import Path
import re


def require(test, message):
    if not test:
        raise ValueError(message)


def read(path, low):
    log = path.read_text(encoding="utf-8", errors="replace")
    require(not re.search(r"(?m)^(ERROR:|SCRIPT ERROR:|Exception:)", log), f"engine error: {path}")
    rows = [s for s in log.splitlines() if s.startswith((
        "STEEL ", "DANGER ", "OMEN ", "RAIN-HIT ", "NIGHT t=", "CAMPAIGN t=",
        "PILGRIM ", "RIFT t=", "TIDE t="))]
    require(sum(s.startswith("PILGRIM ") and "won=True finished=True battle=10" in s
                for s in rows) == 1, f"need one completed win: {path}")
    marks = re.findall(r"NIGHT-VFX kind=(\w+) school=(-?\d+) low=(\w+) t=(\d+)", log)
    sounds = re.findall(r"NIGHT-AUDIO (\w+) (\w+) take=(\d+) t=(\d+)", log)
    require(all(flag == str(low) for _, _, flag, _ in marks), f"incorrect FX flag: {path}")
    by_tick = collections.defaultdict(list)
    for kind, _, _, tick in marks:
        by_tick[kind].append(tick)
    paid = re.findall(r"NIGHT t=(\d+) cue=(Light|Heavy) ", log)
    require(by_tick["cut"] and by_tick["cut"] == [t for t, _ in paid], "orphan / lost hit")
    require(len(by_tick["clear"]) == 10 and len(by_tick["phase"]) == 1,
            "lost encounter ending or phase change")
    require(by_tick["critical"] and set(by_tick["critical"]) <= set(by_tick["cut"]),
            "missing or unearned counter accent")
    heavy = {t for t, style in paid if style == "Heavy"}
    require(by_tick["crest"] and set(by_tick["crest"]) <= heavy, "crest on a miss")
    require(by_tick["ultimate"] == re.findall(r"NIGHT t=(\d+) W\d+ .*?slot=Ultimate ", log),
            "orphan / lost ultimate")
    contact = [t for lane, _, _, t in sounds if lane == "contact"]
    require(contact == list(dict.fromkeys(t for t, _ in paid)), "extra or missing contact voice")
    previous = {}
    for lane, key, take, tick in sounds:
        require(0 <= int(take) < 4 and previous.get((lane, key)) != take, f"bad take {tick}")
        previous[lane, key] = take
    return rows, [(k, school, t) for k, school, _, t in marks], sounds


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("full", type=Path)
    parser.add_argument("low", type=Path)
    args = parser.parse_args()
    rows, cues, voices = read(args.full, False)
    other, silent, takes = read(args.low, True)
    require(rows == other, "battle outcome / timing changed with FX quality")
    require(cues == silent and voices == takes, "event routing changed with FX quality")
    digest = hashlib.sha256("\n".join(rows).encode()).hexdigest()
    print(f"SNOW INK PASS events={len(rows)} hash={digest} cues={len(cues)} takes={len(voices)}")


if __name__ == "__main__":
    main()
