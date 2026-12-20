using System;
using System.Collections.Generic;
using ManaOdyssey.Core;
using ManaOdyssey.Council;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    // === Mechanic 31: 6 Council Factions ===
    public enum CouncilFactionKind
    {
        Orthodox = 0,
        Academists = 1,
        Guildsmiths = 2,
        ShadowSeekers = 3,
        Restorers = 4,
        Purists = 5
    }

    // === Mechanic 32: 6 Colony Arcane Laws ===
    public enum ColonyLawKind
    {
        FreeResearch = 0,
        StrictLicensing = 1,
        OpenAcademy = 2,
        NonLethalCode = 3,
        ArtifactTribute = 4,
        NightCurfew = 5
    }

    // === Mechanic 33: Investigations ===
    public class ActiveInvestigationRecord : IExposable
    {
        public bool active = false;
        public int cluesFound = 0; // 0..4
        public string caseKey = "MOC_V9_Case_Contraband";

        public void ExposeData()
        {
            Scribe_Values.Look(ref active, "active", false);
            Scribe_Values.Look(ref cluesFound, "cluesFound", 0);
            Scribe_Values.Look(ref caseKey, "caseKey", "MOC_V9_Case_Contraband");
        }
    }

    // === Mechanic 34: Secret Societies ===
    public enum SecretSocietyKind
    {
        None = 0,
        SilverLantern = 1,
        AstralVeil = 2,
        IronSeal = 3
    }

    // === Mechanic 35: Abstract World Faction Power ===
    public class WorldFactionPowerRecord : IExposable
    {
        public int factionLoadId = -1;
        public string name = "";
        public float arcanePower = 1.0f; // 0.5..5.0

        public void ExposeData()
        {
            Scribe_Values.Look(ref factionLoadId, "factionLoadId", -1);
            Scribe_Values.Look(ref name, "name", "");
            Scribe_Values.Look(ref arcanePower, "arcanePower", 1.0f);
        }
    }

    /// <summary>
    /// Real gameplay logic for V9.0 Stage 8 (Mechanics 31-35):
    /// 6-Faction Council diplomacy, Colony Arcane Laws, Investigations & Clues,
    /// Secret Societies, and Abstract World Faction Simulation.
    /// </summary>
    public static class ConcordanceV9Politics
    {
        private static readonly string[] CaseKeys =
        {
            "MOC_V9_Case_Contraband",
            "MOC_V9_Case_UnlicensedCast",
            "MOC_V9_Case_MissingScroll"
        };

        public static void ProcessRareTick(
            GameComponent_ConcordanceV9 gc,
            ConcordanceV9Settings cfg,
            List<Pawn> mages,
            int ticksElapsed)
        {
            if (cfg.IsModuleActive(ConcordanceV9Module.CouncilAndLaws))
                ApplyActiveLaws(gc, mages);

            if (cfg.IsModuleActive(ConcordanceV9Module.WorldFactionSim))
                TickWorldFactions(gc);
        }

        private static void ApplyActiveLaws(GameComponent_ConcordanceV9 gc, List<Pawn> mages)
        {
            bool anyLaw = gc.activeLawsMask != 0;
            bool openAcademy = HasLaw(gc, ColonyLawKind.OpenAcademy);
            bool freeResearch = HasLaw(gc, ColonyLawKind.FreeResearch);
            HediffDef lawDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_LawHarmony");

            for (int i = 0; i < mages.Count; i++)
            {
                Pawn p = mages[i];
                if (p == null || p.Dead || !p.Spawned) continue;
                if (lawDef != null && p.health?.hediffSet != null)
                {
                    Hediff h = p.health.hediffSet.GetFirstHediffOfDef(lawDef);
                    if (anyLaw && h == null) p.health.AddHediff(lawDef);
                    else if (!anyLaw && h != null) p.health.RemoveHediff(h);
                }
                if (openAcademy)
                {
                    var acad = gc.GetOrCreateAcademy(p);
                    if (acad.enrolled && !acad.graduated) acad.semesterProgress = Mathf.Min(100f, acad.semesterProgress + 0.35f);
                }
                if (freeResearch)
                {
                    var lit = gc.GetOrCreateLiteracy(p);
                    lit.score = Mathf.Min(100f, lit.score + 0.12f);
                }
            }
        }

        // === Mechanic 31: 6 Council Factions ===
        public static float GetCouncilRep(GameComponent_ConcordanceV9 gc, CouncilFactionKind fac)
        {
            if (gc.councilFactionReps == null || gc.councilFactionReps.Length < 6)
                gc.councilFactionReps = new float[6];
            return gc.councilFactionReps[(int)fac];
        }

        public static bool TryCouncilGift(Pawn envoy, CouncilFactionKind fac)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || envoy?.Map == null) return false;
            if (!ConsumeSilver(envoy.Map, 60))
            {
                Messages.Message("MOC_V9_Msg_NotEnoughSilver".Translate(60), envoy, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (gc.councilFactionReps == null || gc.councilFactionReps.Length < 6)
                gc.councilFactionReps = new float[6];
            gc.councilFactionReps[(int)fac] = Mathf.Clamp(gc.councilFactionReps[(int)fac] + 15f, -100f, 100f);
            AwakeningAndControlUtil.ReduceCouncilHeat(0.35f, ("MOC_V9_CFac_" + fac).Translate());
            Messages.Message("MOC_V9_Msg_CouncilGift".Translate(("MOC_V9_CFac_" + fac).Translate()),
                envoy, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        // === Mechanic 32: Colony Laws ===
        public static bool HasLaw(GameComponent_ConcordanceV9 gc, ColonyLawKind law) =>
            gc != null && (gc.activeLawsMask & (1 << (int)law)) != 0;

        public static void ToggleLaw(GameComponent_ConcordanceV9 gc, ColonyLawKind law)
        {
            if (gc == null) return;
            gc.activeLawsMask ^= (1 << (int)law);
        }

        // === Mechanic 33: Magical Investigations ===
        public static bool TryOpenInvestigation(Pawn lead)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null) return false;
            if (gc.activeInvestigation != null && gc.activeInvestigation.active) return false;
            gc.activeInvestigation = new ActiveInvestigationRecord
            {
                active = true,
                cluesFound = 0,
                caseKey = CaseKeys[Rand.Range(0, CaseKeys.Length)]
            };
            Messages.Message("MOC_V9_Msg_CaseOpened".Translate(gc.activeInvestigation.caseKey.Translate()),
                lead, MessageTypeDefOf.NeutralEvent, false);
            return true;
        }

        public static bool TryGatherClue(Pawn investigator)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc?.activeInvestigation == null || !gc.activeInvestigation.active) return false;
            if (gc.manaGridEnergy < 10f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(10), investigator, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 10f;
            gc.activeInvestigation.cluesFound = Mathf.Min(4, gc.activeInvestigation.cluesFound + 1);
            Messages.Message("MOC_V9_Msg_ClueFound".Translate(gc.activeInvestigation.cluesFound),
                investigator, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TryResolveInvestigation(Pawn judge, bool acquit)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc?.activeInvestigation == null || !gc.activeInvestigation.active || judge?.Map == null) return false;
            if (gc.activeInvestigation.cluesFound < 4)
            {
                Messages.Message("MOC_V9_Msg_NeedMoreClues".Translate(gc.activeInvestigation.cluesFound),
                    judge, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.activeInvestigation.active = false;
            gc.casesClosedTotal++;
            if (acquit)
            {
                AwakeningAndControlUtil.ReduceCouncilHeat(0.6f, "MOC_V9_Case_Acquit".Translate());
            }
            else
            {
                Thing s = ThingMaker.MakeThing(ThingDefOf.Silver);
                s.stackCount = 120;
                GenPlace.TryPlaceThing(s, judge.Position, judge.Map, ThingPlaceMode.Near);
            }
            Messages.Message("MOC_V9_Msg_CaseClosed".Translate(gc.casesClosedTotal),
                judge, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        // === Mechanic 34: Secret Societies ===
        public static bool TrySocietyOperation(Pawn actor)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || actor?.Map == null || gc.joinedSociety == SecretSocietyKind.None) return false;
            if (gc.manaGridEnergy < 25f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(25), actor, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 25f;
            gc.societyReputation = Mathf.Clamp(gc.societyReputation + 10, 0, 100);
            switch (gc.joinedSociety)
            {
                case SecretSocietyKind.SilverLantern:
                    AwakeningAndControlUtil.ReduceCouncilHeat(0.55f, "MOC_V9_Soc_SilverLantern".Translate());
                    break;
                case SecretSocietyKind.AstralVeil:
                    var lit = gc.GetOrCreateLiteracy(actor);
                    lit.score = Mathf.Min(100f, lit.score + 8f);
                    break;
                case SecretSocietyKind.IronSeal:
                    Thing steel = ThingMaker.MakeThing(ThingDefOf.Steel);
                    steel.stackCount = 35;
                    GenPlace.TryPlaceThing(steel, actor.Position, actor.Map, ThingPlaceMode.Near);
                    break;
            }
            Messages.Message("MOC_V9_Msg_SocietyOpDone".Translate(("MOC_V9_Soc_" + gc.joinedSociety).Translate()),
                actor, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        // === Mechanic 35: Abstract World Faction Simulation ===
        private static void TickWorldFactions(GameComponent_ConcordanceV9 gc)
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now - gc.worldFactionsSimTick < 60000 && gc.worldFactionPowers.Count > 0) return;
            gc.worldFactionsSimTick = now;

            if (Find.FactionManager == null) return;
            var vis = Find.FactionManager.AllFactionsVisible;
            if (vis == null) return;

            foreach (Faction f in vis)
            {
                if (f == null || f.IsPlayer || f.def.hidden) continue;
                WorldFactionPowerRecord rec = null;
                for (int i = 0; i < gc.worldFactionPowers.Count; i++)
                    if (gc.worldFactionPowers[i].factionLoadId == f.loadID) { rec = gc.worldFactionPowers[i]; break; }
                if (rec == null)
                {
                    rec = new WorldFactionPowerRecord { factionLoadId = f.loadID, name = f.Name, arcanePower = Rand.Range(0.8f, 2.2f) };
                    gc.worldFactionPowers.Add(rec);
                }
                else
                {
                    rec.name = f.Name;
                    rec.arcanePower = Mathf.Clamp(rec.arcanePower + Rand.Range(-0.12f, 0.18f), 0.5f, 5.0f);
                }
            }
        }

        private static bool ConsumeSilver(Map map, int count)
        {
            if (map == null || map.resourceCounter.GetCount(ThingDefOf.Silver) < count) return false;
            int remaining = count;
            var list = map.listerThings.ThingsOfDef(ThingDefOf.Silver);
            for (int i = list.Count - 1; i >= 0 && remaining > 0; i--)
            {
                Thing t = list[i];
                if (t == null || t.Destroyed) continue;
                int take = Math.Min(remaining, t.stackCount);
                t.SplitOff(take).Destroy();
                remaining -= take;
            }
            return remaining == 0;
        }
    }
}
