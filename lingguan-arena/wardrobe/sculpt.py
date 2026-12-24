"""Rebuild the rigid-joint dress study (Python 3 + NumPy). Y up, +Z forward.
Coordinates below are in rest space. Each named group pivots at its own origin.
"""
import argparse
import json
import struct
from math import cos, pi, sin, tau
from pathlib import Path

import numpy as np

nodes, meshes, views, accessors = [], [], [], []
binary = bytearray()
parts = {}
origin = {}
vec = np.array


def joint(name, parent=None, at=None):
    at = vec(at if at is not None else origin.get(parent, (0, 0, 0)), float)
    origin[name] = at
    i = len(nodes)
    if parent:
        nodes[parts[parent][0]].setdefault("children", []).append(i)
    parts[name] = (i, [], [], [])
    nodes.append(dict(name=name, translation=(at - origin.get(parent, 0)).tolist()))
    return name


def stream(data, kind):
    integer = kind == "SCALAR"
    a = np.asarray(data, dtype="<u4" if integer else "<f4")
    views.append(dict(buffer=0, byteOffset=len(binary), byteLength=a.nbytes))
    binary.extend(a.tobytes())
    acc = dict(bufferView=len(views)-1, componentType=5125 if integer else 5126,
               count=len(a), type=kind)
    if kind == "VEC3":
        acc.update(min=a.min(0).tolist(), max=a.max(0).tolist())
    accessors.append(acc)
    return len(accessors)-1


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def save(destination, portrait):
    excluded = set()
    for key, (i, pts, colors, faces) in parts.items():
        if portrait and (key.startswith('Night') or key in ('Jade','Iron','IronSheath','IronHilt','Fist')):
            excluded.add(i)
            continue
        if not pts:
            continue
        # Blade vertices already use grip-local coordinates.
        p = np.array(pts) if key in ('Iron', 'Jade') else np.array(pts) - origin[key]
        f = np.array(faces)
        a, b, c = p[f].transpose(1, 0, 2)
        n = np.zeros_like(p)
        normal = unit(np.cross(b-a, c-a))
        for j in range(3):
            np.add.at(n, f[:, j], normal)
        rgb = np.array([list(bytes.fromhex(s)) for s in colors]) / 255.
        attrib = dict(POSITION=stream(p, 'VEC3'), NORMAL=stream(unit(n), 'VEC3'),
                      COLOR_0=stream(np.power(rgb, 2.2), 'VEC3'))
        primitive = dict(material=0, attributes=attrib, indices=stream(f.flatten(), 'SCALAR'))
        nodes[i]['mesh'] = len(meshes)
        mesh = dict(name=key, primitives=[primitive])
        if key == 'Eyelids':
            assert len(blink_offsets) == len(p)
            primitive['targets'] = [{'POSITION': stream(blink_offsets,'VEC3')}]
            mesh.update(weights=[0.0], extras={'targetNames':['Blink']})
        meshes.append(mesh)
    if portrait:
        remap = {old: new for new, old in enumerate(i for i in range(len(nodes)) if i not in excluded)}
        nodes[:] = [n for i,n in enumerate(nodes) if i in remap]
        for node in nodes:
            children = [remap[i] for i in node.pop('children', []) if i in remap]
            if children:
                node['children'] = children
    doc = dict(asset=dict(version='2.0', generator='Lingguan / sculpt.py'),
               materials=[dict(doubleSided=True, pbrMetallicRoughness=dict(metallicFactor=0,roughnessFactor=.85))],
               scene=0, scenes=[dict(nodes=[0])], nodes=nodes, meshes=meshes,
               buffers=[dict(byteLength=len(binary))], bufferViews=views, accessors=accessors)
    data = json.dumps(doc, separators=(',', ':')).encode()
    data += b' ' * (-len(data) % 4)
    header = struct.pack('<4sIII4s', b'glTF', 2, 28+len(data)+len(binary), len(data), b'JSON')
    destination.write_bytes(
        header + data + struct.pack('<I4s', len(binary), b'BIN\0') + binary)


def surface(key, color, rows, wrap=True):
    _, points, colors, faces = parts[key]
    width = len(rows[0])
    for j, row in enumerate(rows):
        start = len(points)
        points.extend(row)
        shade = color[j] if isinstance(color, list) else color
        colors.extend(shade if isinstance(shade, list) else [shade] * width)
        if j:
            for k in range(width if wrap else width-1):
                a, b = start+k, start+(k+1) % width
                faces.extend([(a-width, b-width, a), (a, b-width, b)])


def lathe(key, color, profile, x=0., z=0., n=24, pleat=0.):
    angles = np.arange(n)*tau/n
    r = 1 + pleat*np.cos(angles*10)
    surface(key, color, [np.column_stack((x+w*r*np.sin(angles), np.full(n, y),
                        z+d*r*np.cos(angles))) for y, w, d in profile])


