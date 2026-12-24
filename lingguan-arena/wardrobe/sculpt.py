"""Rebuild the rigid-joint dress study (Python 3 + NumPy). Y up, +Z forward.
Coordinates below are in rest space. Each named group pivots at its own origin.
"""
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


def save():
    for key, (i, pts, colors, faces) in parts.items():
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
        primitive = dict(attributes=attrib, indices=stream(f.flatten(), 'SCALAR'))
        nodes[i]['mesh'] = len(meshes)
        meshes.append(dict(name=key, primitives=[primitive]))
    doc = dict(asset=dict(version='2.0', generator='Lingguan / sculpt.py'),
               scene=0, scenes=[dict(nodes=[0])], nodes=nodes, meshes=meshes,
               buffers=[dict(byteLength=len(binary))], bufferViews=views, accessors=accessors)
    data = json.dumps(doc, separators=(',', ':')).encode()
    data += b' ' * (-len(data) % 4)
    header = struct.pack('<4sIII4s', b'glTF', 2, 28+len(data)+len(binary), len(data), b'JSON')
    Path(__file__).with_name('Jianxiu.glb').write_bytes(
        header + data + struct.pack('<I4s', len(binary), b'BIN\0') + binary)


def surface(key, color, rows, wrap=True):
    _, points, colors, faces = parts[key]
    width = len(rows[0])
    for j, row in enumerate(rows):
        start = len(points)
        points.extend(row)
        colors.extend([color[j] if isinstance(color, list) else color] * width)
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


def stroke(key, color, path, radii, flat=1., n=10, ref=(0, 0, 1)):
    """Sweep a tapered ink line or lock of hair along control points."""
    path = vec(path, float)
    if key == tail and len(path) >= 4:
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


ink, hair, glint = '161626', '242335', '444354'
skin, blush, shade = 'ffe1c6', 'f3b197', 'df906d'
red, silk, darkred = 'ca2631', 'ff5644', '741528'
gold, light, bronze = 'dba151', 'ffe599', '965329'
white, mist, blue = 'fff6dc', 'b9c9c7', '24334c'
jade, aqua = '209e92', '93fff0'
root = joint('Jianxiu')
hips = joint('Hips', root, (0, .92, 0))
body = joint('Spine', hips, (0, 1.04, 0))
head = joint('Head', body, (0, 1.51, 0))
tail = joint('Ponytail', head, (0, 1.98, -.17))
oval(body, skin, (0, 1.495, 0), (.084, .128, .079))
lathe(head, [blush, skin, skin, skin, skin, skin, skin],
      [(1.535,.026,.042), (1.55,.085,.112), (1.60,.154,.163), (1.676,.209,.191),
       (1.78,.224,.202), (1.90,.211,.19), (1.99,.104,.11)], z=.021, n=36)
# Side locks, painted eyes, eyelid points and glints.
for s in (-1, 1):
    def line(col, path, r, flat=.6, part=head):
        stroke(part, col, [(s*x,y,z) for x,y,z in path], r, flat)
    oval(head, blush, (s*.207,1.685,.015), (.037,.055,.033))
    oval(head, gold, (s*.227,1.631,.032), (.017,.02,.016))
    oval(head, jade, (s*.229,1.594,.032), (.013,.03,.012))
    oval(head, 'fff4df', (s*.093,1.717,.198), (.055,.041,.019))
    oval(head, ink, (s*.088,1.72,.208), (.038,.046,.016))
    oval(head, '94402b', (s*.088,1.706,.219), (.026,.028,.008))
    oval(head, ink, (s*.088,1.725,.223), (.017,.028,.005))
    oval(head, 'ffffff', (s*.076,1.739,.23), (.010,.011,.004))
    line(ink, [(.033,1.721,.221),(.06,1.75,.226),(.098,1.761,.218),
               (.137,1.758,.194),(.171,1.772,.16)], [.002,.009,.012,.014,.001])
    line(ink, [(.122,1.694,.19),(.137,1.716,.189),(.147,1.755,.184)], [.001,.006,.012])
    line(hair, [(.037,1.789,.224),(.083,1.803,.216),(.132,1.811,.19),
                (.163,1.805,.167)], [.005,.009,.008,.001])
    line(blush, [(.12,1.664,.183),(.14,1.668,.17),(.156,1.67,.15)], [.001,.008,.001])
    line(ink, [(.16,1.91,.133),(.204,1.826,.112),(.208,1.702,.094),
               (.187,1.55,.119),(.206,1.473,.127)], [.054,.041,.03,.018,.0005])
    line(glint, [(.19,1.864,.155),(.198,1.788,.145),(.19,1.622,.126)], [.001,.006,.0002])
