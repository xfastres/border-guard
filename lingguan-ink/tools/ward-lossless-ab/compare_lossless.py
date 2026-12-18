"""A/B gate from independent, directly rendered raw Godot framebuffer PNGs."""
from argparse import ArgumentParser
from array import array
from csv import reader
from hashlib import sha256
from math import ceil,floor,hypot,sqrt
from pathlib import Path
from subprocess import check_output
import json, struct,sys

FRAMES = (39,40,41,55,65,75,90,105,120,165,299,456,633,765,899)
DIMS = (1280,720)

def digest(p):
    return sha256(p.read_bytes()).hexdigest()

def rows(p):
    with p.open(newline='',encoding='utf-8') as f: return list(reader(f))

def frame(p):
    info=p.read_bytes()[:24]
    if (len(info)!=24 or info[:16]!=b'\x89PNG\r\n\x1a\n\x00\x00\x00\x0dIHDR'
       or struct.unpack_from('!II',info,16)!=DIMS):
        raise ValueError(f'not a directly sized 1280x720 PNG: {p.name}')
    im=check_output(['ffmpeg','-nostdin','-hide_banner','-v','error','-threads','1','-i',str(p),'-f','rawvideo','-pix_fmt','rgba','-vframes','1','pipe:1'])
    if len(im)!=DIMS[0]*DIMS[1]*4:raise ValueError('wrong decoded PNG bytes')
    a=array('I');a.frombytes(im)
    if sys.byteorder!='little':a.byteswap()
    return im,a

def red(px):
    r,g,b = (px&255),(px>>8&255),(px>>16&255)
    return r>108 and r-g>24 and r-b>14

def paper(px):
    rgb=(px&255,px>>8&255,px>>16&255)
    return min(rgb)>130 and max(rgb)-min(rgb)<48

def predicate(fn,box):
    x0,y0,x1,y1=box
    return fn(x0,y0,x1,y1)

def edge_positions(marks):
    w,h=DIMS
    cells=set()
    for shape,cxs,cys,a0,b0,length,width,isward,_ in marks:
        if isward != 'True':continue
        cx,cy,ax,ay,l,half=map(float,(cxs,cys,a0,b0,length,width))
        # Shape is logged from the actual incoming volume at render time, not guessed from screen color.
        extent=l+2 if shape=='Ring' else l+half+2
        for y in range(max(0,floor(cy-extent)),min(h,ceil(cy+extent))):
            for x in range(max(0,floor(cx-extent)),min(w,ceil(cx+extent))):
                dx=x+.5-cx;dy=y+.5-cy
                if shape=='Ring':
                    r2=dx*dx+dy*dy
                    hit=((l-.75)**2<=r2<=(l+.75)**2 or (half-.75)**2<=r2<=(half+.75)**2)
                elif shape=='Lane':
                    f=abs(dx*ax+dy*ay);side=abs(-dx*ay+dy*ax)
                    hit=(abs(f-l)<=.75 and side<=half) or (abs(side-half)<=.75 and f<=l)
                else: raise ValueError(f'unknown hazard shape: {shape}')
                if hit:cells.add((x,y))
    return cells

def point_in_box(x,y,box):
    return box[0]<=x<box[2] and box[1]<=y<box[3]

def change_pixels(bytes0,bytes1,a,b,box):
    if bytes0==bytes1:return (0,0,None)
    w,h=DIMS; changed=outside=0;minx=w;miny=h;maxx=maxy=-1
    for y in range(h):
        lo,hi=y*w,(y+1)*w
        if bytes0[lo*4:hi*4]==bytes1[lo*4:hi*4]:continue
        for x,(u,v) in enumerate(zip(a[lo:hi], b[lo:hi])):
            if u==v:continue
            changed+=1
            if not point_in_box(x,y,box):outside+=1
            minx=min(minx,x);miny=min(miny,y);maxx=max(maxx,x);maxy=max(maxy,y)
    return changed,outside,[minx,miny,maxx,maxy]

