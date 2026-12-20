using System;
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
    }
}
