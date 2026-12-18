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
        private static bool Body(float x,float y)=>E(x,y,120,43,28,35)||S(x,y,120,71,120,95,16)
            ||E(x,y,120,137,52,55)||E(x,y,120,202,40,45)
            ||S(x,y,69,111,43,168,15)||S(x,y,43,168,29,225,12)||E(x,y,26,240,12,19)
            ||S(x,y,171,111,197,168,15)||S(x,y,197,168,211,225,12)||E(x,y,214,240,12,19)
            ||S(x,y,98,230,91,328,22)||S(x,y,91,328,85,416,15)||E(x,y,80,436,22,9)
            ||S(x,y,142,230,149,328,22)||S(x,y,149,328,155,416,15)||E(x,y,160,436,22,9);
        private static readonly Zone Skin=new Zone("피부","Skin",0,Body);
        private static readonly Zone[] Zones={
            Skin,
            new Zone("오른팔","Arm",2,(x,y)=>S(x,y,69,111,43,168,12)||S(x,y,43,168,29,225,9)),
            new Zone("왼팔","Arm",1,(x,y)=>S(x,y,171,111,197,168,12)||S(x,y,197,168,211,225,9)),
            new Zone("오른손","Hand",2,(x,y)=>E(x,y,26,240,11,17)),
            new Zone("왼손","Hand",1,(x,y)=>E(x,y,214,240,11,17)),
            new Zone("오른다리","Leg",2,(x,y)=>S(x,y,98,230,91,328,18)||S(x,y,91,328,85,416,12)),
            new Zone("왼다리","Leg",1,(x,y)=>S(x,y,142,230,149,328,18)||S(x,y,149,328,155,416,12)),
            new Zone("오른발","Foot",2,(x,y)=>E(x,y,80,436,20,8)),
            new Zone("왼발","Foot",1,(x,y)=>E(x,y,160,436,20,8)),
            new Zone("척추","Spine",0,(x,y)=>S(x,y,120,92,120,227,5)),
            new Zone("오른폐","Lung",2,(x,y)=>E(x,y,98,133,19,34)),
            new Zone("왼폐","Lung",1,(x,y)=>E(x,y,142,133,19,34)),
            new Zone("심장","Heart",0,(x,y)=>E(x,y,125,145,12,17)||E(x,y,119,136,8,9)),
            new Zone("간","Liver",0,(x,y)=>E(x,y,100,179,27,13)),
            new Zone("위","Stomach",0,(x,y)=>E(x,y,145,184,18,17)),
            new Zone("오른신장","Kidney",2,(x,y)=>E(x,y,90,205,8,14)),
            new Zone("왼신장","Kidney",1,(x,y)=>E(x,y,150,205,8,14)),
            new Zone("장","Intestines",0,(x,y)=>E(x,y,120,221,25,14)),
            new Zone("뇌","Brain",0,(x,y)=>E(x,y,120,31,21,20)),
            new Zone("오른귀","Ear",2,(x,y)=>E(x,y,94,45,6,12)),
            new Zone("왼귀","Ear",1,(x,y)=>E(x,y,146,45,6,12)),
            new Zone("오른눈","Eye",2,(x,y)=>E(x,y,109,48,7,4)),
            new Zone("왼눈","Eye",1,(x,y)=>E(x,y,131,48,7,4)),
            new Zone("코","Nose",0,(x,y)=>E(x,y,120,57,4,8)),
            new Zone("턱","Jaw",0,(x,y)=>E(x,y,120,69,14,5)),
        };
        private static readonly Zone Bones=new Zone("골격","Skeleton",0,(x,y)=>
            S(x,y,120,88,120,226,4)||E(x,y,120,36,24,28)&&!E(x,y,120,36,19,23)
            ||S(x,y,72,110,43,168,4)||S(x,y,43,168,29,225,3)
            ||S(x,y,168,110,197,168,4)||S(x,y,197,168,211,225,3)
            ||S(x,y,98,230,91,328,5)||S(x,y,91,328,85,416,4)
            ||S(x,y,142,230,149,328,5)||S(x,y,149,328,155,416,4)
            ||S(x,y,94,212,146,212,5)||S(x,y,83,120,157,120,3)
            ||S(x,y,88,140,152,140,3)||S(x,y,91,157,149,157,3));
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
                byte shade=(byte)(border?185:Mathf.Clamp(230+(x%11),0,255));
                fill[i]=new Color32(shade,shade,shade,255);
                if(border)edge[i]=new Color32(255,255,255,255);
            }
            z.Fill=new Texture2D(W,H,TextureFormat.RGBA32,false);z.Fill.SetPixels32(fill);z.Fill.Apply(false,true);
            z.Edge=new Texture2D(W,H,TextureFormat.RGBA32,false);z.Edge.SetPixels32(edge);z.Edge.Apply(false,true);
            z.Fill.filterMode=FilterMode.Bilinear;z.Edge.filterMode=FilterMode.Bilinear;
        }
        internal static Zone Hit(Rect r,Vector2 p,bool skeleton)
        {
            if(!r.Contains(p))return null;
            float x=(p.x-r.x)/r.width*W,y=(p.y-r.y)/r.height*H;
            if(skeleton&&Bones.Shape(x,y))return Bones;
            for(int i=Zones.Length-1;i>=0;i--)if(Zones[i].Shape(x,y))return Zones[i];
            return null;
        }
        internal static BodyPartRecord Part(Pawn p,Zone z)
        {
            if(z==null||z==Skin||z==Bones)return null;
            var parts=p.RaceProps.body.AllParts.Where(x=>x.def.defName==z.Def).ToList();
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
                foreach(var z in Zones)
                {
                    Build(z);
                    string status=Status(p,z);
                    Color col=status=="결손"?new Color(.5f,.19f,.22f):status=="의체"?new Color(.64f,.57f,.79f):GrowthColor(Efficiency(p,c,z));
                    if(z==Skin)col=Color.Lerp(col,new Color(.10f,.14f,.19f),.4f);
                    if(skeleton&&z!=Skin)col=Color.Lerp(col,new Color(.13f,.16f,.20f),.72f);
                    GUI.color=col;GUI.DrawTexture(r,z.Fill);
                    GUI.color=new Color(.08f,.13f,.18f,.85f);GUI.DrawTexture(r,z.Edge);
                }
                if(skeleton){Build(Bones);GUI.color=GrowthColor(c.SkeletonEfficiency);GUI.DrawTexture(r,Bones.Fill);}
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
        private void SelectZone(GrowthAnatomy.Zone z)
        {
            pinnedZone=z;pinnedPart=GrowthAnatomy.Part(pawn,z);
            pinnedSkin=GrowthAnatomy.IsSkin(z);pinnedBones=GrowthAnatomy.IsBones(z);
            detailScroll=Vector2.zero;
        }
        private void SelectPart(BodyPartRecord p,bool skin=false,bool bones=false)
        {pinnedZone=null;pinnedPart=p;pinnedSkin=skin;pinnedBones=bones;detailScroll=Vector2.zero;}
        private void DrawAnatomicalBody(Rect r,Gene_AdaptiveCore c)
        {
            // Keep the entire UI usable even on smaller UI scales.
            float leftW=r.width>=850f?205f:Mathf.Clamp(r.width*.25f,115f,180f);
            float rightW=r.width>=850f?315f:Mathf.Clamp(r.width*.35f,180f,270f);
            Rect left=new Rect(r.x,r.y,leftW,r.height);
            Rect middle=new Rect(left.xMax+7f,r.y,Mathf.Max(65f,r.width-leftW-rightW-14f),r.height);
            Rect right=new Rect(middle.xMax+7f,r.y,rightW,r.height);
            GrowthTheme.PanelBox(left);GrowthTheme.PanelBox(middle);GrowthTheme.PanelBox(right);
            GrowthTheme.Label(new Rect(left.x+7f,left.y+5f,left.width-14f,24f),"부위 검색",GrowthTheme.Teal);
            string search=Widgets.TextField(new Rect(left.x+7f,left.y+32f,left.width-14f,27f),bodySearch);
            if(search!=bodySearch){bodySearch=search;partScroll=Vector2.zero;}
            if(GrowthTheme.Button(new Rect(left.x+7f,left.y+64f,left.width-14f,27f),"피부 · 전신 조직",pinnedSkin))SelectPart(null,true);
            if(GrowthTheme.Button(new Rect(left.x+7f,left.y+94f,left.width-14f,27f),"골격 · 전체",pinnedBones))SelectPart(null,false,true);
            var parts=pawn.RaceProps.body.AllParts.Where(p=>string.IsNullOrWhiteSpace(bodySearch)||p.LabelCap.ToString().IndexOf(bodySearch,StringComparison.OrdinalIgnoreCase)>=0||p.def.defName.IndexOf(bodySearch,StringComparison.OrdinalIgnoreCase)>=0).ToList();
            var outer=new Rect(left.x+5f,left.y+127f,left.width-10f,Mathf.Max(20f,left.height-133f));
            var view=new Rect(0,0,outer.width-16f,Mathf.Max(outer.height,parts.Count*29f));
            Widgets.BeginScrollView(outer,ref partScroll,view);
            for(int i=0;i<parts.Count;i++)
            {
                var p=parts[i];var row=new Rect(0,i*29f,view.width,27f);
                if(GrowthTheme.Button(row,p.LabelCap.ToString(),pinnedPart==p))SelectPart(p);
                Widgets.DrawBoxSolid(new Rect(row.x+2f,row.y+2f,3f,row.height-4f),GrowthAnatomy.GrowthColor(c.Efficiency(p)));
            }
            Widgets.EndScrollView();
            float bw=(middle.width-18f)/2f;
            if(GrowthTheme.Button(new Rect(middle.x+6f,middle.y+5f,bw,27f),"장기",!skeletonLayer))skeletonLayer=false;
            if(GrowthTheme.Button(new Rect(middle.x+12f+bw,middle.y+5f,bw,27f),"골격",skeletonLayer))skeletonLayer=true;
            Rect image=GrowthAnatomy.Fit(new Rect(middle.x+5f,middle.y+38f,middle.width-10f,Mathf.Max(30f,middle.height-94f)));
            var hover=GrowthAnatomy.Hit(image,Event.current.mousePosition,skeletonLayer);
            GrowthAnatomy.Draw(image,pawn,c,hover,pinnedZone,skeletonLayer);
            if(hover!=null)
            {
                string status=GrowthAnatomy.Status(pawn,hover);
                TooltipHandler.TipRegion(new Rect(Event.current.mousePosition.x-4f,Event.current.mousePosition.y-4f,8f,8f),
                    hover.Name+" · "+(status==""?GrowthAnatomy.Efficiency(pawn,c,hover).ToString("P1"):status)+"\n클릭하여 상세 고정");
            }
            if(Widgets.ButtonInvisible(image))
            {if(hover!=null)SelectZone(hover);else SelectZone(null);}
            float legendY=middle.yMax-47f;
            for(int i=0;i<4;i++)
            {
                float v=.5f+i*.5f,x=middle.x+7f+i*(middle.width-14f)/4f;
                Widgets.DrawBoxSolid(new Rect(x,legendY,(middle.width-14f)/4f-3f,8f),GrowthAnatomy.GrowthColor(v));
                GrowthTheme.Label(new Rect(x,legendY+9f,(middle.width-14f)/4f-3f,20f),v.ToString("P0"),GrowthTheme.Muted,TextAnchor.MiddleCenter);
            }
            GrowthTheme.Label(new Rect(middle.x+5f,middle.yMax-20f,middle.width-10f,19f),"결손: 적색 / 의체: 보라",GrowthTheme.Muted,TextAnchor.MiddleCenter);
            DrawPartDetail(right,c,hover);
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
