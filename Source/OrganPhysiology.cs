using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed partial class Gene_AdaptiveCore
    {
        public float StomachCapacityFactor
        {
            get
            {
                if (HasMilestone("Stomach", 4)) return 3f;
                if (HasMilestone("Stomach", 3)) return 2.5f;
                if (HasMilestone("Stomach", 2)) return 2f;
                if (HasMilestone("Stomach", 1)) return 1.5f;
                return 1f;
            }
        }
        public bool SoftDrugDefense => HasMilestone("Liver", 2, true);
        public bool HardDrugDefense => HasMilestone("Liver", 4, true);

        public bool ProtectsDrug(CompDrug drug)
        {
            if (drug?.parent?.def?.ingestible == null) return false;
            if (string.Equals(drug.parent.def.defName, "Luciferium", StringComparison.OrdinalIgnoreCase)
                || string.Equals(drug.Props.chemical?.defName, "Luciferium", StringComparison.OrdinalIgnoreCase)) return false;
            switch (drug.parent.def.ingestible.drugCategory)
            {
                case DrugCategory.Social: return SoftDrugDefense;
                case DrugCategory.Hard: return HardDrugDefense;
                default: return false;
            }
        }

        // All skeletal parts share the bonus from their collective stored growth.
        // The underlying per-part growth, priorities and saved indices are unchanged.
        public static bool IsSkeletalPart(BodyPartDef def)
        {
            if (def == null) return false;
            switch (def.defName)
            {
                case "Skull": case "Jaw": case "Spine": case "Rib": case "Ribs":
                case "Sternum": case "Clavicle": case "Scapula": case "Pelvis":
                case "Humerus": case "Radius": case "Ulna": case "Femur": case "Tibia":
                case "Fibula": case "Patella": case "Carpal": case "Metacarpal":
                case "Tarsal": case "Metatarsal": case "Phalanx": return true;
                default: return def.IsSolidInDefinition_Debug && def.defName.EndsWith("Bone", StringComparison.OrdinalIgnoreCase);
            }
        }
        public float SkeletonEfficiency
        {
            get
            {
                float sum = 0f; int count = 0;
                foreach (var p in pawn.RaceProps.body.AllParts)
                {
                    if (!IsSkeletalPart(p.def)) continue;
                    sum += Efficiency(p); count++;
                }
                return count > 0 ? sum / count : InitialEfficiency;
            }
        }
        public float SkeletonHpFactor
        {
            get
            {
                if (!MilestonesEnabled) return 1f;
                float eff = SkeletonEfficiency;
                return eff >= 2f - 0.00001f ? 1.5f : eff >= 1.5f - 0.00001f ? 1.25f : 1f;
            }
        }
        public void DebugSetSkeleton(float efficiency)
        {
            if (!Prefs.DevMode) return;
            foreach (var p in pawn.RaceProps.body.AllParts)
                if (IsSkeletalPart(p.def) && NaturalAvailable(p)) DebugSet(p, efficiency);
        }
    }

    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValue), new Type[] { typeof(StatRequest), typeof(bool) })]
    public static class StomachCapacity
    {
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        public static void Postfix(StatRequest __0, bool __1, StatDef ___stat, ref float __result)
        {
            if (!__1 || ___stat != StatDefOf.MaxNutrition || !(__0.Thing is Pawn pawn)) return;
            var core = Gene_AdaptiveCore.Get(pawn);
            if (core != null) __result *= core.StomachCapacityFactor;
        }
    }

    [HarmonyPatch(typeof(BodyPartDef), nameof(BodyPartDef.GetMaxHealth))]
    public static class SkeletonHealth
    {
        [ThreadStatic] private static int unscaledDepth;

        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        public static void Postfix(BodyPartDef __instance, Pawn __0, ref float __result)
        {
            if (unscaledDepth != 0 || !Gene_AdaptiveCore.IsSkeletalPart(__instance)) return;
            var core = Gene_AdaptiveCore.Get(__0);
            if (core != null) __result *= core.SkeletonHpFactor;
        }

        // Preserve vanilla life-stage scaling and other mods' HP patches, without applying
        // our own postfix twice when the original small method has not been inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float UnscaledMaxHealth(BodyPartDef def, Pawn pawn)
        {
            unscaledDepth++;
            try { return def.GetMaxHealth(pawn); }
            finally { unscaledDepth--; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float EffectiveMaxHealth(BodyPartDef def, Pawn pawn)
        {
            float hp = UnscaledMaxHealth(def, pawn);
            if (!Gene_AdaptiveCore.IsSkeletalPart(def)) return hp;
            return hp * (Gene_AdaptiveCore.Get(pawn)?.SkeletonHpFactor ?? 1f);
        }

    }

    [HarmonyPatch(typeof(CompDrug), nameof(CompDrug.PrePostIngested))]
    public static class LiverAddiction
    {
        public static bool Prefix(CompDrug __instance, Pawn __0)
        {
            if (Gene_AdaptiveCore.Get(__0)?.ProtectsDrug(__instance) != true) return true;
            // Existing addiction is not cured; preserve its drug-need replenishment.
            var props = __instance.Props;
            var chemical = props.chemical;
            var needDef = chemical?.addictionHediff?.chemicalNeed;
            if (needDef != null && __0.needs != null && __0.needs.TryGetNeed(needDef, out var need))
            {
                float effect = props.needLevelOffset;
                AddictionUtility.ModifyChemicalEffectForToleranceAndBodySize(__0, chemical, ref effect, applyGeneToleranceFactor: false);
                need.CurLevel += effect;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(CompDrug), nameof(CompDrug.PostIngested))]
    public static class LiverOverdose
    {
        public static bool RollOverdose(float chance, CompDrug drug, Pawn pawn)
        {
            return Gene_AdaptiveCore.Get(pawn)?.ProtectsDrug(drug) != true && Rand.Chance(chance);
        }

        // The single Rand.Chance call in 1.7 CompDrug.PostIngested gates both ordinary
        // and accidental overdose. Leave the rest of the original method untouched.
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var chance = AccessTools.Method(typeof(Rand), nameof(Rand.Chance), new[] { typeof(float) });
            var replacement = AccessTools.Method(typeof(LiverOverdose), nameof(RollOverdose));
            int count = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Call && Equals(instruction.operand, chance))
                {
                    instruction.opcode = OpCodes.Ldarg_0;
                    instruction.operand = null;
                    yield return instruction;
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return new CodeInstruction(OpCodes.Call, replacement);
                    count++;
                }
                else yield return instruction;
            }
            if (count != 1) throw new InvalidOperationException("Unexpected CompDrug.PostIngested overdose gate count: " + count);
        }
    }
}
