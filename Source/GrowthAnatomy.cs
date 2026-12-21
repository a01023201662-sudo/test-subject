using System;
using System.Linq;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    // Independent authored PNG layers. The package contains the finished artwork;
    // gameplay only loads/caches textures and tests their original alpha masks.
    internal static class GrowthAnatomy
    {
        internal const int W=480,H=920;
        internal sealed class Zone
        {
            internal readonly string Name,Def;
            internal readonly int Side;
            internal string Key=>Def+"_"+Side;
            internal Texture2D Fill,Edge;
            internal byte[] Alpha;
            internal Rect Pixels;
            internal Vector2 MaskAnchor;
            internal bool Attempted;
            internal Zone(string name,string def,int side=0){Name=name;Def=def;Side=side;}
        }
        private static readonly Zone Skin=new Zone("피부","Skin");
        private static readonly Zone Bones=new Zone("골격","Skeleton");
        private static readonly Zone[] External={
            Skin,new Zone("몸통","Torso"),new Zone("머리","Head"),
            new Zone("오른팔","Arm",2),new Zone("왼팔","Arm",1),
            new Zone("오른어깨","Shoulder",2),new Zone("왼어깨","Shoulder",1),
            new Zone("오른손","Hand",2),new Zone("왼손","Hand",1),
            new Zone("오른다리","Leg",2),new Zone("왼다리","Leg",1),
            new Zone("오른발","Foot",2),new Zone("왼발","Foot",1)
        };
        private static readonly Zone[] Skeletal={
            new Zone("두개골","Skull"),new Zone("척추","Spine"),
            new Zone("늑골","Rib"),new Zone("골반","Pelvis"),
            new Zone("오른쇄골","Clavicle",2),new Zone("왼쇄골","Clavicle",1),
            new Zone("오른상완골","Humerus",2),new Zone("왼상완골","Humerus",1),
            new Zone("오른요골","Radius",2),new Zone("왼요골","Radius",1),
            new Zone("오른척골","Ulna",2),new Zone("왼척골","Ulna",1),
            new Zone("오른대퇴골","Femur",2),new Zone("왼대퇴골","Femur",1),
            new Zone("오른경골","Tibia",2),new Zone("왼경골","Tibia",1),
            new Zone("오른비골","Fibula",2),new Zone("왼비골","Fibula",1)
        };
        private static readonly Zone[] Organs={
            new Zone("오른폐","Lung",2),new Zone("왼폐","Lung",1),
            new Zone("심장","Heart"),new Zone("간","Liver"),new Zone("위","Stomach"),
            new Zone("오른신장","Kidney",2),new Zone("왼신장","Kidney",1),
            new Zone("뇌","Brain"),new Zone("오른귀","Ear",2),new Zone("왼귀","Ear",1),
            new Zone("오른눈","Eye",2),new Zone("왼눈","Eye",1),new Zone("코","Nose"),new Zone("턱","Jaw"),new Zone("혀","Tongue")
        };
        private static readonly Zone[] Zones=External.Concat(Skeletal).Concat(Organs).ToArray();
        private static readonly Zone[] SkeletonOrder=External.Concat(Organs).Concat(Skeletal).ToArray();
        private static Dictionary<string,Rect> manifest;
        private static string directory;
        private static bool manifestAttempted;
        private static void LoadManifest()
        {
            if(manifestAttempted)return;
            manifestAttempted=true;
            manifest=new Dictionary<string,Rect>();
            try
            {
                var mod=LoadedModManager.RunningModsListForReading.FirstOrDefault(m=>
                    string.Equals(m.PackageIdPlayerFacing,"yj.adaptiveexperiment",StringComparison.OrdinalIgnoreCase));
                if(mod==null)throw new InvalidOperationException("Adaptive Experiment content pack unavailable");
                directory=System.IO.Path.Combine(mod.RootDir,"1.7","AnatomyArt");
                if(!System.IO.Directory.Exists(directory))directory=System.IO.Path.Combine(mod.RootDir,"AnatomyArt");
                foreach(string line in System.IO.File.ReadAllLines(System.IO.Path.Combine(directory,"manifest.tsv")))
                {
                    var t=line.Split('\t');if(t.Length!=5)continue;
                    manifest[t[0]]=new Rect(int.Parse(t[1]),int.Parse(t[2]),int.Parse(t[3]),int.Parse(t[4]));
                }
            }
            catch(Exception e){Log.Error("[AE] Anatomy artwork manifest: "+e.Message);}
        }
        private static Texture2D LoadTexture(string name)
        {
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
            try
            {
                if(!tex.LoadImage(System.IO.File.ReadAllBytes(System.IO.Path.Combine(directory,name+".png"))))
                    throw new InvalidOperationException("Invalid PNG: "+name);
                tex.name="AE_Anatomy_"+name;tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;
                return tex;
            }
            catch{UnityEngine.Object.Destroy(tex);throw;}
        }
        private static bool Build(Zone z)
        {
            if(z==null)return false;
            if(z.Attempted)return z.Fill!=null&&z.Alpha!=null&&z.Edge!=null;
            z.Attempted=true;LoadManifest();
            if(!manifest.TryGetValue(z.Key,out z.Pixels))return false;
            try
            {
                z.Fill=LoadTexture(z.Key);
                z.Edge=LoadTexture(z.Key+"_edge");
                int w=z.Fill.width,h=z.Fill.height;
                if(w!=(int)z.Pixels.width||h!=(int)z.Pixels.height||z.Edge.width!=w||z.Edge.height!=h)
                    throw new InvalidOperationException("Artwork dimensions mismatch: "+z.Key);
                // Display art and hit-testing are separate PNGs registered to the same crop.
                Texture2D mask=null;
                try
                {
                    mask=LoadTexture(z.Key+"_mask");
                    if(mask.width!=w||mask.height!=h)throw new InvalidOperationException("Mask dimensions mismatch: "+z.Key);
                    var pixels=mask.GetPixels32();
                    z.Alpha=new byte[pixels.Length];
                    for(int i=0;i<pixels.Length;i++)z.Alpha[i]=pixels[i].a;
                }
                finally{if(mask!=null)UnityEngine.Object.Destroy(mask);}
                // Pick an actual opaque point, not the centre of an irregular bounding box.
                // Limb anchors sit inside the upper limb segment instead of the knee gap.
                float sumX=0,sumY=0,count=0;
                for(int yy=0;yy<h;yy++)for(int xx=0;xx<w;xx++)
                    if(z.Alpha[(h-1-yy)*w+xx]>=128){sumX+=xx;sumY+=yy;count++;}
                float aimX=count>0?sumX/count:w*.5f,aimY=count>0?sumY/count:h*.5f;
                if(z.Def=="Leg"||z.Def=="Arm")
                {
                    aimY=h*(z.Def=="Leg"?.30f:.40f);
                    int row=Mathf.Clamp(Mathf.RoundToInt(aimY),0,h-1),n=0;
                    float total=0;
                    for(int xx=0;xx<w;xx++)if(z.Alpha[(h-1-row)*w+xx]>=128){total+=xx;n++;}
                    if(n>0)aimX=total/n;
                }
                float best=float.MaxValue;
                z.MaskAnchor=new Vector2(aimX,aimY);
                for(int yy=0;yy<h;yy++)for(int xx=0;xx<w;xx++)
                {
                    if(z.Alpha[(h-1-yy)*w+xx]<128)continue;
                    float distance=(xx-aimX)*(xx-aimX)+(yy-aimY)*(yy-aimY);
                    if(distance<best){best=distance;z.MaskAnchor=new Vector2(xx+.5f,yy+.5f);}
                }
                z.Fill.Apply(false,true);z.Edge.Apply(false,true);
                return true;
            }
            catch(Exception e){Log.Error("[AE] Anatomy layer "+z.Key+": "+e.Message);return false;}
        }
        internal static Rect Fit(Rect area)
        {float w=Mathf.Min(area.width,area.height*W/H),h=w*H/W;return new Rect(area.center.x-w/2f,area.center.y-h/2f,w,h);}
        private static Rect LayerRect(Rect r,Zone z)=>new Rect(r.x+z.Pixels.x*r.width/W,r.y+z.Pixels.y*r.height/H,z.Pixels.width*r.width/W,z.Pixels.height*r.height/H);
        private static bool HasAlpha(Zone z,float x,float y)
        {
            if(!Build(z)||!z.Pixels.Contains(new Vector2(x,y)))return false;
            int px=(int)(x-z.Pixels.x),py=(int)(y-z.Pixels.y),w=(int)z.Pixels.width,h=(int)z.Pixels.height;
            return z.Alpha[(h-1-py)*w+px]>=64;
        }
        private static readonly Zone[] BoneLayer=new[]{Skin}.Concat(Skeletal).Concat(Organs.Where(z=>z.Def=="Jaw")).ToArray();
        private static readonly Zone[] OrganLayer=new[]{Skin}.Concat(Organs.Where(z=>z.Def=="Brain"||z.Def=="Heart"||z.Def=="Lung"||z.Def=="Liver"||z.Def=="Stomach"||z.Def=="Kidney")).ToArray();
        private static readonly Zone[] SurfaceLayer=External.Concat(Organs.Where(z=>z.Def=="Eye"||z.Def=="Ear"||z.Def=="Nose"||z.Def=="Jaw"||z.Def=="Tongue")).ToArray();
        internal static Zone[] VisibleZones(int layer)=>layer==1?BoneLayer:layer==2?OrganLayer:SurfaceLayer;
        internal static Vector2 Anchor(Rect image,Zone z)
        {
            if(z==Skin)return new Vector2(image.x+image.width*.72f,image.y+image.height*.24f);
            if(!Build(z))return image.center;
            return new Vector2(image.x+(z.Pixels.x+z.MaskAnchor.x)*image.width/W,
                image.y+(z.Pixels.y+z.MaskAnchor.y)*image.height/H);
        }
        internal static int LayerFor(Zone z)
        {if(z==null||z==Skin)return 0;if(z==Bones||Skeletal.Contains(z))return 1;return OrganLayer.Contains(z)?2:0;}
        private static Zone[] VisibleZones(bool skeleton)=>skeleton?SkeletonOrder:Zones;
        internal static Zone Hit(Rect r,Vector2 p,int layer,Pawn pawn)
        {
            if(!r.Contains(p)||r.width<=0||r.height<=0)return null;
            float x=(p.x-r.x)/r.width*W,y=(p.y-r.y)/r.height*H;
            var zones=VisibleZones(layer);
            for(int i=zones.Length-1;i>=0;i--)
            {
                var z=zones[i];
                if(((z==Skin&&layer==0)||Part(pawn,z)!=null)&&HasAlpha(z,x,y))return z;
            }
            return null;
        }
        internal static Zone ZoneFor(Pawn p,BodyPartRecord part)
            =>part==null?null:Zones.FirstOrDefault(z=>Part(p,z)==part);
        internal static BodyPartRecord Part(Pawn p,Zone z)
        {
            if(z==null||z==Skin||z==Bones)return null;
            var parts=p.RaceProps.body.AllParts.Where(x=>x.def.defName==z.Def||(z.Def=="Rib"&&x.def.defName=="Ribs")).ToList();
            if(parts.Count==0)return null;
            if(z.Side==0||parts.Count==1)return parts[0];
            // Match untranslated labels when available, then translated labels,
            // then the stable mirrored part order for vanilla human anatomy.
            foreach(var part in parts)
            {
                for(var a=part;a!=null;a=a.parent)
                {
                    string label=(a.untranslatedCustomLabel??"")+" "+(a.customLabel??"");
                    label=label.ToLowerInvariant();
                    if(z.Side==1&&(label.Contains("left")||label.Contains("왼")||label.Contains("좌측")))return part;
                    if(z.Side==2&&(label.Contains("right")||label.Contains("오른")||label.Contains("우측")))return part;
                }
            }
            return parts[Math.Min(z.Side-1,parts.Count-1)];
        }
        internal static bool IsSkin(Zone z)=>z==Skin;
        internal static bool IsBones(Zone z)=>z==Bones;
        internal static float Efficiency(Pawn p,Gene_AdaptiveCore c,Zone z)
        {if(z==Skin)return c.SkinEfficiency;if(z==Bones)return c.SkeletonEfficiency;var part=Part(p,z);return part==null?.5f:c.Efficiency(part);}
        internal static Color GrowthColor(float e)
        {
            float t=Mathf.Clamp01((e-.5f)/1.5f);
            return t<.5f?Color.Lerp(new Color(.31f,.35f,.42f),new Color(.59f,.62f,.66f),t*2f)
                :Color.Lerp(new Color(.59f,.62f,.66f),new Color(.98f,.79f,.62f),(t-.5f)*2f);
        }
        internal static string Status(Pawn p,Zone z)
        {var part=Part(p,z);return part==null?"":p.health.hediffSet.PartIsMissing(part)?"결손":!PartEfficiency.IsNatural(p.health.hediffSet,part)?"의체":"";}
        internal static void Draw(Rect r,Pawn p,Gene_AdaptiveCore c,Zone hover,Zone pin,bool skeleton)
            =>DrawLayers(r,p,c,hover,pin,VisibleZones(skeleton),skeleton?1:0);
        internal static void Draw(Rect r,Pawn p,Gene_AdaptiveCore c,Zone hover,Zone pin,int layer)
            =>DrawLayers(r,p,c,hover,pin,VisibleZones(layer),layer);
        private static readonly Texture2D[] fullLayers=new Texture2D[3];
        private static readonly bool[] fullLayerAttempted=new bool[3];
        private static Texture2D FullLayer(int layer)
        {
            if(layer<1||layer>2)return null;
            if(fullLayerAttempted[layer])return fullLayers[layer];
            fullLayerAttempted[layer]=true;LoadManifest();
            string name=layer==1?"SkeletonComposite":"OrganComposite";
            if(string.IsNullOrEmpty(directory)||!System.IO.File.Exists(System.IO.Path.Combine(directory,name+".png")))return null;
            try
            {
                var tex=LoadTexture(name);
                if(tex.width!=W||tex.height!=H)
                {UnityEngine.Object.Destroy(tex);throw new InvalidOperationException("Composite must match anatomy canvas: "+name);}
                tex.Apply(false,true);
                fullLayers[layer]=tex;
            }
            catch(Exception e){Log.Error("[AE] Anatomical composite "+name+": "+e.Message);}
            return fullLayers[layer];
        }
        private static void DrawLayers(Rect r,Pawn p,Gene_AdaptiveCore c,Zone hover,Zone pin,Zone[] zones,int layer)
        {
            var old=GUI.color;
            var composite=FullLayer(layer);
            try{
                foreach(var z in zones)
                {
                    if((z!=Skin&&Part(p,z)==null)||!Build(z))continue;
                    string status=Status(p,z);
                    Color col=status=="결손"?new Color(.5f,.19f,.22f):status=="의체"?new Color(.64f,.57f,.79f):GrowthColor(Efficiency(p,c,z));
                    if(z==Skin)col=layer==0?Color.white:new Color(1f,1f,1f,.61f);
                    else if(composite!=null&&status=="")continue;
                    else if(layer==0&&status==""&&z!=pin&&z!=hover)continue;
                    if(layer==1&&z!=Skin&&!Skeletal.Contains(z)&&z.Def!="Jaw")col=Color.Lerp(col,new Color(.13f,.16f,.20f),.72f);
                    Rect layerRect=LayerRect(r,z);
                    if(layer==0&&z!=Skin&&status=="")col=new Color(.96f,.75f,.59f,.23f);
                    if(layer!=0&&z!=Skin&&status=="")col=Color.Lerp(col,Color.white,.76f);
                    GUI.color=col;GUI.DrawTexture(layerRect,z.Fill);
                    if(z==Skin&&composite!=null)
                    {
                        GUI.color=Color.white;GUI.DrawTexture(r,composite,ScaleMode.StretchToFill);
                    }
                    else if(z!=Skin)
                    {
                        GUI.color=new Color(.08f,.10f,.14f,.40f);GUI.DrawTexture(layerRect,z.Edge);
                    }
                }
                
                if(zones.Contains(pin)&&Build(pin)){GUI.color=GrowthTheme.Teal;GUI.DrawTexture(LayerRect(r,pin),pin.Edge);}
                if(zones.Contains(hover)&&Build(hover)){GUI.color=Color.white;GUI.DrawTexture(LayerRect(r,hover),hover.Edge);}
            }finally{GUI.color=old;}
        }
    }

    public sealed partial class Dialog_ExperimentGrowth
    {
        private GrowthAnatomy.Zone pinnedZone,bodyHover;
        private BodyPartRecord pinnedPart;
        private bool pinnedSkin,pinnedBones,skeletonLayer;
        private int anatomyLayer;
        private bool bodyAuto=true,bodyInitial=true,bodyGroups;
        private float anatomyZoom=1f;
        private Vector2 anatomyPan;
        private bool anatomyDrag,anatomyMoved;
        private Vector2 anatomyDown;
        private bool bodyListOpen,bodyApplyChildren=true;
        private Vector2 bodyGroupScroll;
        private int narrowBodyPage=1;
        private Vector2 partScroll,detailScroll;
        private readonly HashSet<BodyPartRecord> expanded=new HashSet<BodyPartRecord>();
        private bool treeInitialized,scrollToPart;
        private int bodyFilter;
        private static readonly string[] Filters={"전체","머리·감각","흉부","복부","골격","상지","하지","피부"};
        private void Reveal(BodyPartRecord part)
        {
            for(var p=part;p!=null;p=p.parent)expanded.Add(p);
        }
        private void SelectZone(GrowthAnatomy.Zone z)
        {
            pinnedZone=z;pinnedPart=GrowthAnatomy.Part(pawn,z);
            pinnedSkin=GrowthAnatomy.IsSkin(z);pinnedBones=GrowthAnatomy.IsBones(z);
            Reveal(pinnedPart);detailScroll=Vector2.zero;if(z!=null)narrowBodyPage=2;
            if(pinnedPart!=null){bodyFilter=0;bodySearch="";scrollToPart=true;}
        }
        private void SelectPart(BodyPartRecord p,bool skin=false,bool bones=false)
        {pinnedZone=GrowthAnatomy.ZoneFor(pawn,p);pinnedPart=p;pinnedSkin=skin;pinnedBones=bones;Reveal(p);detailScroll=Vector2.zero;scrollToPart=true;narrowBodyPage=2;if(pinnedZone!=null)anatomyLayer=GrowthAnatomy.LayerFor(pinnedZone);}
        private bool MatchesFilter(BodyPartRecord p)
        {
            if(bodyFilter==0)return true;
            if(bodyFilter==4)return Gene_AdaptiveCore.IsSkeletalPart(p.def);
            if(bodyFilter==7)return false;
            for(var a=p;a!=null;a=a.parent)
            {
                string n=a.def.defName;
                if(bodyFilter==1&&(n=="Head"||n=="Neck"||n=="Skull"))return true;
                if(bodyFilter==2&&(n=="Heart"||n=="Lung"||n=="Rib"||n=="Ribs"))return true;
                if(bodyFilter==3&&(n=="Stomach"||n=="Liver"||n=="Kidney"||n=="Intestines"))return true;
                if(bodyFilter==5&&(n=="Shoulder"||n=="Arm"||n=="Hand"))return true;
                if(bodyFilter==6&&(n=="Leg"||n=="Foot"))return true;
            }
            return false;
        }
        private void DrawTree(Rect r,Gene_AdaptiveCore c)
        {
            GrowthTheme.PanelBox(r);
            GrowthTheme.Label(new Rect(r.x+7,r.y+5,r.width-14,27),"신체 구조 (계층)",GrowthTheme.Teal);
            string search=Widgets.TextField(new Rect(r.x+7,r.y+35,r.width-14,27),bodySearch);
            if(search!=bodySearch){bodySearch=search;partScroll=Vector2.zero;}
            var all=pawn.RaceProps.body.AllParts;
            if(!treeInitialized){foreach(var p in all)if(p.parent==null)expanded.Add(p);treeInitialized=true;}
            var children=all.ToLookup(p=>p.parent);
            bool searching=!string.IsNullOrWhiteSpace(bodySearch);
            bool filtering=bodyFilter!=0||searching;
            var include=new HashSet<BodyPartRecord>();
            if(filtering)
            {
                foreach(var p in all)
                    if(MatchesFilter(p)&&(string.IsNullOrWhiteSpace(bodySearch)||p.LabelCap.ToString().IndexOf(bodySearch,StringComparison.OrdinalIgnoreCase)>=0||p.def.defName.IndexOf(bodySearch,StringComparison.OrdinalIgnoreCase)>=0))
                        for(var a=p;a!=null;a=a.parent)include.Add(a);
            }
            var rows=new List<(BodyPartRecord Part,int Depth)>();
            void Visit(BodyPartRecord p,int depth)
            {
                if(filtering&&!include.Contains(p))return;
                rows.Add((p,depth));
                if(expanded.Contains(p)||searching)
                    foreach(var child in children[p])Visit(child,depth+1);
            }
            foreach(var root in children[null])Visit(root,0);
            bool showSkin=(bodyFilter==0||bodyFilter==7)&&(string.IsNullOrWhiteSpace(bodySearch)||"피부 Skin 전신 조직".IndexOf(bodySearch,StringComparison.OrdinalIgnoreCase)>=0);
            bool showBones=(bodyFilter==0||bodyFilter==4)&&string.IsNullOrWhiteSpace(bodySearch);
            var outer=new Rect(r.x+5,r.y+69,r.width-10,Mathf.Max(20,r.height-75));
            float total=(rows.Count+(showSkin?1:0)+(showBones?1:0))*28f;
            var view=new Rect(0,0,outer.width-16,Mathf.Max(outer.height,total));
            if(scrollToPart)
            {
                int index=rows.FindIndex(entry=>entry.Part==pinnedPart);
                if(index>=0)
                {
                    float target=(index+(showSkin?1:0)+(showBones?1:0))*28f;
                    if(target<partScroll.y||target+28f>partScroll.y+outer.height)
                        partScroll.y=Mathf.Clamp(target-outer.height*.35f,0f,Mathf.Max(0,view.height-outer.height));
                }
                scrollToPart=false;
            }
            Widgets.BeginScrollView(outer,ref partScroll,view);
            float y=0;
            if(showSkin){if(GrowthTheme.Button(new Rect(0,y,view.width,26),"피부 · 전신",pinnedSkin)){SelectPart(null,true);bodyListOpen=false;}y+=28;}
            if(showBones){if(GrowthTheme.Button(new Rect(0,y,view.width,26),"골격 · 전체",pinnedBones)){SelectPart(null,false,true);skeletonLayer=true;anatomyLayer=1;bodyListOpen=false;}y+=28;}
            foreach(var entry in rows)
            {
                var p=entry.Part;float indent=Mathf.Min(entry.Depth*12f,Mathf.Max(0,view.width-103f));
                Rect row=new Rect(indent,y,view.width-indent,26);
                if(pinnedPart==p)Widgets.DrawBoxSolid(row,new Color(.15f,.34f,.33f));
                else if(Mouse.IsOver(row))Widgets.DrawBoxSolid(row,GrowthTheme.Track);
                bool has=children[p].Any(child=>!filtering||include.Contains(child)),open=expanded.Contains(p)||searching;
                if(has)
                {
                    var toggle=new Rect(row.x,row.y,19,26);
                    GrowthTheme.Label(toggle,open?"▼":"▶",GrowthTheme.Teal,TextAnchor.MiddleCenter);
                    if(Widgets.ButtonInvisible(toggle)&&!searching){if(!expanded.Add(p))expanded.Remove(p);}
                }
                string status=pawn.health.hediffSet.PartIsMissing(p)?"결손":!PartEfficiency.IsNatural(pawn.health.hediffSet,p)?"의체":c.Efficiency(p).ToString("P0");
                Color color=status=="결손"?GrowthTheme.Danger:status=="의체"?GrowthTheme.Purple:GrowthAnatomy.GrowthColor(c.Efficiency(p));
                var label=new Rect(row.x+20,row.y,Mathf.Max(15,row.width-67),26);
                GrowthTheme.Label(label,p.LabelCap.ToString().Truncate(label.width),pinnedPart==p?GrowthTheme.Teal:Color.white);
                GrowthTheme.Label(new Rect(row.xMax-46,row.y,44,26),status,color,TextAnchor.MiddleRight);
                if(Widgets.ButtonInvisible(new Rect(row.x+20,row.y,row.width-20,26))){SelectPart(p);bodyListOpen=false;}
                y+=28;
            }
            Widgets.EndScrollView();
        }
        private void SetFilter(int i)
        {
            bodyFilter=i;bodySearch="";partScroll=Vector2.zero;
            if(i==4)skeletonLayer=true;else skeletonLayer=false;
        }
        private static readonly string[] BodyGroupNames={"기동계","조작계","중심골격계","외피계","감각계","신경계","순환계","호흡계","소화계","대사계","여과계"};
        private void DrawAnatomicalBody(Rect r,Gene_AdaptiveCore c)
        {
            if(bodyInitial)
            {
                bodyInitial=false;
                SelectZone(GrowthAnatomy.VisibleZones(0).FirstOrDefault(z=>GrowthAnatomy.IsSkin(z)));
                narrowBodyPage=1;
            }
            AtlasTextures();
            bool wide=r.width>=640;
            if(wide)
            {
                float lw=Mathf.Clamp(r.width*.13f,82,130),rw=Mathf.Clamp(r.width*.39f,245,435);
                Rect left=new Rect(r.x,r.y,lw,r.height);
                Rect center=new Rect(left.xMax+6,r.y,r.width-lw-rw-12,r.height);
                Rect right=new Rect(center.xMax+6,r.y,rw,r.height);
                DrawBodyLayerMenu(left);
                DrawAnatomyViewer(center,c);
                DrawBodyRight(right,c);
            }
            else
            {
                string[] pages={"계통","신체","상세"};
                float w=(r.width-6)/3;
                for(int i=0;i<3;i++)
                    if(GrowthTheme.Button(new Rect(r.x+i*(w+3),r.y,w,27),pages[i],narrowBodyPage==i))narrowBodyPage=i;
                var body=new Rect(r.x,r.y+32,r.width,Mathf.Max(25,r.height-32));
                if(narrowBodyPage==0)DrawBodyGroupPriorities(body,c);
                else if(narrowBodyPage==1)
                {
                    float lw=Mathf.Clamp(body.width*.19f,70,100);
                    DrawBodyLayerMenu(new Rect(body.x,body.y,lw,body.height));
                    DrawAnatomyViewer(new Rect(body.x+lw+4,body.y,body.width-lw-4,body.height),c);
                }
                else DrawBodyRight(body,c);
            }
        }
        private void DrawBodyLayerMenu(Rect r)
        {
            string[] modes={"자동","표면","골격","내장"};
            float step=Mathf.Clamp((r.height-108)/4,28,55);
            float y=r.y+Mathf.Max(4,(r.height-step*4-82)*.40f);
            for(int i=0;i<4;i++)
            {
                bool active=i==0?bodyAuto:!bodyAuto&&anatomyLayer==i-1;
                Rect row=new Rect(r.x+3,y+i*step,r.width-6,step-2);
                Vector2 point=new Vector2(row.x+9,row.center.y);
                if(Event.current.type==EventType.Repaint)
                {
                    if(i<3)Widgets.DrawLine(point,point+new Vector2(0,step),new Color(.33f,.35f,.40f),.8f);
                    if(active)AtlasTex(atlasGlow,AtlasRect(point,14),new Color(1f,.66f,.40f,.9f));
                    AtlasTex(atlasDisc,AtlasRect(point,active?3.8f:2.1f),active?GrowthTheme.Teal:GrowthTheme.Muted);
                }
                GrowthTheme.Label(new Rect(row.x+19,row.y,row.width-19,row.height),modes[i],active?GrowthTheme.Teal:GrowthTheme.Muted);
                if(Widgets.ButtonInvisible(row))
                {
                    bodyAuto=i==0;
                    if(i>0)
                    {
                        anatomyLayer=i-1;skeletonLayer=anatomyLayer==1;
                        if(pinnedZone!=null&&GrowthAnatomy.LayerFor(pinnedZone)!=anatomyLayer)SelectZone(null);
                    }
                    else if(pinnedZone!=null)anatomyLayer=GrowthAnatomy.LayerFor(pinnedZone);
                }
            }
            float bottom=r.yMax-68;
            if(GrowthTheme.Button(new Rect(r.x+2,bottom,r.width-4,27),"성장 계통",bodyGroups))
            {bodyGroups=!bodyGroups;bodyListOpen=false;if(r.width<120)narrowBodyPage=bodyGroups?0:1;}
            if(GrowthTheme.Button(new Rect(r.x+2,bottom+31,r.width-4,27),"초기 배율"))
            {anatomyZoom=1f;anatomyPan=Vector2.zero;}
        }
        private void DrawBodyRight(Rect r,Gene_AdaptiveCore c)
        {
            float w=r.width-12;
            GrowthTheme.Label(new Rect(r.x+6,r.y,w*.54f,23),"바이오매스",GrowthTheme.Muted,TextAnchor.MiddleLeft,GameFont.Tiny);
            GrowthTheme.Label(new Rect(r.x+6+w*.54f,r.y,w*.46f,23),"종합 성장도",GrowthTheme.Muted,TextAnchor.MiddleRight,GameFont.Tiny);
            GrowthTheme.Label(new Rect(r.x+6,r.y+23,w*.54f,27),$"{c.Biomass:F1} / {c.BiomassCapacity:F0}",Color.white);
            GrowthTheme.Label(new Rect(r.x+6+w*.54f,r.y+23,w*.46f,27),c.AverageGrowthEfficiency.ToString("P0"),GrowthTheme.Teal,TextAnchor.MiddleRight,GameFont.Medium);
            Widgets.DrawBoxSolid(new Rect(r.x+6,r.y+52,w,1),GrowthTheme.Track);
            float bw=(w-8)/3;
            if(GrowthTheme.Button(new Rect(r.x+6,r.y+57,bw,27),"부위",!bodyListOpen&&!bodyGroups)){bodyListOpen=false;bodyGroups=false;}
            if(GrowthTheme.Button(new Rect(r.x+10+bw,r.y+57,bw,27),"목록",bodyListOpen))
            {bodyListOpen=true;bodyGroups=false;bodyFilter=0;bodySearch="";Reveal(pinnedPart);scrollToPart=true;}
            if(GrowthTheme.Button(new Rect(r.x+14+2*bw,r.y+57,bw,27),"계통",bodyGroups)){bodyGroups=true;bodyListOpen=false;}
            Rect detail=new Rect(r.x,r.y+89,r.width,Mathf.Max(20,r.height-89));
            if(bodyGroups)DrawBodyGroupPriorities(detail,c);
            else if(bodyListOpen)DrawTree(detail,c);
            else DrawPartDetail(detail,c,bodyHover);
        }
        private void DrawAnatomyViewer(Rect r,Gene_AdaptiveCore c)
        {
            int quickCols=r.width>=440?9:5;
            float quickH=quickCols==9?48:80;
            Rect canvas=new Rect(r.x,r.y+3,r.width,Mathf.Max(25,r.height-quickH-5));
            if(bodyAuto&&pinnedZone!=null)anatomyLayer=GrowthAnatomy.LayerFor(pinnedZone);
            Rect local=new Rect(0,0,canvas.width,canvas.height);
            GUI.BeginGroup(canvas);
            try
            {
                var e=Event.current;Vector2 mouse=e.mousePosition;
                if(e.type==EventType.ScrollWheel&&local.Contains(mouse))
                {
                    float old=anatomyZoom;
                    anatomyZoom=Mathf.Clamp(old*Mathf.Pow(1.12f,-e.delta.y),1,3.5f);
                    anatomyPan=mouse-local.center-(mouse-local.center-anatomyPan)*(anatomyZoom/old);e.Use();
                }
                Rect fit=GrowthAnatomy.Fit(local.ContractedBy(4));
                Rect image=new Rect(local.center.x+anatomyPan.x-fit.width*anatomyZoom/2,local.center.y+anatomyPan.y-fit.height*anatomyZoom/2,fit.width*anatomyZoom,fit.height*anatomyZoom);
                var zones=GrowthAnatomy.VisibleZones(anatomyLayer);
                var points=zones.Where(z=>GrowthAnatomy.IsSkin(z)?anatomyLayer==0:GrowthAnatomy.Part(pawn,z)!=null)
                    .Where(z=>anatomyLayer!=0||GrowthAnatomy.IsSkin(z)||z.Def=="Head"||z.Def=="Arm"||z.Def=="Hand"||z.Def=="Leg"||z.Def=="Foot"||z.Def=="Eye"||z.Def=="Ear")
                    .Select(z=>(Zone:z,Point:GrowthAnatomy.IsSkin(z)?new Vector2(image.center.x,image.y+image.height*.30f):GrowthAnatomy.Anchor(image,z))).ToList();
                var hover=local.Contains(mouse)?GrowthAnatomy.Hit(image,mouse,anatomyLayer,pawn):null;
                var near=points.OrderBy(x=>(x.Point-mouse).sqrMagnitude).FirstOrDefault();
                if(local.Contains(mouse)&&near.Zone!=null&&(near.Point-mouse).sqrMagnitude<100)hover=near.Zone;
                bodyHover=hover;
                if(e.type==EventType.MouseDown&&e.button==0&&local.Contains(mouse)){anatomyDrag=true;anatomyMoved=false;anatomyDown=mouse;e.Use();}
                if(e.type==EventType.MouseDrag&&anatomyDrag)
                {if((mouse-anatomyDown).sqrMagnitude>16)anatomyMoved=true;if(anatomyMoved)anatomyPan+=e.delta;e.Use();}
                if(e.type==EventType.MouseUp&&e.button==0&&anatomyDrag)
                {
                    anatomyDrag=false;
                    if(!anatomyMoved&&local.Contains(mouse)){SelectZone(hover);bodyListOpen=false;bodyGroups=false;}
                    e.Use();
                }
                GrowthAnatomy.Draw(image,pawn,c,hover,pinnedZone,anatomyLayer);
                if(Event.current.type==EventType.Repaint)
                    foreach(var item in points)
                    {
                        var p=item.Point;var z=item.Zone;
                        if(!local.Contains(p))continue;
                        bool selected=z==pinnedZone,over=z==hover;
                        string state=GrowthAnatomy.Status(pawn,z);
                        Color col=state=="결손"?GrowthTheme.Danger:state=="의체"?GrowthTheme.Purple:selected||over?GrowthTheme.Teal:Color.Lerp(GrowthAnatomy.GrowthColor(GrowthAnatomy.Efficiency(pawn,c,z)),new Color(.80f,.80f,.78f),.55f);
                        if(selected||over)AtlasTex(atlasGlow,AtlasRect(p,selected?21:13),new Color(1f,.63f,.38f,.9f));
                        AtlasTex(atlasRing,AtlasRect(p,selected?8:5),new Color(col.r,col.g,col.b,.58f));
                        AtlasTex(atlasDisc,AtlasRect(p,selected?3.8f:2.5f),col);
                    }
                if(hover!=null)
                {
                    string state=GrowthAnatomy.Status(pawn,hover);
                    TooltipHandler.TipRegion(new Rect(mouse.x-8,mouse.y-8,16,16),hover.Name+" · "+(state==""?GrowthAnatomy.Efficiency(pawn,c,hover).ToString("P1"):state));
                }
            }
            finally{GUI.EndGroup();}
            string[] defs={"Skin","Skeleton","Lung","Stomach","Heart","Liver","Brain","Kidney","Eye"};
            string[] labels={"피부","골격","폐","위","심장","간","뇌","신장","감각"};
            float bw=r.width/quickCols;
            for(int i=0;i<defs.Length;i++)
            {
                string def=defs[i];
                Rect rr=new Rect(r.x+(i%quickCols)*bw,r.yMax-quickH+(i/quickCols)*38,bw-2,37);
                bool selected=def=="Skeleton"?pinnedBones:pinnedZone?.Def==def;
                if(Event.current.type==EventType.Repaint)
                {
                    Color col=selected?GrowthTheme.Teal:GrowthTheme.Muted;
                    DrawOrganIcon(i,new Vector2(rr.center.x,rr.y+10),9,col);
                    if(selected)Widgets.DrawBoxSolid(new Rect(rr.x+4,rr.yMax-1.5f,rr.width-8,1.5f),col);
                }
                GrowthTheme.Label(new Rect(rr.x,rr.y+19,rr.width,16),labels[i],selected?GrowthTheme.Teal:GrowthTheme.Muted,TextAnchor.MiddleCenter,GameFont.Tiny);
                if(Widgets.ButtonInvisible(rr))
                {
                    if(def=="Skeleton"){SelectPart(null,false,true);anatomyLayer=1;bodyAuto=false;}
                    else
                    {
                        var z=Enumerable.Range(0,3).SelectMany(k=>GrowthAnatomy.VisibleZones(k)).FirstOrDefault(k=>k.Def==def&&(GrowthAnatomy.IsSkin(k)||GrowthAnatomy.Part(pawn,k)!=null));
                        if(z!=null){SelectZone(z);anatomyLayer=GrowthAnatomy.LayerFor(z);}
                    }
                    bodyGroups=false;bodyListOpen=false;
                }
            }
        }
        private static readonly float[][][] OrganIcons={
            new[]{new[]{-1f,-.5f,-.55f,-.72f,0f,-.38f,.55f,-.60f,1f,-.38f},new[]{-1f,.15f,-.55f,-.07f,0f,.27f,.55f,.05f,1f,.27f},new[]{-1f,.8f,-.55f,.58f,0f,.92f,.55f,.70f,1f,.92f}},
            new[]{new[]{-.85f,.55f,-.98f,.25f,-.75f,.03f,-.48f,.17f,.17f,-.48f,.03f,-.75f,.25f,-.98f,.55f,-.85f,.75f,-.65f,.62f,-.37f,.37f,-.30f,-.30f,.37f,-.37f,.62f,-.65f,.75f,-.85f,.55f}},
            new[]{new[]{0f,-.93f,0f,-.35f,-.25f,-.05f},new[]{-.25f,-.58f,-.72f,-.30f,-.95f,.38f,-.73f,.80f,-.32f,.69f,-.20f,.26f,-.25f,-.58f},new[]{.25f,-.58f,.72f,-.30f,.95f,.38f,.73f,.80f,.32f,.69f,.20f,.26f,.25f,-.58f}},
            new[]{new[]{.18f,-.93f,.36f,-.93f,.33f,-.47f,.75f,-.52f,.95f,-.12f,.76f,.47f,.36f,.77f,-.33f,.82f,-.87f,.59f,-.73f,.38f,-.25f,.50f,.05f,.12f,.03f,-.43f,.18f,-.93f}},
            new[]{new[]{0f,.88f,-.86f,.02f,-.96f,-.45f,-.68f,-.79f,-.31f,-.77f,0f,-.43f,.31f,-.77f,.68f,-.79f,.96f,-.45f,.86f,.02f,0f,.88f},new[]{-.70f,.04f,-.30f,.04f,-.12f,-.28f,.18f,.28f,.35f,.02f,.69f,.02f}},
            new[]{new[]{-.96f,-.40f,-.55f,-.65f,.43f,-.54f,.98f,-.25f,.61f,.10f,.05f,.20f,-.29f,.72f,-.76f,.57f,-.96f,-.40f},new[]{.12f,-.50f,.05f,.20f}},
            new[]{new[]{0f,-.83f,-.32f,-.92f,-.69f,-.75f,-.91f,-.30f,-.84f,.10f,-.65f,.32f,-.65f,.65f,-.24f,.80f,0f,.62f,.24f,.80f,.65f,.65f,.65f,.32f,.84f,.10f,.91f,-.30f,.69f,-.75f,.32f,-.92f,0f,-.83f,0f,.62f}},
            new[]{new[]{-.37f,-.82f,-.76f,-.70f,-.92f,-.21f,-.82f,.49f,-.43f,.76f,-.15f,.49f,-.20f,.10f,-.48f,-.12f,-.20f,-.38f,-.37f,-.82f},new[]{.37f,-.82f,.76f,-.70f,.92f,-.21f,.82f,.49f,.43f,.76f,.15f,.49f,.20f,.10f,.48f,-.12f,.20f,-.38f,.37f,-.82f}},
            new[]{new[]{-1f,0f,-.66f,-.40f,0f,-.63f,.66f,-.40f,1f,0f,.66f,.40f,0f,.63f,-.66f,.40f,-1f,0f},new[]{0f,-.32f,.31f,0f,0f,.32f,-.31f,0f,0f,-.32f}}
        };
        private static void DrawOrganIcon(int index,Vector2 p,float size,Color color)
        {
            foreach(var path in OrganIcons[index])
                for(int j=2;j+1<path.Length;j+=2)
                    Widgets.DrawLine(p+new Vector2(path[j-2],path[j-1])*size,p+new Vector2(path[j],path[j+1])*size,color,1.2f);
        }
        private void DrawBodyGroupPriorities(Rect r,Gene_AdaptiveCore c)
        {
            GrowthTheme.PanelBox(r);
            var outer=r.ContractedBy(6);
            var view=new Rect(0,0,Mathf.Max(30,outer.width-16),Mathf.Max(outer.height,675));
            Widgets.BeginScrollView(outer,ref bodyGroupScroll,view);
            float w=view.width;
            GrowthTheme.Label(new Rect(0,0,w,27),"신체 성장",GrowthTheme.Teal,TextAnchor.MiddleLeft,GameFont.Medium);
            GrowthTheme.Metric(new Rect(0,29,w,32),"종합 성장도",c.AverageGrowthEfficiency.ToString("P0"),(c.AverageGrowthEfficiency-.5f)/1.5f,GrowthTheme.Teal);
            GrowthTheme.Resource(new Rect(0,66,w,60),c,true);
            GrowthTheme.Label(new Rect(0,132,w,25),"성장 우선도 · 기능 계통",GrowthTheme.Muted);
            for(int i=0;i<BodyGroupNames.Length;i++)
            {
                int g=i;var parts=pawn.RaceProps.body.AllParts.Where(p=>Gene_AdaptiveCore.BodyGroup(p)==g).ToList();
                float avg=i==3?c.SkinEfficiency:parts.Count==0?.5f:parts.Average(p=>c.Efficiency(p));
                int old=c.GroupPriority(g);float y=161+i*37;
                GrowthTheme.Label(new Rect(0,y,w*.62f,20),BodyGroupNames[i],Color.white,TextAnchor.MiddleLeft,GameFont.Tiny);
                GrowthTheme.Label(new Rect(w*.62f,y,w*.38f,20),avg.ToString("P0")+" · "+old,GrowthTheme.Teal,TextAnchor.MiddleRight,GameFont.Tiny);
                int next=Mathf.RoundToInt(Widgets.HorizontalSlider(new Rect(1,y+21,w-2,14),old,0,100,roundTo:1));
                if(next!=old)c.SetGroupPriority(g,next);
            }
            float bottom=161+BodyGroupNames.Length*37;
            if(GrowthTheme.Button(new Rect(0,bottom,w,27),"프리셋"))OpenPriorityPresets(c);
            if(GrowthTheme.Button(new Rect(0,bottom+32,w,27),"균등 자동 분배"))Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("개별 우선도를 포함해 모두 50으로 초기화할까요?",c.ResetPriorityGroups));
            if(GrowthTheme.Button(new Rect(0,bottom+64,w,27),"복합 생체 능력"))Find.WindowStack.Add(new Dialog_CompositeBiology(pawn));
            Widgets.EndScrollView();
        }
        private static void OpenPriorityPresets(Gene_AdaptiveCore c)
        {
            var options=new List<FloatMenuOption>();
            for(int i=1;i<=3;i++)
            {
                int slot=i;
                options.Add(new FloatMenuOption("프리셋 "+slot+" 저장",()=>Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("현재 설정을 프리셋 "+slot+"에 저장할까요?",()=>c.SavePriorityPreset(slot)))));
                if(c.HasPriorityPreset(slot))options.Add(new FloatMenuOption("프리셋 "+slot+" 불러오기",()=>c.LoadPriorityPreset(slot)));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
        private void DrawPartDetail(Rect r,Gene_AdaptiveCore c,GrowthAnatomy.Zone hover)
        {
            bool pinned=pinnedZone!=null||pinnedPart!=null||pinnedSkin||pinnedBones;
            var z=pinned?pinnedZone:hover;
            var p=pinned?pinnedPart:GrowthAnatomy.Part(pawn,z);
            bool skin=pinned?pinnedSkin:GrowthAnatomy.IsSkin(z),bones=pinned?pinnedBones:GrowthAnatomy.IsBones(z);
            GrowthTheme.Label(new Rect(r.x+8,r.y+5,r.width-92,24),pinned?"선택 부위":"부위 미리보기",GrowthTheme.Muted);
            if(pinned&&GrowthTheme.Button(new Rect(r.xMax-78,r.y+5,72,24),"선택 해제")){SelectZone(null);return;}
            if(p==null&&!skin&&!bones){GrowthTheme.Label(new Rect(r.x+8,r.y+66,r.width-16,52),"장기에 커서를 올리거나 클릭하세요.",GrowthTheme.Muted);return;}
            var outer=new Rect(r.x+5,r.y+33,r.width-10,Mathf.Max(20,r.height-39));
            var view=new Rect(0,0,Mathf.Max(20,outer.width-16),850);
            Widgets.BeginScrollView(outer,ref detailScroll,view);
            float w=view.width-12,y=5; string name=skin?"피부":bones?"골격":p.LabelCap.ToString();
            string def=skin?"Skin":bones?"Skeleton":p.def.defName;
            bool natural=skin||bones||(!pawn.health.hediffSet.PartIsMissing(p)&&PartEfficiency.IsNatural(pawn.health.hediffSet,p));
            float eff=skin?c.SkinEfficiency:bones?c.SkeletonEfficiency:c.Efficiency(p);
            float pot=skin?c.SkinPotential:bones?eff:c.Potential(p);
            GrowthTheme.Label(new Rect(6,y,w,30),name,GrowthTheme.Teal,TextAnchor.MiddleLeft,GameFont.Medium);y+=33;
            if(p?.parent!=null){GrowthTheme.Label(new Rect(6,y,w,24),p.parent.LabelCap.ToString()+" > "+name,GrowthTheme.Muted);y+=26;}
            GrowthTheme.Metric(new Rect(6,y,w,32),"성장도",eff.ToString("P1"),(eff-.5f)/1.5f,GrowthTheme.Teal);y+=39;
            if(!bones){GrowthTheme.Metric(new Rect(6,y,w,32),"자연 적응 한계",pot.ToString("P1"),(pot-.5f)/1.5f,GrowthTheme.Blue);y+=39;}
            if(!natural){GrowthTheme.Label(new Rect(6,y,w,26),pawn.health.hediffSet.PartIsMissing(p)?"결손 · 성장 중단":"의체 · 자연 성장 미적용",GrowthTheme.Warning);y+=30;}
            GrowthTheme.Label(new Rect(6,y,w,28),"기관 효과",GrowthTheme.Teal);y+=30;
            string[] effects=def switch
            {
                "Heart"=>new[]{"자연 회복 ×"+c.HeartHealingFactor.ToString("F2"),"125% · 조직재생","150% · 소결손 복원","175% · 사지·내장 복원","200% · 강제재생 / 과충전","생명순환 · "+c.ClotStatus},
                "Stomach"=>new[]{"영양 저장량 ×"+c.StomachCapacityFactor.ToString("F1"),"125/150/175/200%: ×1.5/2/2.5/3"},
                "Liver"=>new[]{"150% · 약한 약물 면역: "+(c.SoftDrugDefense?"활성":"잠김"),"200% · 강한 약물 면역: "+(c.HardDrugDefense?"활성":"잠김"),"175% 간·신장: 기계입자 면역"},
                "Kidney"=>new[]{"175% 간·양쪽 신장: 기계입자 면역","200% 간·신장·심장·뇌: 메탈호러 면역"},
                "Brain"=>new[]{"200% · 치매 예방","척추 200% + 뇌 175/200%: 크로노스 ×4/5"},
                "Spine"=>new[]{"150/175/200% · 크로노스 ×1.5/2/3","200% · 요통 예방"},
                "Skin"=>new[]{"150% · 적정 온도 ±10도","가연성 배율 "+c.SkinFlammabilityFactor.ToString("P0")},
                "Skeleton"=>new[]{"150% · 최대 HP ×1.25","200% · 최대 HP ×1.5","현재 ×"+c.SkeletonHpFactor.ToString("F2")},
                "Eye"=>new[]{"150% · 어둠 적응","200% · 백내장 예방"},
                "Ear"=>new[]{"200% · 청력 손실 예방"},
                "Lung"=>new[]{"200% · 천식 예방","생명순환 · "+c.ClotStatus},
                _=>new[]{Gene_AdaptiveCore.IsSkeletalPart(p?.def)?"골격 최대 HP ×"+c.SkeletonHpFactor.ToString("F2"):"기본 신체 능률 성장","추가 특수 효과 없음"}
            };
            foreach(string e in effects){GrowthTheme.Label(new Rect(6,y,w,30),e,GrowthTheme.Muted);y+=31;}
            if(!bones&&natural)
            {
                int pr=skin?c.SkinPriority:c.Priority(p);
                if(!skin)
                {
                    bool inherit=c.InheritsPriority(p);
                    if(GrowthTheme.Button(new Rect(6,y,w,26),inherit?"계통 우선도 상속: 켜짐":"개별 우선도 적용",inherit,pinned))c.SetInheritedPriority(p,!inherit);
                    y+=31;
                }
                GrowthTheme.Label(new Rect(6,y,w,25),"성장 우선도  "+pr,GrowthTheme.Muted);y+=27;
                int next=Mathf.RoundToInt(Widgets.HorizontalSlider(new Rect(6,y,w,21),pr,0,100,roundTo:1));
                if(pinned&&next!=pr)
                {
                    if(skin)c.SetSkinPriority(next);
                    else
                    {
                        c.SetPriority(p,next);
                        if(bodyApplyChildren&&p.parent!=null&&p.def.defName!="Head")
                            foreach(var child in pawn.RaceProps.body.AllParts)
                                for(var a=child.parent;a!=null;a=a.parent)
                                    if(a==p){c.SetPriority(child,next);break;}
                    }
                }
                y+=27;
                if(GrowthTheme.Button(new Rect(6,y,w,26),pr==100?"집중 우선도 · 100":"집중 우선도 · 100으로 설정",pr==100,pinned&&pr!=100))
                {if(skin)c.SetSkinPriority(100);else c.SetPriority(p,100);}
                TooltipHandler.TipRegion(new Rect(6,y,w,26),"선택 부위의 상대 우선도만 100으로 설정합니다. 총 투자 예산이나 다른 부위의 우선도는 변경하지 않습니다.");
                y+=31;
                if(!skin&&p!=null&&p.parent!=null&&p.def.defName!="Head")
                {
                    if(GrowthTheme.Button(new Rect(6,y,w,26),bodyApplyChildren?"하위 부위 함께 적용":"선택 부위만 적용",bodyApplyChildren))bodyApplyChildren=!bodyApplyChildren;
                    y+=31;
                }
                if(Prefs.DevMode)
                {
                    if(GrowthTheme.Button(new Rect(6,y,w/2-2,28),"DEV -10%",false,pinned)){if(skin)c.DebugSetSkin(eff-.1f);else c.DebugSet(p,eff-.1f);}
                    if(GrowthTheme.Button(new Rect(6+w/2,y,w/2-2,28),"DEV +10%",false,pinned)){if(skin)c.DebugSetSkin(eff+.1f);else c.DebugSet(p,eff+.1f);}
                    y+=35;
                }
            }
            if(bones&&Prefs.DevMode)
            {for(int i=0;i<3;i++){float val=1f+i*.5f;if(GrowthTheme.Button(new Rect(6+i*w/3,y,w/3-2,28),"DEV "+val.ToString("P0"),false,pinned))c.DebugSetSkeleton(val);}y+=35;}
            if(def=="Heart"&&GrowthTheme.Button(new Rect(6,y,w,30),"조직재생 관리",false,pinned))Find.WindowStack.Add(new Dialog_Regeneration(pawn));
            if((def=="Spine"||def=="Brain")&&GrowthTheme.Button(new Rect(6,y,w,30),"크로노스 배율 선택",false,pinned&&c.ChronosMaximum>1f))ChooseChronos(c);
            Widgets.EndScrollView();
        }
    }
}
