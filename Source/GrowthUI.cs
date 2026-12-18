using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed class ITab_ExperimentGrowth : ITab
    {
        public ITab_ExperimentGrowth() { size = new Vector2(380f, 340f); labelKey = "AE_GrowthTab"; }
        public override bool IsVisible => Gene_AdaptiveCore.Get(SelPawn) != null;
        protected override void FillTab()
        {
            Pawn p = SelPawn;
            Gene_AdaptiveCore core = Gene_AdaptiveCore.Get(p);
            if (core == null) return;
            Rect r = new Rect(12f, 12f, size.x - 24f, size.y - 24f);
            Listing_Standard list = new Listing_Standard();
            list.Begin(r);
            list.Label("적응형 실패 실험체 · 조직재생 시험판");
            list.GapLine();
            list.Label("신체 성장: " + core.AverageGrowthEfficiency.ToString("P0") + " (평균 기본 효율)");
            list.Label("기술: " + (p.skills?.skills.Sum(s => s.Level) ?? 0) + " 레벨 합계");
            list.Label($"바이오매스: {core.Biomass:F1} / {core.BiomassCapacity:F0}");
            var plan = core.ForecastGrowth();
            list.Label($"투자 전 순생성: {core.BiomassDailyRate:+0.00;-0.00;0.00}/일");
            list.Label($"재생 제외 예상 증감: {core.ForecastStockRate(plan):+0.00;-0.00;0.00}/일 환산");
            list.Label($"일일 투자 설정: 저장량 {core.CapacityBudget:F1} / 장기 {core.OrganBudget:F1}");
            if (core.EmergencyOvercharge || core.MetabolicCrisis) list.Label(core.EmergencyStatus);
            if (list.ButtonText("상세 성장 정보")) Find.WindowStack.Add(new Dialog_ExperimentGrowth(p));
            list.End();
        }
    }

    public sealed class Dialog_ExperimentGrowth : Window
    {
        private readonly Pawn pawn;
        private int tab;
        private Vector2 scroll;
        public override Vector2 InitialSize => new Vector2(840f, 680f);
        public Dialog_ExperimentGrowth(Pawn pawn)
        {
            this.pawn = pawn;
            doCloseX = true; doCloseButton = true; absorbInputAroundWindow = true;
        }
        public override void DoWindowContents(Rect inRect)
        {
            Gene_AdaptiveCore core = Gene_AdaptiveCore.Get(pawn);
            if (core == null) { Widgets.Label(inRect, "활성 생체 핵이 없습니다."); return; }
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 36f), pawn.LabelShortCap + " · 성장 정보");
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(0f, 36f, inRect.width - 190f, 30f), $"바이오매스 {core.Biomass:F1} / {core.BiomassCapacity:F1}  · 증감 {core.ForecastStockRate(core.ForecastGrowth()):+0.0;-0.0;0.0}/일");
            if (Widgets.ButtonText(new Rect(inRect.width - 184f, 36f, 184f, 30f), "바이오매스 투자 설정"))
                Find.WindowStack.Add(new Dialog_BiomassAllocation(pawn));
            string[] tabs = { "신체", "기술", "유전자" };
            float w = (inRect.width - 8f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                if (Widgets.ButtonText(new Rect(i * (w + 4f), 72f, w, 34f), (tab == i ? "● " : "") + tabs[i]))
                { tab = i; scroll = Vector2.zero; }
            }
            Rect body = new Rect(0f, 116f, inRect.width, inRect.height - 171f);
            if (tab == 0) DrawBody(body, core);
            else if (tab == 1) DrawSkills(body, core);
            else DrawGenes(body, core);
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
            Widgets.Label(new Rect(r.x, r.y, r.width, 25f), "신체 구역 선택");
            RegionButton(new Rect(r.x, r.y + 28f, r.width, 28f), 0, "전체 기관");
            float center = r.x + r.width / 2f;
            // Schematic paper doll: independent of external textures or health-tab patches.
            RegionButton(new Rect(center - 50f, r.y + 66f, 100f, 43f), 1, "머리·감각");
            RegionButton(new Rect(center - 47f, r.y + 115f, 94f, 48f), 3, "몸통·골격");
            RegionButton(new Rect(r.x, r.y + 115f, 40f, 86f), 4, "팔");
            RegionButton(new Rect(r.xMax - 40f, r.y + 115f, 40f, 86f), 4, "팔");
            RegionButton(new Rect(center - 47f, r.y + 166f, 94f, 48f), 2, "내장");
            RegionButton(new Rect(center - 47f, r.y + 220f, 45f, 63f), 5, "다리");
            RegionButton(new Rect(center + 2f, r.y + 220f, 45f, 63f), 5, "다리");
            RegionButton(new Rect(r.x, r.y + 291f, r.width, 29f), 6, "피부 · 전신 조직");
            Widgets.Label(new Rect(r.x, r.y + 324f, r.width, 46f), "구역 클릭 → 기관 목록\nP 0: 성장 중지");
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
            if (Widgets.ButtonText(new Rect(x, y, width, 28f), "기관 특수 효과 확인"))
                Find.WindowStack.Add(new Dialog_OrganMilestones(pawn));
            y += 33f;
            if (Widgets.ButtonText(new Rect(x, y, width, 28f), "심장 · 조직재생 관리"))
                Find.WindowStack.Add(new Dialog_Regeneration(pawn));
            y += 33f;
            if (Prefs.DevMode)
            {
                if (Widgets.ButtonText(new Rect(x, y, width, 28f), core.BypassPhysiology ? "DEV: 생체 효율 다시 적용" : "DEV: 생체 효율 보정 해제"))
                { core.BypassPhysiology = !core.BypassPhysiology; core.Refresh(); }
                y += 33f;
            }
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
        private void DrawSkills(Rect r, Gene_AdaptiveCore core)
        {
            Listing_Standard list = new Listing_Standard(); list.Begin(r);
            list.Label("현재 기술 · 바닐라 레벨 표시 (30레벨 확장은 후속 단계)");
            foreach (SkillRecord s in pawn.skills.skills) list.Label(s.def.label + "  Lv. " + s.Level);
            list.GapLine();
            list.Label("별자리: 미활성 · 5레벨당 1P 예정 / 사용 포인트 " + core.InvestedPoints);
            list.End();
        }
        private void DrawGenes(Rect r, Gene_AdaptiveCore core)
        {
            Listing_Standard list = new Listing_Standard(); list.Begin(r);
            list.Label("적응형 생체 핵: 활성");
            list.Label("융합 유전자: " + core.FusionGenes.Count + " / 슬롯 시스템 미활성");
            list.GapLine();
            list.Label($"바이오매스: {core.Biomass:F1} / {core.BiomassCapacity:F0}");
            list.Label($"대사 상태: {core.MetabolicCondition:P0}");
            list.Label($"투자 전 순생성: {core.BiomassDailyRate:+0.00;-0.00;0.00}/일");
            list.Label($"투자 후 예상 증감: {core.ForecastStockRate(core.ForecastGrowth()):+0.00;-0.00;0.00}/일 환산");
            list.Label($"매스 안정도 {core.Stability:P1} · {core.StabilityStatus} · 능력 배율 ×{core.StabilityFactor:F2}");
            if (Prefs.DevMode)
            {
                if (list.ButtonText("DEV: 바이오매스 +20")) core.DebugChangeBiomass(20f);
                if (list.ButtonText("DEV: 바이오매스 -20")) core.DebugChangeBiomass(-20f);
            }
            list.Label("외부 유전자 제어 / 각성 / 초월 인자는 후속 단계에서 구현합니다.");
            list.End();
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
