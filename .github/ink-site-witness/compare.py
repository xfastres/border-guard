#!/usr/bin/env python3
"""Verify exact matched input/scene control and (only on graphical runs) real pixels."""
import hashlib, json, math, sys
from pathlib import Path

out=Path(sys.argv[1])
size_text=sys.argv[2] if len(sys.argv)>2 else "1280x720"
assert size_text in ("1280x720","960x540"),size_text
size=tuple(map(int,size_text.split("x")))
tags={
    "walk":("spawn-lamp","reachable-memory","after-claim"),
    "warning":("warning-before","warning-onset"),
}
expected_ticks={"spawn-lamp":0,"reachable-memory":30,"after-claim":31,"warning-before":1199,"warning-onset":1200}
receipt={"patchSha256":"912b10ab036fb28ccc8b57b0db0c8806d42ec5d51f5a61f01311e2090b19137d",
         "exactProjectTree":"968a3cad4a21feda5301d88da7834720e41b5fcf","size":size,"arms":{},"pixels":{}}
ras=[]
pairs=[]
frames={}
for mode,steps in tags.items():
    arms=[]
    for state in ["off","on"]:
        run=out/f"{mode}-{state}"
        log=(run/"game.log").read_text(encoding="utf-8")
        assert "R9 SITE WITNESS PASS mode="+mode in log and "\nERROR:" not in log,run
        records={rec["key"]:rec for line in log.splitlines() if line.startswith("R9_SITE_FRAME ")
            for rec in [json.loads(line.removeprefix("R9_SITE_FRAME "))]}
        assert tuple(records)==steps
        for key,d in records.items():
            assert (d["t"]==expected_ticks[key] and d["enabled"]==(state=="on")
                    and tuple(d["physical"])==size),d
            ras.append(d["raster"])
        names={p.name for p in run.glob("*.png")}
        assert names==({n+".png" for n in records} if records[steps[0]]["raster"] else set()),(run,names)
        label=f"{mode}-{state}"
        receipt["arms"][label]={"logSHA256":hashlib.sha256((run/"game.log").read_bytes()).hexdigest(),"frames":records}
        arms.append(records)
    for key in steps:
        off,on=arms[0][key],arms[1][key]
        assert {k:v for k,v in off.items() if k not in ("enabled","tag")}=={k:v for k,v in on.items() if k not in ("enabled","tag")},(off,on)
        positive=key in ("reachable-memory","warning-before")
        assert off["tag"] is None and on["tag"]==("[F] 收魄" if positive else None)
        pairs.append((mode,key,positive,on["tagRect"]))
        frames[key]=on
assert len(set(ras))==1,"do not compare trace records with raster records"
assert not frames["spawn-lamp"]["valid"] and not frames["spawn-lamp"]["claimed"] and math.hypot(*frames["spawn-lamp"]["lamp"])<108
assert frames["reachable-memory"]["valid"] and not frames["reachable-memory"]["claimed"]
assert frames["after-claim"]["claimed"] and not frames["after-claim"]["valid"] and frames["after-claim"]["orbs"]==[12]
a,b=frames["warning-before"],frames["warning-onset"]
assert a["valid"] and b["valid"] and not a["claimed"] and not b["claimed"] and a["warning"] is None
assert b["warning"]["Start"]==1200 and b["warning"]["Impact"]==1283 and b["warning"]["crossesTag"]
receipt["raster"]=ras[0]
if ras[0]:
    from PIL import Image,ImageChops
    for mode,key,positive,roi in pairs:
        offpath=out/f"{mode}-off"/(key+".png")
        onpath=out/f"{mode}-on"/(key+".png")
        off=Image.open(offpath).convert("RGB");on=Image.open(onpath).convert("RGB")
        assert off.size==on.size==size,(off.size,on.size,size)
        painted=ImageChops.difference(off,on).getbbox()
        if positive:
            assert painted is not None
            # Only the tag's strict projected rectangle + 2 px for its AA outline.
            (x0,y0),(x1,y1)=roi
            actual=(math.floor(x0)-2,math.floor(y0)-2,math.ceil(x1)+2,math.ceil(y1)+2)
            assert actual[0]<=painted[0]<painted[2]<=actual[2] and actual[1]<=painted[1]<painted[3]<=actual[3],(painted,actual)
        else:
            assert painted is None,("hidden tag arm changed actual scene pixels",key,painted)
        receipt["pixels"][key]={"changedBBox":painted,"off":hashlib.sha256(offpath.read_bytes()).hexdigest(),
                                "on":hashlib.sha256(onpath.read_bytes()).hexdigest()}
receipt["scope"]="raw engine screenshots plus exact game trace" if ras[0] else "headless exact trace and geometry only; no screenshots"
print(json.dumps(receipt,ensure_ascii=False,indent=2))