oval(head, blush, (0,1.667,.214), (.015,.012,.009))
stroke(head, 'ac4642', [(-.034,1.615,.194),(0,1.61,.197),(.036,1.617,.194)], [.001,.006,.001])
oval(head, ink, (0,1.813,-.061), (.251,.259,.201), 32)
oval(head, hair, (0,1.933,-.005), (.244,.149,.22), 32)
for s in (-1,1):
    for i in range(4):
        x = .037*i
        line(hair if i%2==0 else ink, [(x*.6,2.032,.092),(.038+x,1.976,.198-.018*i),
             (.08+x,1.91,.217-.014*i),(.146+x*.65,1.861,.189-.03*i),
             (.188+x*.47,1.75,.14-.039*i),(.195+x*.45,1.64,.129-.044*i)],
             [.038,.048,.051,.042,.021,.001], .85)
        line(glint, [(.035+x,1.994,.222-.018*i),(.076+x,1.936,.254-.015*i),
                     (.12+x*.7,1.889,.235-.023*i)], [.001,.007,.0001])
line(ink, [(.034,2.02,.135),(-.007,1.932,.223),(-.059,1.86,.232),
           (-.064,1.779,.219)], [.028,.03,.018,.001])
oval(head, red, (0,2.022,-.162), (.11,.102,.102))
oval(head, gold, (0,2.088,-.16), (.091,.045,.087))
for i in range(6):
    x = i*.036-.09
    stroke(tail, ink if i%2 else hair, [(0,2.075,-.17),(x,2.155,-.289),
           (x*1.6,2.034,-.415),(x*1.9,1.77,-.481),(x*1.55-.11,1.445,-.48),
           (x-.23,1.22+.031*i,-.58),(x-.39,1.21+.041*i,-.68)],
           [.043,.067,.082,.069,.061,.036,.001], .82, ref=(.3,0,1))
for s in (-1,1):
    line(red, [(0,2.06,-.189),(.132,2.106,-.22),(.141,2.049,-.21),(0,2.054,-.19)],
         [.023,.041,.03,.009], part=tail)
    line([darkred,red,silk,red,darkred], [(.026,2.05,-.18),(.174,1.935,-.32),
          (.249,1.725,-.37),(.31,1.615+s*.08,-.498),(.427,1.53+s*.09,-.68)],
          [.026,.037,.038,.033,.014], .18, tail)

