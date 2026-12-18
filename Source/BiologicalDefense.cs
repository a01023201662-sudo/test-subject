using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AdaptiveExperiment
{
    public sealed partial class Gene_AdaptiveCore
    {
        // Provisional requirements until skeleton/blood tissue progression is implemented.
        public bool MechaniteDefense => HasMilestone("Liver", 3, true) && HasMilestone("Kidney", 3, true);
        public bool MetalhorrorDefense => HasMilestone("Liver", 4, true) && HasMilestone("Kidney", 4, true)
            && HasMilestone("Heart", 4, true) && HasMilestone("Brain", 4, true);

        public bool PreventsSpecialInvasion(string name)
        {
            switch (name)
            {
                case "SensoryMechanites": case "FibrousMechanites": return MechaniteDefense;
                case "MetalhorrorImplant": return MetalhorrorDefense;
                default: return false;
            }
        }
        public bool PreventsNewCondition(string name)
            => PreventsChronicCondition(name) || PreventsSpecialInvasion(name);
    }

    // Prevent the actual addition as well as the usual hediff-giver path. Existing
    // conditions are intentionally not removed, and nothing outside the whitelist is blocked.
    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.AddHediff),
        new Type[] { typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult) })]
    public static class DefenseNewHediff
    {
        public static bool Prefix(Hediff __0, Pawn ___pawn)
            => __0?.def == null || Gene_AdaptiveCore.Get(___pawn)?.PreventsNewCondition(__0.def.defName) != true;
    }

    [HarmonyPatch(typeof(ImmunityHandler), nameof(ImmunityHandler.DiseaseContractChanceFactor))]
    public static class DefenseDiseaseChance
    {
        public static void Postfix(ImmunityHandler __instance, HediffDef __0, ref float __result)
        {
            if (__0 != null && Gene_AdaptiveCore.Get(__instance.pawn)?.PreventsNewCondition(__0.defName) == true)
                __result = 0f;
        }
    }

    // Infect() first calls CanBeInfected(), so the normal Anomaly infection path
    // never creates an unattached implant or sends an infection notification.
    [HarmonyPatch(typeof(MetalhorrorUtility), nameof(MetalhorrorUtility.CanBeInfected))]
    public static class DefenseMetalhorror
    {
        public static void Postfix(Pawn __0, ref bool __result)
        {
            if (__result && Gene_AdaptiveCore.Get(__0)?.MetalhorrorDefense == true) __result = false;
        }
    }
}
