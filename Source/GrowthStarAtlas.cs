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
            new Vector2(180,162),
            new Vector2(200,162),
            new Vector2(170,151),
            new Vector2(189,178),
            new Vector2(200,120),
            new Vector2(185,153),
            new Vector2(150,150),
            new Vector2(213,140),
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
            new[]{new[]{0,1,2,3,4,7,6,5},new[]{6,8,9,10,11,12,13,14,7}},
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
            new[]{new[]{0,1,2,3,4},new[]{4,7,6,5,0}},
            new[]{new[]{4,3,2,1,0,13,12,11,10}},
            new int[0][],
            new int[0][],
            new int[0][],
            new[]{new[]{7,0,1,2,3,5,4,6,7,0},new[]{11,8,10,11,8}},
            new int[0][],
            new[]{new[]{0,1,2,3,4,5},new[]{10,11,12,13}},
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
            {(10,5,7),new[]{new Vector2(0.4319249f,0.3142857f),new Vector2(0.4741784f,0.3571429f)}},
            {(10,7,6),new[]{new Vector2(0.4929577f,0.4285714f),new Vector2(0.4507042f,0.4428571f),new Vector2(0.4460094f,0.4714286f),new Vector2(0.4694836f,0.4928571f)}},
            {(10,6,8),new[]{new Vector2(0.4600939f,0.5357143f),new Vector2(0.4507042f,0.5928571f),new Vector2(0.4319249f,0.6357143f)}},
            {(10,8,9),new[]{new Vector2(0.3474178f,0.6285714f),new Vector2(0.3286385f,0.7928571f)}},
            {(10,13,14),new[]{new Vector2(0.8732394f,0.5428571f),new Vector2(0.7370892f,0.5428571f),new Vector2(0.6854460f,0.5142857f),new Vector2(0.6291080f,0.5785714f)}},
            {(10,14,10),new[]{new Vector2(0.5962441f,0.5000000f),new Vector2(0.5727700f,0.4285714f),new Vector2(0.5680751f,0.3285714f),new Vector2(0.5915493f,0.2285714f)}},
            {(8,9,12),new[]{new Vector2(0.8378378f,0.1699346f),new Vector2(0.8864865f,0.0915033f),new Vector2(0.9621622f,0.0457516f)}},
            {(8,12,13),new[]{new Vector2(1.0162162f,0.1045752f),new Vector2(1.0000000f,0.2091503f)}}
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
