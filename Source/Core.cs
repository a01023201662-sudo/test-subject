using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    // Gene-owned save data: no global dictionaries retaining dead or discarded pawns.
    public sealed partial class Gene_AdaptiveCore : Gene
    {
        public const float InitialEfficiency = 0.5f;
        public const float MaximumEfficiency = 2f;
        private Dictionary<int, float> organEfficiency = new Dictionary<int, float>();
        public bool BypassPhysiology;
        public bool AwaitingFirstSpawn;
        public const float InitialBiomass = 140f;
        public const float InitialBiomassCapacity = 200f;
        public float Biomass;
        public float BiomassCapacity = InitialBiomassCapacity;
        private bool biomassInitialized;
        private int biomassTicks;

        public void InitializeBiomass()
        {
            if (biomassInitialized) return;
            BiomassCapacity = InitialBiomassCapacity;
            Biomass = InitialBiomass;
            biomassInitialized = true;
        }

        public override void PostAdd()
        {
            base.PostAdd();
            InitializeBiomass();
            if (pawn.Spawned) pawn.Notify_DisabledWorkTypesChanged();
        }

        public override void PostRemove()
        {
            SyncStarHealthStatus(true);
            base.PostRemove();
            if (pawn.Spawned) pawn.Notify_DisabledWorkTypesChanged();
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!Active || pawn == null || pawn.Dead || !pawn.Spawned || AwaitingFirstSpawn) return;
            InitializeBiomass();
            NormalizeTranscendentSkills();
            TickEmergency();
            TickConstellationCombat(delta);
            TickComposite(delta);
            TickChronos(delta);
            RefreshStabilityStats();
            biomassTicks += delta;
            if (biomassTicks < 2500) return;
            int elapsed = biomassTicks;
            biomassTicks = 0;
            AdvanceGrowth(elapsed / 60000f);
        }

        public bool TrySpendBiomass(float amount)
        {
            InitializeBiomass();
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount < 0f || amount > Biomass) return false;
            Biomass -= amount;
            RefreshStabilityStats();
            return true;
        }

        public void DebugChangeBiomass(float delta)
        {
            InitializeBiomass();
            Biomass = Mathf.Clamp(Biomass + delta, 0f, BiomassCapacity);
            RefreshStabilityStats();
        }
        public void DebugChangeBiomassCapacity(float delta)
        {
            if (!Prefs.DevMode || !float.IsFinite(delta)) return;
            InitializeBiomass();
            float next = BiomassCapacity + delta;
            if (!float.IsFinite(next)) return;
            BiomassCapacity = Mathf.Max(InitialBiomassCapacity, next);
            Biomass = Mathf.Clamp(Biomass, 0f, BiomassCapacity);
        }
        public int InvestedPoints;
        public List<string> FusionGenes = new List<string>();
        public List<string> UnlockedNodes = new List<string>();
        public Dictionary<string, float> TranscendentXp = new Dictionary<string, float>();

        public static Gene_AdaptiveCore Get(Pawn p)
        {
            if (p?.genes == null) return null;
            foreach (Gene g in p.genes.GenesListForReading)
                if (g is Gene_AdaptiveCore core && core.Active) return core;
            return null;
        }
        public int PartKey(BodyPartRecord part) => pawn.RaceProps.body.AllParts.IndexOf(part);
        public float Efficiency(BodyPartRecord part)
        {
            int key = PartKey(part);
            return key >= 0 && organEfficiency.TryGetValue(key, out float value)
                ? Mathf.Clamp(value, InitialEfficiency, MaximumEfficiency) : InitialEfficiency;
        }
        public void DebugSet(BodyPartRecord part, float value)
        {
            int key = PartKey(part);
            if (key < 0) return;
            organEfficiency[key] = Mathf.Clamp(value, InitialEfficiency, MaximumEfficiency);
            Refresh();
        }
        public void Refresh()
        {
            pawn.health.hediffSet.DirtyCache();
            pawn.health.capacities.Notify_CapacityLevelsDirty();
            StatDefOf.MaxNutrition.Worker.ClearCacheForThing(pawn);
            StatDefOf.PsychicEntropyGain?.Worker.ClearCacheForThing(pawn);
            StatDefOf.StaggerDurationFactor.Worker.ClearCacheForThing(pawn);
            StatDefOf.MentalBreakThreshold.Worker.ClearCacheForThing(pawn);
            RefreshStabilityStats();
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref organEfficiency, "aeOrganEfficiency", LookMode.Value, LookMode.Value);
            Scribe_Values.Look(ref BypassPhysiology, "aeBypassPhysiology", false);
            Scribe_Values.Look(ref AwaitingFirstSpawn, "aeAwaitingFirstSpawn", false);
            Scribe_Values.Look(ref Biomass, "aeBiomass", 0f);
            Scribe_Values.Look(ref BiomassCapacity, "aeBiomassCapacity", InitialBiomassCapacity);
            Scribe_Values.Look(ref biomassInitialized, "aeBiomassInitialized", false);
            Scribe_Values.Look(ref biomassTicks, "aeBiomassTicks", 0);
            ExposeGrowthData();
            Scribe_Values.Look(ref InvestedPoints, "aeInvestedPoints", 0);
            Scribe_Collections.Look(ref FusionGenes, "aeFusionGenes", LookMode.Value);
            Scribe_Collections.Look(ref UnlockedNodes, "aeUnlockedNodes", LookMode.Value);
            Scribe_Collections.Look(ref TranscendentXp, "aeTranscendentXp", LookMode.Value, LookMode.Value);
            ExposeConstellations();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                InitializeBiomass();
                BiomassCapacity = Mathf.Max(InitialBiomassCapacity, BiomassCapacity);
                Biomass = Mathf.Clamp(Biomass, 0f, BiomassCapacity);
                if (organEfficiency == null) organEfficiency = new Dictionary<int, float>();
                if (FusionGenes == null) FusionGenes = new List<string>();
                if (UnlockedNodes == null) UnlockedNodes = new List<string>();
                if (TranscendentXp == null) TranscendentXp = new Dictionary<string, float>();
            }
        }
    }

    [StaticConstructorOnStartup]
    public static class Bootstrap
    {
        static Bootstrap()
        {
            var harmony = new Harmony("yj.adaptiveexperiment");
            // Apply separately, so a compatibility failure is reported rather than masking other features.
            Apply(harmony, typeof(StartingGeneration));
            Apply(harmony, typeof(RawCapacityScope));
            Apply(harmony, typeof(CapacityGrowth));
            Apply(harmony, typeof(FirstSpawn));
            Apply(harmony, typeof(ChildWorkUnlock));
            Apply(harmony, typeof(AdaptMovement));
            Apply(harmony, typeof(AdaptLearning));
            Apply(harmony, typeof(TranscendentLearn));
            Apply(harmony, typeof(TranscendentRate));
            Apply(harmony, typeof(TranscendentSaturation));
            Apply(harmony, typeof(TranscendentLevelSetter));
            Apply(harmony, typeof(TranscendentLevel));
            Apply(harmony, typeof(TranscendentLevelUI));
            Apply(harmony, typeof(TranscendentRequiredXP));
            Apply(harmony, typeof(TranscendentTotalXP));
            Apply(harmony, typeof(TranscendentDescriptor));
            Apply(harmony, typeof(TranscendentBar));
            Apply(harmony, typeof(TranscendentTooltip));
            Apply(harmony, typeof(TranscendentQualityGuard));
            Apply(harmony, typeof(ConstellationStatPatch));
            Apply(harmony, typeof(StarMeleeMastery));
            Apply(harmony, typeof(StarMeleeContext));
            Apply(harmony, typeof(StarMeleeDamage));
            Apply(harmony, typeof(StarBloodMist));
            Apply(harmony, typeof(StarJointShot));
            Apply(harmony, typeof(AdaptNutrition));
            Apply(harmony, typeof(AdaptDamage));
            Apply(harmony, typeof(MilestoneStats));
            Apply(harmony, typeof(MilestoneDarkness));
            Apply(harmony, typeof(MilestoneChronicConditions));
            Apply(harmony, typeof(RegenHunger));
            Apply(harmony, typeof(RegenRest));
            Apply(harmony, typeof(RegenStats));
            Apply(harmony, typeof(OverchargeMalnutrition));
            Apply(harmony, typeof(ChronosFrame));
            Apply(harmony, typeof(ChronosWorldStep));
            Apply(harmony, typeof(ChronosVisuals));
            Apply(harmony, typeof(DefenseNewHediff));
            Apply(harmony, typeof(DefenseDiseaseChance));
            Apply(harmony, typeof(StomachCapacity));
            Apply(harmony, typeof(SkeletonHealth));
            Apply(harmony, typeof(BiomassStabilityStats));
            Apply(harmony, typeof(LiverAddiction));
            Apply(harmony, typeof(LiverOverdose));
            Apply(harmony, typeof(CompositeStats));
            Apply(harmony, typeof(CompositeQuality));
            Apply(harmony, typeof(CompositeAge));
            Apply(harmony, typeof(CompositeDetection));
            if (ModsConfig.RoyaltyActive) Apply(harmony, typeof(CompositeUnscaledHeat));
            if (ModsConfig.AnomalyActive) Apply(harmony, typeof(DefenseMetalhorror));
        }
        private static void Apply(Harmony h, Type type)
        {
            try { h.CreateClassProcessor(type).Patch(); Log.Message("[AE] Patch ready: " + type.Name); }
            catch (Exception e) { Log.Error("[AE] Patch failed: " + type.Name + "\n" + e); }
        }
    }

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new Type[] { typeof(PawnGenerationRequest) })]
    public static class StartingGeneration
    {
        [ThreadStatic] private static int generating;
        public static bool InProgress => generating > 0;
        private static bool IsExperimentStarter(PawnGenerationRequest request)
            => request.Context == PawnGenerationContext.PlayerStarter && request.ForcedXenotype?.defName == "AE_Experiment";

        [HarmonyPrefix, HarmonyPriority(Priority.Last)]
        public static void Prefix(ref PawnGenerationRequest request, out bool __state)
        {
            __state = false;
            if (!IsExperimentStarter(request)) return;
            // Use a child generation request before gear, age-specific traits and skills are generated.
            request = new PawnGenerationRequest(
                kind: request.KindDef, faction: request.Faction, context: request.Context,
                tile: request.Tile, forceGenerateNewPawn: true, allowDead: false, allowDowned: false,
                canGeneratePawnRelations: false, mustBeCapableOfViolence: false,
                forceAddFreeWarmLayerIfNeeded: false, allowFood: false, allowAddictions: false,
                fixedBiologicalAge: 3f, fixedChronologicalAge: 3f,
                fixedIdeo: request.FixedIdeo, forceNoIdeo: request.ForceNoIdeo,
                forcedXenotype: request.ForcedXenotype, developmentalStages: DevelopmentalStage.Child,
                dontGiveWeapon: true, forceNoGear: true);
            generating++;
            __state = true;
        }
        [HarmonyPostfix]
        public static void Postfix(Pawn __result, bool __state)
        {
            if (!__state || __result == null) return;
            var core = Gene_AdaptiveCore.Get(__result);
            if (core == null) return;
            core.AwaitingFirstSpawn = true;
            if (__result.skills != null)
                foreach (SkillRecord s in __result.skills.skills)
                {
                    s.Level = 0;
                    s.xpSinceLastLevel = 0f;
                    s.xpSinceMidnight = 0f;
                }
            // Scenario naked/no possessions handles final spawn; this is an extra check for generated gear.
            __result.apparel?.DestroyAll();
            __result.equipment?.DestroyAllEquipment();
            __result.inventory?.innerContainer.ClearAndDestroyContents();
        }
        [HarmonyFinalizer]
        public static void Finalizer(bool __state)
        {
            if (__state) generating--;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SpawnSetup))]
    public static class FirstSpawn
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn __instance)
        {
            var core = Gene_AdaptiveCore.Get(__instance);
            if (core == null) return;
            core.InitializeBiomass();
            __instance.Notify_DisabledWorkTypesChanged();
            if (core.AwaitingFirstSpawn)
            {
                core.AwaitingFirstSpawn = false;
                core.Refresh();
            }
        }
    }

    // Only bypass the life-stage age restriction, not traits, injuries, genes or ideoligion.
    [HarmonyPatch(typeof(LifeStageWorkSettings), nameof(LifeStageWorkSettings.IsDisabled))]
    public static class ChildWorkUnlock
    {
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        public static void Postfix(Pawn pawn, ref bool __result)
        {
            if (__result && pawn != null && pawn.DevelopmentalStage == DevelopmentalStage.Child
                && Gene_AdaptiveCore.Get(pawn) != null)
                __result = false;
        }
    }

    // Keep natural-organ detection for the growth UI and final capacity factors.
    // Do not patch CalculatePartEfficiency: vanilla recursively combines organs and limbs.
    public static class PartEfficiency
    {
        public static bool IsNatural(HediffSet set, BodyPartRecord part)
        {
            for (BodyPartRecord current = part; current != null; current = current.parent)
                foreach (Hediff h in set.hediffs)
                    if (h.Part == current && h is Hediff_AddedPart) return false;
            return true;
        }
    }

    // All calculations and caches inside the vanilla utility must remain unscaled.
    // Nested GetLevel calls therefore see the underlying vanilla health capacity.
    [HarmonyPatch]
    public static class RawCapacityScope
    {
        [ThreadStatic] private static int depth;
        public static bool Active => depth > 0;

        public static MethodBase TargetMethod()
        {
            return typeof(PawnCapacityUtility).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .Single(m => m.Name == "CalculateCapacityLevel" && m.ReturnType == typeof(float)
                    && m.GetParameters().Length >= 2 && m.GetParameters()[0].ParameterType == typeof(HediffSet)
                    && m.GetParameters()[1].ParameterType == typeof(PawnCapacityDef));
        }
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        public static void Prefix(out bool __state)
        {
            depth++;
            __state = true;
        }
        // Direct callers (including the health card and its tooltips) bypass GetLevel.
        // Never scale calculations that feed the raw capacity cache or nested workers.
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        public static void Postfix(HediffSet __0, PawnCapacityDef __1, List<PawnCapacityUtility.CapacityImpactor> __2, ref float __result)
        {
            if (depth != 1 || CapacityGrowth.InProgress || __0 == null) return;
            var core = CapacityGrowth.ApplyFactor(__0.pawn, __1, ref __result);
            if (core != null && __2 != null)
                __2.Add(new PawnCapacityUtility.CapacityImpactorGene { gene = core });
        }

        [HarmonyFinalizer, HarmonyPriority(Priority.Last)]
        public static void Finalizer(bool __state)
        {
            if (__state) depth--;
        }
    }

    [HarmonyPatch(typeof(PawnCapacitiesHandler), nameof(PawnCapacitiesHandler.GetLevel), new Type[] { typeof(PawnCapacityDef) })]
    public static class CapacityGrowth
    {
        [ThreadStatic] private static int depth;
        public static bool InProgress => depth > 0;

        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        public static void Prefix(out bool __state)
        {
            depth++;
            __state = true;
        }

        // Apply once, on the returned capacity rather than on the cached vanilla value.
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        public static void Postfix(Pawn ___pawn, PawnCapacityDef __0, ref float __result)
        {
            if (depth != 1 || RawCapacityScope.Active) return;
            ApplyFactor(___pawn, __0, ref __result);
        }

        // Shared output-only modifier. Both public entry points use exactly the same rule.
        public static Gene_AdaptiveCore ApplyFactor(Pawn pawn, PawnCapacityDef capacity, ref float result)
        {
            if (StartingGeneration.InProgress || result <= 0f || capacity == null) return null;
            Gene_AdaptiveCore core = Gene_AdaptiveCore.Get(pawn);
            if (core == null || core.BypassPhysiology || core.AwaitingFirstSpawn) return null;
            float factor = Factor(pawn, core, capacity.defName);
            if (Mathf.Approximately(factor, 1f)) return null;
            result *= factor;
            return core;
        }

        [HarmonyFinalizer, HarmonyPriority(Priority.Last)]
        public static void Finalizer(bool __state)
        {
            if (__state) depth--;
        }

        private static bool IsPart(BodyPartRecord part, params string[] names)
        {
            return Array.IndexOf(names, part.def.defName) >= 0;
        }

        private static bool IsPartOrDescendant(BodyPartRecord part, params string[] names)
        {
            for (BodyPartRecord current = part; current != null; current = current.parent)
                if (IsPart(current, names)) return true;
            return false;
        }

        private static bool Contributes(BodyPartRecord part, string capacity)
        {
            switch (capacity)
            {
                case "Consciousness": return IsPart(part, "Brain");
                case "Sight": return IsPart(part, "Eye");
                case "Hearing": return IsPart(part, "Ear");
                case "BloodPumping": return IsPart(part, "Heart");
                case "Breathing": return IsPart(part, "Lung");
                case "BloodFiltration": return IsPart(part, "Kidney", "Liver");
                case "Metabolism": return IsPart(part, "Stomach", "Liver");
                case "Eating": return IsPart(part, "Jaw", "Tongue", "Stomach");
                case "Talking": return IsPart(part, "Jaw", "Tongue");
                case "Moving": return IsPart(part, "Spine") || IsPartOrDescendant(part, "Leg", "Foot", "Pelvis");
                case "Manipulation": return IsPartOrDescendant(part, "Shoulder", "Arm", "Hand");
                default: return false;
            }
        }

        public static float Factor(Pawn pawn, Gene_AdaptiveCore core, string capacity)
        {
            var set = pawn.health.hediffSet;
            float sum = 0f;
            int count = 0;
            foreach (BodyPartRecord part in pawn.RaceProps.body.AllParts)
            {
                if (!Contributes(part, capacity) || set.PartIsMissing(part)) continue;
                // Prostheses keep their native efficiency; do not inherit natural growth.
                sum += PartEfficiency.IsNatural(set, part) ? core.Efficiency(part) : 1f;
                count++;
            }
            // Unknown/modded capacities are left alone; missing parts are handled by vanilla.
            return count > 0 ? sum / count : 1f;
        }
    }
}
