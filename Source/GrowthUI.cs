using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed class ITab_ExperimentGrowth : ITab
    {
        public ITab_ExperimentGrowth() { size = new Vector2(380f, 255f); labelKey = "AE_GrowthTab"; }
        public override bool IsVisible => Gene_AdaptiveCore.Get(SelPawn) != null;
        protected override void FillTab()
        {
            Pawn p = SelPawn;
            Gene_AdaptiveCore core = Gene_AdaptiveCore.Get(p);
            if (core == null) return;
            Rect r = new Rect(12f, 12f, size.x - 24f, size.y - 24f);
            Listing_Standard list = new Listing_Standard();
            list.Begin(r);
            list.Label("적응형 실패 실험체 · 생존 시험판");
            list.GapLine();
            list.Label("신체 성장: " + p.RaceProps.body.AllParts.Average(part => core.Efficiency(part)).ToString("P0") + " (평균 기본 효율)");
            list.Label("기술: " + (p.skills?.skills.Sum(s => s.Level) ?? 0) + " 레벨 합계");
            list.Label($"바이오매스: {core.Biomass:F1} / {core.BiomassCapacity:F0}");
            list.Label($"대사 상태: {core.MetabolicCondition:P0} · 일일 순변화 {core.BiomassDailyRate:+0.0;-0.0;0.0}");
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
            string[] tabs = { "신체", "기술", "유전자" };
            float w = (inRect.width - 8f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                if (Widgets.ButtonText(new Rect(i * (w + 4f), 42f, w, 34f), (tab == i ? "● " : "") + tabs[i]))
                { tab = i; scroll = Vector2.zero; }
            }
            Rect body = new Rect(0f, 90f, inRect.width, inRect.height - 145f);
            if (tab == 0) DrawBody(body, core);
            else if (tab == 1) DrawSkills(body, core);
            else DrawGenes(body, core);
        }
        private void DrawBody(Rect r, Gene_AdaptiveCore core)
        {
            Widgets.Label(new Rect(r.x, r.y, r.width, 30f), "장기별 성장 효율 · 최종 신체 능력에 계통 평균을 1회 반영");
            float top = 36f;
            if (Prefs.DevMode)
            {
                if (Widgets.ButtonText(new Rect(r.x, r.y + top, r.width, 30f), core.BypassPhysiology ? "DEV: 생체 효율 보정 다시 적용" : "DEV: 생체 효율 보정 임시 해제"))
                { core.BypassPhysiology = !core.BypassPhysiology; core.Refresh(); }
                top += 36f;
                Widgets.Label(new Rect(r.x, r.y + top, r.width, 30f), "DEV: 각 자연 부위의 - / + 버튼으로 10%p 조정");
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
                string state = missing ? "결손" : !natural ? "의체" : core.Efficiency(part).ToString("P0");
                float controls = Prefs.DevMode ? 96f : 0f;
                float labelWidth = row.width - controls - 80f;
                Widgets.Label(new Rect(6f, row.y, labelWidth - 6f, 26f), part.LabelCap);
                Widgets.Label(new Rect(labelWidth, row.y, 76f, 26f), state);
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
            list.Label($"일일 순변화 (현재 상태 기준): {core.BiomassDailyRate:+0.0;-0.0;0.0}");
            list.Label("시험판: 재생·성장 소비 및 보유량에 따른 능력 보정은 미활성");
            if (Prefs.DevMode)
            {
                if (list.ButtonText("DEV: 바이오매스 +20")) core.DebugChangeBiomass(20f);
                if (list.ButtonText("DEV: 바이오매스 -20")) core.DebugChangeBiomass(-20f);
            }
            list.Label("외부 유전자 제어 / 각성 / 초월 인자는 후속 단계에서 구현합니다.");
            list.End();
        }
    }
}