def oval(key, color, center, size, n=16):
    x, y, z = center
    a, b, c = size
    lathe(key, color, [(y+b*sin(t), a*cos(t), c*cos(t))
                       for t in np.linspace(-1.565, 1.565, n//2+1)], x, z, n)


def sweep(key, color, path, radii, flat, n, ref, smooth):
    """Sweep a tapered ink line or lock of hair along control points."""
    path = vec(path, float)
    if smooth and len(path) >= 3:
        # Smooth silk and hair without changing any of the authored knots.
        knots = np.column_stack((path, np.broadcast_to(radii, len(path))))
        padded = np.pad(knots, ((1, 1), (0, 0)), mode='edge')
        curve, shades = [], []
        for i in range(len(knots)-1):
            a,b,c,d = padded[i:i+4]
            for t in (0., .25, .5, .75):
                curve.append(b + .5*t*((c-a)+t*((2*a-5*b+4*c-d)+t*(3*(b-c)+d-a))))
                if isinstance(color, list):
                    shades.append(color[i])
        curve.append(knots[-1])
        path, radii = np.array(curve)[:,:3], np.array(curve)[:,3]
        if shades:
            color = shades + [color[-1]]
    tangent = unit(np.gradient(path, axis=0))
    across = unit(np.cross(tangent, ref))
    depth = np.cross(across, tangent)
    rows = []
    for p, r, a, b in zip(path, np.broadcast_to(radii, len(path)), across, depth):
        rows.append([p+r*(a*sin(t)+b*cos(t)*flat) for t in np.arange(n)*tau/n])
    surface(key, color, rows)


# Author in the orthographic drawing's coordinates: collar at 156, waist at
# 331, boot soles at 1005. The body centreline is x=0. +Z points out of the page.
U = .00216
ink, coal, graphite, sheen = '18161e','242027','37313a','574e53'
cream, pearl, fold = 'f6f1eb','e5dfda','b9b4b8'
navy, blue, edge, black = '202538','303650','495272','131927'
skin, peach, tan, lip = 'f6d6c2','e7b89f','bd8067','9a4c47'
red, vermilion, crimson = 'ac261e','dd4a30','771b1b'
brass, gold, gilt = '77512d','c19855','ffe1a0'


def xyz(point):
    x, y, z = point
    return vec([x, 1005-y, z])*U


def bead(k, c, center, size, n=12):
    oval(k,c,xyz(center),vec(size)*U,n)


def line(k,c,path,r,flat=1,n=7,smooth=False,ref=(0,0,1)):
    sweep(k,c,[xyz(p) for p in path],vec(r)*U,flat,n,ref,smooth)


def garment(k, c, rings, n=32, folds=0, deform=None):
    """Rings descend from the top. Each row is y, centre x, z, half-width, depth."""
    rows = []
    for y,x,z,w,d in rings:
        row = []
        for a in np.arange(n)*tau/n:
            wrinkle = 1+folds*(sin(7*a+y*.032)+.4*sin(11*a-y*.083))
            pt = [x+w*sin(a)*wrinkle,y,z+d*cos(a)*wrinkle]
            if deform:
                pt = deform(*pt,a)
            row.append(xyz(pt))
        rows.append(row)
    surface(k,c[::-1] if isinstance(c,list) else c,rows[::-1])


def torus(k,c,x,y,z,w,h,thick):
    line(k,c,[(x+w*sin(a),y+h*cos(a),z) for a in np.linspace(0,tau,28)],thick)


def disc(k,x,y,z,r):
    bead(k,brass,(x,y,z),(r,r,3))
    torus(k,gold,x,y,z+2,r*.91,r*.91,r*.10)
    for i in range(5):
        a=i*tau/5
        torus(k,gold,x+r*.42*sin(a),y+r*.42*cos(a),z+3.5,r*.24,r*.24,.65)
    bead(k,gilt,(x,y,z+4),(2,2,1))


root = joint('Jianxiu')
hips = joint('Hips',root,xyz((0,410,0)))
body = joint('Spine',hips,xyz((0,335,0)))
head = joint('Head',body,xyz((0,150,0)))
tail = joint('Ponytail',head,xyz((0,31,-45)))
garment(body,[peach,"d6a28b",skin,skin],[(120,0,-3,19,21),(147,0,-4,18,21),
        (172,0,-6,24,25),(195,0,-5,40,35)])
# Face, including bridge, tip, cheeks and recessed eye sockets.
# Half-width, front extent and back extent along the vertical profile.
profiles = np.array([(32,10,4,-12),(41,28,27,-40),(56,37,39,-46),(76,39,43.2,-48),
    (91,38,43.5,-47),(99,37.2,42.8,-45),(107,36.2,43,-42),(114,34.1,43,-37),
    (121,31.05,42.3,-30),(127,27.4,41.9,-23),(134,22.4,41.5,-11),
    (140,16.9,39.3,6),(144,12.5,38.8,16),(147,7.9,37.6,24),(148.5,3.6,36,28),(149,.1,33,32)])
from math import exp, sqrt
from functools import lru_cache
# Interpolate the profile with smooth tangents across the jaw and cheeks.
slope = np.gradient(profiles[:,1:], profiles[:,0],axis=0)
@lru_cache(None)
def section(y):
    j=max(0,min(len(profiles)-2,np.searchsorted(profiles[:,0],y)-1))
    h=profiles[j+1,0]-profiles[j,0]
    t=(y-profiles[j,0])/h
    return ((1-t)**2*((1+2*t)*profiles[j,1:]+t*h*slope[j])
            +t*t*((3-2*t)*profiles[j+1,1:]+(t-1)*h*slope[j+1]))


def field(x,y,x0,y0,w,h):
    return exp(-((abs(x)-x0)/w)**2-((y-y0)/h)**2)


def face_z(x,y):
    w,front,back=section(y)
    q=sqrt(max(0,1-(x/w)**2))
    def d(*a):
        return field(x,y,*a)
    # The same continuous profile is sampled by the skin, brows, lips
    # and eyelids, so a change in depth also moves their contact points.
    brow = 1.43*d(12,91.5,13,6.4) + .58*d(0,91,8,7)
    socket = -2.94*d(13.4,99.6,12.1,6.1) - 1.06*d(7.2,101,5,7)
    # Round the eye within the socket, including its contact with the lids.
    orbit = 1.47*d(15.7,100.2,6.9,4.96)
    cheek = (2.54*d(18,110.4,13.5,8.3) + 1.16*d(12,115,10,8)
             - 1.18*d(24,123,10.5,10.8) - .76*d(9,119,3.8,4.7))
    # A broad root tapers into a narrow bridge. The lower cartilage
    # projects beyond the wings, then curves into the philtrum.
    nose = (2.26*d(0,106,7.9,12.5) + 5.37*d(0,113.9,4.5,11.7)
            + 3.83*d(0,116.9,4.2,3.62) + 2.29*d(4.25,118.2,2.4,2.46)
            + 1.15*d(0,120,1.76,2.45) - .67*d(0,122,5,1.75))
    mouth = (1.64*d(0,127,10,5.9) - .41*d(0,125,1.65,2.96)
             + 1.05*d(0,129.9,7.3,1.8) + 1.34*d(0,132.75,7,2.16)
             - 1.04*d(0,136,8.7,2.2) + 1.62*d(0,141.7,10.8,4.82))
    return (front+back)*.5 + q*((front-back)*.5 + brow + socket + orbit + cheek + nose + mouth)


def rgb(r,g,b):
    return '%02x%02x%02x'%tuple(int(min(255,max(0,k))) for k in (r,g,b))


def complexion(x,y,c):
    def d(*a):
        return field(x,y,*a)
    pink = 13*d(20,113,13,7.5)+11*d(0,118,6,3.7)+6*d(0,132,13,5)
    sepia = (45*d(16,97,12,4.9)+13*d(19,104,11,3.7)+22*d(0,121,6,2.2)
             +12*d(0,136,6,2.45)+13*d(5.6,111,3.1,7.9)+17*d(7,98,4.7,9)+10*d(29,88,8,25))
    tint = 12*d(0,109,1.9,9)+12*d(0,116,1.8,1.23)+9*d(13,109,8,3.3)+7*d(0,141,6,4)
    sepia += 29*(1-max(c,0))**2 + 29*d(0,62,34,8)+17*d(29,75,7,14)+10*d(22,130,7,12)+10*d(0,145,32,3)
    # Diffuse occlusion beneath the fringe, along the temples and under the cheek.
    sepia += 18*d(30,96,6,21) + 12*d(25,123,11,10) + 14*d(0,147,18,4)
    sepia += 16*d(0,67,34,8) + 11*d(7,119,2,3.7) + 5*d(0,125,1.5,3)
    return rgb(249-sepia*.94+tint,222-pink-1.15*sepia+tint,204-pink*.59-1.10*sepia+tint)


rows, colors = [], []
for y in np.r_[np.arange(32,76,2),np.arange(76,149.01,.52),149][::-1]:
    row, color=[],[]
    w,front,back=section(y)
    for a in np.arange(224)*tau/224:
        x=w*sin(a)
        c=cos(a)
        z=face_z(x,y) if c>=0 else ((front+back)+(front-back)*c)*.5
        # Keep the hidden back of the skull inside the cap at the crown.
        if y<74 and c<.56:
            pinch = min(1.,(74-y)/21.)*min(1.,(.56-c)/.52)
            z *= 1-.28*pinch
            x *= 1-.14*pinch
        row.append(xyz((x,y,z)))
        color.append(complexion(x,y,c))
    rows.append(row)
    colors.append(color)
surface(head,colors,rows)


# Upper lids and lashes have their own blend shape. The cornea and iris
# remain fixed as the lids slide over them.
lids = joint("Eyelids",head)
blink_offsets = []
def eyelid_patch(open_rows, closed_rows, shades):
    surface(lids,shades,open_rows,False)
    blink_offsets.extend((np.array(closed_rows)-open_rows).reshape(-1,3))


def eye_curve(u):
    centre = 101.70 - 2.58*u
    arch = max(0,sin(pi*u))**.86
    return centre-(3.29+.23*cos(pi*u))*arch, centre+3.04*arch


def eye_surface(x,y):
    t = (x-6.95)/18.65
    a,b=eye_curve(t)
    v = (y-a)/max(.001,b-a)
    return face_z(x,y)+.18 + .47*sin(pi*min(1,max(0,v)))*max(0,sin(t*pi))


for s in [-1,1]:
    bead(head,peach,(36.8*s,105,-4),(6,12,7))
    bead(head,tan,(38.5*s,104,-2),(4,7,5))
    def feature(c,coords,r,lift=.33):
        line(head,c,[(s*x,y,face_z(x,y)+lift) for x,y in coords],r,.34,smooth=True)

    # Painted, gently arched brows. Sparse individual strokes at either end.
    def brow(t):
        return 94.15 - 2.38*t - 2.1*sin(pi*t) + .49*sin(t*tau)
    rows,shades=[],[]
    for v in np.linspace(1,-1,8):
        row,shade=[],[]
        for u in np.linspace(.001,.999,51)[::s]:
            x = 5.68+24*u
            y = brow(u) + 1.23*v*sin(u*pi)**.55*(1.36-.78*u)
            fade = max(0,1-u*5)**2 + .27*abs(v)**2+.12*u
            shade.append(rgb(44+138*fade,31+114*fade,34+88*fade))
            row.append(xyz((s*x,y,face_z(x,y)+.28)))
        rows.append(row)
        shades.append(shade)
    surface(head,shades,rows,False)
    for j in range(16):
        t = .005+.05*j
        a=6+23*t
        v=brow(t)
        feature('594039' if j<5 else '39292a',[(a,v+.87),(a+1.3,v-.17),
                (a+3.4,v-.82+.73*t)],[.012,.14,.014],.42)
    # Porcelain sclera with warm tear ducts, graded limbal ring and iris fibres.
    rows,colors=[],[]
    for v in np.linspace(1,0,32):
        row, color=[],[]
        for t in np.linspace(.001,.999,85)[::s]:
            x=6.95+18.65*t
            top,base=eye_curve(t)
            y=top+v*(base-top)
            row.append(xyz((s*x,y,eye_surface(x,y))))
            dx,dy=(x-15.35)*s,y-100.44
            r=sqrt(dx*dx+dy*dy)
            lightness=.93+.054*v-.34*exp(-v*4.8)-.21*abs(t-.5)
            tear=exp(-((t-.03)/.081)**2)
            col=[255*lightness,245*lightness-39*tear,239*lightness-30*tear]
            if r<4.16:
                phi=np.arctan2(dy,dx)
                ray=sin(37*phi+r*.53)+cos(19*phi-r*.36)+.4*cos(49*phi)
                amber=exp(-((r-2.99)/.91)**2)*(.20+.80*v)*(.91+.086*ray)
                col=[31+110*amber,22+61*amber,26+23*amber]
                if r<2.21:
                    col=[21,16,20]
                if r>3.78:
                    col=[39,25,26]
                glint=exp(-((dx+1.18)/.61)**2-((dy+1.10)/.57)**2)
                glint+=.39*exp(-((dx-1.91)/.57)**2-((dy-1.79)/.33)**2)
                col=[c+glint*b for c,b in zip(col,[316,304,275])]
            color.append(rgb(*col))
        rows.append(row)
        colors.append(color)
    surface(head,colors,rows,False)

    # Cover the eyeball from above, following the curve of the lower lid.
    for layer in ['skin','crease','lash','flick']:
        opened,closed,shades=[],[],[]
        for q in np.linspace(0,1,10 if layer=='skin' else 4):
            ro,rc,cs=[],[],[]
            for t in np.linspace(.0001,.9999,58)[::s]:
                x=6.95+18.65*t
                a,b=eye_curve(t)
                h=sin(t*pi)**.6
                if layer=='skin':
                    yo=a-q*3.23*h
                    yc=b+.27-q*(b-a+3.23*h+.27)
                    lift=.56-.46*q
                    clr=rgb(190+41*q,134+53*q,117+51*q)
                elif layer=='crease':
                    yo=a-(1.97+.46*q)*h
                    yc=yo+.92*h
                    lift=.82
                    clr=rgb(195-66*h,144-66*h,126-56*h)
                elif layer=='lash':
                    thickness=(.87+.95*t)*h+.24*t
                    yo=a+.24-(q*thickness)
                    yc=b+.42-q*(.40+.45*h)
                    lift=1.04
                    clr=rgb(35+24*q*q,20+15*q*q,23+10*q*q)
                else:
                    x=24.14+t*4.9
                    yo=98.23-1.6*t+1.53*(1-q)*(1-t)+.29*sin(t*pi)
                    yc=100.03-2.81*t+.88*(1-q)*(1-t)
                    lift=.8
                    clr='2e1c20'
                ro.append(xyz((x*s,yo,face_z(x,yo)+lift)))
                rc.append(xyz((x*s,yc,face_z(x,yc)+lift+(1-q)*1.21)))
                cs.append(clr)
            opened.append(ro)
            closed.append(rc)
            shades.append(cs)
        eyelid_patch(opened,closed,shades)
    # Fine lower lash line that fades toward the tear duct.
    for start,end,c in [(.02,.68,'b08070'),(.65,.996,'694038')]:
        path=[]
        for t in np.linspace(start,end,11):
            path.append((6.95+18.65*t,eye_curve(t)[1]+.08))
        feature(c,path,[.05]+[.126 if start<.5 else .255]*9+[.052],.33)
    feature('eac6af',[(10.8,105),(15,105.36),(20,104.42)],[.01,.17,.014])
    feature('915445',[(1.89,120.1),(3.3,119.55),(4.48,119.73)],[.04,.29,.05],.15)
    feature('cf8975',[(4.9,120.16),(5.77,119),(5.92,117.5)],[.025,.15,.01],.11)
# Single continuous lip surface, feathered corners.
rows, colors=[],[]
for q in np.linspace(1,-1,15):
    row, color=[],[]
    for x in np.linspace(-9.6,9.6,49):
        a=abs(x/9.6)
        h=(1-a**1.8)
        seam=131.17-.19*a-.28*sin(a*pi)**2
        y=seam+q*h*(2.57 if q>=0 else 1.53+.56*exp(-((a-.32)*5)**2))
        row.append(xyz((x,y,face_z(x,y)+.16+.47*h*(1-q*q))))
        color.append(rgb(168+62*q+25*a,83+67*q+27*a,79+59*q+29*a) if q>=0
                     else rgb(149-65*q+30*a,73-61*q+30*a,70-54*q+23*a))
    colors.append(color)
    rows.append(row)
surface(head,colors,rows,False)
for s in [-1,1]:
    feature('68322f',[(0,131.17),(3,130.93),(6,130.79),(9.7,130.95)],[.26,.22,.19,.03],.76)
    feature('f3b7a1',[(.2,132.76),(1.6,132.9),(3,132.66)],[.06,.17,.02],.7)
# Brushed-back hair, with a slight offset at the part. The same strand
# parameter drives the surface relief, the light bands and the flyaways.
def scalp(a,u):
    end=1.984-.815*cos(a)+.049*cos(8*a+.41)*max(0,cos(a))**3+.016*sin(19*a)
    t=u*end
    b=a+.28*(1-u)*sin(a*2)+.046*sin(6*u+2*a)*sin(a)
    r=1+.018*sin(17*a+.5*u)+.008*sin(29*a-.8*u)
    return 46*r*sin(t)*sin(b),89-64*r*cos(t),-5+54*r*sin(t)*cos(b)


def hair_paint(a,u,hi):
    spec=exp(-((u-hi-.026*sin(a*7))/.095)**2)
    fine=4*sin(63*a+u*.72)+2.8*sin(94*a+u*.22)+3*sin(a*28)
    value=31+fine+19*spec*(1+.37*sin(34*a)) + 5*cos(a*11+.82*u)
    return rgb(value+2,value-1,value+2)


rows, shades=[],[]
for u in np.linspace(1,.005,29):
    rows.append([xyz(scalp(a,u)) for a in np.arange(216)*tau/216])
    shades.append([hair_paint(a,u,.71) for a in np.arange(216)*tau/216])
surface(head,shades,rows)
for i in range(132):
    a=tau*i/132+.011*sin(14*i)
    path,colors=[],[]
    for u in np.linspace(1.0-.01*cos(i),.11,19):
        x,y,z=scalp(a,u)
        path.append((x*1.008,89+(y-89)*1.008,z*1.009))
        v=32+10*cos(i*22)+32*exp(-((u-.7-.041*cos(i))/.083)**2)
        colors.append(rgb(v+1,v-1,v+1))
    line(head,colors,path,[.04]+[.17 if i%3 else .26]*17+[.03],.66,5)

for s in (-1,1):
    def lock(c,pts,r,flat=.65):
        line(head,c,[(x*s,y,z) for x,y,z in pts],r,flat,smooth=True)

    # Sweep hair back from the temples in fine ribbons, fading at either end.
    def fringe(u,v):
        arch=sin(pi*u)
        x = -.13+43*u**.96+v*2*arch + 1.2*s*(1-u)**2 - (3+8*v)*u**7
        y = 67-35*v+25*u-(15.5-10*v)*arch+.52*s*sin(u*4.1)+1.3*sin(v*9+u*5)*arch
        z = -5+54*sqrt(max(.01,1-(x/46)**2-((y-89)/64)**2))
        z += (2.7+3.1*arch)*sin(pi*(.18+.9*v)) - 8*u**6 - 4*v**7
        z += .19*sin(v*10*pi+u*2)+1.35*sin(v*6+u*5+s)*arch
        return (s*x,y,z)
    rows,shades=[],[]
    for v in np.linspace(0,1,82):
        row,shade=[],[]
        for u in np.linspace(.001,1,39)[::s]:
            row.append(xyz(fringe(u,v)))
            q=24 + 4*cos(v*28+u*3) + 3*sin(v*123) + 3*cos(v*102+u)
            q+= (22+7*sin(v*81))*exp(-((u-.38+.027*sin(19*v)+s*.04)/.15)**2)
            q+= 10*sin(pi*v)**2 + 11*exp(-((u-.79)/.073)**2)
            shade.append(rgb(q+3,q,q+2))
        rows.append(row)
        shades.append(shade)
    surface(head,shades,rows,False)
    for i in range(22):
        v=.84*i/22
        path=[]
        for u in np.linspace(.025,.99,24):
            x,y,z=fringe(u,v)
            path.append((x,y+.3*sin(u*4+i),z+.34))
        line(head,['29222a','17161c','433a39','231e21'][i%4],path,[.04]+[.14]*22+[.02],.64,5)
    # Irregular side locks cross the temples and frame the cheek.
    for j in range(4):
        lock(['20191e','30272a','211d22','161419'][j],
             [(23+j*1.5,62,39-j*2),(33+j*2,80,32-j),
              (35+j*2,97,24-j*3),(34+j*2.1,115,20-j*2),
              (32+j*2.6,134+s*3,21-j),(37+j*2,153+s*3-j*4,18-j*2)],
             [.3,3,2.7-j*.36,1.75-j*.2,.74,.032])
    lock('292127',[(16,60,45),(26,69,41),(30,86,34),(29+s,102,36),
                   (28+s,118-s*3,39),(32,132+s*6,37)],[.35,.78,.66,.47,.31,.015])
    lock('443234',[(20,61,44),(26,72,40),(30,87,34),(31,99,32),(30,108,32)],
         [.14,.46,.21,.12,.01])
    lock(coal,[(8,61,47),(17,64,44),(23,71,42),(25+s,84+s*5,38)],[.18,.3,.23,.01])
    lock('1f1a21',[(27,60,39),(37,73,29),(46,88,21),(46,104,16),
            (39,123,18),(42,137,16),(46,141,16)],[.45,.63,.8,.55,.44,.23,.01])
    lock(graphite,[(33,69,34),(41,85,25),(47,96,15),(48,105+s,13)],[.23,.32,.26,.013])
    lock(ink,[(23,66,42),(30,82,35),(32,94,31),(34,120,25),(31,128,28),(34,142+s*4,24)],[.12,.38,.35,.51,.39,.02])
    lock(ink,[(35,108,18),(39,132,21),(38,153,22),(41,173+s*4,18)],[.46,.62,.43,.019])
# Long black fall and layered red ties, following the back in profile.
bead(head,coal,(0,33,-43),(22,22,22))

for j in range(3):
    line(head, (red,vermilion,crimson)[j],
         [(-20,33+j*3,-29),(-11,25+j*3,-23),(1,21+j*3,-21),
          (13,25+j*3,-23),(21,33+j*3,-29)],1.85,smooth=True)
for i in range(13):
    x=(i-6)*4.4
    d=13*cos(i*2.4)
    pts=[(x*.52,26,-46),(x*.63,11+abs(x)**2*.026,-68+d*.25),(x,42,-86+d),
         (x*1.15,119,-92+d),(x*1.12+5,201,-99+d),(x+4,310,-91+d),
         (x*.87-4,381-abs(x),-80+d),(x*.72-11,432-abs(x)*2,-72+d)]
    line(tail,[ink,coal,graphite,ink][i%4],pts,[5,9,11,11,9,7,4,.045],.93,9,True,(1,0,0))
    line(tail,sheen,[(a,b,c-8) for a,b,c in pts],[.3,.7,.8,.6,.44,.31,.1,.02],.45,5,True,(1,0,0))
for s in [-1,1]:
    pts=[(s*10,20,-47),(s*19,53,-109),(s*23,138,-117),(s*21,221,-120),
         (s*24,300,-110),(s*28,385,-98),(s*25,425+s*18,-93)]
    line(tail,[red,crimson,red,red,crimson,red,vermilion],pts,[3,5,6,6.6,7,7,6],.14,8,True)
    line(tail,vermilion,[(x+s*5,y,z-1) for x,y,z in pts],.6,n=5,smooth=True)

# Tapered trouser legs tucked into overlapping boot wraps.
for s,side in [(-1,'R'),(1,'L')]:
    x = 34*s
    thigh = joint('Thigh'+side,hips,xyz((x,407,0)))
    knee = joint('Knee'+side,thigh,xyz((x,678,0)))
    def tube(k,c,rows,amount=.0):
        garment(k,c,[(y,s*a,z,w,d) for y,a,z,w,d in rows],32,amount)
    tube(thigh,navy,[(380,32,0,30,42),(453,35,0,33,48),(540,36,-1,32,41),
                     (627,35,0,29,33),(659,36,2,32,34),(685,35,1,28,30),(708,35,2,24,24)],.047)
    tube(knee,[blue,navy,blue,navy,blue,navy,blue,black],[(657,36,1,27,27),
         (684,36,2,29,33),(717,37,-3,31,37),(733,37,-4,33,38),(764,37,-2,30,34),
         (775,36,-3,33,36),(783,36,-1,28,29),(806,35,-1,22,24)],.045)
    tube(knee,[black,navy,black,navy,navy,black,navy],[(783,35,0,28,31),
         (797,35,0,29,30),(808,36,0,25,27),(861,36,1,22,24),(919,36,3,18,21),
         (942,36,2,20,24),(979,36,0,21,27)])
    for j in range(7):
        w=25.1-1.31*j
        path=[(s*36+w*sin(a),800+19*j+12*sin(a+j*pi), (w+1.6)*cos(a)+1) for a in np.linspace(0,tau,32)]
        line(knee,black if j%2 else blue,path,1.45,n=6)
    tube(knee,[navy,black,navy,black,graphite,ink],[(936,36,0,19,24),
         (953,36,9,22,35),(969,36,21,23,48),(979,36,23,24,55),
         (985,36,24,25,57),(1003,36,24,25,57)])
    tube(knee,ink,[(998,36,24,26,58),(1005,36,24,25,57),(1005,36,24,.01,.01)])
    tube(knee,'64616a',[(993,36,24,25.4,57.5),(996,36,24,25.4,57.5)])
    arm = joint('Arm'+side,body,xyz((72*s,206,0)))
    elbow = joint('Elbow'+side,arm,xyz((106*s,319,-9)))
    hand = joint('Hand'+side,elbow,xyz((136*s,450,13)))
    palm = joint('OpenPalm' if s<0 else 'LeftPalm', hand)
    tube(palm,[peach,skin,skin,peach],[(440,136,12,11,12),(454,137,14,12,12),
                                     (471,138,17,14,15),(490,139,18,11,14)])
    for i in range(4):
        dx=130+i*5.6
        y=526-abs(1-i)*5-(5 if i==3 else 0)
        line(palm,skin,[(s*dx,481,24-i*5),(s*(dx+2),496,25-i*5),
              (s*dx,510,26-i*4),(s*(dx-4),y,27-i*4)],[4.1,3.7,3,1.8],1,8,True)
    line(palm,peach,[(s*131,463,23),(s*123,480,26),(s*121,495,24)],[6,5,2.2],1,9,True)
    if s<0:
        fist=joint('Fist',hand)
        bead(fist,peach,(-137,474,24),(15,24,20))
        for i in range(4):
            bead(fist,skin,(-131,463+8*i,36),(12,5,9))
        bead(fist,skin,(-121,474,28),(7,13,8))
    for alt,pre in enumerate(['Snow','Night']):
        upper=joint(pre+'Shoulder'+side,arm)
        lower=joint(pre+'Sleeve'+side,elbow)
        base=blue if alt else cream
        tint=navy if alt else pearl
        pipe=gold if alt else navy
        tube(upper,[tint,base,base,tint,base,tint,base,tint,base,tint,base],
             [(185,73,-3,5,9),(190,79,-2,10,19),(202,80,0,17,29),(224,84,0,17,28),
              (254,91,0,20,26),(267,94,-1,15,23),(285,96,-5,17,23),(298,101,-7,18,25),
              (308,104,-8,17,24),(320,105,-7,21,25),(337,108,-6,15,20)],.053)
        tube(lower,[tint,base,tint,base,tint,base,tint],[(305,103,-8,15,21),(322,106,-7,21,25),
              (328,109,-6,19,23),(339,111,-3,21,26),(349,113,-1,18,23),
              (358,114,0,17,20),(366,115,1,15,16)],.066)
        line(upper,pipe,[(s*73,184,-19),(s*80,185,-5),(s*79,190,15),
                          (s*74,211,30),(s*71,239,28)],1.7,smooth=True)
        tube(lower,[navy,navy,blue,navy,black,navy,black,navy],
             [(348,114,1,17,19),(353,115,1,21,24),(367,117,2,22,25),(387,121,4,19,21),
              (408,127,7,16,18),(427,132,10,14,16),(446,135,12,14,15),(456,137,14,14,14)])
        for j in range(6):
            w=19.5-j*1.44
            path=[(s*(118+j*3.75+1.9*sin(a+.3*j))+w*sin(a),371+15*j+7*sin(a+.3*j),
                   2+j*2.4+(w+2.0)*cos(a)) for a in np.linspace(0,tau,28)]
            line(lower,black if j%2 else (brass if alt else graphite),path,1.4,n=6)
        if alt:
            tube(upper,[brass,blue,navy,gold],[(180,72,0,3,4),(190,75,0,22,32),
                 (213,81,0,27,39),(218,81,0,28,40)])
            bead(upper,gold,(s*82,201,35),(6,7,3))
        else:
            # Pleats bunch diagonally where the sleeves meet the wraps.
            for j in range(3):
                x=102+4*j
                y=307+16*j
                line(upper if j==0 else lower,fold,
                     [(s*(x-14),y+4,11),(s*x,y-1,18+j*2),(s*(x+12),y-9,12)],
                     [.1,1.6,.1],.64,7,True)

# Ink-wash ridges are attached to the cloth. Overlapping broken contours
# and a pale valley keep the pattern legible around the back seam.
def mountain(a,y):
    peak = 680 + 32*sin(5*a+.38) + 17*sin(9*a) + 12*cos(15*a+.2)
    tooth = 6*sin(57*a)+4*sin(101*a)+2*cos(167*a)
    wash = 7*sin(34*a+y*.056)+4*sin(79*a-y*.13)+3*cos(128*a+y*.21)
    for level,offset in enumerate((85,46,0)):
        h = y-peak-offset-tooth-15*sin(a*13+level*4)
        if 0 <= h < 55:
            v = int(np.clip(135 + 16*level + 1.54*h + wash, 110, 227))
            return '%02x%02x%02x'%(v,min(230,v+12),min(236,v+26))
    return cream


for alt,pre in enumerate(['Snow','Night']):
    coat=joint(pre+'Coat',body)
    skirt=joint(pre+'Robe',hips,xyz((0,356,0)))
    cloth,dim,trim=(blue,navy,gold) if alt else (cream,pearl,navy)
    torso=np.array([(156,30,26,-2),(170,40,30,-2),(182,71,32,-2),(189,84,35,-2),
                    (208,75,39,0),(222,68,44,3),(240,62,50,6),(252,60,51,6),
                    (270,55,44,3),(296,51,36,2),(320,49,36,0),(355,53,40,0)])
    garment(coat,[dim,cloth,cloth,cloth,dim,cloth,cloth,dim,cloth,dim,cloth,dim],
             [(y,0,z,w,d) for y,w,d,z in torso],56,.018)
    def chest(x,y):
        w,d,z=[np.interp(y,torso[:,0],col) for col in torso.T[1:]]
        return z+d*max(0,1-(x/w)**2)**.5

    # Standing collar at the nape covers the edge of the lapel.
    garment(coat,[trim,cloth,cloth],[(151,0,-5,24,25),(154,0,-5,26,26),(175,0,-4,34,31)])
    # Sew the border directly onto the wrapped robe. A separate strip on
    # each side of the seam keeps the binding crisp at grazing angles.
    def strip(y1,y2,center,width,color,height):
        rows=[]
        for y in np.linspace(y2,y1,48):
            row=[]
            for off in np.linspace(-width,width,6):
                x=center(y)+off
                if y > 273:
                    x=max(-49+off*.05,x)
                row.append(xyz((x,y,chest(x,y)+height+.45*(1-(off/width)**2))))
            rows.append(row)
        surface(coat,color,rows,False)

    strip(156,191,lambda y:0,12,navy,2.6)
    for sign in (-1,1):
        bottom = 197 if sign<0 else 296
        lift = 4.5 if sign<0 else 7
        def middle(y):
            return sign*(18-.46*(y-156))
        strip(156,bottom,middle,12,trim,lift)
        strip(157,bottom,lambda y:middle(y)-sign*.5,9.4,cloth,lift+1.35)
    # Soft diagonal gathers along the waist.
    for j in range(3):
        path=[]
        for a in np.linspace(0,1,12):
            x=-20+67*a
            y=292-15*j*a-18*a
            path.append((x,y,chest(x,y)+1.25))
        line(coat,dim,path,[.05]+[1.0]*10+[.05],.37)
    garment(coat,[black,navy,blue,navy,blue,black],[(295,0,0,52,42),(302,0,0,54,44),
          (321,0,0,53,44),(338,0,0,56,45),(351,0,0,56,45),(363,0,0,56,44)],40)
    for j in range(4):
        path=[(55*sin(a),309+12*j+10*sin(a+.3*j)*(-1)**j,46*cos(a)) for a in np.linspace(0,tau,40)]
        line(coat,black if j%2 else edge,path,2.1,1,6)
    disc(coat,20,330,48,14)
    line(coat,crimson,[(20,341,50),(24,357,53),(22,374,55)],1.3)
    bead(coat,red,(23,355,54),(3,4,3))
    for i in (-1,1):
        line(coat,[gold,red,crimson],[(23,366,55),(23+i*2,371,55),(23+4*i,394,56)],[1,2,2.3])
    # One continuous open skirt. Extra samples near the hem for the wash.
    if not alt:
        ts=np.r_[np.linspace(0,.42,10,endpoint=False),np.linspace(.42,1,82)]
        angles=np.linspace(0,1,177)
    else:
        ts,angles=np.linspace(0,1,22),np.linspace(0,1,72)
    rows, shades = [], []
    for t in ts:
        row, colors=[],[]
        for u in angles:
            # Left and right front panels overlap at the top, part at the knees.
            front = max(0,(t-.32)/.68)
            start = .008+.72*front
            a = start + (tau-2*start)*u
            length = (188 if alt else 447)+27*sin(a*2+.4)**2
            if u<.095 or u>.905:
                length += (1-min(u,1-u)/.095)**2 * (-26 if alt else 35)
            y=348+t*length
            flare=(55+25*min(1,6*t)+(83 if not alt else 34)*t**1.42)
            f=1+.022*cos(12*a+.91*t)+.018*sin(17*a-2*t)+.012*cos(8*a+4*t)
            x=flare*sin(a)*f
            z=(42+20*min(1,t*7)+48*t)*cos(a)*f-17*t*t
            row.append(xyz((x,y,z)))
            colors.append(trim if u==0 or u==1 or t==1 else
                          (mountain(a,y) if not alt and y>550 else cloth))
        rows.append(row)
        shades.append(colors)
    surface(skirt,shades[::-1],rows[::-1],False)
    # Trim at the outside hem, and the vertical back seam.
    for col in [0,len(angles)//2,-1]:
        sweep(skirt,navy,[r[col] for r in rows],.7*U,1,5,(0,0,1),False)
    sweep(skirt,navy,rows[-1],.84*U,1,5,(0,0,1),False)
    for j in range(2):
        line(skirt,navy if j else blue,[(-28,342,51),(-31,375,62),(-37,427,71),
             (-44-12*j,503-4*j,77),(-45-16*j,562-29*j,80)], [7,9,9,8,8],.21,smooth=True)
    line(skirt,navy,[(-27,346,52),(-43,382,56),(-64,399,42),(-77,413,22)],4,.32,smooth=True)

# Rest state: the sword and scabbard travel with the left hip.
# Drawn state: the blade is grip-local, with an empty sheath on the sash.
grip = joint('Grip','HandR',xyz((-137,474,25)))
for heavy, sword in enumerate(['Jade','Iron']):
    case=joint(sword+'Sheath',hips,xyz((64,390,37)))
    hilt=joint(sword+'Hilt',case)
    joint(sword,grip)
    def at(t,x=0,z=0):
        return 65+.264*t+x,390+.965*t-.264*x,48-.185*t+z
    size = 12 if heavy else 8
    line(case,black,[at(t) for t in (0,12,54,201,227,233)],[size+2,size+2,size,size,size,.6],n=12)
    for t in (0,10,51,59,196,218,224):
        line(case,gold if t!=59 else brass,[at(t),at(t+3)],size+(3 if t<15 else 1),n=12)
    for j in (-1,1):
        line(case,gold,[at(190),at(201,4*j,7),at(212,0,8),at(218,5*j,6)],1.15)
    line(hilt,ink,[at(-59),at(0)],7)
    for t in range(-56,-7,6):
        line(hilt,graphite,[at(t),at(t+2)],7.4)
    for t in (-57,-49,-8):
        line(hilt,gold,[at(t),at(t+3)],8)
    bead(hilt,brass,at(-62),(8,9,8))
    bead(hilt,gold,at(-62,0,6),(6,7,3))
    for s in [-1,1]:
        line(hilt,[brass,gold,gilt,gold],[at(0),at(-4,11*s),at(-6,16*s),at(0,19*s)],[7,5,3,1])
    disc(hilt,*at(0,0,9),9)
    # Suspend the scabbard from a brass loop on the left side of the sash.
    line(case,navy,[(48,333,15),(60,350,35),at(20)],5,.65,smooth=True)
    disc(case,50,334,23,7)

    # Author the drawn blade directly in world units around its grip.
    lathe(sword,ink,[(-.145,.016,.016),(.102,.016,.016)])
    for y in np.linspace(-.135,.09,10):
        lathe(sword,brass,[(y,.017,.017),(y+.005,.017,.017)],n=10)
    oval(sword,gold,(0,-.147,0),(.023,.029,.023))
    for s in [-1,1]:
        sweep(sword,gold,[(0,.10,0),(.046*s,.09,0),(.087*s,.117,0),(.098*s,.135,0)],
               [.026,.019,.013,.001],1,10,(0,0,1),True)
    oval(sword,brass,(0,.105,0),(.038,.033,.028))
    oval(sword,red if heavy else '33736c',(0,.105,.023),(.021,.021,.009))
    for a in (-1,1):
        for b in (-1,1):
            for start,end,col in [(0,.79,(blue if a*b>0 else ink) if heavy else
                                   ('91bfb6' if a*b>0 else '577c79')),(.79,1,gilt if heavy else cream)]:
                blade = [(a*.062 if heavy else a*.03,.127),(a*.047 if heavy else a*.022,.78),(0,.914)]
                rows=[[(w*u,y,.013*b*(1-u) if w else 0) for u in (start,end)] for w,y in blade]
                surface(sword,col,[r[::a*b] for r in rows],False)

parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--portrait',type=Path,help='Export only the white outfit in the reference pose.')
args=parser.parse_args()
save(args.portrait or Path(__file__).with_name('Jianxiu.glb'), args.portrait is not None)
