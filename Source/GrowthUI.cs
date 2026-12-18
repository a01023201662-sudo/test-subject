using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed class ITab_ExperimentGrowth : ITab
    {
        public ITab_ExperimentGrowth() { size = new Vector2(390f, 248f); labelKey = "AE_GrowthTab"; }
        public override bool IsVisible => Gene_AdaptiveCore.Get(SelPawn) != null;
        protected override void FillTab()
        {
            Pawn p = SelPawn;
            var core = Gene_AdaptiveCore.Get(p);
            if (core == null) return;
            var r = new Rect(12f,12f,size.x-24f,size.y-24f);
            GrowthTheme.Label(new Rect(r.x,r.y,r.width,30f),"적응형 실패 실험체",GrowthTheme.Teal,TextAnchor.MiddleLeft,GameFont.Medium);
            GrowthTheme.Resource(new Rect(r.x,r.y+35f,r.width,70f),core);
            GrowthTheme.Metric(new Rect(r.x,r.y+109f,r.width,32f),"평균 신체 효율",core.AverageGrowthEfficiency.ToString("P0"),(core.AverageGrowthEfficiency-.5f)/1.5f,GrowthTheme.Blue);
            GrowthTheme.Label(new Rect(r.x,r.y+146f,r.width,26f),core.EmergencyOvercharge||core.MetabolicCrisis?core.EmergencyStatus:"기술 합계 "+(p.skills?.skills.Sum(x=>x.Level)??0)+"  ·  "+core.StabilityStatus,GrowthTheme.Muted);
            if(Widgets.ButtonText(new Rect(r.x,r.y+180f,r.width,34f),"상세 성장 정보"))Find.WindowStack.Add(new Dialog_ExperimentGrowth(p));
        }
    }

    public sealed partial class Dialog_ExperimentGrowth : Window
    {
        private readonly Pawn pawn;
        private int tab;
        private Vector2 scroll;
        public override Vector2 InitialSize => new Vector2(Mathf.Min(1150f,UI.screenWidth-30f),Mathf.Min(760f,UI.screenHeight-30f));
        public Dialog_ExperimentGrowth(Pawn pawn, int initialTab=0)
        {
            this.pawn = pawn;
            tab=Mathf.Clamp(initialTab,0,4);
            doCloseX = true; doCloseButton = true; absorbInputAroundWindow = true;
        }
        private void ChangeTab(int next) { if(tab==next)return; tab=next; scroll=Vector2.zero; }
        public override void DoWindowContents(Rect inRect)
        {
            var core=Gene_AdaptiveCore.Get(pawn);
            if(core==null){Widgets.Label(inRect,"활성 생체 핵이 없습니다.");return;}
            GrowthTheme.Label(new Rect(0f,0f,inRect.width-34f,35f),pawn.LabelShortCap+"  ·  실험체 성장 관리",GrowthTheme.Teal,TextAnchor.MiddleLeft,GameFont.Medium);
            string[] tabs={"개요","신체 성장","기술·유전자","자원·대사","설정"};
            float w=(inRect.width-16f)/5f;
            for(int i=0;i<tabs.Length;i++)
            {
                var rr=new Rect(i*(w+4f),40f,w,36f);
                GrowthTheme.PanelBox(rr);
                if(tab==i)Widgets.DrawBoxSolid(new Rect(rr.x,rr.yMax-3f,rr.width,3f),GrowthTheme.Teal);
                GrowthTheme.Label(rr,tabs[i],tab==i?GrowthTheme.Teal:GrowthTheme.Muted,TextAnchor.MiddleCenter);
                if(Widgets.ButtonInvisible(rr))ChangeTab(i);
            }
            Rect body=new Rect(0f,86f,inRect.width,Mathf.Max(60f,inRect.height-141f));
            if(tab==0)DrawOverview(body,core);
            else if(tab==1)DrawBody(body,core);
            else if(tab==2)DrawProgression(body,core);
            else if(tab==3)DrawResources(body,core);
            else DrawSettings(body,core);
        }
        private int bodyRegion;
        private string bodySearch = "";
        private static readonly string[] Regions = { "전체", "머리·감각", "내장", "몸통·골격", "팔·손", "다리·발", "피부" };
        private static readonly string[] InternalOrgans = { "Heart", "Lung", "Liver", "Kidney", "Stomach", "Intestines" };

        private static int RegionFor(BodyPartRecord part)
        {
            for (var p = part; p != null; p = p.parent)
            {
                string name = p.def.defName;
                if (InternalOrgans.Contains(name)) return 2;
                if (name == "Head" || name == "Skull" || name == "Neck" || name == "Brain" ||
                    name == "Eye" || name == "Ear" || name == "Nose" || name == "Jaw" || name == "Tongue") return 1;
                if (name == "Shoulder" || name == "Arm" || name == "Hand") return 4;
                if (name == "Leg" || name == "Foot" || name == "Pelvis") return 5;
            }
            return 3;
        }

        private void RegionButton(Rect rect, int region, string caption)
        {
            if (Widgets.ButtonText(rect, (bodyRegion == region ? "● " : "") + caption))
            {
                bodyRegion = region;
                bodySearch = "";
                scroll = Vector2.zero;
            }
        }

        private void DrawRegionMap(Rect r)
        {
            GrowthTheme.PanelBox(r);
            GrowthTheme.Label(new Rect(r.x+8f,r.y+5f,r.width-16f,24f),"신체 구역",GrowthTheme.Teal);
            float diagramH=Mathf.Clamp(r.height-252f,65f,220f);
            Rect diagram=new Rect(r.x+8f,r.y+29f,r.width-16f,diagramH);
            GrowthTheme.Anatomy(diagram);
            float y=diagram.yMax+4f;
            for(int i=0;i<Regions.Length;i++)
            {
                var rr=new Rect(r.x+7f,y+i*27f,r.width-14f,25f);
                if(bodyRegion==i)Widgets.DrawBoxSolid(rr,new Color(.18f,.36f,.34f));
                GrowthTheme.Label(rr,Regions[i],bodyRegion==i?GrowthTheme.Teal:GrowthTheme.Muted,TextAnchor.MiddleCenter);
                if(Widgets.ButtonInvisible(rr)){bodyRegion=i;bodySearch="";scroll=Vector2.zero;}
            }
        }

        private bool MatchPart(BodyPartRecord part)
        {
            string query = bodySearch.Trim();
            if (query.Length > 0)
                return part.LabelCap.ToString().IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0
                    || part.def.defName.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0;
            return bodyRegion == 0 || RegionFor(part) == bodyRegion;
        }

        private void DrawGrowthRow(Rect row, Gene_AdaptiveCore core, BodyPartRecord part)
        {
            bool skin = part == null;
            bool missing = !skin && pawn.health.hediffSet.PartIsMissing(part);
            bool natural = skin || PartEfficiency.IsNatural(pawn.health.hediffSet, part);
            float efficiency = skin ? core.SkinEfficiency : core.Efficiency(part);
            float potential = skin ? core.SkinPotential : core.Potential(part);
            int tier = skin ? core.SkinTier : core.OrganTier(part);
            int priority = skin ? core.SkinPriority : core.Priority(part);
            Widgets.DrawBoxSolid(row, new Color(.12f,.15f,.18f));
            float controls = Prefs.DevMode ? 82f : 0f;
            float priorityX = row.xMax - controls - 45f;
            float statsX = priorityX - 144f;
            float labelW = Mathf.Max(40f, statsX - row.x - 4f);
            string label = skin ? "피부 (전신 조직)" : part.LabelCap.ToString();
            if (tier > 0) label += " [" + tier + "]";
            Widgets.Label(new Rect(row.x + 3f, row.y, labelW - 3f, 25f), label);
            string state = missing ? "결손" : !natural ? "의체" : $"{efficiency:P2} / {potential:P2}";
            Widgets.Label(new Rect(statsX, row.y, 142f, 25f), state);
            if (natural && !missing)
            {
                // Bar shows actual growth against the full 50-200% span.
                var bar = new Rect(statsX, row.y + 25f, 134f, 5f);
                Widgets.DrawBoxSolid(bar, new Color(0.20f, 0.23f, 0.24f, 1f));
                float progress = Mathf.Clamp01((efficiency - 0.5f) / 1.5f);
                if (progress > 0f) Widgets.DrawBoxSolid(new Rect(bar.x, bar.y, bar.width * progress, bar.height), new Color(0.35f, 0.72f, 0.61f, 1f));
                if (Widgets.ButtonText(new Rect(priorityX, row.y, 42f, 28f), "P" + priority))
                {
                    if (skin) core.SetSkinPriority((priority + 1) % 5);
                    else core.SetPriority(part, (priority + 1) % 5);
                }
                if (Prefs.DevMode)
                {
                    if (Widgets.ButtonText(new Rect(row.xMax - 80f, row.y, 38f, 28f), "-10"))
                    {
                        if (skin) core.DebugSetSkin(efficiency - 0.1f);
                        else core.DebugSet(part, efficiency - 0.1f);
                    }
                    if (Widgets.ButtonText(new Rect(row.xMax - 40f, row.y, 38f, 28f), "+10"))
                    {
                        if (skin) core.DebugSetSkin(efficiency + 0.1f);
                        else core.DebugSet(part, efficiency + 0.1f);
                    }
                }
            }
        }

        private void DrawBody(Rect r, Gene_AdaptiveCore core)
        {
            float mapWidth = 188f;
            DrawRegionMap(new Rect(r.x, r.y, mapWidth, r.height));
            float x = r.x + mapWidth + 12f;
            float width = r.width - mapWidth - 12f;
            float y = r.y;
            Widgets.Label(new Rect(x, y, 54f, 28f), "검색");
            string nextSearch = Widgets.TextField(new Rect(x + 54f, y, width - 116f, 28f), bodySearch);
            if (nextSearch != bodySearch) { bodySearch = nextSearch; scroll = Vector2.zero; }
            if (Widgets.ButtonText(new Rect(x + width - 58f, y, 58f, 28f), "초기화"))
            { bodySearch = ""; bodyRegion = 0; scroll = Vector2.zero; }
            y += 33f;
            float half=(width-4f)/2f;
            if(Widgets.ButtonText(new Rect(x,y,half,28f),"기관 효과 상세"))Find.WindowStack.Add(new Dialog_OrganMilestones(pawn));
            if(Widgets.ButtonText(new Rect(x+half+4f,y,half,28f),"조직재생 관리"))Find.WindowStack.Add(new Dialog_Regeneration(pawn));
            y+=34f;
            var parts = pawn.RaceProps.body.AllParts.Where(MatchPart).OrderBy(RegionFor).ThenBy(p => p.def.defName).ToList();
            string query = bodySearch.Trim();
            bool showSkin = query.Length == 0 ? bodyRegion == 0 || bodyRegion == 6 :
                "피부 전신 조직 Skin".IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0;
            Widgets.Label(new Rect(x, y, width, 25f), (query.Length > 0 ? "전체 검색" : Regions[bodyRegion]) +
                $" · {parts.Count + (showSkin ? 1 : 0)}개  |  효율 / 적응 한계");
            y += 27f;
            Rect outer = new Rect(x, y, width, Mathf.Max(20f, r.yMax - y));
            Rect view = new Rect(0f, 0f, outer.width - 18f, Mathf.Max(28f, (parts.Count + (showSkin ? 1 : 0)) * 35f + 4f));
            Widgets.BeginScrollView(outer, ref scroll, view);
            int index = 0;
            if (showSkin) DrawGrowthRow(new Rect(0f, index++ * 35f, view.width, 33f), core, null);
            foreach (var part in parts)
                DrawGrowthRow(new Rect(0f, index++ * 35f, view.width, 33f), core, part);
            if (index == 0) Widgets.Label(new Rect(0f, 0f, view.width, 28f), "해당 기관이 없습니다.");
            Widgets.EndScrollView();
        }
    }
    public sealed class Dialog_OrganMilestones : Window
    {
        private readonly Pawn pawn;
        public override Vector2 InitialSize => new Vector2(660f, 730f);
        public Dialog_OrganMilestones(Pawn pawn)
        {
            this.pawn = pawn;
            doCloseX = true; doCloseButton = true; absorbInputAroundWindow = true;
        }
        public override void DoWindowContents(Rect r)
        {
            var core = Gene_AdaptiveCore.Get(pawn);
            if (core == null) return;
            var list = new Listing_Standard();
            list.Begin(new Rect(0f, 0f, r.width, r.height - 55f));
            list.Label("기관 특수 효과 · 실제 효율 기준 (적응 한계와 별개)");
            if (list.ButtonText("위·간·골격 성장 효과 확인")) Find.WindowStack.Add(new Dialog_MetabolicMilestones(pawn));
            list.GapLine();
            list.Label($"피부 150% · 적정 온도 범위 ±10도 : {(core.SkinTemperatureBonus > 0f ? "활성" : "미활성")}");
            list.Label($"피부 175/200% · 가연성 배율 : {core.SkinFlammabilityFactor:P0}");
            list.Label($"눈 150% · 유전자 기반 어둠 적응 : {(core.DarknessAdapted ? "활성" : "미활성")}");
            list.Label("기관 200% · 다음 만성질환의 신규 발생 예방");
            foreach (string name in new[] { "Asthma", "BadBack", "Cataract", "HearingLoss", "Dementia", "Alzheimers", "ArteryBlockage" })
            {
                var def = DefDatabase<HediffDef>.GetNamedSilentFail(name);
                if (def != null)
                    list.Label(def.label + " : " + (core.PreventsChronicCondition(name) ? "활성" : "미활성"));
            }
            list.GapLine();
            list.Label("생체방어 · 시험 해금 조건");
            list.Label("간·양쪽 신장 175% · 기계입자 면역: " + (core.MechaniteDefense ? "활성" : "미활성"));
            if (ModsConfig.AnomalyActive)
                list.Label("간·양쪽 신장·심장·뇌 200% · 메탈호러 면역: " + (core.MetalhorrorDefense ? "활성" : "미활성"));
            list.Label("기존 질환 제거 및 일반 감염 면역 없음.");
            list.GapLine();
            list.Label("심장 조직재생: 신체 탭의 재생 관리창 참조.");
            list.Label($"크로노스: 최대 ×{core.ChronosMaximum:F1} / 선택 ×{core.ChronosSelected:F1} · {(core.ChronosActive ? "활성" : "비활성")}");
            list.Label($"초당 매스 {core.ChronosCost:F2} / 신경열 +{core.ChronosHeatRate:F2} · 현재 {core.ChronosHeat:F1}/{core.ChronosHeatMax:F1}");
            if (core.ChronosMaximum > 1f && list.ButtonText("크로노스 배율 선택"))
            {
                var options = new System.Collections.Generic.List<FloatMenuOption>();
                options.Add(new FloatMenuOption("최대 해금 배율", () => core.SelectChronos(0f)));
                foreach (float rate in new[] { 1.5f, 2f, 3f, 4f, 5f })
                {
                    if (rate > core.ChronosMaximum) continue;
                    float selected = rate;
                    options.Add(new FloatMenuOption("×" + selected.ToString("F1"), () => core.SelectChronos(selected)));
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }
            list.Label("크로노스: 세계 틱 감속 / 사용자 이동·전투 틱 유지. 스탯 보정 없음.");
            list.End();
        }
    }
    public sealed class Dialog_BiomassAllocation : Window
    {
        private readonly Pawn pawn;
        public override Vector2 InitialSize => new Vector2(690f, Prefs.DevMode ? 820f : 720f);
        public Dialog_BiomassAllocation(Pawn pawn)
        {
            this.pawn = pawn;
            doCloseX = true; doCloseButton = true; absorbInputAroundWindow = true;
        }

        private float BudgetRow(Rect r, string label, float value)
        {
            Widgets.Label(new Rect(r.x, r.y, r.width - 248f, 30f), label + $": {value:F1}/일");
            float[] amounts = { -5f, -0.5f, 0.5f, 5f };
            string[] labels = { "-5", "-0.5", "+0.5", "+5" };
            for (int i = 0; i < amounts.Length; i++)
                if (Widgets.ButtonText(new Rect(r.xMax - 244f + i * 61f, r.y, 58f, 29f), labels[i]))
                    value = Mathf.Max(0f, value + amounts[i]);
            return value;
        }

        public override void DoWindowContents(Rect r)
        {
            var core = Gene_AdaptiveCore.Get(pawn);
            if (core == null) { Widgets.Label(r, "활성 생체 핵이 없습니다."); return; }
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, r.width, 34f), "바이오매스 투자 설정");
            Text.Font = GameFont.Small;
            float y = 40f;
            Widgets.Label(new Rect(0f, y, r.width, 28f), $"보유량 {core.Biomass:F2} / {core.BiomassCapacity:F2}   ·   안정도 {core.Stability:P1} (기준 {core.StabilityReference:F0})");
            y += 28f;
            Widgets.Label(new Rect(0f, y, r.width, 28f), $"안정도: {core.StabilityStatus} · 이동/작업/자연치유 ×{core.StabilityFactor:F2}");
            y += 28f;
            Widgets.Label(new Rect(0f, y, r.width, 28f), $"대사계 {core.MetabolicEfficiency:P1}   ·   최대 생성 {core.MaxDailyProduction:F2} / 유지비 {core.DailyUpkeep:F2}");
            y += 28f;
            Widgets.Label(new Rect(0f, y, r.width, 28f), $"허기 {core.FoodFactor:P0}   수면 {core.RestFactor:P0}   무드 {core.MoodFactor:P0}   건강 {core.HealthFactor:P0}");
            y += 28f;
            Widgets.Label(new Rect(0f, y, r.width, 28f), $"현재 생성 {core.DailyProduction:F2}   ·   투자 전 순생성 {core.BiomassDailyRate:+0.00;-0.00;0.00}/일");
            y += 35f;
            core.CapacityBudget = BudgetRow(new Rect(0f, y, r.width, 30f), "최대량 성장", core.CapacityBudget);
            y += 36f;
            core.OrganBudget = BudgetRow(new Rect(0f, y, r.width, 30f), "장기 성장", core.OrganBudget);
            y += 36f;
            Widgets.Label(new Rect(0f, y, r.width - 200f, 28f), $"최소 비축 {core.ReserveFraction:P0} ({core.ReserveAmount:F1})");
            if (Widgets.ButtonText(new Rect(r.width - 192f, y, 62f, 28f), "-5%"))
                core.ReserveFraction = Mathf.Max(0f, core.ReserveFraction - 0.05f);
            if (Widgets.ButtonText(new Rect(r.width - 128f, y, 62f, 28f), "+5%"))
                core.ReserveFraction = Mathf.Min(1f, core.ReserveFraction + 0.05f);
            if (Widgets.ButtonText(new Rect(r.width - 64f, y, 62f, 28f), "0%"))
                core.ReserveFraction = 0f;
            y += 36f;
            var plan = core.ForecastGrowth();
            float days = Gene_AdaptiveCore.ForecastDays;
            float planned = core.BiomassDailyRate - core.CapacityBudget - core.OrganBudget;
            Widgets.Label(new Rect(0f, y, r.width, 28f), $"설정 전부 집행 시 {planned:+0.00;-0.00;0.00}/일   ·   최대량 +1 비용 {Gene_AdaptiveCore.CapacityUnitCost(core.BiomassCapacity):F1}");
            y += 28f;
            Widgets.Label(new Rect(0f, y, r.width, 28f), $"예상 실투자 (일 환산): 최대량 {plan.Capacity / days:F2} / 장기 {plan.Organ / days:F2}");
            y += 28f;
            Widgets.Label(new Rect(0f, y, r.width, 28f), $"재생 제외 예상 저장량 증감: {core.ForecastStockRate(plan):+0.00;-0.00;0.00}/일 환산 (다음 1시간 기준)");
            y += 28f;
            Widgets.Label(new Rect(0f, y, r.width, 28f), $"현재 투자 가능한 장기 적응량 (비용 환산): {core.ReadyOrganCost:F2}");
            y += 28f;
            string actual = core.LastGrowthDays > 0f
                ? $"직전 실제 소비: 최대량 {core.LastCapacitySpent:F3} / 장기 {core.LastOrganSpent:F3} · 보유량 증감 {core.LastStockChange:+0.000;-0.000;0.000}"
                : "직전 실제 소비: 아직 계산 전 (게임 시간 진행 필요)";
            Widgets.Label(new Rect(0f, y, r.width, 28f), actual);
            y += 28f;
            Widgets.Label(new Rect(0f, y, r.width, 54f), "투자량이 순생성보다 많으면 비축분을 사용합니다. 부족하면 두 투자를 비례 축소하며, 적응 부족으로 사용하지 못한 자원은 남깁니다.");
            y += 58f;
            if (Widgets.ButtonText(new Rect(0f, y, r.width, 30f), "투자 중지 (두 투자량 0)"))
            { core.CapacityBudget = 0f; core.OrganBudget = 0f; }
            if (Prefs.DevMode)
            {
                // Separate controls for capacity and stock; no resource costs in developer mode.
                y += 36f;
                float w = (r.width - 8f) / 3f;
                if (Widgets.ButtonText(new Rect(0f, y, w, 28f), "DEV: 최대량 -1000")) core.DebugChangeBiomassCapacity(-1000f);
                if (Widgets.ButtonText(new Rect(w + 4f, y, w, 28f), "DEV: 최대량 +1000")) core.DebugChangeBiomassCapacity(1000f);
                if (Widgets.ButtonText(new Rect(2f * (w + 4f), y, w, 28f), "DEV: 최대량 +5000")) core.DebugChangeBiomassCapacity(5000f);
                y += 32f;
                if (Widgets.ButtonText(new Rect(0f, y, w, 28f), "DEV: 보유량 -1000")) core.DebugChangeBiomass(-1000f);
                if (Widgets.ButtonText(new Rect(w + 4f, y, w, 28f), "DEV: 보유량 +1000")) core.DebugChangeBiomass(1000f);
                if (Widgets.ButtonText(new Rect(2f * (w + 4f), y, w, 28f), "DEV: 최대량까지 충전")) core.DebugChangeBiomass(core.BiomassCapacity - core.Biomass);
                y += 32f;
                float bw = (r.width - 20f) / 6f;
                float[] stages = { 0f, 0.10f, 0.20f, 0.50f, 0.80f, 1f };
                for (int i = 0; i < stages.Length; i++)
                    if (Widgets.ButtonText(new Rect(i * (bw + 4f), y, bw, 28f), "DEV " + stages[i].ToString("P0")))
                        core.DebugSetStability(stages[i]);
            }
        }
    }

}
