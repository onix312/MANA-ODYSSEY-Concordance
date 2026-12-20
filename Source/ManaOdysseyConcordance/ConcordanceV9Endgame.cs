using System;
using System.Collections.Generic;
using ManaOdyssey.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    /// <summary>Mechanic 46: Experimental arcane science tracks.</summary>
    public enum ScienceTrackKind
    {
        LeyCondensation = 0,
        SoulHarmonics = 1,
        PhaseGeometry = 2,
        AetherBiology = 3
    }

    /// <summary>Mechanic 47: Unknown ancient relic record.</summary>
    public class UnknownRelicRecord : IExposable
    {
        public int id;
        public string labelKey = "MOC_V9_Relic_0";
        public int decodeProgress = 0; // 0..100
        public bool decoded = false;

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", 0);
            Scribe_Values.Look(ref labelKey, "labelKey", "MOC_V9_Relic_0");
            Scribe_Values.Look(ref decodeProgress, "decodeProgress", 0);
            Scribe_Values.Look(ref decoded, "decoded", false);
        }
    }

    /// <summary>Mechanic 48: Player-founded custom magic school focus.</summary>
    public enum CustomSchoolFocus
    {
        Resonance = 0,
        Warding = 1,
        Weaving = 2,
        Dominion = 3
    }

    /// <summary>Mechanic 49: 10 colony magical megaprojects.</summary>
    public enum MegaprojectKind
    {
        GrandAetherSpire = 0,
        WorldLeyRing = 1,
        AstralLibrary = 2,
        LivingBastion = 3,
        HarmonyBeacon = 4,
        EternalAcademy = 5,
        SoulMirror = 6,
        StarDock = 7,
        VoidSeal = 8,
        ConcordanceNexus = 9
    }

    /// <summary>Mechanic 50: 10 campaign endings.</summary>
    public enum CampaignEndingKind
    {
        Enlightenment = 0,
        ArcaneRepublic = 1,
        WorldHarmony = 2,
        StarExodus = 3,
        EternalAcademyEnd = 4,
        CouncilHegemony = 5,
        SanctuaryVeil = 6,
        GolemEpoch = 7,
        DreamAscension = 8,
        ConcordanceAge = 9
    }

    /// <summary>
    /// Stage 11 (alpha.10): Mechanics 46 (Experimental Science), 47 (Unknown Relics),
    /// 48 (Custom Magic School), 49 (10 Megaprojects), and 50 (10 Endings).
    /// </summary>
    public static class ConcordanceV9Endgame
    {
        public const int MegaprojectCount = 10;
        public const int EndingCount = 10;

        public static void EnsureArrays(GameComponent_ConcordanceV9 gc)
        {
            if (gc == null) return;
            if (gc.megaprojectProgress == null || gc.megaprojectProgress.Length < MegaprojectCount)
                gc.megaprojectProgress = new int[MegaprojectCount];
            if (gc.unknownRelics == null)
                gc.unknownRelics = new List<UnknownRelicRecord>();
        }

        public static int CountCompletedMegaprojects(GameComponent_ConcordanceV9 gc)
        {
            EnsureArrays(gc);
            int n = 0;
            for (int i = 0; i < MegaprojectCount; i++)
                if (gc.megaprojectProgress[i] >= 100) n++;
            return n;
        }

        public static bool IsEndingUnlocked(GameComponent_ConcordanceV9 gc, CampaignEndingKind kind)
        {
            if (gc == null) return false;
            int megas = CountCompletedMegaprojects(gc);
            int rooms = ConcordanceV9Spaces.CountConsecratedRooms(gc);
            switch (kind)
            {
                case CampaignEndingKind.Enlightenment: return gc.experimentsSucceeded >= 5 || gc.decodedRelicsTotal >= 3;
                case CampaignEndingKind.ArcaneRepublic: return gc.casesClosedTotal >= 2 && gc.activeLawsMask != 0;
                case CampaignEndingKind.WorldHarmony: return gc.expeditionsCompleted >= 2;
                case CampaignEndingKind.StarExodus: return gc.mobileCitadelActive || gc.megaprojectProgress[(int)MegaprojectKind.StarDock] >= 100;
                case CampaignEndingKind.EternalAcademyEnd: return gc.customSchoolRank >= 3;
                case CampaignEndingKind.CouncilHegemony:
                    float maxRep = 0f;
                    if (gc.councilFactionReps != null)
                        for (int i = 0; i < gc.councilFactionReps.Length; i++)
                            if (gc.councilFactionReps[i] > maxRep) maxRep = gc.councilFactionReps[i];
                    return maxRep >= 40f || gc.megaprojectProgress[(int)MegaprojectKind.ConcordanceNexus] >= 100;
                case CampaignEndingKind.SanctuaryVeil: return rooms >= 4 && gc.livingBuildingLevel >= 3;
                case CampaignEndingKind.GolemEpoch: return gc.golems != null && gc.golems.Count >= 3;
                case CampaignEndingKind.DreamAscension: return gc.sharedDreamsTotal >= 4;
                case CampaignEndingKind.ConcordanceAge: return megas >= 3;
                default: return false;
            }
        }

        public static void ProcessRareTick(GameComponent_ConcordanceV9 gc, ConcordanceV9Settings cfg, List<Pawn> mages, int rareTicks)
        {
            if (gc == null || cfg == null || rareTicks <= 0) return;
            EnsureArrays(gc);
            bool doSci = cfg.IsModuleActive(ConcordanceV9Module.ResearchAndCustomSchool);
            bool doMega = cfg.IsModuleActive(ConcordanceV9Module.MegaprojectsAndEndings);
            if (!doSci && !doMega) return;

            if (doSci)
            {
                HediffDef schoolDef = gc.customSchoolFounded
                    ? DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_CustomSchoolAura")
                    : null;
                if (schoolDef != null && mages != null)
                {
                    for (int i = 0; i < mages.Count; i++)
                    {
                        Pawn p = mages[i];
                        if (p == null || p.Dead || !p.Spawned) continue;
                        EnsureHediff(p, schoolDef, 0.5f);
                        if (gc.customSchoolFocus == CustomSchoolFocus.Weaving)
                        {
                            var lit = gc.GetOrCreateLiteracy(p);
                            if (lit != null) lit.xp = Mathf.Min(500, lit.xp + 1);
                        }
                    }
                }
                if (gc.customSchoolFounded && gc.customSchoolRank > 0)
                {
                    V7Reflect.BoostCurrentResearch(0.5f * gc.customSchoolRank, mages != null && mages.Count > 0 ? mages[0] : null);
                }
            }

            if (doMega)
            {
                int done = CountCompletedMegaprojects(gc);
                if (done > 0)
                {
                    gc.manaGridCapacity = Mathf.Max(gc.manaGridCapacity, 100f + done * 40f);
                    gc.manaGridEnergy = Mathf.Min(gc.manaGridCapacity, gc.manaGridEnergy + done * 0.6f);
                }
            }
        }

        public static bool TryRunExperiment(Pawn researcher, ScienceTrackKind track)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || researcher == null) return false;
            if (gc.manaGridEnergy < 16f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(16), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 16f;
            float litBonus = (gc.GetOrCreateLiteracy(researcher)?.Level ?? 1) * 0.06f;
            bool ok = Rand.Value <= Mathf.Clamp(0.68f + litBonus, 0.5f, 0.96f);

            if (ok)
            {
                gc.experimentsSucceeded++;
                V7Reflect.BoostCurrentResearch(45f + (int)track * 10f, researcher);
                HediffDef insDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_RelicInsight");
                if (insDef != null) EnsureHediff(researcher, insDef, 0.6f);
                if (gc.experimentsSucceeded % 3 == 0)
                    AwakeningAndControlUtil.GrantBonusSpellPoints(researcher, 1);
                Messages.Message("MOC_V9_Sci_Success".Translate(researcher.LabelShortCap, ("MOC_V9_Sci_" + track).Translate()),
                    researcher, MessageTypeDefOf.PositiveEvent, false);
            }
            else
            {
                var cast = researcher.TryGetComp<CompManaCast>();
                if (cast != null) cast.SetMana(Mathf.Max(0f, cast.Mana - 12f));
                Messages.Message("MOC_V9_Sci_Fail".Translate(researcher.LabelShortCap, ("MOC_V9_Sci_" + track).Translate()),
                    researcher, MessageTypeDefOf.NeutralEvent, false);
            }
            return ok;
        }

        public static bool TryRecoverUnknownRelic(Pawn actor)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null) return false;
            EnsureArrays(gc);
            if (gc.manaGridEnergy < 14f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(14), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 14f;
            int idx = gc.unknownRelics.Count % 6;
            var rec = new UnknownRelicRecord
            {
                id = gc.unknownRelics.Count + 1,
                labelKey = "MOC_V9_Relic_" + idx,
                decodeProgress = 25,
                decoded = false
            };
            gc.unknownRelics.Add(rec);
            Messages.Message("MOC_V9_Relic_Found".Translate(rec.labelKey.Translate()),
                MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TryDecodeRelic(Pawn scholar)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || scholar == null) return false;
            EnsureArrays(gc);
            UnknownRelicRecord target = null;
            for (int i = 0; i < gc.unknownRelics.Count; i++)
            {
                if (gc.unknownRelics[i] != null && !gc.unknownRelics[i].decoded)
                {
                    target = gc.unknownRelics[i];
                    break;
                }
            }
            if (target == null) return TryRecoverUnknownRelic(scholar);
            if (gc.manaGridEnergy < 12f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(12), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 12f;
            int gain = 30 + (gc.GetOrCreateLiteracy(scholar)?.Level ?? 1) * 8;
            target.decodeProgress = Mathf.Min(100, target.decodeProgress + gain);
            if (target.decodeProgress >= 100)
            {
                target.decoded = true;
                gc.decodedRelicsTotal++;
                HediffDef insDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_RelicInsight");
                if (insDef != null) EnsureHediff(scholar, insDef, 0.7f);
                V7Reflect.BoostCurrentResearch(60f, scholar);
                AwakeningAndControlUtil.GrantBonusSpellPoints(scholar, 1);
                Messages.Message("MOC_V9_Relic_Decoded".Translate(target.labelKey.Translate()),
                    scholar, MessageTypeDefOf.PositiveEvent, false);
            }
            else
            {
                Messages.Message("MOC_V9_Relic_Progress".Translate(target.labelKey.Translate(), target.decodeProgress),
                    scholar, MessageTypeDefOf.TaskCompletion, false);
            }
            return true;
        }

        public static bool TryFoundOrUpgradeSchool(Pawn founder, CustomSchoolFocus focus)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || founder == null) return false;
            if (gc.manaGridEnergy < 22f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(22), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 22f;
            gc.customSchoolFounded = true;
            gc.customSchoolFocus = focus;
            gc.customSchoolRank = Mathf.Clamp(gc.customSchoolRank + 1, 1, 5);
            HediffDef schoolDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_CustomSchoolAura");
            if (schoolDef != null) EnsureHediff(founder, schoolDef, 0.6f);
            AwakeningAndControlUtil.GrantBonusSpellPoints(founder, 1);
            Messages.Message("MOC_V9_School_Updated".Translate(("MOC_V9_SchFoc_" + focus).Translate(), gc.customSchoolRank),
                founder, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TryAdvanceMegaproject(Pawn actor, MegaprojectKind kind)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null) return false;
            EnsureArrays(gc);
            int idx = (int)kind;
            if (gc.megaprojectProgress[idx] >= 100) return false;
            if (gc.manaGridEnergy < 20f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(20), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 20f;
            gc.megaprojectProgress[idx] = Mathf.Min(100, gc.megaprojectProgress[idx] + 25);
            if (gc.megaprojectProgress[idx] >= 100)
            {
                gc.manaGridCapacity += 40f;
                if (actor != null) AwakeningAndControlUtil.GrantBonusSpellPoints(actor, 2);
                AwakeningAndControlUtil.ReduceCouncilHeat(0.25f, ("MOC_V9_Mega_" + kind).Translate());
                Messages.Message("MOC_V9_Mega_Done".Translate(("MOC_V9_Mega_" + kind).Translate()),
                    MessageTypeDefOf.PositiveEvent, false);
            }
            else
            {
                Messages.Message("MOC_V9_Mega_Step".Translate(("MOC_V9_Mega_" + kind).Translate(), gc.megaprojectProgress[idx]),
                    MessageTypeDefOf.TaskCompletion, false);
            }
            return true;
        }

        public static bool TryProclaimEnding(CampaignEndingKind kind)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || !IsEndingUnlocked(gc, kind))
            {
                Messages.Message("MOC_V9_End_Locked".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.proclaimedEnding = kind;
            gc.endingProclaimed = true;
            string title = "MOC_V9_End_LetterTitle".Translate(("MOC_V9_End_" + kind).Translate());
            string body = "MOC_V9_End_LetterBody".Translate(
                ("MOC_V9_End_" + kind).Translate(),
                CountCompletedMegaprojects(gc),
                gc.customSchoolRank,
                gc.expeditionsCompleted);
            Find.LetterStack?.ReceiveLetter(title, body, LetterDefOf.PositiveEvent);
            return true;
        }

        private static void EnsureHediff(Pawn p, HediffDef def, float sev)
        {
            if (p?.health?.hediffSet == null || def == null) return;
            var h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null)
            {
                h = HediffMaker.MakeHediff(def, p);
                h.Severity = sev;
                p.health.AddHediff(h);
            }
            else if (h.Severity < sev) h.Severity = sev;
        }
    }
}
