"""Verify only declared lossless samples and their independently projected caption bounds."""
import argparse
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageChops

FRAMES=(0,15,23,31,42)
SIZE=(1280,720)

def need(condition,why):
    if not condition:
        raise SystemExit(why)

def lines(root,arm,tag):
    return [s.removeprefix(tag) for s in (root/f"{arm}.log").read_text(encoding="utf-8").splitlines() if s.startswith(tag)]

def exact_pixels(old,new,mask,bounds):
    need(old.size==new.size==mask.size==SIZE,"not original 1280×720 rasters")
    need("A" in mask.getbands(),"the auxiliary caption reference has no alpha channel")
    clipped=mask.getchannel("A").point(lambda a: 255 if a else 0)
    need(clipped.getbbox() is not None,"empty glyph mask")
    box=clipped.getbbox()
    need(box[0]>=bounds[0] and box[1]>=bounds[1] and box[2]<=bounds[2] and box[3]<=bounds[3],
         f"transparent mark appeared beyond original projected caption bounds: {box}, {bounds}")
    need(crisp_pixel_count(clipped)<SIZE[0]*SIZE[1]//25,"the transparent arm leaked other parts of the scene")
    diff=ImageChops.difference(old.convert("RGB"),new.convert("RGB"))
    changed=ImageChops.lighter(ImageChops.lighter(*diff.split()[:2]),diff.split()[2]).point(lambda p:255 if p else 0)
    outside=ImageChops.multiply(changed,ImageChops.invert(clipped))
    need(outside.getbbox() is None,f"unexpected world/HUD pixels changed outside the exact glyph alpha: {outside.getbbox()}")
    delta=crisp_pixel_count(changed)
    need(delta>0,"variant suppressed nothing or the wrong frame was captured")
    return {"alpha_bounds":box,"changed_pixels":delta,"glyph_alpha_pixels":crisp_pixel_count(clipped),"outside":0}

def crisp_pixel_count(binary):
    return binary.histogram()[255]

def inspect(out,trace):
    for arm in ("old","new","mask"):
        need(len(lines(out,arm,f"R6 CAPTION COMPLETE arm={arm} frames=5 traceOnly="))==1,f"{arm}: incomplete")
        need(len(lines(out,arm,"R6 FRAME "))==5,f"{arm}: wrong frame roster")
        final=lines(out,arm,"R5 CLIP FINAL ")
        need(len(final)==1 and final[0].startswith("trial=False "),f"{arm}: altered R5 branch or stopped before the real counter")
    need(lines(out,"old","R6 FRAME ")==lines(out,"new","R6 FRAME ")==lines(out,"mask","R6 FRAME "),"path/camera/ward geometry diverged")
    need(lines(out,"old","R5 CLIP FINAL ")==lines(out,"new","R5 CLIP FINAL ")==lines(out,"mask","R5 CLIP FINAL "),"the actual R5 input chain diverged")
    raw=lines(out,"old","R6 BOUNDS ")
    need(raw==lines(out,"mask","R6 BOUNDS ") and len(raw)==5 and not lines(out,"new","R6 BOUNDS "),"same original caption projection missing")
    bounds={int(s.split(",")[0]):tuple(map(float,s.split(",")[1:])) for s in raw}
    need(set(bounds)==set(FRAMES),"wrong bounds roster")
    need(lines(out,"natural-old","R6 NATURAL seed=")==lines(out,"natural-new","R6 NATURAL seed=") and len(lines(out,"natural-old","R6 NATURAL seed="))==1,"the actual natural normal entrance or its HUD trace diverged")
    need(lines(out,"natural-old","R6 NATURAL TITLE arm=")==["old floating=1"] and
         lines(out,"natural-new","R6 NATURAL TITLE arm=")==["new floating=0"],"genuine old/new entrance-title witness missing")
    pairs=[]
    for frame in FRAMES:
        files=[out/a/f"caption-{frame:03}.png" for a in ("old","new","mask")]
        entry={"frame":frame,"projected_old_bounds":bounds[frame]}
        if trace:
            need(not any(f.exists() for f in files),"trace-only run must not attach placeholder images")
        else:
            with Image.open(files[0]) as old, Image.open(files[1]) as new, Image.open(files[2]) as mask:
                entry.update(exact_pixels(old,new,mask,bounds[frame]))
            entry["sha256"]={f.parent.name:hashlib.sha256(f.read_bytes()).hexdigest() for f in files}
        pairs.append(entry)
    return {"canonical_r6":(out/"canonical-r6.commit").read_text().strip(),
            "source":(out/"source.commit").read_text().strip(), "source_lock_sha256":(out/"source-lock.sha256").read_text().strip(),
            "dotnet_sdk":(out/"dotnet-sdk.txt").read_text().strip(), "engine":(out/"engine.txt").read_text().strip(),
            "single_dll_sha256":(out/"assembly.sha256").read_text().strip(),
            "expected_frame_size":SIZE,"raster": "not-run" if trace else "lossless, all five exact alpha gates passed",
            "projection": "logical camera estimate only" if trace else "actual framebuffer at FramePostDraw",
            "inputs":"identical R5 ward-contact OFF in all three arms","frames":pairs,
            "actual_natural_entrance":"seed="+lines(out,"natural-old","R6 NATURAL seed=")[0]}

def self_test():
    old=Image.new("RGB",SIZE,(30,40,55))
    new=old.copy()
    mask=Image.new("RGBA",SIZE,(0,0,0,0))
    mask.putpixel((40,60),(250,30,30,255))
    old.putpixel((40,60),(250,30,30))
    need(exact_pixels(old,new,mask,(35,55,45,65))["changed_pixels"]==1,"intended caption pixel missed")
    new.putpixel((80,80),(90,22,40))
    try: exact_pixels(old,new,mask,(35,55,45,65))
    except SystemExit as exc: need("outside the exact glyph" in str(exc),"wrong negative control")
    else: raise SystemExit("unrelated pixel passed")
    print("Synthetic verifier control: exact glyph pixel accepted; unrelated pixel rejected. Not actual gameplay images.")

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("out",type=Path,nargs="?")
    p.add_argument("--trace-only",action="store_true")
    p.add_argument("--self-test",action="store_true")
    a=p.parse_args()
    if a.self_test:
        self_test()
    else:
        need(a.out is not None,"provide a receipt directory")
        data=inspect(a.out,a.trace_only)
        (a.out/"manifest.json").write_text(json.dumps(data,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
        print(data["raster"])
