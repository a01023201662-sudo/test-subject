using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed partial class Gene_AdaptiveCore
    {
        // All paired organs must qualify independently. Missing/artificial parts
        // never count toward a composite milestone.
        private int CompositeTier(params string[] names)
        {
            if(!MilestonesEnabled)return 0;
            int tier=4;
            foreach(string name in names)
            {
                if(name=="Skin"){tier=Math.Min(tier,SkinTier);continue;}
                bool found=false;
                foreach(var p in pawn.RaceProps.body.AllParts)
                {
                    if(name=="Skeleton"? !IsSkeletalPart(p.def):p.def.defName!=name)continue;
                    found=true;tier=Math.Min(tier,OrganTier(p));
                    if(tier<2)return 0;
                }
                if(!found)return 0;
            }
            return Math.Max(0,tier-1);
        }
        public int SensoryTier=>CompositeTier("Eye","Ear","Nose","Tongue","Skin");
        public int ParallelTier=>CompositeTier("Brain","Spine");
        public int CirculationTier=>CompositeTier("Heart","Lung");
        public int MetabolismTier=>CompositeTier("Stomach","Intestines","Liver","Kidney");
        public int CoordinationTier=>CompositeTier("Skeleton","Spine","Arm","Leg");
        public int PrecisionTier=>CompositeTier("Brain","Eye","Hand");
        public int ResonanceTier=>CompositeTier("Brain","Ear","Tongue","Jaw");
        public int SensoryRadius=>SensoryTier==0?0:4+4*SensoryTier;
        public float ParallelHeatFactor=>1f-.1f*ParallelTier;
        public int ClotInterval=>CirculationTier switch{1=>360,2=>180,3=>60,_=>0};
        public float ClotQuality=>CirculationTier switch{1=>.5f,2=>.75f,3=>1f,_=>0f};
        public float CompositeProductionFactor=>1f+.1f*MetabolismTier;
        public float CoordinationFactor=>1f-.2f*CoordinationTier;
        public float PrecisionBonus=>PrecisionTier switch{1=>.25f,2=>.5f,3=>1f,_=>0f};
        public float ResonanceOffset=>ResonanceTier switch{1=>.03f,2=>.06f,3=>.10f,_=>0f};
        public bool CompleteBody
        {
            get
            {
                if(!MilestonesEnabled||SkinTier<4)return false;
                // Previously grown tissue retains its stored growth after loss; prostheses do not qualify.
                // This preserves the earned repair discount when a mature limb is severed.
                foreach(var p in pawn.RaceProps.body.AllParts)
                    if(Efficiency(p)<2f-0.00001f||!PartEfficiency.IsNatural(pawn.health.hediffSet,p))return false;
                return true;
            }
        }
        public float CompleteProductionFactor=>CompleteBody?1.2f:1f;
        public float CompleteUpkeepFactor=>CompleteBody?.5f:1f;
        public float CompleteRepairFactor=>CompleteBody?.75f:1f;
        public float CompleteAbilityFactor=>CompleteBody?.8f:1f;
        internal bool PayingChronosHeat;
        private void TickComposite(int delta)
        {
            if(!MilestonesEnabled||pawn.health.hediffSet.BleedRateTotal<=0f)return;
            int interval=ClotInterval;
            if(interval==0||!pawn.IsHashIntervalTick(interval,delta))return;
            float quality=ClotQuality;
            // Treat only actively bleeding, currently tendable injuries and fresh
            // amputations. This uses the native tending API, not HP restoration.
            var bleeding=pawn.health.hediffSet.hediffs.Where(h=>
                (h is Hediff_Injury||h is Hediff_MissingPart)&&h.Bleeding&&h.TendableNow()&&!h.IsTended()).ToList();
            int batch=0;
            foreach(var h in bleeding)
                if(pawn.health.hediffSet.hediffs.Contains(h))
                    // Native TendDuration adds +/-0.25 before clamping to maxQuality.
                    // Set the input high enough to obtain the exact agreed quality.
                    h.Tended(quality+.25f,quality,batch++);
        }
        public string ClotStatus=>ClotInterval==0?"잠김 · 심장·양쪽 폐 150% 필요":$"{ClotInterval/60f:F0}초마다 · 치료 품질 {ClotQuality:P0}";
    }

    [HarmonyPatch(typeof(StatWorker),nameof(StatWorker.GetValue),new Type[]{typeof(StatRequest),typeof(bool)})]
    public static class CompositeStats
    {
        [HarmonyPostfix,HarmonyPriority(Priority.Last)]
        public static void Postfix(StatRequest __0,bool __1,StatDef ___stat,ref float __result)
        {
            if(!__1||!(__0.Thing is Pawn p))return;
            if(___stat!=StatDefOf.PsychicEntropyGain&&___stat!=StatDefOf.StaggerDurationFactor&&___stat!=StatDefOf.MentalBreakThreshold)return;
            var c=Gene_AdaptiveCore.Get(p);if(c==null||!c.MilestonesEnabled)return;
            if(___stat==StatDefOf.PsychicEntropyGain)__result*=c.ParallelHeatFactor;
            else if(___stat==StatDefOf.StaggerDurationFactor)__result*=c.CoordinationFactor;
            else __result=Mathf.Max(0f,__result-c.ResonanceOffset);
        }
    }

    // Normal scaled entropy uses PsychicEntropyGain. Explicit unscaled positive
    // gains also benefit, except Chronos, whose displayed rate is already reduced.
    [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker),nameof(Pawn_PsychicEntropyTracker.TryAddEntropy))]
    public static class CompositeUnscaledHeat
    {
        public static void Prefix(Pawn ___pawn,ref float __0,bool __2)
        {
            var c=Gene_AdaptiveCore.Get(___pawn);
            if(c==null)return;
            if(__0>0f&&!__2&&!c.PayingChronosHeat)__0*=c.ParallelHeatFactor;
            else if(__0<0f&&__2)__0/=c.ParallelHeatFactor;
        }
    }

    [HarmonyPatch(typeof(QualityUtility),nameof(QualityUtility.GenerateQualityCreatedByPawn),new Type[]{typeof(Pawn),typeof(SkillDef),typeof(bool)})]
    public static class CompositeQuality
    {
        public static void Postfix(Pawn __0,SkillDef __1,ref QualityCategory __result)
        {
            if(__1!=SkillDefOf.Crafting&&__1!=SkillDefOf.Construction)return;
            var c=Gene_AdaptiveCore.Get(__0);
            if(c==null||(int)__result>=(int)QualityCategory.Legendary)return;
            float bonus=c.PrecisionBonus;
            // Fractional grade is a probability of one additional quality level.
            // The native inspiration/role bonuses and legendary cap remain intact.
            if(bonus>=1f||(bonus>0f&&Rand.Chance(bonus)))
                __result=(QualityCategory)Math.Min((int)QualityCategory.Legendary,(int)__result+1);
        }
    }

    [HarmonyPatch(typeof(Pawn_AgeTracker),"BiologicalTicksPerTick",MethodType.Getter)]
    public static class CompositeAge
    {
        public static void Postfix(Pawn ___pawn,ref float __result)
        {if(Gene_AdaptiveCore.Get(___pawn)?.CompleteBody==true)__result=0f;}
    }

    // Vanilla invisibility component: temporary forced visibility while a hostile
    // target is inside an awake player's detector radius. No permanent removal
    // of invisibility, fog bypass or guessed third-party mod hooks.
    [HarmonyPatch(typeof(HediffComp_Invisibility),"ForcedVisible",MethodType.Getter)]
    public static class CompositeDetection
    {
        [HarmonyPostfix]
        public static void Postfix(HediffComp_Invisibility __instance,ref bool __result)
        {
            if(__result)return;
            var target=__instance.parent.pawn;
            if(target==null||!target.Spawned||target.Dead||target.Faction==Faction.OfPlayer)return;
            foreach(var detector in target.Map.mapPawns.FreeColonistsSpawned)
            {
                if(detector.Dead||detector.Downed||!detector.Awake()||detector.Suspended||!detector.HostileTo(target))continue;
                var core=Gene_AdaptiveCore.Get(detector);
                if(core==null)continue;
                int radius=core.SensoryRadius;
                if(radius>0&&detector.Position.DistanceTo(target.Position)<=radius){__result=true;return;}
            }
        }
    }
}
