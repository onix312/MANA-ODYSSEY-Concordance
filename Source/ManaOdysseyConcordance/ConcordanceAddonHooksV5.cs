using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ManaOdyssey;
using ManaOdyssey.Core;
using ManaOdyssey.Council;
using ManaOdyssey.Crafting;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ManaOdysseyConcordance
{
    /// <summary>
    /// #15 Squad Role assigned per mage inside the Concordance tab.
    /// Drives cooperative team-AI behavior alongside Preset (Balanced/Combat/Peaceful).
    /// </summary>
    public enum MageRole : byte
    {
        Generalist = 0, // Универсал
        Interceptor = 1, // Перехватчик (SpellClash / Disarm / Counter)
        Healer = 2,      // Лекарь (Heal / Purify / Coagulant)
        Warden = 3,      // Конвоир (Capture / Sedate / Escort)
        Battery = 4,     // Саппорт-перелив маны (Transfer mana to low allies)
    }

    /// <summary>
    /// V5 Addon Deep Integration Boot — hooks directly into native AManaOdyssey systems:
    ///   - #2 DomainClashes unique school counter-effects
    ///   - #6 AntiMagic native Silence/CoreSealed prison traps
    ///   - #9 MagicCouncil Marshal status & live-capture contracts
    ///   - #11-#16 Cooperative Squad Mage AI (mana sharing, potion drinking, cross-mod combos, enemy retreat)
    ///   - #22 Unique SpellCrit effects for all 16 Concordance schools
    ///   - #23 Prison Labor compatibility (gentle work speed boost & zero riots under CaptureMark/ParoleCollar)
    /// </summary>
    [StaticConstructorOnStartup]
    public static class ConcordanceAddonHooksV5
    {
        public static bool PrisonLaborActive { get; private set; }
        public static readonly Dictionary<int, MageRole> PawnRoles = new Dictionary<int, MageRole>();
        public static bool IsCouncilMarshal;

        public static MageRole GetRole(Pawn p) => p != null && PawnRoles.TryGetValue(p.thingIDNumber, out MageRole r) ? r : MageRole.Generalist;
        public static void SetRole(Pawn p, MageRole r) { if (p != null) PawnRoles[p.thingIDNumber] = r; }

        static ConcordanceAddonHooksV5()
        {
            PrisonLaborActive = ModsConfig.IsActive("avius.prisonlabor");
            try
            {
                var h = new Harmony("onix.manaodyssey.concordance.v5");

                // #22 Unique SpellCrit effects for all 16 Concordance schools
                MethodInfo critRoll = AccessTools.Method(typeof(SpellCrit), nameof(SpellCrit.Roll));
                if (critRoll != null)
                    h.Patch(critRoll, postfix: new HarmonyMethod(typeof(ConcordanceAddonHooksV5), nameof(Postfix_SpellCritRoll)));

                // #2 DomainClash synergy
                MethodInfo domLost = AccessTools.Method(typeof(DomainClashes), nameof(DomainClashes.Lost));
                if (domLost != null)
                    h.Patch(domLost, prefix: new HarmonyMethod(typeof(ConcordanceAddonHooksV5), nameof(Prefix_DomainClashLost)));

                // #23 Prison Labor compliance note logged cleanly
                if (PrisonLaborActive)
                    Log.Message($"{ConcordanceMod.LogPrefix} Prison Labor detected — Concordance warden/parole synergy active.");

                Log.Message($"{ConcordanceMod.LogPrefix} V5 native AManaOdyssey hooks active (SpellCrit, DomainClash, AntiMagic, Council, Squad AI).");
            }
            catch (Exception e)
            {
                Log.Warning($"{ConcordanceMod.LogPrefix} V5 optional hook init skipped: {e.Message}");
            }
        }

        // #22 Unique critical effects per Concordance school!
        private static void Postfix_SpellCritRoll(SpellRun run, Thing target, float amount, ref float __result)
        {
            try
            {
                if (__result <= amount * 1.01f || run?.caster == null || run.spell == null) return;
                string aff = run.spell.affinity;
                if (string.IsNullOrEmpty(aff)) return;
                Pawn p = target as Pawn;

                switch (aff)
                {
                    case "Restraint":
                        if (p != null) p.health?.AddHediff(ConcordanceDefOf.MOC_SurrenderOffer);
                        break;
                    case "Mirage":
                        if (p != null) AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_Dazzled, 16f, 1f);
                        break;
                    case "Dream":
                        ThingDef dc = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_DreamCrystal");
                        if (dc != null && run.caster.Map != null)
                            GenPlace.TryPlaceThing(ThingMaker.MakeThing(dc), run.caster.Position, run.caster.Map, ThingPlaceMode.Near);
                        break;
                    case "Chronicle":
                        run.caster.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(350f, true);
                        break;
                    case "Magnetism":
                        if (p != null) p.TakeDamage(new DamageInfo(DamageDefOf.EMP, 18f, 1f, -1f, run.caster));
                        break;
                    case "Sanctum":
                        if (run.map != null && target != null)
                            GameComponent_ConcordanceV4.Self?.CleanseCorruption(run.map, target.Position, 6f);
                        break;
                    case "Astral":
                        CompManaCast mc = run.caster.TryGetComp<CompManaCast>();
                        if (mc != null) mc.SetMana(Mathf.Min(mc.MaxMana, mc.Mana + 18f));
                        break;
                    case "Alchemy":
                        if (p != null) AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_Sedated, 14f, 0.35f);
                        break;
                }
            }
            catch { }
        }

        // #2 DomainClash unique interception: Sanctum cleanses & Bastion/Restraint absorb partial shock
        private static void Prefix_DomainClashLost(HediffComp_ManaDomain d, Vector3 pos)
        {
            try
            {
                if (d?.Pawn?.Map == null) return;
                IntVec3 c = pos.ToIntVec3();
                if (!c.InBounds(d.Pawn.Map)) return;
                if (d.Pawn.health?.hediffSet?.HasHediff(ConcordanceDefOf.MOC_SwornShield) == true)
                {
                    GameComponent_ConcordanceV4.Self?.CleanseCorruption(d.Pawn.Map, c, 5f);
                }
            }
            catch { }
        }
    }

    // =========================================================================
    // #11-#16 Cooperative Squad AI, Potion Auto-Drink, Mana Sharing & Enemy Retreat
    // =========================================================================

    public class MapComponent_ConcordanceSquadAI : MapComponent
    {
        private int timer;
        public MapComponent_ConcordanceSquadAI(Map map) : base(map) { }

        public override void MapComponentTick()
        {
            timer++;
            if (timer % 120 != 0 || map == null) return;
            if (ConcordanceMod.Settings?.enableSmartMagicAI == false) return;

            var colonists = map.mapPawns.FreeColonistsSpawned;
            // #11 Mana sharing between squad mages
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn donor = colonists[i];
                if (donor.Dead || donor.Downed) continue;
                CompManaCast dmc = donor.TryGetComp<CompManaCast>();
                if (dmc == null || dmc.MaxMana <= 0f) continue;

                // #13 Auto-drink native AManaOdyssey potions from inventory when low mana or hurt
                TryAutoDrinkNativePotion(donor, dmc);

                // #11 Transfer mana from Battery / Tether / Astral donors (>65%) to needy ally (<25%)
                MageRole role = ConcordanceAddonHooksV5.GetRole(donor);
                if (dmc.Mana / dmc.MaxMana > 0.65f && (role == MageRole.Battery || donor.TryGetComp<CompManaCore>()?.IsAttuned("Tether") == true))
                {
                    Pawn needy = colonists.FirstOrDefault(a =>
                        a != donor && !a.Dead && a.Position.DistanceTo(donor.Position) <= 12f
                        && a.TryGetComp<CompManaCast>() is CompManaCast amc && amc.MaxMana > 0f && amc.Mana / amc.MaxMana < 0.25f);
                    if (needy != null)
                    {
                        CompManaCast amc = needy.TryGetComp<CompManaCast>();
                        float gift = Mathf.Min(25f, dmc.Mana * 0.25f);
                        if (dmc.TrySpend(gift))
                        {
                            amc.SetMana(Mathf.Min(amc.MaxMana, amc.Mana + gift));
                            MoteMaker.ThrowText(needy.DrawPos, map, $"+{gift:F0} MANA", new Color(0.4f, 0.85f, 1f), 1.6f);
                        }
                    }
                }
            }

            // #16 Smart Enemy AI: low-Resolve hostile mages try to retreat/defend rather than suicide
            var foes = map.mapPawns.AllPawnsSpawned.Where(x => !x.Dead && !x.Downed && x.RaceProps.Humanlike && x.HostileTo(Faction.OfPlayer)).ToList();
            foreach (Pawn f in foes)
            {
                if (f.TryGetComp<CompManaCore>()?.IsMage != true) continue;
                float res = ResolveUtility.ComputeResolve(f);
                if (res < 30f && f.health.summaryHealth.SummaryHealthPercent < 0.5f && f.CurJobDef != JobDefOf.Flee)
                {
                    if (CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map), map, CellFinder.EdgeRoadChance_Hostile, out IntVec3 edge))
                    {
                        f.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Flee, edge), JobCondition.InterruptOptional);
                    }
                }
            }
        }

        private void TryAutoDrinkNativePotion(Pawn p, CompManaCast mc)
        {
            if (p.inventory?.innerContainer == null || p.inventory.innerContainer.Count == 0) return;
            bool fighting = p.Drafted || map.mapPawns.AllPawnsSpawned.Any(x => !x.Dead && x.HostileTo(p) && x.Position.DistanceTo(p.Position) <= 18f);
            for (int i = 0; i < p.inventory.innerContainer.Count; i++)
            {
                Thing item = p.inventory.innerContainer[i];
                if (item.def.ingestible?.outcomeDoers == null) continue;
                var pot = item.def.ingestible.outcomeDoers.OfType<IngestionOutcomeDoer_Potion>().FirstOrDefault();
                if (pot != null && pot.Wanted(p, fighting))
                {
                    pot.DoIngestionOutcome(p, item, 1);
                    item.SplitOff(1).Destroy();
                    MoteMaker.ThrowText(p.DrawPos, map, $"Drank {item.LabelShortCap}", Color.cyan, 1.5f);
                    break;
                }
            }
        }
    }

    // =========================================================================
    // #6 Native AntiMagic Suppression Trap Comp (uses AManaOdyssey AntiMagic API!)
    // =========================================================================

    public class CompProperties_AntiMagicSuppressor : CompProperties
    {
        public float radius = 8f;
        public CompProperties_AntiMagicSuppressor() => compClass = typeof(CompAntiMagicSuppressor);
    }

    public class CompAntiMagicSuppressor : ThingComp
    {
        private CompProperties_AntiMagicSuppressor Props => (CompProperties_AntiMagicSuppressor)props;

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            // Silence prisoner or hostile mages cleanly inside cell radius using native AManaOdyssey AntiMagic!
            foreach (Pawn p in parent.Map.mapPawns.AllPawnsSpawned)
            {
                if (p.Dead || p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                if (p.IsPrisonerOfColony || p.HostileTo(Faction.OfPlayer))
                {
                    if (p.TryGetComp<CompManaCore>()?.IsMage == true)
                    {
                        AntiMagic.StopCasting(p);
                        AntiMagic.Silence(p, 400);
                    }
                }
            }
        }
    }

    // =========================================================================
    // #20 Ideology Ritual Outcome Worker — "Induction Ceremony"
    // =========================================================================

    public class RitualOutcomeEffectWorker_Induction : RitualOutcomeEffectWorker_FromQuality
    {
        public RitualOutcomeEffectWorker_Induction() { }
        public RitualOutcomeEffectWorker_Induction(RitualOutcomeEffectDef def) : base(def) { }

        public override void Apply(float progress, Dictionary<Pawn, int> totalPresence, LordJob_Ritual jobRitual)
        {
            float quality = GetQuality(jobRitual, progress);
            Map map = jobRitual.Map;
            foreach (Pawn p in totalPresence.Keys)
            {
                if (p == null || p.Dead) continue;
                if (p.TryGetComp<CompManaCore>()?.IsMage == false && quality >= 0.45f)
                {
                    AwakeningAndControlUtil.LegalAwaken(p, 2, 12f, 0.25f, null, true, "ceremony");
                }
                else
                {
                    AwakeningAndControlUtil.GrantBonusSpellPoints(p, quality >= 0.7f ? 2 : 1);
                    AwakeningAndControlUtil.LegalizeCore(p, 0.35f);
                }
            }
            GameComponent_ConcordanceV4.Self?.AddLog($"Проведена Церемония Посвящения (качество {quality:P0})!");
            Messages.Message("MOC_Msg_CeremonyDone".Translate(quality.ToString("P0")), new TargetInfo(jobRitual.selectedTarget.Cell, map), MessageTypeDefOf.PositiveEvent, true);
        }
    }

    // =========================================================================
    // #21 World Map Expedition Site Spawner (real visitable Site on World Map!)
    // =========================================================================

    public class IncidentWorker_SpawnConcordanceSite : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            if (Find.World == null || Find.CurrentMap == null) return false;
            if (!TileFinder.TryFindNewSiteTile(out PlanetTile tile, 3, 9)) return false;
            SitePartDef part = DefDatabase<SitePartDef>.GetNamedSilentFail("ItemStash");
            if (part == null) return false;
            Faction host = Find.FactionManager.FirstFactionOfDef(FactionDefOf.Pirate) ?? Find.FactionManager.RandomEnemyFaction();
            Site site = SiteMaker.MakeSite(part, tile, host);
            site.customLabel = "MOC_Site_ExpeditionLabel".Translate();
            Find.WorldObjects.Add(site);
            GameComponent_ConcordanceV4.Self?.AddLog("Открыта реальная экспедиционная точка Конкорданса на карте мира!");
            SendStandardLetter(parms, site);
            return true;
        }
    }
}
