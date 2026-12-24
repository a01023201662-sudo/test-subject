"""Package masks segmented from the approved Surface / Skeleton / Organs artwork.
The source contours were extracted from the actual illustration, registered
to one 480x920 canvas, and simplified to preserve silhouettes and internal holes.
No AI generation or separate binary patch is needed at build time.
"""
from pathlib import Path
import sys
from PIL import Image, ImageDraw, ImageChops, ImageFilter

W,H=480,920
S=3
SIZE=(W*S,H*S)
OUT=(W,H)
SOURCE=Path(__file__).resolve().parent/"approved_anatomy.tsv"

def blank():return Image.new("L",SIZE)
def decode(line):
    result=[]
    for path in line.split("|"):
        hole=path.startswith("-")
        if hole:path=path[1:]
        assert len(path)%4==0 and len(path)>=12
        points=[(int(path[i:i+2],36),int(path[i+2:i+4],36)) for i in range(0,len(path),4)]
        assert all(0<=x<W and 0<=y<H for x,y in points)
        result.append((hole,points))
    return result
def draw_paths(paths,holes=True):
    m=blank()
    d=ImageDraw.Draw(m)
    # All positive components first, then holes, as exported from the source.
    for hole,pts in sorted(paths,key=lambda p:p[0]):
        if hole and not holes:continue
        d.polygon([(x*S,y*S) for x,y in pts],fill=0 if hole else 255)
    return m
def hull(pts):
    pts=sorted(set(pts))
    def cross(o,a,b):return (a[0]-o[0])*(b[1]-o[1])-(a[1]-o[1])*(b[0]-o[0])
    def half(seq):
        h=[]
        for p in seq:
            while len(h)>=2 and cross(h[-2],h[-1],p)<=0:h.pop()
            h.append(p)
        return h
    return half(pts)[:-1]+half(reversed(pts))[:-1]
def rgba(a):
    im=Image.new("RGBA",a.size,"white")
    im.putalpha(a)
    return im
def edge(a,w=2):return ImageChops.subtract(a,a.filter(ImageFilter.MinFilter(2*w+1)))
def down(m):return m.resize(OUT,Image.Resampling.LANCZOS)
def render(dest):
    dest.mkdir(parents=True,exist_ok=True)
    for old in dest.glob("*.png"):old.unlink()
    paths={}
    for line in SOURCE.read_text(encoding="utf-8").splitlines():
        if line.strip():
            key,value=line.split("\t")
            paths[key]=decode(value)
    assert len(paths)==50
    art={k:down(draw_paths(p)) for k,p in paths.items()}
    masks={k:down(draw_paths(p,False)) for k,p in paths.items()}
    skin=masks["Skin_0"]
    surface={"Skin","Head","Torso","Shoulder","Arm","Hand","Leg","Foot","Ear","Eye","Nose","Tongue"}
    # Surface children share their source boundaries; trim overlaps in the
    # same order used by the runtime's hit test.
    for side in ("1","2"):
        for key,child in (("Arm","Shoulder"),("Arm","Hand"),("Leg","Foot")):
            k=key+"_"+side
            masks[k]=ImageChops.subtract(masks[k],masks[child+"_"+side])
    for k in ("Head_0","Shoulder_1","Shoulder_2","Arm_1","Arm_2","Leg_1","Leg_2","Hand_1","Hand_2","Foot_1","Foot_2"):
        masks["Torso_0"]=ImageChops.subtract(masks["Torso_0"],masks[k])
    # The full rib cage is selectable; the visible image remains individual ribs.
    ribpoints=[p for hole,pts in paths["Rib_0"] if not hole for p in pts]
    masks["Rib_0"]=down(draw_paths([(False,hull(ribpoints))]))
    masks["Rib_0"]=ImageChops.subtract(masks["Rib_0"],masks["Spine_0"])
    # Hands and feet in skeletal view use the same actual body records as
    # their surface counterparts, with their own artwork and selection masks.
    for side in ("1","2"):
        for k,b in (("BoneHand","Hand"),("BoneFoot","Foot")):
            masks[k+"_"+side]=masks[b+"_"+side].copy()
    # Brain and heart preserve source folds/vessels as dark negative space.
    # Their full silhouette is clickable, even on a dark internal line.
    records=[]
    for k,a in masks.items():
        if k!="Skin_0":
            a=ImageChops.multiply(a,skin)
        name=k.split("_")[0]
        if name in surface:
            visible=edge(a,2 if k!="Skin_0" else 3)
        else:
            # Original flat filled bone / organ image; no texture or shading.
            visible=ImageChops.multiply(art[k],skin)
            visible=ImageChops.lighter(visible.point(lambda p:round(p*.83)),edge(visible,1))
        e=edge(a,3)
        box=ImageChops.lighter(a,visible).getbbox()
        if not box:raise ValueError("Empty source region: "+k)
        rgba(visible.crop(box)).save(dest/(k+".png"),optimize=True)
        rgba(a.crop(box)).save(dest/(k+"_mask.png"),optimize=True)
        rgba(e.crop(box)).save(dest/(k+"_edge.png"),optimize=True)
        x,y,x2,y2=box
        records.append(f"{k}\t{x}\t{y}\t{x2-x}\t{y2-y}")
    (dest/"manifest.tsv").write_text("\n".join(records)+"\n",encoding="utf-8")
    assert len(records)==50
    print("Prepared 50 source-extracted planar regions, with filled bones/organs and registered masks")
if __name__=="__main__":render(Path(sys.argv[1]))
