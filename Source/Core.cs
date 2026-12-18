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
    public sealed class Gene_AdaptiveCore : Gene
    {
        public const float InitialEfficiency = 0.5f;
        public const float MaximumEfficiency = 2f;
        private Dictionary<int, float> organEfficiency = new Dictionary<int, float>();
        public bool BypassPhysiology;
        public bool AwaitingFirstSpawn;
        public float Biomass;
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
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref organEfficiency, "aeOrganEfficiency", LookMode.Value, LookMode.Value);
            Scribe_Values.Look(ref BypassPhysiology, "aeBypassPhysiology", false);
            Scribe_Values.Look(ref AwaitingFirstSpawn, "aeAwaitingFirstSpawn", false);
            Scribe_Values.Look(ref Biomass, "aeBiomass", 0f);
            Scribe_Values.Look(ref InvestedPoints, "aeInvestedPoints", 0);
            Scribe_Collections.Look(ref FusionGenes, "aeFusionGenes", LookMode.Value);
            Scribe_Collections.Look(ref UnlockedNodes, "aeUnlockedNodes", LookMode.Value);
            Scribe_Collections.Look(ref TranscendentXp, "aeTranscendentXp", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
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
            Apply(harmony, typeof(PartEfficiency));
            Apply(harmony, typeof(FirstSpawn));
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
            if (core == null || !core.AwaitingFirstSpawn) return;
            core.AwaitingFirstSpawn = false;
            core.Refresh();
        }
    }

    [HarmonyPatch]
    public static class PartEfficiency
    {
        // Bind the game overload by its actual leading argument types; report API drift loudly.
        public static MethodBase TargetMethod()
        {
            return typeof(PawnCapacityUtility).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .Single(m => m.Name == "CalculatePartEfficiency" && m.ReturnType == typeof(float)
                    && m.GetParameters().Length == 4 && m.GetParameters()[0].ParameterType == typeof(HediffSet)
                    && m.GetParameters()[1].ParameterType == typeof(BodyPartRecord));
        }
        // A prosthetic or its descendants do not inherit natural-organ growth factors.
        public static bool IsNatural(HediffSet set, BodyPartRecord part)
        {
            for (BodyPartRecord current = part; current != null; current = current.parent)
                foreach (Hediff h in set.hediffs)
                    if (h.Part == current && h is Hediff_AddedPart) return false;
            return true;
        }
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        public static void Postfix(HediffSet __0, BodyPartRecord __1, ref float __result)
        {
            if (__0 == null || __1 == null || __result <= 0f) return;
            Gene_AdaptiveCore core = Gene_AdaptiveCore.Get(__0.pawn);
            if (core == null || core.BypassPhysiology || core.AwaitingFirstSpawn || StartingGeneration.InProgress || !IsNatural(__0, __1)) return;
            __result *= core.Efficiency(__1);
        }
    }
}
