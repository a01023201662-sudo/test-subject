"""Package crisp planar anatomy PNGs from one shared front-view geometry.
Every outline and selection mask shares the same coordinates. No photographic raster assets.
"""
from pathlib import Path
import re
import sys
from PIL import Image, ImageDraw, ImageChops, ImageFilter

W,H=240,460
SCALE=4
OUT_SCALE=2
SIZE=(W*SCALE,H*SCALE)
OUT=(W*OUT_SCALE,H*OUT_SCALE)
layers={}
def blank(): return Image.new("L",SIZE)
def path(d):
    """Absolute SVG-like M/L/C/Q/Z, with cubic/quadratic curves sampled offline."""
    tok=re.findall(r"[MLCQZ]|-?\d+(?:\.\d+)?",d)
    mask=blank(); draw=ImageDraw.Draw(mask)
    i=0; points=[]; x=y=0.; start=(0.,0.)
    def read(n):
        nonlocal i
        a=list(map(float,tok[i:i+n])); i+=n; return a
    def finish():
        nonlocal points
        if len(points)>=3: draw.polygon([(round(a*SCALE),round(b*SCALE)) for a,b in points],fill=255)
        points=[]
    while i<len(tok):
        cmd=tok[i];i+=1
        if cmd=="M":
            finish();x,y=read(2);start=(x,y);points=[(x,y)]
        elif cmd=="L":
            x,y=read(2);points.append((x,y))
        elif cmd=="C":
            a,b,c,e,nx,ny=read(6)
            for j in range(1,25):
                t=j/24;u=1-t
                points.append((u**3*x+3*u*u*t*a+3*u*t*t*c+t**3*nx,u**3*y+3*u*u*t*b+3*u*t*t*e+t**3*ny))
            x,y=nx,ny
        elif cmd=="Q":
            a,b,nx,ny=read(4)
            for j in range(1,19):
                t=j/18;u=1-t
                points.append((u*u*x+2*u*t*a+t*t*nx,u*u*y+2*u*t*b+t*t*ny))
            x,y=nx,ny
        elif cmd=="Z":
            finish();x,y=start
        else: raise ValueError("Unsupported path command "+cmd)
    finish();return mask
def ellipse(x,y,rx,ry):
    m=blank();ImageDraw.Draw(m).ellipse(tuple(round(v*SCALE) for v in (x-rx,y-ry,x+rx,y+ry)),fill=255);return m
def union(*ms):
    a=blank()
    for m in ms:a=ImageChops.lighter(a,m)
    return a
def cut(a,*ms):return ImageChops.subtract(a,union(*ms))
def line(points,width):
    m=blank();draw=ImageDraw.Draw(m);coords=[(round(x*SCALE),round(y*SCALE)) for x,y in points]
    draw.line(coords,fill=255,width=round(width*SCALE),joint="curve")
    rad=width/2
    return union(m,*[ellipse(x,y,rad,rad) for x,y in points])
def put(name,m,side=0):layers[f"{name}_{side}"]=m;return m
def pair(name,m):
    put(name,m,2);put(name,m.transpose(Image.Transpose.FLIP_LEFT_RIGHT),1);return m
def bone(a,b,c,d,w):
    # rounded epiphyses, subtly waisted shaft; all one flat colour
    dx,dy=c-a,d-b;length=(dx*dx+dy*dy)**.5;nx,ny=-dy/length,dx/length
    x1,y1=a+dx*.18,b+dy*.18;x2,y2=a+dx*.82,b+dy*.82
    shaft=path(f"M {x1+nx*w} {y1+ny*w} Q {(a+c)/2+nx*w*.57} {(b+d)/2+ny*w*.57} {x2+nx*w} {y2+ny*w} L {x2-nx*w} {y2-ny*w} Q {(a+c)/2-nx*w*.57} {(b+d)/2-ny*w*.57} {x1-nx*w} {y1-ny*w} Z")
    return union(shaft,line([(a,b),(x1,y1)],w*1.8),line([(x2,y2),(c,d)],w*1.8),ellipse(a,b,w*1.45,w*1.4),ellipse(c,d,w*1.5,w*1.35))

