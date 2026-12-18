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
        private int progressionTab;
        private static void Heading(Rect r,string text) => GrowthTheme.Label(r,text,GrowthTheme.Teal,TextAnchor.MiddleLeft,GameFont.Medium);
        private static void Line(Rect r,string name,string value)
        {
            GrowthTheme.Label(new Rect(r.x,r.y,r.width*.55f,r.height),name,GrowthTheme.Muted);
            GrowthTheme.Label(new Rect(r.x+r.width*.55f,r.y,r.width*.45f,r.height),value,Color.white,TextAnchor.MiddleRight);
        }
        private static bool ActionButton(Rect r,string caption,bool enabled=true)
        {
            bool old=GUI.enabled;
            try { GUI.enabled=old&&enabled; return GrowthTheme.Button(r,caption,false,enabled); }
            finally{GUI.enabled=old;}
        }
        private static Rect Inner(Rect panel,string title)
        {
            GrowthTheme.PanelBox(panel);
            Heading(new Rect(panel.x+10f,panel.y+6f,panel.width-20f,30f),title);
            return new Rect(panel.x+10f,panel.y+42f,panel.width-20f,panel.height-50f);
        }
        private float OrganAverage(Gene_AdaptiveCore c,params string[] names)
        {
            var parts=pawn.RaceProps.body.AllParts.Where(p=>names.Contains(p.def.defName)).ToList();
            return parts.Count==0?.5f:parts.Average(p=>c.Efficiency(p));
        }
        private void DrawOverview(Rect r,Gene_AdaptiveCore c)
        {
            int cols=r.width>=870f?3:r.width>=580f?2:1;
            float height=cols==3?468f:cols==2?942f:1416f;
            Rect view=new Rect(0f,0f,r.width-18f,height);
            Widgets.BeginScrollView(r,ref scroll,view);
            float w=(view.width-(cols-1)*8f)/cols;
            Rect Card(int i)=>new Rect((i%cols)*(w+8f),(i/cols)*474f,w,466f);
            var left=Inner(Card(0),"신체 성장");
            float imageW=Mathf.Min(95f,left.width*.32f);
            GrowthAnatomy.Draw(GrowthAnatomy.Fit(new Rect(left.x,left.y+10f,imageW,290f)),pawn,c,null,null,false);
            var data=new Rect(left.x+imageW+6f,left.y,left.width-imageW-6f,310f);
            string[] labels={"위","간","심장","골격","폐","신장","감각기관","피부"};
            float[] values={OrganAverage(c,"Stomach"),OrganAverage(c,"Liver"),OrganAverage(c,"Heart"),c.SkeletonEfficiency,OrganAverage(c,"Lung"),OrganAverage(c,"Kidney"),OrganAverage(c,"Eye","Ear","Nose"),c.SkinEfficiency};
            for(int i=0;i<labels.Length;i++)GrowthTheme.Metric(new Rect(data.x,data.y+i*39f,data.width,32f),labels[i],values[i].ToString("P0"),(values[i]-.5f)/1.5f,i==3?GrowthTheme.Purple:GrowthTheme.Teal);
            GrowthTheme.Metric(new Rect(left.x,left.y+322f,left.width,34f),"평균 기관 효율",c.AverageGrowthEfficiency.ToString("P0"),(c.AverageGrowthEfficiency-.5f)/1.5f,GrowthTheme.Blue);
            if(ActionButton(new Rect(left.x,left.y+365f,left.width,34f),"신체 성장 상세"))ChangeTab(1);
            if(ActionButton(new Rect(left.x,left.y+402f,left.width,29f),"복합 생체 능력"))Find.WindowStack.Add(new Dialog_CompositeBiology(pawn));

            Rect mid=Inner(Card(1),"바이오매스");
            GrowthTheme.Resource(new Rect(mid.x,mid.y,mid.width,68f),c);
            Line(new Rect(mid.x,mid.y+73f,mid.width,25f),"안정도 기준",c.StabilityReference.ToString("F1"));
            Line(new Rect(mid.x,mid.y+100f,mid.width,25f),"순생성 / 일",c.BiomassDailyRate.ToString("+0.00;-0.00;0.00"));
            if(ActionButton(new Rect(mid.x,mid.y+130f,mid.width,32f),"자원·대사 관리"))ChangeTab(3);
            Heading(new Rect(mid.x,mid.y+177f,mid.width,30f),"주요 효과");
            string[] effectNames={"영양 저장량","약물 면역","골격 최대 HP","자연 부상 회복","가연性".Replace("性","성"),"어둠 적응"};
            string[] effects={"×"+c.StomachCapacityFactor.ToString("F1"),c.HardDrugDefense?"강한 약물":c.SoftDrugDefense?"약한 약물":"미해금","×"+c.SkeletonHpFactor.ToString("F2"),"×"+c.HeartHealingFactor.ToString("F2"),c.SkinFlammabilityFactor.ToString("P0"),c.DarknessAdapted?"활성":"미해금"};
            for(int i=0;i<effects.Length;i++)Line(new Rect(mid.x,mid.y+211f+i*25f,mid.width,24f),effectNames[i],effects[i]);
            if(ActionButton(new Rect(mid.x,mid.y+365f,mid.width,34f),"기관 효과 상세"))Find.WindowStack.Add(new Dialog_OrganMilestones(pawn));

            Rect right=Inner(Card(2),"능력");
            AbilityRow(new Rect(right.x,right.y,right.width,79f),"조직재생",c.RegenerationActive?"활성 · 지속 소비":"비활성",c.RegenerationUnlocked,()=>c.RegenerationRequested=!c.RegenerationRequested, c.RegenerationRequested?"중지":"활성화");
            float cost=c.ForceRegenerationUnlocked?c.FullRegenerationCost:0f;
            AbilityRow(new Rect(right.x,right.y+84f,right.width,79f),"강제재생",c.ForceRegenerationUnlocked?$"전신 복원 비용 {cost:F1}":"심장 200% 필요",c.ForceRegenerationUnlocked&&c.Biomass>=cost&&cost>0f,()=>c.ForceRegenerateAll(),"발동");
            AbilityRow(new Rect(right.x,right.y+168f,right.width,79f),"과충전",c.EmergencyStatus,c.EmergencyReady,c.ConfirmOvercharge,"발동");
            AbilityRow(new Rect(right.x,right.y+252f,right.width,79f),"크로노스",$"×{c.ChronosSelected:F1} · {(c.ChronosActive?"활성":"비활성")}",c.ChronosMaximum>1f,c.ToggleChronos,c.ChronosActive?"해제":"발동");
            if(ActionButton(new Rect(right.x,right.y+336f,right.width,30f),"크로노스 배율 선택",c.ChronosMaximum>1f))ChooseChronos(c);
            if(ActionButton(new Rect(right.x,right.y+370f,right.width,30f),"조직재생 상세"))Find.WindowStack.Add(new Dialog_Regeneration(pawn));
            Widgets.EndScrollView();
        }
        private static void AbilityRow(Rect r,string title,string status,bool enabled,Action action,string caption)
        {
            Widgets.DrawBoxSolid(r,GrowthTheme.Track);
            GrowthTheme.Label(new Rect(r.x+7f,r.y+3f,r.width-14f,24f),title,GrowthTheme.Blue);
            GrowthTheme.Label(new Rect(r.x+7f,r.y+27f,r.width-14f,22f),status,GrowthTheme.Muted);
            if(ActionButton(new Rect(r.x+7f,r.y+50f,r.width-14f,26f),caption,enabled))action();
        }
        private static void ChooseChronos(Gene_AdaptiveCore c)
        {
            var options=new List<FloatMenuOption>{new FloatMenuOption("최대 해금 배율",()=>c.SelectChronos(0f))};
            foreach(float rate in new[]{1.5f,2f,3f,4f,5f})
            {
                if(rate>c.ChronosMaximum)continue;
                float chosen=rate;
                options.Add(new FloatMenuOption("×"+chosen.ToString("F1"),()=>c.SelectChronos(chosen)));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
        private void DrawProgression(Rect r,Gene_AdaptiveCore c)
        {
            float w=(r.width-4f)/2f;
            if(ActionButton(new Rect(r.x,r.y,w,32f),progressionTab==0?"● 기술":"기술")){progressionTab=0;scroll=Vector2.zero;}
            if(ActionButton(new Rect(r.x+w+4f,r.y,w,32f),progressionTab==1?"● 유전자":"유전자")){progressionTab=1;scroll=Vector2.zero;}
            var outer=new Rect(r.x,r.y+40f,r.width,r.height-40f);
            int skillCount=pawn.skills?.skills.Count??0;
            int skillCols=r.width-18f>=520f?2:1;
            float skillHeight=95f+Mathf.CeilToInt(skillCount/(float)skillCols)*100f+38f;
            var view=new Rect(0f,0f,r.width-18f,Mathf.Max(outer.height,progressionTab==0?skillHeight:220f));
            Widgets.BeginScrollView(outer,ref scroll,view);
            if(progressionTab==0)
            {
                int count=pawn.skills?.skills.Count??0;
                int cols=view.width>=520f?2:1;
                float cw=(view.width-(cols-1)*8f)/cols;
                Heading(new Rect(0f,0f,view.width,30f),"기술 성장");
                GrowthTheme.Label(new Rect(0f,32f,view.width,25f),$"훈련 레벨 합계 {c.TotalTrainedSkillLevels}/360 · 별자리 포인트 {c.AvailableConstellationPoints}/{c.TotalConstellationPoints} (투자 미구현)",GrowthTheme.Muted);
                GrowthTheme.Label(new Rect(0f,58f,view.width,25f),"20 이후: 정상 경험치의 1% · 일일 포화 및 기술 감쇠 없음",GrowthTheme.Muted);
                for(int i=0;i<count;i++)
                {
                    var skill=pawn.skills.skills[i];
                    bool supported=TranscendentSkills.Profile(skill)!=null;
                    int cap=supported?30:20,level=Mathf.Clamp(skill.levelInt,0,cap);
                    Rect rr=new Rect((i%cols)*(cw+8f),91f+(i/cols)*100f,cw,94f);
                    GrowthTheme.PanelBox(rr);
                    Rect inner=rr.ContractedBy(7f);
                    GrowthTheme.Metric(new Rect(inner.x,inner.y,inner.width,32f),skill.def.LabelCap.ToString(),$"Lv. {level}/{cap}",level/(float)cap,level>=20&&supported?GrowthTheme.Teal:GrowthTheme.Purple);
                    float xp=TranscendentSkills.Progress(skill),need=skill.XpRequiredForLevelUp;
                    string progress=level>=cap?"최대 레벨":$"{xp:F1} / {need:F0} XP";
                    GrowthTheme.Label(new Rect(inner.x,inner.y+31f,inner.width,22f),progress,GrowthTheme.Muted);
                    GrowthTheme.Bar(new Rect(inner.x,inner.y+55f,inner.width,5f),level>=cap?1f:xp/Mathf.Max(1f,need),GrowthTheme.Blue);
                    if(Prefs.DevMode&&supported)
                    {
                        float bw=(inner.width-4f)/3f;
                        if(GrowthTheme.Button(new Rect(inner.x,inner.y+63f,bw,19f),"DEV -1",false,level>0))skill.Level=level-1;
                        if(GrowthTheme.Button(new Rect(inner.x+bw+2f,inner.y+63f,bw,19f),"DEV +1",false,level<cap))skill.Level=level+1;
                        if(GrowthTheme.Button(new Rect(inner.x+2f*(bw+2f),inner.y+63f,bw,19f),"XP +100",false,level>=20&&level<30))skill.Learn(10000f,true,true);
                    }
                }
                GrowthTheme.Label(new Rect(0f,95f+Mathf.CeilToInt(count/(float)cols)*100f,view.width,28f),"훈련 레벨 5당 1P · 적성 보너스 제외 · 별자리 투자 후속 구현",GrowthTheme.Muted);
            }
            else
            {
                var panel=Inner(new Rect(0f,0f,view.width,190f),"융합 유전자");
                Line(new Rect(panel.x,panel.y,panel.width,30f),"적응형 생체 핵","활성");
                Line(new Rect(panel.x,panel.y+34f,panel.width,30f),"등록 융합 유전자",c.FusionGenes.Count.ToString());
                GrowthTheme.Label(new Rect(panel.x,panel.y+70f,panel.width,50f),"융합 슬롯 · 각성 · 초월 인자: 후속 구현 예정",GrowthTheme.Muted);
            }
            Widgets.EndScrollView();
        }
        private static float Budget(Rect r,string name,float value)
        {
            GrowthTheme.Label(new Rect(r.x,r.y,r.width,24f),$"{name}  {value:F1}/일",Color.white);
            float bw=(r.width-9f)/4f;
            float[] deltas={-5f,-.5f,.5f,5f};
            for(int i=0;i<4;i++)
                if(ActionButton(new Rect(r.x+i*(bw+3f),r.y+27f,bw,28f),deltas[i].ToString("+0.0;-0.0")))value=Mathf.Max(0f,value+deltas[i]);
            return value;
        }
        private void DrawResources(Rect r,Gene_AdaptiveCore c)
        {
            int cols=r.width>=660f?2:1;
            Rect view=new Rect(0f,0f,r.width-18f,cols==2?492f:990f);
            Widgets.BeginScrollView(r,ref scroll,view);
            float w=(view.width-(cols-1)*8f)/cols;
            var a=Inner(new Rect(0f,0f,w,484f),"저장량 · 대사");
            GrowthTheme.Resource(new Rect(a.x,a.y,a.width,70f),c);
            Line(new Rect(a.x,a.y+74f,a.width,26f),"안정도 기준량",c.StabilityReference.ToString("F1"));
            Line(new Rect(a.x,a.y+101f,a.width,26f),"대사 기관 효율",c.MetabolicEfficiency.ToString("P0"));
            float[] val={c.FoodFactor,c.RestFactor,c.MoodFactor,c.HealthFactor};
            string[] names={"허기","수면","무드","건강"};
            for(int i=0;i<4;i++)GrowthTheme.Metric(new Rect(a.x,a.y+132f+i*41f,a.width,35f),names[i],val[i].ToString("P0"),val[i],GrowthTheme.Blue);
            Line(new Rect(a.x,a.y+300f,a.width,26f),"현재 생성 / 일",c.DailyProduction.ToString("F2"));
            Line(new Rect(a.x,a.y+328f,a.width,26f),"유지비 / 일",c.DailyUpkeep.ToString("F2"));
            Line(new Rect(a.x,a.y+356f,a.width,26f),"투자 전 순생성",c.BiomassDailyRate.ToString("+0.00;-0.00;0.00"));
            GrowthTheme.Label(new Rect(a.x,a.y+386f,a.width,36f),"흰 선: 안정도 기준 / 노란 선: 최소 비축량",GrowthTheme.Muted);

            var b=Inner(new Rect(cols==2?w+8f:0f,cols==2?0f:494f,w,484f),"성장 투자");
            c.CapacityBudget=Budget(new Rect(b.x,b.y,b.width,58f),"저장량 성장",c.CapacityBudget);
            c.OrganBudget=Budget(new Rect(b.x,b.y+63f,b.width,58f),"기관 성장",c.OrganBudget);
            GrowthTheme.Label(new Rect(b.x,b.y+127f,b.width,26f),$"최소 비축 {c.ReserveFraction:P0} ({c.ReserveAmount:F1})",GrowthTheme.Muted);
            c.ReserveFraction=Widgets.HorizontalSlider(new Rect(b.x,b.y+156f,b.width,23f),c.ReserveFraction,0f,1f,roundTo:.01f);
            var plan=c.ForecastGrowth();float days=Gene_AdaptiveCore.ForecastDays;
            Line(new Rect(b.x,b.y+185f,b.width,25f),"실투자 / 일",$"{plan.Capacity/days:F1} / {plan.Organ/days:F1}");
            Line(new Rect(b.x,b.y+211f,b.width,25f),"예상 증감 / 일",c.ForecastStockRate(plan).ToString("+0.00;-0.00;0.00"));
            Line(new Rect(b.x,b.y+237f,b.width,25f),"성장 가능 비용",c.ReadyOrganCost.ToString("F1"));
            Line(new Rect(b.x,b.y+263f,b.width,25f),"저장량 +1 비용",Gene_AdaptiveCore.CapacityUnitCost(c.BiomassCapacity).ToString("F1"));
            Line(new Rect(b.x,b.y+289f,b.width,25f),"직전 실제 투자",$"{c.LastCapacitySpent:F2} / {c.LastOrganSpent:F2}");
            if(ActionButton(new Rect(b.x,b.y+322f,b.width,32f),"성장 투자 중지")){c.CapacityBudget=0f;c.OrganBudget=0f;}
            GrowthTheme.Label(new Rect(b.x,b.y+358f,b.width,56f),"예상값은 재생 소비 제외. 매스 부족 시 두 투자량을 비례 축소.",GrowthTheme.Muted);
            Widgets.EndScrollView();
        }
        private void DrawSettings(Rect r,Gene_AdaptiveCore c)
        {
            var view=new Rect(0f,0f,r.width-18f,Prefs.DevMode?480f:220f);
            Widgets.BeginScrollView(r,ref scroll,view);
            var a=Inner(new Rect(0f,0f,view.width,180f),"능력 및 상세 관리");
            float w=(a.width-6f)/2f;
            if(ActionButton(new Rect(a.x,a.y,w,34f),"크로노스 배율",c.ChronosMaximum>1f))ChooseChronos(c);
            if(ActionButton(new Rect(a.x+w+6f,a.y,w,34f),"조직재생 상세"))Find.WindowStack.Add(new Dialog_Regeneration(pawn));
            if(ActionButton(new Rect(a.x,a.y+40f,w,34f),"기관 특수 효과"))Find.WindowStack.Add(new Dialog_OrganMilestones(pawn));
            if(ActionButton(new Rect(a.x+w+6f,a.y+40f,w,34f),"위·간·골격 상세"))Find.WindowStack.Add(new Dialog_MetabolicMilestones(pawn));
            GrowthTheme.Label(new Rect(a.x,a.y+80f,a.width,36f),"투자 설정은 자원·대사 탭에서 변경.",GrowthTheme.Muted);
            if(Prefs.DevMode)
            {
                var b=Inner(new Rect(0f,188f,view.width,280f),"개발자 도구");
                if(ActionButton(new Rect(b.x,b.y,b.width,30f),c.BypassPhysiology?"생체 효율 보정 복구":"생체 효율 보정 해제")){c.BypassPhysiology=!c.BypassPhysiology;c.Refresh();}
                float bw=(b.width-8f)/3f;
                string[] labels={"최대량 -1000","최대량 +1000","최대량 +5000","보유량 -1000","보유량 +1000","최대량 충전"};
                Action[] actions={ ()=>c.DebugChangeBiomassCapacity(-1000f),()=>c.DebugChangeBiomassCapacity(1000f),()=>c.DebugChangeBiomassCapacity(5000f),()=>c.DebugChangeBiomass(-1000f),()=>c.DebugChangeBiomass(1000f),()=>c.DebugChangeBiomass(c.BiomassCapacity-c.Biomass)};
                for(int i=0;i<labels.Length;i++)if(ActionButton(new Rect(b.x+(i%3)*(bw+4f),b.y+36f+(i/3)*34f,bw,30f),labels[i]))actions[i]();
                GrowthTheme.Label(new Rect(b.x,b.y+109f,b.width,24f),"안정도 시험",GrowthTheme.Muted);
                float[] stages={0f,.1f,.2f,.5f,.8f,1f};
                for(int i=0;i<stages.Length;i++)if(ActionButton(new Rect(b.x+(i%3)*(bw+4f),b.y+134f+(i/3)*31f,bw,28f),stages[i].ToString("P0")))c.DebugSetStability(stages[i]);
            }
            Widgets.EndScrollView();
        }
    }
}