# The two collections live on the same joints. Only the sleeves, coat and
# split skirt panels are swapped. Feet, gloves and sockets stay in place.
for s, side in [(-1, 'R'), (1, 'L')]:
    x = .118*s
    thigh = joint('Thigh'+side, hips, (x,.918,0))
    knee = joint('Knee'+side, thigh, (x,.492,.025))
    lathe(thigh, blue, [(.422,.064,.075),(.5,.087,.092),(.7,.083,.101),
                        (.944,.066,.076)], x)
    lathe(knee, [ink,ink,hair,blue,hair,blue], [(.055,.059,.06),(.19,.062,.071),
          (.32,.077,.083),(.365,.078,.084),(.43,.096,.103),(.57,.084,.085)], x)
    for y in (.174,.334):
        lathe(knee, bronze, [(y,.083,.089),(y+.02,.084,.09)], x)
    oval(knee, ink, (x,.078,.054), (.078,.074,.15))
    oval(knee, hair, (x,.077,.127), (.077,.051,.098))
    lathe(knee, '49393a', [(.015,.074,.145),(.045,.082,.157)], x,.067)
    ax, ex, wx = s*.208, s*.337, s*.407
    arm = joint('Arm'+side, body, (ax,1.397,0))
    fore = joint('Elbow'+side, arm, (ex,1.132,.02))
    palm = joint('Hand'+side, fore, (wx,.91,.155))
    oval(palm, '392933', (wx,.91,.178), (.052,.069,.054))
    for k in range(4):
        oval(palm, skin, (wx-s*.02,.947-.024*k,.207), (.035,.015,.035), 10)
    oval(palm, skin, (wx-s*.038,.939,.18), (.032,.041,.029))
    for alt, prefix in enumerate(['Snow','Night']):
        cloth, accent = (blue, jade) if alt else (white, red)
        upper = joint(prefix+'Shoulder'+side, arm)
        lower = joint(prefix+'Sleeve'+side, fore)
        oval(upper, cloth, (ax,1.372,0), (.11,.095,.122))
        stroke(upper, cloth, [(ax,1.398,0),(s*.272,1.31,0),(ex,1.132,.02),
               (s*.35,1.083,.035)], [.104,.113,.087 if alt else .13,.087], n=18)
        if alt:
            lathe(upper, [bronze,gold,blue,hair,gold], [(1.315,.142,.143),(1.337,.142,.143),
                  (1.35,.14,.14),(1.449,.094,.101),(1.477,.003,.004)], ax)
            oval(upper, jade, (ax,1.383,.132), (.03,.037,.015))
        path = [(ex,1.164,.02),(s*.362,1.059,.066),(s*.386,.99,.103),(wx,.953,.127),
                (wx,.945,.133),(wx,.938,.138),(wx,.929,.143)]
        widths = [.078,.077,.068,.061,.064,.063,.045] if alt else [.12,.15,.16,.16,.161,.159,.053]
        stroke(lower, [cloth,hair if alt else cloth,cloth,accent,gold,accent,darkred if not alt else ink],
               path, widths, n=24)
        if alt:
            for k in range(3):
                lathe(lower, gold, [(1.002+k*.05,.081,.081),(1.012+k*.05,.081,.081)],
                      s*(.382-.013*k),.098-k*.02)

for alt, prefix in enumerate(['Snow','Night']):
    cloth, accent, hem = (blue, jade, hair) if alt else (white, red, mist)
    coat = joint(prefix+'Coat', body)
    skirt = joint(prefix+'Robe', hips, (0,1.01,0))
    lathe(coat, [hem,cloth,cloth,cloth,cloth,cloth,hem], [(.945,.203,.15),(1.112,.16,.123),
          (1.215,.188,.126),(1.315,.221,.158),(1.393,.241,.139),(1.446,.174,.105),
          (1.476,.078,.087)], n=40)
    for s in (-1,1):
        wrap = [(-s*.082,1.476,.057),(-s*.073,1.414,.133),(0,1.315,.169),
                (s*.119,1.192,.118),(s*.147,1.12,.076)]
        stroke(coat, accent if s==1 else hem, wrap, [.032,.036,.036,.035,.019],.44)
        stroke(coat, gold, [(x-s*.027,y,z+.01) for x,y,z in wrap],.005)
    # Curved pleated panels. Longer at the back, open over the lead leg.
    for s in (-1,1):
        rows, colors = [], []
        for t,col in [(1,accent),(.975,gold),(.964,hem),(.911,hem),(.901,cloth),
                      (.71,cloth),(.4,cloth),(.22,cloth),(0,cloth)]:
            row=[]
            for u in np.linspace(0,1,49):
                a = s*(u*(pi-.55*t)+.551*t)
                length = (.248 if alt else .51)+(.18 if alt else .27)*(.5-.5*cos(a))
                fold = 1+.044*t*cos(14*a)
                row.append(((.187+.245*t)*sin(a)*fold,1.04-t*length,
                            (.137+.225*t)*cos(a)*fold-.067*t*t))
            rows.append(row[::s])
            colors.append(col)
        surface(skirt,colors,rows,False)
    lathe(coat,[gold,darkred,accent,accent,darkred,gold],[(1.018,.194,.143),
          (1.03,.194,.143),(1.057,.19,.145),(1.083,.19,.145),(1.109,.185,.145),
          (1.119,.185,.145)],n=36)
    oval(coat,gold,(0,1.072,.144),(.064,.066,.024))
    oval(coat,jade,(0,1.072,.164),(.041,.043,.018))
    oval(coat,aqua,(-.011,1.088,.181),(.009,.01,.003))
    for s in (-1,1):
        length = (.284 if alt else .45) + s*.052
        stroke(skirt,[gold,accent,accent,darkred if not alt else ink,gold],
               [(0,1.065,.164),(s*.075,.99,.176),(s*.112,.91,.192),
                (s*.151,1.067-length,.237),(s*.152,1.049-length,.239)],
               [.026,.039,.042,.041,.04], .19)
    for s in [-1,1]:
        # Embroidered edge of each opening.
        path = []
        for u in np.linspace(0,1,14):
            a = s*.551*u
            fold = 1+.044*u*cos(14*a)
            length = (.248 if alt else .51)+(.18 if alt else .27)*(.5-.5*cos(a))
            path.append(((.187+.245*u)*sin(a)*fold,1.04-u*length,
                        (.137+.225*u)*cos(a)*fold-.067*u*u))
        stroke(skirt, gold, path, .007, n=6)
    # Diamond inlay and side cords on the sash.
    for side in (-1,1):
        stroke(coat,gold,[(side*.152,1.093,.09),(side*.121,1.056,.118),
               (side*.073,1.068,.142),(0,1.071,.155)],.005,n=6)
    if alt:
        lathe(coat, [ink,blue,gold],[(1.412,.158,.133),(1.474,.112,.12),(1.521,.104,.11)])
        for k in range(3):
            oval(coat, gold, (.104,1.22+k*.063,.144), (.013,.013,.009))

