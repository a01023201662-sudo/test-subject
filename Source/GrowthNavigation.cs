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
        private int StarSkillLevel()
        {
            if(constellationGroup>=12||pawn.skills==null)return 0;
            foreach(var s in pawn.skills.skills)if(s.def.defName==StarSkills[constellationGroup])return s.levelInt;
            return 0;
        }
        private void DrawConstellation(Rect r,Gene_AdaptiveCore c)
        {
            Heading(new Rect(r.x,r.y,r.width,28),"별자리");
            GrowthTheme.Label(new Rect(r.x,r.y+30,r.width-110,27),$"가용 {c.AvailableConstellationPoints}P / 총 {c.TotalConstellationPoints}P · 사용 {c.InvestedPoints}P",GrowthTheme.Muted);
            if(Prefs.DevMode&&GrowthTheme.Button(new Rect(r.xMax-105,r.y+29,105,27),"DEV 초기화"))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("별자리 투자 전체를 초기화할까요?",c.ResetConstellations));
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
            GrowthTheme.Label(new Rect(inner.x,inner.y,inner.width,28),StarGroups[constellationGroup]+" 별자리 · "+level,GrowthTheme.Teal,TextAnchor.MiddleLeft,GameFont.Medium);
            var nodes=ConstellationCatalog.Group(constellationGroup);
            float detailH=Mathf.Min(150f,inner.height*.42f);
            var graph=new Rect(inner.x+8,inner.y+36,Mathf.Max(20,inner.width-16),Mathf.Max(30,inner.height-45-detailH));
            var points=new Vector2[nodes.Count];
            for(int i=0;i<nodes.Count;i++)
                points[i]=new Vector2(graph.x+graph.width*Mathf.Clamp01(nodes[i].x),graph.y+graph.height*Mathf.Clamp01(nodes[i].y));
            if(Event.current.type==EventType.Repaint)
                for(int i=0;i<nodes.Count;i++)
                    foreach(var parent in nodes[i].prerequisites)
                    {
                        int j=nodes.IndexOf(parent);
                        if(j>=0)Widgets.DrawLine(points[j],points[i],c.OwnsNode(parent)?GrowthTheme.Teal:GrowthTheme.Muted,1.5f);
                    }
            float size=Mathf.Clamp(Mathf.Min(graph.width/9f,graph.height/7f),18,36);
            for(int i=0;i<nodes.Count;i++)
            {
                var n=nodes[i];var p=points[i];var node=new Rect(p.x-size/2,p.y-size/2,size,size);
                bool owned=c.OwnsNode(n),available=c.NodeBlockReason(n)=="";
                Color color=owned?new Color(.15f,.48f,.39f):available?new Color(.30f,.34f,.15f):n.implemented?GrowthTheme.Track:new Color(.13f,.15f,.18f);
                Widgets.DrawBoxSolid(node,color);
                var old=GUI.color;
                try{GUI.color=selectedStar==i?Color.white:owned?GrowthTheme.Teal:available?GrowthTheme.ReserveColor:GrowthTheme.Muted;Widgets.DrawBox(node,selectedStar==i?2:1);}
                finally{GUI.color=old;}
                GrowthTheme.Label(node,(i+1).ToString(),owned?GrowthTheme.Teal:available?GrowthTheme.ReserveColor:GrowthTheme.Muted,TextAnchor.MiddleCenter);
                if(Widgets.ButtonInvisible(node))selectedStar=i;
                TooltipHandler.TipRegion(node,n.LabelCap+"\n"+n.description+"\n"+(owned?"투자 완료":available?"투자 가능":c.NodeBlockReason(n))+(constellationGroup==1?"\n\n"+c.StarCombatStatus:""));
            }
            var detail=new Rect(inner.x,inner.yMax-detailH,inner.width,detailH);
            Widgets.DrawBoxSolid(detail,GrowthTheme.Track);
            if(selectedStar<0||selectedStar>=nodes.Count)
            {
                GrowthTheme.Label(detail.ContractedBy(7),"노드 선택 · 녹색: 투자 완료 / 노란색: 가능 / 회색: 잠김",GrowthTheme.Muted);
                return;
            }
            var selected=nodes[selectedStar];
            string reason=c.NodeBlockReason(selected);
            GrowthTheme.Label(new Rect(detail.x+7,detail.y+2,detail.width-14,24),selected.LabelCap+" · "+selected.cost+"P",GrowthTheme.Teal);
            string requirements="";
            foreach(var req in selected.requirements)requirements+=(requirements==""?"":" / ")+req.skill.LabelCap+" "+req.level;
            foreach(var pre in selected.prerequisites)requirements+=(requirements==""?"":" / ")+pre.LabelCap;
            if(requirements=="")requirements="조건 미정";
            GrowthTheme.Label(new Rect(detail.x+7,detail.y+27,detail.width-14,22),requirements,GrowthTheme.Muted);
            string desc=selected.description;
            if(c.OwnsNode(selected)&&(selected.defName=="AE_Star_Melee_BloodMist"||selected.defName=="AE_Star_Melee_Desperate"))
                desc=c.StarCombatStatus;
            GrowthTheme.Label(new Rect(detail.x+7,detail.y+50,detail.width-14,Mathf.Max(18,detail.height-83)),desc,Color.white,TextAnchor.UpperLeft);
            Rect buy=new Rect(detail.x+7,detail.yMax-29,detail.width-14,24);
            if(GrowthTheme.Button(buy,reason==""?"1P 투자":reason,false,reason==""))c.InvestNode(selected);
        }
    }
}