# Soft tissue / silhouette. Anatomical right is viewer's left.
head=put("Head",path("M 120 7 C 100 7 90 19 90 38 C 90 56 99 68 109 76 Q 120 83 131 76 C 141 68 150 56 150 38 C 150 19 140 7 120 7 Z"))
torso=put("Torso",path("M 106 73 Q 106 90 96 94 C 84 96 68 100 63 114 C 58 130 68 150 75 166 C 83 185 80 197 75 215 C 72 233 83 245 96 248 Q 110 248 120 239 Q 130 248 144 248 C 157 245 168 233 165 215 C 160 197 157 185 165 166 C 172 150 182 130 177 114 C 172 100 156 96 144 94 Q 134 90 134 73 Z"))
arm=pair("Arm",path("M 68 102 C 54 101 48 113 45 129 Q 38 153 36 166 C 32 184 27 203 26 223 Q 34 227 44 223 C 48 204 52 188 57 174 Q 66 156 70 145 C 79 127 83 113 68 102 Z"))
hand=pair("Hand",path("M 26 219 Q 35 217 44 221 C 44 230 47 237 50 243 Q 52 248 48 249 Q 43 250 38 238 L 37 258 Q 36 265 32 262 L 29 245 L 27 267 Q 25 271 22 267 L 22 246 L 18 263 Q 14 267 12 261 L 16 242 L 10 254 Q 6 256 5 251 L 14 231 Q 18 224 26 219 Z"))
leg=pair("Leg",path("M 82 228 Q 100 229 118 238 C 123 260 115 284 111 307 Q 106 322 107 334 C 112 348 108 368 103 386 L 97 424 Q 86 428 75 423 L 73 391 Q 63 370 67 351 Q 71 337 69 323 C 64 296 62 270 68 249 Q 73 235 82 228 Z"))
foot=pair("Foot",path("M 75 418 Q 87 416 98 422 L 99 432 Q 104 439 100 444 Q 97 448 92 445 Q 89 451 84 447 Q 79 451 75 447 Q 70 450 66 446 Q 59 449 56 444 Q 54 439 64 433 Q 72 430 75 418 Z"))
ears=pair("Ear",path("M 92 34 Q 84 30 84 40 C 84 49 88 58 93 56 L 95 48 Q 90 46 92 34 Z"))
put("Skin",union(head,torso,arm,arm.transpose(Image.Transpose.FLIP_LEFT_RIGHT),hand,hand.transpose(Image.Transpose.FLIP_LEFT_RIGHT),leg,leg.transpose(Image.Transpose.FLIP_LEFT_RIGHT),foot,foot.transpose(Image.Transpose.FLIP_LEFT_RIGHT),ears,ears.transpose(Image.Transpose.FLIP_LEFT_RIGHT)))

# Compact surface details sharing the same silhouette coordinates.
pair("Shoulder",path("M 68 102 C 54 101 48 113 45 129 Q 58 133 70 123 C 79 116 80 106 68 102 Z"))
put("Tongue",path("M 113 66 Q 120 64 127 66 L 126 71 Q 120 75 114 71 Z"))

# Skull: simplified frontal bone, eye sockets, nasal opening and visible jaw.
skull=path("M 120 12 C 100 12 94 24 94 39 Q 94 51 102 57 L 104 65 L 112 67 L 112 72 L 128 72 L 128 67 L 136 65 L 138 57 Q 146 51 146 39 C 146 24 140 12 120 12 Z")
skull=cut(skull,ellipse(109,48,9,7),ellipse(131,48,9,7),path("M 120 52 L 115 61 Q 120 64 125 61 Z"),ellipse(120,30,21,17))
put("Skull",skull)
put("Jaw",cut(path("M 102 59 Q 102 72 109 78 Q 120 82 131 78 Q 138 72 138 59 L 134 64 L 132 72 Q 120 76 108 72 L 106 64 Z"),ellipse(120,67,10,3)))
# vertebral column, rib cage, shoulder girdle
put("Spine",union(*[path(f"M 115 {y} Q 120 {y-2} 125 {y} L 125 {y+5} Q 120 {y+7} 115 {y+5} Z") for y in range(83,227,9)]))
ribs=[]
for i in range(7):
    y=111+i*9; outer=81+i*1.3; inner=116-i*.2
    curve=path(f"M {inner} {y} C {inner-10} {y-7} {outer+1} {y-9} {outer} {y+2} C {outer-2} {y+11} {inner-8} {y+13} {inner} {y+10} L {inner} {y+6} C {inner-9} {y+9} {outer+2} {y+7} {outer+4} {y+2} C {outer+6} {y-5} {inner-8} {y-3} {inner} {y+3} Z")
    ribs.extend([curve,curve.transpose(Image.Transpose.FLIP_LEFT_RIGHT)])
