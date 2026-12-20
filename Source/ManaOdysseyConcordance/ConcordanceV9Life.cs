using System;
using System.Collections.Generic;
using ManaOdyssey.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    /// <summary>Mechanic 36: Magical personality archetypes shaped by traits & awakening.</summary>
    public enum MagicPersonalityKind
    {
        Contemplator = 0,
        Catalyst = 1,
        Archivist = 2,
        Guardian = 3,
        Trickster = 4,
        Dreamer = 5
    }

    public class MagicPersonalityRecord : IExposable
    {
        public int pawnId = -1;
        public MagicPersonalityKind archetype = MagicPersonalityKind.Contemplator;
        public int affinityXp = 0;
        public int Level => Mathf.Clamp(1 + affinityXp / 100, 1, 5);

        public void ExposeData()
        {
            Scribe_Values.Look(ref pawnId, "pawnId", -1);
            Scribe_Values.Look(ref archetype, "archetype", MagicPersonalityKind.Contemplator);
            Scribe_Values.Look(ref affinityXp, "affinityXp", 0);
        }
    }

    /// <summary>Mechanic 38: Collective dream weaving types.</summary>
    public enum SharedDreamKind
    {
        AstralCommons = 0,
        PropheticForge = 1,
        SereneGarden = 2,
        StarLibrary = 3,
        MirrorArena = 4,
        MemoryWeave = 5
    }

    /// <summary>Mechanic 39: Persistent arcane familiar forms.</summary>
    public enum FamiliarFormKind
    {
        Owl = 0,
        Fox = 1,
        Drake = 2,
        Wisp = 3,
        Stag = 4,
        Raven = 5
    }

    public class FamiliarRecord : IExposable
    {
        public int ownerPawnId = -1;
        public FamiliarFormKind form = FamiliarFormKind.Owl;
        public int bondXp = 0;
        public string nickKey = "MOC_V9_Fam_Owl";
        public int Rank => bondXp >= 220 ? 3 : bondXp >= 90 ? 2 : 1;

        public void ExposeData()
        {
            Scribe_Values.Look(ref ownerPawnId, "ownerPawnId", -1);
            Scribe_Values.Look(ref form, "form", FamiliarFormKind.Owl);
            Scribe_Values.Look(ref bondXp, "bondXp", 0);
            Scribe_Values.Look(ref nickKey, "nickKey", "MOC_V9_Fam_Owl");
        }
    }

    /// <summary>
    /// Stage 9 (alpha.8): Mechanics 36 (Magical Personality), 38 (Shared Dreams),
    /// and 39 (Persistent Familiars). Mechanics 37 and 40 are intentionally excluded.
    /// </summary>
    public static class ConcordanceV9Life
    {
        public static MagicPersonalityRecord GetOrCreatePersonality(GameComponent_ConcordanceV9 gc, Pawn p)
        {
            if (gc == null || p == null) return null;
            if (gc.personalities == null) gc.personalities = new List<MagicPersonalityRecord>();
            for (int i = 0; i < gc.personalities.Count; i++)
                if (gc.personalities[i] != null && gc.personalities[i].pawnId == p.thingIDNumber)
                    return gc.personalities[i];

            var rec = new MagicPersonalityRecord
            {
                pawnId = p.thingIDNumber,
                archetype = InferArchetype(p),
                affinityXp = 10
            };
            gc.personalities.Add(rec);
            return rec;
        }

        private static MagicPersonalityKind InferArchetype(Pawn p)
        {
            if (p?.story?.traits?.allTraits != null)
            {
                var tr = p.story.traits.allTraits;
                for (int i = 0; i < tr.Count; i++)
                {
                    string dn = tr[i]?.def?.defName ?? "";
                    if (dn == "FastLearner" || dn == "GreatMemory" || dn == "TooSmart") return MagicPersonalityKind.Archivist;
                    if (dn == "Brawler" || dn == "Tough" || dn == "Steadfast") return MagicPersonalityKind.Guardian;
                    if (dn == "Bloodlust" || dn == "Pyromaniac" || dn == "Abrasive") return MagicPersonalityKind.Catalyst;
                    if (dn == "Nimble" || dn == "Psychopath" || dn == "Greedy") return MagicPersonalityKind.Trickster;
                    if (dn == "Ascetic" || dn == "Kind" || dn == "Sanguine") return MagicPersonalityKind.Contemplator;
                }
            }
            return (MagicPersonalityKind)(Mathf.Abs(p.thingIDNumber) % 6);
        }

        public static FamiliarRecord GetFamiliar(GameComponent_ConcordanceV9 gc, Pawn p)
        {
            if (gc?.familiars == null || p == null) return null;
            for (int i = 0; i < gc.familiars.Count; i++)
                if (gc.familiars[i] != null && gc.familiars[i].ownerPawnId == p.thingIDNumber)
                    return gc.familiars[i];
            return null;
        }

        public static void ProcessRareTick(GameComponent_ConcordanceV9 gc, ConcordanceV9Settings cfg, List<Pawn> mages, int rareTicks)
        {
            if (gc == null || cfg == null || mages == null || mages.Count == 0) return;
            bool doLife = cfg.IsModuleActive(ConcordanceV9Module.PersonalityAndDreams);
            bool doFam = cfg.IsModuleActive(ConcordanceV9Module.Familiars);
            if (!doLife && !doFam) return;

            HediffDef dreamDef = doLife ? DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_DreamHarmony") : null;
            HediffDef famDef = doFam ? DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_FamiliarBond") : null;

            var sleepingMages = doLife ? new List<Pawn>() : null;

            for (int i = 0; i < mages.Count; i++)
            {
                Pawn p = mages[i];
                if (p == null || p.Dead || p.Destroyed || !p.Spawned) continue;
                var cast = p.TryGetComp<CompManaCast>();

                if (doLife)
                {
                    var pers = GetOrCreatePersonality(gc, p);
                    if (pers != null && rareTicks > 0)
                    {
                        pers.affinityXp = Mathf.Min(500, pers.affinityXp + 1);
                        if (cast != null && cast.Mana < cast.MaxMana)
                        {
                            float bonus = 0.6f * pers.Level;
                            if (pers.archetype == MagicPersonalityKind.Contemplator) bonus *= 1.45f;
                            if (pers.archetype == MagicPersonalityKind.Dreamer && !p.Awake()) bonus *= 1.6f;
                            cast.SetMana(Mathf.Min(cast.MaxMana, cast.Mana + bonus));
                        }
                        if (pers.archetype == MagicPersonalityKind.Archivist)
                        {
                            var lit = gc.GetOrCreateLiteracy(p);
                            if (lit != null) lit.xp = Mathf.Min(500, lit.xp + 1);
                        }
                    }
                    if (!p.Awake()) sleepingMages.Add(p);
                }

                if (doFam && famDef != null)
                {
                    var fam = GetFamiliar(gc, p);
                    if (fam != null)
                    {
                        fam.bondXp = Mathf.Min(350, fam.bondXp + 1);
                        float sev = fam.Rank == 3 ? 0.90f : fam.Rank == 2 ? 0.55f : 0.15f;
                        ApplyOrRefreshHediff(p, famDef, sev);
                        if (cast != null && cast.Mana < cast.MaxMana)
                            cast.SetMana(Mathf.Min(cast.MaxMana, cast.Mana + 0.5f * fam.Rank));
                    }
                }
            }

            // Mechanic 38: automatic shared dream weave when >=2 mages sleep near each other
            if (doLife && sleepingMages != null && sleepingMages.Count >= 2)
            {
                Pawn a = sleepingMages[0];
                for (int j = 1; j < sleepingMages.Count; j++)
                {
                    Pawn b = sleepingMages[j];
                    if (a.Map == b.Map && a.Position.DistanceTo(b.Position) <= 14f)
                    {
                        TriggerSharedDreamInternal(gc, a, b, (SharedDreamKind)((gc.sharedDreamsTotal) % 6), dreamDef, false);
                        break;
                    }
                }
            }
        }

        private static void TriggerSharedDreamInternal(GameComponent_ConcordanceV9 gc, Pawn a, Pawn b, SharedDreamKind kind, HediffDef dreamDef, bool notify)
        {
            if (gc == null || a == null) return;
            gc.sharedDreamsTotal++;
            gc.lastSharedDream = kind;

            Pawn[] pair = b != null && b != a ? new[] { a, b } : new[] { a };
            for (int i = 0; i < pair.Length; i++)
            {
                Pawn p = pair[i];
                if (p == null || p.Dead) continue;
                if (dreamDef != null) ApplyOrRefreshHediff(p, dreamDef, 0.5f);
                if (ConcordanceDefOf.MOC_Thought_LucidDream != null)
                    p.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_LucidDream);
                var cast = p.TryGetComp<CompManaCast>();
                if (cast != null) cast.SetMana(Mathf.Min(cast.MaxMana, cast.Mana + 14f));
                if (kind == SharedDreamKind.StarLibrary)
                {
                    var lit = gc.GetOrCreateLiteracy(p);
                    if (lit != null) lit.xp = Mathf.Min(500, lit.xp + 12);
                }
                else if (kind == SharedDreamKind.PropheticForge && gc.manaGridEnergy < gc.manaGridCapacity)
                {
                    gc.manaGridEnergy = Mathf.Min(gc.manaGridCapacity, gc.manaGridEnergy + 12f);
                }
                else if (kind == SharedDreamKind.MirrorArena)
                {
                    var evo = gc.GetOrCreateEvolution(p);
                    if (evo != null) evo.xp += 10;
                }
            }

            if (notify)
            {
                Messages.Message("MOC_V9_Dream_Triggered".Translate(
                    ("MOC_V9_Dream_" + kind).Translate()),
                    MessageTypeDefOf.PositiveEvent, false);
            }
        }

        public static bool TryWeaveSharedDream(Pawn actor, SharedDreamKind kind)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || actor == null || !gc.GetColonyMagesCached().Contains(actor)) return false;
            if (gc.manaGridEnergy < 18f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(18), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 18f;
            Pawn partner = null;
            var mages = gc.GetColonyMagesCached();
            for (int i = 0; i < mages.Count; i++)
            {
                if (mages[i] != null && mages[i] != actor && mages[i].Map == actor.Map)
                {
                    partner = mages[i];
                    break;
                }
            }
            HediffDef dreamDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_DreamHarmony");
            TriggerSharedDreamInternal(gc, actor, partner, kind, dreamDef, true);
            return true;
        }

        public static void CyclePersonality(GameComponent_ConcordanceV9 gc, Pawn p)
        {
            var rec = GetOrCreatePersonality(gc, p);
            if (rec == null) return;
            rec.archetype = (MagicPersonalityKind)(((int)rec.archetype + 1) % 6);
            rec.affinityXp = Mathf.Max(rec.affinityXp, 10);
        }

        public static bool TryBindFamiliar(Pawn owner, FamiliarFormKind form)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || owner == null) return false;
            if (gc.manaGridEnergy < 22f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(22), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 22f;
            if (gc.familiars == null) gc.familiars = new List<FamiliarRecord>();
            var existing = GetFamiliar(gc, owner);
            if (existing == null)
            {
                existing = new FamiliarRecord
                {
                    ownerPawnId = owner.thingIDNumber,
                    form = form,
                    bondXp = 25,
                    nickKey = "MOC_V9_Fam_" + form
                };
                gc.familiars.Add(existing);
            }
            else
            {
                existing.form = form;
                existing.nickKey = "MOC_V9_Fam_" + form;
                existing.bondXp = Mathf.Min(350, existing.bondXp + 35);
            }
            HediffDef famDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_FamiliarBond");
            if (famDef != null) ApplyOrRefreshHediff(owner, famDef, existing.Rank == 3 ? 0.90f : existing.Rank == 2 ? 0.55f : 0.15f);
            Messages.Message("MOC_V9_Fam_Bound".Translate(owner.LabelShortCap, existing.nickKey.Translate(), existing.Rank),
                owner, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TryFeedFamiliar(Pawn owner)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            var fam = GetFamiliar(gc, owner);
            if (gc == null || owner == null || fam == null) return false;
            if (gc.manaGridEnergy < 12f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(12), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 12f;
            fam.bondXp = Mathf.Min(350, fam.bondXp + 45);
            HediffDef famDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_FamiliarBond");
            if (famDef != null) ApplyOrRefreshHediff(owner, famDef, fam.Rank == 3 ? 0.90f : fam.Rank == 2 ? 0.55f : 0.15f);
            Messages.Message("MOC_V9_Fam_Fed".Translate(owner.LabelShortCap, fam.bondXp, fam.Rank),
                owner, MessageTypeDefOf.TaskCompletion, false);
            return true;
        }

        private static void ApplyOrRefreshHediff(Pawn p, HediffDef def, float severity)
        {
            if (p?.health?.hediffSet == null || def == null) return;
            var h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null)
            {
                h = HediffMaker.MakeHediff(def, p);
                h.Severity = severity;
                p.health.AddHediff(h);
            }
            else
            {
                h.Severity = severity;
            }
        }
    }
}
