using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed partial class Dialog_ExperimentGrowth
    {
        private int settingsTab;
        private int constellationGroup;
        private int selectedStar=-1;
        private Vector2 constellationListScroll;
        private static Texture2D settingsGear;
        private static readonly string[] StarGroups={"사격","격투","건설","채굴","요리","재배","조련","제작","예술","의료","사교","지능","복합"};
        private static readonly string[] StarSkills={"Shooting","Melee","Construction","Mining","Cooking","Plants","Animals","Crafting","Artistic","Medicine","Social","Intellectual"};
        internal const int ResourceTab=4;
        private void OpenResources(){settingsTab=0;ChangeTab(ResourceTab);scroll=Vector2.zero;}
        private void DrawSettingsGear(Rect r)
        {
            if(settingsGear==null)
            {
                const int n=48;
                var pixels=new Color32[n*n];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                {
                    float dx=(x+.5f-n*.5f)/(n*.5f),dy=(y+.5f-n*.5f)/(n*.5f);
                    float radius=Mathf.Sqrt(dx*dx+dy*dy);
                    float angle=Mathf.Atan2(dy,dx);
                    float outer=Mathf.Cos(angle*8f)>.2f?.91f:.72f;
                    pixels[y*n+x]=radius<outer&&radius>.34f?new Color32(255,255,255,255):new Color32(255,255,255,0);
                }
                settingsGear=new Texture2D(n,n,TextureFormat.RGBA32,false);
                settingsGear.name="AE_SettingsGear";settingsGear.SetPixels32(pixels);settingsGear.Apply(false,true);
                settingsGear.filterMode=FilterMode.Bilinear;
            }
            if(GrowthTheme.Button(r,"",tab==ResourceTab))ChangeTab(ResourceTab);
            var old=GUI.color;
            try {GUI.color=tab==ResourceTab?GrowthTheme.Teal:GrowthTheme.Muted;Widgets.DrawTextureFitted(r.ContractedBy(6f),settingsGear,1f);}
            finally{GUI.color=old;}
            TooltipHandler.TipRegion(r,"설정 · 자원·대사 / 상세 관리");
        }
        private void DrawSettingsHub(Rect r,Gene_AdaptiveCore c)
        {
            float w=(r.width-5f)/2f;
            if(GrowthTheme.Button(new Rect(r.x,r.y,w,32),"자원·대사",settingsTab==0)){settingsTab=0;scroll=Vector2.zero;}
            if(GrowthTheme.Button(new Rect(r.x+w+5f,r.y,w,32),"상세 설정",settingsTab==1)){settingsTab=1;scroll=Vector2.zero;}
            var body=new Rect(r.x,r.y+40f,r.width,Mathf.Max(30,r.height-40f));
            if(settingsTab==0)DrawResources(body,c);else DrawSettings(body,c);
        }
        private void DrawGenes(Rect r,Gene_AdaptiveCore c)
        {
            var view=new Rect(0,0,r.width-18f,Mathf.Max(260f,r.height));
            Widgets.BeginScrollView(r,ref scroll,view);
            var panel=Inner(new Rect(0,0,view.width,205),"융합 유전자");
            Line(new Rect(panel.x,panel.y,panel.width,30),"적응형 생체 핵","활성");
            Line(new Rect(panel.x,panel.y+36,panel.width,30),"등록 융합 유전자",c.FusionGenes.Count.ToString());
            GrowthTheme.Label(new Rect(panel.x,panel.y+76,panel.width,54),"융합 슬롯 · 각성 · 초월 인자: 후속 구현 예정",GrowthTheme.Muted);
            Widgets.EndScrollView();
        }
        private int StarCount=>constellationGroup<2?13:constellationGroup==12?12:7;
        private int StarSkillLevel()
        {
            if(constellationGroup>=12||pawn.skills==null)return 0;
            foreach(var s in pawn.skills.skills)if(s.def.defName==StarSkills[constellationGroup])return s.levelInt;
            return 0;
        }
        private static Vector2[] StarPositions(int count,Rect area)
        {
            // A central star surrounded by two staggered orbits. These are
            // layout placeholders only, not finalized prerequisite links.
            var p=new Vector2[count];
            p[0]=area.center;
            int inner=count==7?3:5;
            float rx=area.width*.40f,ry=area.height*.39f;
            for(int i=1;i<count;i++)
            {
                bool near=i<=inner;
                int index=near?i-1:i-inner-1;
                int total=near?inner:count-inner-1;
                float angle=-Mathf.PI/2+2*Mathf.PI*index/Mathf.Max(1,total)+(near?0f:.3f);
                float scale=near?.46f:1f;
                p[i]=area.center+new Vector2(Mathf.Cos(angle)*rx*scale,Mathf.Sin(angle)*ry*scale);
            }
            return p;
        }
        private void DrawConstellation(Rect r,Gene_AdaptiveCore c)
        {
            Heading(new Rect(r.x,r.y,r.width,28),"별자리");
            GrowthTheme.Label(new Rect(r.x,r.y+30,r.width,27),$"가용 {c.AvailableConstellationPoints}P / 총 {c.TotalConstellationPoints}P  ·  사용 {c.InvestedPoints}P  ·  108개 노드 예정",GrowthTheme.Muted);
            Rect area=new Rect(r.x,r.y+62,r.width,Mathf.Max(40,r.height-62));
            float listW=Mathf.Clamp(area.width*.20f,112f,185f);
            var list=new Rect(area.x,area.y,listW,area.height);
            GrowthTheme.PanelBox(list);
            var listOuter=list.ContractedBy(6);
            var listView=new Rect(0,0,listOuter.width-16f,13*32f);
            Widgets.BeginScrollView(listOuter,ref constellationListScroll,listView);
            for(int i=0;i<StarGroups.Length;i++)
                if(GrowthTheme.Button(new Rect(0,i*32,listView.width,28),StarGroups[i],constellationGroup==i))
                {constellationGroup=i;selectedStar=-1;}
            Widgets.EndScrollView();
            var main=new Rect(list.xMax+8,area.y,Mathf.Max(50,area.width-listW-8),area.height);
            GrowthTheme.PanelBox(main);
            var inner=main.ContractedBy(8);
            string level=constellationGroup==12?"복수 기술 연계":$"훈련 Lv. {StarSkillLevel()}/30";
            GrowthTheme.Label(new Rect(inner.x,inner.y,inner.width,28),StarGroups[constellationGroup]+" 별자리  ·  "+level,GrowthTheme.Teal,TextAnchor.MiddleLeft,GameFont.Medium);
            float detailH=78;
            var graph=new Rect(inner.x,inner.y+32,inner.width,Mathf.Max(30,inner.height-40-detailH));
            int count=StarCount;
            var points=StarPositions(count,graph);
            if(Event.current.type==EventType.Repaint)
            {
                for(int i=1;i<count;i++)
                {
                    int branch=i<=(count==7?3:5)?0:1+(i-(count==7?4:6))%(count==7?3:5);
                    Widgets.DrawLine(points[branch],points[i],new Color(.25f,.37f,.44f),1.4f);
                }
            }
            float size=Mathf.Clamp(Mathf.Min(graph.width/9f,graph.height/7f),19,40);
            for(int i=0;i<count;i++)
            {
                var p=points[i];var node=new Rect(p.x-size/2,p.y-size/2,size,size);
                bool selected=selectedStar==i;
                if(GrowthTheme.Button(node,(i+1).ToString(),selected))selectedStar=i;
                TooltipHandler.TipRegion(node,$"{StarGroups[constellationGroup]} 노드 {i+1:00} · 미정");
            }
            var detail=new Rect(inner.x,inner.yMax-detailH,inner.width,detailH);
            Widgets.DrawBoxSolid(detail,GrowthTheme.Track);
            GrowthTheme.Label(new Rect(detail.x+7,detail.y+2,detail.width-14,23),selectedStar<0?"노드를 선택하세요":$"{StarGroups[constellationGroup]} 노드 {selectedStar+1:00} · 1P 예정",GrowthTheme.Teal);
            GrowthTheme.Label(new Rect(detail.x+7,detail.y+25,detail.width-14,23),"효과 · 기술 레벨 · 선행 조건은 후속 정의",GrowthTheme.Muted);
            GrowthTheme.Label(new Rect(detail.x+7,detail.y+49,detail.width-14,25),"배치 미리보기 · 실제 투자 비활성",GrowthTheme.Warning);
        }
    }
}