rib_lines=union(*ribs)
# Treat the rib cage as a single selectable region, including the spaces
# between ribs. The outer contour and hover edge use this exact region.
rib_cage=path("M 120 105 C 102 100 80 105 79 123 C 76 143 82 164 93 178 Q 101 185 110 175 L 120 163 L 130 175 Q 139 185 147 178 C 158 164 164 143 161 123 C 160 105 138 100 120 105 Z")
put("Rib",rib_cage)
pair("Clavicle",path("M 118 96 C 104 92 94 95 83 100 Q 75 102 72 108 Q 78 111 84 106 C 96 100 108 101 118 101 Z"))
put("Pelvis",cut(path("M 120 218 C 109 208 96 204 87 210 C 80 217 86 232 98 238 Q 106 241 110 252 L 120 247 L 130 252 Q 134 241 142 238 C 154 232 160 217 153 210 C 144 204 131 208 120 218 Z"),ellipse(101,229,8,7),ellipse(139,229,8,7),ellipse(120,238,7,8)))
pair("Humerus",bone(65,118,47,167,4.0))
pair("Radius",bone(43,170,29,219,2.5))
pair("Ulna",bone(51,170,36,220,2.5))
pair("Femur",bone(98,245,89,329,5.6))
pair("Tibia",bone(90,333,88,420,4.4))
pair("Fibula",bone(76,334,80,418,2.5))
# Organ diagrams: no vessels, folds, tissue or shading. Each silhouette
# has a single recognizable external boundary at the same body coordinates.
lung=path("M 110 110 C 100 99 91 107 85 122 C 79 137 77 151 81 163 Q 87 171 103 166 C 111 160 113 147 113 131 Q 114 116 110 110 Z")
pair("Lung",lung)
heart=put("Heart",path("M 123 132 C 115 119 105 125 106 138 C 103 149 114 162 128 173 C 138 163 144 151 143 139 C 142 129 132 124 123 132 Z"))
put("Liver",path("M 80 175 C 91 166 110 171 124 175 Q 132 180 126 186 Q 115 194 104 199 Q 88 204 82 195 Q 77 187 80 175 Z"))
put("Stomach",path("M 137 167 L 143 166 Q 143 176 149 177 C 160 175 166 185 162 198 C 157 210 144 215 135 212 Q 126 210 123 205 L 127 200 Q 136 206 144 198 C 149 191 144 184 140 181 Q 134 176 137 167 Z"))
# Entire kidneys remain inside the waist contour; left and right are mirrored.
pair("Kidney",path("M 92 205 C 83 202 79 212 81 222 C 83 231 94 232 98 224 Q 100 219 94 217 Q 91 214 95 210 Q 97 207 92 205 Z"))
put("Brain",path("M 120 18 Q 109 12 103 20 Q 95 23 98 32 Q 94 40 105 43 Q 111 48 120 43 Q 129 48 135 43 Q 146 40 142 32 Q 145 23 137 20 Q 131 12 120 18 Z"))
# The heart is foreground; its visible border and the lung selection areas agree.
for k in ("Lung_1","Lung_2"):
    layers[k]=cut(layers[k],heart)
pair("Eye",cut(path("M 100 48 Q 109 41 118 48 Q 109 55 100 48 Z"),ellipse(109,48,3.5,3.5)))
put("Nose",path("M 120 51 Q 117 56 115 59 Q 120 64 125 59 Q 123 56 120 51 Z"))


# Partition external limb surfaces rather than stretching cropped regions.
# Small child regions (shoulder, hand, foot, eye etc.) are still selectable.
for side in (1,2):
    suffix="_"+str(side)
    layers["Arm"+suffix]=cut(layers["Arm"+suffix],layers["Hand"+suffix],layers["Shoulder"+suffix])
    layers["Leg"+suffix]=cut(layers["Leg"+suffix],layers["Foot"+suffix])
layers["Torso_0"]=cut(layers["Torso_0"],layers["Head_0"],
    *[layers[k] for k in ("Arm_1","Arm_2","Shoulder_1","Shoulder_2","Leg_1","Leg_2")])
def rgba(alpha):
    im=Image.new("RGBA",alpha.size,(255,255,255,255))
    im.putalpha(alpha)
    return im

def outline(mask,width=3):
    # Interior edge of the same exact mask used for hit-testing. No texture,
    # grain, sharpening, photo extraction or per-part affine transforms.
    return ImageChops.subtract(mask,mask.filter(ImageFilter.MinFilter(width*2+1)))

def render(dest):
    dest.mkdir(parents=True,exist_ok=True)
    # Remove obsolete assets left by older manual overlay packs.
    for old in dest.glob("*.png"):
        old.unlink()
    records=[]
    masks={key:m.resize(OUT,Image.Resampling.LANCZOS) for key,m in layers.items()}
    # Crop all three assets by one mask bbox so render/hit coordinates coincide.
    skin=masks["Skin_0"]
    for key,a in masks.items():
        if key!="Skin_0":
            a=ImageChops.multiply(a,skin)
        box=a.getbbox()
        if not box:
            raise ValueError("Empty anatomy region: "+key)
        edge=outline(a,3 if key=="Skin_0" else 2)
        art=edge
        if key=="Rib_0":
            interior=rib_lines.resize(OUT,Image.Resampling.LANCZOS)
            art=ImageChops.lighter(edge,ImageChops.multiply(outline(interior,1),a))
        rgba(art.crop(box)).save(dest/(key+".png"),optimize=True)
        rgba(a.crop(box)).save(dest/(key+"_mask.png"),optimize=True)
        rgba(edge.crop(box)).save(dest/(key+"_edge.png"),optimize=True)
        x,y,x2,y2=box
        records.append(f"{key}\t{x}\t{y}\t{x2-x}\t{y2-y}")
    (dest/"manifest.tsv").write_text("\n".join(records)+"\n",encoding="utf-8")
    assert len(records)>=40 and all((dest/(k+"_mask.png")).is_file() for k in masks)
    assert not any("Intestines" in k for k in masks)
    print(f"Prepared {len(records)} clean planar anatomy outlines and aligned hit masks")
if __name__=="__main__":
    render(Path(sys.argv[1]))
