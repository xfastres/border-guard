#!/usr/bin/env python3
"""Source-only combined Wind diagnostic. No remote/CI/package/export or synthetic frames."""
import argparse, hashlib, io, json, os, re, subprocess, tarfile, tempfile
from math import cos,hypot,sin,tau
from pathlib import Path
from xml.etree import ElementTree as ET
from PIL import Image
from check_gate import need_natural_cross, require, verify_side

HERE=Path(__file__).resolve().parent
LOCAL="5edfea578db0e5758ca5917c7767690288b7d4ef"
REMOTE="b126aff2a77120cf98ef081e70f402e83d371758"
TREE="5d15cba3d68d5a1bf0b5202eed6a0e5dc87a6093"
ENGINE="4.7.2.stable.mono.official.ed1daf0bf"
STROKE="5d3253f7a0fbdb9a3d74da768a3a863710b3dbf97f1dced5137f457d3cbbe206"
PATCHES=["ready-hold-default-off.patch","confirm-fourth-opt-in.patch"]
R16_PATCH="r16-independent-paid-pair.patch"
MECHANICS={
    "ready-hold-default-off.patch":"968a14015682b98e3a68d64b1a55a2403c56051e524ab4b753b24acc183f96c0",
    "confirm-fourth-opt-in.patch":"972cf3be603173200e00118fdde349e24065b8609c5551d40b53fcdb50aa8a36",
    "compose-wind.py":"9223b49499b1acd8a31b8601e6097ec0238604c0376559fe5821a13bec2f361d",
    "R11Probe.cs.txt":"6cee4f18e319a5eae7a715a63c15770def9f4c921514256f4de06f12344327fe",
    R16_PATCH:"511524ce9570fe41ee4dc758f9590d8a15717675f59c4040acb95c6fb7b68bea"}
def sha(b):return hashlib.sha256(b).hexdigest()
def git(repo,*args):return subprocess.check_output(["git","-C",str(repo),*args])

def prepare(repo,selector,stage,old_lease):
    ref=git(repo,"rev-parse","--verify",selector+"^{commit}").decode().strip()
    require(ref in (REMOTE,LOCAL),"wrong pre-combination checkout")
    require(git(repo,"rev-parse",ref+":lingguan-ink").decode().strip()==TREE,"wrong exact project tree for trial")
    payload=git(repo,"archive","--format=tar",ref,"lingguan-ink")
    with tarfile.open(fileobj=io.BytesIO(payload),mode="r:") as t:
        require(all(m.isfile() or m.isdir() for m in t.getmembers()),"archive includes nonregular source paths")
        t.extractall(stage,filter="data")
    scoped=git(repo,"ls-tree","-rz",ref,"--","lingguan-ink").split(b"\0")
    count=0
    for r in (x for x in scoped if x):
        info,path=r.split(b"\t",1)
        path=stage/path.decode("utf-8")
        bytes_=path.read_bytes()
        require(path.is_file() and not path.is_symlink() and
            hashlib.sha1(f"blob {len(bytes_)}\0".encode()+bytes_).hexdigest()==info.split()[2].decode(),
            "archive blob changed: "+str(path));count+=1
    for name,digest in MECHANICS.items():
        require(sha((HERE/name).read_bytes())==digest,"mechanics proof ingredient changed: "+name)
    for p in PATCHES:subprocess.run(["git","apply",str(HERE/p)],check=True,cwd=stage)
    project=stage/"lingguan-ink";code=project/"Code"
    subprocess.run(["python3",str(HERE/"compose-wind.py"),str(project),str(HERE/"R11Probe.cs.txt")],check=True)
    if not old_lease:subprocess.run(["git","apply",str(HERE/R16_PATCH)],check=True,cwd=stage)
    art=HERE/"InkWindAshLayer.cs.txt"
    require(sha(art.read_bytes())==STROKE,"reviewed original ash hash changed")
    (code/"InkWindAshLayer.cs").write_bytes(art.read_bytes())
    old=(project/"tools/ward-movie/InkWardMovie.cs.txt").read_text()
    start="    private static InputFrame MovieHand("
    end="    private void PrepareWardMovie()"
    require(old.count(start)==old.count(end)==1,"missing unchanged real steering")
    hand=old[old.index(start):old.index(end)].rstrip()
    define="" if old_lease else "#define R16_PAID_WIND"+chr(10)
    (code/"InkCombinedNative.cs").write_text(define+(HERE/"InkCombinedNative.cs.txt").read_text().replace("    /* EXACT_MOVIE_HAND */",hand))
    def replace(name,old,new):
        p=code/name;before=p.read_text()
        require(before.count(old)==1,"disposable fixture source anchor moved "+name)
        p.write_text(before.replace(old,new))
    for anchor,new in [
        ("        var userArgs = OS.GetCmdlineUserArgs();","        R15Begin(userArgs);"),
        ("        if (_growthPreview >= 0) frame = GrowthPreviewInput();","        if (_r15Live) frame=R15Frame();"),
        ("        Sim.Step(dt, frame);","        if (_r15Live) R15PostStep();")]:
        replace("InkGame.cs",anchor,anchor+"\n"+new)
    replace("InkVfxRenderer.cs","    private CombatWorld? _world;","    private CombatWorld? _world;\n    internal InkWindAshLayer? R11Read;")
    replace("InkVfxRenderer.cs","            DrawCrescentWave(_world.Waves[i]);",
            "            if(R11Read?.Owns(_world.Waves[i])!=true)DrawCrescentWave(_world.Waves[i]);")
    return project,ref,count,sha(hand.encode())

