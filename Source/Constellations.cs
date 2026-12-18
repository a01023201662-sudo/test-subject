using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    public sealed class ConstellationRequirement
    {
        public SkillDef skill;
        public int level;
    }
    public sealed class ConstellationNodeDef : Def
    {
        public int group;
        public int order;
        public int cost=1;
        public float x=.5f,y=.5f;
        public bool implemented;
        public List<ConstellationRequirement> requirements=new List<ConstellationRequirement>();
        public List<ConstellationNodeDef> prerequisites=new List<ConstellationNodeDef>();
        public List<StatModifier> statFactors=new List<StatModifier>();
        public List<StatModifier> statOffsets=new List<StatModifier>();
        public AbilityDef ability;
        public override IEnumerable<string> ConfigErrors()
        {
            foreach(var e in base.ConfigErrors())yield return e;
            if(group<0||group>12||order<0||cost!=1)yield return "Invalid constellation node group, order or cost";
            if(requirements.Any(r=>r.skill==null||r.level<0||r.level>30))yield return "Invalid skill requirement";
            if(prerequisites.Contains(this))yield return "Self prerequisite";
        }
    }
    internal static class ConstellationCatalog
    {
        private static List<ConstellationNodeDef>[] groups;
        internal static List<ConstellationNodeDef> Group(int group)
        {
            if(groups==null)
            {
                var g=new List<ConstellationNodeDef>[13];
                for(int i=0;i<13;i++)g[i]=new List<ConstellationNodeDef>();
                foreach(var n in DefDatabase<ConstellationNodeDef>.AllDefsListForReading)
                    if(n.group>=0&&n.group<13)g[n.group].Add(n);
                foreach(var list in g)list.Sort((a,b)=>a.order.CompareTo(b.order));
                groups=g;
            }
            return groups[Mathf.Clamp(group,0,12)];
        }
        internal static ConstellationNodeDef Find(string id)=>DefDatabase<ConstellationNodeDef>.GetNamedSilentFail(id);
    }
    public sealed partial class Gene_AdaptiveCore
    {
        private List<int> bloodMistExpiry=new List<int>();
        public int TrainedLevel(SkillDef skill)
        {
            if(skill==null||pawn?.skills==null)return 0;
            foreach(var s in pawn.skills.skills)if(s.def==skill)return Mathf.Clamp(s.levelInt,0,30);
            return 0;
        }
        public bool OwnsNode(ConstellationNodeDef node)=>node!=null&&UnlockedNodes!=null&&UnlockedNodes.Contains(node.defName);
        public bool HasNode(string id)=>Active&&UnlockedNodes!=null&&UnlockedNodes.Contains(id);
        public bool MeetsRequirements(ConstellationNodeDef node)=>node!=null&&node.requirements.All(r=>TrainedLevel(r.skill)>=r.level)&&node.prerequisites.All(OwnsNode);
        public string NodeBlockReason(ConstellationNodeDef node)
        {
            if(node==null)return "노드를 선택하세요";
            if(OwnsNode(node))return "투자 완료";
            if(!node.implemented)return "기획 / 효과 구현 대기";
            if(!MeetsRequirements(node))return "요구 기술 또는 선행 노드 부족";
            if(AvailableConstellationPoints<node.cost)return "포인트 부족";
            return "";
        }
        public bool InvestNode(ConstellationNodeDef node)
        {
            if(!UnityData.IsInMainThread||NodeBlockReason(node)!="")return false;
            UnlockedNodes.Add(node.defName);
            InvestedPoints+=node.cost;
            if(node.ability!=null)pawn.abilities?.GainAbility(node.ability);
            RefreshNodeStats(node);
            return true;
        }
        private void RefreshNodeStats(ConstellationNodeDef node)
        {
            foreach(var s in node.statFactors.Concat(node.statOffsets))s.stat?.Worker.ClearCacheForThing(pawn);
        }
        public void ResetConstellations()
        {
            if(!Prefs.DevMode||!UnityData.IsInMainThread)return;
            var old=UnlockedNodes.Select(ConstellationCatalog.Find).Where(n=>n!=null).ToList();
            UnlockedNodes.Clear();InvestedPoints=0;bloodMistExpiry.Clear();
            foreach(var n in old)
            {
                if(n.ability!=null)pawn.abilities?.RemoveAbility(n.ability);
                RefreshNodeStats(n);
            }
        }
        private void ExposeConstellations()
        {
            Scribe_Collections.Look(ref bloodMistExpiry,"aeBloodMistExpiry",LookMode.Value);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                bloodMistExpiry??=new List<int>();
                UnlockedNodes??=new List<string>();
                UnlockedNodes=UnlockedNodes.Where(id=>!string.IsNullOrEmpty(id)).Distinct().ToList();
                InvestedPoints=UnlockedNodes.Count;
            }
        }
        internal int BloodMistStacks
        {
            get
            {
                if(!HasNode("AE_Star_Melee_BloodMist"))return 0;
                int count=0,now=GenTicks.TicksGame;
                foreach(int expiry in bloodMistExpiry)if(expiry>now)count++;
                return count;
            }
        }
        internal void RegisterBloodMistKill()
        {
            if(!HasNode("AE_Star_Melee_BloodMist"))return;
            int now=GenTicks.TicksGame;
            bloodMistExpiry.RemoveAll(t=>t<=now);
            bloodMistExpiry.Add(now+1800);
        }
        internal float StarMeleeFactor
        {
            get
            {
                float bonus=BloodMistStacks*.05f;
                if(HasNode("AE_Star_Melee_Desperate"))
                    bonus+=.5f*(1f-Mathf.Clamp01(pawn.health.summaryHealth.SummaryHealthPercent));
                return 1f+bonus;
            }
        }
    }

    [HarmonyPatch(typeof(StatWorker),nameof(StatWorker.GetValue),new Type[]{typeof(StatRequest),typeof(bool)})]
    public static class ConstellationStatPatch
    {
        public static void Postfix(StatRequest __0,bool __1,StatDef ___stat,ref float __result)
        {
            if(!__1||!(__0.Thing is Pawn p))return;
            var core=Gene_AdaptiveCore.Get(p);
            if(core==null||core.UnlockedNodes==null||core.UnlockedNodes.Count==0)return;
            float factor=1f,offset=0f;
            foreach(string id in core.UnlockedNodes)
            {
                var n=ConstellationCatalog.Find(id);if(n==null||!n.implemented)continue;
                foreach(var s in n.statFactors)if(s.stat==___stat)factor*=s.value;
                foreach(var s in n.statOffsets)if(s.stat==___stat)offset+=s.value;
            }
            __result=__result*factor+offset;
        }
    }
    [HarmonyPatch(typeof(Verb),"WarmupTime",MethodType.Getter)]
    public static class StarMeleeMastery
    {
        public static void Postfix(Verb __instance,ref float __result)
        {
            if(__instance.IsMeleeAttack&&Gene_AdaptiveCore.Get(__instance.CasterPawn)?.HasNode("AE_Star_Melee_Mastery")==true)__result=0f;
        }
    }
    [HarmonyPatch(typeof(Verb_MeleeAttackDamage),"DamageInfosToApply")]
    public static class StarMeleeDamage
    {
        public static void Postfix(Verb_MeleeAttackDamage __instance,ref IEnumerable<DamageInfo> __result)
        {
            var core=Gene_AdaptiveCore.Get(__instance.CasterPawn);
            if(core==null)return;
            float factor=core.StarMeleeFactor;
            if(factor!=1f)__result=Scale(__result,factor);
        }
        private static IEnumerable<DamageInfo> Scale(IEnumerable<DamageInfo> source,float factor)
        {
            foreach(var entry in source){var d=entry;d.SetAmount(d.Amount*factor);yield return d;}
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.Kill),new Type[]{typeof(DamageInfo?),typeof(Hediff)})]
    public static class StarBloodMist
    {
        public static void Prefix(Pawn __instance,out bool __state)=>__state=__instance.Dead;
        public static void Postfix(Pawn __instance,DamageInfo? __0,bool __state)
        {
            if(__state||!__instance.Dead||!__0.HasValue||!(__0.Value.Instigator is Pawn attacker)||attacker==__instance||!attacker.HostileTo(__instance))return;
            Gene_AdaptiveCore.Get(attacker)?.RegisterBloodMistKill();
        }
    }
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage),new Type[]{typeof(DamageInfo)})]
    public static class StarJointShot
    {
        public static void Postfix(Thing __instance,DamageInfo __0,DamageWorker.DamageResult __result)
        {
            if(!(__instance is Pawn target)||target.Dead||__result==null||__result.totalDamageDealt<=0f||__0.Weapon?.IsRangedWeapon!=true||!(__0.Instigator is Pawn shooter)||!shooter.HostileTo(target))return;
            if(Gene_AdaptiveCore.Get(shooter)?.HasNode("AE_Star_Shooting_Joint")==true)
            {
                var def=DefDatabase<HediffDef>.GetNamedSilentFail("AE_JointShotSlow");
                if(def==null)return;
                var h=target.health.hediffSet.GetFirstHediffOfDef(def)??target.health.AddHediff(def);
                h.TryGetComp<HediffComp_Disappears>()?.SetDuration(180);
            }
        }
    }
}
