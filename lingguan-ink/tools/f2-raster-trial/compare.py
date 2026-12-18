#!/usr/bin/env python3
"""Deterministic lossless raster screening. This is NOT FPS or art signoff."""
from array import array
from pathlib import Path
import argparse, csv, hashlib, json, math, struct, subprocess, sys

W,H=1280,720
ROSTER=("quiet-low","p050-full","p050-low","p100-full","p100-low","p200-full","p200-low")
SRC={"94efbb1c1c5ceca768356d64b32813be65f16ddf","86a3530e592ab9ed0e1843df97fb80558b8ecd76"}
PROP="b6d6c2346ba946253f8ed3fcd6b042fe776ea8be"

def die(msg):
    raise ValueError(msg)
def digest(a):
    return hashlib.sha256(a).hexdigest()
def rows(path):
    with path.open(newline='',encoding="utf-8") as f:
        return list(csv.reader(f))

def decode(p):
    with p.open("rb") as f:
        head=f.read(24)
    if head[:16]!=b'\x89PNG\r\n\x1a\n\x00\x00\x00\x0dIHDR' or struct.unpack('!II',head[16:])!=(W,H):
        die(f"{p.name} is not an unresized 1280x720 PNG")
    raw=subprocess.check_output(
        ["ffmpeg","-nostdin","-hide_banner","-loglevel","error","-threads","1",
         "-i",str(p),"-frames:v","1","-c:v","rawvideo","-pix_fmt","rgba","-threads","1","-f","rawvideo","pipe:1"])
    if len(raw)!=W*H*4:
        die(f"{p.name} decoded size mismatch")
    a=array('I');a.frombytes(raw)
    if sys.byteorder!='little':a.byteswap()
    return raw,a

def red(v):
    r,g,b=v&255,(v>>8)&255,(v>>16)&255
    return r>=122 and r-g>=32 and r-b>=23

def paper(v):
    rgb=v&255,(v>>8)&255,(v>>16)&255
    return min(rgb)>=135 and max(rgb)-min(rgb)<=62

def pale_contact(v):
    r,g,b=v&255,(v>>8)&255,(v>>16)&255
    return min(r,g,b)>=152 and max(r,g,b)-min(r,g,b)<=78

def armor(v):
    r,g,b=v&255,(v>>8)&255,(v>>16)&255
    return red(v) or paper(v) or (r>=158 and g>=75 and r-b>45 and g-b>18)

def polygon_samples(pts):
    x0=max(0,math.floor(min(x for x,y in pts)));x1=min(W,math.ceil(max(x for x,y in pts)))
    y0=max(0,math.floor(min(y for x,y in pts)));y1=min(H,math.ceil(max(y for x,y in pts)))
    for y in range(y0,y1):
        for x in range(x0,x1):
            px,py=x+.5,y+.5
            # Deliberate inset: compare robe pixels, not a neighboring spark just outside it.
            if point_inside(px,py,pts) and all(dist_line(px,py,a,b)>1 for a,b in zip(pts,pts[1:]+pts[:1])):
                yield y*W+x

def point_inside(x,y,poly):
    result=False
    for (ax,ay),(bx,by) in zip(poly,poly[1:]+poly[:1]):
        if (ay>y)!=(by>y) and x<(bx-ax)*(y-ay)/(by-ay)+ax:
            result=not result
    return result

def dist_line(x,y,a,b):
    ax,ay=a;bx,by=b
    dx,dy=bx-ax,by-ay
    l2=dx*dx+dy*dy
    t=0 if l2==0 else max(0,min(1,((x-ax)*dx+(y-ay)*dy)/l2))
    return math.hypot(x-ax-t*dx,y-ay-t*dy)

def stroke_samples(pts,r):
    result=set()
    for a,b in zip(pts,pts[1:]):
        for y in range(max(0,math.floor(min(a[1],b[1])-r)),min(H,math.ceil(max(a[1],b[1])+r))):
            for x in range(max(0,math.floor(min(a[0],b[0])-r)),min(W,math.ceil(max(a[0],b[0])+r))):
                if dist_line(x+.5,y+.5,a,b)<=r:result.add(y*W+x)
    return result

