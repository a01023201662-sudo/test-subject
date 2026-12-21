"""Render authored, smooth monochrome artwork into aligned transparent PNG layers.
Run during packaging, never during RimWorld gameplay. Pillow is the only dependency.
The coordinates below are a 240 x 460 front-view drawing, at 2x output resolution.
Each layer is cropped, retaining its exact location in manifest.tsv.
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
put("Rib",union(*ribs))
pair("Clavicle",path("M 118 96 C 104 92 94 95 83 100 Q 75 102 72 108 Q 78 111 84 106 C 96 100 108 101 118 101 Z"))
put("Pelvis",cut(path("M 120 218 C 109 208 96 204 87 210 C 80 217 86 232 98 238 Q 106 241 110 252 L 120 247 L 130 252 Q 134 241 142 238 C 154 232 160 217 153 210 C 144 204 131 208 120 218 Z"),ellipse(101,229,8,7),ellipse(139,229,8,7),ellipse(120,238,7,8)))
pair("Humerus",bone(65,118,47,165,4.1))
pair("Radius",bone(42,173,29,220,2.8))
pair("Ulna",bone(50,173,36,221,2.6))
pair("Femur",bone(98,248,89,326,5.8))
pair("Tibia",bone(90,342,88,420,4.6))
pair("Fibula",bone(76,344,80,418,2.6))
# Organs: flat silhouettes with a few negative spaces for readability.
lung=path("M 111 105 C 102 98 94 105 88 118 C 81 132 76 149 79 162 C 82 171 93 171 103 166 C 112 160 113 144 113 129 Q 115 113 111 105 Z")
lung=cut(lung,line([(114,120),(104,127),(95,140)],2.2))
pair("Lung",lung)
heart=path("M 117 130 C 112 124 110 116 115 113 Q 119 111 121 122 L 124 127 L 126 117 Q 129 110 133 114 L 132 127 Q 138 120 141 125 L 137 136 C 148 143 143 157 137 165 Q 131 174 125 178 C 115 171 108 163 105 153 C 101 142 106 132 117 130 Z")
put("Heart",cut(heart,line([(124,137),(128,148),(125,164)],1.5),line([(128,148),(136,150)],1.2)))
put("Liver",path("M 81 174 C 92 166 112 169 126 174 Q 139 179 135 184 C 131 191 122 192 115 197 Q 101 203 87 198 C 81 195 78 185 81 174 Z"))
put("Stomach",path("M 138 161 L 145 161 Q 144 171 150 174 C 162 171 170 183 165 196 C 160 210 146 215 135 212 Q 125 210 119 205 L 124 199 Q 134 206 142 198 C 149 190 146 184 140 179 Q 135 172 138 161 Z"))
pair("Kidney",cut(path("M 90 193 C 80 192 76 204 80 215 C 84 226 96 223 99 214 C 100 209 92 211 92 205 Q 100 199 90 193 Z"),ellipse(98,207,4,5)))
gut=path("M 102 212 C 94 212 92 218 95 224 L 95 236 Q 96 242 103 241 L 113 241 L 113 247 L 120 247 L 120 236 L 102 235 L 102 221 L 138 221 L 138 234 Q 138 239 130 238 L 124 238 L 124 245 L 135 245 Q 145 243 145 234 L 145 218 Q 144 212 137 212 Z")
loops=union(line([(106,225),(132,225),(132,229),(108,229),(108,233),(129,233)],2.6))
put("Intestines",union(gut,loops))
brain=union(path("M 119 17 C 113 12 104 15 103 20 C 96 20 96 28 99 31 C 94 37 101 44 107 43 Q 112 48 119 43 Z"),path("M 121 17 C 127 12 136 15 137 20 C 144 20 144 28 141 31 C 146 37 139 44 133 43 Q 128 48 121 43 Z"))
put("Brain",cut(brain,line([(103,23),(109,25),(112,20)],1.4),line([(104,35),(111,32),(115,37)],1.4),line([(137,23),(131,25),(128,20)],1.4),line([(136,35),(129,32),(125,37)],1.4)))
pair("Eye",cut(path("M 100 48 Q 109 41 118 48 Q 109 55 100 48 Z"),ellipse(109,48,3.5,3.5)))
put("Nose",path("M 120 51 Q 117 56 115 59 Q 120 64 125 59 Q 123 56 120 51 Z"))

def rgba(alpha):
    im=Image.new("RGBA",alpha.size,(255,255,255,255));im.putalpha(alpha);return im

def shaded(alpha):
    # Soft grayscale volume and rim lighting without changing the hit mask.
    # Multiple erosion bands simulate distance to the silhouette edge.
    inner=alpha.filter(ImageFilter.MinFilter(11)).filter(ImageFilter.GaussianBlur(5))
    deep=alpha.filter(ImageFilter.MinFilter(27)).filter(ImageFilter.GaussianBlur(10))
    rim=ImageChops.subtract(alpha,alpha.filter(ImageFilter.MinFilter(5))).filter(ImageFilter.GaussianBlur(1.2))
    light=Image.new("L",alpha.size,105)
    light=ImageChops.add(light,inner.point(lambda v:int(v*.27)))
    light=ImageChops.add(light,deep.point(lambda v:int(v*.17)))
    light=ImageChops.add(light,rim.point(lambda v:int(v*.37)))
    im=Image.merge("RGBA",(light,light,light,alpha))
    return im

# The visible mannequin is a committed PNG, independently extracted
# from the accepted UI illustration. Shapes above are retained only as
# fallback region/organ masks. They no longer determine the surface body.
# All layer positions use the same 480 x 920 reference coordinate space.
SOURCE_DIR = Path(__file__).resolve().parent
TARGETS = {
    "Head_0": (208, 27, 277, 119),
    "Torso_0": (148, 110, 332, 437),
    "Shoulder_2": (144, 150, 190, 218),
    "Arm_2": (87, 153, 191, 429),
    "Hand_2": (84, 416, 122, 503),
    "Leg_2": (155, 388, 240, 864),
    "Foot_2": (190, 849, 240, 895),
    "Ear_2": (207, 63, 220, 93),
    "Eye_2": (217, 64, 238, 77),
    "Nose_0": (235, 75, 247, 91),
    "Jaw_0": (216, 87, 267, 116),
    "Tongue_0": (232, 96, 250, 104),
    "Skull_0": (211, 30, 273, 111),
    "Brain_0": (218, 37, 266, 80),
    "Spine_0": (231, 113, 247, 417),
    "Rib_0": (174, 168, 304, 274),
    "Pelvis_0": (181, 367, 296, 450),
    "Clavicle_2": (163, 151, 237, 179),
    "Humerus_2": (143, 177, 174, 289),
    "Radius_2": (110, 277, 151, 417),
    "Ulna_2": (120, 281, 159, 421),
    "Femur_2": (186, 435, 229, 607),
    "Tibia_2": (199, 621, 224, 853),
    "Fibula_2": (191, 623, 209, 850),
    "Lung_2": (184, 172, 235, 265),
    "Heart_0": (220, 216, 264, 277),
    "Liver_0": (175, 271, 244, 314),
    "Stomach_0": (246, 263, 298, 325),
    "Kidney_2": (182, 315, 213, 355),
    "Intestines_0": (203, 326, 276, 382),
}
for key, box in list(TARGETS.items()):
    if key.endswith("_2"):
        x0,y0,x1,y1=box
        TARGETS[key[:-1]+"1"]=(OUT[0]-x1,y0,OUT[0]-x0,y1)

def target_layer(alpha, key):
    target=TARGETS.get(key)
    if target is None:
        return alpha
    bbox=alpha.getbbox()
    if not bbox:
        raise ValueError("Empty anatomical region: "+key)
    x0,y0,x1,y1=target
    placed=Image.new("L",OUT)
    placed.paste(alpha.crop(bbox).resize((x1-x0,y1-y0),Image.Resampling.LANCZOS),(x0,y0))
    return placed

def source_layer(key, mask):
    # A completed independent transparent PNG can replace any artwork layer
    # without altering selection data. Full-canvas sources are not stretched.
    path=SOURCE_DIR/"AnatomyLayers"/(key+".png")
    if not path.is_file():
        return None
    with Image.open(path) as opened:
        im=opened.convert("RGBA")
    if im.size != OUT:
        raise ValueError("Replacement layer must share the 480x920 canvas: "+key)
    im.putalpha(ImageChops.multiply(im.getchannel("A"),mask))
    return im

def render(dest):
    dest.mkdir(parents=True,exist_ok=True)
    path=SOURCE_DIR/"BodySurface.png"
    if not path.is_file():
        raise FileNotFoundError("Missing authored source PNG: "+str(path))
    with Image.open(path) as opened:
        original=opened.convert("RGBA").resize(OUT,Image.Resampling.LANCZOS)
    # Smooth the compact grayscale source while preserving its exact alpha.
    alpha=original.getchannel("A")
    luminance=original.convert("L").filter(ImageFilter.GaussianBlur(.65))
    original=Image.merge("RGBA",(luminance,luminance,luminance,alpha))
    records=[]
    # Visible surface art and clickable region masks are independent.
    for key,m in layers.items():
        if key=="Skin_0":
            a=alpha
            art=original
        else:
            a=target_layer(m.resize(OUT,Image.Resampling.LANCZOS),key)
            a=ImageChops.multiply(a,alpha)
            art=source_layer(key,a)
            if art is None:
                # Existing schematic anatomical overlays are registered to
                # the new PNG. New independent layer art can replace them.
                is_internal=key.split("_")[0] in {"Skull","Jaw","Spine","Rib","Pelvis","Clavicle","Humerus","Radius","Ulna","Femur","Tibia","Fibula","Lung","Heart","Liver","Stomach","Kidney","Brain","Intestines"}
                art=shaded(a) if is_internal else rgba(a)
        box=a.getbbox()
        if not box:
            raise ValueError("Empty mask after registration: "+key)
        outline=ImageChops.subtract(a,a.filter(ImageFilter.MinFilter(5)))
        art.crop(box).save(dest/(key+".png"),optimize=True)
        rgba(a.crop(box)).save(dest/(key+"_mask.png"),optimize=True)
        rgba(outline.crop(box)).save(dest/(key+"_edge.png"),optimize=True)
        x,y,x2,y2=box
        records.append(f"{key}\t{x}\t{y}\t{x2-x}\t{y2-y}")
    (dest/"manifest.tsv").write_text("\n".join(records)+"\n",encoding="utf-8")
    assert len(records)>=40 and all((dest/(k+"_mask.png")).is_file() for k in layers)
    print(f"Prepared authored surface PNG, {len(records)} registered regions and independent selection masks to {dest}")
if __name__=="__main__":
    render(Path(sys.argv[1]))
