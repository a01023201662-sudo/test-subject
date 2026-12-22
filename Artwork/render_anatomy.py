"""Prepare outline PNGs from the v0.9.10 authored anatomy mask contours.
outline_source.tsv was traced from the previous Meridian-inspired image pack
at its original 480 x 920 registration. No old procedural mannequin is used.
"""
from pathlib import Path
import sys
from PIL import Image, ImageDraw, ImageChops, ImageFilter
W,H=480,920
S=3
SIZE=(W*S,H*S)
OUT=(W,H)
SOURCE=Path(__file__).resolve().parent/"outline_source.tsv"

def blank(): return Image.new("L",SIZE)
def smooth(points,rounds=2):
    for _ in range(rounds):
        points=[q for a,b in zip(points,points[1:]+points[:1]) for q in
            ((.82*a[0]+.18*b[0],.82*a[1]+.18*b[1]),(.18*a[0]+.82*b[0],.18*a[1]+.82*b[1]))]
    return points
def poly(mask,points,value=255,rounds=2):
    ImageDraw.Draw(mask).polygon([(round(x*S),round(y*S)) for x,y in smooth(points,rounds)],fill=value)
def decode(value):
    return [[tuple(map(int,p.split(","))) for p in line.split()] for line in value.split(";") if line]
def load_masks():
    masks={}
    for line in SOURCE.read_text(encoding="utf-8").splitlines():
        if not line.strip():continue
        key,outer,holes=line.split("\t")
        m=blank()
        for pts in decode(outer):poly(m,pts)
        for pts in decode(holes):poly(m,pts,0)
        masks[key]=m
    return masks
def rgba(a):
    im=Image.new("RGBA",a.size,"white")
    im.putalpha(a)
    return im
def cut(a,b):return ImageChops.subtract(a,b)
def edge(a,width=2):
    return cut(a,a.filter(ImageFilter.MinFilter(width*2+1)))
def down(m):return m.resize(OUT,Image.Resampling.LANCZOS)
def curve(mask,p0,p1,p2,p3,width=2):
    pts=[]
    for i in range(41):
        t=i/40;u=1-t
        pts.append(tuple(round(S*(u**3*p0[j]+3*u*u*t*p1[j]+3*u*t*t*p2[j]+t**3*p3[j])) for j in (0,1)))
    ImageDraw.Draw(mask).line(pts,fill=255,width=round(width*S),joint="curve")
def chest_lines():
    # Simplified rib curves registered to the original skeleton composite.
    # The actual selection region is the full rib cage, not the thin strokes.
    m=blank()
    for i in range(7):
        y=174+i*16
        left=186+max(0,i-3)*3
        curve(m,(234,y+3),(209,y+5),(left-7,y-6),(left,y-17),2.2)
        curve(m,(246,y+3),(271,y+5),(480-left+7,y-6),(480-left,y-17),2.2)
    curve(m,(234,161),(232,195),(233,223),(240,237),2)
    curve(m,(246,161),(248,195),(247,223),(240,237),2)
    return m
def render(dest):
    dest.mkdir(parents=True,exist_ok=True)
    for old in dest.glob("*.png"):old.unlink()
    masks=load_masks()
    skin=masks["Skin_0"]
    # Surface selections share the same outline; child regions take precedence.
    for side in ("1","2"):
        for name,child in (("Arm","Hand"),("Arm","Shoulder"),("Leg","Foot")):
            key=name+"_"+side
            masks[key]=cut(masks[key],masks[child+"_"+side])
    for name in ("Head_0","Arm_1","Arm_2","Shoulder_1","Shoulder_2","Leg_1","Leg_2"):
        masks["Torso_0"]=cut(masks["Torso_0"],masks[name])
    # Keep overlapping organ regions visually distinct. Their shared boundary
    # is also used for highlighting and hit testing.
    for k in ("Lung_1","Lung_2"):
        masks[k]=cut(masks[k],masks["Heart_0"])
    masks["Liver_0"]=cut(masks["Liver_0"],masks["Stomach_0"])
    # Limit every region to the actual skin silhouette.
    for k in masks:
        if k!="Skin_0":masks[k]=ImageChops.multiply(masks[k],skin)
    records=[]
    for k,m in masks.items():
        a=down(m)
        box=a.getbbox()
        if not box:raise ValueError("empty source region "+k)
        e=edge(a,2)
        art=e
        if k=="Skin_0":art=edge(a,3);e=art
        if k=="Rib_0":
            art=ImageChops.lighter(e,ImageChops.multiply(down(chest_lines()),a))
        if k=="Spine_0":
            # Vertebral separators only, no raster texture.
            detail=Image.new("L",OUT)
            d=ImageDraw.Draw(detail)
            for y in range(117,398,14):d.line((224,y,259,y),fill=255,width=1)
            art=ImageChops.lighter(e,ImageChops.multiply(detail,a))
        rgba(art.crop(box)).save(dest/(k+".png"),optimize=True)
        rgba(a.crop(box)).save(dest/(k+"_mask.png"),optimize=True)
        rgba(e.crop(box)).save(dest/(k+"_edge.png"),optimize=True)
        x,y,x2,y2=box
        records.append(f"{k}\t{x}\t{y}\t{x2-x}\t{y2-y}")
    (dest/"manifest.tsv").write_text("\n".join(records)+"\n",encoding="utf-8")
    assert len(records)==46
    print("Prepared",len(records),"registered outline layers from original anatomy masks")
if __name__=="__main__":render(Path(sys.argv[1]))