def halo_samples(pts):
    c,tip=pts;cx,cy=c;rr=math.dist(c,tip)
    if not 80<=rr<=250:die(f"unexpected Boss world-to-screen ring radius {rr}")
    # The actual red 40-point arc is approximated by chords, not a software trace circle.
    ring=[(cx+rr*math.cos(i*math.tau/39),cy+rr*math.sin(i*math.tau/39)) for i in range(40)]
    return stroke_samples(ring,1.7)

def raster_omitted(rectangles):
    masks=[[] for _ in range(H)]
    for x0,y0,x1,y1 in rectangles:
        if not (x0<=x1 and y0<=y1):die("non-monotone projected particle bounds")
        a,b=max(0,math.floor(x0)),min(W,math.ceil(x1))
        if not a<b:continue
        for y in range(max(0,math.floor(y0)),min(H,math.ceil(y1))):
            masks[y].append((a,b))
    out=[]
    for line in masks:
        pack=[]
        for a,b in sorted(line):
            if pack and a<=pack[-1][1]:
                pack[-1]=(pack[-1][0],max(pack[-1][1],b))
            else:pack.append((a,b))
        out.append(pack)
    return out

def differences(rawa,rawb,a,b,masks):
    changed,escaped=0,0
    if rawa==rawb:return 0,0
    for y,scan in enumerate(masks):
        s=y*W
        if rawa[s*4:(s+W)*4]==rawb[s*4:(s+W)*4]:continue
        n=0
        for x,(p,q) in enumerate(zip(a[s:s+W],b[s:s+W])):
            if p==q:continue
            changed+=1
            while n<len(scan) and x>=scan[n][1]:n+=1
            if n==len(scan) or x<scan[n][0]:escaped+=1
    return changed,escaped

def retain(a,b,samples,pred,minimum,ratio):
    src=[i for i in samples if pred(a[i])]
    kept=sum(pred(b[i]) for i in src)
    return dict(baseline=len(src),candidate=sum(pred(b[i]) for i in samples),
        original_positive_retained=kept,retained_fraction=round(kept/len(src),5) if src else None,
        passed=len(src)>=minimum and kept>=math.ceil(len(src)*ratio))

