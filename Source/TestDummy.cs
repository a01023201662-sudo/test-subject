using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using Verse;
using UnityEngine;

namespace AdaptiveExperiment
{
    // Static damage meter: no pawn AI, no attacks, no repair jobs.
    // Incoming damage still goes through the normal damage worker.
    public sealed class Building_TestDummy : Building
    {
        private int hits;
        private float total,last,peak;
        private int firstTick=-1,lastTick=-1;
        public override void SpawnSetup(Map map,bool respawningAfterLoad)
        {
            // Both new and pre-hotfix targets must have a valid hostile faction.
            // Do this before registering the building with the map's target lists.
            if(Faction==null||Faction==Faction.OfPlayer)
            {
                var hostile=Faction.OfAncientsHostile;
                if(hostile!=null)SetFaction(hostile);
            }
            base.SpawnSetup(map,respawningAfterLoad);
        }
        public override void PostApplyDamage(DamageInfo dinfo,float totalDamageDealt)
        {
            base.PostApplyDamage(dinfo,totalDamageDealt);
            if(totalDamageDealt>0f)
            {
                int now=GenTicks.TicksGame;
                if(firstTick<0)firstTick=now;
                lastTick=now;hits++;last=totalDamageDealt;total+=last;peak=Mathf.Max(peak,last);
            }
            if(!Destroyed)HitPoints=MaxHitPoints;
        }
        public override void Kill(DamageInfo? dinfo=null,Hediff exactCulprit=null)
        {
            // Keep the target available even when a blow exhausts all HP.
            if(!Destroyed)HitPoints=MaxHitPoints;
        }
        public override string GetInspectString()
        {
            string dps=lastTick>firstTick&&firstTick>=0?(total*60f/(lastTick-firstTick)).ToString("F1"):"-";
            return $"시험용 적대 고정 표적 · 자동 복구\n최근 피해 {last:F1} / 최고 {peak:F1}\n누적 피해 {total:F1} · {hits}회\n첫~마지막 피격 기준 DPS {dps}";
        }
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach(var g in base.GetGizmos())yield return g;
            yield return new Command_Action{defaultLabel="측정 초기화",defaultDesc="누적 피해 및 피격 횟수를 초기화합니다.",icon=ContentFinder<Texture2D>.Get("UI/AdaptiveExperiment/Core"),action=()=>{hits=0;total=last=peak=0;firstTick=lastTick=-1;}};
            if(Prefs.DevMode)
                yield return new Command_Action{defaultLabel="표적 제거",defaultDesc="시험용 표적을 삭제합니다.",icon=ContentFinder<Texture2D>.Get("UI/AdaptiveExperiment/Core"),action=()=>Destroy(DestroyMode.Vanish)};
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref hits,"aeDummyHits",0);Scribe_Values.Look(ref total,"aeDummyTotal",0f);
            Scribe_Values.Look(ref last,"aeDummyLast",0f);Scribe_Values.Look(ref peak,"aeDummyPeak",0f);
            Scribe_Values.Look(ref firstTick,"aeDummyFirst",-1);Scribe_Values.Look(ref lastTick,"aeDummyLastTick",-1);
        }
        [DebugAction("Adaptive Experiment","Spawn test dummy",false,false,false,false,false,0,false,actionType=DebugActionType.ToolMap,allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void SpawnDummy()
        {
            var map=Find.CurrentMap;var cell=UI.MouseCell();
            if(map==null||!cell.InBounds(map)||!cell.Standable(map)||cell.GetEdifice(map)!=null)return;
            var def=DefDatabase<ThingDef>.GetNamedSilentFail("AE_TestDummy");
            if(def!=null)GenSpawn.Spawn(ThingMaker.MakeThing(def),cell,map);
        }
    }
}
