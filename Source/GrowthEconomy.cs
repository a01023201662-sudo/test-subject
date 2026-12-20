using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed partial class Gene_AdaptiveCore
    {
        // Opt-in budgets: existing saves never start spending stock without player consent.
        public float CapacityBudget;
        public float OrganBudget;
        public float ReserveFraction;
        private Dictionary<int, int> organPriorities = new Dictionary<int, int>();
        private Dictionary<int,int> groupPriorities=new Dictionary<int,int>();
        private List<int> priorityOverrides=new List<int>();
        private List<PriorityPreset> priorityPresets=new List<PriorityPreset>();
        public sealed class PriorityPreset:IExposable
        {
            public int slot,skin;
            public Dictionary<int,int> parts=new Dictionary<int,int>(),groups=new Dictionary<int,int>();
            public List<int> overrides=new List<int>();
            public void ExposeData()
            {
                Scribe_Values.Look(ref slot,"slot",0);
                Scribe_Values.Look(ref skin,"skin",50);
                Scribe_Collections.Look(ref parts,"parts",LookMode.Value,LookMode.Value);
                Scribe_Collections.Look(ref groups,"groups",LookMode.Value,LookMode.Value);
                Scribe_Collections.Look(ref overrides,"overrides",LookMode.Value);
                if(Scribe.mode==LoadSaveMode.PostLoadInit)
                {parts??=new Dictionary<int,int>();groups??=new Dictionary<int,int>();overrides??=new List<int>();}
            }
        }
        public static int BodyGroup(BodyPartRecord p)
        {
            string n=p.def.defName;
            if(n=="Heart")return 6;
            if(n=="Lung")return 7;
            if(n=="Stomach"||n=="Jaw"||n=="Teeth")return 8;
            if(n=="Liver")return 9;
            if(n=="Kidney")return 10;
            if(n=="Brain"||n=="Spine")return 5;
            if(n=="Eye"||n=="Ear"||n=="Nose"||n=="Tongue")return 4;
            for(var a=p;a!=null;a=a.parent)
            {
                string name=a.def.defName;
                if(name=="Leg"||name=="Foot")return 0;
                if(name=="Arm"||name=="Shoulder"||name=="Hand")return 1;
            }
            return 2;
        }
        // On old saves infer a representative group value, but retain all
        // effective per-part weights. Differences become explicit overrides.
        private void EnsurePriorityGroups()
        {
            if(groupPriorities.Count==11)return;
            var all=pawn.RaceProps.body.AllParts;
            for(int g=0;g<11;g++)
            {
                if(groupPriorities.ContainsKey(g))continue;
                int group=g;
                var parts=all.Where(p=>BodyGroup(p)==group).ToList();
                int value=g==3?SkinPriority:parts.Count==0?50:Mathf.RoundToInt((float)parts.Average(Priority));
                groupPriorities[g]=value;
                foreach(var p in parts)
                    if(Priority(p)!=value&&!priorityOverrides.Contains(PartKey(p)))priorityOverrides.Add(PartKey(p));
            }
        }
        public int GroupPriority(int group)
        {EnsurePriorityGroups();return group==3?SkinPriority:groupPriorities.TryGetValue(group,out int v)?Mathf.Clamp(v,0,100):50;}
        public bool InheritsPriority(BodyPartRecord part)
        {EnsurePriorityGroups();return !priorityOverrides.Contains(PartKey(part));}
        public void SetInheritedPriority(BodyPartRecord part,bool inherit)
        {
            EnsurePriorityGroups();int key=PartKey(part);if(key<0)return;
            if(inherit){priorityOverrides.Remove(key);organPriorities[key]=GroupPriority(BodyGroup(part));}
            else if(!priorityOverrides.Contains(key))priorityOverrides.Add(key);
        }
        public void SetGroupPriority(int group,int value)
        {
            EnsurePriorityGroups();value=Mathf.Clamp(value,0,100);groupPriorities[group]=value;
            if(group==3){SetSkinPriority(value);return;}
            foreach(var p in pawn.RaceProps.body.AllParts)
                if(BodyGroup(p)==group&&!priorityOverrides.Contains(PartKey(p)))organPriorities[PartKey(p)]=value;
        }
        public void ResetPriorityGroups()
        {organPriorities.Clear();groupPriorities.Clear();priorityOverrides.Clear();skinPriority=50;EnsurePriorityGroups();}
        public bool HasPriorityPreset(int slot)=>priorityPresets.Any(p=>p.slot==slot);
        public void SavePriorityPreset(int slot)
        {
            EnsurePriorityGroups();priorityPresets.RemoveAll(p=>p.slot==slot);
            priorityPresets.Add(new PriorityPreset{slot=slot,skin=SkinPriority,parts=new Dictionary<int,int>(organPriorities),groups=new Dictionary<int,int>(groupPriorities),overrides=new List<int>(priorityOverrides)});
        }
        public void LoadPriorityPreset(int slot)
        {
            var p=priorityPresets.FirstOrDefault(a=>a.slot==slot);if(p==null)return;
            organPriorities=new Dictionary<int,int>(p.parts);groupPriorities=new Dictionary<int,int>(p.groups);
            priorityOverrides=new List<int>(p.overrides);skinPriority=Mathf.Clamp(p.skin,0,100);EnsurePriorityGroups();
        }
        // Maximum naturally earned efficiency, independent from efficiency purchased with biomass.
        private Dictionary<int, float> naturalPotential = new Dictionary<int, float>();
        private const float PassiveEfficiencyPerDay = 0.001f;
        // A virtual whole-body tissue, not a new BodyPartDef. Dedicated saved fields avoid index collisions.
        private float skinEfficiency = InitialEfficiency;
        private float skinPotential = InitialEfficiency;
        private int skinPriority = 50;
        private int priorityScaleVersion = 1;
        private const float SkinWeight = 4f;
        public float SkinEfficiency => Mathf.Clamp(skinEfficiency, InitialEfficiency, MaximumEfficiency);
        public float SkinPotential => Mathf.Clamp(Mathf.Max(SkinEfficiency, skinPotential), InitialEfficiency, MaximumEfficiency);
        public int SkinPriority => Mathf.Clamp(skinPriority, 0, 100);
        public void SetSkinPriority(int value) => skinPriority = Mathf.Clamp(value, 0, 100);
        public void DebugCompleteBody()
        {
            if(!Prefs.DevMode||!UnityData.IsInMainThread||pawn?.health==null||pawn.Dead)return;
            foreach(var part in pawn.RaceProps.body.AllParts)
            {
                if(!PartEfficiency.IsNatural(pawn.health.hediffSet,part))continue;
                int key=PartKey(part);
                if(key<0)continue;
                organEfficiency[key]=MaximumEfficiency;
                naturalPotential[key]=MaximumEfficiency;
            }
            skinEfficiency=skinPotential=MaximumEfficiency;
            Refresh();
        }
        public void DebugSetSkin(float value) { skinEfficiency = Mathf.Clamp(value, InitialEfficiency, MaximumEfficiency); Refresh(); }
        public float AverageGrowthEfficiency
        {
            get
            {
                float sum = SkinEfficiency;
                int count = 1;
                foreach (var part in pawn.RaceProps.body.AllParts) { sum += Efficiency(part); count++; }
                return sum / count;
            }
        }

        public float FoodFactor => Mathf.Clamp01((pawn.needs?.food?.CurLevelPercentage ?? 1f) / 0.30f);
        public float RestFactor => Mathf.Clamp01((pawn.needs?.rest?.CurLevelPercentage ?? 1f) / 0.25f);
        public float MoodFactor => 0.35f + 0.65f * Mathf.Clamp01(pawn.needs?.mood?.CurLevelPercentage ?? 1f);
        public float HealthFactor => Mathf.Clamp01(pawn.health?.summaryHealth?.SummaryHealthPercent ?? 1f);
        public float MetabolicCondition => FoodFactor * RestFactor * MoodFactor * HealthFactor;

        private bool NaturalAvailable(BodyPartRecord part)
            => !pawn.health.hediffSet.PartIsMissing(part) && PartEfficiency.IsNatural(pawn.health.hediffSet, part);

        private float MetabolicGroup(string name)
        {
            float sum = 0f;
            int count = 0;
            foreach (var part in pawn.RaceProps.body.AllParts)
            {
                if (part.def.defName != name) continue;
                // An artificial or missing organ cannot grant natural metabolic advancement.
                sum += NaturalAvailable(part) ? Efficiency(part) : InitialEfficiency;
                count++;
            }
            return count > 0 ? sum / count : InitialEfficiency;
        }

        public float MetabolicEfficiency => (MetabolicGroup("Heart") + MetabolicGroup("Lung")
            + MetabolicGroup("Liver") + MetabolicGroup("Stomach") + MetabolicGroup("Kidney")) / 5f;
        private float MetabolicProgress => Mathf.InverseLerp(0.5f, 2f, MetabolicEfficiency);
        public float MaxDailyProduction => (18f + 18f * MetabolicProgress) * CompositeProductionFactor * CompleteProductionFactor;
        public float DailyUpkeep => (6f + 3f * MetabolicProgress) * CompleteUpkeepFactor;
        public float DailyProduction => MaxDailyProduction * MetabolicCondition;
        public float BiomassDailyRate => DailyProduction - DailyUpkeep;
        public float StabilityReference
        {
            get
            {
                return 100f + 200f * AverageGrowthEfficiency;
            }
        }
        public float Stability => Mathf.Clamp01(Biomass / StabilityReference);
        public float ReserveAmount => BiomassCapacity * Mathf.Clamp01(ReserveFraction);

        public int Priority(BodyPartRecord part)
            => organPriorities.TryGetValue(PartKey(part), out int value) ? Mathf.Clamp(value, 0, 100) : 50;
        public void SetPriority(BodyPartRecord part, int value)
        {
            int key = PartKey(part);
            if(key>=0)
            {
                EnsurePriorityGroups();
                organPriorities[key]=Mathf.Clamp(value,0,100);
                if(!priorityOverrides.Contains(key))priorityOverrides.Add(key);
            }
        }

        public float Potential(BodyPartRecord part)
        {
            float current = Efficiency(part);
            float earned = naturalPotential.TryGetValue(PartKey(part), out float value) ? value : InitialEfficiency;
            return Mathf.Clamp(Mathf.Max(current, earned), InitialEfficiency, MaximumEfficiency);
        }

        private static float RawWeight(BodyPartRecord part)
        {
            switch (part.def.defName)
            {
                case "Brain": return 10f;
                case "Heart": return 8f;
                case "Liver": case "Spine": return 6f;
                case "Lung": case "Stomach": return 4f;
                case "Kidney": case "Eye": case "Arm": case "Leg": return 3f;
                case "Hand": case "Foot": return 2f;
                case "Finger": case "Toe": return 0.25f;
                default: return 1f;
            }
        }

        private float WeightTotal
        {
            get
            {
                float sum = SkinWeight;
                foreach (var part in pawn.RaceProps.body.AllParts) sum += RawWeight(part);
                return Mathf.Max(1f, sum);
            }
        }

        // Integrate cost across tier boundaries: normalized weights sum to 100.
        // Per 10 percentage points: 3 * weight * (0.5 / 1.5 / 2.5).
        private static float GrowthCostIntegral(float efficiency)
        {
            float low = Mathf.Clamp(efficiency - 0.5f, 0f, 0.5f);
            float mid = Mathf.Clamp(efficiency - 1f, 0f, 0.5f);
            float high = Mathf.Clamp(efficiency - 1.5f, 0f, 0.5f);
            return 1500f * low + 4500f * mid + 7500f * high;
        }
        private static float EfficiencyFromIntegral(float cost)
        {
            if (cost <= 750f) return 0.5f + cost / 1500f;
            if (cost <= 3000f) return 1f + (cost - 750f) / 4500f;
            return Mathf.Min(2f, 1.5f + (cost - 3000f) / 7500f);
        }

        private sealed class GrowthCandidate
        {
            public BodyPartRecord Part; // null represents virtual skin only
            public float Demand;
            public float Weight;
            public float Target;
            public int Priority;
        }

        private List<GrowthCandidate> Candidates(float forecastDays = 0f)
        {
            var result = new List<GrowthCandidate>();
            float totalWeight = WeightTotal;
            foreach (var part in pawn.RaceProps.body.AllParts)
            {
                int priority = Priority(part);
                if (priority == 0 || !NaturalAvailable(part)) continue;
                float current = Efficiency(part);
                float target = Potential(part);
                if (target < 1f) target = Mathf.Min(1f, target + PassiveEfficiencyPerDay * forecastDays);
                if (target - current <= 0.000001f) continue;
                float weight = RawWeight(part) / totalWeight;
                float cost = (GrowthCostIntegral(target) - GrowthCostIntegral(current)) * weight;
                result.Add(new GrowthCandidate { Part = part, Demand = cost, Weight = weight, Target = target, Priority = priority });
            }
            if (SkinPriority > 0)
            {
                float target = SkinPotential;
                if (target < 1f) target = Mathf.Min(1f, target + PassiveEfficiencyPerDay * forecastDays);
                if (target - SkinEfficiency > 0.000001f)
                {
                    float weight = SkinWeight / totalWeight;
                    result.Add(new GrowthCandidate { Part = null, Target = target, Weight = weight,
                        Demand = (GrowthCostIntegral(target) - GrowthCostIntegral(SkinEfficiency)) * weight, Priority = SkinPriority });
                }
            }
            return result;
        }

        public float ReadyOrganCost
        {
            get
            {
                float sum = 0f;
                foreach (var c in Candidates()) sum += c.Demand;
                return sum;
            }
        }

        public static float CapacityUnitCost(float capacity)
        {
            if (capacity < 1000f) return 1f;
            if (capacity < 2000f) return 1.5f;
            if (capacity < 3500f) return 2f;
            if (capacity < 5000f) return 3f;
            if (capacity < 7500f) return 4f;
            if (capacity < 10000f) return 5f;
            return 6f + Mathf.Floor((capacity - 10000f) / 2500f);
        }

        private static float NextCapacityBand(float capacity)
        {
            if (capacity < 1000f) return 1000f;
            if (capacity < 2000f) return 2000f;
            if (capacity < 3500f) return 3500f;
            if (capacity < 5000f) return 5000f;
            if (capacity < 7500f) return 7500f;
            if (capacity < 10000f) return 10000f;
            return 10000f + 2500f * (1f + Mathf.Floor((capacity - 10000f) / 2500f));
        }

        private float InvestCapacity(float budget)
        {
            float remaining = budget;
            while (remaining > 0.00001f)
            {
                float cost = CapacityUnitCost(BiomassCapacity);
                float next = NextCapacityBand(BiomassCapacity);
                if (next <= BiomassCapacity || cost <= 0f) break;
                float increase = Mathf.Min(next - BiomassCapacity, remaining / cost);
                float old = BiomassCapacity;
                BiomassCapacity = Mathf.Min(next, old + increase);
                float spent = (BiomassCapacity - old) * cost;
                if (spent <= 0f) break;
                remaining = Mathf.Max(0f, remaining - spent);
            }
            return budget - remaining;
        }

        private float InvestOrgans(List<GrowthCandidate> candidates, float budget)
        {
            float remaining = budget;
            bool changed = false;
            // Proportional priorities, redistributing only within the organ budget.
            while (remaining > 0.00001f && candidates.Count > 0)
            {
                int prioritySum = 0;
                foreach (var c in candidates) prioritySum += c.Priority;
                float round = remaining;
                for (int i = candidates.Count - 1; i >= 0; i--)
                {
                    var c = candidates[i];
                    float share = Mathf.Min(remaining, Mathf.Min(c.Demand, round * c.Priority / prioritySum));
                    float old = c.Part == null ? SkinEfficiency : Efficiency(c.Part);
                    float oldCost = GrowthCostIntegral(old);
                    float next = Mathf.Clamp(EfficiencyFromIntegral(oldCost + share / c.Weight), old, c.Target);
                    float spent = Mathf.Clamp((GrowthCostIntegral(next) - oldCost) * c.Weight, 0f, share);
                    if (spent > 0f)
                    {
                        if (c.Part == null) skinEfficiency = next;
                        else organEfficiency[PartKey(c.Part)] = next;
                        remaining = Mathf.Max(0f, remaining - spent);
                        c.Demand = Mathf.Max(0f, c.Demand - spent);
                        changed = true;
                    }
                    if (c.Demand <= 0.00001f || spent <= 0f) candidates.RemoveAt(i);
                }
                if (round - remaining <= 0.00001f) break;
            }
            if (changed) Refresh();
            return budget - remaining;
        }

        // The displayed forecast and the actual hourly transaction share this allocation rule.
        public readonly struct GrowthPlan
        {
            public readonly float Available;
            public readonly float Capacity;
            public readonly float Organ;
            public GrowthPlan(float available, float capacity, float organ)
            { Available = available; Capacity = capacity; Organ = organ; }
        }

        public float LastCapacitySpent { get; private set; }
        public float LastOrganSpent { get; private set; }
        public float LastStockChange { get; private set; }
        public float LastGrowthDays { get; private set; }

        private GrowthPlan PlanGrowth(float days, float demand, float? afterRegeneration = null)
        {
            float available = afterRegeneration ?? Mathf.Max(0f, Biomass + BiomassDailyRate * days);
            float capacityRequest = Mathf.Max(0f, CapacityBudget) * days;
            float organRequest = Mathf.Min(Mathf.Max(0f, OrganBudget) * days, demand);
            float requested = capacityRequest + organRequest;
            float spendable = Mathf.Max(0f, available - ReserveAmount);
            if (requested <= 0f || spendable <= 0f) return new GrowthPlan(available, 0f, 0f);
            float reserveExpansion = Mathf.Clamp01(ReserveFraction) * capacityRequest / CapacityUnitCost(BiomassCapacity);
            float scale = Mathf.Min(1f, spendable / (requested + reserveExpansion));
            return new GrowthPlan(available, capacityRequest * scale, organRequest * scale);
        }

        public const float ForecastDays = 2500f / 60000f;
        public GrowthPlan ForecastGrowth()
        {
            float demand = 0f;
            foreach (var c in Candidates(ForecastDays)) demand += c.Demand;
            return PlanGrowth(ForecastDays, demand);
        }

        // Approximate the new capacity without mutating saved state, including band crossings.
        private float ForecastCapacity(float budget)
        {
            float cap = BiomassCapacity;
            while (budget > 0.00001f)
            {
                float unit = CapacityUnitCost(cap);
                float next = NextCapacityBand(cap);
                if (next <= cap || unit <= 0f) break;
                float increased = Mathf.Min(next - cap, budget / unit);
                float old = cap;
                cap = Mathf.Min(next, old + increased);
                float used = (cap - old) * unit;
                if (used <= 0f) break;
                budget = Mathf.Max(0f, budget - used);
            }
            return cap;
        }

        public float ForecastStockRate(GrowthPlan plan)
        {
            float cap = ForecastCapacity(plan.Capacity);
            return (Mathf.Clamp(plan.Available - plan.Capacity - plan.Organ, 0f, cap) - Biomass) / ForecastDays;
        }

        private void AdvanceGrowth(float days)
        {
            AdvanceAdaptation(days);
            var candidates = Candidates();
            float demand = 0f;
            foreach (var c in candidates) demand += c.Demand;
            float before = Biomass;
            float available = Mathf.Max(0f, Biomass + BiomassDailyRate * days);
            available = RunRegeneration(available, days);
            var plan = PlanGrowth(days, demand, available);
            LastCapacitySpent = InvestCapacity(plan.Capacity);
            LastOrganSpent = InvestOrgans(candidates, plan.Organ);
            Biomass = Mathf.Clamp(plan.Available - LastCapacitySpent - LastOrganSpent, 0f, BiomassCapacity);
            RefreshStabilityStats();
            LastStockChange = Biomass - before;
            LastGrowthDays = days;
        }

        private void ExposeGrowthData()
        {
            Scribe_Values.Look(ref CapacityBudget, "aeCapacityBudget", 0f);
            Scribe_Values.Look(ref OrganBudget, "aeOrganBudget", 0f);
            Scribe_Values.Look(ref ReserveFraction, "aeReserveFraction", 0f);
            Scribe_Collections.Look(ref organPriorities, "aeOrganPriorities", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref groupPriorities,"aeGroupPriorities",LookMode.Value,LookMode.Value);
            Scribe_Collections.Look(ref priorityOverrides,"aePriorityOverrides",LookMode.Value);
            Scribe_Collections.Look(ref priorityPresets,"aePriorityPresets",LookMode.Deep);
            Scribe_Collections.Look(ref naturalPotential, "aeNaturalPotential", LookMode.Value, LookMode.Value);
            Scribe_Values.Look(ref skinEfficiency, "aeSkinEfficiency", InitialEfficiency);
            Scribe_Values.Look(ref skinPotential, "aeSkinPotential", InitialEfficiency);
            Scribe_Values.Look(ref skinPriority, "aeSkinPriority", 2);
            Scribe_Values.Look(ref priorityScaleVersion, "aePriorityScaleVersion", 0);
            ExposeActivityData();
            ExposeRegenerationData();
            ExposeChronosData();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                organPriorities ??= new Dictionary<int, int>();
                groupPriorities??=new Dictionary<int,int>();priorityOverrides??=new List<int>();priorityPresets??=new List<PriorityPreset>();
                priorityPresets.RemoveAll(p=>p==null);
                if(priorityScaleVersion==0)
                {
                    foreach(int key in new List<int>(organPriorities.Keys))organPriorities[key]=Mathf.Clamp(organPriorities[key],0,4)*25;
                    skinPriority=Mathf.Clamp(skinPriority,0,4)*25;
                    priorityScaleVersion=1;
                }
                naturalPotential ??= new Dictionary<int, float>();
                CapacityBudget = float.IsFinite(CapacityBudget) ? Mathf.Max(0f, CapacityBudget) : 0f;
                OrganBudget = float.IsFinite(OrganBudget) ? Mathf.Max(0f, OrganBudget) : 0f;
                ReserveFraction = float.IsFinite(ReserveFraction) ? Mathf.Clamp01(ReserveFraction) : 0f;
            }
        }
    }
}
