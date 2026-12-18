using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace AdaptiveExperiment
{
    public sealed partial class Gene_AdaptiveCore
    {
        // Activity is accumulated cheaply at the event source and processed once per growth interval.
        private float movedCells, manualXp, mentalXp, socialXp, combatXp, nutrition, damageTaken;
        public bool CanRecordActivity => Active && pawn != null && pawn.Spawned && !pawn.Dead
            && !AwaitingFirstSpawn && !StartingGeneration.InProgress;

        public void RecordMovement()
        {
            if (CanRecordActivity) movedCells = Mathf.Min(100000f, movedCells + 1f);
        }

        public void RecordLearning(string skill, float xp)
        {
            if (!CanRecordActivity || !float.IsFinite(xp) || xp <= 0f) return;
            xp = Mathf.Min(xp, 10000f);
            switch (skill)
            {
                case "Shooting": case "Melee":
                    combatXp = Mathf.Min(100000f, combatXp + xp);
                    manualXp = Mathf.Min(100000f, manualXp + xp * 0.4f);
                    break;
                case "Social": case "Animals":
                    socialXp = Mathf.Min(100000f, socialXp + xp);
                    mentalXp = Mathf.Min(100000f, mentalXp + xp * 0.5f);
                    break;
                case "Intellectual":
                    mentalXp = Mathf.Min(100000f, mentalXp + xp);
                    break;
                default:
                    manualXp = Mathf.Min(100000f, manualXp + xp);
                    mentalXp = Mathf.Min(100000f, mentalXp + xp * 0.25f);
                    break;
            }
        }

        public void RecordNutrition(float amount)
        {
            if (CanRecordActivity && float.IsFinite(amount) && amount > 0f)
                nutrition = Mathf.Min(100f, nutrition + amount);
        }

        public void RecordDamage(float amount)
        {
            if (CanRecordActivity && float.IsFinite(amount) && amount > 0f)
                damageTaken = Mathf.Min(10000f, damageTaken + amount);
        }

        private static bool InBranch(BodyPartRecord part, string name1, string name2 = null, string name3 = null)
        {
            for (var p = part; p != null; p = p.parent)
            {
                string name = p.def.defName;
                if (name == name1 || name == name2 || name == name3) return true;
            }
            return false;
        }

        // Fractional efficiency per interval. These rates are initial balance-test values.
        private float ActivityGain(BodyPartRecord part, float days, bool awake, float toxin)
        {
            float move = movedCells * 0.000001f;
            float work = manualXp * 0.00000020f;
            float mind = mentalXp * 0.00000018f;
            float speech = socialXp * 0.00000024f;
            float battle = combatXp * 0.00000035f;
            float meal = nutrition * 0.0010f;
            float wound = damageTaken * 0.000025f;
            float waking = awake ? days : 0f;
            switch (part.def.defName)
            {
                case "Brain": return waking * 0.0005f + mind + battle * 0.15f;
                case "Eye": return waking * 0.0014f + battle * 0.10f;
                case "Ear": return waking * 0.0012f + speech * 0.15f;
                case "Heart": return move * 0.25f + battle + wound;
                case "Lung": return waking * 0.0004f + move * 0.55f + battle * 0.25f;
                case "Liver": return meal * 0.25f + toxin * days * 0.006f;
                case "Kidney": return meal * 0.4f + toxin * days * 0.004f;
                case "Stomach": case "Intestines": return meal;
                case "Jaw": case "Tongue": case "Teeth": return meal * 0.45f + speech;
                case "Nose": return waking * 0.0010f + meal * 0.15f;
                case "Spine": return move * 0.55f + work * 0.4f + battle * 0.25f;
                case "Skin": return move * 0.3f + wound * 0.6f + waking * 0.00025f;
            }
            if (InBranch(part, "Shoulder", "Arm", "Hand")) return work + battle * 0.5f;
            if (InBranch(part, "Leg", "Foot", "Pelvis")) return move + battle * 0.1f;
            // Other structures adapt to general physical activity rather than mere elapsed time above 100%.
            return move * 0.35f + work * 0.25f + wound * 0.2f;
        }

        private void AdvanceAdaptation(float days)
        {
            bool awake = pawn.Awake() && !pawn.Downed;
            float toxin = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.ToxicBuildup)?.Severity ?? 0f;
            toxin = Mathf.Clamp01(toxin);
            foreach (var part in pawn.RaceProps.body.AllParts)
            {
                if (!NaturalAvailable(part)) continue;
                int key = PartKey(part);
                float potential = Potential(part);
                // Passive adaptation is strictly capped at 100%. It never decreases existing activity potential.
                if (potential < 1f) potential = Mathf.Min(1f, potential + PassiveEfficiencyPerDay * days);
                float gain = Mathf.Min(0.003f * days, Mathf.Max(0f, ActivityGain(part, days, awake, toxin)));
                // The same effort gives half as much adaptation beyond 150%.
                if (potential < 1.5f)
                {
                    float lower = Mathf.Min(gain, 1.5f - potential);
                    potential += lower;
                    gain -= lower;
                }
                potential = Mathf.Min(MaximumEfficiency, potential + gain * 0.5f);
                naturalPotential[key] = potential;
            }
            // Virtual skin adapts to mechanical exposure and ambient thermal extremes.
            float ambient = GenTemperature.GetTemperatureForCell(pawn.Position, pawn.Map);
            float thermal = Mathf.Clamp01(Mathf.Max(10f - ambient, ambient - 35f) / 25f);
            float skin = SkinPotential;
            if (skin < 1f) skin = Mathf.Min(1f, skin + PassiveEfficiencyPerDay * days);
            float skinGain = Mathf.Min(0.003f * days, movedCells * 0.000001f * 0.3f
                + damageTaken * 0.000025f * 0.6f + (awake ? days * 0.00025f : 0f)
                + thermal * days * 0.0015f);
            if (skin < 1.5f)
            {
                float lower = Mathf.Min(skinGain, 1.5f - skin);
                skin += lower;
                skinGain -= lower;
            }
            skinPotential = Mathf.Min(MaximumEfficiency, skin + skinGain * 0.5f);
            movedCells = manualXp = mentalXp = socialXp = combatXp = nutrition = damageTaken = 0f;
        }

        private void ExposeActivityData()
        {
            Scribe_Values.Look(ref movedCells, "aeMovedCells", 0f);
            Scribe_Values.Look(ref manualXp, "aeManualXp", 0f);
            Scribe_Values.Look(ref mentalXp, "aeMentalXp", 0f);
            Scribe_Values.Look(ref socialXp, "aeSocialXp", 0f);
            Scribe_Values.Look(ref combatXp, "aeCombatXp", 0f);
            Scribe_Values.Look(ref nutrition, "aeNutritionExposure", 0f);
            Scribe_Values.Look(ref damageTaken, "aeDamageExposure", 0f);
        }
    }

    [HarmonyPatch(typeof(Pawn_PathFollower), "TryEnterNextPathCell")]
    public static class AdaptMovement
    {
        public static void Prefix(Pawn ___pawn, out IntVec3 __state) => __state = ___pawn.Position;
        public static void Postfix(Pawn ___pawn, IntVec3 __state)
        {
            if (___pawn.Position != __state)
                Gene_AdaptiveCore.Get(___pawn)?.RecordMovement();
        }
    }

    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.Learn), new Type[] { typeof(float), typeof(bool), typeof(bool) })]
    public static class AdaptLearning
    {
        // Raw work XP, not passion or daily learning multipliers; direct/debug XP grants excluded.
        [HarmonyPriority(Priority.First)]
        public static void Prefix(SkillRecord __instance, Pawn ___pawn, float __0, bool __1)
        {
            if (__0 <= 0f || __1 || __instance.TotallyDisabled) return;
            Gene_AdaptiveCore.Get(___pawn)?.RecordLearning(__instance.def.defName, __0);
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.Ingested), new Type[] { typeof(Pawn), typeof(float) })]
    public static class AdaptNutrition
    {
        public static void Postfix(Pawn __0, float __result)
            => Gene_AdaptiveCore.Get(__0)?.RecordNutrition(__result);
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage), new Type[] { typeof(DamageInfo), typeof(float) })]
    public static class AdaptDamage
    {
        public static void Postfix(Pawn __instance, float __1)
            => Gene_AdaptiveCore.Get(__instance)?.RecordDamage(__1);
    }
}
