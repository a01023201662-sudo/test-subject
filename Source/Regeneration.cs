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
        private float deferredMalnutrition;
        private int displayedEmergencyPhase = -1;
        public const int OverchargeTicks = 3600; // 60 real-time seconds at normal game speed
        public const int CrisisTicks = 5 * 60000;
        public const int EmergencyCooldownTicks = 15 * 60000;
        public bool EmergencyOvercharge => MilestonesEnabled && crashPending && overchargeUntil > 0;
        public bool MetabolicCrisis => MilestonesEnabled && !crashPending && crisisUntil > GenTicks.TicksGame;
        public bool EmergencyReady => ForceRegenerationUnlocked && !EmergencyOvercharge && !MetabolicCrisis && GenTicks.TicksGame >= emergencyReadyAt;
        public string EmergencyStatus
        {
            get
            {
                int now = GenTicks.TicksGame;
                if (EmergencyOvercharge) return $"과충전 {Mathf.Max(0, overchargeUntil-now)/60f:F1}초 (1배속 기준)";
                if (MetabolicCrisis) return $"대사위기 {(crisisUntil-now)/60000f:F2}일";
                if (emergencyReadyAt > now) return $"비상재생 대기 {(emergencyReadyAt-now)/60000f:F2}일";
                return EmergencyReady ? "과충전 발동 가능 (매스 무관)" : "과충전 잠김";
            }
        }
        private void BeginEmergency()
        {
            Biomass = 0f;
            RefreshStabilityStats();
            RegenerationRequested = false;
            int now = GenTicks.TicksGame;
            overchargeUntil = now + OverchargeTicks;
            crisisUntil = overchargeUntil + CrisisTicks;
            emergencyReadyAt = now + EmergencyCooldownTicks;
            crashPending = true;
            // Existing starvation is suspended, not erased. The penalty is paid at the end.
            deferredMalnutrition = 0f;
            SuspendMalnutrition();
            Refresh();
            SyncEmergencyMarkers();
            // Let the player see the newly entered phase even at high simulation speeds.
            Find.TickManager.Pause();
        }
        private void TickEmergency()
        {
            int now = GenTicks.TicksGame;
            if (crashPending && now < overchargeUntil) SuspendMalnutrition();
            if (crashPending && now >= overchargeUntil)
            {
                crashPending = false;
                if (pawn.needs?.food != null) pawn.needs.food.CurLevelPercentage = 0f;
                var malnutrition = pawn.health.GetOrAddHediff(HediffDefOf.Malnutrition);
                malnutrition.Severity = Mathf.Max(malnutrition.Severity, Mathf.Max(0.1f, deferredMalnutrition));
                deferredMalnutrition = 0f;
                if (now < crisisUntil && pawn.needs?.rest != null)
                    pawn.needs.rest.CurLevelPercentage = Mathf.Min(pawn.needs.rest.CurLevelPercentage, 0.30f);
                Refresh();
                if (now < crisisUntil)
                    Messages.Message("과충전 종료: 영양실조 및 대사위기 진입", pawn, MessageTypeDefOf.NegativeEvent);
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
        private void SuspendMalnutrition()
        {
            var existing = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.Malnutrition);
            if (existing == null) return;
            deferredMalnutrition = Mathf.Max(deferredMalnutrition, existing.Severity);
            pawn.health.RemoveHediff(existing);
        }

        public List<Hediff_Injury> RegenerableInjuries()
            => pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(CanHealInjury).ToList();

        public List<BodyPartRecord> RegenerableMissingParts()
            => pawn.health.hediffSet.GetMissingPartsCommonAncestors().Select(h => h.Part).Where(CanRestoreMissing).ToList();

        public float FullRegenerationCost => RegenerableInjuries().Sum(h => h.Severity * InjuryUnitCost(h))
            + RegenerableMissingParts().Sum(MissingRemainingCost);

        private void RestoreWholeBody(List<Hediff_Injury> injuries, List<BodyPartRecord> missing)
        {
            foreach (var injury in injuries)
                if (pawn.health.hediffSet.hediffs.Contains(injury))
                    HealInjury(injury, injury.Severity);
            foreach (var part in missing)
            {
                int oldPart = rebuildingPart; float oldPaid = rebuildPaid;
                RestoreMissing(part);
                if (oldPart != PartKey(part)) { rebuildingPart = oldPart; rebuildPaid = oldPaid; }
            }
        }

        public bool ForceRegenerateAll()
        {
            if (!ForceRegenerationUnlocked) return false;
            var injuries = RegenerableInjuries();
            var missing = RegenerableMissingParts();
            if (injuries.Count == 0 && missing.Count == 0) return false;
            float cost = injuries.Sum(h => h.Severity * InjuryUnitCost(h)) + missing.Sum(MissingRemainingCost);
            if (!TrySpendBiomass(cost)) return false;
            RestoreWholeBody(injuries, missing);
            return true;
        }

        public bool ActivateOvercharge()
        {
            if (!EmergencyReady) return false;
            var injuries = RegenerableInjuries();
            var missing = RegenerableMissingParts();
            Biomass = 0f;
            RestoreWholeBody(injuries, missing);
            BeginEmergency();
            return true;
        }

        public void ConfirmOvercharge()
        {
            if (!EmergencyReady) return;
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "보유 바이오매스를 전량 소모하고 모든 재생 가능한 부상과 결손을 즉시 복원합니다. 60초(1배속) 후 허기 고갈, 영양실조와 5일 대사위기가 발생하며 과충전은 15일간 재사용할 수 없습니다. 발동하시겠습니까?",
                () => ActivateOvercharge(), true));
        }

        private Gizmo_Biomass biomassGizmo;
        public override IEnumerable<Gizmo> GetGizmos()
        {
            if (!Active || !pawn.Spawned || pawn.Faction != Faction.OfPlayer) yield break;
            if (Find.Selector.SingleSelectedThing == pawn) yield return (biomassGizmo ??= new Gizmo_Biomass(pawn));
            if (ChronosMaximum > 1f) yield return ChronosCommand();
            if (!ForceRegenerationUnlocked) yield break;
            var icon = ContentFinder<Texture2D>.Get("UI/AdaptiveExperiment/Core", false);
            float cost = FullRegenerationCost;
            var force = new Command_Action
            {
                defaultLabel = "강제재생",
                defaultDesc = $"전신의 재생 가능한 부상과 결손을 즉시 복원합니다. 필요 바이오매스: {cost:F2}. 쿨다운 없음.",
                icon = icon,
                groupable = false,
                action = () => ForceRegenerateAll()
            };
            if (RegenerableInjuries().Count == 0 && RegenerableMissingParts().Count == 0) force.Disable("재생할 손상이 없습니다.");
            else if (Biomass < cost) force.Disable("바이오매스가 부족합니다.");
            yield return force;
            var overcharge = new Command_Action
            {
                defaultLabel = "과충전",
                defaultDesc = "매스 잔량에 관계없이 전신을 복원하고 보유 매스를 전량 소모합니다. 60초 뒤 영양실조 및 대사위기 발생. " + EmergencyStatus,
                icon = icon,
                defaultIconColor = new Color(1f, 0.65f, 0.35f),
                groupable = false,
                action = ConfirmOvercharge
            };
            if (!EmergencyReady) overcharge.Disable(EmergencyStatus);
            yield return overcharge;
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
            if (injury.IsPermanent()) return (injury.Part.def.defName == "Brain" ? 40f : 20f) * CompleteRepairFactor;
            return (injury.def.defName == "Burn" || injury.Part.depth == BodyPartDepth.Inside ? 8f : 5f) * CompleteRepairFactor;
        }
        public float MissingCost(BodyPartRecord part) => BaseMissingCost(part) * CompleteRepairFactor;
        private float BaseMissingCost(BodyPartRecord part)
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
                            if (a == part) { hp += SkeletonHealth.UnscaledMaxHealth(p.def, pawn); break; }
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
            float upkeep = Mathf.Min(available, RegenUpkeepPerDay * CompleteAbilityFactor * days);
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
        private void ExposeRegenerationData()
        {
            Scribe_Values.Look(ref RegenerationRequested, "aeRegenerationRequested", false);
            Scribe_Values.Look(ref rebuildingPart, "aeRebuildingPart", -1);
            Scribe_Values.Look(ref rebuildPaid, "aeRebuildPaid", 0f);
            Scribe_Values.Look(ref overchargeUntil, "aeOverchargeUntil", 0);
            Scribe_Values.Look(ref crisisUntil, "aeCrisisUntil", 0);
            Scribe_Values.Look(ref emergencyReadyAt, "aeEmergencyReadyAt", 0);
            Scribe_Values.Look(ref crashPending, "aeCrashPending", false);
            Scribe_Values.Look(ref deferredMalnutrition, "aeDeferredMalnutrition", 0f);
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

    [HarmonyPatch(typeof(HealthUtility), nameof(HealthUtility.AdjustSeverity), new Type[] { typeof(Pawn), typeof(HediffDef), typeof(float) })]
    public static class OverchargeMalnutrition
    {
        public static bool Prefix(Pawn __0, HediffDef __1)
            => __1 != HediffDefOf.Malnutrition || Gene_AdaptiveCore.Get(__0)?.EmergencyOvercharge != true;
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
