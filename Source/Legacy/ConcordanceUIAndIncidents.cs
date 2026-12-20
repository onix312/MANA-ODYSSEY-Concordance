using System;
using System.Collections.Generic;
using System.Linq;
using ManaOdyssey;
using ManaOdyssey.Core;
using ManaOdyssey.Council;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    // Note: MainTabWindow_Concordance moved to ConcordanceUIV4.cs (7-tab V4 Registry & Sandbox)

    // =========================================================================
    // 5 Living World Incidents (Black Market, Academy, Fugitive, Rift Surge, Inspector)
    // =========================================================================

    public class IncidentWorker_BlackMarketCaravan : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            IntVec3 spot = DropCellFinder.TradeDropSpot(map);
            string[] goods = { "MOC_BlackInjector", "MOC_ShadowContract", "MOC_CoreMutagen", "MOC_UnstableBloodFocus", "MOC_Apparel_ContrabandHood" };
            int spawned = 0;
            foreach (string defName in goods)
            {
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (td == null || !Rand.Chance(0.65f)) continue;
                Thing t = ThingMaker.MakeThing(td);
                DropPodUtility.DropThingsNear(spot, map, new[] { t }, 110, false, false, false);
                spawned++;
            }
            if (spawned == 0) return false;
            SendStandardLetter(parms, new TargetInfo(spot, map));
            return true;
        }
    }

    public class IncidentWorker_AcademyDelegation : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            IntVec3 spot = DropCellFinder.TradeDropSpot(map);
            string[] goods = { "MOC_CouncilCharter", "MOC_GuildApprenticePack", "MOC_ElixirAwakening", "MOC_HarmonyFocus" };
            foreach (string defName in goods)
            {
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (td == null) continue;
                Thing t = ThingMaker.MakeThing(td);
                DropPodUtility.DropThingsNear(spot, map, new[] { t }, 110, false, false, false);
            }
            AwakeningAndControlUtil.ReduceCouncilHeat(0.45f, "MOC_Council_AcademyGift".Translate());
            SendStandardLetter(parms, new TargetInfo(spot, map));
            return true;
        }
    }

    public class IncidentWorker_FugitiveMage : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null || !CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map), map, CellFinder.EdgeRoadChance_Friendly, out IntVec3 cell))
                return false;
            Pawn p = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            GenSpawn.Spawn(p, cell, map);
            string[] pool = ConcordanceAffinities.All.Select(a => a.Key).ToArray();
            string aff = pool[Rand.Range(0, pool.Length)];
            AwakeningAndControlUtil.IllegalAwaken(p, 2, 0.55f, 0.25f, false, false, aff, null, 0.5f, "fugitive");
            SendStandardLetter(parms, p);
            return true;
        }
    }

    public class IncidentWorker_RiftSurge : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            IntVec3 spot = DropCellFinder.TradeDropSpot(map);
            Thing crystals = ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal);
            crystals.stackCount = Rand.Range(6, 15);
            var list = new List<Thing> { crystals };
            ThingDef dream = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_DreamCrystal");
            if (dream != null)
            {
                Thing dc = ThingMaker.MakeThing(dream);
                dc.stackCount = Rand.Range(1, 3);
                list.Add(dc);
            }
            DropPodUtility.DropThingsNear(spot, map, list, 90, false, false, false);
            SendStandardLetter(parms, new TargetInfo(spot, map));
            return true;
        }
    }

    public class IncidentWorker_CouncilInspector : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            float stars = GameComponent_Notoriety.Self?.Stars ?? 0f;
            if (stars < 0.8f) return false;
            Map map = (Map)parms.target;
            if (map == null) return false;
            SendStandardLetter(parms, new TargetInfo(map.Center, map));
            return true;
        }
    }

    // =========================================================================
    // V3 Missing Benches & Deep DLC Building Comps
    // =========================================================================

    public class CompProperties_OdysseyVacuumDome : CompProperties
    {
        public float radius = 14f;
        public CompProperties_OdysseyVacuumDome() => compClass = typeof(CompOdysseyVacuumDome);
    }

    public class CompOdysseyVacuumDome : ThingComp
    {
        private CompProperties_OdysseyVacuumDome Props => (CompProperties_OdysseyVacuumDome)props;

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            HediffDef stab = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_OdysseyStabilized");
            if (stab == null) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                if (!p.health.hediffSet.HasHediff(stab)) p.health.AddHediff(stab);
            }
        }
    }

    public class CompProperties_OdysseyRiftSurveyor : CompProperties
    {
        public float ticksPerSurvey = 90000f;
        public CompProperties_OdysseyRiftSurveyor() => compClass = typeof(CompOdysseyRiftSurveyor);
    }

    public class CompOdysseyRiftSurveyor : ThingComp
    {
        private CompProperties_OdysseyRiftSurveyor Props => (CompProperties_OdysseyRiftSurveyor)props;
        private float progress;

        public override void PostExposeData() => Scribe_Values.Look(ref progress, "progress", 0f);

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            progress += 250f;
            if (progress >= Props.ticksPerSurvey)
            {
                progress = 0f;
                string[] rarities = { "MO_ManaCrystal_Rift", "MO_ManaCrystal_Gravity", "MO_ManaCrystal_Astral", "MOC_DreamCrystal" };
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(rarities[Rand.Range(0, rarities.Length)]) ?? ConcordanceDefOf.MO_ManaCrystal;
                GenPlace.TryPlaceThing(ThingMaker.MakeThing(td), parent.Position, parent.Map, ThingPlaceMode.Near);
            }
        }
    }

    public class CompProperties_GuardPost : CompProperties
    {
        public float radius = 9f;
        public CompProperties_GuardPost() => compClass = typeof(CompGuardPost);
    }

    public class CompGuardPost : ThingComp
    {
        private CompProperties_GuardPost Props => (CompProperties_GuardPost)props;

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            HediffDef mark = ConcordanceDefOf.MOC_CaptureMark;
            if (mark == null) return;
            foreach (Pawn p in parent.Map.mapPawns.PrisonersOfColonySpawned)
            {
                if (p.Position.DistanceTo(parent.Position) <= Props.radius && p.health?.hediffSet?.HasHediff(mark) == false)
                {
                    p.health.AddHediff(mark);
                }
            }
        }
    }

    public class CompProperties_FumeHoodRecycler : CompProperties
    {
        public CompProperties_FumeHoodRecycler() => compClass = typeof(CompFumeHoodRecycler);
    }

    public class CompFumeHoodRecycler : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_RecycleAmpoules".Translate(),
                defaultDesc = "MOC_Gizmo_RecycleAmpoules_Desc".Translate(),
                icon = TexCommand.DesirePower,
                action = () =>
                {
                    ThingDef emp = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_EmptyAmpoule");
                    if (emp == null || parent.Map == null) return;
                    Thing found = parent.Map.listerThings.ThingsOfDef(emp).FirstOrDefault(t => t.stackCount >= 3);
                    if (found == null) { Messages.Message("MOC_Msg_NeedAmpoules".Translate(), parent, MessageTypeDefOf.RejectInput); return; }
                    found.SplitOff(3).Destroy();
                    GenPlace.TryPlaceThing(ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal), parent.Position, parent.Map, ThingPlaceMode.Near);
                }
            };
        }
    }

    // =========================================================================
    // V3 SpellEffects for the 6 New Schools (+Magnetism, Weather, Chronicle, Beastcraft, Astral, Sanctum)
    // =========================================================================

    public class SpellEffect_MagnetDisarmPull : SpellEffect
    {
        public float radius = 3.5f;
        public bool disarmOnly = false;
        public float dmg = 0f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (run.map == null) return;
            float r = radius > 0.1f ? radius : 3.5f;
            foreach (Pawn p in run.map.mapPawns.AllPawnsSpawned.Where(x => !x.Dead && x.HostileTo(Faction.OfPlayer) && x.Position.DistanceTo(moment.pos.ToIntVec3()) <= r).ToList())
            {
                if (p.equipment?.Primary != null && (p.equipment.Primary.def.IsRangedWeapon || p.equipment.Primary.def.IsMeleeWeapon))
                {
                    p.equipment.TryDropEquipment(p.equipment.Primary, out _, p.Position, false);
                }
                if (dmg > 0f && !disarmOnly)
                {
                    p.TakeDamage(new DamageInfo(DamageDefOf.EMP, dmg, 1f, -1f, run.caster));
                }
            }
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_WeatherLocal : SpellEffect
    {
        public float radius = 9f;
        public string action = "Extinguish"; // Extinguish | ClearGas | StormStun | Tailwind

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (run.map == null) return;
            float r = radius > 0.1f ? radius : 9f;
            if (action == "Extinguish")
            {
                foreach (Fire f in GenRadial.RadialDistinctThingsAround(moment.pos.ToIntVec3(), run.map, r, true).OfType<Fire>().ToList())
                    f.Destroy();
            }
            else if (action == "ClearGas")
            {
                foreach (IntVec3 c in GenRadial.RadialCellsAround(moment.pos.ToIntVec3(), r, true))
                {
                    if (c.InBounds(run.map) && run.map.gasGrid.AnyGasAt(c))
                        run.map.gasGrid.SetDirect(c, 0, 0, 0, 0);
                }
            }
            else if (action == "StormStun")
            {
                foreach (Pawn p in run.map.mapPawns.AllPawnsSpawned.Where(x => x.HostileTo(Faction.OfPlayer) && x.Position.DistanceTo(moment.pos.ToIntVec3()) <= r).ToList())
                    p.TakeDamage(new DamageInfo(DamageDefOf.Stun, 12f, 0f, -1f, run.caster));
            }
            else if (action == "Tailwind")
            {
                foreach (Pawn p in run.map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(moment.pos.ToIntVec3()) <= r))
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_ConvoyPace, 60f, 1f);
            }
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_ChronicleStudy : SpellEffect
    {
        public float radius = 10f;
        public float xpAmount = 1400f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (run.map == null) return;
            if (moment.thing is Pawn target && target.skills != null)
            {
                GrantInsight(target);
            }
            else
            {
                float r = radius > 0.1f ? radius : 10f;
                foreach (Pawn p in run.map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(moment.pos.ToIntVec3()) <= r))
                    GrantInsight(p);
            }
            EffectUtil.HitThing(run, moment);
        }

        private void GrantInsight(Pawn p)
        {
            if (p?.skills == null) return;
            SkillRecord sk = p.skills.skills.OrderByDescending(s => s.passion).FirstOrDefault();
            if (sk != null) sk.Learn(xpAmount, true);
            if (p.needs?.joy != null) p.needs.joy.CurLevel = Mathf.Min(1f, p.needs.joy.CurLevel + 0.25f);
        }
    }

    public class SpellEffect_BeastCalm : SpellEffect
    {
        public float radius = 8f;
        public bool healPets = true;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (run.map == null) return;
            float r = radius > 0.1f ? radius : 8f;
            foreach (Pawn p in run.map.mapPawns.AllPawnsSpawned.Where(x => !x.Dead && x.RaceProps.Animal && x.Position.DistanceTo(moment.pos.ToIntVec3()) <= r).ToList())
            {
                if (p.mindState?.mentalStateHandler?.InMentalState == true)
                    p.mindState.mentalStateHandler.Reset();
                if (healPets && p.Faction == Faction.OfPlayer)
                {
                    p.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault()?.Heal(25f);
                }
            }
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_SanctumConsecrate : SpellEffect
    {
        public float radius = 10f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (run.map == null) return;
            float r = radius > 0.1f ? radius : 10f;
            foreach (Filth f in GenRadial.RadialDistinctThingsAround(moment.pos.ToIntVec3(), run.map, r, true).OfType<Filth>().ToList())
                f.Destroy();
            HediffDef aegis = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_VoidMindAegis");
            foreach (Pawn p in run.map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(moment.pos.ToIntVec3()) <= r))
            {
                AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_SerenityAura, 75f, 1f);
                if (aegis != null && !p.health.hediffSet.HasHediff(aegis)) p.health.AddHediff(aegis);
            }
            EffectUtil.HitThing(run, moment);
        }
    }
}
