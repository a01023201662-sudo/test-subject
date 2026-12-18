using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed class ITab_ExperimentGrowth : ITab
    {
        public ITab_ExperimentGrowth() { size = new Vector2(380f, 310f); labelKey = "AE_GrowthTab"; }
        public override bool IsVisible => Gene_AdaptiveCore.Get(SelPawn) != null;
        protected override void FillTab()
        {
            Pawn p = SelPawn;
            Gene_AdaptiveCore core = Gene_AdaptiveCore.Get(p);
            if (core == null) return;
            Rect r = new Rect(12f, 12f, size.x - 24f, size.y - 24f);
            Listing_Standard list = new Listing_Standard();
            list.Begin(r);
            list.Label("적응형 실패 실험체 · 기관 해금 시험판");
            list.GapLine();
            list.Label("신체 성장: " + p.RaceProps.body.AllParts.Average(part => core.Efficiency(part)).ToString("P0") + " (평균 기본 효율)");
            list.Label("기술: " + (p.skills?.skills.Sum(s => s.Level) ?? 0) + " 레벨 합계");
            list.Label($"바이오매스: {core.Biomass:F1} / {core.BiomassCapacity:F0}");
            var plan = core.ForecastGrowth();
            list.Label($"투자 전 순생성: {core.BiomassDailyRate:+0.00;-0.00;0.00}/일");
            list.Label($"투자 후 예상 증감: {core.ForecastStockRate(plan):+0.00;-0.00;0.00}/일 환산");
            list.Label($"일일 투자 설정: 저장량 {core.CapacityBudget:F1} / 장기 {core.OrganBudget:F1}");
            if (list.ButtonText("상세 성장 정보")) Find.WindowStack.Add(new Dialog_ExperimentGrowth(p));
            list.End();
        }
    }

    public sealed class Dialog_ExperimentGrowth : Window
    {
        private readonly Pawn pawn;
        private int tab;
        private Vector2 scroll;
        public override Vector2 InitialSize => new Vector2(720f, 640f);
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
        private void DrawBody(Rect r, Gene_AdaptiveCore core)
        {
            Widgets.Label(new Rect(r.x, r.y, r.width, 30f), "현재 효율 / 적응 한계 · 단계 I~IV (125/150/175/200%)");
            if (Widgets.ButtonText(new Rect(r.x, r.y + 32f, r.width, 28f), "기관 특수 효과 확인"))
                Find.WindowStack.Add(new Dialog_OrganMilestones(pawn));
            float top = 66f;
            if (Prefs.DevMode)
            {
                if (Widgets.ButtonText(new Rect(r.x, r.y + top, r.width, 30f), core.BypassPhysiology ? "DEV: 생체 효율 보정 다시 적용" : "DEV: 생체 효율 보정 임시 해제"))
                { core.BypassPhysiology = !core.BypassPhysiology; core.Refresh(); }
                top += 36f;
                Widgets.Label(new Rect(r.x, r.y + top, r.width, 30f), "DEV: 효율 ±10%p / 적응 한계는 실제 행동으로 축적");
                top += 32f;
            }
            var parts = pawn.RaceProps.body.AllParts;
            Rect outer = new Rect(r.x, r.y + top, r.width, Mathf.Max(20f, r.height - top));
            Rect view = new Rect(0f, 0f, outer.width - 18f, parts.Count * 28f + 4f);
            Widgets.BeginScrollView(outer, ref scroll, view);
            for (int i = 0; i < parts.Count; i++)
            {
                BodyPartRecord part = parts[i];
                Rect row = new Rect(0f, i * 28f, view.width, 26f);
                bool missing = pawn.health.hediffSet.PartIsMissing(part);
                bool natural = PartEfficiency.IsNatural(pawn.health.hediffSet, part);
                string state = missing ? "결손" : !natural ? "의체" : $"{core.Efficiency(part):P2} / {core.Potential(part):P2}";
                float controls = Prefs.DevMode ? 96f : 0f;
                float labelWidth = row.width - controls - 225f;
                Widgets.Label(new Rect(6f, row.y, labelWidth - 6f, 26f), part.LabelCap + (core.OrganTier(part) > 0 ? " [" + core.OrganTier(part) + "단계]" : ""));
                Widgets.Label(new Rect(labelWidth, row.y, 160f, 26f), state);
                if (!missing && natural && Widgets.ButtonText(new Rect(row.width - controls - 60f, row.y, 56f, 24f), "P " + core.Priority(part)))
                    core.SetPriority(part, (core.Priority(part) + 1) % 5);
                if (Prefs.DevMode && !missing && natural)
                {
                    if (Widgets.ButtonText(new Rect(row.width - 94f, row.y, 44f, 24f), "-10"))
                        core.DebugSet(part, core.Efficiency(part) - 0.1f);
                    if (Widgets.ButtonText(new Rect(row.width - 46f, row.y, 44f, 24f), "+10"))
                        core.DebugSet(part, core.Efficiency(part) + 0.1f);
                }
            }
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
            list.Label("재생·각성 및 안정도 능력 보정은 후속 단계에서 활성화");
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
        public override Vector2 InitialSize => new Vector2(620f, 480f);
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
            list.GapLine();
            list.Label($"피부 150% · 적정 온도 범위 ±10도 : {(core.SkinTemperatureBonus > 0f ? "활성" : "미활성")}");
            list.Label($"피부 175/200% · 가연성 배율 : {core.SkinFlammabilityFactor:P0}");
            list.Label($"눈 150% · 유전자 기반 어둠 적응 : {(core.DarknessAdapted ? "활성" : "미활성")}");
            list.Label("기관 200% · 다음 만성질환의 일반 발생 예방");
            foreach (string name in new[] { "Asthma", "BadBack", "Cataract", "HearingLoss", "Dementia", "Alzheimers", "ArteryBlockage" })
            {
                var def = DefDatabase<HediffDef>.GetNamedSilentFail(name);
                if (def != null)
                    list.Label(def.label + " : " + (core.PreventsChronicCondition(name) ? "활성" : "미활성"));
            }
            list.GapLine();
            list.Label("기존 질환 제거, 감염 면역, 예지안, 크로노스, 재생은 미구현.");
            list.End();
        }
    }
    public sealed class Dialog_BiomassAllocation : Window
    {
        private readonly Pawn pawn;
        public override Vector2 InitialSize => new Vector2(690f, 690f);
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
            Widgets.Label(new Rect(0f, y, r.width, 28f), $"투자 후 예상 저장량 증감: {core.ForecastStockRate(plan):+0.00;-0.00;0.00}/일 환산 (다음 1시간 기준)");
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
        }
    }

}
