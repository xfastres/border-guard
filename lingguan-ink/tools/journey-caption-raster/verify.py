"""Verify only declared lossless samples and their independently projected caption bounds."""
import argparse
from contextlib import ExitStack
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageChops

FRAMES=(0,15,23,31,42)
OPAQUE_ARMS=("black-on","black-off","white-on","white-off")
SIZE=(1280,720)

def need(condition,why):
    if not condition:
        raise SystemExit(why)

def lines(root,arm,tag):
    return [s.removeprefix(tag) for s in (root/f"{arm}.log").read_text(encoding="utf-8").splitlines() if s.startswith(tag)]


def difference_bitmap(old,new):
    diff=ImageChops.difference(old.convert("RGB"),new.convert("RGB"))
    return ImageChops.lighter(ImageChops.lighter(*diff.split()[:2]),diff.split()[2]).point(lambda p:255 if p else 0)

def contained(box,bounds):
    return box is not None and box[0]>=bounds[0] and box[1]>=bounds[1] and box[2]<=bounds[2] and box[3]<=bounds[3]

def require_opaque(img,frame):
    need(img.size==SIZE and img.mode in ("RGB","RGBA"),f"{frame}: not original 1280×720 opaque PNG")
    need("transparency" not in img.info and ("A" not in img.getbands() or img.getchannel("A").getextrema()==(255,255)),
         f"{frame}: calibration framebuffer is not opaque")

def opaque_support(witnesses,bounds):
    need(set(witnesses)==set(OPAQUE_ARMS),"all four opaque control images are required")
    stats={}
    paint=[]
    for shade in ("black","white"):
        on,off=(witnesses[f"{shade}-{state}"] for state in ("on","off"))
        require_opaque(on,shade+"-on")
        require_opaque(off,shade+"-off")
        uniform=off.convert("RGB").getextrema()
        need(all(lo==hi for lo,hi in uniform),f"{shade}-off is not a uniform opaque reference")
        base=tuple(lo for lo,_ in uniform)
        measured=difference_bitmap(on,off)
        box=measured.getbbox()
        need(box is not None,f"{shade}-on did not render the projected glyph")
        need(contained(box,bounds),f"{shade} calibration changed pixels beyond the original projected caption: {box}, {bounds}")
        stats[shade]={"blank_rgb":base,"painted_pixels":crisp_pixel_count(measured),"bounds":box}
        paint.append(measured)
    need(all(x<y for x,y in zip(stats["black"]["blank_rgb"],stats["white"]["blank_rgb"])),
         "opaque reference backgrounds do not independently bracket the canvas")
    return ImageChops.lighter(*paint),stats

def exact_pixels(old,new,mask,bounds,opaque=None):
    need(old.size==new.size==mask.size==SIZE,"not original 1280×720 rasters")
    need("A" in mask.getbands(),"the auxiliary caption reference has no alpha channel")
    clipped=mask.getchannel("A").point(lambda a: 255 if a else 0)
    need(clipped.getbbox() is not None,"empty glyph mask")
    box=clipped.getbbox()
    need(contained(box,bounds),
         f"transparent mark appeared beyond original projected caption bounds: {box}, {bounds}")
    limit=SIZE[0]*SIZE[1]//25
    need(crisp_pixel_count(clipped)<limit,"the transparent arm leaked other parts of the scene")
    changed=difference_bitmap(old,new)
    legacy_outside=ImageChops.multiply(changed,ImageChops.invert(clipped))
    outside=legacy_outside
    extra={}
    if opaque is not None:
        measured,calibration=opaque_support(opaque,bounds)
        support=ImageChops.lighter(clipped,measured)
        need(crisp_pixel_count(support)<limit,"opaque calibration leaked other parts of the scene")
        outside=ImageChops.multiply(changed,ImageChops.invert(support))
        count=crisp_pixel_count(legacy_outside)
        need(outside.getbbox() is None,
             f"unexpected world/HUD pixels changed outside the exact measured glyph support: {outside.getbbox()} (transparent exterior={count})")
        extra={"outside_transparent":count,"opaque_support":calibration,
               "measured_union_pixels":crisp_pixel_count(support)}
    else:
        need(outside.getbbox() is None,f"unexpected world/HUD pixels changed outside the exact glyph alpha: {outside.getbbox()}")
    delta=crisp_pixel_count(changed)
    need(delta>0,"variant suppressed nothing or the wrong frame was captured")
    return {"alpha_bounds":box,"changed_pixels":delta,"glyph_alpha_pixels":crisp_pixel_count(clipped),"outside":0,**extra}

