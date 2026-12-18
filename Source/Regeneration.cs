using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed partial class Gene_AdaptiveCore
    {
        public bool RegenerationRequested;
        private int overchargeUntil, crisisUntil, emergencyReadyAt;
        private bool crashPending;
        private int displayedEmergencyPhase = -1;
        public const int OverchargeTicks = 3600; // 60 real-time seconds at normal game speed
        public const int CrisisTicks = 5 * 60000;
        public const int EmergencyCooldownTicks = 15 * 60000;
        public bool EmergencyOvercharge => MilestonesEnabled && crashPending && overchargeUntil > 0;
        public bool MetabolicCrisis => MilestonesEnabled && !crashPending && crisisUntil > GenTicks.TicksGame;
        public bool EmergencyReady => ForceRegenerationUnlocked && GenTicks.TicksGame >= emergencyReadyAt;
        public bool CanEmergency(float cost) => EmergencyReady && Biomass > 0f && cost > Biomass;
        public string EmergencyStatus
        {
            get
            {
                int now = GenTicks.TicksGame;
                if (EmergencyOvercharge) return $"과충전 {Mathf.Max(0, overchargeUntil-now)/60f:F1}초 (1배속 기준)";
                if (MetabolicCrisis) return $"대사위기 {(crisisUntil-now)/60000f:F2}일";
                if (emergencyReadyAt > now) return $"비상재생 대기 {(emergencyReadyAt-now)/60000f:F2}일";
                return EmergencyReady ? "비상재생 가능 (비용 부족 시)" : "비상재생 잠김";
            }
        }
        private void BeginEmergency()
        {
            Biomass = 0f;
            RegenerationRequested = false;
            int now = GenTicks.TicksGame;
            overchargeUntil = now + OverchargeTicks;
            crisisUntil = overchargeUntil + CrisisTicks;
            emergencyReadyAt = now + EmergencyCooldownTicks;
            crashPending = true;
            if (pawn.needs?.food != null) pawn.needs.food.CurLevelPercentage = 0f;
            var malnutrition = pawn.health.GetOrAddHediff(HediffDefOf.Malnutrition);
            malnutrition.Severity = Mathf.Max(malnutrition.Severity, 0.1f);
            Refresh();
            SyncEmergencyMarkers();
            // Let the player see the newly entered phase even at high simulation speeds.
            Find.TickManager.Pause();
        }
        private void TickEmergency()
        {
            int now = GenTicks.TicksGame;
            if (crashPending && now >= overchargeUntil)
            {
                crashPending = false;
                if (now < crisisUntil && pawn.needs?.rest != null)
                    pawn.needs.rest.CurLevelPercentage = Mathf.Min(pawn.needs.rest.CurLevelPercentage, 0.30f);
                Refresh();
                if (now < crisisUntil)
                    Messages.Message("과충전 종료: 대사위기 진입", pawn, MessageTypeDefOf.NegativeEvent);
            }
            SyncEmergencyMarkers();
        }

        private void SyncEmergencyMarkers()
        {
            int phase = EmergencyOvercharge ? 1 : MetabolicCrisis ? 2 : 0;
            if (phase == displayedEmergencyPhase) return;
            displayedEmergencyPhase = phase;
            SyncEmergencyMarker("AE_EmergencyOvercharge", phase == 1);
            SyncEmergencyMarker("AE_MetabolicCrisis", phase == 2);
        }

        private void SyncEmergencyMarker(string name, bool wanted)
        {
            var def = DefDatabase<HediffDef>.GetNamedSilentFail(name);
            if (def == null) return;
            var marker = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (wanted && marker == null) pawn.health.AddHediff(def);
            else if (!wanted && marker != null) pawn.health.RemoveHediff(marker);
        }
        public bool EmergencyHeal(Hediff_Injury injury)
        {
            if (!ForceRegenerationUnlocked || !CanHealInjury(injury) ||
                !pawn.health.hediffSet.hediffs.Contains(injury) || !CanEmergency(injury.Severity * InjuryUnitCost(injury))) return false;
            // Heal first, so an immediately applied metabolic penalty cannot prevent restoration.
            HealInjury(injury, injury.Severity);
            BeginEmergency();
            return true;
        }
        public bool EmergencyRestore(BodyPartRecord part)
        {
            if (!ForceRegenerationUnlocked || !CanRestoreMissing(part) || !CanEmergency(MissingRemainingCost(part))) return false;
            int oldPart = rebuildingPart; float oldPaid = rebuildPaid;
            RestoreMissing(part);
            if (oldPart != PartKey(part)) { rebuildingPart = oldPart; rebuildPaid = oldPaid; }
            BeginEmergency();
            return true;
        }
        private int rebuildingPart = -1;
        private float rebuildPaid;
        public float LastRegenerationSpent { get; private set; }
        public bool RegenerationUnlocked => HasMilestone("Heart", 1);
        public bool RegenerationActive => RegenerationRequested && RegenerationUnlocked && Biomass > 0f;
        public bool ForceRegenerationUnlocked => HasMilestone("Heart", 4);
        public float HeartHealingFactor
        {
            get
            {
                if (!MilestonesEnabled) return 1f;
                foreach (var p in pawn.RaceProps.body.AllParts)
                    if (p.def.defName == "Heart" && NaturalAvailable(p)) return Efficiency(p);
                return 1f;
            }
        }
        public const float RegenUpkeepPerDay = 2f;
        public const float RegenWorkPerDay = 12f;
        public string RebuildStatus
        {
            get
            {
                var parts = pawn.RaceProps.body.AllParts;
                if (rebuildingPart < 0 || rebuildingPart >= parts.Count) return "없음";
                var part = parts[rebuildingPart];
                return $"{part.LabelCap} {rebuildPaid:F1}/{MissingCost(part):F0}";
            }
        }
        public bool CanHealInjury(Hediff_Injury injury)
            => injury != null && injury.Part != null && injury.Severity > 0f
                && NaturalAvailable(injury.Part) && injury.def.everCurableByItem;
        public float InjuryUnitCost(Hediff_Injury injury)
        {
            if (injury.IsPermanent()) return injury.Part.def.defName == "Brain" ? 40f : 20f;
            return injury.def.defName == "Burn" || injury.Part.depth == BodyPartDepth.Inside ? 8f : 5f;
        }
        public float MissingCost(BodyPartRecord part)
        {
            switch (part.def.defName)
            {
                case "Finger": case "Toe": return 80f;
                case "Eye": return 300f;
                case "Hand": case "Foot": return 500f;
                case "Lung": return 800f;
                case "Liver": return 1000f;
                case "Arm": return 2200f;
                case "Leg": return 2500f;
                case "Ear": case "Nose": return 160f;
                case "Kidney": return 600f;
                case "Stomach": return 800f;
                default:
                    float hp = 0f;
                    foreach (var p in pawn.RaceProps.body.AllParts)
                        for (var a = p; a != null; a = a.parent)
                            if (a == part) { hp += p.def.GetMaxHealth(pawn); break; }
                    return Mathf.Max(80f, 35f * hp);
            }
        }
        public bool CanRestoreMissing(BodyPartRecord part)
        {
            if (part == null || part.parent == null || !RegenerationUnlocked || !HasMilestone("Heart", 2)) return false;
            var set = pawn.health.hediffSet;
            if (!set.PartIsMissing(part) || set.PartIsMissing(part.parent)
                || !PartEfficiency.IsNatural(set, part)) return false;
            // Restore only a missing root, never replace a functioning prosthesis.
            if (!set.GetMissingPartsCommonAncestors().Any(h => h.Part == part)) return false;
            if (part.def.defName == "Head" || part.def.defName == "Brain" || part.def.defName == "Heart") return false;
            if (HasMilestone("Heart", 3)) return true;
            switch (part.def.defName)
            {
                case "Finger": case "Toe": case "Eye": case "Ear": case "Nose": return true;
                default: return false;
            }
        }
        public float MissingRemainingCost(BodyPartRecord part)
            => Mathf.Max(0f, MissingCost(part) - (PartKey(part) == rebuildingPart ? rebuildPaid : 0f));
        private void ResetRebuild() { rebuildingPart = -1; rebuildPaid = 0f; }
        private void HealInjury(Hediff_Injury injury, float amount)
        {
            injury.Heal(amount);
            if (injury.Severity <= 0.0001f && pawn.health.hediffSet.hediffs.Contains(injury))
                pawn.health.RemoveHediff(injury);
        }
        private void RestoreMissing(BodyPartRecord part)
        {
            pawn.health.RestorePart(part);
            ResetRebuild();
            Refresh();
        }
        // Upkeep and actual tissue work precede voluntary investments. Minimum reserve is for growth only.
        private float RunRegeneration(float available, float days)
        {
            LastRegenerationSpent = 0f;
            if (!RegenerationRequested || !RegenerationUnlocked || available <= 0f) return available;
            float upkeep = Mathf.Min(available, RegenUpkeepPerDay * days);
            available -= upkeep;
            LastRegenerationSpent = upkeep;
            float work = Mathf.Min(available, RegenWorkPerDay * days);
            if (work <= 0f) return available;
            var injury = pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>()
                .Where(CanHealInjury).OrderBy(h => h.IsPermanent()).ThenByDescending(h => h.Severity).FirstOrDefault();
            if (injury != null)
            {
                float unit = InjuryUnitCost(injury);
                float spend = Mathf.Min(work, injury.Severity * unit);
                HealInjury(injury, spend / unit);
                LastRegenerationSpent += spend;
                return Mathf.Max(0f, available - spend);
            }
            var parts = pawn.RaceProps.body.AllParts;
            BodyPartRecord target = rebuildingPart >= 0 && rebuildingPart < parts.Count ? parts[rebuildingPart] : null;
            if (!CanRestoreMissing(target))
            {
                ResetRebuild();
                target = pawn.health.hediffSet.GetMissingPartsCommonAncestors().Select(h => h.Part)
                    .Where(CanRestoreMissing).OrderBy(MissingCost).FirstOrDefault();
                if (target != null) rebuildingPart = PartKey(target);
            }
            if (target == null) return available;
            float used = Mathf.Min(work, MissingRemainingCost(target));
            rebuildPaid += used;
            available -= used;
            LastRegenerationSpent += used;
            if (rebuildPaid + 0.0001f >= MissingCost(target)) RestoreMissing(target);
            return Mathf.Max(0f, available);
        }
        public bool ForceHeal(Hediff_Injury injury)
        {
            if (!ForceRegenerationUnlocked || !CanHealInjury(injury) || !pawn.health.hediffSet.hediffs.Contains(injury)) return false;
            float cost = injury.Severity * InjuryUnitCost(injury);
            if (!TrySpendBiomass(cost)) return false;
            HealInjury(injury, injury.Severity);
            return true;
        }
        public bool ForceRestore(BodyPartRecord part)
        {
            if (!ForceRegenerationUnlocked || !CanRestoreMissing(part) || !TrySpendBiomass(MissingRemainingCost(part))) return false;
            // Preserve unrelated partially funded restoration.
            int oldPart = rebuildingPart; float oldPaid = rebuildPaid;
            RestoreMissing(part);
            if (oldPart != PartKey(part)) { rebuildingPart = oldPart; rebuildPaid = oldPaid; }
            return true;
        }
        private void ExposeRegenerationData()
        {
            Scribe_Values.Look(ref RegenerationRequested, "aeRegenerationRequested", false);
            Scribe_Values.Look(ref rebuildingPart, "aeRebuildingPart", -1);
            Scribe_Values.Look(ref rebuildPaid, "aeRebuildPaid", 0f);
            Scribe_Values.Look(ref overchargeUntil, "aeOverchargeUntil", 0);
            Scribe_Values.Look(ref crisisUntil, "aeCrisisUntil", 0);
            Scribe_Values.Look(ref emergencyReadyAt, "aeEmergencyReadyAt", 0);
            Scribe_Values.Look(ref crashPending, "aeCrashPending", false);
        }
    }

    public sealed class Hediff_EmergencyPhase : Hediff
    {
        private bool IsOvercharge => def.defName == "AE_EmergencyOvercharge";
        public override bool ShouldRemove
        {
            get
            {
                var core = Gene_AdaptiveCore.Get(pawn);
                return base.ShouldRemove || core == null || !(IsOvercharge ? core.EmergencyOvercharge : core.MetabolicCrisis);
            }
        }
        public override string LabelInBrackets => Gene_AdaptiveCore.Get(pawn)?.EmergencyStatus ?? base.LabelInBrackets;
    }

    [HarmonyPatch(typeof(HediffSet), nameof(HediffSet.GetHungerRateFactor))]
    public static class RegenHunger
    {
        public static void Postfix(HediffSet __instance, ref float __result)
        {
            if (Gene_AdaptiveCore.Get(__instance.pawn)?.RegenerationActive == true) __result *= 2f;
        }
    }
    [HarmonyPatch(typeof(HediffSet), "get_RestFallFactor")]
    public static class RegenRest
    {
        public static void Postfix(HediffSet __instance, ref float __result)
        {
            if (Gene_AdaptiveCore.Get(__instance.pawn)?.RegenerationActive == true) __result *= 2.5f;
        }
    }
    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValue), new Type[] { typeof(StatRequest), typeof(bool) })]
    public static class RegenStats
    {
        public static void Postfix(StatRequest __0, bool __1, StatDef ___stat, ref float __result)
        {
            if (!__1 || !(__0.Thing is Pawn pawn)) return;
            bool activityStat = ___stat == StatDefOf.MoveSpeed || ___stat?.defName == "GlobalWorkSpeed";
            if (___stat != StatDefOf.InjuryHealingFactor && ___stat != StatDefOf.ImmunityGainSpeed && !activityStat) return;
            var core = Gene_AdaptiveCore.Get(pawn);
            if (core == null) return;
            if (___stat == StatDefOf.InjuryHealingFactor)
                __result *= core.HeartHealingFactor * (core.MetabolicCrisis ? 0.25f : 1f);
            else if (___stat == StatDefOf.ImmunityGainSpeed)
            {
                if (core.RegenerationActive || core.MetabolicCrisis) __result *= 0.5f;
            }
            else if (activityStat && core.MetabolicCrisis) __result *= 0.7f;
        }
    }
}
