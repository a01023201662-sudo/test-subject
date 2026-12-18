using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed class Dialog_Regeneration : Window
    {
        private readonly Pawn pawn;
        private Vector2 scroll;
        public override Vector2 InitialSize => new Vector2(780f, 680f);
        public Dialog_Regeneration(Pawn pawn)
        {
            this.pawn = pawn;
            doCloseX = true; doCloseButton = true; absorbInputAroundWindow = true;
        }
        public override void DoWindowContents(Rect r)
        {
            var core = Gene_AdaptiveCore.Get(pawn);
            if (core == null) return;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, r.width, 36f), "심장 · 조직재생");
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(0f, 38f, r.width, 28f), $"바이오매스 {core.Biomass:F2}/{core.BiomassCapacity:F1} · 자연 회복 배율 {core.HeartHealingFactor:P0}");
            Widgets.Label(new Rect(0f, 66f, r.width, 28f), $"125% 조직재생 / 150% 소결손 / 175% 사지·내장 / 200% 강제재생");
            if (Widgets.ButtonText(new Rect(0f, 98f, r.width, 32f), !core.RegenerationUnlocked ? "조직재생 잠김 (심장 125%)" :
                core.RegenerationRequested ? "조직재생 중지" : "조직재생 활성화") && core.RegenerationUnlocked)
                core.RegenerationRequested = !core.RegenerationRequested;
            Widgets.Label(new Rect(0f, 134f, r.width, 28f), $"재생 {(core.RegenerationActive ? "활성" : "비활성")} · 허기 ×2, 수면 감소 ×2.5, 면역 획득 ×0.5 (활성 중)");
            Widgets.Label(new Rect(0f, 162f, r.width, 28f), $"유지비 2/일 + 실제 조직 복구 최대 12/일 · 직전 재생 소비 {core.LastRegenerationSpent:F3}");
            Widgets.Label(new Rect(0f, 190f, r.width, 28f), "결손 재생 진행: " + core.RebuildStatus);
            var injuries = core.RegenerableInjuries();
            var missing = core.RegenerableMissingParts();
            float cost = core.FullRegenerationCost;
            Widgets.Label(new Rect(0f, 218f, r.width, 28f), $"전신 재생 필요 매스 {cost:F2} · 상처 {injuries.Count} / 결손 {missing.Count}");
            Widgets.Label(new Rect(0f, 246f, r.width, 28f), "과충전: " + core.EmergencyStatus);
            if (Widgets.ButtonText(new Rect(0f, 278f, r.width * 0.49f, 32f), "강제재생 (전신) " + cost.ToString("F1")) &&
                core.ForceRegenerationUnlocked && core.Biomass >= cost)
                core.ForceRegenerateAll();
            if (Widgets.ButtonText(new Rect(r.width * 0.51f, 278f, r.width * 0.49f, 32f), "과충전 (전량 소모)") && core.EmergencyReady)
                core.ConfirmOvercharge();
            Widgets.Label(new Rect(0f, 314f, r.width, 46f),
                "강제재생: 비용 충족 시 전신 즉시 복원. 과충전: 매스 무관, 60초 뒤 허기 고갈·영양실조 및 5일 대사위기.");
            var outer = new Rect(0f, 364f, r.width, Mathf.Max(30f, r.height - 419f));
            var view = new Rect(0f, 0f, outer.width - 18f, Mathf.Max(32f, (injuries.Count + missing.Count) * 34f + 4f));
            Widgets.BeginScrollView(outer, ref scroll, view);
            int i = 0;
            foreach (var injury in injuries)
            {
                float y = i++ * 34f;
                float partCost = injury.Severity * core.InjuryUnitCost(injury);
                Widgets.Label(new Rect(0f, y, view.width, 30f), $"{injury.Part.LabelCap} · {injury.Label} ({injury.Severity:F1} HP) · {partCost:F1}");
            }
            foreach (var part in missing)
            {
                float y = i++ * 34f;
                Widgets.Label(new Rect(0f, y, view.width, 30f), $"{part.LabelCap} · 결손 · {core.MissingRemainingCost(part):F1}");
            }
            if (i == 0) Widgets.Label(new Rect(0f, 0f, view.width, 30f), "현재 단계에서 재생 가능한 손상 없음");
            Widgets.EndScrollView();
        }
    }
}
