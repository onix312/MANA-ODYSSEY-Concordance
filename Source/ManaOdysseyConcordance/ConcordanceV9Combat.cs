using System;
using System.Collections.Generic;
using ManaOdyssey;
using ManaOdyssey.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    public enum DuelRuleKind
    {
        NonLethal = 0,
        ManaExhaustion = 1,
        HonorMatch = 2
    }

    public class ActiveDuelRecord : IExposable
    {
        public int mageAId = -1;
        public int mageBId = -1;
        public DuelRuleKind rule = DuelRuleKind.NonLethal;
        public float scoreA = 0f;
        public float scoreB = 0f;
        public int round = 0;
        public bool finished = false;
        public int winnerId = -1;

        public void ExposeData()
        {
            Scribe_Values.Look(ref mageAId, "mageAId", -1);
            Scribe_Values.Look(ref mageBId, "mageBId", -1);
            Scribe_Values.Look(ref rule, "rule", DuelRuleKind.NonLethal);
            Scribe_Values.Look(ref scoreA, "scoreA", 0f);
            Scribe_Values.Look(ref scoreB, "scoreB", 0f);
            Scribe_Values.Look(ref round, "round", 0);
            Scribe_Values.Look(ref finished, "finished", false);
            Scribe_Values.Look(ref winnerId, "winnerId", -1);
        }
    }

    public enum CombatFormationKind
    {
        None = 0,
        AegisLine = 1,
        ArcaneLance = 2,
        MeditationCircle = 3,
        InterceptWeb = 4
    }

    /// <summary>
    /// Real gameplay logic for V9.0 Stage 5 (Mechanics 11-15):
    /// Active Duels, Domain Reinforcement, Combat Formations, Spell Interception,
    /// and Deep Non-Lethal Surrender integrated with existing ResolveUtility.
    /// </summary>
    public static class ConcordanceV9Combat
    {
        private const float FormationRadius = 10f;
        private const float InterceptManaCost = 18f;
        private const int InterceptCooldownTicks = 900;
        private static readonly Dictionary<int, int> interceptCooldownByPawn = new Dictionary<int, int>();

        private static readonly string[] FormationHediffs =
        {
            null,
            "MOC_V9_Form_Aegis",
            "MOC_V9_Form_Lance",
            "MOC_V9_Form_Circle",
            "MOC_V9_Form_Intercept"
        };

        public static void ProcessRareTick(
            GameComponent_ConcordanceV9 gc,
            ConcordanceV9Settings cfg,
            List<Pawn> mages,
            int ticksElapsed)
        {
            if (cfg.IsModuleActive(ConcordanceV9Module.ActiveDuels))
                TickActiveDuels(gc, mages);

            if (cfg.IsModuleActive(ConcordanceV9Module.CombatFormations))
                SyncFormations(gc, mages);
            else
                ClearAllFormationHediffs(mages);
        }

        // === Mechanic 11: Active Mage Duels ===
        public static bool TryStartDuel(Pawn a, Pawn b, DuelRuleKind rule)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || a == null || b == null || a == b) return false;
            if (gc.activeDuel != null && !gc.activeDuel.finished)
            {
                Messages.Message("MOC_V9_Msg_DuelAlreadyActive".Translate(), a, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (a.Map == null || a.Map != b.Map)
            {
                Messages.Message("MOC_V9_Msg_DuelSameMap".Translate(), a, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            gc.activeDuel = new ActiveDuelRecord
            {
                mageAId = a.thingIDNumber,
                mageBId = b.thingIDNumber,
                rule = rule,
                scoreA = 0f,
                scoreB = 0f,
                round = 0,
                finished = false,
                winnerId = -1
            };
            Messages.Message("MOC_V9_Msg_DuelStarted".Translate(a.LabelShortCap, b.LabelShortCap, ("MOC_V9_DuelRule_" + rule).Translate()),
                a, MessageTypeDefOf.NeutralEvent, false);
            return true;
        }

        private static void TickActiveDuels(GameComponent_ConcordanceV9 gc, List<Pawn> mages)
        {
            var d = gc.activeDuel;
            if (d == null || d.finished) return;

            Pawn a = FindById(mages, d.mageAId);
            Pawn b = FindById(mages, d.mageBId);
            if (a == null || b == null || a.Dead || b.Dead || a.Map == null || a.Map != b.Map)
            {
                d.finished = true;
                return;
            }

            var ca = a.TryGetComp<CompManaCast>();
            var cb = b.TryGetComp<CompManaCast>();
            var coreA = a.TryGetComp<CompManaCore>();
            var coreB = b.TryGetComp<CompManaCore>();
            if (ca == null || cb == null || coreA == null || coreB == null) { d.finished = true; return; }

            d.round++;
            float effA = gc.GetOrCreateAnatomy(a).CastEfficiencyMultiplier();
            float effB = gc.GetOrCreateAnatomy(b).CastEfficiencyMultiplier();
            float powerA = (1f + coreA.Stage * 0.6f) * effA * Rand.Range(0.75f, 1.35f);
            float powerB = (1f + coreB.Stage * 0.6f) * effB * Rand.Range(0.75f, 1.35f);

            ca.SetMana(Mathf.Max(0f, ca.Mana - 9f));
            cb.SetMana(Mathf.Max(0f, cb.Mana - 9f));
            d.scoreA += powerA;
            d.scoreB += powerB;

            bool exhaustStop = d.rule == DuelRuleKind.ManaExhaustion && (ca.Mana <= 5f || cb.Mana <= 5f);
            bool roundStop = d.round >= 6 || Mathf.Abs(d.scoreA - d.scoreB) >= 6f;

            if (exhaustStop || roundStop)
            {
                d.finished = true;
                bool aWon = exhaustStop ? ca.Mana >= cb.Mana : d.scoreA >= d.scoreB;
                Pawn winner = aWon ? a : b;
                Pawn loser = aWon ? b : a;
                d.winnerId = winner.thingIDNumber;

                gc.duelWinsByPawn[winner.thingIDNumber] = (gc.duelWinsByPawn.TryGetValue(winner.thingIDNumber, out int w) ? w : 0) + 1;
                HediffDef mom = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_DuelMomentum");
                if (mom != null && winner.health?.hediffSet != null && !winner.health.hediffSet.HasHediff(mom))
                    winner.health.AddHediff(mom);

                if (d.rule == DuelRuleKind.HonorMatch)
                    AwakeningAndControlUtil.GrantBonusSpellPoints(winner, 1);

                // Gentle safe wear on loser channels (never lethal)
                var lAnat = gc.GetOrCreateAnatomy(loser);
                lAnat.SetIntegrity(CorePartKind.Channels, lAnat.GetIntegrity(CorePartKind.Channels) - 3f);

                Messages.Message("MOC_V9_Msg_DuelFinished".Translate(winner.LabelShortCap, loser.LabelShortCap, d.round),
                    winner, MessageTypeDefOf.PositiveEvent, false);
            }
        }

        // === Mechanic 12: Active Domain inspection & reinforcement ===
        public static HediffComp_ManaDomain GetActiveDomain(Pawn p)
        {
            var hediffs = p?.health?.hediffSet?.hediffs;
            if (hediffs == null) return null;
            for (int i = 0; i < hediffs.Count; i++)
            {
                var comp = (hediffs[i] as HediffWithComps)?.GetComp<HediffComp_ManaDomain>();
                if (comp != null) return comp;
            }
            return null;
        }

        public static bool TryReinforceDomain(Pawn p)
        {
            if (p == null) return false;
            var dom = GetActiveDomain(p);
            if (dom == null)
            {
                Messages.Message("MOC_V9_Msg_NoActiveDomain".Translate(p.LabelShortCap), p, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            var cast = p.TryGetComp<CompManaCast>();
            if (cast == null || cast.Mana < 25f)
            {
                Messages.Message("MOC_V9_Msg_NeedManaAmount".Translate(25), p, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            cast.SetMana(cast.Mana - 25f);
            dom.radius = Mathf.Min(22f, dom.radius + 1.5f);
            dom.strength = Mathf.Max(dom.Strength, 1f) + 1.25f;
            if (dom.endTick > 0) dom.endTick += 1200;
            Messages.Message("MOC_V9_Msg_DomainReinforced".Translate(p.LabelShortCap, dom.radius.ToString("0.0")),
                p, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        // === Mechanic 13: Combat Formations ===
        private static void SyncFormations(GameComponent_ConcordanceV9 gc, List<Pawn> mages)
        {
            CombatFormationKind active = gc.activeFormation;
            for (int i = 0; i < mages.Count; i++)
            {
                Pawn p = mages[i];
                if (p == null || p.Dead || !p.Spawned || p.health?.hediffSet == null) continue;

                bool linked = active != CombatFormationKind.None && HasNearbyAllyMage(p, mages, FormationRadius);
                for (int k = 1; k < FormationHediffs.Length; k++)
                {
                    HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(FormationHediffs[k]);
                    if (def == null) continue;
                    Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
                    bool shouldHave = linked && (int)active == k;
                    if (shouldHave && h == null) p.health.AddHediff(def);
                    else if (!shouldHave && h != null) p.health.RemoveHediff(h);
                }
            }
        }

        private static void ClearAllFormationHediffs(List<Pawn> mages)
        {
            for (int i = 0; i < mages.Count; i++)
            {
                Pawn p = mages[i];
                if (p?.health?.hediffSet == null) continue;
                for (int k = 1; k < FormationHediffs.Length; k++)
                {
                    HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(FormationHediffs[k]);
                    if (def == null) continue;
                    Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
                    if (h != null) p.health.RemoveHediff(h);
                }
            }
        }

        private static bool HasNearbyAllyMage(Pawn p, List<Pawn> mages, float radius)
        {
            for (int i = 0; i < mages.Count; i++)
            {
                Pawn o = mages[i];
                if (o == null || o == p || o.Dead || !o.Spawned || o.Map != p.Map) continue;
                if (o.Position.InHorDistOf(p.Position, radius)) return true;
            }
            return false;
        }

        // === Mechanic 14: Spell Interception (Harmony Prefix on SpellRun.Release) ===
        public static bool IsInterceptEnabled(GameComponent_ConcordanceV9 gc, Pawn p)
        {
            if (gc?.interceptDisabledIds == null || p == null) return true;
            return !gc.interceptDisabledIds.Contains(p.thingIDNumber);
        }

        public static void ToggleIntercept(GameComponent_ConcordanceV9 gc, Pawn p)
        {
            if (gc == null || p == null) return;
            if (gc.interceptDisabledIds.Contains(p.thingIDNumber))
                gc.interceptDisabledIds.Remove(p.thingIDNumber);
            else
                gc.interceptDisabledIds.Add(p.thingIDNumber);
        }

        public static bool TryInterceptHostileRelease(SpellRun run)
        {
            if (run == null || run.cancelled || run.released) return false;
            Pawn caster = run.caster;
            Map map = run.map;
            if (caster == null || map == null || caster.Faction == null || !caster.HostileTo(Faction.OfPlayer))
                return false;

            var gc = GameComponent_ConcordanceV9.Self;
            var cfg = GameComponent_ConcordanceV9.V9Settings;
            if (gc == null || cfg == null || !cfg.IsModuleActive(ConcordanceV9Module.SpellInterception)) return false;

            int now = Find.TickManager?.TicksGame ?? 0;
            float range = gc.activeFormation == CombatFormationKind.InterceptWeb ? 24f : 18f;
            var mages = gc.GetColonyMagesCached();

            for (int i = 0; i < mages.Count; i++)
            {
                Pawn def = mages[i];
                if (def == null || def.Dead || !def.Spawned || def.Downed || def.Map != map) continue;
                if (!IsInterceptEnabled(gc, def)) continue;
                if (!def.Position.InHorDistOf(caster.Position, range)) continue;
                if (interceptCooldownByPawn.TryGetValue(def.thingIDNumber, out int readyAt) && now < readyAt) continue;

                var cast = def.TryGetComp<CompManaCast>();
                if (cast == null || cast.Mana < InterceptManaCost) continue;

                float resist = gc.GetOrCreateAnatomy(def).RuptureResistance();
                float effCost = InterceptManaCost * (1f - resist * 0.25f);
                cast.SetMana(Mathf.Max(0f, cast.Mana - effCost));
                interceptCooldownByPawn[def.thingIDNumber] = now + InterceptCooldownTicks;
                gc.interceptionsTotal++;
                run.Cancel();
                Messages.Message("MOC_V9_Msg_SpellIntercepted".Translate(def.LabelShortCap, caster.LabelShortCap),
                    def, MessageTypeDefOf.PositiveEvent, false);
                return true;
            }
            return false;
        }

        // === Mechanic 15: Deep Non-Lethal Surrender & Capture ===
        public static int CountWaveringHostiles(Map map, float threshold = 52f)
        {
            if (map == null) return 0;
            int count = 0;
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !p.HostileTo(Faction.OfPlayer) || !p.RaceProps.Humanlike) continue;
                if (ResolveUtility.ComputeResolve(p) <= threshold) count++;
            }
            return count;
        }

        public static int TryDemandSurrender(Pawn initiator, float threshold = 52f)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (initiator?.Map == null || gc == null) return 0;
            int accepted = 0;
            var pawns = initiator.Map.mapPawns.AllPawnsSpawned;
            var copy = new List<Pawn>(pawns.Count);
            for (int i = 0; i < pawns.Count; i++) copy.Add(pawns[i]);

            for (int i = 0; i < copy.Count; i++)
            {
                Pawn foe = copy[i];
                if (foe == null || foe.Dead || !foe.HostileTo(Faction.OfPlayer) || !foe.RaceProps.Humanlike) continue;
                float res = ResolveUtility.ComputeResolve(foe);
                if (res <= threshold)
                {
                    if (ResolveUtility.TrySurrender(foe, initiator, threshold, allowHealthy: true))
                        accepted++;
                }
                else if (res <= threshold + 16f && ConcordanceDefOf.MOC_SurrenderOffer != null && foe.health?.hediffSet != null &&
                         !foe.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_SurrenderOffer))
                {
                    foe.health.AddHediff(ConcordanceDefOf.MOC_SurrenderOffer);
                }
            }
            gc.surrendersAcceptedTotal += accepted;
            Messages.Message("MOC_V9_Msg_SurrenderDemandResult".Translate(accepted),
                initiator, accepted > 0 ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NeutralEvent, false);
            return accepted;
        }

        private static Pawn FindById(List<Pawn> list, int id)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].thingIDNumber == id) return list[i];
            return null;
        }
    }
}
