import hashlib,json,sys
from pathlib import Path
from PIL import Image, ImageChops
from math import hypot,tau,sin,cos
root=Path(sys.argv[1])
arms={s:{} for s in ("base-normal","candidate-normal","base-low","candidate-low")}
def need(cond,why):
    if not cond: raise RuntimeError(why)
def parse(a):
    d={"SHOT":{},"RAW":{}}
    for ln in (root/a/"engine.log").read_text().splitlines():
        if not ln.startswith("PX_"): continue
        k,s=ln[3:].split(" ",1);j=json.loads(s)
        if k in ("SHOT","RAW"):d[k][j.get("tick",j.get("t"))]=j
        else:d[k]=j
    return d
def red(p):r,g,b=p[:3];return r>=115 and r-max(g,b)>=34
def trans(v,m):return (m["o"][0]+m["x"][0]*v[0]+m["y"][0]*v[1],m["o"][1]+m["x"][1]*v[0]+m["y"][1]*v[1])
for a in arms:arms[a]=parse(a);need(arms[a].get("DONE",{}).get("actualNative"),f"{a}: native result missing")
done=[v["DONE"] for v in arms.values()]
need(len({d["pivot"] for d in done})==1 and len({d["sha"] for d in done})==1 and all(len(d["stills"])==5 for d in done),"gameplay state or original-frame roster split")
need(not done[0]["low"] and not done[1]["low"] and done[2]["low"] and done[3]["low"],"wrong Low VFX arms")
pivot=done[0]["pivot"]
receipt={"shared_pivot":pivot,"gameplay_sha":done[0]["sha"],"arms":{}}
for level in ("normal","low"):
    a,b=(arms[f"{k}-{level}"] for k in ("base","candidate"))
    keys=set(a["SHOT"])
    need(a["SHOT"]==b["SHOT"] and a["RAW"]==b["RAW"] and keys=={pivot+i for i in (-1,0,1,3,6)},f"{level}: contacts, warnings, camera or ticks changed")
    samples=[]
    for tick in sorted(keys):
        m=a["RAW"][tick];s=a["SHOT"][tick]
        prefix=f"t{tick:04d}.png"
        aa=root/f"base-{level}"/prefix;bb=root/f"candidate-{level}"/prefix
        with Image.open(aa) as fa, Image.open(bb) as fb:
            need(fa.size==fb.size==(1280,720) and fa.format==fb.format=="PNG","altered framebuffer")
            im,dm=fa.convert("RGB"),fb.convert("RGB")
        diff=ImageChops.difference(im,dm); bbox=diff.getbbox()
        corners=[trans(f["p"],m) for f in s["flashes"]]
        if bbox:
            for y in range(bbox[1],bbox[3]):
                for x in range(bbox[0],bbox[2]):
                    if max(diff.getpixel((x,y)))>6:
                        need(any(hypot(x-u,y-v)<=45 for u,v in corners),f"{level} t{tick}: visual delta escaped paid contacts")
        points=set()
        # Only measure real warning contours within ~20px of the newly paid contact.
        if tick==pivot:
            new=[trans(f["p"],m) for f in s["flashes"] if f["Age"]<=.02]
            for w in s["warnings"]:
                if w["Kind"]=="ring":
                    vec=[(w["a"][0]+w["R"]*cos(tau*i/600),w["a"][1]+w["R"]*sin(tau*i/600)) for i in range(600)]
                else:
                    p,q=w["a"],w["b"]
                    n=round(hypot(p[0]-q[0],p[1]-q[1]))+1
                    vec=[(p[0]+(q[0]-p[0])*i/n,p[1]+(q[1]-p[1])*i/n) for i in range(n+1)]
                for v in vec:
                    x,y=map(round,trans(v,m))
                    if 1<=x<1279 and 1<=y<719 and any(hypot(x-u,y-v)<=21 for u,v in new):points.add((x,y))
        old={(x,y) for x,y in points if any(red(im.getpixel((x+i,y+j))) for i in (-1,0,1) for j in (-1,0,1))}
        kept={(x,y) for x,y in old if any(red(dm.getpixel((x+i,y+j))) for i in (-1,0,1) for j in (-1,0,1))}
        if tick==pivot:
            need(len(old)>=10 and len(kept)>=.90*len(old),f"{level}: no genuine red contact or red outline dropped: {len(kept)}/{len(old)}")
            need(bbox,f"{level}: new artwork made no difference at the paid impact")
        samples.append({"tick":tick,"pixel_change_bounds":bbox,"red_samples":len(old),"red_retained":len(kept),"base_sha256":hashlib.sha256(aa.read_bytes()).hexdigest(),"candidate_sha256":hashlib.sha256(bb.read_bytes()).hexdigest()})
    receipt["arms"][level]=samples
(root/"receipt.json").write_text(json.dumps(receipt,indent=2)+"\n")
print("NATIVE PIXELFX MECHANICAL/PRESERVATION PASS; ART JUDGMENT PENDING")
