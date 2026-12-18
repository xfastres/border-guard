#!/usr/bin/env python3
"""Require matching game trace and, in native mode, real original-size raster evidence."""
import json, math, sys
from pathlib import Path

out=Path(sys.argv[1])
size=sys.argv[2]
native=sys.argv[3]=="native"
width,height=map(int,size.split("x"))
expected=("short","in-reach","after-F")
def records(role):
    arm=out/role
    s=(arm/"game.log").read_text()
    assert "JOURNEY HUD EDGE PASS" in s,role
    points=[json.loads(l.split(" ",1)[1]) for l in s.splitlines() if l.startswith("JOURNEY_HUD_EDGE ")]
    assert tuple(x["key"] for x in points)==expected
    assert all(x["physical"]==[width,height] and x["raster"]==native for x in points)
    return arm,points

base,before=records("old")
candidate,after=records("fixed")
geom={"panel","hint","status","rightGutter"}
for a,b in zip(before,after):
    assert {k:v for k,v in a.items() if k not in geom}=={k:v for k,v in b.items() if k not in geom},(a["key"],"changed input, text or gameplay")
    assert abs(b["rightGutter"]-20)<.1,(b["key"],b["rightGutter"])
    for r in ("panel","hint","status"):
        assert abs((a[r][2]-a[r][0])-(b[r][2]-b[r][0]))<.02
    if a["key"]=="in-reach":
        assert a["rightGutter"]<0 and b["hint"][2] <= 1566.01
    elif a["key"]=="after-F": assert a==b,(a["key"],"returned short layout must stay unchanged")
    else: assert 0 <= b["rightGutter"]-a["rightGutter"] <= 2.01,(a["key"],"only an initial minimum-width sliver may shift")
result={"dimensions":[width,height], "native":native,"oldReach":before[1], "fixedReach":after[1]}
if native:
    from PIL import Image,ImageChops
    result["diff"]={}
    scale=width/1600
    for a,b in zip(before,after):
        key=a["key"]
        old=Image.open(base/(key+".png")).convert("RGB")
        fixed=Image.open(candidate/(key+".png")).convert("RGB")
        assert old.size==fixed.size==(width,height), "not original size"
        bbox=ImageChops.difference(old,fixed).getbbox()
        if key=="in-reach" or a["panel"]!=b["panel"]:
            assert bbox is not None
            x0,y0,x1,y1=bbox
            assert x0>=math.floor(min(a["panel"][0],b["panel"][0])*scale)-2
            assert y0>=math.floor(min(a["panel"][1],b["panel"][1])*scale)-2
            assert y1<=math.ceil(max(a["panel"][3],b["panel"][3])*scale)+2
            if key=="in-reach": assert x1==width, "should clear previously clipped panel from the rightmost column"
            # Style is nonclipping; right anchor also measured from real Control data.
            right=round(b["panel"][2]*scale)
            mid=round((b["panel"][1]+b["panel"][3])*.5*scale)
            assert max(fixed.getpixel((right-4,mid))) < 30
            assert fixed.getpixel((right-4,mid)) != fixed.getpixel((right+4,mid)), ("drawn edge absent",right,mid)
        else: assert bbox is None,(key,bbox,"ordinary short layout and frame must remain identical")
        result["diff"][key]=bbox
print(json.dumps(result,ensure_ascii=False,indent=2))
