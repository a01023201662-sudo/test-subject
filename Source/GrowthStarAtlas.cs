using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed partial class Dialog_ExperimentGrowth
    {
        private static readonly string[] AtlasNames={"사격","격투","건설","채굴","요리","재배","조련","제작","예술","의료","사교","지능","복합기예","보법"};
        private static readonly string[] AtlasSkills={"Shooting","Melee","Construction","Mining","Cooking","Plants","Animals","Crafting","Artistic","Medicine","Social","Intellectual"};
        private static readonly int[] AtlasOrder={1,0,13,2,3,7,8,11,9,10,4,5,6,12};
        private static readonly Color AtlasGold=new Color(.91f,.75f,.40f);
        private static readonly Color AtlasRed=new Color(.85f,.34f,.39f);
        private static readonly Color AtlasLine=new Color(.24f,.34f,.43f);
        private static Texture2D atlasDisc,atlasRing;
        private int atlasGroup=-1; // -1 all, -2 karma
        private int atlasSelected=-1;
        private Vector2 atlasPan,atlasMouseDown,atlasDetailScroll;
        private float atlasZoom=1f;
        private bool atlasDragging,atlasMoved;
        private int atlasKarmaBranch;
        private static void AtlasTextures()
        {
            if(atlasDisc!=null)return;
            const int n=96;
            var d=new Color32[n*n];var r=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float dx=(x+.5f-n*.5f)/(n*.5f),dy=(y+.5f-n*.5f)/(n*.5f),v=Mathf.Sqrt(dx*dx+dy*dy);
                byte a=(byte)Mathf.RoundToInt(Mathf.Clamp01((.98f-v)*n/2f)*255f);
                byte b=(byte)Mathf.RoundToInt(Mathf.Clamp01((v-.87f)*n/2f)*a);
                d[y*n+x]=new Color32(255,255,255,a);r[y*n+x]=new Color32(255,255,255,b);
            }
            atlasDisc=new Texture2D(n,n,TextureFormat.RGBA32,false);atlasDisc.name="AE_AtlasDisc";atlasDisc.SetPixels32(d);atlasDisc.Apply(false,true);atlasDisc.filterMode=FilterMode.Bilinear;
            atlasRing=new Texture2D(n,n,TextureFormat.RGBA32,false);atlasRing.name="AE_AtlasRing";atlasRing.SetPixels32(r);atlasRing.Apply(false,true);atlasRing.filterMode=FilterMode.Bilinear;
        }
        private static void AtlasTex(Texture2D tex,Rect r,Color c)
        {
            var old=GUI.color;
            try{GUI.color=c;GUI.DrawTexture(r,tex);}
            finally{GUI.color=old;}
        }
        private static Rect AtlasRect(Vector2 p,float radius)=>new Rect(p.x-radius,p.y-radius,radius*2,radius*2);
        private static Vector2 AtlasCenter(int group)
        {
            int index=Array.IndexOf(AtlasOrder,group);
            float angle=-Mathf.PI/2+2*Mathf.PI*index/AtlasOrder.Length;
            return new Vector2(Mathf.Cos(angle)*570f,Mathf.Sin(angle)*425f);
        }
        private static Vector2 AtlasHub(int group)=>AtlasCenter(group)+new Vector2(0,78);
        private static Vector2 AtlasNode(int group,ConstellationNodeDef n)
            =>AtlasCenter(group)+new Vector2((n.x-.5f)*184f,(n.y-.46f)*166f-13f);
        private static float AtlasFit(Rect r)=>Mathf.Max(.025f,Mathf.Min(r.width/1400f,r.height/1130f));
        private float AtlasScale(Rect r)=>AtlasFit(r)*atlasZoom;
        private Vector2 AtlasScreen(Rect r,Vector2 world)=>r.center+atlasPan+world*AtlasScale(r);
        private void AtlasHome()
        {atlasGroup=-1;atlasSelected=-1;atlasPan=Vector2.zero;atlasZoom=1f;atlasDetailScroll=Vector2.zero;}
        private void AtlasFocus(Rect r,int group,int node=-1)
        {
            atlasGroup=group;atlasSelected=node;atlasDetailScroll=Vector2.zero;
            float target=Mathf.Min(r.width/270f,r.height/270f);
            atlasZoom=Mathf.Clamp(target/AtlasFit(r),1f,16f);
            Vector2 center=group>=0?AtlasCenter(group)+new Vector2(0,12):Vector2.zero;
            atlasPan=-center*AtlasScale(r);
        }
        private void AtlasZoomAt(Rect r,Vector2 point,float factor)
        {
            float old=atlasZoom;
            atlasZoom=Mathf.Clamp(atlasZoom*factor,.65f,16f);
            atlasPan=point-r.center-(point-r.center-atlasPan)*(atlasZoom/old);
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
        private void AtlasDrawKarma(Rect local)
        {
            Vector2 center=AtlasScreen(local,Vector2.zero);
            float radius=Mathf.Clamp(54*AtlasScale(local),17,56);
            if(!AtlasOnscreen(local,center,radius+50))return;
            AtlasTex(atlasDisc,AtlasRect(center,radius),new Color(.13f,.17f,.23f));
            AtlasArc(center,radius,-Mathf.PI/2,-Mathf.PI,AtlasGold,2.5f);
            AtlasArc(center,radius,-Mathf.PI/2,Mathf.PI,AtlasRed,2.5f);
            GrowthTheme.Label(new Rect(center.x-radius,center.y-12,radius*2,24),"카르마",Color.white,TextAnchor.MiddleCenter,GameFont.Tiny);
            if(atlasGroup==-2||AtlasScale(local)>.45f)
            {
                Vector2 left=AtlasScreen(local,new Vector2(-96,0)),right=AtlasScreen(local,new Vector2(96,0));
                float rr=Mathf.Clamp(22*AtlasScale(local),12,29);
                Widgets.DrawLine(center,left,AtlasGold,1);Widgets.DrawLine(center,right,AtlasRed,1);
                AtlasTex(atlasDisc,AtlasRect(left,rr),new Color(.3f,.25f,.12f));AtlasTex(atlasRing,AtlasRect(left,rr),AtlasGold);
                AtlasTex(atlasDisc,AtlasRect(right,rr),new Color(.27f,.12f,.16f));AtlasTex(atlasRing,AtlasRect(right,rr),AtlasRed);
                GrowthTheme.Label(AtlasRect(left,rr),"선업",AtlasGold,TextAnchor.MiddleCenter,GameFont.Tiny);
                GrowthTheme.Label(AtlasRect(right,rr),"악업",AtlasRed,TextAnchor.MiddleCenter,GameFont.Tiny);
            }
            GrowthTheme.Label(new Rect(center.x-58,center.y+radius+2,116,18),"선업 / 악업 · 예정",GrowthTheme.Muted,TextAnchor.MiddleCenter,GameFont.Tiny);
        }
        private void AtlasDrawGraph(Rect local,Gene_AdaptiveCore c)
        {
            if(Event.current.type!=EventType.Repaint)return;
            float scale=AtlasScale(local);
            Vector2 center=AtlasScreen(local,Vector2.zero);
            // Faint orbital guide; links between clusters are visual, not gates.
            for(int i=0;i<AtlasOrder.Length;i++)
            {
                var p=AtlasScreen(local,AtlasCenter(AtlasOrder[i]));
                var q=AtlasScreen(local,AtlasCenter(AtlasOrder[(i+1)%AtlasOrder.Length]));
                Widgets.DrawLine(p,q,new Color(.19f,.27f,.35f,.65f),1f);
                Widgets.DrawLine(center,p,new Color(.18f,.25f,.32f,.5f),1f);
            }
            AtlasDrawKarma(local);
            for(int g=0;g<14;g++)
            {
                Vector2 cluster=AtlasScreen(local,AtlasCenter(g));
                if(!AtlasOnscreen(local,cluster,Mathf.Max(90,125*scale)))continue;
                var nodes=ConstellationCatalog.Group(g);
                float radius=Mathf.Clamp(5.2f*scale,2f,13f);
                // Decorative preview lines for pending nodes only. They are
                // deliberately dim and never used by prerequisite validation.
                int inner=nodes.Count==20?7:nodes.Count==15?5:4;
                for(int i=1;i<nodes.Count;i++)
                {
                    var n=nodes[i];
                    if(n.implemented||n.prerequisites.Count>0)continue;
                    int branch=i<=inner?0:1+(i-inner-1)%inner;
                    if(branch<nodes.Count)Widgets.DrawLine(AtlasScreen(local,AtlasNode(g,nodes[branch])),AtlasScreen(local,AtlasNode(g,n)),new Color(.16f,.23f,.30f),1f);
                }
                foreach(var n in nodes)
                {
                    Vector2 p=AtlasScreen(local,AtlasNode(g,n));
                    foreach(var pre in n.prerequisites)
                        if(pre!=null&&pre.group==g)Widgets.DrawLine(AtlasScreen(local,AtlasNode(g,pre)),p,c.OwnsNode(pre)?GrowthTheme.Teal:AtlasLine,Mathf.Clamp(scale,1,2));
                    bool owned=c.OwnsNode(n),available=!owned&&c.NodeBlockReason(n)=="";
                    Color col=owned?GrowthTheme.Teal:available?AtlasGold:n.implemented?new Color(.47f,.55f,.64f):new Color(.24f,.30f,.38f);
                    var nr=AtlasRect(p,radius);
                    AtlasTex(atlasDisc,nr,col);
                    if(atlasGroup==g&&atlasSelected==n.order)AtlasTex(atlasRing,AtlasRect(p,radius+3),Color.white);
                    if(scale>1.3f)
                        GrowthTheme.Label(AtlasRect(p,radius+2),(n.order+1).ToString(),owned?new Color(.08f,.16f,.14f):Color.white,TextAnchor.MiddleCenter,GameFont.Tiny);
                }
                Vector2 hub=AtlasScreen(local,AtlasHub(g));
                float h=Mathf.Clamp(26*scale,12,36);
                Color accent=g==13?GrowthTheme.Blue:g==12?GrowthTheme.Purple:GrowthTheme.Teal;
                AtlasTex(atlasDisc,AtlasRect(hub,h),new Color(.12f,.19f,.25f));
                AtlasTex(atlasRing,AtlasRect(hub,h),atlasGroup==g?Color.white:AtlasLine);
                var skill=AtlasSkill(g);
                float progress=skill!=null?AtlasXP(skill):nodes.Count==0?0:nodes.Count(c.OwnsNode)/(float)nodes.Count;
                AtlasArc(hub,h+1,-Mathf.PI/2,2*Mathf.PI*progress,accent,Mathf.Clamp(h*.12f,1.5f,3));
                AtlasIcon(g,hub+new Vector2(0,-h*.23f),h*.54f,accent);
                string level=skill!=null?"Lv."+skill.levelInt:nodes.Count(c.OwnsNode)+"/"+nodes.Count;
                GrowthTheme.Label(new Rect(hub.x-h,hub.y+h*.17f,h*2,h*.79f),level,Color.white,TextAnchor.MiddleCenter,GameFont.Tiny);
                GrowthTheme.Label(new Rect(hub.x-44,hub.y+h+1,88,18),AtlasNames[g],accent,TextAnchor.MiddleCenter,GameFont.Tiny);
            }
        }
        private void AtlasClick(Rect local,Gene_AdaptiveCore c,Vector2 mouse)
        {
            float scale=AtlasScale(local);
            if(atlasGroup==-2)
            {
                if(Vector2.Distance(mouse,AtlasScreen(local,new Vector2(-96,0)))<=Mathf.Max(18,22*scale)){atlasKarmaBranch=1;return;}
                if(Vector2.Distance(mouse,AtlasScreen(local,new Vector2(96,0)))<=Mathf.Max(18,22*scale)){atlasKarmaBranch=2;return;}
            }
            if(Vector2.Distance(mouse,AtlasScreen(local,Vector2.zero))<=Mathf.Max(17,54*scale))
            {atlasKarmaBranch=0;AtlasFocus(local,-2);return;}
            for(int g=0;g<14;g++)
            {
                float h=Mathf.Clamp(26*scale,12,36);
                Vector2 hub=AtlasScreen(local,AtlasHub(g));
                if(AtlasRect(hub,h+5).Contains(mouse)||new Rect(hub.x-35,hub.y+h,70,20).Contains(mouse))
                {AtlasFocus(local,g);return;}
            }
            for(int g=0;g<14;g++)
            {
                float rad=Mathf.Clamp(4.2f*scale,2,13)+4;
                foreach(var n in ConstellationCatalog.Group(g))
                    if(Vector2.Distance(mouse,AtlasScreen(local,AtlasNode(g,n)))<=rad)
                    {
                        if(atlasGroup!=g)AtlasFocus(local,g,n.order);
                        else{atlasSelected=n.order;atlasDetailScroll=Vector2.zero;}
                        return;
                    }
                if(atlasGroup<0&&AtlasRect(AtlasScreen(local,AtlasCenter(g)),Mathf.Max(12,66*scale)).Contains(mouse))
                {AtlasFocus(local,g);return;}
            }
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
                if(atlasMoved)atlasPan+=e.delta;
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
            float height=atlasGroup<0?220:selected==null?175:310;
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
                Label("투자 "+c.InvestedPoints+" / 217",GrowthTheme.Muted);
                Label("기술 레벨 합계 5당 1P",GrowthTheme.Muted);
                Label("기술 성장 최대 72P · 추가 수급 기획 중",GrowthTheme.Muted,42);
                Label("기술 원형 아이콘 또는 별을 클릭하여 집중",GrowthTheme.Muted,42);
            }
            else if(atlasGroup==-2)
            {
                Label("카르마 · 기획 중",GrowthTheme.Teal,28,GameFont.Medium);
                if(GrowthTheme.Button(new Rect(0,y,w*.49f,28),"선업",atlasKarmaBranch==1))atlasKarmaBranch=1;
                if(GrowthTheme.Button(new Rect(w*.51f,y,w*.49f,28),"악업",atlasKarmaBranch==2))atlasKarmaBranch=2;
                y+=34;
                Label(atlasKarmaBranch==1?"선업 · 안정, 화합, 정착지 협력":atlasKarmaBranch==2?"악업 · 빠른 성장과 강함, 사회관계 불이익":"선업과 악업의 양분 구조",atlasKarmaBranch==2?AtlasRed:AtlasGold,60);
                Label("현재 수치·행동 판정·포인트 수급 및 효과 미구현",GrowthTheme.Muted,48);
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
                if(selected==null)Label("별을 클릭하여 능력 및 요구 조건 확인. 어두운 선은 미확정 배치 가이드.",GrowthTheme.Muted,60);
                else
                {
                    Label(selected.LabelCap+" · "+selected.cost+"P",GrowthTheme.Teal,26);
                    string req=string.Join(" / ",selected.requirements.Select(a=>a.skill.LabelCap+" "+a.level).Concat(selected.prerequisites.Select(a=>a.LabelCap.ToString())));
                    Label(req==""?"요구 조건 미정":req,GrowthTheme.Muted,35);
                    string desc=selected.description;
                    if(c.OwnsNode(selected)&&(selected.defName=="AE_Star_Melee_BloodMist"||selected.defName=="AE_Star_Melee_Desperate"))desc+="\n"+c.StarCombatStatus;
                    Label(desc,Color.white,84);
                    string reason=c.NodeBlockReason(selected);
                    if(GrowthTheme.Button(new Rect(0,y,w,29),reason==""?"1P 투자":reason,false,reason==""))c.InvestNode(selected);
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
            bool wide=body.width>=720;
            float dw=wide?Mathf.Clamp(body.width*.28f,190,285):body.width;
            float dh=wide?body.height:Mathf.Clamp(body.height*.29f,80,135);
            Rect graph=wide?new Rect(body.x,body.y,body.width-dw-6,body.height):new Rect(body.x,body.y,body.width,Mathf.Max(35,body.height-dh-6));
            Rect detail=wide?new Rect(graph.xMax+6,body.y,dw,body.height):new Rect(body.x,graph.yMax+6,dw,dh);
            if(home)AtlasHome();
            var local=new Rect(0,0,graph.width,graph.height);
            if(minus)AtlasZoomAt(local,local.center,1/1.25f);
            if(plus)AtlasZoomAt(local,local.center,1.25f);
            Widgets.DrawBoxSolid(graph,new Color(.057f,.078f,.11f));
            GUI.BeginGroup(graph);
            try{AtlasInput(local,c);AtlasDrawGraph(local,c);}
            finally{GUI.EndGroup();}
            AtlasDetail(detail,c);
            GrowthTheme.Label(new Rect(r.x,r.yMax-19,r.width,19),"휠: 확대/축소  ·  드래그: 이동  ·  클릭: 집중/선택",GrowthTheme.Muted,TextAnchor.MiddleCenter,GameFont.Tiny);
        }
    }
}
