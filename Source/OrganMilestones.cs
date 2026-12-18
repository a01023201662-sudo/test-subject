using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    // Milestones are derived from the actual purchased efficiency, not the adaptation potential.
    // No duplicate permanent unlocks or save migration are needed.
    public sealed partial class Gene_AdaptiveCore
    {
        public int OrganTier(BodyPartRecord part)
        {
            if (!NaturalAvailable(part)) return 0;
            float value = Efficiency(part);
            return value >= 2f - 0.00001f ? 4 : value >= 1.75f - 0.00001f ? 3 : value >= 1.5f - 0.00001f ? 2 : value >= 1.25f - 0.00001f ? 1 : 0;
        }

        public bool MilestonesEnabled => !BypassPhysiology && !AwaitingFirstSpawn
            && !StartingGeneration.InProgress && pawn != null && pawn.health != null && !pawn.Dead;

        // One surviving mature eye is enough for darkness adaptation. For systemic
        // protections use every natural instance; a missing/prosthetic instance
        // does not contribute a growth milestone.
        public bool HasMilestone(string name, int tier, bool requireAll = false)
        {
            if (!MilestonesEnabled) return false;
            bool found = false;
            foreach (var part in pawn.RaceProps.body.AllParts)
            {
                if (part.def.defName != name) continue;
                bool mature = OrganTier(part) >= tier;
                if (requireAll && !mature) return false;
                if (mature) found = true;
            }
            return found;
        }

        public int SkinTier => SkinEfficiency >= 2f - 0.00001f ? 4 : SkinEfficiency >= 1.75f - 0.00001f ? 3 : SkinEfficiency >= 1.5f - 0.00001f ? 2 : SkinEfficiency >= 1.25f - 0.00001f ? 1 : 0;
        public float SkinTemperatureBonus => MilestonesEnabled && SkinTier >= 2 ? 10f : 0f;
        public float SkinFlammabilityFactor => !MilestonesEnabled ? 1f : SkinTier >= 4 ? 0.25f : SkinTier >= 3 ? 0.5f : 1f;
        public bool DarknessAdapted => HasMilestone("Eye", 2);

        // Only the named chronic conditions are prevented, through the game's
        // normal gene-based hediff-giver path. No infection or injury immunity.
        public bool PreventsChronicCondition(string defName)
        {
            switch (defName)
            {
                case "Asthma": return HasMilestone("Lung", 4, true);
                case "BadBack": return HasMilestone("Spine", 4, true);
                case "Cataract": return HasMilestone("Eye", 4, true);
                case "HearingLoss": return HasMilestone("Ear", 4, true);
                case "Dementia": case "Alzheimers": return HasMilestone("Brain", 4, true);
                case "ArteryBlockage": return HasMilestone("Heart", 4, true);
                default: return false;
            }
        }
    }

    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValue), new Type[] { typeof(StatRequest), typeof(bool) })]
    public static class MilestoneStats
    {
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        public static void Postfix(StatRequest __0, bool __1, StatDef ___stat, ref float __result)
        {
            if (!__1 || ___stat == null || !(__0.Thing is Pawn pawn)) return;
            // Avoid any extra work on unrelated stats.
            if (___stat != StatDefOf.ComfyTemperatureMin && ___stat != StatDefOf.ComfyTemperatureMax
                && ___stat != StatDefOf.Flammability) return;
            var core = Gene_AdaptiveCore.Get(pawn);
            if (core == null || !core.MilestonesEnabled) return;
            if (___stat == StatDefOf.ComfyTemperatureMin) __result -= core.SkinTemperatureBonus;
            else if (___stat == StatDefOf.ComfyTemperatureMax) __result += core.SkinTemperatureBonus;
            else __result *= core.SkinFlammabilityFactor;
        }
    }

    [HarmonyPatch(typeof(Pawn_GeneTracker), "get_AffectedByDarkness")]
    public static class MilestoneDarkness
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn_GeneTracker __instance, ref bool __result)
        {
            if (__result && Gene_AdaptiveCore.Get(__instance.pawn)?.DarknessAdapted == true)
                __result = false;
        }
    }

    [HarmonyPatch(typeof(Pawn_GeneTracker), nameof(Pawn_GeneTracker.HediffGiversCanGive))]
    public static class MilestoneChronicConditions
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn_GeneTracker __instance, HediffDef __0, ref bool __result)
        {
            if (__result && __0 != null && Gene_AdaptiveCore.Get(__instance.pawn)?.PreventsChronicCondition(__0.defName) == true)
                __result = false;
        }
    }
}
