using System.Collections.Generic;
using System.Threading;
using RimWorld;
using Verse;

namespace AdaptiveExperiment
{
    internal static class CompositeDetectionCache
    {
        // Each published set is immutable thereafter. Worker threads read a
        // single snapshot, never a live map list, health tracker or gene list.
        private static HashSet<HediffComp_Invisibility> snapshot = new HashSet<HediffComp_Invisibility>();
        internal static bool Contains(HediffComp_Invisibility comp)
            => Volatile.Read(ref snapshot).Contains(comp);
        internal static void Reset()
            => Volatile.Write(ref snapshot,new HashSet<HediffComp_Invisibility>());
        internal static void Refresh()
        {
            if(!UnityData.IsInMainThread || Current.ProgramState!=ProgramState.Playing)return;
            var next=new HashSet<HediffComp_Invisibility>();
            foreach(var map in Find.Maps)
            {
                var detectors=new List<(Pawn pawn,int radius)>();
                foreach(var p in map.mapPawns.FreeColonistsSpawned)
                {
                    if(p.Dead||p.Downed||!p.Awake()||p.Suspended)continue;
                    var core=Gene_AdaptiveCore.Get(p);
                    if(core==null)continue;
                    int radius=core.SensoryRadius;
                    if(radius>0)detectors.Add((p,radius));
                }
                if(detectors.Count==0)continue;
                foreach(var target in map.mapPawns.AllPawnsSpawned)
                {
                    if(target.Dead||target.Faction==Faction.OfPlayer)continue;
                    // GetInvisibilityComp only finds a component; does not
                    // call its ForcedVisible getter or change visibility.
                    var comp=target.GetInvisibilityComp();
                    if(comp==null)continue;
                    foreach(var d in detectors)
                    {
                        if(d.pawn.Position.DistanceToSquared(target.Position)>d.radius*d.radius||!d.pawn.HostileTo(target))continue;
                        next.Add(comp);
                        break;
                    }
                }
            }
            var previous=Volatile.Read(ref snapshot);
            Volatile.Write(ref snapshot,next);
            // Synchronize the attack target cache on the main thread when
            // detection changes. Native hediff ticks handle graphics/notifications.
            foreach(var comp in previous)
                if(!next.Contains(comp))RefreshTarget(comp);
            foreach(var comp in next)
                if(!previous.Contains(comp))RefreshTarget(comp);
        }
        private static void RefreshTarget(HediffComp_Invisibility comp)
        {
            Pawn p=comp.parent?.pawn;
            if(p!=null&&p.Spawned&&!p.Dead)p.Map.attackTargetsCache.UpdateTarget(p);
        }
    }

    public sealed class GameComponent_CompositeDetection : GameComponent
    {
        private int nextRefresh=-1;
        public GameComponent_CompositeDetection(Game game){CompositeDetectionCache.Reset();}
        public override void LoadedGame(){nextRefresh=-1;CompositeDetectionCache.Reset();}
        public override void StartedNewGame(){nextRefresh=-1;CompositeDetectionCache.Reset();}
        public override void GameComponentTick()
        {
            if(!UnityData.IsInMainThread||Current.ProgramState!=ProgramState.Playing)return;
            int now=GenTicks.TicksGame;
            if(now<nextRefresh)return;
            nextRefresh=now+15;
            CompositeDetectionCache.Refresh();
        }
    }
}
