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
                var pixels=z.Fill.GetPixels32();
                z.Alpha=new byte[pixels.Length];
                for(int i=0;i<pixels.Length;i++)z.Alpha[i]=pixels[i].a;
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
            return Build(z)?LayerRect(image,z).center:image.center;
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
            return t<.5f?Color.Lerp(new Color(.24f,.32f,.43f),new Color(.21f,.61f,.65f),t*2f)
                :Color.Lerp(new Color(.21f,.61f,.65f),new Color(.83f,1f,.92f),(t-.5f)*2f);
        }
        internal static string Status(Pawn p,Zone z)
        {var part=Part(p,z);return part==null?"":p.health.hediffSet.PartIsMissing(part)?"결손":!PartEfficiency.IsNatural(p.health.hediffSet,part)?"의체":"";}
        internal static void Draw(Rect r,Pawn p,Gene_AdaptiveCore c,Zone hover,Zone pin,bool skeleton)
            =>DrawLayers(r,p,c,hover,pin,VisibleZones(skeleton),skeleton?1:0);
        internal static void Draw(Rect r,Pawn p,Gene_AdaptiveCore c,Zone hover,Zone pin,int layer)
            =>DrawLayers(r,p,c,hover,pin,VisibleZones(layer),layer);
        private static void DrawLayers(Rect r,Pawn p,Gene_AdaptiveCore c,Zone hover,Zone pin,Zone[] zones,int layer)
        {
            var old=GUI.color;
            try{
                foreach(var z in zones)
                {
                    if((z!=Skin&&Part(p,z)==null)||!Build(z))continue;
                    string status=Status(p,z);
                    Color col=status=="결손"?new Color(.5f,.19f,.22f):status=="의체"?new Color(.64f,.57f,.79f):GrowthColor(Efficiency(p,c,z));
                    if(z==Skin)col=layer==0?Color.Lerp(col,new Color(.10f,.14f,.19f),.45f):new Color(.17f,.20f,.23f,.8f);
                    else if(Part(p,z)==null)col=new Color(.20f,.26f,.30f);
                    if(layer==1&&z!=Skin&&!Skeletal.Contains(z)&&z.Def!="Jaw")col=Color.Lerp(col,new Color(.13f,.16f,.20f),.72f);
                    Rect layerRect=LayerRect(r,z);
                    GUI.color=col;GUI.DrawTexture(layerRect,z.Fill);
                    GUI.color=z==Skin?new Color(.49f,.65f,.70f,.9f):new Color(.08f,.13f,.18f,.80f);GUI.DrawTexture(layerRect,z.Edge);
                }
                
                if(zones.Contains(pin)&&Build(pin)){GUI.color=GrowthTheme.Teal;GUI.DrawTexture(LayerRect(r,pin),pin.Edge);}
                if(zones.Contains(hover)&&Build(hover)){GUI.color=Color.white;GUI.DrawTexture(LayerRect(r,hover),hover.Edge);}
            }finally{GUI.color=old;}
        }
    }

    public sealed partial class Dialog_ExperimentGrowth
    {
        private GrowthAnatomy.Zone pinnedZone;
        private BodyPartRecord pinnedPart;
        private bool pinnedSkin,pinnedBones,skeletonLayer;
        private int anatomyLayer;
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
            bool wide=r.width>=730;
            if(wide)
            {
                float lw=Mathf.Clamp(r.width*.23f,165,265),rw=Mathf.Clamp(r.width*.28f,205,325);
                Rect left=new Rect(r.x,r.y,lw,r.height);
                Rect center=new Rect(left.xMax+7,r.y,r.width-lw-rw-14,r.height);
                Rect right=new Rect(center.xMax+7,r.y,rw,r.height);
                DrawBodyGroupPriorities(left,c);
                DrawAnatomyViewer(center,c);
                DrawBodyRight(right,c);
            }
            else
            {
                string[] pages={"계통","신체","상세"};
                float w=(r.width-6)/3;
                for(int i=0;i<3;i++)
                    if(GrowthTheme.Button(new Rect(r.x+i*(w+3),r.y,w,28),pages[i],narrowBodyPage==i))narrowBodyPage=i;
                var body=new Rect(r.x,r.y+34,r.width,Mathf.Max(25,r.height-34));
                if(narrowBodyPage==0)DrawBodyGroupPriorities(body,c);
                else if(narrowBodyPage==1)DrawAnatomyViewer(body,c);
                else DrawBodyRight(body,c);
            }
        }
        private void DrawBodyRight(Rect r,Gene_AdaptiveCore c)
        {
            GrowthTheme.PanelBox(r);
            float w=(r.width-16)/2;
            if(GrowthTheme.Button(new Rect(r.x+5,r.y+5,w,26),"부위 상세",!bodyListOpen))bodyListOpen=false;
            if(GrowthTheme.Button(new Rect(r.x+11+w,r.y+5,w,26),"하위 부위",bodyListOpen))
            {bodyListOpen=true;bodyFilter=0;bodySearch="";Reveal(pinnedPart);scrollToPart=true;}
            Rect detail=new Rect(r.x,r.y+37,r.width,Mathf.Max(20,r.height-37));
            if(bodyListOpen)DrawTree(detail,c);else DrawPartDetail(detail,c,null);
        }
        private void DrawAnatomyViewer(Rect r,Gene_AdaptiveCore c)
        {
            GrowthTheme.PanelBox(r);
            string[] layers={"표면","골격","내장"};
            float tw=(r.width-16)/3;
            for(int i=0;i<3;i++)
                if(GrowthTheme.Button(new Rect(r.x+5+i*(tw+3),r.y+5,tw,28),layers[i],anatomyLayer==i))
                {anatomyLayer=i;skeletonLayer=i==1;SelectZone(null);bodyListOpen=false;narrowBodyPage=1;}
            Rect canvas=new Rect(r.x+5,r.y+39,r.width-10,Mathf.Max(25,r.height-85));
            bool callouts=canvas.width>=250&&canvas.height>=220;
            float labelW=callouts?Mathf.Clamp(canvas.width*.25f,65,108):0;
            Rect image=GrowthAnatomy.Fit(new Rect(canvas.x+labelW+3,canvas.y,Mathf.Max(20,canvas.width-2*labelW-6),canvas.height));
            var hover=GrowthAnatomy.Hit(image,Event.current.mousePosition,anatomyLayer,pawn);
            GrowthAnatomy.Draw(image,pawn,c,hover,pinnedZone,anatomyLayer);
            if(hover!=null)
            {
                string status=GrowthAnatomy.Status(pawn,hover);
                TooltipHandler.TipRegion(image,hover.Name+" · "+(status==""?GrowthAnatomy.Efficiency(pawn,c,hover).ToString("P1"):status));
            }
            if(Widgets.ButtonInvisible(image)&&hover!=null){SelectZone(hover);bodyListOpen=false;}
            if(callouts)DrawAnatomyCallouts(canvas,image,labelW,c);
            float ly=r.yMax-36;
            for(int i=0;i<7;i++)
            {
                float val=.5f+i*.25f,bw=(r.width-12)/7,x=r.x+6+i*bw;
                Widgets.DrawBoxSolid(new Rect(x,ly,bw-3,5),GrowthAnatomy.GrowthColor(val));
                GrowthTheme.Label(new Rect(x,ly+6,bw-3,17),val.ToString("P0"),GrowthTheme.Muted,TextAnchor.MiddleCenter,GameFont.Tiny);
            }
            GrowthTheme.Label(new Rect(r.x+4,r.yMax-15,r.width-8,15),"결손: 적색  ·  의체: 보라",GrowthTheme.Muted,TextAnchor.MiddleCenter,GameFont.Tiny);
        }
        private void DrawAnatomyCallouts(Rect canvas,Rect image,float w,Gene_AdaptiveCore c)
        {
            var zones=GrowthAnatomy.VisibleZones(anatomyLayer).Where(z=>
                (GrowthAnatomy.IsSkin(z)&&anatomyLayer==0)||GrowthAnatomy.Part(pawn,z)!=null)
                .Where(z=>anatomyLayer!=1||z.Def!="Fibula"&&z.Def!="Ulna"&&z.Def!="Clavicle")
                .Select(z=>(Zone:z,Point:GrowthAnatomy.Anchor(image,z))).OrderBy(x=>x.Point.y).ToList();
            var left=new List<(GrowthAnatomy.Zone Zone,Vector2 Point)>();
            var right=new List<(GrowthAnatomy.Zone Zone,Vector2 Point)>();
            foreach(var e in zones)
            {
                if(e.Zone.Side==2||e.Zone.Side==0&&e.Point.x<image.center.x-2)left.Add(e);
                else if(e.Zone.Side==1||e.Zone.Side==0&&e.Point.x>image.center.x+2)right.Add(e);
                else if(left.Count<=right.Count)left.Add(e);else right.Add(e);
            }
            void Column(List<(GrowthAnatomy.Zone Zone,Vector2 Point)> items,bool onLeft)
            {
                if(items.Count==0)return;
                float step=canvas.height/items.Count,h=Mathf.Max(12,Mathf.Min(37,step-3));
                for(int i=0;i<items.Count;i++)
                {
                    var e=items[i];var z=e.Zone;
                    Rect rr=new Rect(onLeft?canvas.x:canvas.xMax-w,canvas.y+i*step+(step-h)*.5f,w,h);
                    bool selected=z==pinnedZone,over=Mouse.IsOver(rr);
                    string status=GrowthAnatomy.Status(pawn,z);
                    Color color=status=="결손"?GrowthTheme.Danger:status=="의체"?GrowthTheme.Purple:GrowthAnatomy.GrowthColor(GrowthAnatomy.Efficiency(pawn,c,z));
                    Color edge=selected||over?GrowthTheme.Teal:new Color(.35f,.47f,.51f,.8f);
                    if(Event.current.type==EventType.Repaint)
                    {
                        Vector2 end=new Vector2(onLeft?rr.xMax:rr.x,rr.center.y);
                        Widgets.DrawLine(e.Point,end,edge,selected?1.8f:.8f);
                        Widgets.DrawBoxSolid(new Rect(e.Point.x-1.5f,e.Point.y-1.5f,3,3),edge);
                    }
                    Widgets.DrawBoxSolid(rr,selected||over?new Color(.16f,.26f,.29f):GrowthTheme.Panel);
                    string amount=status==""?GrowthAnatomy.Efficiency(pawn,c,z).ToString("P0"):status;
                    if(h>=30)
                    {
                        GrowthTheme.Label(new Rect(rr.x+2,rr.y,w-4,h*.49f),z.Name.Truncate(w-4),Color.white,TextAnchor.MiddleCenter,GameFont.Tiny);
                        GrowthTheme.Label(new Rect(rr.x+2,rr.y+h*.49f,w-4,h*.51f),amount,color,TextAnchor.MiddleCenter,GameFont.Tiny);
                    }
                    else GrowthTheme.Label(rr,(z.Name+" "+amount).Truncate(w-4),color,TextAnchor.MiddleCenter,GameFont.Tiny);
                    TooltipHandler.TipRegion(rr,z.Name+" · "+amount);
                    if(Widgets.ButtonInvisible(rr)){SelectZone(z);bodyListOpen=false;}
                }
            }
            Column(left,true);Column(right,false);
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
            GrowthTheme.Label(new Rect(r.x+8,r.y+5,r.width-16,24),pinned?"고정된 부위":"부위 미리보기",GrowthTheme.Teal);
            if(pinned&&GrowthTheme.Button(new Rect(r.x+8,r.y+32,r.width-16,25),"고정 해제")){SelectZone(null);return;}
            if(p==null&&!skin&&!bones){GrowthTheme.Label(new Rect(r.x+8,r.y+66,r.width-16,52),"장기에 커서를 올리거나 클릭하세요.",GrowthTheme.Muted);return;}
            var outer=new Rect(r.x+5,r.y+63,r.width-10,Mathf.Max(20,r.height-69));
            var view=new Rect(0,0,Mathf.Max(20,outer.width-16),850);
            Widgets.BeginScrollView(outer,ref detailScroll,view);
            float w=view.width-12,y=5; string name=skin?"피부":bones?"골격":p.LabelCap.ToString();
            string def=skin?"Skin":bones?"Skeleton":p.def.defName;
            bool natural=skin||bones||(!pawn.health.hediffSet.PartIsMissing(p)&&PartEfficiency.IsNatural(pawn.health.hediffSet,p));
            float eff=skin?c.SkinEfficiency:bones?c.SkeletonEfficiency:c.Efficiency(p);
            float pot=skin?c.SkinPotential:bones?eff:c.Potential(p);
            GrowthTheme.Label(new Rect(6,y,w,30),name,GrowthTheme.Teal,TextAnchor.MiddleLeft,GameFont.Medium);y+=33;
            if(p?.parent!=null){GrowthTheme.Label(new Rect(6,y,w,24),p.parent.LabelCap.ToString()+" > "+name,GrowthTheme.Muted);y+=26;}
            GrowthTheme.Metric(new Rect(6,y,w,32),"성장 효율",eff.ToString("P2"),(eff-.5f)/1.5f,GrowthAnatomy.GrowthColor(eff));y+=39;
            if(!bones){GrowthTheme.Metric(new Rect(6,y,w,32),"적응 한계",pot.ToString("P2"),(pot-.5f)/1.5f,GrowthTheme.Blue);y+=39;}
            if(!natural){GrowthTheme.Label(new Rect(6,y,w,26),pawn.health.hediffSet.PartIsMissing(p)?"결손 · 성장 중단":"의체 · 자연 성장 미적용",GrowthTheme.Warning);y+=30;}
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
            foreach(string e in effects){GrowthTheme.Label(new Rect(6,y,w,45),e,GrowthTheme.Muted);y+=46;}
            if(def=="Heart"&&GrowthTheme.Button(new Rect(6,y,w,30),"조직재생 관리",false,pinned))Find.WindowStack.Add(new Dialog_Regeneration(pawn));
            if((def=="Spine"||def=="Brain")&&GrowthTheme.Button(new Rect(6,y,w,30),"크로노스 배율 선택",false,pinned&&c.ChronosMaximum>1f))ChooseChronos(c);
            Widgets.EndScrollView();
        }
    }
}
