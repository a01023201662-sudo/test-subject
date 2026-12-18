using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed partial class Gene_AdaptiveCore
    {
        private float lastStabilityFactor = -1f;
        public float StabilityFactor
        {
            get
            {
                if (!MilestonesEnabled) return 1f;
                float s = Stability;
                if (s >= 0.9f) return 1.10f;
                if (s >= 0.75f) return 1.05f;
                if (s >= 0.30f) return 1f;
                if (s >= 0.15f) return 0.95f;
                if (s >= 0.05f) return 0.90f;
                return 0.80f;
            }
        }
        public string StabilityStatus => StabilityFactor > 1.075f ? "최적" :
            StabilityFactor > 1.025f ? "안정" : StabilityFactor >= 0.975f ? "보통" :
            StabilityFactor >= 0.925f ? "저하" : StabilityFactor >= 0.85f ? "불안정" : "고갈";

        private void RefreshStabilityStats()
        {
            if (pawn == null || pawn.health == null) return;
            float factor = StabilityFactor;
            if (Mathf.Approximately(lastStabilityFactor, factor)) return;
            lastStabilityFactor = factor;
            StatDefOf.MoveSpeed.Worker.ClearCacheForThing(pawn);
            StatDefOf.WorkSpeedGlobal.Worker.ClearCacheForThing(pawn);
            StatDefOf.InjuryHealingFactor.Worker.ClearCacheForThing(pawn);
        }

        public void DebugSetStability(float fraction)
        {
            if (!Prefs.DevMode) return;
            InitializeBiomass();
            Biomass = Mathf.Clamp(StabilityReference * Mathf.Clamp01(fraction), 0f, BiomassCapacity);
            RefreshStabilityStats();
        }
    }

    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValue), new Type[] { typeof(StatRequest), typeof(bool) })]
    public static class BiomassStabilityStats
    {
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        public static void Postfix(StatRequest __0, bool __1, StatDef ___stat, ref float __result)
        {
            if (!__1 || !(__0.Thing is Pawn pawn)) return;
            if (___stat != StatDefOf.MoveSpeed && ___stat != StatDefOf.WorkSpeedGlobal && ___stat != StatDefOf.InjuryHealingFactor) return;
            var core = Gene_AdaptiveCore.Get(pawn);
            if (core != null) __result *= core.StabilityFactor;
        }
    }
}
