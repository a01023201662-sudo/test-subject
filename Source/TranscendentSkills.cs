using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AdaptiveExperiment
{
    // Separate XML profiles for the twelve vanilla skills. Ten costs correspond
    // to 20->21 through 29->30. Other mod-added skills retain their native rules.
    public sealed class TranscendentSkillDef : Def
    {
        public SkillDef skill;
        public List<float> xpCosts=new List<float>();
        public override IEnumerable<string> ConfigErrors()
        {
            foreach(var e in base.ConfigErrors())yield return e;
            if(skill==null)yield return "Missing skill";
            if(xpCosts==null||xpCosts.Count!=10||xpCosts.Any(x=>!float.IsFinite(x)||x<=0f))
                yield return "Expected exactly ten positive XP costs";
        }
    }

    internal static class TranscendentSkills
    {
        internal const int MaxLevel=30;
        internal const float GainFactor=.01f;
        private static Dictionary<SkillDef,TranscendentSkillDef> profiles;
        internal static TranscendentSkillDef Profile(SkillRecord s)
        {
            if(s?.def==null)return null;
            if(profiles==null)
            {
                var p=new Dictionary<SkillDef,TranscendentSkillDef>();
                foreach(var d in DefDatabase<TranscendentSkillDef>.AllDefsListForReading)
                    if(d.skill!=null&&d.xpCosts?.Count==10&&d.xpCosts.All(x=>float.IsFinite(x)&&x>0f))p[d.skill]=d;
                profiles=p;
            }
            return profiles.TryGetValue(s.def,out var profile)?profile:null;
        }
        internal static Gene_AdaptiveCore Core(SkillRecord s)
            =>s==null||Gene_AdaptiveCore.Get(s.Pawn) is not Gene_AdaptiveCore c||Profile(s)==null?null:c;
        internal static int Cap(SkillRecord s)=>Core(s)!=null?MaxLevel:20;
        internal static float Cost(SkillRecord s,int from)
        {
            var p=Profile(s);
            return p!=null&&from>=20?p.xpCosts[Mathf.Clamp(from-20,0,9)]:SkillRecord.XpRequiredToLevelUpFrom(from);
        }
        internal static float Progress(SkillRecord s)
        {
            var c=Core(s);
            if(c==null||s.levelInt<20)return s.xpSinceLastLevel;
            if(s.levelInt>=MaxLevel)return Cost(s,MaxLevel-1);
            return c.TranscendentXp.TryGetValue(s.def.defName,out float xp)&&float.IsFinite(xp)?Mathf.Clamp(xp,0f,Cost(s,s.levelInt)):0f;
        }
        // Native fields carry the actual level and a mirrored XP value. Separate
        // saved XP distinguishes pre-update level-20 experience banks from new XP.
        internal static void Normalize(SkillRecord s,Gene_AdaptiveCore c)
        {
            if(s.levelInt<20){c.TranscendentXp.Remove(s.def.defName);return;}
            s.levelInt=Mathf.Clamp(s.levelInt,20,MaxLevel);
            s.xpSinceMidnight=0f;
            float xp=Progress(s);
            c.TranscendentXp[s.def.defName]=xp;
            s.xpSinceLastLevel=xp;
        }
        internal static void Add(SkillRecord s,Gene_AdaptiveCore c,float gained)
        {
            Normalize(s,c);
            if(!float.IsFinite(gained)||gained<=0f||s.levelInt>=MaxLevel)return;
            int old=s.levelInt;
            float xp=s.xpSinceLastLevel+gained;
            if(!float.IsFinite(xp))xp=float.MaxValue;
            while(s.levelInt<MaxLevel&&xp>=Cost(s,s.levelInt))
            {
                xp-=Cost(s,s.levelInt);
                s.levelInt++;
            }
            if(s.levelInt>=MaxLevel)xp=Cost(s,MaxLevel-1);
            s.xpSinceLastLevel=xp;
            c.TranscendentXp[s.def.defName]=xp;
            if(s.levelInt>old&&s.Pawn.IsColonist&&s.Pawn.SpawnedOrAnyParentSpawned)
                MoteMaker.ThrowText(s.Pawn.DrawPosHeld??s.Pawn.PositionHeld.ToVector3Shifted(),s.Pawn.MapHeld,s.def.LabelCap+"\n"+"TextMote_SkillUp".Translate(s.Level));
        }
        internal static void SetLevel(SkillRecord s,Gene_AdaptiveCore c,int value)
        {
            int old=s.levelInt;
            s.levelInt=Mathf.Clamp(value,0,MaxLevel);
            if(s.levelInt!=old&&(old>=20||s.levelInt>=20))
            {
                c.TranscendentXp.Remove(s.def.defName);
                s.xpSinceLastLevel=0f;
            }
            Normalize(s,c);
        }
        internal static QualityCategory SafeNativeQuality(int level,bool inspired,Pawn pawn)
        {
            // Vanilla's integer switch has no cases beyond 20. Preserve the
            // level-20 quality baseline, inspiration, role and composite bonuses.
            if(Gene_AdaptiveCore.Get(pawn)!=null)level=Math.Min(20,level);
            return QualityUtility.GenerateQualityCreatedByPawn(level,inspired);
        }
    }

    public sealed partial class Gene_AdaptiveCore
    {
        private bool skillDataNormalized;
        private void NormalizeTranscendentSkills()
        {
            if(skillDataNormalized||pawn?.skills==null)return;
            foreach(var s in pawn.skills.skills)
                if(TranscendentSkills.Profile(s)!=null)TranscendentSkills.Normalize(s,this);
            skillDataNormalized=true;
        }
        public int TotalTrainedSkillLevels
        {
            get
            {
                int sum=0;
                if(pawn?.skills==null)return sum;
                foreach(var s in pawn.skills.skills)
                    if(TranscendentSkills.Profile(s)!=null)sum+=Mathf.Clamp(s.levelInt,0,30);
                return sum;
            }
        }
        public int TotalConstellationPoints=>TotalTrainedSkillLevels/5;
        public int AvailableConstellationPoints=>Math.Max(0,TotalConstellationPoints-InvestedPoints);
    }

    [HarmonyPatch(typeof(SkillRecord),nameof(SkillRecord.Learn),new Type[]{typeof(float),typeof(bool),typeof(bool)})]
    public static class TranscendentLearn
    {
        // Preserve vanilla learning below 20, including its master-skill tale.
        // A grant crossing 20 is split at exactly the threshold: only the raw
        // surplus is evaluated at the new 1% rate without daily saturation.
        public struct Crossing
        {
            public Gene_AdaptiveCore Core;
            public float RawRemainder;
            public bool Direct,Ignore;
        }
        [HarmonyPrefix,HarmonyPriority(Priority.Last)]
        public static bool Prefix(SkillRecord __instance,ref float __0,bool __1,ref bool __2,out Crossing __state)
        {
            __state=default;
            var s=__instance;var c=TranscendentSkills.Core(s);
            if(c==null)return true;
            if(s.TotallyDisabled||!float.IsFinite(__0))return false;
            if(s.levelInt>=20)
            {
                // No skill decay or daily XP counter at transcendence.
                // ignoreLearnRate bypasses ordinary bonuses, not the 1% gate.
                TranscendentSkills.Normalize(s,c);
                if(__0>0f)TranscendentSkills.Add(s,c,__0*(__2?TranscendentSkills.GainFactor:s.LearnRateFactor(__1)));
                return false;
            }
            if(__0<=0f)return true;
            float rate=__2?1f:s.LearnRateFactor(__1);
            if(!float.IsFinite(rate)||rate<=0f)return true;
            float need=-s.xpSinceLastLevel;
            for(int i=s.levelInt;i<20;i++)need+=SkillRecord.XpRequiredToLevelUpFrom(i);
            need=Mathf.Max(0f,need);
            if(__0*rate<need)return true;
            __state=new Crossing{Core=c,RawRemainder=Mathf.Max(0f,__0-need/rate),Direct=__1,Ignore=__2};
            __0=need;__2=true;
            return true;
        }
        [HarmonyPostfix,HarmonyPriority(Priority.Last)]
        public static void Postfix(SkillRecord __instance,Crossing __state)
        {
            if(__state.Core==null||__instance.levelInt<20)return;
            TranscendentSkills.Normalize(__instance,__state.Core);
            float rate=__state.Ignore?TranscendentSkills.GainFactor:__instance.LearnRateFactor(__state.Direct);
            TranscendentSkills.Add(__instance,__state.Core,__state.RawRemainder*rate);
        }
    }
    [HarmonyPatch(typeof(SkillRecord),nameof(SkillRecord.LearnRateFactor))]
    public static class TranscendentRate
    {
        [HarmonyPostfix,HarmonyPriority(Priority.Last)]
        public static void Postfix(SkillRecord __instance,ref float __result)
        {
            if(__instance.levelInt>=20&&TranscendentSkills.Core(__instance)!=null)__result*=TranscendentSkills.GainFactor;
        }
    }
    [HarmonyPatch(typeof(SkillRecord),"LearningSaturatedToday",MethodType.Getter)]
    public static class TranscendentSaturation
    {
        public static void Postfix(SkillRecord __instance,ref bool __result)
        {if(__result&&__instance.levelInt>=20&&TranscendentSkills.Core(__instance)!=null)__result=false;}
    }
    [HarmonyPatch(typeof(SkillRecord),"Level",MethodType.Setter)]
    public static class TranscendentLevelSetter
    {
        public static bool Prefix(SkillRecord __instance,int __0)
        {
            var c=TranscendentSkills.Core(__instance);if(c==null)return true;
            TranscendentSkills.SetLevel(__instance,c,__0);return false;
        }
    }
    [HarmonyPatch(typeof(SkillRecord),nameof(SkillRecord.GetLevel))]
    public static class TranscendentLevel
    {
        [HarmonyPostfix,HarmonyPriority(Priority.Last)]
        public static void Postfix(SkillRecord __instance,bool __0,ref int __result)
        {
            if(TranscendentSkills.Core(__instance)==null||__instance.TotallyDisabled)return;
            int actual=__instance.levelInt+(__0?__instance.Aptitude:0);
            if(actual>20)__result=Mathf.Clamp(actual,0,30);
        }
    }
    [HarmonyPatch(typeof(SkillRecord),nameof(SkillRecord.GetLevelForUI))]
    public static class TranscendentLevelUI
    {
        [HarmonyPostfix,HarmonyPriority(Priority.Last)]
        public static void Postfix(SkillRecord __instance,bool __0,ref int __result)
        {
            if(TranscendentSkills.Core(__instance)==null||__instance.PermanentlyDisabled)return;
            int actual=__instance.levelInt+(__0?__instance.Aptitude:0);
            if(actual>20)__result=Mathf.Clamp(actual,0,30);
        }
    }
    [HarmonyPatch(typeof(SkillRecord),"XpRequiredForLevelUp",MethodType.Getter)]
    public static class TranscendentRequiredXP
    {
        public static void Postfix(SkillRecord __instance,ref float __result)
        {if(__instance.levelInt>=20&&TranscendentSkills.Core(__instance)!=null)__result=TranscendentSkills.Cost(__instance,__instance.levelInt);}
    }
    [HarmonyPatch(typeof(SkillRecord),"XpTotalEarned",MethodType.Getter)]
    public static class TranscendentTotalXP
    {
        public static void Postfix(SkillRecord __instance,ref float __result)
        {
            if(__instance.levelInt<=20||TranscendentSkills.Core(__instance)==null)return;
            for(int i=20;i<Math.Min(30,__instance.levelInt);i++)
                __result+=TranscendentSkills.Cost(__instance,i)-SkillRecord.XpRequiredToLevelUpFrom(i);
        }
    }
    [HarmonyPatch(typeof(SkillRecord),"LevelDescriptor",MethodType.Getter)]
    public static class TranscendentDescriptor
    {
        public static void Postfix(SkillRecord __instance,ref string __result)
        {
            if(TranscendentSkills.Core(__instance)==null)return;
            int level=__instance.GetLevelForUI();
            if(level>20)__result=level>=30?"초월 완성":"초월 숙련";
        }
    }
    [HarmonyPatch(typeof(SkillUI),nameof(SkillUI.DrawSkill),new Type[]{typeof(SkillRecord),typeof(Rect),typeof(SkillUI.SkillDrawMode),typeof(string)})]
    public static class TranscendentBar
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var cap=AccessTools.Method(typeof(TranscendentSkills),nameof(TranscendentSkills.Cap));
            foreach(var i in instructions)
            {
                if(i.opcode==OpCodes.Ldc_R4&&i.operand is float f&&f==20f)
                {
                    i.opcode=OpCodes.Ldarg_0;i.operand=null;yield return i;
                    yield return new CodeInstruction(OpCodes.Call,cap);
                    yield return new CodeInstruction(OpCodes.Conv_R4);
                }
                else yield return i;
            }
        }
    }
    [HarmonyPatch(typeof(SkillUI),"GetSkillDescription")]
    public static class TranscendentTooltip
    {
        public static void Postfix(SkillRecord __0,ref string __result)
        {
            if(__0.levelInt<20||TranscendentSkills.Core(__0)==null)return;
            int lvl=__0.levelInt;
            string xp=lvl>=30?"최대 레벨":$"{TranscendentSkills.Progress(__0):F2} / {TranscendentSkills.Cost(__0,lvl):F0} XP";
            __result=$"{__0.def.LabelCap}\n{__0.def.description}\n\n훈련 레벨 {lvl}/30 · 유효 레벨 {__0.GetLevelForUI()}\n{xp}\n초월 경험치: 정상 획득량의 1% (열정·학습 보정 유지)\n일일 포화 및 초월 기술 감쇠 없음";
        }
    }
    [HarmonyPatch(typeof(QualityUtility),nameof(QualityUtility.GenerateQualityCreatedByPawn),new Type[]{typeof(Pawn),typeof(SkillDef),typeof(bool)})]
    public static class TranscendentQualityGuard
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var native=AccessTools.Method(typeof(QualityUtility),nameof(QualityUtility.GenerateQualityCreatedByPawn),new Type[]{typeof(int),typeof(bool)});
            var safe=AccessTools.Method(typeof(TranscendentSkills),nameof(TranscendentSkills.SafeNativeQuality));
            foreach(var i in instructions)
            {
                if(i.opcode==OpCodes.Call&&Equals(i.operand,native))
                {
                    i.opcode=OpCodes.Ldarg_0;i.operand=null;yield return i;
                    yield return new CodeInstruction(OpCodes.Call,safe);
                }
                else yield return i;
            }
        }
    }
}
