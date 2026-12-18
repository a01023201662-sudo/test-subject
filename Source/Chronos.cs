using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed partial class Gene_AdaptiveCore
    {
        private bool chronosRequested;
        private int chronosPaidTicks;
        private float chronosLocalHeat;
        private float chronosSelected = 0f; // zero means maximum unlocked rate
        public float ChronosMaximum
        {
            get
            {
                if (!HasMilestone("Spine", 2)) return 1f;
                if (!HasMilestone("Spine", 3)) return 1.5f;
                if (!HasMilestone("Spine", 4)) return 2f;
                if (HasMilestone("Brain", 4)) return 5f;
                if (HasMilestone("Brain", 3)) return 4f;
                return 3f;
            }
        }
        public float ChronosSelected => chronosSelected <= 1f ? ChronosMaximum : Mathf.Min(chronosSelected, ChronosMaximum);
        public bool ChronosActive => chronosRequested && chronosPaidTicks > 0 && ChronosMaximum > 1f && !pawn.Downed;
        public float ChronosMultiplier => ChronosActive ? ChronosSelected : 1f;
        public float ChronosCost => Mathf.Max(0f, ChronosSelected - 1f) * 0.1f;
        public float ChronosHeatRate => Mathf.Max(0f, ChronosSelected - 1f) * 0.5f;
        private bool HasVanillaHeat => ModsConfig.RoyaltyActive && pawn.psychicEntropy != null && pawn.psychicEntropy.MaxEntropy > 0f;
        public float ChronosHeat => HasVanillaHeat ? pawn.psychicEntropy.EntropyValue : chronosLocalHeat;
        public float ChronosHeatMax => HasVanillaHeat ? pawn.psychicEntropy.MaxEntropy : 100f;
        private bool CanPayChronos => ChronosSelected > 1f && !pawn.Downed && Biomass >= ChronosCost
            && ChronosHeat + ChronosHeatRate <= ChronosHeatMax;
        private void InvalidateChronosStats()
        {
            foreach (var stat in new[] { StatDefOf.MoveSpeed, StatDefOf.AimingDelayFactor, StatDefOf.MeleeCooldownFactor, StatDefOf.RangedCooldownFactor })
                stat.Worker.ClearCacheForThing(pawn);
        }
        private void StopChronos()
        {
            chronosRequested = false;
            chronosPaidTicks = 0;
            InvalidateChronosStats();
        }
        private bool PayChronosSecond()
        {
            if (!CanPayChronos) return false;
            float cost = ChronosCost;
            float heat = ChronosHeatRate;
            if (HasVanillaHeat)
            {
                if (!pawn.psychicEntropy.TryAddEntropy(heat, scale: false, overLimit: true)) return false;
            }
            else chronosLocalHeat = Mathf.Min(100f, chronosLocalHeat + heat);
            return TrySpendBiomass(cost);
        }
        public void ToggleChronos()
        {
            if (chronosRequested) { StopChronos(); return; }
            if (!PayChronosSecond()) return;
            chronosRequested = true;
            chronosPaidTicks = 60;
            InvalidateChronosStats();
        }
        public void SelectChronos(float rate)
        {
            if (chronosRequested) StopChronos();
            chronosSelected = rate <= 1f ? 0f : Mathf.Min(rate, ChronosMaximum);
        }
        private void TickChronos(int delta)
        {
            if (!chronosRequested)
            {
                if (chronosLocalHeat > 0f) chronosLocalHeat = Mathf.Max(0f, chronosLocalHeat - 0.15f * delta / 60f);
                return;
            }
            if (ChronosMaximum <= 1f || pawn.Downed || ChronosHeat >= ChronosHeatMax)
            { StopChronos(); return; }
            chronosPaidTicks -= delta;
            while (chronosPaidTicks <= 0)
            {
                if (!PayChronosSecond()) { StopChronos(); return; }
                chronosPaidTicks += 60;
            }
        }
        private void ExposeChronosData()
        {
            Scribe_Values.Look(ref chronosRequested, "aeChronosRequested", false);
            Scribe_Values.Look(ref chronosPaidTicks, "aeChronosPaidTicks", 0);
            Scribe_Values.Look(ref chronosLocalHeat, "aeChronosLocalHeat", 0f);
            Scribe_Values.Look(ref chronosSelected, "aeChronosSelected", 0f);
        }
        private Gizmo ChronosCommand()
        {
            var cmd = new Command_Action
            {
                defaultLabel = ChronosActive ? $"크로노스 해제 ×{ChronosSelected:F1}" : $"크로노스 ×{ChronosSelected:F1}",
                defaultDesc = $"이동·조준·공격 후 대기 가속. 초당 매스 {ChronosCost:F2}, 신경열 +{ChronosHeatRate:F2}. 현재 열 {ChronosHeat:F1}/{ChronosHeatMax:F1}.",
                icon = ContentFinder<Texture2D>.Get("UI/AdaptiveExperiment/Core", false),
                defaultIconColor = new Color(0.4f, 0.8f, 1f),
                groupable = false,
                action = ToggleChronos
            };
            if (!chronosRequested && !CanPayChronos) cmd.Disable("매스 또는 신경열 여유 부족, 혹은 행동 불능.");
            return cmd;
        }
    }

    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValue), new Type[] { typeof(StatRequest), typeof(bool) })]
    public static class ChronosStats
    {
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        public static void Postfix(StatRequest __0, bool __1, StatDef ___stat, ref float __result)
        {
            if (!__1 || !(__0.Thing is Pawn pawn)) return;
            bool move = ___stat == StatDefOf.MoveSpeed;
            if (!move && ___stat != StatDefOf.AimingDelayFactor && ___stat != StatDefOf.MeleeCooldownFactor
                && ___stat != StatDefOf.RangedCooldownFactor) return;
            var core = Gene_AdaptiveCore.Get(pawn);
            if (core == null) return;
            float rate = core.ChronosMultiplier;
            if (rate <= 1f) return;
            __result = move ? __result * rate : __result / rate;
        }
    }
}
