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
            Widgets.Label(new Rect(0f, 218f, r.width, 28f), "강제재생: " + (core.ForceRegenerationUnlocked ? "해금 · 아래 대상별 즉시 복원" : "잠김 (심장 200%)") + " · 일반 강제재생 쿨다운 없음");
            Widgets.Label(new Rect(0f, 246f, r.width, 28f), "비상재생: " + core.EmergencyStatus);
            Widgets.Label(new Rect(0f, 274f, r.width, 28f), "비상: 매스 전량·허기 소모 → 60초(1배속) 과충전 → 5일 대사위기 / 15일 대기");
            var injuries = pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(core.CanHealInjury).ToList();
            var missing = pawn.health.hediffSet.GetMissingPartsCommonAncestors().Select(h => h.Part).Where(core.CanRestoreMissing).ToList();
            var outer = new Rect(0f, 306f, r.width, Mathf.Max(30f, r.height - 361f));
            var view = new Rect(0f, 0f, outer.width - 18f, Mathf.Max(32f, (injuries.Count + missing.Count) * 34f + 4f));
            Widgets.BeginScrollView(outer, ref scroll, view);
            int i = 0;
            foreach (var injury in injuries)
            {
                float y = i++ * 34f;
                float cost = injury.Severity * core.InjuryUnitCost(injury);
                Widgets.Label(new Rect(0f, y, view.width - 148f, 30f), $"{injury.Part.LabelCap} · {injury.Label} ({injury.Severity:F1} HP) · {cost:F1}");
                if (core.ForceRegenerationUnlocked && core.Biomass >= cost &&
                    Widgets.ButtonText(new Rect(view.width - 142f, y, 140f, 30f), "즉시 회복"))
                { core.ForceHeal(injury); break; }
                if (core.CanEmergency(cost) &&
                    Widgets.ButtonText(new Rect(view.width - 142f, y, 140f, 30f), "비상재생"))
                {
                    var target = injury;
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "바이오매스를 전량 소모하고 해당 상처를 회복합니다. 허기 고갈, 60초 과충전 후 5일 대사위기, 15일 비상재생 제한이 발생합니다. 실행하시겠습니까?",
                        () => core.EmergencyHeal(target), true));
                    break;
                }
            }
            foreach (var part in missing)
            {
                float y = i++ * 34f;
                float cost = core.MissingRemainingCost(part);
                Widgets.Label(new Rect(0f, y, view.width - 148f, 30f), $"{part.LabelCap} · 결손 · {cost:F1}");
                if (core.ForceRegenerationUnlocked && core.Biomass >= cost &&
                    Widgets.ButtonText(new Rect(view.width - 142f, y, 140f, 30f), "즉시 복원"))
                { core.ForceRestore(part); break; }
                if (core.CanEmergency(cost) &&
                    Widgets.ButtonText(new Rect(view.width - 142f, y, 140f, 30f), "비상복원"))
                {
                    var target = part;
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "바이오매스를 전량 소모하고 해당 결손을 복원합니다. 허기 고갈, 60초 과충전 후 5일 대사위기, 15일 비상재생 제한이 발생합니다. 실행하시겠습니까?",
                        () => core.EmergencyRestore(target), true));
                    break;
                }
            }
            if (i == 0) Widgets.Label(new Rect(0f, 0f, view.width, 30f), "현재 단계에서 재생 가능한 손상 없음");
            Widgets.EndScrollView();
        }
    }
}