def main(argv=None):
    ap=argparse.ArgumentParser()
    ap.add_argument("off",type=Path);ap.add_argument("on",type=Path);ap.add_argument("metrics",type=Path)
    args=ap.parse_args(argv);a,b=args.off,args.on
    if args.metrics.exists():die("screening report already exists")
    ar=(a/"receipt.txt").read_text().splitlines();br=(b/"receipt.txt").read_text().splitlines()
    if len(ar)!=7 or len(br)!=7 or ar[:3]!=br[:3] or ar[5:]!=br[5:] or ar[0] not in SRC or ar[1]!=PROP:
        die("must be two independent captures from the pinned R4 source + proposal and same loaded assembly")
    if ar[3:5]!=["off","png"] or br[3:5]!=["on","png"] or ar[5].lower()=="headless" or ar[6]!="7":
        die("not a complete lossless rendered pair; trace-only and headless packets do not pass")
    if any(len(ar[2])!=64 or c not in "0123456789abcdef" for c in ar[2]):
        die("invalid managed DLL digest")
    for n in ("trace.csv","shots.csv","points.csv","omissions.csv"):
        if (a/n).read_bytes()!=(b/n).read_bytes():die(f"simulation or projected geometry diverged: {n}")
    for p in (a,b):
        if list(sorted(x.stem for x in p.glob("*.png")))!=sorted(ROSTER):
            die("missing or unexpected submitted PNG")
    shots=rows(a/"shots.csv")
    if tuple(x[0] for x in shots)!=ROSTER or any(len(x)!=12 for x in shots):
        die("shot roster/fields changed")
    locked=rows(Path(__file__).with_name("locked-shots.csv"))
    if [r[:2] for r in shots]!=locked:
        die("pixels were not observed at the preflight-pinned logic ticks")
    points,omitted={},{}
    for tag,kind,*v in rows(a/"points.csv"):
        if len(v)%2 or kind in points.get(tag,{}):die("duplicate or malformed protected glyph")
        values=list(map(float,v))
        points.setdefault(tag,{})[kind]=list(zip(values[::2],values[1::2]))
    for tag,*v in rows(a/"omissions.csv"):
        if len(v)!=4 or tag not in ROSTER:die("bad omission rectangle")
        omitted.setdefault(tag,[]).append(tuple(map(float,v)))

    result={}
    for tag,tick,actors,offered,removed,survivors,inks,sparks,kills,pattern,tleft,fresh in shots:
        tick,actors,offered,removed,survivors,inks,sparks,kills=map(int,(tick,actors,offered,removed,survivors,inks,sparks,kills))
        low=tag.endswith("-low");quiet=tag.startswith("quiet-")
        if quiet:
            if actors!=0 or offered>144:die("quiet draw-control is not quiet")
        elif actors!=int(tag[1:4]) or offered<180 or int(pattern)!=1 or float(tleft)<=.06 or not fresh or kills<1:
            die(f"{tag} is not its declared pressure/boss/critical checkpoint")
        boxes=omitted.get(tag,[])
        if len(boxes)!=removed or removed+survivors!=offered or inks+sparks!=survivors:
            die("particle budget receipt inconsistent")
        ra,pa=decode(a/(tag+".png"));rb,pb=decode(b/(tag+".png"))
        count,outside=differences(ra,rb,pa,pb,raster_omitted(boxes))
        r=dict(tick=tick,actors=actors,particles_off=offered,particles_on=survivors,
               omitted_particles=removed,changed_pixels=count,outside_omitted_footprints=outside,
               rendered_pixel_sha=[digest(ra),digest(rb)],checks={})
        checks=r["checks"]
        if not low or quiet:
            checks["exact_pixel_equality"]=count==0 and removed==0
        else:
            checks["visible_localized_reduction"]=count>=30 and outside==0 and survivors==144 and removed>=36
        if not quiet:
            pts=points[tag]
            if set(pts)!={"coat","hero","armor","ring","crit"} or any(not -50<=x<=W+50 or not -50<=y<=H+50 for x,y in pts["hero"]):
                die("protected geometry is missing or misregistered")
            probes=dict(
                warning_edge=retain(pa,pb,halo_samples(pts["ring"]),red,120,.97),
                hero_coat=retain(pa,pb,list(polygon_samples(pts["coat"])),paper,24,.86),
                boss_contour=retain(pa,pb,stroke_samples(pts["armor"],1.35),armor,32,.86),
                critical_cut=retain(pa,pb,stroke_samples(pts["crit"],1.15),pale_contact,10,.83),
            )
            r["protected_pixels"]=probes
            checks.update({k:m["passed"] for k,m in probes.items()})
        result[tag]=r
    success=all(all(r["checks"].values()) for r in result.values())
    output=dict(screening_pass=success,source=ar[0],proposal=ar[1],loaded_assembly_sha256=ar[2],display=ar[5],
                trace_sha256=digest((a/"trace.csv").read_bytes()),roster=result,
                evidence="Direct same-build framebuffer pixels with analytic masks. This detects loss of legibility signals, not human art approval, native presentation or hardware timing.")
    args.metrics.write_text(json.dumps(output,indent=2)+"\n")
    for tag,r in result.items():print(tag,"off/on",r["particles_off"],r["particles_on"],"changed/outside",r["changed_pixels"],r["outside_omitted_footprints"],r["checks"])
    print("INK F2 LOSSLESS", "SCREENING PASS; REVIEW THE RAW PAIRS" if success else "RED; DO NOT INTEGRATE")
    return 0 if success else 3

if __name__=="__main__":
    try: sys.exit(main())
    except (OSError,ValueError,KeyError,subprocess.CalledProcessError) as e:
        print("INK F2 LOSSLESS RED:",e,file=sys.stderr);sys.exit(3)