def log_rows(path,key):
    token="R15_"+key+" "
    return [json.loads(l[len(token):]) for l in path.read_text().splitlines() if l.startswith(token)]

def project_pt(mat,p):
    return tuple(mat["o"][i]+mat["x"][i]*p[0]+mat["y"][i]*p[1] for i in (0,1))

# Same physical warning points witnessed by R18, not claimed as this new artwork's points.
LEGACY_RED={3302:(-957.07056,-949.5291),3307:(-880.07196,-925.52124)}

def red_probes(shot,mat,legacy=None):
    near=[]
    warnings=shot["warnings"] if legacy is not None else shot["crossing"]
    if legacy is not None:
        require(any(e["id"]==145 for e in warnings),"locked real warning #145 absent")
    for e in warnings:
        shape=[]
        x,y=e["pos"]
        if e["kind"]=="Brute":
            shape.extend((x+128*cos(tau*i/144),y+128*sin(tau*i/144)) for i in range(144))
        else:
            dx,dy=(e["aim"][i]-e["pos"][i] for i in (0,1))
            n=hypot(dx,dy)
            if n==0:continue
            dx,dy=dx/n,dy/n
            shape.extend((x+dx*t-18*dy*side,y+dy*t+18*dx*side) for t in range(0,241,3) for side in (-1,1))
            shape.extend((x+dx*t-dy*side,y+dy*t+dx*side) for t in (0,240) for side in range(-18,19,3))
        if legacy is not None and e["id"]!=145:continue
        qx,qy=legacy if legacy is not None else e["at"]
        near.extend(project_pt(mat,(px,py)) for px,py in shape if hypot(px-qx,py-qy)<=12)
    return {(round(x),round(y)) for x,y in near if 3<=x<1277 and 3<=y<717}

def strong_red(path,points):
    with Image.open(path) as raw:
        im=raw.convert("RGB")
        return {(x,y) for x,y in points if any(r>=130 and r-max(g,b)>=33
             for r,g,b in im.crop((x-1,y-1,x+2,y+2)).getdata())}