def main():
    ap=ArgumentParser()
    ap.add_argument('off',type=Path);ap.add_argument('on',type=Path)
    ap.add_argument('output',type=Path)
    args=ap.parse_args()
    if args.output.exists():raise ValueError('choose fresh output')
    A,B=args.off,args.on
    off=(A/'receipt.txt').read_text().splitlines()
    on=(B/'receipt.txt').read_text().splitlines()
    if len(off)!=5 or len(on)!=5 or off[:2]!=on[:2] or off[2:] != ['off','png',str(len(FRAMES))] or on[2:]!=['on','png',str(len(FRAMES))]:
        raise ValueError('must be two independent PNG captures of the same compiled SHA and source; trace-only is not accepted')
    for name in ('trace.csv','poses.csv','shapes.csv'):
        if (A/name).read_bytes()!=(B/name).read_bytes():
            raise ValueError(f'nonidentical authored timeline/geometry: {name}')
    xtrace=rows(A/'trace.csv')
    if len(xtrace)!=900 or [int(r[0]) for r in xtrace]!=list(range(900)):
        raise ValueError('not the same contiguous 900-step earned trajectory')
    if xtrace[765][-1]!='True' or xtrace[-1][-1]!='True' or xtrace[-1][-2]!='4972':
        raise ValueError('campaign witness for this SHA did not win as expected')
    pose={int(q[0]):list(map(float,q[1:])) for q in rows(A/'poses.csv')}
    if tuple(sorted(pose))!=FRAMES:raise ValueError('wrong pose sample roster')
    shapes={}
    for q in rows(A/'shapes.csv'): shapes.setdefault(int(q[0]),[]).append(q[1:])

    w,h=DIMS; metrics=[]
    for f in FRAMES:
        ax,ay,x0,y0,x1,y1,rhead,rcoat,rhem,vx,vy=pose[f]
        if not 0 <= ax < w or not 0 <= ay < h or abs(vx/vy-w/h)>1e-5:
            raise ValueError(f'frame {f} is not registered to the same output viewport')
        rect=max(0,floor(x0)),max(0,floor(y0)),min(w,ceil(x1)),min(h,ceil(y1))
        ba,a=frame(A/f'ward-{f:04d}.png')
        bc,b=frame(B/f'ward-{f:04d}.png')
        delta,outside,bounds=change_pixels(ba,bc,a,b,rect)
        paper_a=paper_b=0
        for y in range(rect[1],rect[3]):
            for x in range(rect[0],rect[2]):
                j=y*w+x
                paper_a+=paper(a[j]);paper_b+=paper(b[j])
        markers={(x,y) for x,y in edge_positions(shapes.get(f,[])) if red(a[y*w+x])}
        kept={(x,y) for x,y in markers if red(b[y*w+x])}
        markers_near=sum(point_in_box(x,y,rect) for x,y in markers)
        kept_near=sum(point_in_box(x,y,rect) for x,y in kept)
        metrics.append(dict(frame=f,changed_pixels=delta,outside_garment_pixels=outside,changed_bounds=bounds,
            projected_garment_rect=rect,active_weights=[rhead,rcoat,rhem],paper_before=paper_a,paper_after=paper_b,
            red_edge_before=len(markers),red_edge_after=len(kept),red_near_before=markers_near,red_near_after=kept_near))
    k={i['frame']:i for i in metrics}; m=k[40]
    gates={
     'all_other_pixels_exact':all(q['outside_garment_pixels']==0 for q in metrics),
     'quiet_and_recaps_exact':all(k[f]['changed_pixels']==0 and max(k[f]['active_weights'])<=.035 for f in (55,90,765,899)),
     'f40_real_costume_restoration': m['changed_pixels']>=40 and m['paper_after']>=m['paper_before']+10 and max(m['active_weights'])>=.8,
     'f75_real_hem_repaint': k[75]['changed_pixels']>=8 and k[75]['active_weights'][2]>.2,
     'f40_preexisting_warning_edge':m['red_edge_before']>=150 and m['red_near_before']>=40,
     'f40_red_edge_global_preserved':m['red_edge_before']>0 and m['red_edge_after']/m['red_edge_before']>=.98,
     'f40_red_edge_near_body_preserved':m['red_near_before']>0 and m['red_near_after']/m['red_near_before']>=.92,
    }
    output={'gates':gates,'meaning':'Same assembly, same world step, direct PNG. Still review the visible warning and attire separately.',
        'source_sha':off[0],'assembly_sha256':off[1],'trace_sha256':digest(A/'trace.csv'),'frames':metrics}
    args.output.write_text(json.dumps(output,indent=2)+'\n')
    print('LOSSLESS', 'screening-pass-review-images' if all(gates.values()) else 'red',json.dumps(gates))
    for f in [40,55,75,90,765,899]:
        print(f, k[f])
    if not all(gates.values()):sys.exit(3)
if __name__=='__main__':main()