# Weapon models are authored grip-centred with their tips pointing up.
socket = joint('Grip', 'HandR', (-.407,.91,.18))
for heavy, key in enumerate(['Jade','Iron']):
    joint(key,socket)
    lathe(key,ink,[(-.19,.022,.023),(.135,.022,.023)],n=10)
    for j in range(7):
        y = -.163+.044*j
        lathe(key,bronze,[(y,.024,.024),(y+.01,.024,.024)],n=10)
    oval(key,gold,(0,-.192,0),(.034,.047,.032))
    oval(key,red if heavy else jade,(0,-.197,.023),(.019,.023,.015))
    for s in (-1,1):
        stroke(key,[bronze,gold,light,gold],[(0,.109,0),(s*.068,.112,0),
               (s*.123,.163 if heavy else .084,0),(s*.148,.22 if heavy else .12,0)],
               [.04,.03,.022,.001])
    lathe(key, bronze, [(.076,.026,.026),(.093,.046,.046),(.148,.038,.038)],n=12)
    oval(key,gold,(0,.128,0),(.064,.063,.039))
    oval(key,silk if heavy else jade,(0,.128,.033),(.034,.038,.012))
    blade = [(.16,.059),(.23,.104),(.31,.08),(1.018,.076),(1.192,0)] if heavy else [
        (.16,.045),(.253,.05),(.304,.043),(1.035,.029),(1.163,0)]
    for side in [-1,1]:
        for sign in [-1,1]:
            # Separate facets give the ridge and sharpened edges a hard normal.
            for inner, outer, color in [(0,.76, ('354356' if side==sign else '151f36') if heavy
                  else ('67cbbb' if side==sign else 'b1f6e3')),(.76,1,'ffe6ad' if heavy else 'f1fff9')]:
                rows = [[(side*w*q,y,sign*.026*(1-q) if w else 0) for q in (inner,outer)]
                        for y,w in blade]
                surface(key,color,[r[::sign*side] for r in rows],False)
        for k in range(4):
            y=.26+k*.087
            stroke(key,gold if heavy else jade, [(0,y-.031,side*.024),(0,y,side*.027),
                   (0,y+.032,side*.024)],[.001,.014,.001],.17,6)
save()
