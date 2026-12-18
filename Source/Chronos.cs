using System;
using System.Collections.Generic;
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
        public bool ChronosActive => Active && chronosRequested && chronosPaidTicks > 0 && pawn != null && pawn.Spawned && !pawn.Dead && !pawn.Downed && !pawn.Suspended && ChronosMaximum > 1f;
        internal Pawn ChronosPawn => pawn;
        internal bool ChronosRequested => chronosRequested;
        public float ChronosMultiplier => ChronosActive ? ChronosSelected : 1f;
        public float ChronosCost => Mathf.Max(0f, ChronosSelected - 1f) * 0.1f * CompleteAbilityFactor;
        public float ChronosHeatRate => Mathf.Max(0f, ChronosSelected - 1f) * 0.5f * ParallelHeatFactor;
        private bool HasVanillaHeat => ModsConfig.RoyaltyActive && pawn.psychicEntropy != null && pawn.psychicEntropy.MaxEntropy > 0f;
        public float ChronosHeat => HasVanillaHeat ? pawn.psychicEntropy.EntropyValue : chronosLocalHeat;
        public float ChronosHeatMax => HasVanillaHeat ? pawn.psychicEntropy.MaxEntropy : 100f;
        private bool CanPayChronos => ChronosSelected > 1f && !pawn.Downed && Biomass >= ChronosCost
            && ChronosHeat + ChronosHeatRate <= ChronosHeatMax;
        internal void StopChronos()
        {
            chronosRequested = false;
            chronosPaidTicks = 0;
        }
        private bool PayChronosSecond()
        {
            if (!CanPayChronos) return false;
            float cost = ChronosCost;
            float heat = ChronosHeatRate;
            if (HasVanillaHeat)
            {
                PayingChronosHeat = true;
                try { if (!pawn.psychicEntropy.TryAddEntropy(heat, scale: false, overLimit: true)) return false; }
                finally { PayingChronosHeat = false; }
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
            ChronosClock.Register(this);
        }
        public void SelectChronos(float rate)
        {
            if (chronosRequested) StopChronos();
            chronosSelected = rate <= 1f ? 0f : Mathf.Min(rate, ChronosMaximum);
        }
        private void TickChronos(int delta)
        {
            // World ticks only cool inactive local heat. Active cost uses subjective action ticks.
            if (chronosRequested)
            {
                if (!ChronosActive) StopChronos();
                else ChronosClock.Register(this);
            }
            else if (chronosLocalHeat > 0f)
                chronosLocalHeat = Mathf.Max(0f, chronosLocalHeat - 0.15f * delta / 60f);
        }
        internal void AdvanceChronosClock()
        {
            if (!ChronosActive) { StopChronos(); return; }
            if (--chronosPaidTicks <= 0)
            {
                if (!PayChronosSecond()) { StopChronos(); return; }
                chronosPaidTicks = 60;
            }
        }
        internal void ExtraChronosActionTick()
        {
            // No whole-pawn DoTick: avoid re-running physiology, aging, needs, genes or health
            // under the same absolute world tick. Native movement and combat counters advance.
            if (!ChronosActive) return;
            pawn.pather?.PatherTick();
            if (!ChronosActive) return;
            pawn.verbTracker?.VerbsTick();
            pawn.natives?.NativeVerbsTick();
            pawn.stances?.StanceTrackerTick();
            if (!ChronosActive) return;
            // Only already-drafted actions; no accelerated research, crafting or ordinary work.
            if (pawn.Drafted) pawn.jobs?.JobTrackerTick();
            pawn.equipment?.EquipmentTrackerTick();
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
                defaultDesc = $"세계 틱 감속, 자신의 이동·전투 행동은 정상 속도. 초당 매스 {ChronosCost:F2}, 신경열 +{ChronosHeatRate:F2}. 현재 열 {ChronosHeat:F1}/{ChronosHeatMax:F1}.",
                icon = ContentFinder<Texture2D>.Get("UI/AdaptiveExperiment/Core", false),
                defaultIconColor = new Color(0.4f, 0.8f, 1f),
                groupable = false,
                action = ToggleChronos
            };
            if (!chronosRequested && !CanPayChronos) cmd.Disable("매스 또는 신경열 여유 부족, 혹은 행동 불능.");
            return cmd;
        }
    }

    // TickManagerUpdate remains on the native scheduler. Fractional credit determines which
    // scheduled steps are real world ticks. On skipped steps only Chronos action counters run.
    // No writes to ticksGameInt, no global stat multipliers and no extra full Pawn.DoTick.
    internal static class ChronosClock
    {
        private static Game game;
        private static readonly List<Gene_AdaptiveCore> active = new List<Gene_AdaptiveCore>();
        private static readonly Dictionary<Gene_AdaptiveCore, float> extraCredit = new Dictionary<Gene_AdaptiveCore, float>();
        private static readonly Dictionary<Pawn, int> visualExtras = new Dictionary<Pawn, int>();
        private static float worldCredit;
        private static float previousRate = 1f;
        private static bool inUpdate;
        private static int worldTicks;
        internal static bool InUpdate => inUpdate;
        internal static int WorldTicks => worldTicks;

        private static void EnsureGame()
        {
            if (ReferenceEquals(game, Current.Game)) return;
            game = Current.Game;
            active.Clear();
            extraCredit.Clear();
            visualExtras.Clear();
            worldCredit = 0f;
            previousRate = 1f;
            if (game == null || Current.ProgramState != ProgramState.Playing) return;
            foreach (var map in Find.Maps)
                foreach (var p in map.mapPawns.AllPawnsSpawned)
                {
                    var core = Gene_AdaptiveCore.Get(p);
                    if (core != null && core.ChronosActive && !active.Contains(core))
                        active.Add(core);
                }
        }

        internal static void Register(Gene_AdaptiveCore core)
        {
            EnsureGame();
            if (!active.Contains(core)) active.Add(core);
        }

        internal static void BeginFrame()
        {
            EnsureGame();
            visualExtras.Clear();
            worldTicks = 0;
            inUpdate = true;
        }

        internal static void EndFrame() => inUpdate = false;

        internal static int ExtraVisualTicks(Pawn pawn)
            => visualExtras.TryGetValue(pawn, out int n) ? n : 0;

        internal static bool AdvanceWorldOrActors()
        {
            if (!inUpdate || Current.ProgramState != ProgramState.Playing) return true;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var core = active[i];
                if (core.ChronosActive) continue;
                core.StopChronos();
                extraCredit.Remove(core);
                active.RemoveAt(i);
            }
            float maxRate = 1f;
            foreach (var core in active) maxRate = Mathf.Max(maxRate, core.ChronosMultiplier);
            if (maxRate <= 1f)
            {
                worldCredit = 0f; previousRate = 1f; worldTicks++;
                return true;
            }
            if (!Mathf.Approximately(maxRate, previousRate))
            {
                // Begin a new slowdown period with one real tick, then fractional cadence.
                worldCredit = 1f - 1f / maxRate;
                extraCredit.Clear();
                previousRate = maxRate;
            }
            worldCredit += 1f / maxRate;
            if (worldCredit >= 0.999999f)
            {
                worldCredit = Mathf.Max(0f, worldCredit - 1f);
                worldTicks++;
                // The regular pawn tick will advance actions. Pay exactly one subjective tick.
                foreach (var core in active) core.AdvanceChronosClock();
                return true;
            }
            // During a skipped world tick, the fastest user always receives one action tick.
            // Slower users get a fractional share relative to the strongest Chronos.
            foreach (var core in active)
            {
                if (!core.ChronosActive) continue;
                float share = Mathf.Clamp01((core.ChronosMultiplier - 1f) / (maxRate - 1f));
                float credit = (extraCredit.TryGetValue(core, out float old) ? old : 0f) + share;
                if (credit < 0.999999f) { extraCredit[core] = credit; continue; }
                extraCredit[core] = Mathf.Max(0f, credit - 1f);
                try
                {
                    core.ExtraChronosActionTick();
                    Pawn pawn = core.ChronosPawn;
                    visualExtras[pawn] = (visualExtras.TryGetValue(pawn, out int n) ? n : 0) + 1;
                    core.AdvanceChronosClock();
                }
                catch (Exception ex)
                {
                    Log.Error("[AdaptiveExperiment] Chronos action tick stopped: " + ex);
                    core.StopChronos();
                }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(TickManager), nameof(TickManager.TickManagerUpdate))]
    public static class ChronosFrame
    {
        public static void Prefix() => ChronosClock.BeginFrame();
        public static void Postfix(ref int ___ticksThisFrame)
        {
            ___ticksThisFrame = ChronosClock.WorldTicks;
        }
        public static Exception Finalizer(Exception __exception)
        {
            ChronosClock.EndFrame();
            return __exception;
        }
    }

    [HarmonyPatch(typeof(TickManager), nameof(TickManager.DoSingleTick))]
    public static class ChronosWorldStep
    {
        public static bool Prefix() => ChronosClock.AdvanceWorldOrActors();
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.ProcessPostTickVisuals))]
    public static class ChronosVisuals
    {
        public static void Prefix(Pawn __instance, ref int __0)
            => __0 += ChronosClock.ExtraVisualTicks(__instance);
    }
}
