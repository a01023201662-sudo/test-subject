using System;
using System.Linq;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    // Cached original anatomical masks. Rendering and hit-testing use the same
    // geometry; only the tint changes when the pawn's growth changes.
    internal static class GrowthAnatomy
    {
        internal const int W=240,H=460;
        internal sealed class Zone
        {
            internal string Name,Def;
            internal int Side;
            internal Func<float,float,bool> Shape;
            internal Texture2D Fill,Edge;
            internal Zone(string name,string def,int side,Func<float,float,bool> shape)
            { Name=name;Def=def;Side=side;Shape=shape; }
        }
        private static bool E(float x,float y,float a,float b,float w,float h)
        {float dx=(x-a)/w,dy=(y-b)/h;return dx*dx+dy*dy<=1f;}
        private static bool S(float x,float y,float a,float b,float c,float d,float r)
        {float dx=c-a,dy=d-b,t=Mathf.Clamp01(((x-a)*dx+(y-b)*dy)/(dx*dx+dy*dy));dx=x-a-t*dx;dy=y-b-t*dy;return dx*dx+dy*dy<=r*r;}
        // All artwork is monochrome, with independent tintable silhouettes.
        private static Func<float,float,bool> P(params float[] xy)
        {
            return (x,y)=>{
                bool inside=false;
                for(int i=0,j=xy.Length-2;i<xy.Length;j=i,i+=2)
                    if((xy[i+1]>y)!=(xy[j+1]>y)&&x<(xy[j]-xy[i])*(y-xy[i+1])/(xy[j+1]-xy[i+1])+xy[i])inside=!inside;
                return inside;
            };
        }
        private static Func<float,float,bool> Mirror(Func<float,float,bool> shape)=> (x,y)=>shape(240-x,y);
        private static readonly Func<float,float,bool> HeadShape=P(94,19,105,10,120,7,135,10,146,19,150,39,146,58,138,70,130,79,110,79,102,70,94,58,90,39);
        private static readonly Func<float,float,bool> TorsoShape=P(106,78,134,78,139,92,166,99,178,116,173,144,160,175,157,201,166,228,151,249,120,239,89,249,74,228,83,201,80,175,67,144,62,116,74,99,101,92);
        private static readonly Func<float,float,bool> RightArm=P(68,103,82,117,71,143,59,166,54,185,44,222,27,220,33,185,39,162,44,143,51,116);
        private static readonly Func<float,float,bool> RightHand=P(27,218,44,222,45,233,49,246,45,250,38,238,37,259,33,263,30,247,28,267,24,268,23,248,19,263,15,261,17,243,12,251,9,247,17,230);
        private static readonly Func<float,float,bool> RightLeg=P(77,226,119,236,118,272,109,307,105,331,108,348,103,382,97,423,76,423,75,390,68,357,72,330,68,296,68,261);
        private static readonly Func<float,float,bool> RightFoot=P(76,420,97,420,101,438,94,447,60,447,56,442,62,435,73,430);
        private static bool Body(float x,float y)=>HeadShape(x,y)||TorsoShape(x,y)||E(x,y,91,46,5,10)||E(x,y,149,46,5,10)
            ||RightArm(x,y)||RightArm(240-x,y)||RightHand(x,y)||RightHand(240-x,y)
            ||RightLeg(x,y)||RightLeg(240-x,y)||RightFoot(x,y)||RightFoot(240-x,y);
        private static bool Bone(float x,float y,float ax,float ay,float bx,float by,float radius)
            =>S(x,y,ax,ay,bx,by,radius)||E(x,y,ax,ay,radius*1.5f,radius*1.5f)||E(x,y,bx,by,radius*1.5f,radius*1.5f);
        private static readonly Func<float,float,bool> RightLung=P(110,110,103,104,93,108,85,120,80,137,79,157,85,170,100,165,110,153,112,132);
        private static readonly Func<float,float,bool> HeartShape=P(113,134,111,123,116,119,121,130,126,118,131,121,130,133,138,135,143,147,139,160,128,174,118,165,109,153,107,142);
        private static readonly Func<float,float,bool> LiverShape=P(81,174,96,170,119,173,135,180,127,190,107,195,91,194,82,188);
        private static readonly Func<float,float,bool> StomachShape=P(137,166,144,165,144,175,154,176,163,183,164,195,157,204,145,210,130,208,124,201,131,196,142,197,149,191,146,183,138,179);
        private static readonly Func<float,float,bool> RightKidney=(x,y)=>E(x,y,91,207,9,15)&&!E(x,y,97,205,4,6);
        private static readonly Func<float,float,bool> Gut=(x,y)=>E(x,y,120,226,25,15)&&(!E(x,y,120,226,19,9)||S(x,y,104,220,137,220,3)||S(x,y,103,231,134,231,3)||S(x,y,105,220,105,231,3)||S(x,y,135,220,135,231,3));
        private static readonly Func<float,float,bool> BrainShape=(x,y)=>
            (E(x,y,109,29,12,16)||E(x,y,131,29,12,16)||E(x,y,104,37,8,10)||E(x,y,136,37,8,10))
            &&!(Math.Abs(x-120)<1.3f&&y<43)
            &&!S(x,y,100,25,109,30,1.2f)&&!S(x,y,109,30,106,38,1.2f)
            &&!S(x,y,140,25,131,30,1.2f)&&!S(x,y,131,30,134,38,1.2f);
        private static readonly Zone Skin=new Zone("피부","Skin",0,Body);
        private static readonly Zone[] External={
            Skin,new Zone("몸통","Torso",0,TorsoShape),new Zone("머리","Head",0,HeadShape),
            new Zone("오른팔","Arm",2,RightArm),new Zone("왼팔","Arm",1,Mirror(RightArm)),
            new Zone("오른손","Hand",2,RightHand),new Zone("왼손","Hand",1,Mirror(RightHand)),
            new Zone("오른다리","Leg",2,RightLeg),new Zone("왼다리","Leg",1,Mirror(RightLeg)),
            new Zone("오른발","Foot",2,RightFoot),new Zone("왼발","Foot",1,Mirror(RightFoot))
        };
        private static readonly Func<float,float,bool> Skull=(x,y)=>
            (HeadShape(x,y)&&!(E(x,y,120,31,21,22)||E(x,y,109,48,9,7)||E(x,y,131,48,9,7)||E(x,y,120,57,5,7)))&&y<64;
        private static readonly Func<float,float,bool> Ribs=(x,y)=>{
            if(y<99||y>170)return false;
            for(int i=0;i<6;i++){
                float cy=111+i*9,rx=35-i*1.8f;
                if(E(x,y,120,cy,rx,14)&&!E(x,y,120,cy,rx-2.8f,10.8f)&&y>=cy-4&&Math.Abs(x-120)>5)return true;
            }
            return false;
        };
        private static readonly Func<float,float,bool> Spine=(x,y)=>S(x,y,120,82,120,222,4)&&((int)y%9<6);
        private static readonly Func<float,float,bool> Pelvis=(x,y)=>
            (E(x,y,101,222,22,17)||E(x,y,139,222,22,17)||S(x,y,102,237,138,237,5))
            &&!E(x,y,100,228,8,6)&&!E(x,y,140,228,8,6);
        private static readonly Zone Bones=new Zone("골격","Skeleton",0,(x,y)=>false);
        private static readonly Zone[] Skeletal={
            new Zone("두개골","Skull",0,Skull),new Zone("척추","Spine",0,Spine),
            new Zone("늑골","Rib",0,Ribs),new Zone("골반","Pelvis",0,Pelvis),
            new Zone("오른쇄골","Clavicle",2,(x,y)=>Bone(x,y,119,98,76,109,3)),
            new Zone("왼쇄골","Clavicle",1,(x,y)=>Bone(240-x,y,119,98,76,109,3)),
            new Zone("오른상완골","Humerus",2,(x,y)=>Bone(x,y,66,119,48,164,4)),
            new Zone("왼상완골","Humerus",1,(x,y)=>Bone(240-x,y,66,119,48,164,4)),
            new Zone("오른요골","Radius",2,(x,y)=>Bone(x,y,43,173,29,220,2.8f)),
            new Zone("왼요골","Radius",1,(x,y)=>Bone(240-x,y,43,173,29,220,2.8f)),
            new Zone("오른척골","Ulna",2,(x,y)=>Bone(x,y,50,173,36,221,2.5f)),
            new Zone("왼척골","Ulna",1,(x,y)=>Bone(240-x,y,50,173,36,221,2.5f)),
            new Zone("오른대퇴골","Femur",2,(x,y)=>Bone(x,y,98,247,89,327,6)),
            new Zone("왼대퇴골","Femur",1,(x,y)=>Bone(240-x,y,98,247,89,327,6)),
            new Zone("오른경골","Tibia",2,(x,y)=>Bone(x,y,88,341,88,419,4.5f)),
            new Zone("왼경골","Tibia",1,(x,y)=>Bone(240-x,y,88,341,88,419,4.5f)),
            new Zone("오른비골","Fibula",2,(x,y)=>Bone(x,y,76,344,81,416,2.4f)),
            new Zone("왼비골","Fibula",1,(x,y)=>Bone(240-x,y,76,344,81,416,2.4f))
        };
        private static readonly Zone[] Organs={
            new Zone("오른폐","Lung",2,RightLung),new Zone("왼폐","Lung",1,Mirror(RightLung)),
            new Zone("심장","Heart",0,HeartShape),new Zone("간","Liver",0,LiverShape),
            new Zone("위","Stomach",0,StomachShape),new Zone("오른신장","Kidney",2,RightKidney),
            new Zone("왼신장","Kidney",1,Mirror(RightKidney)),new Zone("장","Intestines",0,Gut),
            new Zone("뇌","Brain",0,BrainShape),new Zone("오른귀","Ear",2,(x,y)=>E(x,y,91,46,5,10)),
            new Zone("왼귀","Ear",1,(x,y)=>E(x,y,149,46,5,10)),
            new Zone("오른눈","Eye",2,(x,y)=>E(x,y,109,48,7,4)),new Zone("왼눈","Eye",1,(x,y)=>E(x,y,131,48,7,4)),
            new Zone("코","Nose",0,P(120,50,115,61,125,61)),new Zone("턱","Jaw",0,P(103,65,110,73,130,73,137,65,134,76,127,81,113,81,106,76))
        };
        private static readonly Zone[] Zones=External.Concat(Skeletal).Concat(Organs).ToArray();
        internal static Rect Fit(Rect area)
        {float w=Mathf.Min(area.width,area.height*W/H),h=w*H/W;return new Rect(area.center.x-w/2f,area.center.y-h/2f,w,h);}
        private static void Build(Zone z)
        {
            if(z.Fill!=null)return;
            var fill=new Color32[W*H];var edge=new Color32[W*H];
            for(int y=0;y<H;y++)for(int x=0;x<W;x++)
            {
                if(!z.Shape(x,y))continue;
                int i=(H-1-y)*W+x;
                bool border=!z.Shape(x-1,y)||!z.Shape(x+1,y)||!z.Shape(x,y-1)||!z.Shape(x,y+1);
                byte shade=255;
                fill[i]=new Color32(shade,shade,shade,255);
                if(border)edge[i]=new Color32(255,255,255,255);
            }
            z.Fill=new Texture2D(W,H,TextureFormat.RGBA32,false);z.Fill.SetPixels32(fill);z.Fill.Apply(false,true);
            z.Edge=new Texture2D(W,H,TextureFormat.RGBA32,false);z.Edge.SetPixels32(edge);z.Edge.Apply(false,true);
            z.Fill.filterMode=FilterMode.Bilinear;z.Edge.filterMode=FilterMode.Bilinear;
        }
        private static IEnumerable<Zone> VisibleZones(bool skeleton)
            =>skeleton?External.Concat(Organs).Concat(Skeletal):Zones;
        internal static Zone Hit(Rect r,Vector2 p,bool skeleton,Pawn pawn)
        {
            if(!r.Contains(p))return null;
            float x=(p.x-r.x)/r.width*W,y=(p.y-r.y)/r.height*H;
            return VisibleZones(skeleton).Reverse().FirstOrDefault(z=>z.Shape(x,y)&&(z==Skin||Part(pawn,z)!=null));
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
        {
            var old=GUI.color;
            try{
                foreach(var z in VisibleZones(skeleton))
                {
                    Build(z);
                    string status=Status(p,z);
                    Color col=status=="결손"?new Color(.5f,.19f,.22f):status=="의체"?new Color(.64f,.57f,.79f):GrowthColor(Efficiency(p,c,z));
                    if(z==Skin)col=Color.Lerp(col,new Color(.10f,.14f,.19f),.4f);
                    else if(Part(p,z)==null)col=new Color(.20f,.26f,.30f);
                    if(skeleton&&z!=Skin&&!Skeletal.Contains(z))col=Color.Lerp(col,new Color(.13f,.16f,.20f),.72f);
                    GUI.color=col;GUI.DrawTexture(r,z.Fill);
                    GUI.color=new Color(.08f,.13f,.18f,.85f);GUI.DrawTexture(r,z.Edge);
                }
                
                if(pin!=null){Build(pin);GUI.color=GrowthTheme.Teal;GUI.DrawTexture(r,pin.Edge);}
                if(hover!=null){Build(hover);GUI.color=Color.white;GUI.DrawTexture(r,hover.Edge);}
            }finally{GUI.color=old;}
        }
    }

    public sealed partial class Dialog_ExperimentGrowth
    {
        private GrowthAnatomy.Zone pinnedZone;
        private BodyPartRecord pinnedPart;
        private bool pinnedSkin,pinnedBones,skeletonLayer;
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
            Reveal(pinnedPart);detailScroll=Vector2.zero;
            if(pinnedPart!=null){bodyFilter=0;bodySearch="";scrollToPart=true;}
        }
        private void SelectPart(BodyPartRecord p,bool skin=false,bool bones=false)
        {pinnedZone=GrowthAnatomy.ZoneFor(pawn,p);pinnedPart=p;pinnedSkin=skin;pinnedBones=bones;Reveal(p);detailScroll=Vector2.zero;}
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
            if(showSkin){if(GrowthTheme.Button(new Rect(0,y,view.width,26),"피부 · 전신",pinnedSkin))SelectPart(null,true);y+=28;}
            if(showBones){if(GrowthTheme.Button(new Rect(0,y,view.width,26),"골격 · 전체",pinnedBones)){SelectPart(null,false,true);skeletonLayer=true;}y+=28;}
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
                if(Widgets.ButtonInvisible(new Rect(row.x+20,row.y,row.width-20,26)))SelectPart(p);
                y+=28;
            }
            Widgets.EndScrollView();
        }
        private void SetFilter(int i)
        {
            bodyFilter=i;bodySearch="";partScroll=Vector2.zero;
            if(i==4)skeletonLayer=true;else skeletonLayer=false;
        }
        private void DrawAnatomicalBody(Rect r,Gene_AdaptiveCore c)
        {
            // Wide layout follows the approved reference: categories | anatomy | detail | tree.
            bool wide=r.width>=940f;
            float filterW=wide?122f:0f;
            if(!wide)
            {
                float w=(r.width-7*3f)/8f;
                for(int i=0;i<Filters.Length;i++)if(GrowthTheme.Button(new Rect(r.x+i*(w+3f),r.y,w,29),Filters[i],bodyFilter==i))SetFilter(i);
                r.y+=35;r.height=Mathf.Max(40,r.height-35);
            }
            else
            {
                var filter=new Rect(r.x,r.y,filterW,r.height);GrowthTheme.PanelBox(filter);
                for(int i=0;i<Filters.Length;i++)if(GrowthTheme.Button(new Rect(filter.x+6,filter.y+8+i*38,filter.width-12,34),Filters[i],bodyFilter==i))SetFilter(i);
                r.x+=filterW+7;r.width-=filterW+7;
            }
            float treeW=Mathf.Clamp(r.width*.25f,115f,245f);
            float detailW=Mathf.Clamp(r.width*.37f,160f,360f);
            float artW=Mathf.Max(65f,r.width-treeW-detailW-14f);
            Rect middle=new Rect(r.x,r.y,artW,r.height);
            Rect detail=new Rect(middle.xMax+7,r.y,detailW,r.height);
            Rect tree=new Rect(detail.xMax+7,r.y,treeW,r.height);
            GrowthTheme.PanelBox(middle);GrowthTheme.PanelBox(detail);
            float bw=(middle.width-18f)/2f;
            if(GrowthTheme.Button(new Rect(middle.x+6,middle.y+5,bw,27),"전체",!skeletonLayer))skeletonLayer=false;
            if(GrowthTheme.Button(new Rect(middle.x+12+bw,middle.y+5,bw,27),"골격",skeletonLayer))skeletonLayer=true;
            Rect image=GrowthAnatomy.Fit(new Rect(middle.x+5,middle.y+38,middle.width-10,Mathf.Max(30,middle.height-95)));
            var hover=GrowthAnatomy.Hit(image,Event.current.mousePosition,skeletonLayer,pawn);
            GrowthAnatomy.Draw(image,pawn,c,hover,pinnedZone,skeletonLayer);
            if(hover!=null)
            {
                string status=GrowthAnatomy.Status(pawn,hover);
                TooltipHandler.TipRegion(image,hover.Name+" · "+(status==""?GrowthAnatomy.Efficiency(pawn,c,hover).ToString("P1"):status)+"\n클릭하여 상세 고정");
            }
            if(Widgets.ButtonInvisible(image)){if(hover!=null)SelectZone(hover);else SelectZone(null);}
            float legendY=middle.yMax-47;
            for(int i=0;i<4;i++)
            {
                float v=.5f+i*.5f,x=middle.x+7+i*(middle.width-14)/4;
                Widgets.DrawBoxSolid(new Rect(x,legendY,(middle.width-14)/4-3,8),GrowthAnatomy.GrowthColor(v));
                GrowthTheme.Label(new Rect(x,legendY+9,(middle.width-14)/4-3,20),v.ToString("P0"),GrowthTheme.Muted,TextAnchor.MiddleCenter);
            }
            GrowthTheme.Label(new Rect(middle.x+5,middle.yMax-20,middle.width-10,19),"결손: 적색 / 의체: 보라",GrowthTheme.Muted,TextAnchor.MiddleCenter);
            DrawPartDetail(detail,c,hover);
            DrawTree(tree,c);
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
            var view=new Rect(0,0,outer.width-16,650);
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
                GrowthTheme.Label(new Rect(6,y,w,25),"성장 우선순위  P"+pr,GrowthTheme.Muted);y+=27;
                for(int i=0;i<5;i++)if(GrowthTheme.Button(new Rect(6+i*w/5,y,w/5-2,28),i.ToString(),i==pr,pinned))
                {if(skin)c.SetSkinPriority(i);else c.SetPriority(p,i);}
                y+=35;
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
                "Heart"=>new[]{"자연 회복 ×"+c.HeartHealingFactor.ToString("F2"),"125% · 조직재생","150% · 소결손 복원","175% · 사지·내장 복원","200% · 강제재생 / 과충전"},
                "Stomach"=>new[]{"영양 저장량 ×"+c.StomachCapacityFactor.ToString("F1"),"125/150/175/200%: ×1.5/2/2.5/3"},
                "Liver"=>new[]{"150% · 약한 약물 면역: "+(c.SoftDrugDefense?"활성":"잠김"),"200% · 강한 약물 면역: "+(c.HardDrugDefense?"활성":"잠김"),"175% 간·신장: 기계입자 면역"},
                "Kidney"=>new[]{"175% 간·양쪽 신장: 기계입자 면역","200% 간·신장·심장·뇌: 메탈호러 면역"},
                "Brain"=>new[]{"200% · 치매 예방","척추 200% + 뇌 175/200%: 크로노스 ×4/5"},
                "Spine"=>new[]{"150/175/200% · 크로노스 ×1.5/2/3","200% · 요통 예방"},
                "Skin"=>new[]{"150% · 적정 온도 ±10도","가연성 배율 "+c.SkinFlammabilityFactor.ToString("P0")},
                "Skeleton"=>new[]{"150% · 최대 HP ×1.25","200% · 최대 HP ×1.5","현재 ×"+c.SkeletonHpFactor.ToString("F2")},
                "Eye"=>new[]{"150% · 어둠 적응","200% · 백내장 예방"},
                "Ear"=>new[]{"200% · 청력 손실 예방"},
                "Lung"=>new[]{"200% · 천식 예방"},
                _=>new[]{Gene_AdaptiveCore.IsSkeletalPart(p?.def)?"골격 최대 HP ×"+c.SkeletonHpFactor.ToString("F2"):"기본 신체 능률 성장","추가 특수 효과 없음"}
            };
            foreach(string e in effects){GrowthTheme.Label(new Rect(6,y,w,45),e,GrowthTheme.Muted);y+=46;}
            if(def=="Heart"&&GrowthTheme.Button(new Rect(6,y,w,30),"조직재생 관리",false,pinned))Find.WindowStack.Add(new Dialog_Regeneration(pawn));
            if((def=="Spine"||def=="Brain")&&GrowthTheme.Button(new Rect(6,y,w,30),"크로노스 배율 선택",false,pinned&&c.ChronosMaximum>1f))ChooseChronos(c);
            Widgets.EndScrollView();
        }
    }
}