def crisp_pixel_count(binary):
    return binary.histogram()[255]

def inspect(out,trace,opaque=False):
    arms=("old","new","mask")+(OPAQUE_ARMS if opaque else ())
    for arm in arms:
        need(lines(out,arm,f"R6 CAPTION COMPLETE arm={arm} frames=5 traceOnly=")==[str(trace)],f"{arm}: incomplete or wrong display mode")
        need(len(lines(out,arm,"R6 FRAME "))==5,f"{arm}: wrong frame roster")
        final=lines(out,arm,"R5 CLIP FINAL ")
        need(len(final)==1 and final[0].startswith("trial=False "),f"{arm}: altered R5 branch or stopped before the real counter")
    for tag,message in (("R6 FRAME ","path/camera/ward geometry diverged"),("R5 CLIP FINAL ","the actual R5 input chain diverged")):
        need(all(lines(out,"old",tag)==lines(out,a,tag) for a in arms[1:]),message)
    raw=lines(out,"old","R6 BOUNDS ")
    need(len(raw)==5 and not lines(out,"new","R6 BOUNDS ") and
         all(raw==lines(out,a,"R6 BOUNDS ") for a in arms[2:]),"same original caption projection missing")
    for arm in OPAQUE_ARMS if opaque else ():
        shade,paint=arm.split("-")
        need(lines(out,arm,"R6 OPAQUE ")==[f"{arm} clear={shade} paint={paint}"],"wrong opaque capture arm")
    bounds={int(s.split(",")[0]):tuple(map(float,s.split(",")[1:])) for s in raw}
    need(set(bounds)==set(FRAMES),"wrong bounds roster")
    need(lines(out,"natural-old","R6 NATURAL seed=")==lines(out,"natural-new","R6 NATURAL seed=") and len(lines(out,"natural-old","R6 NATURAL seed="))==1,"the actual natural normal entrance or its HUD trace diverged")
    need(lines(out,"natural-old","R6 NATURAL TITLE arm=")==["old floating=1"] and
         lines(out,"natural-new","R6 NATURAL TITLE arm=")==["new floating=0"],"genuine old/new entrance-title witness missing")
    pairs=[]
    for frame in FRAMES:
        files={a:out/a/f"caption-{frame:03}.png" for a in arms}
        entry={"frame":frame,"projected_old_bounds":bounds[frame]}
        if trace:
            need(not any(f.exists() for f in files.values()),"trace-only run must not attach placeholder images")
        else:
            need(all(f.is_file() for f in files.values()),f"frame {frame}: missing lossless PNG control or compare arm")
            with ExitStack() as stack:
                images={a:stack.enter_context(Image.open(f)) for a,f in files.items()}
                need(all(i.format=="PNG" for i in images.values()),f"frame {frame}: changed lossless format")
                try:
                    entry.update(exact_pixels(images["old"],images["new"],images["mask"],bounds[frame],
                                               {a:images[a] for a in OPAQUE_ARMS} if opaque else None))
                except SystemExit as exc:
                    raise SystemExit(f"frame {frame}: {exc}") from exc
            entry["sha256"]={a:hashlib.sha256(f.read_bytes()).hexdigest() for a,f in files.items()}
        pairs.append(entry)
    return {"canonical_r6":(out/"canonical-r6.commit").read_text().strip(),
            "source":(out/"source.commit").read_text().strip(), "source_lock_sha256":(out/"source-lock.sha256").read_text().strip(),
            "dotnet_sdk":(out/"dotnet-sdk.txt").read_text().strip(), "engine":(out/"engine.txt").read_text().strip(),
            "single_dll_sha256":(out/"assembly.sha256").read_text().strip(),
            "expected_frame_size":SIZE,
            "raster":"not-run" if trace else ("lossless, all five exact measured-support gates passed" if opaque else "lossless, all five exact alpha gates passed"),
            "opaque_witnesses":("not requested" if not opaque else "logical only, not rendered" if trace else "four opaque painted/blank framebuffer controls"),
            "projection":"logical camera estimate only" if trace else "actual framebuffer at FramePostDraw",
            "inputs":"identical R5 ward-contact OFF in all capture arms","frames":pairs,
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
    bounds=(35,55,70,75)
    # The test-only fringe at (41,60) was missed by the transparent u8 mask.
    old.putpixel((41,60),(31,40,55))
    transparent_only=Image.new("RGB",SIZE,(30,40,55))
    try: exact_pixels(old,transparent_only,mask,bounds)
    except SystemExit as exc: need("outside the exact glyph" in str(exc),"transparent-only fail was hidden")
    else: raise SystemExit("unmeasured fringe passed the original gate")

    dark_off=Image.new("RGB",SIZE,(0,0,0))
    light_off=Image.new("RGB",SIZE,(255,255,255))
    dark_on=dark_off.copy()
    light_on=light_off.copy()
    dark_on.putpixel((40,60),(250,30,30))
    dark_on.putpixel((41,60),(1,0,0))
    light_on.putpixel((40,60),(250,30,30))
    measured={"black-on":dark_on,"black-off":dark_off,"white-on":light_on,"white-off":light_off}
    accepted=exact_pixels(old,transparent_only,mask,bounds,measured)
    need(accepted["changed_pixels"]==2 and accepted["outside"]==0 and accepted["outside_transparent"]==1,
         "one independently observed opaque fringe was not accounted for")
    unrelated=transparent_only.copy()
    unrelated.putpixel((42,60),(31,40,55))  # Inside bounds, one pixel from actual ink.
    try: exact_pixels(old,unrelated,mask,bounds,measured)
    except SystemExit as exc: need("outside the exact measured" in str(exc),"wrong inside-bounds negative control")
    else: raise SystemExit("an unmeasured in-bounds pixel passed")

    incomplete={k:v for k,v in measured.items() if k!="white-off"}
    try: exact_pixels(old,transparent_only,mask,bounds,incomplete)
    except SystemExit as exc: need("four opaque" in str(exc),"wrong missing-control failure")
    else: raise SystemExit("an incomplete witness set passed")
    dirty=light_off.copy()
    dirty.putpixel((42,60),(254,255,255))
    try: exact_pixels(old,transparent_only,mask,bounds,{**measured,"white-off":dirty})
    except SystemExit as exc: need("not a uniform" in str(exc),"wrong dirty-blank failure")
    else: raise SystemExit("an unrelated pixel in a blank calibration passed")
    print("Synthetic opaque controls: measured fringe accepted, adjacent in-bounds unrelated pixel, incomplete and dirty controls rejected. Not gameplay.")

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("out",type=Path,nargs="?")
    p.add_argument("--trace-only",action="store_true")
    p.add_argument("--self-test",action="store_true")
    p.add_argument("--measure-opaque",action="store_true")
    a=p.parse_args()
    if a.self_test:
        self_test()
    else:
        need(a.out is not None,"provide a receipt directory")
        data=inspect(a.out,a.trace_only,a.measure_opaque)
        (a.out/"manifest.json").write_text(json.dumps(data,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
        print(data["raster"])
