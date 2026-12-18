#!/usr/bin/env python3
"""One disposable build; render only the five specified samples in each arm."""
import argparse
import hashlib
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

# A normal invocation must not leave import bytecode in the toolkit checkout.
sys.dont_write_bytecode = True
from prepare import LOCK_PATH, REMOTE, prepare, validate_source
from verify import inspect, OPAQUE_ARMS
import json

p=argparse.ArgumentParser(description=__doc__)
p.add_argument("source_repo",type=Path,help="Git checkout containing the pinned unmodified R6 commit")
p.add_argument("out",type=Path,help="fresh output directory for individual PNGs/logs, not exports")
p.add_argument("--ref",default=REMOTE,help="exact R6 sha or its verified local mirror")
p.add_argument("--trace-only",action="store_true",help="no image read or save, explicit pixel-not-run manifest")
p.add_argument("--measure-opaque",action="store_true",help="require two actual opaque painted/blank pairs, keeping the exact exterior comparison")
a=p.parse_args()
src,out=a.source_repo.resolve(strict=True),a.out.resolve()
if out.exists() or out==src or src in out.parents:
    p.error("output must be outside the repository and not yet exist")
if not a.trace_only and not os.environ.get("DISPLAY"):
    p.error("provide a graphics context such as xvfb-run …, or explicitly choose --trace-only")
try:
    resolved=validate_source(src,a.ref)
except (ValueError,subprocess.CalledProcessError) as why:
    p.error(str(why))
godot=os.environ.get("GODOT_MONO",os.environ.get("GODOT","godot"))
dotnet=shutil.which(os.environ.get("DOTNET_EXE","dotnet"))
if not dotnet:
    p.error("Godot C# requires an installed .NET 8 SDK")
sdks=subprocess.check_output([dotnet,"--list-sdks"],text=True).splitlines()
installed=[s.split()[0] for s in sdks if re.match(r"^8\.0\.\d+\s",s)]
if not installed:
    p.error(".NET 8 SDK unavailable; no screenshot evidence")
sdk=max(installed,key=lambda v:tuple(map(int,v.split("."))))
out.mkdir(parents=True)
version=subprocess.check_output([godot,"--version"],text=True).strip()
if version!="4.7.2.stable.mono.official.ed1daf0bf":
    p.error(f"requires the pinned Godot 4.7.2 Mono, got {version}")
(out/"source.commit").write_text(resolved+"\n",encoding="utf-8")
(out/"canonical-r6.commit").write_text(REMOTE+"\n",encoding="utf-8")
(out/"source-lock.sha256").write_text(hashlib.sha256(LOCK_PATH.read_bytes()).hexdigest()+"\n",encoding="utf-8")
(out/"engine.txt").write_text(version+"\n",encoding="utf-8")
with tempfile.TemporaryDirectory(prefix="r6-caption-scratch-",dir=out.parent) as temp:
    temp=Path(temp)
    prj=prepare(src,temp/"scene",resolved)
    (prj/"global.json").write_text(json.dumps({"sdk":{"version":sdk,"rollForward":"disable"}})+"\n",encoding="utf-8")
    actual=subprocess.check_output([dotnet,"--version"],cwd=prj,text=True).strip()
    if actual!=sdk:
        raise SystemExit(f"source must use selected .NET {sdk}, got {actual}")
    (out/"dotnet-sdk.txt").write_text(actual+"\n",encoding="utf-8")
    env={**os.environ,"XDG_DATA_HOME":str(temp/"data"),"XDG_CONFIG_HOME":str(temp/"conf"),
         "XDG_CACHE_HOME":str(temp/"cache"),"LIBGL_ALWAYS_SOFTWARE":"1"}
    def run(cmd,log,environment=env,timeout=120):
        with (out/log).open("w",encoding="utf-8") as f:
            subprocess.run(cmd,env=environment,cwd=prj,stdout=f,stderr=subprocess.STDOUT,check=True,timeout=timeout)
    build=[dotnet,"build","LingguanInk.csproj","--disable-build-servers","-p:NuGetAudit=false"]
    if env.get("GODOT_FEED"): build+=["--source",env["GODOT_FEED"]]
    run(build,"build.log")
    run([godot,"--headless","--path",str(prj),"--import"],"import.log")
    dll=prj/".godot"/"mono"/"temp"/"bin"/"Debug"/"LingguanInk.dll"
    expected=hashlib.sha256(dll.read_bytes()).hexdigest()
    (out/"assembly.sha256").write_text(expected+"\n",encoding="utf-8")
    arms=("old","new","mask")+(OPAQUE_ARMS if a.measure_opaque else ())+("natural-old","natural-new")
    for job in arms:
        arm=job.removeprefix("natural-")
        natural=job.startswith("natural-")
        io=out/job
        io.mkdir()
        profile={**env,"XDG_DATA_HOME":str(temp/(job+"-data")),"APPDATA":str(temp/(job+"-data")),
                 "XDG_CONFIG_HOME":str(temp/(job+"-conf")),"XDG_CACHE_HOME":str(temp/(job+"-cache")),
                 "INK_R6_CAPTION_OUT":str(io)}
        switches=["--ink-r6-caption="+arm]
        if natural: switches+=["--ink-r6-caption-natural"]
        else: switches+=["--ink-ward-contact-clip=off"]
        if a.trace_only: switches+=["--ink-r6-caption-trace"]
        renderer=["--headless"] if a.trace_only or natural else ["--display-driver","x11","--rendering-method","gl_compatibility"]
        run([godot,*renderer,"--path",str(prj),"--audio-driver","Dummy","--resolution","1280x720",
             "--fixed-fps","60","--quit-after","270","--",*switches],job+".log",profile,timeout=240)
        if hashlib.sha256(dll.read_bytes()).hexdigest()!=expected:
            raise SystemExit("an A/B arm did not use the same compiled assembly")
        log=(out/(job+".log")).read_text(encoding="utf-8")
        if any(s.startswith(("ERROR:","FATAL:","SCRIPT ERROR:")) for s in log.splitlines()):
            raise SystemExit("failed actual Godot run: "+job)
    try:
        result=inspect(out,a.trace_only,a.measure_opaque)
    except SystemExit as why:
        (out/"gate-failure.txt").write_text(str(why)+"\n",encoding="utf-8")
        raise
    (out/"manifest.json").write_text(json.dumps(result,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(result["raster"])
