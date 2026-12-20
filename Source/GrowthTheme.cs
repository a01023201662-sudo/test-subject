using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    // Shared visual language for the inspector, dashboard and resource gizmo.
    internal static class GrowthTheme
    {
        internal static readonly Color Panel = new Color(.060f,.075f,.105f);
        internal static readonly Color Track = new Color(.13f,.155f,.19f);
        internal static readonly Color Teal = new Color(.94f,.72f,.57f);
        internal static readonly Color Blue = new Color(.49f,.72f,.90f);
        internal static readonly Color Purple = new Color(.67f,.59f,.86f);
        internal static readonly Color Muted = new Color(.70f,.73f,.78f);
        internal static readonly Color Warning = new Color(.92f,.65f,.38f);
        internal static readonly Color Danger = new Color(.88f,.40f,.40f);
        internal static readonly Color ReserveColor = new Color(.97f,.77f,.38f);
        internal static void Label(Rect rect, string text, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, GameFont font = GameFont.Small)
        {
            var oldColor = GUI.color; var oldFont = Text.Font; var oldAnchor = Text.Anchor;
            try { GUI.color = color; Text.Font = font; Text.Anchor = anchor; Widgets.Label(rect, text); }
            finally { GUI.color = oldColor; Text.Font = oldFont; Text.Anchor = oldAnchor; }
        }
        internal static bool Button(Rect r,string text,bool selected=false,bool enabled=true)
        {
            enabled=enabled&&GUI.enabled;
            bool hover=enabled&&Mouse.IsOver(r);
            Color bg=!enabled?new Color(.13f,.15f,.18f):selected?new Color(.20f,.17f,.17f):hover?new Color(.13f,.16f,.21f):new Color(.085f,.10f,.135f);
            Color accent=text.Contains("과충전")?Warning:text.Contains("크로노스")?Blue:Teal;
            Widgets.DrawBoxSolid(r,bg);
            var old=GUI.color;
            try{GUI.color=selected||hover?accent:new Color(.20f,.23f,.28f);Widgets.DrawBoxSolid(new Rect(r.x+2,r.yMax-1.5f,r.width-4,selected?1.5f:.7f),GUI.color);}
            finally{GUI.color=old;}
            Label(r,text,!enabled?Muted:selected?accent:Color.white,TextAnchor.MiddleCenter);
            return enabled&&Widgets.ButtonInvisible(r);
        }
        internal static bool ListButton(Listing_Standard list,string text)
        {
            bool result=Button(list.GetRect(30f),text);list.Gap(3f);return result;
        }
        internal static void PanelBox(Rect r)
        {
            Widgets.DrawBoxSolid(r, Panel);
            var old = GUI.color;
            try { GUI.color = new Color(.16f,.19f,.24f); Widgets.DrawBoxSolid(new Rect(r.x,r.y,r.width,1f),GUI.color); }
            finally { GUI.color = old; }
        }
        internal static void Bar(Rect r,float fraction,Color color)
        {
            Widgets.DrawBoxSolid(r, Track);
            float f = Mathf.Clamp01(fraction);
            if (f > 0f) Widgets.DrawBoxSolid(new Rect(r.x,r.y,r.width*f,r.height),color);
        }
        internal static Color StabilityColor(Gene_AdaptiveCore c) => c.StabilityFactor < .95f ? Danger : c.StabilityFactor < 1f ? Warning : Teal;
        internal static void Resource(Rect r, Gene_AdaptiveCore c, bool compact = false)
        {
            float capacity = Mathf.Max(1f,c.BiomassCapacity);
            Label(new Rect(r.x,r.y,r.width*.44f,23f),"바이오매스",Teal);
            Label(new Rect(r.x+r.width*.44f,r.y,r.width*.56f,23f),$"{c.Biomass:F1} / {c.BiomassCapacity:F0}",Color.white,TextAnchor.MiddleRight);
            Rect bar = new Rect(r.x,r.y+25f,r.width,compact?10f:15f);
            Bar(bar,c.Biomass/capacity,Teal);
            float target = Mathf.Clamp01(c.StabilityReference/capacity);
            Widgets.DrawBoxSolid(new Rect(Mathf.Clamp(bar.x+bar.width*target-1f,bar.x,bar.xMax-2f),bar.y,2f,bar.height),Color.white);
            float reserveX=Mathf.Clamp(bar.x+bar.width*Mathf.Clamp01(c.ReserveFraction)-1f,bar.x,bar.xMax-2f);
            Widgets.DrawBoxSolid(new Rect(reserveX,bar.y-2f,2f,bar.height+4f),ReserveColor);
            Label(new Rect(r.x,bar.yMax+3f,r.width,23f),$"안정도 {c.Stability:P0} · {c.StabilityStatus}  ×{c.StabilityFactor:F2}",StabilityColor(c));
        }
        internal static void Metric(Rect r,string name,string value,float fraction,Color color)
        {
            Label(new Rect(r.x,r.y,r.width*.62f,22f),name,Muted);
            Label(new Rect(r.x+r.width*.62f,r.y,r.width*.38f,22f),value,Color.white,TextAnchor.MiddleRight);
            Bar(new Rect(r.x,r.y+23f,r.width,6f),fraction,color);
        }
        private static Texture2D anatomy;
        private static bool Ellipse(float x,float y,float cx,float cy,float rx,float ry)
        {
            float dx=(x-cx)/rx,dy=(y-cy)/ry; return dx*dx+dy*dy<=1f;
        }
        private static bool Segment(float x,float y,float ax,float ay,float bx,float by,float radius)
        {
            float dx=bx-ax,dy=by-ay;
            float t=Mathf.Clamp01(((x-ax)*dx+(y-ay)*dy)/(dx*dx+dy*dy));
            float px=x-ax-t*dx,py=y-ay-t*dy;
            return px*px+py*py<=radius*radius;
        }
        // Original procedural schematic, no dependency on health-tab artwork.
        internal static void Anatomy(Rect r)
        {
            if (anatomy == null)
            {
                const int w=112,h=232;
                var pixels=new Color[w*h];
                for(int y=0;y<h;y++) for(int x=0;x<w;x++)
                {
                    float xx=x, yy=h-1-y;
                    bool body=Ellipse(xx,yy,56,25,17,22)||Segment(xx,yy,56,44,56,58,9)
                        ||Ellipse(xx,yy,56,83,26,32)||Ellipse(xx,yy,56,114,22,22)
                        ||Segment(xx,yy,31,65,17,103,9)||Segment(xx,yy,17,103,10,141,7)
                        ||Segment(xx,yy,81,65,95,103,9)||Segment(xx,yy,95,103,102,141,7)
                        ||Segment(xx,yy,43,128,39,174,12)||Segment(xx,yy,39,174,36,216,9)
                        ||Segment(xx,yy,69,128,73,174,12)||Segment(xx,yy,73,174,76,216,9)
                        ||Ellipse(xx,yy,33,222,12,5)||Ellipse(xx,yy,79,222,12,5);
                    Color c=body?new Color(.16f,.30f,.40f,.94f):Color.clear;
                    if(body)
                    {
                        bool bones=Segment(xx,yy,56,48,56,125,2.7f)
                            ||Segment(xx,yy,31,66,17,103,2.2f)||Segment(xx,yy,17,103,10,140,1.8f)
                            ||Segment(xx,yy,81,66,95,103,2.2f)||Segment(xx,yy,95,103,102,140,1.8f)
                            ||Segment(xx,yy,43,128,39,174,3f)||Segment(xx,yy,39,174,36,215,2.5f)
                            ||Segment(xx,yy,69,128,73,174,3f)||Segment(xx,yy,73,174,76,215,2.5f);
                        if(bones)c=new Color(.53f,.67f,.80f,.95f);
                        if(Ellipse(xx,yy,56,23,12,14))c=new Color(.60f,.49f,.80f,.95f);
                        if(Ellipse(xx,yy,44,76,9,20)||Ellipse(xx,yy,68,76,9,20))c=new Color(.39f,.66f,.79f,.96f);
                        if(Ellipse(xx,yy,58,87,6,9))c=new Color(.89f,.43f,.47f,.98f);
                        if(Ellipse(xx,yy,47,102,13,7))c=new Color(.70f,.47f,.40f,.96f);
                        if(Ellipse(xx,yy,66,108,8,9))c=new Color(.34f,.80f,.66f,.96f);
                        if(Ellipse(xx,yy,44,116,4,8)||Ellipse(xx,yy,68,120,4,8))c=new Color(.68f,.52f,.77f,.96f);
                    }
                    pixels[y*w+x]=c;
                }
                anatomy=new Texture2D(w,h,TextureFormat.RGBA32,false);
                anatomy.name="AE_AnatomySchematic";
                anatomy.SetPixels(pixels); anatomy.Apply();
                anatomy.filterMode=FilterMode.Bilinear;
            }
            Widgets.DrawTextureFitted(r,anatomy,1f);
        }
    }

    public sealed class Gizmo_Biomass : Gizmo
    {
        private readonly Pawn pawn;
        private bool dragging;
        private static Texture2D fill,highlight,empty,targetMarker;
        public Gizmo_Biomass(Pawn pawn) { this.pawn=pawn; Order=-90f; alsoClickIfOtherInGroupClicked=false; }
        public override float GetWidth(float maxWidth) => Mathf.Min(218f,maxWidth);
        private static void Prepare()
        {
            if(fill!=null)return;
            fill=SolidColorMaterials.NewSolidColorTexture(GrowthTheme.Teal);
            highlight=SolidColorMaterials.NewSolidColorTexture(new Color(.49f,.88f,.75f));
            empty=SolidColorMaterials.NewSolidColorTexture(GrowthTheme.Track);
            targetMarker=SolidColorMaterials.NewSolidColorTexture(GrowthTheme.ReserveColor);
        }
        public override GizmoResult GizmoOnGUI(Vector2 topLeft,float maxWidth,GizmoRenderParms parms)
        {
            var c=Gene_AdaptiveCore.Get(pawn);
            if(c==null)return new GizmoResult(GizmoState.Clear);
            Prepare();
            Rect r=new Rect(topLeft.x,topLeft.y,GetWidth(maxWidth),75f);
            GrowthTheme.PanelBox(r);
            Rect inner=r.ContractedBy(6f);
            Rect header=new Rect(inner.x,inner.y,inner.width,22f);
            GrowthTheme.Label(new Rect(header.x,header.y,header.width*.44f,22),"바이오매스",GrowthTheme.Teal);
            GrowthTheme.Label(new Rect(header.x+header.width*.44f,header.y,header.width*.56f,22),
                $"{c.Biomass:F1}/{c.BiomassCapacity:F0}",Color.white,TextAnchor.MiddleRight);
            Rect bar=new Rect(inner.x,inner.y+26f,inner.width,14f);
            float reserve=Mathf.Clamp01(c.ReserveFraction);
            float stable=Mathf.Clamp01(c.StabilityReference/Mathf.Max(1f,c.BiomassCapacity));
            // The same draggable bar used by vanilla gene resources. Only the
            // growth-investment reserve changes, not the current stock.
            Widgets.DraggableBar(bar,fill,highlight,empty,targetMarker,ref dragging,
                Mathf.Clamp01(c.Biomass/Mathf.Max(1f,c.BiomassCapacity)),ref reserve,null,100,0f,1f);
            c.ReserveFraction=Mathf.Clamp01(reserve);
            float markerX=Mathf.Clamp(bar.x+3f+(bar.width-8f)*stable,bar.x+2f,bar.xMax-3f);
            Widgets.DrawBoxSolid(new Rect(markerX,bar.y+bar.height-5f,2f,5f),Color.white);
            Rect bottom=new Rect(inner.x,bar.yMax+5f,inner.width,20f);
            GrowthTheme.Label(new Rect(bottom.x,bottom.y,bottom.width*.48f,20),$"비축 {c.ReserveFraction:P0}",GrowthTheme.ReserveColor);
            GrowthTheme.Label(new Rect(bottom.x+bottom.width*.48f,bottom.y,bottom.width*.52f,20),
                $"안정도 {c.Stability:P0}",GrowthTheme.StabilityColor(c),TextAnchor.MiddleRight);
            TooltipHandler.TipRegion(r,$"바이오매스 {c.Biomass:F2}/{c.BiomassCapacity:F2}\n최소 비축량 {c.ReserveAmount:F1} ({c.ReserveFraction:P0})\n안정도 기준량 {c.StabilityReference:F1}\n투자 전 순생성 {c.BiomassDailyRate:+0.00;-0.00;0.00}/일\n노란 선: 드래그하여 최소 성장 투자 비축량 변경\n흰 짧은 선: 안정도 100% 기준\n상단 또는 하단 클릭: 자원·대사 관리\n재생·크로노스 등 능력 비용은 별도입니다.");
            if(Widgets.ButtonInvisible(header)||Widgets.ButtonInvisible(bottom))
                return new GizmoResult(GizmoState.Interacted,Event.current);
            return new GizmoResult(Mouse.IsOver(r)?GizmoState.Mouseover:GizmoState.Clear);
        }
        public override void ProcessInput(Event ev)
        {
            if(Gene_AdaptiveCore.Get(pawn)!=null)Find.WindowStack.Add(new Dialog_ExperimentGrowth(pawn,Dialog_ExperimentGrowth.ResourceTab));
        }
    }
}
