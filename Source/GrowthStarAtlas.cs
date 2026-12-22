using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed partial class Dialog_ExperimentGrowth
    {
        private static readonly string[] AtlasNames={"사격","격투","건설","채굴","요리","재배","조련","제작","예술","의료","사교","연구","복합기예","이동"};
        private static readonly string[] AtlasSkills={"Shooting","Melee","Construction","Mining","Cooking","Plants","Animals","Crafting","Artistic","Medicine","Social","Intellectual"};
        private static readonly Color AtlasGold=new Color(.91f,.75f,.40f);
        private static readonly Color AtlasRed=new Color(.85f,.34f,.39f);
        private static readonly Color AtlasLine=new Color(.24f,.34f,.43f);
        private static Texture2D atlasDisc,atlasRing,atlasStar,atlasGlow;
        private int flashGroup=-1,flashNode=-1;
        private float flashTime=-100f;
        private int atlasGroup=-1; // -1 all, -2 karma
        private int atlasSelected=-1;
        private Vector2 atlasPan,atlasMouseDown,atlasDetailScroll;
        private float atlasZoom=1f;
        private bool atlasDragging,atlasMoved,atlasNeedsFocus;
        private int atlasKarmaBranch;
        private Vector2 cameraFrom,cameraTo;
        private float cameraStart=-100f,zoomFrom=1f,zoomTo=1f,silhouetteStart=-100f;
        private bool cameraMoving;
        private static Texture2D skyTexture;
        private static readonly System.Collections.Generic.Dictionary<int,Texture2D> silhouettes=new System.Collections.Generic.Dictionary<int,Texture2D>();
        private static void AtlasTextures()
        {
            if(atlasDisc!=null)return;
            const int n=96;
            var d=new Color32[n*n];var r=new Color32[n*n];var star=new Color32[n*n];var glow=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float dx=(x+.5f-n*.5f)/(n*.5f),dy=(y+.5f-n*.5f)/(n*.5f),v=Mathf.Sqrt(dx*dx+dy*dy);
                byte a=(byte)Mathf.RoundToInt(Mathf.Clamp01((.98f-v)*n/2f)*255f);
                byte b=(byte)Mathf.RoundToInt(Mathf.Clamp01((v-.87f)*n/2f)*a);
                d[y*n+x]=new Color32(255,255,255,a);r[y*n+x]=new Color32(255,255,255,b);
                float cross=Mathf.Max(0,1-Mathf.Abs(dx)*8-Mathf.Abs(dy))*Mathf.Max(0,1-v);
                cross=Mathf.Max(cross,Mathf.Max(0,1-Mathf.Abs(dy)*8-Mathf.Abs(dx))*Mathf.Max(0,1-v));
                float core=Mathf.Clamp01((.22f-v)*10);
                star[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(Mathf.Clamp01(Mathf.Max(cross*2,core))*255));
                glow[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(Mathf.Pow(Mathf.Clamp01(1-v),2.8f)*180));
            }
            atlasDisc=new Texture2D(n,n,TextureFormat.RGBA32,false);atlasDisc.name="AE_AtlasDisc";atlasDisc.SetPixels32(d);atlasDisc.Apply(false,true);atlasDisc.filterMode=FilterMode.Bilinear;
            atlasRing=new Texture2D(n,n,TextureFormat.RGBA32,false);atlasRing.name="AE_AtlasRing";atlasRing.SetPixels32(r);atlasRing.Apply(false,true);atlasRing.filterMode=FilterMode.Bilinear;
            atlasStar=new Texture2D(n,n,TextureFormat.RGBA32,false);atlasStar.SetPixels32(star);atlasStar.Apply(false,true);atlasStar.filterMode=FilterMode.Bilinear;
            atlasGlow=new Texture2D(n,n,TextureFormat.RGBA32,false);atlasGlow.SetPixels32(glow);atlasGlow.Apply(false,true);atlasGlow.filterMode=FilterMode.Bilinear;
        }
        private static void AtlasTex(Texture2D tex,Rect r,Color c)
        {
            var old=GUI.color;
            try{GUI.color=c;GUI.DrawTexture(r,tex);}
            finally{GUI.color=old;}
        }
        private static Rect AtlasRect(Vector2 p,float radius)=>new Rect(p.x-radius,p.y-radius,radius*2,radius*2);
        // One continuous world: all fourteen groups remain in this space
        // at every camera position. No replacement window or separate graph.
        // Pixel-space dimensions traced from the approved artwork. A single
        // uniform world-to-screen scale is used for every view and shape.
        private static readonly Vector2[] AtlasSizes={
            new Vector2(184,200),
            new Vector2(180,180),
            new Vector2(175,175),
            new Vector2(180,170),
            new Vector2(200,162),
            new Vector2(170,151),
            new Vector2(189,178),
            new Vector2(200,120),
            new Vector2(240,160),
            new Vector2(150,150),
            new Vector2(232,160),
            new Vector2(188,132),
            new Vector2(144,144),
            new Vector2(186,142)};
        // Open ring: five top, five bottom, and two on each side.
        // More clearance than the former ellipse at low overview zoom.
        private static readonly Vector2[] AtlasCenters={
            new Vector2(-735,-420),new Vector2(-367,-420),new Vector2(0,-420),
            new Vector2(367,-420),new Vector2(735,-420),
            new Vector2(-735,-140),new Vector2(-735,140),
            new Vector2(735,-140),new Vector2(735,140),
            new Vector2(-735,420),new Vector2(-367,420),new Vector2(0,420),
            new Vector2(735,420),new Vector2(367,420)};
        private static Vector2 AtlasCenter(int group)=>AtlasCenters[group];
        private static Vector2 AtlasHub(int group)=>AtlasCenter(group);
        private static Vector2 AtlasSize(int group)=>AtlasSizes[group]*1.20f;
        private static Vector2 AtlasNode(int group,ConstellationNodeDef n)
            =>AtlasCenter(group)+Vector2.Scale(new Vector2(n.x-.5f,n.y-.5f),AtlasSize(group));
        private static float AtlasFit(Rect r)=>Mathf.Max(.01f,Mathf.Min(Mathf.Max(20,r.width-48f)/1770f,Mathf.Max(20,r.height-48f)/1120f));
        private float AtlasScale(Rect r)=>AtlasFit(r)*atlasZoom;
        // Pan is expressed in world coordinates, so layout changes do not
        // invalidate camera interpolation or input hit testing.
        private Vector2 AtlasScreen(Rect r,Vector2 world)=>r.center+(world+atlasPan)*AtlasScale(r);
        private void AtlasAnimate(Vector2 pan,float zoom)
        {
            cameraFrom=atlasPan;cameraTo=pan;zoomFrom=atlasZoom;zoomTo=zoom;
            cameraStart=Time.realtimeSinceStartup;cameraMoving=true;
        }
        private void AtlasCamera()
        {
            if(!cameraMoving)return;
            float t=Mathf.Clamp01((Time.realtimeSinceStartup-cameraStart)/.42f);
            float ease=t*t*(3-2*t);
            atlasPan=Vector2.Lerp(cameraFrom,cameraTo,ease);
            atlasZoom=Mathf.Lerp(zoomFrom,zoomTo,ease);
            if(t>=1)cameraMoving=false;
        }
        private void AtlasHome()
        {atlasGroup=-1;atlasSelected=-1;atlasDetailScroll=Vector2.zero;atlasDragging=false;atlasNeedsFocus=false;AtlasAnimate(Vector2.zero,1);}
        private void AtlasFocus(Rect r,int group,int node=-1)
        {
            atlasGroup=group;atlasSelected=node;atlasDetailScroll=Vector2.zero;
            atlasNeedsFocus=true;silhouetteStart=Time.realtimeSinceStartup;
        }
        private void AtlasZoomAt(Rect r,Vector2 point,float factor)
        {
            cameraMoving=false;
            float old=AtlasScale(r);
            Vector2 world=(point-r.center)/old-atlasPan;
            atlasZoom=Mathf.Clamp(atlasZoom*factor,.65f,14f);
            atlasPan=(point-r.center)/AtlasScale(r)-world;
            if(atlasZoom<=1.05f&&atlasGroup!=-1){atlasGroup=-1;atlasSelected=-1;}
        }
        private SkillRecord AtlasSkill(int group)
        {
            if(group<0||group>=AtlasSkills.Length||pawn.skills==null)return null;
            return pawn.skills.skills.FirstOrDefault(s=>s.def.defName==AtlasSkills[group]);
        }
        private static float AtlasXP(SkillRecord skill)
        {
            if(skill==null)return 0;
            if(skill.levelInt>=30)return 1;
            return Mathf.Clamp01(TranscendentSkills.Progress(skill)/Mathf.Max(1,skill.XpRequiredForLevelUp));
        }
        private static void AtlasArc(Vector2 center,float radius,float from,float span,Color color,float width)
        {
            int count=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(span)/(.22f)));
            Vector2 prev=center+new Vector2(Mathf.Cos(from),Mathf.Sin(from))*radius;
            for(int i=1;i<=count;i++)
            {
                float a=from+span*i/count;Vector2 next=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;
                Widgets.DrawLine(prev,next,color,width);prev=next;
            }
        }
        // Original compact line-art symbols for each skill, without external icons.
        private static readonly float[][] AtlasIcons={
            new float[]{-.75f,0,.75f,0,0,-.75f,0,.75f,-.5f,-.5f,.5f,-.5f,.5f,-.5f,.5f,.5f,.5f,.5f,-.5f,.5f,-.5f,.5f,-.5f,-.5f},
            new float[]{-.65f,.65f,.65f,-.65f,.65f,-.65f,.5f,-.15f,-.15f,.5f,-.5f,.15f,-.55f,.55f,-.7f,.7f},
            new float[]{-.65f,-.45f,.45f,-.45f,-.65f,-.45f,-.65f,-.1f,-.65f,-.1f,.45f,-.1f,.05f,-.1f,.05f,.65f},
            new float[]{-.7f,-.4f,0,-.65f,0,-.65f,.65f,-.2f,0,-.65f,-.15f,.65f},
            new float[]{-.6f,-.1f,-.4f,.55f,-.4f,.55f,.4f,.55f,.4f,.55f,.6f,-.1f,-.7f,-.1f,.7f,-.1f,-.25f,-.65f,-.1f,-.3f,.25f,-.65f,.1f,-.3f},
            new float[]{0,.7f,0,-.55f,0,.2f,-.55f,-.35f,0,.05f,.55f,-.5f,-.55f,-.35f,-.1f,-.25f,.55f,-.5f,.1f,-.25f},
            new float[]{-.55f,.15f,0,-.15f,0,-.15f,.55f,.15f,.55f,.15f,.3f,.6f,.3f,.6f,-.3f,.6f,-.3f,.6f,-.55f,.15f,-.55f,-.5f,-.35f,-.7f,.55f,-.5f,.35f,-.7f},
            new float[]{-.7f,.45f,.65f,.45f,-.4f,.45f,-.1f,-.15f,-.1f,-.15f,.65f,-.15f,.65f,-.15f,.3f,-.45f,.3f,-.45f,-.55f,-.45f},
            new float[]{-.65f,.5f,.4f,-.55f,.4f,-.55f,.65f,-.3f,.65f,-.3f,-.4f,.6f,-.4f,.6f,-.65f,.5f,-.7f,.7f,-.4f,.6f},
            new float[]{-.65f,0,.65f,0,0,-.65f,0,.65f},
            new float[]{-.6f,-.45f,.6f,-.45f,.6f,-.45f,.6f,.3f,.6f,.3f,-.1f,.3f,-.1f,.3f,-.55f,.65f,-.55f,.65f,-.45f,.3f,-.45f,.3f,-.6f,.3f,-.6f,.3f,-.6f,-.45f},
            new float[]{0,-.45f,-.6f,-.6f,-.6f,-.6f,-.6f,.4f,-.6f,.4f,0,.55f,0,.55f,.6f,.4f,.6f,.4f,.6f,-.6f,.6f,-.6f,0,-.45f,0,-.45f,0,.55f},
            new float[]{-.65f,0,0,-.65f,0,-.65f,.65f,0,.65f,0,0,.65f,0,.65f,-.65f,0,-.5f,0,.5f,0,0,-.5f,0,.5f},
            new float[]{-.65f,.4f,-.1f,-.15f,-.1f,-.15f,-.65f,-.65f,-.1f,-.15f,.5f,-.15f,.5f,-.15f,.15f,.25f,.15f,.25f,.6f,.65f}
        };
        private static void AtlasIcon(int group,Vector2 center,float radius,Color color)
        {
            var lines=AtlasIcons[group];
            for(int i=0;i+3<lines.Length;i+=4)
                Widgets.DrawLine(center+new Vector2(lines[i],lines[i+1])*radius,center+new Vector2(lines[i+2],lines[i+3])*radius,color,Mathf.Clamp(radius*.14f,1f,2.4f));
        }
        private static bool AtlasOnscreen(Rect r,Vector2 p,float pad)=>p.x>=-pad&&p.y>=-pad&&p.x<=r.width+pad&&p.y<=r.height+pad;
        private static readonly Vector2[] KarmaPoints={
            new Vector2(0,-96),new Vector2(0,-62),new Vector2(0,-12),new Vector2(0,60),
            new Vector2(-37,96),new Vector2(37,96),new Vector2(-56,-58),new Vector2(-112,-54),
            new Vector2(-146,42),new Vector2(-112,42),new Vector2(-78,42),new Vector2(-112,65),
            new Vector2(56,-58),new Vector2(112,-54),new Vector2(146,42),new Vector2(112,42),
            new Vector2(78,42),new Vector2(112,65)};
        private static readonly int[][] KarmaPaths={
            new[]{0,1,2,3,4,5,3},new[]{1,6,7,8,9,10,7},new[]{8,11,10},
            new[]{1,12,13,14,15,16,13},new[]{14,17,16}};
        private void AtlasDrawKarma(Rect r)
        {
            float scale=AtlasScale(r);
            Vector2 center=AtlasScreen(r,Vector2.zero);
            if(!AtlasOnscreen(r,center,170*scale))return;
            bool focus=atlasGroup==-2;
            if(focus)
            {
                float elapsed=Time.realtimeSinceStartup-silhouetteStart;
                float fade=Mathf.Clamp01(elapsed/.22f)*Mathf.Clamp01((2.8f-elapsed)/1.5f);
                if(fade>0)
                {
                    // Soft silhouette of the beam, pillar and pans, using
                    // independent contours rather than investable nodes.
                    Color echo=new Color(.84f,.68f,.48f,fade*.13f);
                    Vector2 a=AtlasScreen(r,new Vector2(0,-94)),b=AtlasScreen(r,new Vector2(0,61));
                    Widgets.DrawLine(a,b,echo,Mathf.Clamp(10*scale,2,22));
                    Widgets.DrawLine(AtlasScreen(r,new Vector2(-112,-54)),AtlasScreen(r,new Vector2(112,-54)),echo,Mathf.Clamp(7*scale,2,18));
                    foreach(float x in new[]{-112f,112f})
                    {
                        Vector2 pan=AtlasScreen(r,new Vector2(x,47));
                        AtlasTex(atlasGlow,new Rect(pan.x-54*scale,pan.y-17*scale,108*scale,45*scale),echo);
                    }
                }
            }
            foreach(var path in KarmaPaths)
                for(int i=1;i<path.Length;i++)
                    Widgets.DrawLine(AtlasScreen(r,KarmaPoints[path[i-1]]),AtlasScreen(r,KarmaPoints[path[i]]),new Color(.48f,.39f,.32f,focus?1f:.8f),focus?1.4f:.8f);
            for(int i=0;i<KarmaPoints.Length;i++)
            {
                var p=AtlasScreen(r,KarmaPoints[i]);
                Color col=i>=12?new Color(.65f,.48f,.81f):i>=6?AtlasGold:new Color(.81f,.79f,.74f);
                bool terminal=i==0||i==9||i==15||i==3;
                float rad=terminal?3.4f:2f;
                AtlasTex(atlasDisc,AtlasRect(p,rad),col);
                if(focus&&((atlasKarmaBranch==1&&i>=6&&i<12)||(atlasKarmaBranch==2&&i>=12)))
                    AtlasTex(atlasRing,AtlasRect(p,6),col);
            }
            if(focus||scale>.2f)
            {
                GrowthTheme.Label(new Rect(center.x-70,center.y+104*scale,140,23),"카르마 · 기획 중",AtlasGold,TextAnchor.MiddleCenter,GameFont.Tiny);
            }
        }
        // Authored, low-contrast emblem contours. Each polygon is independent
        // from the node layout and fades out after selecting the constellation.
        private static readonly int[][][] AtlasContours={
            new[]{new[]{1,2,3,4,5,6,7,8,9,10,11,6,1},new[]{6,16,15,17}},
            new[]{new[]{2,1,0,4,5,10},new[]{12,11,0,13,16,14}},
            new[]{new[]{0,1,2,13,12,11,10,9,8,7,4,5}},
            new[]{new[]{0,1,2,3,4,14,7,6,5},new[]{6,8,9,10,11,12,13,7}},
            new[]{new[]{0,1,2,3,4,5,6,9,7,8,10,11,12,13}},
            new[]{new[]{0,3,13,4,5,6},new[]{0,7,14,8,9,10}},
            new[]{new[]{0,1,2,3,4,5,6,7,8,9,10,11,12,13,14}},
            new[]{new[]{0,1,2,3,4,5,6,7,8,9,10,11,12,13,14}},
            new[]{new[]{0,1,2,3,5,4,6,7},new[]{14,9,12,13},new[]{8,10,11}},
            new[]{new[]{0,1,2,3,13,4,5,6,12,7,8,9,14,10,11}},
            new[]{new[]{0,1,2,3,4,5,7,6,8,9},new[]{10,11,12,13,14}},
            new[]{new[]{0,6,5,4,3,2},new[]{0,2,8,9,10,11}},
            new[]{new[]{1,6,2,7,3,8,4,5}},
            new[]{new[]{0,1,2,3,4,6,5,7,8,9,10,11,12,13,14}}
        };
        private static readonly int[][][] AtlasSmoothPaths={
            new[]{new[]{1,2,3,4,5,6,7,8,9,10,11}},
            new int[0][],
            new int[0][],
            new[]{new[]{0,1,2,3,4},new[]{4,14,7,6,5,0}},
            new[]{new[]{4,3,2,1,0,13,12,11,10}},
            new int[0][],
            new int[0][],
            new int[0][],
            new int[0][],
            new int[0][],
            new int[0][],
            new int[0][],
            new int[0][],
            new int[0][]
        };
        private static Vector2 AtlasNormalized(int g,int order)
        {
            var node=ConstellationCatalog.Group(g).FirstOrDefault(n=>n.order==order);
            return node==null?Vector2.zero:new Vector2(node.x,node.y);
        }
        // Same interpolation for the guide edge and its temporary silhouette.
        private static readonly System.Collections.Generic.Dictionary<(int,int,int),Vector2[]> edgeSamplesCache=new System.Collections.Generic.Dictionary<(int,int,int),Vector2[]>();
        private static Vector2[] AtlasEdgeSamples(int g,int a,int b)
        {
            var key=(g,a,b);
            if(edgeSamplesCache.TryGetValue(key,out var points))return points;
            points=AtlasBuildEdgeSamples(g,a,b);edgeSamplesCache[key]=points;return points;
        }
        private static readonly System.Collections.Generic.Dictionary<(int,int,int),Vector2[]> atlasBends=new System.Collections.Generic.Dictionary<(int,int,int),Vector2[]>{
            {(8,0,1),new[]{new Vector2(0.3422170f,0.0305832f),new Vector2(0.3298584f,0.0308960f),new Vector2(0.3171702f,0.0321426f),new Vector2(0.3042318f,0.0342773f),new Vector2(0.2911224f,0.0372543f),new Vector2(0.2779215f,0.0410278f),new Vector2(0.2647085f,0.0455521f),new Vector2(0.2515625f,0.0507813f),new Vector2(0.2385630f,0.0566696f),new Vector2(0.2257894f,0.0631714f),new Vector2(0.2133209f,0.0702408f),new Vector2(0.2012370f,0.0778320f),new Vector2(0.1896169f,0.0858994f),new Vector2(0.1785400f,0.0943970f),new Vector2(0.1680857f,0.1032791f)}},
            {(8,1,2),new[]{new Vector2(0.1467204f,0.1225159f),new Vector2(0.1353516f,0.1337402f),new Vector2(0.1242757f,0.1460632f),new Vector2(0.1135417f,0.1593750f),new Vector2(0.1031982f,0.1735657f),new Vector2(0.0932943f,0.1885254f),new Vector2(0.0838786f,0.2041443f),new Vector2(0.0750000f,0.2203125f),new Vector2(0.0667074f,0.2369202f),new Vector2(0.0590495f,0.2538574f),new Vector2(0.0520752f,0.2710144f),new Vector2(0.0458333f,0.2882812f),new Vector2(0.0403727f,0.3055481f),new Vector2(0.0357422f,0.3227051f),new Vector2(0.0319906f,0.3396423f)}},
            {(8,2,3),new[]{new Vector2(0.0240387f,0.3750641f),new Vector2(0.0195882f,0.3939697f),new Vector2(0.0158091f,0.4129120f),new Vector2(0.0126953f,0.4318359f),new Vector2(0.0102407f,0.4506866f),new Vector2(0.0084391f,0.4694092f),new Vector2(0.0072845f,0.4879486f),new Vector2(0.0067708f,0.5062500f),new Vector2(0.0068919f,0.5242584f),new Vector2(0.0076416f,0.5419189f),new Vector2(0.0090139f,0.5591766f),new Vector2(0.0110026f,0.5759766f),new Vector2(0.0136017f,0.5922638f),new Vector2(0.0168050f,0.6079834f),new Vector2(0.0206065f,0.6230804f)}},
            {(8,3,5),new[]{new Vector2(0.0324422f,0.6772629f),new Vector2(0.0421549f,0.7144897f),new Vector2(0.0539673f,0.7491348f),new Vector2(0.0677083f,0.7811523f),new Vector2(0.0832072f,0.8104965f),new Vector2(0.1002930f,0.8371216f),new Vector2(0.1187948f,0.8609818f),new Vector2(0.1385417f,0.8820313f),new Vector2(0.1593628f,0.9002243f),new Vector2(0.1810872f,0.9155151f),new Vector2(0.2035441f,0.9278580f),new Vector2(0.2265625f,0.9372070f),new Vector2(0.2499715f,0.9435165f),new Vector2(0.2736003f,0.9467407f),new Vector2(0.2972778f,0.9468338f)}},
            {(8,5,4),new[]{new Vector2(0.3440643f,0.9428772f),new Vector2(0.3668376f,0.9402832f),new Vector2(0.3890859f,0.9360046f),new Vector2(0.4107422f,0.9300781f),new Vector2(0.4317393f,0.9225403f),new Vector2(0.4520101f,0.9134277f),new Vector2(0.4714874f,0.9027771f),new Vector2(0.4901042f,0.8906250f),new Vector2(0.5077932f,0.8770081f),new Vector2(0.5244873f,0.8619629f),new Vector2(0.5401194f,0.8455261f),new Vector2(0.5546224f,0.8277344f),new Vector2(0.5679291f,0.8086243f),new Vector2(0.5799723f,0.7882324f),new Vector2(0.5906850f,0.7665955f)}},
            {(8,4,6),new[]{new Vector2(0.6134186f,0.7107040f),new Vector2(0.6214111f,0.6815308f),new Vector2(0.6248016f,0.6557083f),new Vector2(0.6244141f,0.6327148f),new Vector2(0.6210724f,0.6120285f),new Vector2(0.6156006f,0.5931274f),new Vector2(0.6088226f,0.5754898f),new Vector2(0.6015625f,0.5585938f),new Vector2(0.5946442f,0.5419174f),new Vector2(0.5888916f,0.5249390f),new Vector2(0.5851288f,0.5071365f),new Vector2(0.5841797f,0.4879883f),new Vector2(0.5868683f,0.4669724f),new Vector2(0.5940186f,0.4435669f),new Vector2(0.6064545f,0.4172501f)}},
            {(8,6,7),new[]{new Vector2(0.6462870f,0.3677261f),new Vector2(0.6648275f,0.3482544f),new Vector2(0.6806091f,0.3290939f),new Vector2(0.6936198f,0.3102539f),new Vector2(0.7038472f,0.2917435f),new Vector2(0.7112793f,0.2735718f),new Vector2(0.7159037f,0.2557480f),new Vector2(0.7177083f,0.2382813f),new Vector2(0.7166809f,0.2211807f),new Vector2(0.7128092f,0.2044556f),new Vector2(0.7060811f,0.1881149f),new Vector2(0.6964844f,0.1721680f),new Vector2(0.6840068f,0.1566238f),new Vector2(0.6686361f,0.1414917f),new Vector2(0.6503601f,0.1267807f)}},
            {(8,7,0),new[]{new Vector2(0.6168315f,0.0990219f),new Vector2(0.6033366f,0.0867065f),new Vector2(0.5887919f,0.0755447f),new Vector2(0.5733073f,0.0655273f),new Vector2(0.5569926f,0.0566452f),new Vector2(0.5399577f,0.0488892f),new Vector2(0.5223124f,0.0422501f),new Vector2(0.5041667f,0.0367188f),new Vector2(0.4856303f,0.0322861f),new Vector2(0.4668132f,0.0289429f),new Vector2(0.4478251f,0.0266800f),new Vector2(0.4287760f,0.0254883f),new Vector2(0.4097758f,0.0253586f),new Vector2(0.3909342f,0.0262817f),new Vector2(0.3723612f,0.0282486f)}},
            {(8,8,10),new[]{new Vector2(0.4421885f,0.6846741f),new Vector2(0.4436930f,0.6762207f),new Vector2(0.4460887f,0.6684265f),new Vector2(0.4492839f,0.6613281f),new Vector2(0.4531871f,0.6549622f),new Vector2(0.4577067f,0.6493652f),new Vector2(0.4627513f,0.6445740f),new Vector2(0.4682292f,0.6406250f),new Vector2(0.4740489f,0.6375549f),new Vector2(0.4801188f,0.6354004f),new Vector2(0.4863475f,0.6341980f),new Vector2(0.4926432f,0.6339844f),new Vector2(0.4989146f,0.6347961f),new Vector2(0.5050700f,0.6366699f),new Vector2(0.5110179f,0.6396423f)}},
            {(8,10,11),new[]{new Vector2(0.5252686f,0.6471466f),new Vector2(0.5323568f,0.6524658f),new Vector2(0.5379801f,0.6594330f),new Vector2(0.5421875f,0.6677734f),new Vector2(0.5450277f,0.6772125f),new Vector2(0.5465495f,0.6874756f),new Vector2(0.5468018f,0.6982880f),new Vector2(0.5458333f,0.7093750f),new Vector2(0.5436930f,0.7204620f),new Vector2(0.5404297f,0.7312744f),new Vector2(0.5360921f,0.7415375f),new Vector2(0.5307292f,0.7509766f),new Vector2(0.5243896f,0.7593170f),new Vector2(0.5171224f,0.7662842f),new Vector2(0.5089762f,0.7716034f)}},
            {(8,11,8),new[]{new Vector2(0.4915629f,0.7799240f),new Vector2(0.4834798f,0.7830444f),new Vector2(0.4758118f,0.7844620f),new Vector2(0.4686198f,0.7842773f),new Vector2(0.4619649f,0.7825912f),new Vector2(0.4559082f,0.7795044f),new Vector2(0.4505107f,0.7751175f),new Vector2(0.4458333f,0.7695313f),new Vector2(0.4419373f,0.7628464f),new Vector2(0.4388835f,0.7551636f),new Vector2(0.4367330f,0.7465836f),new Vector2(0.4355469f,0.7372070f),new Vector2(0.4353861f,0.7271347f),new Vector2(0.4363118f,0.7164673f),new Vector2(0.4383850f,0.7053055f)}},
            {(8,9,12),new[]{new Vector2(0.7847890f,0.3045959f),new Vector2(0.7857340f,0.2806152f),new Vector2(0.7898895f,0.2589050f),new Vector2(0.7968099f,0.2390625f),new Vector2(0.8060496f,0.2206848f),new Vector2(0.8171631f,0.2033691f),new Vector2(0.8297048f,0.1867126f),new Vector2(0.8432292f,0.1703125f),new Vector2(0.8572906f,0.1537659f),new Vector2(0.8714437f,0.1366699f),new Vector2(0.8852427f,0.1186218f),new Vector2(0.8982422f,0.0992187f),new Vector2(0.9099965f,0.0780579f),new Vector2(0.9200602f,0.0547363f),new Vector2(0.9279877f,0.0288513f)}},
            {(8,12,13),new[]{new Vector2(0.9405528f,0.0303757f),new Vector2(0.9465576f,0.0604858f),new Vector2(0.9513051f,0.0902115f),new Vector2(0.9547526f,0.1194336f),new Vector2(0.9568573f,0.1480331f),new Vector2(0.9575765f,0.1758911f),new Vector2(0.9568675f,0.2028885f),new Vector2(0.9546875f,0.2289063f),new Vector2(0.9509939f,0.2538254f),new Vector2(0.9457438f,0.2775269f),new Vector2(0.9388947f,0.2998917f),new Vector2(0.9304036f,0.3208008f),new Vector2(0.9202281f,0.3401352f),new Vector2(0.9083252f,0.3577759f),new Vector2(0.8946523f,0.3736038f)}},
            {(10,0,1),new[]{new Vector2(0.1012847f,0.9837357f),new Vector2(0.1076913f,0.9677368f),new Vector2(0.1139968f,0.9519760f),new Vector2(0.1201509f,0.9364258f),new Vector2(0.1261028f,0.9210587f),new Vector2(0.1318023f,0.9058472f),new Vector2(0.1371986f,0.8907639f),new Vector2(0.1422414f,0.8757812f),new Vector2(0.1468801f,0.8608719f),new Vector2(0.1510641f,0.8460083f),new Vector2(0.1547431f,0.8311630f),new Vector2(0.1578664f,0.8163086f),new Vector2(0.1603836f,0.8014175f),new Vector2(0.1622441f,0.7864624f),new Vector2(0.1633974f,0.7714157f)}},
            {(10,1,2),new[]{new Vector2(0.1560416f,0.7369598f),new Vector2(0.1474441f,0.7188232f),new Vector2(0.1381647f,0.7016754f),new Vector2(0.1283675f,0.6853516f),new Vector2(0.1182167f,0.6696869f),new Vector2(0.1078765f,0.6545166f),new Vector2(0.0975110f,0.6396759f),new Vector2(0.0872845f,0.6250000f),new Vector2(0.0773610f,0.6103241f),new Vector2(0.0679048f,0.5954834f),new Vector2(0.0590799f,0.5803131f),new Vector2(0.0510506f,0.5646484f),new Vector2(0.0439811f,0.5483246f),new Vector2(0.0380354f,0.5311768f),new Vector2(0.0333778f,0.5130402f)}},
            {(10,2,3),new[]{new Vector2(0.0249181f,0.4794083f),new Vector2(0.0204657f,0.4645630f),new Vector2(0.0168089f,0.4492966f),new Vector2(0.0139413f,0.4336914f),new Vector2(0.0118566f,0.4178299f),new Vector2(0.0105486f,0.4017944f),new Vector2(0.0100108f,0.3856674f),new Vector2(0.0102371f,0.3695312f),new Vector2(0.0112210f,0.3534683f),new Vector2(0.0129563f,0.3375610f),new Vector2(0.0154366f,0.3218918f),new Vector2(0.0186557f,0.3065430f),new Vector2(0.0226072f,0.2915970f),new Vector2(0.0272848f,0.2771362f),new Vector2(0.0326822f,0.2632431f)}},
            {(10,3,4),new[]{new Vector2(0.0461247f,0.2259827f),new Vector2(0.0536015f,0.2031738f),new Vector2(0.0612677f,0.1816101f),new Vector2(0.0691676f,0.1613281f),new Vector2(0.0773452f,0.1423645f),new Vector2(0.0858449f,0.1247559f),new Vector2(0.0947108f,0.1085388f),new Vector2(0.1039871f,0.0937500f),new Vector2(0.1137180f,0.0804260f),new Vector2(0.1239477f,0.0686035f),new Vector2(0.1347204f,0.0583191f),new Vector2(0.1460803f,0.0496094f),new Vector2(0.1580716f,0.0425110f),new Vector2(0.1707385f,0.0370605f),new Vector2(0.1841252f,0.0332947f)}},
            {(10,4,5),new[]{new Vector2(0.2120561f,0.0261200f),new Vector2(0.2258806f,0.0224365f),new Vector2(0.2396924f,0.0201813f),new Vector2(0.2534348f,0.0193359f),new Vector2(0.2670509f,0.0198822f),new Vector2(0.2804839f,0.0218018f),new Vector2(0.2936770f,0.0250763f),new Vector2(0.3065733f,0.0296875f),new Vector2(0.3191160f,0.0356171f),new Vector2(0.3312483f,0.0428467f),new Vector2(0.3429134f,0.0513580f),new Vector2(0.3540544f,0.0611328f),new Vector2(0.3646146f,0.0721527f),new Vector2(0.3745370f,0.0843994f),new Vector2(0.3837649f,0.0978546f)}},
            {(10,8,9),new[]{new Vector2(0.4299232f,0.6923828f),new Vector2(0.4135911f,0.6951172f),new Vector2(0.3991783f,0.7016602f),new Vector2(0.3865841f,0.7117187f),new Vector2(0.3757072f,0.7250000f),new Vector2(0.3664467f,0.7412109f),new Vector2(0.3587015f,0.7600586f),new Vector2(0.3523707f,0.7812500f),new Vector2(0.3473532f,0.8044922f),new Vector2(0.3435480f,0.8294922f),new Vector2(0.3408540f,0.8559570f),new Vector2(0.3391703f,0.8835937f),new Vector2(0.3383957f,0.9121094f),new Vector2(0.3384294f,0.9412109f),new Vector2(0.3391703f,0.9706055f)}},
            {(10,9,0),new[]{new Vector2(0.3245934f,0.9875717f),new Vector2(0.3090989f,0.9761597f),new Vector2(0.2939579f,0.9659012f),new Vector2(0.2790948f,0.9569336f),new Vector2(0.2644338f,0.9493942f),new Vector2(0.2498990f,0.9434204f),new Vector2(0.2354147f,0.9391495f),new Vector2(0.2209052f,0.9367188f),new Vector2(0.2062946f,0.9362656f),new Vector2(0.1915073f,0.9379272f),new Vector2(0.1764674f,0.9418411f),new Vector2(0.1610991f,0.9481445f),new Vector2(0.1453268f,0.9569748f),new Vector2(0.1290746f,0.9684692f),new Vector2(0.1122668f,0.9827652f)}},
            {(10,10,11),new[]{new Vector2(0.6634521f,0.2352783f),new Vector2(0.6721107f,0.2215820f),new Vector2(0.6811229f,0.2089111f),new Vector2(0.6904634f,0.1972656f),new Vector2(0.7001069f,0.1866455f),new Vector2(0.7100283f,0.1770508f),new Vector2(0.7202022f,0.1684814f),new Vector2(0.7306034f,0.1609375f),new Vector2(0.7412067f,0.1544189f),new Vector2(0.7519868f,0.1489258f),new Vector2(0.7629184f,0.1444580f),new Vector2(0.7739763f,0.1410156f),new Vector2(0.7851352f,0.1385986f),new Vector2(0.7963699f,0.1372070f),new Vector2(0.8076551f,0.1368408f)}},
            {(10,11,12),new[]{new Vector2(0.8343053f,0.1371262f),new Vector2(0.8495504f,0.1383179f),new Vector2(0.8646061f,0.1410294f),new Vector2(0.8793777f,0.1452148f),new Vector2(0.8937704f,0.1508286f),new Vector2(0.9076896f,0.1578247f),new Vector2(0.9210405f,0.1661575f),new Vector2(0.9337284f,0.1757813f),new Vector2(0.9456587f,0.1866501f),new Vector2(0.9567366f,0.1987183f),new Vector2(0.9668674f,0.2119400f),new Vector2(0.9759564f,0.2262695f),new Vector2(0.9839088f,0.2416611f),new Vector2(0.9906301f,0.2580688f),new Vector2(0.9960253f,0.2754471f)}},
            {(10,12,13),new[]{new Vector2(1.0028792f,0.3135208f),new Vector2(1.0050512f,0.3329712f),new Vector2(1.0065160f,0.3520737f),new Vector2(1.0072737f,0.3708008f),new Vector2(1.0073242f,0.3891251f),new Vector2(1.0066676f,0.4070190f),new Vector2(1.0053037f,0.4244553f),new Vector2(1.0032328f,0.4414063f),new Vector2(1.0004546f,0.4578445f),new Vector2(0.9969693f,0.4737427f),new Vector2(0.9927768f,0.4890732f),new Vector2(0.9878772f,0.5038086f),new Vector2(0.9822703f,0.5179214f),new Vector2(0.9759564f,0.5313843f),new Vector2(0.9689352f,0.5441696f)}},
            {(10,5,7),new[]{new Vector2(0.4094828f,0.1500000f),new Vector2(0.4181034f,0.2062500f),new Vector2(0.4137931f,0.2625000f),new Vector2(0.4267241f,0.3000000f),new Vector2(0.4655172f,0.3625000f)}},
            {(10,7,6),new[]{new Vector2(0.5387931f,0.4437500f),new Vector2(0.5258621f,0.4625000f),new Vector2(0.4913793f,0.4687500f),new Vector2(0.4784483f,0.4875000f),new Vector2(0.5000000f,0.5125000f)}},
            {(10,6,8),new[]{new Vector2(0.5000000f,0.5687500f),new Vector2(0.4956897f,0.6312500f),new Vector2(0.4827586f,0.6687500f)}},
            {(10,13,14),new[]{new Vector2(0.9094828f,0.6000000f),new Vector2(0.8275862f,0.6125000f),new Vector2(0.7500000f,0.6062500f),new Vector2(0.7068966f,0.5875000f)}},
            {(10,14,10),new[]{new Vector2(0.6465517f,0.5750000f),new Vector2(0.6163793f,0.5312500f),new Vector2(0.5905172f,0.4500000f),new Vector2(0.5948276f,0.3625000f),new Vector2(0.6163793f,0.2937500f)}}
        };
        private static Vector2[] AtlasBuildEdgeSamples(int g,int a,int b)
        {
            bool reverseBend=false;
            if(!atlasBends.TryGetValue((g,a,b),out var bends))reverseBend=atlasBends.TryGetValue((g,b,a),out bends);
            if(bends!=null)
            {
                var points=new System.Collections.Generic.List<Vector2>{AtlasNormalized(g,a)};
                if(reverseBend)points.AddRange(bends.Reverse());else points.AddRange(bends);
                points.Add(AtlasNormalized(g,b));
                return points.ToArray();
            }
            foreach(var path in AtlasSmoothPaths[g])
                for(int i=0;i+1<path.Length;i++)
                {
                    bool reverse=path[i]==b&&path[i+1]==a;
                    if(!reverse&&!(path[i]==a&&path[i+1]==b))continue;
                    Vector2 p0=AtlasNormalized(g,path[Math.Max(0,i-1)]),p1=AtlasNormalized(g,path[i]),
                        p2=AtlasNormalized(g,path[i+1]),p3=AtlasNormalized(g,path[Math.Min(path.Length-1,i+2)]);
                    var result=new Vector2[13];
                    for(int j=0;j<=12;j++)
                    {
                        float t=j/12f,t2=t*t,t3=t2*t;
                        // Conservative Hermite tension avoids the large overshoots of a free spline.
                        result[reverse?12-j:j]=(2*t3-3*t2+1)*p1+(t3-2*t2+t)*.34f*(p2-p0)+(-2*t3+3*t2)*p2+(t3-t2)*.34f*(p3-p1);
                    }
                    return result;
                }
            return new[]{AtlasNormalized(g,a),AtlasNormalized(g,b)};
        }
        private static bool EchoInside(Vector2[] poly,float x,float y)
        {
            bool inside=false;
            for(int i=0,j=poly.Length-1;i<poly.Length;j=i++)
            {
                var a=poly[i];var b=poly[j];
                if((a.y>y)!=(b.y>y)&&x<(b.x-a.x)*(y-a.y)/(b.y-a.y)+a.x)inside=!inside;
            }
            return inside;
        }
        private static Texture2D AtlasSilhouette(int g)
        {
            if(silhouettes.TryGetValue(g,out var cached))return cached;
            // Contours use the actual node positions, not an independent icon.
            var polygons=AtlasContours[g].Select(path=>{
                var pts=new System.Collections.Generic.List<Vector2>();
                for(int i=0;i<path.Length;i++)pts.AddRange(AtlasEdgeSamples(g,path[i],path[(i+1)%path.Length]));
                return pts.ToArray();
            }).ToArray();
            const int n=256;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float xx=(x+.5f)/n,yy=1-(y+.5f)/n;
                bool inside=polygons.Any(poly=>EchoInside(poly,xx,yy));
                if(g==8&&polygons.Length>2&&EchoInside(polygons[2],xx,yy))inside=false;
                pixels[y*n+x]=new Color32(255,255,255,(byte)(inside?160:0));
            }
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);
            tex.name="AE_ConstellationEcho_"+g;tex.SetPixels32(pixels);tex.Apply(false,true);tex.filterMode=FilterMode.Bilinear;
            silhouettes[g]=tex;return tex;
        }
        private static Texture2D AtlasSky()
        {
            if(skyTexture!=null)return skyTexture;
            const int w=512,h=352;
            var px=new Color32[w*h];
            for(int i=0;i<px.Length;i++)px[i]=new Color32(10,15,25,255);
            var rnd=new System.Random(7103);
            for(int i=0;i<380;i++)
            {
                int x=rnd.Next(1,w-1),y=rnd.Next(1,h-1);
                int v=rnd.Next(24,87);
                px[y*w+x]=new Color32((byte)(v*.72f),(byte)(v*.85f),(byte)v,255);
            }
            skyTexture=new Texture2D(w,h,TextureFormat.RGBA32,false);
            skyTexture.SetPixels32(px);skyTexture.Apply(false,true);skyTexture.filterMode=FilterMode.Bilinear;return skyTexture;
        }
        private void AtlasDrawGraph(Rect local,Gene_AdaptiveCore c)
        {
            float scale=AtlasScale(local);
            if(Event.current.type!=EventType.Repaint)return;
            for(int g=0;g<14;g++)
            {
                Vector2 center=AtlasScreen(local,AtlasCenter(g));
                Vector2 size=AtlasSize(g);
                if(!AtlasOnscreen(local,center,Mathf.Max(90,Mathf.Max(size.x,size.y)*scale*.65f)))continue;
                var list=ConstellationCatalog.Group(g);
                bool focus=atlasGroup==g,overview=atlasGroup==-1;
                float opacity=overview||focus?1f:.24f;
                if(focus)
                {
                    float elapsed=Time.realtimeSinceStartup-silhouetteStart;
                    float fade=Mathf.Clamp01(elapsed/.22f)*Mathf.Clamp01((2.8f-elapsed)/1.5f);
                    if(fade>0)
                        AtlasTex(AtlasSilhouette(g),new Rect(center.x-size.x*scale*.5f,center.y-size.y*scale*.5f,size.x*scale,size.y*scale),new Color(.68f,.76f,.86f,fade*.42f));
                }
                var edges=new System.Collections.Generic.HashSet<long>();
                void Edge(ConstellationNodeDef a,ConstellationNodeDef b)
                {
                    if(a==null||b==null||a==b||a.group!=b.group)return;
                    int lo=Math.Min(a.order,b.order),hi=Math.Max(a.order,b.order);
                    if(!edges.Add(((long)lo<<32)|(uint)hi))return;
                    bool on=c.OwnsNode(a)&&c.OwnsNode(b);
                    var samples=AtlasEdgeSamples(g,a.order,b.order);
                    for(int j=1;j<samples.Length;j++)
                    {
                        Vector2 p=AtlasScreen(local,AtlasCenter(g)+Vector2.Scale(samples[j-1]-new Vector2(.5f,.5f),size));
                        Vector2 q=AtlasScreen(local,AtlasCenter(g)+Vector2.Scale(samples[j]-new Vector2(.5f,.5f),size));
                        if(focus)
                        {
                            float elapsed=Time.realtimeSinceStartup-silhouetteStart;
                            float fade=Mathf.Clamp01(elapsed/.22f)*Mathf.Clamp01((2.8f-elapsed)/1.5f);
                            if(fade>0)Widgets.DrawLine(p,q,new Color(.68f,.76f,.86f,fade*.13f),Mathf.Clamp(scale*4,2,12));
                        }
                        if(on)Widgets.DrawLine(p,q,new Color(.39f,.64f,.94f,.22f*opacity),focus?4f:2.3f);
                        Widgets.DrawLine(p,q,on?new Color(.79f,.91f,1f,opacity):new Color(.59f,.68f,.80f,.90f*opacity),on?1.7f:.95f);
                    }
                }
                foreach(var n in list)
                {
                    foreach(int link in n.guideLinks)Edge(n,list.FirstOrDefault(q=>q.order==link));
                    // Mechanical requirements remain unchanged; only authored guide edges shape the atlas.
                }
                foreach(var n in list)
                {
                    Vector2 p=AtlasScreen(local,AtlasNode(g,n));
                    if(!AtlasOnscreen(local,p,20))continue;
                    bool owned=c.OwnsNode(n),available=!owned&&c.NodeBlockReason(n)=="";
                    bool endpoint=n.visualRole=="최종";
                    float dot=focus?(endpoint?4.0f:2.9f):(endpoint?2.4f:1.8f);
                    if(owned)
                    {
                        float rad=focus?(endpoint?10:7):4.3f;
                        float flash=flashGroup==g&&flashNode==n.order?Mathf.Clamp01(1-(Time.realtimeSinceStartup-flashTime)/.65f):0;
                        AtlasTex(atlasGlow,AtlasRect(p,rad*1.9f+flash*10),new Color(.57f,.78f,1f,.85f*opacity));
                        AtlasTex(atlasStar,AtlasRect(p,rad+flash*3),new Color(.90f,.97f,1f,opacity));
                    }
                    else AtlasTex(atlasDisc,AtlasRect(p,dot),available?new Color(.85f,.90f,.97f,opacity):new Color(.67f,.75f,.85f,.88f*opacity));
                    if(focus&&atlasSelected==n.order)AtlasTex(atlasRing,AtlasRect(p,10),new Color(.96f,.77f,.60f));
                }
                var skill=AtlasSkill(g);
                string level=skill!=null?"Lv."+skill.levelInt:nodesOwned(list,c);
                float labelY=center.y+size.y*.5f*scale+6;
                GrowthTheme.Label(new Rect(center.x-70,labelY,140,18),AtlasNames[g]+"  "+level,new Color(.84f,.88f,.92f,opacity),TextAnchor.MiddleCenter,GameFont.Tiny);
                if(skill!=null)
                {
                    float bar=Mathf.Clamp(92*scale,24,110);
                    GrowthTheme.Bar(new Rect(center.x-bar/2,labelY+19,bar,2.5f),AtlasXP(skill),new Color(.65f,.80f,.92f,opacity));
                }
            }
            AtlasDrawKarma(local);
        }
        private static string nodesOwned(System.Collections.Generic.List<ConstellationNodeDef> list,Gene_AdaptiveCore c)=>list.Count(c.OwnsNode)+"/"+list.Count;
        private void AtlasClick(Rect local,Gene_AdaptiveCore c,Vector2 mouse)
        {
            if(cameraMoving)return;
            float scale=AtlasScale(local);
            if(atlasGroup>=0)
            {
                var nearest=ConstellationCatalog.Group(atlasGroup).OrderBy(n=>(mouse-AtlasScreen(local,AtlasNode(atlasGroup,n))).sqrMagnitude).FirstOrDefault();
                if(nearest!=null&&Vector2.Distance(mouse,AtlasScreen(local,AtlasNode(atlasGroup,nearest)))<=16)
                {atlasSelected=nearest.order;atlasDetailScroll=Vector2.zero;return;}
            }
            if(atlasGroup==-2)
            {
                Vector2 world=(mouse-local.center)/scale-atlasPan;
                if(Mathf.Abs(world.x)<170&&Mathf.Abs(world.y)<120){atlasKarmaBranch=world.x<-35?1:world.x>35?2:0;return;}
            }
            if(Vector2.Distance(mouse,AtlasScreen(local,Vector2.zero))<=Mathf.Max(21,125*scale))
            {atlasKarmaBranch=0;AtlasFocus(local,-2);return;}
            int g=Enumerable.Range(0,14).OrderBy(i=>(mouse-AtlasScreen(local,AtlasCenter(i))).sqrMagnitude).First();
            Vector2 p=AtlasScreen(local,AtlasCenter(g));
            Vector2 size=AtlasSize(g)*scale;
            if(new Rect(p.x-size.x*.5f-8,p.y-size.y*.5f-8,size.x+16,size.y+40).Contains(mouse))AtlasFocus(local,g);
        }
        private void AtlasInput(Rect local,Gene_AdaptiveCore c)
        {
            var e=Event.current;var m=e.mousePosition;
            if(e.type==EventType.ScrollWheel&&local.Contains(m))
            {AtlasZoomAt(local,m,Mathf.Pow(1.15f,-e.delta.y));e.Use();return;}
            if(e.type==EventType.MouseDown&&e.button==0&&local.Contains(m))
            {atlasDragging=true;atlasMoved=false;atlasMouseDown=m;e.Use();return;}
            if(e.type==EventType.MouseDrag&&atlasDragging)
            {
                if((m-atlasMouseDown).sqrMagnitude>16)atlasMoved=true;
                if(atlasMoved){cameraMoving=false;atlasPan+=e.delta/AtlasScale(local);}
                e.Use();return;
            }
            if(e.type==EventType.MouseUp&&e.button==0&&atlasDragging)
            {
                atlasDragging=false;
                if(!atlasMoved&&local.Contains(m))AtlasClick(local,c,m);
                e.Use();
            }
        }
        private void AtlasDetail(Rect rect,Gene_AdaptiveCore c)
        {
            GrowthTheme.PanelBox(rect);
            Rect outer=rect.ContractedBy(7);
            var nodes=atlasGroup>=0?ConstellationCatalog.Group(atlasGroup):null;
            var selected=nodes?.FirstOrDefault(n=>n.order==atlasSelected);
            float height=atlasGroup==-2?300:atlasGroup<0?220:selected==null?175:410;
            if(Prefs.DevMode&&atlasGroup>=0&&atlasGroup<12)height+=37;
            var view=new Rect(0,0,Mathf.Max(40,outer.width-16),Mathf.Max(height,outer.height));
            Widgets.BeginScrollView(outer,ref atlasDetailScroll,view);
            float w=view.width,y=0;
            void Label(string t,Color color,float h=25,GameFont font=GameFont.Small)
            {GrowthTheme.Label(new Rect(0,y,w,h),t,color,TextAnchor.MiddleLeft,font);y+=h+3;}
            if(atlasGroup==-1)
            {
                Label("전체 별자리",GrowthTheme.Teal,28,GameFont.Medium);
                Label("훈련 레벨 "+c.TotalTrainedSkillLevels+"/360",Color.white);
                Label("투자 "+c.InvestedPoints+" / "+Enumerable.Range(0,14).Sum(i=>ConstellationCatalog.Group(i).Count),GrowthTheme.Muted);
                Label("기술 레벨 합계 5당 1P",GrowthTheme.Muted);
                Label("기술 성장 최대 72P · 추가 수급 기획 중",GrowthTheme.Muted,42);
                Label("별자리를 클릭하여 같은 성도에서 확대",GrowthTheme.Muted,42);
            }
            else if(atlasGroup==-2)
            {
                Label("카르마 · 기획 중",GrowthTheme.Teal,28,GameFont.Medium);
                if(GrowthTheme.Button(new Rect(0,y,w*.49f,28),"선업",atlasKarmaBranch==1))atlasKarmaBranch=1;
                if(GrowthTheme.Button(new Rect(w*.51f,y,w*.49f,28),"악업",atlasKarmaBranch==2))atlasKarmaBranch=2;
                y+=34;
                Label(atlasKarmaBranch==1?"선업 · 안정, 화합, 정착지 협력":atlasKarmaBranch==2?"악업 · 빠른 성장과 강함, 사회관계 불이익":"선업과 악업의 양분 구조",atlasKarmaBranch==2?AtlasRed:AtlasGold,60);
                Label("받침대 위에서 시작 · 중앙 상단은 중립 최종, 좌우 저울은 선업·악업 최종",GrowthTheme.Muted,64);
                Label("18점은 도안 미리보기 · 실제 노드 수 및 효과 미정",GrowthTheme.Muted,46);
            }
            else
            {
                Label(AtlasNames[atlasGroup]+" 별자리",GrowthTheme.Teal,27,GameFont.Medium);
                var skill=AtlasSkill(atlasGroup);
                if(skill!=null)
                {
                    Label($"훈련 Lv. {skill.levelInt}/30 · "+(skill.levelInt>=30?"최대":$"{TranscendentSkills.Progress(skill):F1}/{skill.XpRequiredForLevelUp:F0} XP"),Color.white,28);
                    GrowthTheme.Bar(new Rect(0,y,w,5),AtlasXP(skill),GrowthTheme.Blue);y+=10;
                    if(Prefs.DevMode&&TranscendentSkills.Profile(skill)!=null)
                    {
                        float bw=(w-4)/3;
                        if(GrowthTheme.Button(new Rect(0,y,bw,26),"-1",false,skill.levelInt>0))skill.Level=skill.levelInt-1;
                        if(GrowthTheme.Button(new Rect(bw+2,y,bw,26),"+1",false,skill.levelInt<30))skill.Level=skill.levelInt+1;
                        if(GrowthTheme.Button(new Rect(2*(bw+2),y,bw,26),"XP+100",false,skill.levelInt>=20&&skill.levelInt<30))skill.Learn(10000f,true,true);
                        y+=32;
                    }
                }
                Label($"투자 {nodes.Count(c.OwnsNode)}/{nodes.Count}",GrowthTheme.Muted,22);
                if(selected==null)Label("별을 클릭하여 능력 및 요구 조건 확인. 연결된 두 별을 모두 투자하면 선이 밝아집니다.",GrowthTheme.Muted,60);
                else
                {
                    Label(selected.LabelCap+" · "+selected.cost+"P",GrowthTheme.Teal,26);
                    if(!string.IsNullOrEmpty(selected.visualRole)||!string.IsNullOrEmpty(selected.visualBranch))Label((selected.visualRole??"")+" "+(selected.visualBranch??"")+" · 배치 기획",AtlasGold,25);
                    string req=string.Join(" / ",selected.requirements.Select(a=>a.skill.LabelCap+" "+a.level).Concat(selected.prerequisites.Select(a=>a.LabelCap.ToString())));
                    Label(req==""?"요구 조건 미정":req,GrowthTheme.Muted,35);
                    string desc=selected.description;
                    if(c.OwnsNode(selected)&&(selected.defName=="AE_Star_Melee_BloodMist"||selected.defName=="AE_Star_Melee_Desperate"))desc+="\n"+c.StarCombatStatus;
                    Label(desc,Color.white,84);
                    string reason=c.NodeBlockReason(selected);
                    if(GrowthTheme.Button(new Rect(0,y,w,29),reason==""?"1P 투자":reason,false,reason=="")&&c.InvestNode(selected)){flashGroup=atlasGroup;flashNode=selected.order;flashTime=Time.realtimeSinceStartup;}
                }
            }
            Widgets.EndScrollView();
        }
        private void DrawStarAtlas(Rect r,Gene_AdaptiveCore c)
        {
            AtlasTextures();
            GrowthTheme.Label(new Rect(r.x,r.y,r.width-150,30),"기술 · 별자리",GrowthTheme.Teal,TextAnchor.MiddleLeft,GameFont.Medium);
            GrowthTheme.Label(new Rect(r.xMax-150,r.y,150,30),$"가용 {c.AvailableConstellationPoints}P / {c.TotalConstellationPoints}P",AtlasGold,TextAnchor.MiddleRight);
            var toolbar=new Rect(r.x,r.y+34,r.width,29);
            float bw=Mathf.Min(88,(toolbar.width-12)/5);
            bool home=GrowthTheme.Button(new Rect(toolbar.x,toolbar.y,bw,29),"전체 보기");
            bool minus=GrowthTheme.Button(new Rect(toolbar.x+bw+3,toolbar.y,33,29),"−");
            bool plus=GrowthTheme.Button(new Rect(toolbar.x+bw+39,toolbar.y,33,29),"+");
            if(Prefs.DevMode&&GrowthTheme.Button(new Rect(toolbar.xMax-96,toolbar.y,96,29),"DEV 초기화"))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("별자리 투자 전체를 초기화할까요?",c.ResetConstellations));
            var body=new Rect(r.x,r.y+69,r.width,Mathf.Max(60,r.height-91));
            if(home)AtlasHome();
            bool hasDetail=atlasGroup!=-1;
            bool wide=body.width>=720;
            float dw=wide?Mathf.Clamp(body.width*.28f,190,285):body.width;
            float dh=wide?body.height:Mathf.Clamp(body.height*.29f,80,135);
            Rect graph=!hasDetail?body:wide?new Rect(body.x,body.y,body.width-dw-6,body.height):new Rect(body.x,body.y,body.width,Mathf.Max(35,body.height-dh-6));
            Rect detail=wide?new Rect(graph.xMax+6,body.y,dw,body.height):new Rect(body.x,graph.yMax+6,dw,dh);
            var local=new Rect(0,0,graph.width,graph.height);
            if(atlasNeedsFocus)
            {
                Vector2 bounds=atlasGroup==-2?new Vector2(390f,285f):AtlasSize(atlasGroup)+new Vector2(68f,76f);
                float target=Mathf.Min(local.width/bounds.x,local.height/bounds.y)/AtlasFit(local);
                AtlasAnimate(atlasGroup<0?Vector2.zero:-AtlasCenter(atlasGroup),Mathf.Clamp(target,1f,14f));
                atlasNeedsFocus=false;
            }
            AtlasCamera();
            if(minus)AtlasZoomAt(local,local.center,1/1.25f);
            if(plus)AtlasZoomAt(local,local.center,1.25f);
            GUI.DrawTexture(graph,AtlasSky(),ScaleMode.StretchToFill);
            GUI.BeginGroup(graph);
            try{AtlasInput(local,c);AtlasDrawGraph(local,c);}
            finally{GUI.EndGroup();}
            if(hasDetail)AtlasDetail(detail,c);
            GrowthTheme.Label(new Rect(r.x,r.yMax-19,r.width,19),"휠: 확대/축소  ·  드래그: 이동  ·  클릭: 집중/선택",GrowthTheme.Muted,TextAnchor.MiddleCenter,GameFont.Tiny);
        }
    }
}
