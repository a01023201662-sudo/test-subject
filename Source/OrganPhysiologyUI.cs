using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed class Dialog_MetabolicMilestones : Window
    {
        private readonly Pawn pawn;
        private Vector2 scroll;
        public override Vector2 InitialSize => new Vector2(660f, 480f);
        public Dialog_MetabolicMilestones(Pawn pawn)
        {
            this.pawn = pawn;
            doCloseX = true; doCloseButton = true; absorbInputAroundWindow = true;
        }
        public override void DoWindowContents(Rect r)
        {
            var core = Gene_AdaptiveCore.Get(pawn);
            if (core == null) return;
            var outer = new Rect(0f, 0f, r.width, Mathf.Max(40f, r.height - 55f));
            var view = new Rect(0f, 0f, outer.width - 18f, 560f);
            Widgets.BeginScrollView(outer, ref scroll, view);
            var list = new Listing_Standard();
            list.Begin(view);
            list.Label($"위 · 최대 허기 ×{core.StomachCapacityFactor:F1}");
            if (pawn.needs?.food != null)
                list.Label($"현재 영양 저장량 {pawn.needs.food.CurLevel:F2}/{pawn.needs.food.MaxLevel:F2}");
            list.Label("125/150/175/200%: 최대치 ×1.5/2/2.5/3. 허기 감소율 자체는 유지.");
            list.GapLine();
            list.Label($"간 150% · 사교용 약물 중독·과다복용 면역: {(core.SoftDrugDefense ? "활성" : "미활성")}");
            list.Label($"간 200% · 강한 약물 중독·과다복용 면역: {(core.HardDrugDefense ? "활성" : "미활성")}");
            list.Label("약물 내성·기존 중독·기타 부작용·루시페륨 의존성은 유지.");
            list.GapLine();
            list.Label($"골격 평균 {core.SkeletonEfficiency:P1} · 골격 최대 HP ×{core.SkeletonHpFactor:F2}");
            list.Label("150%: ×1.25 / 200%: ×1.5. 부위별 저장된 성장의 평균 기준.");
            foreach (var part in pawn.RaceProps.body.AllParts)
            {
                if (part.def.defName != "Skull") continue;
                float baseline = SkeletonHealth.UnscaledMaxHealth(part.def, pawn);
                float expected = SkeletonHealth.EffectiveMaxHealth(part.def, pawn);
                float actual = pawn.health.hediffSet.GetPartHealth(part);
                list.Label($"두개골: 기본 최대 HP {baseline:F2} / 강화 최대 HP {expected:F2}");
                list.Label($"실제 건강 계산 현재 HP {actual:F2} (부상·결손 반영)");
                break;
            }
            if (Prefs.DevMode)
            {
                if (GrowthTheme.ListButton(list,"DEV: 모든 자연 골격 100%")) core.DebugSetSkeleton(1f);
                if (GrowthTheme.ListButton(list,"DEV: 모든 자연 골격 150%")) core.DebugSetSkeleton(1.5f);
                if (GrowthTheme.ListButton(list,"DEV: 모든 자연 골격 200%")) core.DebugSetSkeleton(2f);
            }
            list.End();
            Widgets.EndScrollView();
        }
    }
}
