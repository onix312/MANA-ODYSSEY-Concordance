using System;
using System.Collections.Generic;
using ManaOdyssey;
using ManaOdyssey.Artefacts;
using ManaOdyssey.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    // === Mechanic 22: Non-electric mana production chains ===
    public enum ManaChainKind
    {
        SteelFromMana = 0,
        HerbsToSilver = 1,
        ComponentAssembly = 2,
        CrystalCondense = 3
    }

    // === Mechanic 23: Constructible colony golems ===
    public enum GolemRoleKind
    {
        Worker = 0,
        Harvester = 1,
        Guardian = 2,
        Carrier = 3
    }

    public enum GolemCoreMaterial
    {
        Clay = 0,
        Iron = 1,
        Crystal = 2,
        Arcane = 3
    }

    public class GolemUnitRecord : IExposable
    {
        public int id;
        public GolemRoleKind role = GolemRoleKind.Worker;
        public GolemCoreMaterial coreMaterial = GolemCoreMaterial.Iron;
        public float integrity = 100f;
        public int workTicks = 0;

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", 0);
            Scribe_Values.Look(ref role, "role", GolemRoleKind.Worker);
            Scribe_Values.Look(ref coreMaterial, "coreMaterial", GolemCoreMaterial.Iron);
            Scribe_Values.Look(ref integrity, "integrity", 100f);
            Scribe_Values.Look(ref workTicks, "workTicks", 0);
        }
    }

    // === Mechanic 24: Evolving artifacts ===
    public class ArtifactEvolutionRecord : IExposable
    {
        public int thingId = -1;
        public string defName = "";
        public int xp = 0;

        public int Level
        {
            get
            {
                if (xp >= 200) return 5;
                if (xp >= 120) return 4;
                if (xp >= 70) return 3;
                if (xp >= 30) return 2;
                return 1;
            }
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref thingId, "thingId", -1);
            Scribe_Values.Look(ref defName, "defName", "");
            Scribe_Values.Look(ref xp, "xp", 0);
        }
    }

    // === Mechanic 25: Dynamic market indices ===
    public enum MarketCategoryKind
    {
        Crystals = 0,
        Herbs = 1,
        Steel = 2,
        Relics = 3
    }

    /// <summary>
    /// Real gameplay logic for V9.0 Stage 6 (Mechanics 21-25):
    /// Mana Grid layered over V8 linked storages, Non-Electric Production Chains,
    /// Golem Builder & autonomous labor, Evolving Artifacts (CompArtefact-aware),
    /// and Dynamic Magic Economy.
    /// </summary>
    public static class ConcordanceV9Industry
    {
        public static void ProcessRareTick(
            GameComponent_ConcordanceV9 gc,
            ConcordanceV9Settings cfg,
            List<Pawn> mages,
            int ticksElapsed)
        {
            float dt = ticksElapsed / 250f;
            Map mainMap = mages.Count > 0 ? mages[0].Map : Find.CurrentMap;

            if (cfg.IsModuleActive(ConcordanceV9Module.ManaPowerGrid))
                TickManaGrid(gc, mages, mainMap, dt);

            if (cfg.IsModuleActive(ConcordanceV9Module.GolemBuilder))
                TickGolems(gc, mages, mainMap);

            if (cfg.IsModuleActive(ConcordanceV9Module.EvolvingArtifacts))
                TickArtifacts(gc, mages);

            if (cfg.IsModuleActive(ConcordanceV9Module.DynamicEconomy))
                TickEconomy(gc);
        }

        // === Mechanic 21: Mana Grid layered on V8 Storage Network ===
        private static void TickManaGrid(GameComponent_ConcordanceV9 gc, List<Pawn> mages, Map map, float dt)
        {
            var net = GameComponent_ConcordanceStorageNet.Self;
            int storages = net != null ? net.ActiveStorages().Count : 0;
            int nodes = 0;
            if (map != null)
            {
                ThingDef nd = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ContourNode");
                if (nd != null) nodes = map.listerThings.ThingsOfDef(nd).Count;
            }

            gc.manaGridCapacity = 100f + storages * 60f + nodes * 80f;
            float passiveCharge = (0.9f + storages * 0.65f + nodes * 1.15f) * dt;
            gc.manaGridEnergy = Mathf.Min(gc.manaGridCapacity, gc.manaGridEnergy + passiveCharge);

            // Redistribute excess from full mages or top up low mages
            for (int i = 0; i < mages.Count; i++)
            {
                Pawn p = mages[i];
                if (p == null || p.Dead || !p.Spawned) continue;
                var cast = p.TryGetComp<CompManaCast>();
                if (cast == null) continue;
                float maxM = Mathf.Max(20f, cast.MaxMana);
                if (cast.Mana < maxM * 0.35f && gc.manaGridEnergy >= 4f)
                {
                    float give = Mathf.Min(gc.manaGridEnergy, Mathf.Min(8f * dt, maxM * 0.45f - cast.Mana));
                    if (give > 0f)
                    {
                        gc.manaGridEnergy -= give;
                        cast.SetMana(cast.Mana + give);
                    }
                }
                else if (cast.Mana > maxM * 0.92f && gc.manaGridEnergy < gc.manaGridCapacity)
                {
                    float store = Mathf.Min(3.5f * dt, cast.Mana - maxM * 0.88f);
                    if (store > 0f)
                    {
                        cast.SetMana(cast.Mana - store);
                        gc.manaGridEnergy = Mathf.Min(gc.manaGridCapacity, gc.manaGridEnergy + store);
                    }
                }
            }
        }

        // === Mechanic 22: Non-electric production chains ===
        public static bool TryRunManaChain(Pawn actor, ManaChainKind kind)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || actor?.Map == null) return false;
            Map map = actor.Map;

            float energyCost;
            ThingDef outDef = null;
            int outCount = 0;
            ThingDef inDef = null;
            int inCount = 0;

            switch (kind)
            {
                case ManaChainKind.SteelFromMana:
                    energyCost = 30f;
                    outDef = ThingDefOf.Steel;
                    outCount = 25;
                    break;
                case ManaChainKind.HerbsToSilver:
                    energyCost = 25f;
                    inDef = DefDatabase<ThingDef>.GetNamedSilentFail("MO_Heartmoss");
                    inCount = 3;
                    outDef = ThingDefOf.Silver;
                    outCount = 35;
                    break;
                case ManaChainKind.ComponentAssembly:
                    energyCost = 75f;
                    inDef = ThingDefOf.Steel;
                    inCount = 20;
                    outDef = ThingDefOf.ComponentIndustrial;
                    outCount = 1;
                    break;
                case ManaChainKind.CrystalCondense:
                    energyCost = 90f;
                    inDef = ThingDefOf.Silver;
                    inCount = 40;
                    outDef = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_DreamCrystal");
                    outCount = 1;
                    break;
                default: return false;
            }

            if (outDef == null) return false;
            if (gc.manaGridEnergy < energyCost)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(energyCost.ToString("0")),
                    actor, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (inDef != null && !ConsumeThingDef(map, inDef, inCount))
            {
                Messages.Message("MOC_V9_Msg_NeedChainInputs".Translate(inCount, inDef.label ?? inDef.defName),
                    actor, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            gc.manaGridEnergy -= energyCost;
            Thing spawned = ThingMaker.MakeThing(outDef);
            spawned.stackCount = outCount;
            GenPlace.TryPlaceThing(spawned, actor.Position, map, ThingPlaceMode.Near);
            gc.chainRunsTotal++;
            Messages.Message("MOC_V9_Msg_ChainComplete".Translate(("MOC_V9_Chain_" + kind).Translate(), outCount, outDef.label ?? outDef.defName),
                actor, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        // === Mechanic 23: Constructible Golems ===
        public static bool TryBuildGolem(Pawn builder, GolemRoleKind role, GolemCoreMaterial coreMat)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || builder?.Map == null) return false;
            Map map = builder.Map;
            if (gc.golems.Count >= 12)
            {
                Messages.Message("MOC_V9_Msg_GolemCap".Translate(12), builder, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (gc.manaGridEnergy < 40f || map.resourceCounter.GetCount(ThingDefOf.Steel) < 50 ||
                map.resourceCounter.GetCount(ThingDefOf.ComponentIndustrial) < 1)
            {
                Messages.Message("MOC_V9_Msg_NeedGolemCost".Translate(), builder, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            ConsumeThingDef(map, ThingDefOf.Steel, 50);
            ConsumeThingDef(map, ThingDefOf.ComponentIndustrial, 1);
            gc.manaGridEnergy -= 40f;

            int nextId = 1;
            for (int i = 0; i < gc.golems.Count; i++)
                if (gc.golems[i].id >= nextId) nextId = gc.golems[i].id + 1;

            gc.golems.Add(new GolemUnitRecord
            {
                id = nextId,
                role = role,
                coreMaterial = coreMat,
                integrity = 100f
            });
            Messages.Message("MOC_V9_Msg_GolemBuilt".Translate(("MOC_V9_GolemRole_" + role).Translate(), ("MOC_V9_GolemCore_" + coreMat).Translate()),
                builder, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        private static void TickGolems(GameComponent_ConcordanceV9 gc, List<Pawn> mages, Map map)
        {
            if (gc.golems == null || gc.golems.Count == 0 || map == null) return;
            Pawn anchor = mages.Count > 0 ? mages[0] : null;
            int matBonus = 0;
            for (int i = 0; i < gc.golems.Count; i++)
            {
                var g = gc.golems[i];
                if (g == null) continue;
                matBonus = (int)g.coreMaterial;
                g.workTicks += 1 + (matBonus >= 2 ? 1 : 0);
                if (g.workTicks < 16) continue;
                g.workTicks = 0;

                switch (g.role)
                {
                    case GolemRoleKind.Worker:
                        if (anchor != null)
                        {
                            Thing st = ThingMaker.MakeThing(ThingDefOf.Steel);
                            st.stackCount = 6 + matBonus * 2;
                            GenPlace.TryPlaceThing(st, anchor.Position, map, ThingPlaceMode.Near);
                        }
                        break;
                    case GolemRoleKind.Harvester:
                        ThingDef moss = DefDatabase<ThingDef>.GetNamedSilentFail("MO_Heartmoss");
                        if (moss != null && anchor != null)
                        {
                            Thing h = ThingMaker.MakeThing(moss);
                            h.stackCount = 3 + matBonus;
                            GenPlace.TryPlaceThing(h, anchor.Position, map, ThingPlaceMode.Near);
                        }
                        break;
                    case GolemRoleKind.Guardian:
                        for (int m = 0; m < mages.Count; m++)
                        {
                            var anat = gc.GetOrCreateAnatomy(mages[m]);
                            anat.SetIntegrity(CorePartKind.Shell, anat.GetIntegrity(CorePartKind.Shell) + 2f + matBonus);
                        }
                        break;
                    case GolemRoleKind.Carrier:
                        GameComponent_ConcordanceStorageNet.Self?.RunSyncPulse(false);
                        break;
                }
            }
        }

        // === Mechanic 24: Evolving Artifacts ===
        private static void TickArtifacts(GameComponent_ConcordanceV9 gc, List<Pawn> mages)
        {
            HediffDef resDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ArtifactResonance");
            for (int i = 0; i < mages.Count; i++)
            {
                Pawn p = mages[i];
                if (p == null || p.Dead || !p.Spawned) continue;
                Thing eq = p.equipment?.Primary;
                if (eq == null) continue;

                var rec = GetOrCreateArtifact(gc, eq);
                bool isMOArt = eq.TryGetComp<CompArtefact>() != null;
                rec.xp += isMOArt ? 2 : 1;

                if (resDef != null && p.health?.hediffSet != null)
                {
                    Hediff h = p.health.hediffSet.GetFirstHediffOfDef(resDef);
                    if (h == null) h = p.health.AddHediff(resDef);
                    h.Severity = Mathf.Clamp(rec.Level / 5f, 0.1f, 1.0f);
                }
            }
        }

        public static ArtifactEvolutionRecord GetOrCreateArtifact(GameComponent_ConcordanceV9 gc, Thing eq)
        {
            for (int i = 0; i < gc.evolvingArtifacts.Count; i++)
            {
                var r = gc.evolvingArtifacts[i];
                if (r != null && r.thingId == eq.thingIDNumber) return r;
            }
            var created = new ArtifactEvolutionRecord { thingId = eq.thingIDNumber, defName = eq.def?.defName ?? "?" };
            gc.evolvingArtifacts.Add(created);
            return created;
        }

        public static ArtifactEvolutionRecord FindEquippedArtifact(GameComponent_ConcordanceV9 gc, Pawn p)
        {
            Thing eq = p?.equipment?.Primary;
            if (eq == null || gc?.evolvingArtifacts == null) return null;
            for (int i = 0; i < gc.evolvingArtifacts.Count; i++)
                if (gc.evolvingArtifacts[i]?.thingId == eq.thingIDNumber) return gc.evolvingArtifacts[i];
            return null;
        }

        // === Mechanic 25: Dynamic Magic Economy ===
        private static void TickEconomy(GameComponent_ConcordanceV9 gc)
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now - gc.economyUpdatedTick < 60000) return; // daily shift
            gc.economyUpdatedTick = now;
            if (gc.marketMultipliers == null || gc.marketMultipliers.Length < 4)
                gc.marketMultipliers = new[] { 1.0f, 1.0f, 1.0f, 1.0f };
            for (int i = 0; i < 4; i++)
                gc.marketMultipliers[i] = Mathf.Clamp(gc.marketMultipliers[i] + Rand.Range(-0.18f, 0.18f), 0.65f, 1.65f);
        }

        public static bool TrySellMarketContract(Pawn actor, MarketCategoryKind cat)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || actor?.Map == null) return false;
            Map map = actor.Map;

            ThingDef sellDef = null;
            int qty = 0;
            int basePrice = 0;
            switch (cat)
            {
                case MarketCategoryKind.Crystals:
                    sellDef = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_DreamCrystal");
                    qty = 1; basePrice = 95;
                    break;
                case MarketCategoryKind.Herbs:
                    sellDef = DefDatabase<ThingDef>.GetNamedSilentFail("MO_Heartmoss");
                    qty = 5; basePrice = 55;
                    break;
                case MarketCategoryKind.Steel:
                    sellDef = ThingDefOf.Steel;
                    qty = 40; basePrice = 75;
                    break;
                case MarketCategoryKind.Relics:
                    sellDef = ThingDefOf.ComponentIndustrial;
                    qty = 2; basePrice = 85;
                    break;
            }
            if (sellDef == null || !ConsumeThingDef(map, sellDef, qty))
            {
                Messages.Message("MOC_V9_Msg_NeedChainInputs".Translate(qty, sellDef?.label ?? "?"),
                    actor, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            float mult = (gc.marketMultipliers != null && gc.marketMultipliers.Length > (int)cat)
                ? gc.marketMultipliers[(int)cat] : 1.0f;
            int payout = Mathf.Max(20, Mathf.RoundToInt(basePrice * mult));
            Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
            silver.stackCount = payout;
            GenPlace.TryPlaceThing(silver, actor.Position, map, ThingPlaceMode.Near);
            gc.economyContractsDone++;
            Messages.Message("MOC_V9_Msg_ContractSold".Translate(("MOC_V9_Mkt_" + cat).Translate(), payout),
                actor, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        private static bool ConsumeThingDef(Map map, ThingDef def, int count)
        {
            if (map == null || def == null || count <= 0) return false;
            if (map.resourceCounter.GetCount(def) < count) return false;
            int remaining = count;
            var list = map.listerThings.ThingsOfDef(def);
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