def arm_receipt(out,arm,trace,pivot):
    log=out/(arm+".log")
    order=log_rows(log,"ORDER");done=log_rows(log,"DONE")
    require(len(order)==len(done)==1 and order[0]["t"]==pivot and order[0]["charge"],"real order missing")
    r=done[0]|done[0]["data"];r.pop("data")
    r["shots"]={s["t"]:s for s in log_rows(log,"SHOT")}
    r["mat"]={m["t"]:m for m in log_rows(log,"RAW")}
    imgs={int(p.stem[1:]):p for p in (out/arm).glob("t*.png")}

    require(r["mute"] and not r["numbers"],"actual mute or numbers gate failed")
    if arm=="normal":
        require(set(r["shots"])==set(range(pivot,pivot+20)),"not 20 sequential real frames")
    else:
        require({pivot+1,pivot+6,pivot+7,pivot+15}<=set(r["shots"]) and len(r["shots"])<=6,"matched still roster invalid")
    require(r["raster"]!=trace,"unapproved placeholder raster")
    if trace: require(not imgs and not r["mat"] and not r["pixels"],"headless cannot produce PNG receipts")
    else:
        require(set(imgs)==set(r["mat"])==set(r["shots"])==set(r["pixels"]),"native frames roster mismatch")
        for p in imgs.values():
            with Image.open(p) as img:
                require(img.size==(1280,720) and img.format=="PNG","nonoriginal pixels")
                img.verify()
    r["png_sha"]={t:sha(p.read_bytes()) for t,p in imgs.items()}
    if arm=="light":
        require(r["launch"]==-1 and r["tag_start"]==-1 and not r["paid_heavy"] and not r["living_ids"] and not r["fatal_ids"],
                "no-K control generated fake gather/wind")
    else:
        r["qualification"]=need_natural_cross(r,trace)
    return r

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("repo",type=Path);p.add_argument("out",type=Path)
    p.add_argument("--ref",default=LOCAL);p.add_argument("--trace-only",action="store_true")
    p.add_argument("--old-lease-control",action="store_true",help="obsolete R14 diagnostic; headless only")
    a=p.parse_args()
    out=a.out.resolve();repo=a.repo.resolve(strict=True)
    require(not out.exists() and repo!=out and repo not in out.parents,"fresh isolated receipt directory required")
    require(not a.old_lease_control or a.trace_only,"former R14 rule is never a native handoff")
    require(a.trace_only or os.environ.get("DISPLAY"),"no display; explicitly request trace-only instead (no native PNG claim)")
    godot=os.environ["GODOT_MONO"];dotnet=os.environ["DOTNET_EXE"];feed=Path(os.environ["GODOT_FEED"])
    require(feed.is_dir() and subprocess.check_output([godot,"--version"],text=True).strip()==ENGINE,"wrong pinned Godot version or SDK feed")
    versions=[x.split()[0] for x in subprocess.check_output([dotnet,"--list-sdks"],text=True).splitlines() if re.match(r"^8\.0\.\d+\s",x)]
    require(bool(versions),"pinned project SDK needs .NET 8")
    sdk=max(versions,key=lambda v:tuple(map(int,v.split("."))))
    out.mkdir(parents=True)
    with tempfile.TemporaryDirectory(prefix="ink-r15-source-",dir="/tmp") as work:
        work=Path(work);pr,ref,blobs,hand=prepare(repo,a.ref,work/"source",a.old_lease_control)
        (pr/"global.json").write_text(json.dumps({"sdk":{"version":sdk,"rollForward":"disable"}}))
        # MSBuild resolves Godot.NET.Sdk before restore's --source is consulted.
        # Make the official bundled feed visible to that resolver, only in this disposable root.
        nuget=ET.Element("configuration")
        sources=ET.SubElement(nuget,"packageSources")
        ET.SubElement(sources,"clear")
        ET.SubElement(sources,"add",key="godot-bundled",value=str(feed.resolve()))
        ET.ElementTree(nuget).write(pr/"NuGet.Config",encoding="utf-8",xml_declaration=True)
        isolated={**os.environ,"DOTNET_CLI_HOME":str(work/"dotnet-home"),"NUGET_PACKAGES":str(work/"nuget"),
                  "NUGET_HTTP_CACHE_PATH":str(work/"nuget-http")}
        require(subprocess.check_output([dotnet,"--version"],cwd=pr,env=isolated,text=True).strip()==sdk,"actual SDK not pinned")
        def run(cmd,key,updates=None):
            prefix=work/key
            env={**isolated,"XDG_DATA_HOME":str(prefix/"data"),"XDG_CONFIG_HOME":str(prefix/"config"),
                 "XDG_CACHE_HOME":str(prefix/"cache"), **(updates or {})}
            with (out/(key+".log")).open("wb") as f:
                subprocess.run(cmd,cwd=pr,env=env,stdout=f,stderr=subprocess.STDOUT,timeout=155,check=True)
            errors=(out/(key+".log")).read_text().splitlines()
            require(not any(l.startswith(("ERROR:","SCRIPT ERROR:","FATAL:")) for l in errors),"scene error; see "+key+".log")
        run([dotnet,"build","LingguanInk.csproj","--source",str(feed.resolve()),"--disable-build-servers","-p:NuGetAudit=false"],"build")
        run([godot,"--headless","--audio-driver","Dummy","--path",str(pr),"--import"],"import")
        dll=pr/".godot/mono/temp/bin/Debug/LingguanInk.dll";dll_sha=sha(dll.read_bytes())
        scene=[godot,"--audio-driver","Dummy","--path",str(pr),"--resolution","1280x720","--fixed-fps","60","--quit-after","90","--","--ink-r15-combined"]
        run([scene[0],"--headless",*scene[1:]],"discover",{"INK_R15_ARM":"discover"})
        slots=log_rows(out/"discover.log","SLOTS")
        branches=[r|r["data"] for r in log_rows(out/"discover.log","BRANCH")]
        require(len(slots)==1,"no natural selection observation")
        selected=next((r for r in branches if r["pass"]),None)
        summary={"discovery":slots[0],"first_ordinary_order":next((r for r in branches if r["mode"]=="ordinary"),None),
            "old_expiry_control":log_rows(out/"discover.log","EXPIRED"),"selected":selected,"evaluated":len(branches)}
        (out/"selection.json").write_text(json.dumps(summary,indent=2)+chr(10))
        require(selected is not None,"bounded natural corridor, including optional real directed input, has no actual paired cast/red cross; no native pixels")
        pivot=selected["order"];aim_mode=selected["mode"]
        require([b["order"] for b in branches if b["mode"]==aim_mode]==[k for k in slots[0][aim_mode] if k<=pivot],"a natural ready order was skipped")
        if aim_mode=="directed":
            require([b["order"] for b in branches if b["mode"]=="ordinary"]==slots[0]["ordinary"] and
                all(not b["pass"] for b in branches if b["mode"]=="ordinary") and selected["target"]>0 and selected["target_red"],
                "did not exhaust same-aim control first, or actual target/lane missing")
        receipt={"checkout":ref,"tree":TREE,"source_blobs":blobs,"unchanged_MovieHand_sha":hand,"Godot":ENGINE,"SDK":sdk,
            "DLL_sha":dll_sha,"stroke_sha":STROKE,"paid_pair_patch":None if a.old_lease_control else MECHANICS[R16_PATCH],"selection":summary,"mode":"headless trace only; zero PNGs" if a.trace_only else
            "true native PNGs; perceptual acceptance pending","arms":{}}
        arms=["normal","low","bare","light"] if a.trace_only else ["normal","low","bare"]
        driver=["--headless"] if a.trace_only else ["--display-driver","x11","--rendering-method","gl_compatibility"]
        for arm in arms:
            (out/arm).mkdir()
            run([scene[0],*driver,*scene[1:]],arm,{"INK_R15_ARM":arm,"INK_R15_OUT":str(out/arm),"INK_R15_PIVOT":str(pivot),
                "INK_R15_MODE":"trace" if a.trace_only else "raster","INK_R15_AIM":aim_mode})
            require(sha(dll.read_bytes())==dll_sha,"arm did not share one assembly")
            receipt["arms"][arm]=arm_receipt(out,arm,a.trace_only,pivot)
            order=log_rows(out/(arm+".log"),"ORDER")[0]
            require(order["aimMode"]==aim_mode and order["target"]==selected["target"] and order["target_red"]==selected["target_red"],
                "direction or actual red warning changed over matched arms")
        n,l,b=[receipt["arms"][a] for a in ["normal","low","bare"]]
        require(n["path"]==l["path"]==b["path"] and len({r["branch_match"] for r in receipt["arms"].values()})==1,
                "core schedule or matched camera/hero/foe path changed with graphics")
        require(n["cross_ticks"]==selected["cross_ticks"],"headless selector and the actual rendered Main path differ")

        real=n["cross_ticks"]
        first=real[0]
        late=next((t for t in real if t>3304),None)
        require(pivot==3301 and aim_mode=="ordinary" and n["launch"]==3302 and selected["prior_heavy"]==0 and
                first<=3307 and late is not None and late<=3316,"exact natural input or actual dust crossing changed")
        receipt["ash_probe_times"]=sorted({first,late})
        def red_at(t,legacy=None):
            a_mat=n["mat"][t];b_mat=b["mat"][t]
            ss=n["shots"][t];bs=b["shots"][t]
            points=red_probes(ss,a_mat,legacy)
            n_red=strong_red(out/"normal"/f"t{t}.png",points)
            b_red=strong_red(out/"bare"/f"t{t}.png",points)
            l_red=strong_red(out/"low"/f"t{t}.png",red_probes(l["shots"][t],l["mat"][t],legacy))
            rect=lambda m:tuple(m[k] for k in ("x","y","o","camera"))
            counts={"t":t,"local_edge_probes":len(points),"normal":len(n_red),"bare":len(b_red),"low":len(l_red),
                    "matched":len(n_red&b_red),"transforms_equal":rect(a_mat)==rect(b_mat),
                    "hero_foot_equal":all(ss[k]==bs[k] for k in ("hero","left","right","shadow"))}
            def projected_anchors(shot,mat):
                return {k:project_pt(mat,shot[k]) for k in ("hero","left","right","shadow")}
            counts["real_projected_anchors"]=projected_anchors(ss,a_mat)
            require(all(10<=x<=1270 and 10<=y<=710 for x,y in counts["real_projected_anchors"].values()),"boot or shadow off screen")
            verify_side(n,b,counts)
            require(counts["low"]>=2,"red warning lost in Low FX")
            return counts
        if not a.trace_only:
            receipt["retained_original_red"]={t:red_at(t,loc) for t,loc in LEGACY_RED.items()}
            for counts in receipt["retained_original_red"].values():
                require(all(counts[k]==8 for k in ("local_edge_probes","normal","bare","low","matched")),
                        "both original red-outline crops must retain exactly 8 of 8")

            receipt["actual_ash_red"]={t:red_at(t) for t in receipt["ash_probe_times"]}
            for counts in receipt["actual_ash_red"].values():
                require(all(counts[k]==8 for k in ("local_edge_probes","normal","bare","low","matched")),
                        "actual connected dust-over-red must retain 8 of 8")
        (out/"receipt.json").write_text(json.dumps(receipt,indent=2)+"\n")
        print("R15 proof",receipt["mode"],"pivot",pivot,"cast",selected["launch"],"cross",selected["cross_ticks"],"active HP",selected["paid_heavy"])

if __name__=="__main__":main()
