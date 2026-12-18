using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed class Dialog_CompositeBiology : Window
    {
        private readonly Pawn pawn;
        private Vector2 scroll;
        public override Vector2 InitialSize=>new Vector2(Mathf.Min(780f,UI.screenWidth-30f),Mathf.Min(750f,UI.screenHeight-30f));
        public Dialog_CompositeBiology(Pawn pawn){this.pawn=pawn;doCloseX=true;doCloseButton=true;absorbInputAroundWindow=true;}
        private static void Card(Rect r,string title,string conditions,int tier,string effect,string stages)
        {
            GrowthTheme.PanelBox(r);
            GrowthTheme.Label(new Rect(r.x+10,r.y+4,r.width-110,25),title,GrowthTheme.Teal);
            GrowthTheme.Label(new Rect(r.xMax-95,r.y+4,85,25),tier==0?"잠김":tier+"단계",tier==0?GrowthTheme.Muted:GrowthTheme.Teal,TextAnchor.MiddleRight);
            GrowthTheme.Label(new Rect(r.x+10,r.y+31,r.width-20,24),conditions,GrowthTheme.Muted);
            GrowthTheme.Label(new Rect(r.x+10,r.y+56,r.width-20,26),effect,Color.white);
            GrowthTheme.Label(new Rect(r.x+10,r.y+83,r.width-20,32),stages,GrowthTheme.Muted);
        }
        public override void DoWindowContents(Rect r)
        {
            var c=Gene_AdaptiveCore.Get(pawn);if(c==null)return;
            GrowthTheme.Label(new Rect(0,0,r.width-20,35),"복합 생체 능력",GrowthTheme.Teal,TextAnchor.MiddleLeft,GameFont.Medium);
            GrowthTheme.Label(new Rect(0,38,r.width,28),"실제 성장 효율 · 최저 기관 기준 · 상위 단계가 이전 단계를 대체",GrowthTheme.Muted);
            var outer=new Rect(0,72,r.width,Mathf.Max(30,r.height-127));
            var view=new Rect(0,0,outer.width-18,1258);
            Widgets.BeginScrollView(outer,ref scroll,view);
            float y=0,w=view.width;
            void Row(string title,string cond,int tier,string effect,string stages)
            {Card(new Rect(0,y,w,118),title,cond,tier,effect,stages);y+=124;}
            Row("초감각","눈·귀·코·혀·피부",c.SensoryTier,c.SensoryRadius==0?"은신 감지 잠김":$"주변 적 은신 감지 {c.SensoryRadius}칸","150/175/200%: 8 / 12 / 16칸 · 바닐라 은신 방식");
            Row("병렬연산","뇌·척추",c.ParallelTier,$"신경열 증가량 ×{c.ParallelHeatFactor:F2}","150/175/200%: -10 / -20 / -30% · 크로노스 포함");
            Row("생명순환","심장·양쪽 폐",c.CirculationTier,c.ClotStatus,"150/175/200%: 6초 50% / 3초 75% / 1초 100%");
            Row("완전대사","위·장·간·양쪽 신장",c.MetabolismTier,$"바이오매스 생성량 ×{c.CompositeProductionFactor:F2}","150/175/200%: +10 / +20 / +30%");
            Row("전신협응","골격 전체·척추·양팔·양다리",c.CoordinationTier,$"경직 지속시간 ×{c.CoordinationFactor:F2}","150/175/200%: -20 / -40 / -60% · 기절 제외");
            Row("초정밀","뇌·양쪽 눈·양손",c.PrecisionTier,$"제작·건설 품질 추가 기대치 +{c.PrecisionBonus:F2}","150/175/200%: +1등급 확률 25 / 50 / 100% · 전설 상한");
            Row("공명","뇌·양쪽 귀·혀·턱",c.ResonanceTier,$"정신붕괴 한계 -{c.ResonanceOffset*100f:F0}%p","150/175/200%: -3 / -6 / -10%p");
            Row("생체정화","간·양쪽 신장 175%",c.MechaniteDefense?1:0,c.MechaniteDefense?"기계입자 면역 활성":"잠김","기존 질병 치료 및 일반 감염 면역 없음");
            Row("생체불변","간·양쪽 신장·심장·뇌 200%",c.MetalhorrorDefense?1:0,c.MetalhorrorDefense?"메탈호러 감염 면역 조건 충족":"잠김","Anomaly 활성 시 적용");
            Row("완전생체","전신 저장 성장 및 피부 200% · 의체 제외",c.CompleteBody?3:0,c.CompleteBody?"생산 +20% / 유지비 -50% / 생물학적 노화 정지":"전신 성장 완료 시 해금","조직·결손 복원 -25% / 능력 비용 -20% · 결손 시 성장 유지");
            Widgets.EndScrollView();
        }
    }
}
