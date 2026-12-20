using System;
using System.Collections.Generic;
using ManaOdyssey.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    // === Mechanic 26: World Mana Flows ===
    public class WorldManaFlowNode : IExposable
    {
        public int id;
        public string labelKey = "MOC_V9_Flow_Storm";
        public float strength = 1.0f; // 0.4..2.0
        public bool attuned = false;

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", 0);
            Scribe_Values.Look(ref labelKey, "labelKey", "MOC_V9_Flow_Storm");
            Scribe_Values.Look(ref strength, "strength", 1.0f);
            Scribe_Values.Look(ref attuned, "attuned", false);
        }
    }

    // === Mechanic 28: Magical Animal Evolution ===
    public class AnimalArcaneRecord : IExposable
    {
        public int pawnId = -1;
        public int xp = 0;

        public int Tier
        {
            get
            {
                if (xp >= 150) return 4;
                if (xp >= 80) return 3;
                if (xp >= 35) return 2;
                return 1;
            }
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref pawnId, "pawnId", -1);
            Scribe_Values.Look(ref xp, "xp", 0);
        }
    }

    // === Mechanic 30: Expeditions & Dungeons ===
    public enum ExpeditionSiteKind
    {
        SunkenLibrary = 0,
        CrystalCavern = 1,
        RunicCrypt = 2,
        SkyObelisk = 3
    }

    public class ActiveExpeditionRecord : IExposable
    {
        public bool active = false;
        public ExpeditionSiteKind site = ExpeditionSiteKind.SunkenLibrary;
        public int leaderId = -1;
        public int progress = 0; // 0..100
        public int depth = 1;    // 1..3

        public void ExposeData()
        {
            Scribe_Values.Look(ref active, "active", false);
            Scribe_Values.Look(ref site, "site", ExpeditionSiteKind.SunkenLibrary);
            Scribe_Values.Look(ref leaderId, "leaderId", -1);
            Scribe_Values.Look(ref progress, "progress", 0);
            Scribe_Values.Look(ref depth, "depth", 1);
        }
    }

    /// <summary>
    /// Real gameplay logic for V9.0 Stage 7 (Mechanics 26, 28, 30):
    /// World Mana Flows, Magical Animal Evolution, and Multi-Stage Expeditions.
    /// </summary>
    public static class ConcordanceV9World
    {
        private static readonly string[] FlowKeys =
        {
            "MOC_V9_Flow_Storm",
            "MOC_V9_Flow_Verdant",
            "MOC_V9_Flow_Glacial",
            "MOC_V9_Flow_Aether",
            "MOC_V9_Flow_Solar",
            "MOC_V9_Flow_Umbral"
        };

        public static void EnsureWorldFlows(GameComponent_ConcordanceV9 gc)
        {
            if (gc == null) return;
            if (gc.worldManaFlows != null && gc.worldManaFlows.Count == 6) return;
            gc.worldManaFlows = new List<WorldManaFlowNode>(6);
            int seed = Find.World?.info?.Seed ?? 42;
            for (int i = 0; i < 6; i++)
            {
                float str = 0.7f + (Mathf.Abs((seed + i * 197) % 100) / 100f) * 1.1f;
                gc.worldManaFlows.Add(new WorldManaFlowNode
                {
                    id = i + 1,
                    labelKey = FlowKeys[i],
                    strength = str,
                    attuned = i == 0
                });
            }
        }

        public static void ProcessRareTick(
            GameComponent_ConcordanceV9 gc,
            ConcordanceV9Settings cfg,
            List<Pawn> mages,
            int ticksElapsed)
        {
            EnsureWorldFlows(gc);

            if (cfg.IsModuleActive(ConcordanceV9Module.WorldManaFlows))
                TickWorldFlows(gc);

            if (cfg.IsModuleActive(ConcordanceV9Module.AnimalEvolution))
                TickAnimalEvolution(gc, mages);

            if (cfg.IsModuleActive(ConcordanceV9Module.ExpeditionsAndRuins))
                TickExpedition(gc, mages);
        }

        private static void TickWorldFlows(GameComponent_ConcordanceV9 gc)
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now - gc.worldFlowsDriftTick >= 60000)
            {
                gc.worldFlowsDriftTick = now;
                for (int i = 0; i < gc.worldManaFlows.Count; i++)
                    gc.worldManaFlows[i].strength = Mathf.Clamp(gc.worldManaFlows[i].strength + Rand.Range(-0.22f, 0.22f), 0.45f, 2.0f);
            }

            // Attuned flow feeds real energy into colony Mana Grid
            float bonus = 0f;
            for (int i = 0; i < gc.worldManaFlows.Count; i++)
                if (gc.worldManaFlows[i].attuned) bonus += gc.worldManaFlows[i].strength * 0.55f;
            if (bonus > 0f && gc.manaGridCapacity > 0f)
                gc.manaGridEnergy = Mathf.Min(gc.manaGridCapacity, gc.manaGridEnergy + bonus);
        }

        public static bool TryAttuneFlow(int flowId)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null) return false;
            EnsureWorldFlows(gc);
            if (gc.manaGridEnergy < 20f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(20), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 20f;
            for (int i = 0; i < gc.worldManaFlows.Count; i++)
                gc.worldManaFlows[i].attuned = (gc.worldManaFlows[i].id == flowId);
            Messages.Message("MOC_V9_Msg_FlowAttuned".Translate(flowId), MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        // === Mechanic 28: Magical Animal Evolution ===
        private static void TickAnimalEvolution(GameComponent_ConcordanceV9 gc, List<Pawn> mages)
        {
            Map map = mages.Count > 0 ? mages[0].Map : Find.CurrentMap;
            if (map == null) return;
            HediffDef beastDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ArcaneBeast");
            var colonyPawns = map.mapPawns.PawnsInFaction(Faction.OfPlayer);
            if (colonyPawns == null) return;

            for (int i = 0; i < colonyPawns.Count; i++)
            {
                Pawn a = colonyPawns[i];
                if (a == null || a.Dead || !a.Spawned || !a.RaceProps.Animal) continue;

                bool nearMage = false;
                for (int m = 0; m < mages.Count; m++)
                {
                    if (mages[m].Map == map && mages[m].Position.InHorDistOf(a.Position, 12f)) { nearMage = true; break; }
                }
                if (!nearMage) continue;

                var rec = GetOrCreateAnimal(gc, a.thingIDNumber);
                rec.xp += 1;
                if (beastDef != null && a.health?.hediffSet != null)
                {
                    Hediff h = a.health.hediffSet.GetFirstHediffOfDef(beastDef);
                    if (h == null) h = a.health.AddHediff(beastDef);
                    h.Severity = Mathf.Clamp(rec.Tier / 4f, 0.1f, 1.0f);
                }
            }
        }

        public static bool TryInfuseAnimal(Pawn mage)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || mage?.Map == null) return false;
            if (gc.manaGridEnergy < 25f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(25), mage, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            var colonyPawns = mage.Map.mapPawns.PawnsInFaction(Faction.OfPlayer);
            Pawn animal = null;
            for (int i = 0; i < colonyPawns.Count; i++)
            {
                Pawn c = colonyPawns[i];
                if (c != null && !c.Dead && c.Spawned && c.RaceProps.Animal) { animal = c; break; }
            }
            if (animal == null)
            {
                Messages.Message("MOC_V9_Msg_NoColonyAnimal".Translate(), mage, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 25f;
            var rec = GetOrCreateAnimal(gc, animal.thingIDNumber);
            rec.xp += 35;
            HediffDef beastDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ArcaneBeast");
            if (beastDef != null && animal.health?.hediffSet != null)
            {
                Hediff h = animal.health.hediffSet.GetFirstHediffOfDef(beastDef);
                if (h == null) h = animal.health.AddHediff(beastDef);
                h.Severity = Mathf.Clamp(rec.Tier / 4f, 0.1f, 1.0f);
            }
            Messages.Message("MOC_V9_Msg_AnimalInfused".Translate(animal.LabelShortCap, rec.Tier),
                animal, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static AnimalArcaneRecord GetOrCreateAnimal(GameComponent_ConcordanceV9 gc, int pawnId)
        {
            for (int i = 0; i < gc.animalEvolutions.Count; i++)
                if (gc.animalEvolutions[i]?.pawnId == pawnId) return gc.animalEvolutions[i];
            var r = new AnimalArcaneRecord { pawnId = pawnId, xp = 1 };
            gc.animalEvolutions.Add(r);
            return r;
        }

        // === Mechanic 30: Expeditions & Dungeons ===
        public static bool TryLaunchExpedition(Pawn leader, ExpeditionSiteKind site, int depth)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || leader?.Map == null) return false;
            if (gc.activeExpedition != null && gc.activeExpedition.active)
            {
                Messages.Message("MOC_V9_Msg_ExpAlreadyActive".Translate(), leader, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (gc.manaGridEnergy < 30f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(30), leader, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 30f;
            gc.activeExpedition = new ActiveExpeditionRecord
            {
                active = true,
                site = site,
                leaderId = leader.thingIDNumber,
                progress = 0,
                depth = Mathf.Clamp(depth, 1, 3)
            };
            Messages.Message("MOC_V9_Msg_ExpLaunched".Translate(("MOC_V9_Exp_" + site).Translate(), depth),
                leader, MessageTypeDefOf.NeutralEvent, false);
            return true;
        }

        private static void TickExpedition(GameComponent_ConcordanceV9 gc, List<Pawn> mages)
        {
            var exp = gc.activeExpedition;
            if (exp == null || !exp.active) return;

            Pawn leader = null;
            for (int i = 0; i < mages.Count; i++)
                if (mages[i].thingIDNumber == exp.leaderId) { leader = mages[i]; break; }
            if (leader == null && mages.Count > 0) leader = mages[0];
            if (leader == null || leader.Map == null) return;

            float lit = gc.GetOrCreateLiteracy(leader).score;
            int step = Mathf.RoundToInt(6f + lit * 0.04f);
            exp.progress = Mathf.Min(100, exp.progress + step);

            if (exp.progress >= 100)
            {
                exp.active = false;
                gc.expeditionsCompleted++;
                Map map = leader.Map;
                int silverGain = 90 * exp.depth;
                Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
                silver.stackCount = silverGain;
                GenPlace.TryPlaceThing(silver, leader.Position, map, ThingPlaceMode.Near);

                ThingDef crys = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_DreamCrystal");
                if (crys != null)
                {
                    Thing c = ThingMaker.MakeThing(crys);
                    c.stackCount = exp.depth;
                    GenPlace.TryPlaceThing(c, leader.Position, map, ThingPlaceMode.Near);
                }

                if (exp.site == ExpeditionSiteKind.SunkenLibrary)
                {
                    var l = gc.GetOrCreateLiteracy(leader);
                    l.score = Mathf.Min(100f, l.score + 12f);
                }
                AwakeningAndControlUtil.GrantBonusSpellPoints(leader, exp.depth);

                Messages.Message("MOC_V9_Msg_ExpComplete".Translate(("MOC_V9_Exp_" + exp.site).Translate(), silverGain, exp.depth),
                    leader, MessageTypeDefOf.PositiveEvent, false);
            }
        }
    }
}
