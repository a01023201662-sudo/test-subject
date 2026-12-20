using System;
using System.Linq;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed partial class Dialog_ExperimentGrowth
    {
        private int settingsTab;
        private static Texture2D settingsGear;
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
        // A read-only equipment-style layout until the actual fusion system
        // defines awakening, costs, and applied state. Never treat registered
        // strings as active genes or mutate Pawn_GeneTracker from this preview.
        private string selectedFusion;
        private bool selectedCore=true,fusionNarrowDetail;
        private Vector2 fusionInventoryScroll,fusionDetailScroll;
        private void DrawGenes(Rect r,Gene_AdaptiveCore c)
        {
            AtlasTextures();
            float rw=Mathf.Clamp(r.width*.30f,170,315);
            bool wide=r.width>=610;
            if(!wide)
            {
                float half=(r.width-4)*.5f;
                if(GrowthTheme.Button(new Rect(r.x,r.y,half,28),"유전자 목록",!fusionNarrowDetail))fusionNarrowDetail=false;
                if(GrowthTheme.Button(new Rect(r.x+half+4,r.y,half,28),"상세",fusionNarrowDetail))fusionNarrowDetail=true;
                r.y+=33;r.height=Mathf.Max(25,r.height-33);
            }
            Rect left=wide?new Rect(r.x,r.y,r.width-rw-7,r.height):r;
            Rect right=wide?new Rect(left.xMax+7,r.y,rw,r.height):r;
            if(wide||!fusionNarrowDetail)
            {
            GrowthTheme.PanelBox(left);
            Rect box=left.ContractedBy(9);
            GrowthTheme.Label(new Rect(box.x,box.y,box.width,26),"적용 유전자",GrowthTheme.Teal);
            float topH=Mathf.Clamp(box.height*.28f,54,125);
            Rect active=new Rect(box.x,box.y+28,box.width,topH);
            float iconSize=Mathf.Clamp(Mathf.Min(66,topH-8),30,66);
            Rect core=new Rect(active.x+3,active.y+3,iconSize,iconSize);
            DrawFusionIcon(core,pawn.genes?.GenesListForReading.FirstOrDefault(g=>g is Gene_AdaptiveCore)?.def,selectedCore,true);
            if(Widgets.ButtonInvisible(core)){selectedCore=true;selectedFusion=null;fusionDetailScroll=Vector2.zero;fusionNarrowDetail=true;}
            GrowthTheme.Label(new Rect(core.xMax+7,core.y,Mathf.Max(20,active.width-iconSize-10),27),"적응형 생체 핵",Color.white);
            GrowthTheme.Label(new Rect(core.xMax+7,core.y+26,Mathf.Max(20,active.width-iconSize-10),26),"고유 인자 · 해제 불가",GrowthTheme.Muted,TextAnchor.MiddleLeft,GameFont.Tiny);
            float gy=active.yMax+5;
            GrowthTheme.Label(new Rect(box.x,gy,box.width,24),"융합 용량  ·  미구현",GrowthTheme.Muted);
            int segments=15;float seg=(box.width-(segments-1)*3)/segments;
            for(int i=0;i<segments;i++)Widgets.DrawBoxSolid(new Rect(box.x+i*(seg+3),gy+25,seg,8),GrowthTheme.Track);
            TooltipHandler.TipRegion(new Rect(box.x,gy,box.width,36),"융합 용량의 실제 값과 비용은 융합 시스템 구현 이후 표시됩니다. 현재는 레이아웃 미리보기입니다.");
            float iy=gy+43;
            var inventory=c.FusionGenes.Where(id=>!string.IsNullOrEmpty(id)).Distinct().ToList();
            GrowthTheme.Label(new Rect(box.x,iy,box.width,24),"미적용 유전자  ·  등록 "+inventory.Count,GrowthTheme.Teal);
            var outer=new Rect(box.x,iy+27,box.width,Mathf.Max(20,box.yMax-iy-27));
            float step=66;
            int cols=Mathf.Max(1,Mathf.FloorToInt(Mathf.Max(30,outer.width-16)/step));
            var view=new Rect(0,0,Mathf.Max(30,outer.width-16),Mathf.Max(outer.height,Mathf.CeilToInt(inventory.Count/(float)cols)*step));
            Widgets.BeginScrollView(outer,ref fusionInventoryScroll,view);
            if(inventory.Count==0)GrowthTheme.Label(new Rect(2,3,view.width-4,45),"등록된 융합 유전자가 없습니다.",GrowthTheme.Muted);
            for(int i=0;i<inventory.Count;i++)
            {
                string id=inventory[i];var def=DefDatabase<GeneDef>.GetNamedSilentFail(id);
                var rr=new Rect((i%cols)*step+3,(i/cols)*step+3,54,54);
                DrawFusionIcon(rr,def,!selectedCore&&selectedFusion==id,false);
                TooltipHandler.TipRegion(rr,def?.LabelCap.ToString()??id);
                if(Widgets.ButtonInvisible(rr)){selectedCore=false;selectedFusion=id;fusionDetailScroll=Vector2.zero;fusionNarrowDetail=true;}
            }
            Widgets.EndScrollView();
            }
            if(wide||fusionNarrowDetail)
            {
            GrowthTheme.PanelBox(right);
            var detail=right.ContractedBy(8);
            var detailView=new Rect(0,0,Mathf.Max(25,detail.width-16),Mathf.Max(detail.height,300));
            Widgets.BeginScrollView(detail,ref fusionDetailScroll,detailView);
            var selected=selectedCore?pawn.genes?.GenesListForReading.FirstOrDefault(g=>g is Gene_AdaptiveCore)?.def:DefDatabase<GeneDef>.GetNamedSilentFail(selectedFusion??"");
            DrawFusionIcon(new Rect((detailView.width-60)*.5f,3,60,60),selected,true,selectedCore);
            GrowthTheme.Label(new Rect(0,68,detailView.width,29),selectedCore?"적응형 생체 핵":selected?.LabelCap.ToString()??selectedFusion??"유전자 선택",Color.white,TextAnchor.MiddleCenter);
            GrowthTheme.Label(new Rect(0,100,detailView.width,23),selectedCore?"고유 인자 · 활성":"등록 · 발현 미구현",GrowthTheme.Teal);
            GrowthTheme.Label(new Rect(0,127,detailView.width,95),selectedCore?"실험체의 독립적인 신체 성장 및 기술 초월을 담당하는 생체 핵.":selected?.description??"등록된 유전자 정의가 현재 로드되어 있지 않습니다.",GrowthTheme.Muted,TextAnchor.UpperLeft);
            GrowthTheme.Label(new Rect(0,226,detailView.width,24),selectedCore?"융합 슬롯 사용 안 함":"슬롯 비용 및 각성 조건: 미정",GrowthTheme.Muted);
            GrowthTheme.Button(new Rect(0,256,detailView.width,30),selectedCore?"해제 불가":"발현 기능 미구현",false,false);
            Widgets.EndScrollView();
            }
        }
        private static void DrawFusionIcon(Rect r,GeneDef def,bool selected,bool active)
        {
            float rad=Mathf.Min(r.width,r.height)*.5f;
            Vector2 center=r.center;
            AtlasTex(atlasDisc,AtlasRect(center,rad),active?new Color(.20f,.16f,.15f):new Color(.09f,.11f,.15f));
            AtlasTex(atlasRing,AtlasRect(center,rad),selected?new Color(.95f,.77f,.63f):new Color(.36f,.43f,.49f));
            var tex=def?.Icon;
            if(tex!=null)
            {
                var old=GUI.color;
                try{GUI.color=active?Color.white:new Color(.69f,.74f,.78f);Widgets.DrawTextureFitted(r.ContractedBy(rad*.35f),tex,1);}
                finally{GUI.color=old;}
            }
            else GrowthTheme.Label(r,"?",GrowthTheme.Muted,TextAnchor.MiddleCenter,GameFont.Medium);
        }
    }
}
