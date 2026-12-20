using System;
using System.Collections.Generic;
using ManaOdyssey.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    // === Mechanic 16: Magic Academy ===
    public enum AcademyTrack
    {
        Basics = 0,
        Control = 1,
        Alchemy = 2,
        Combat = 3,
        HistoryTheory = 4
    }

    public class AcademyStudentState : IExposable
    {
        public bool enrolled = false;
        public bool graduated = false;
        public AcademyTrack track = AcademyTrack.Basics;
        public float semesterProgress = 0f; // 0..100
        public int termsCompleted = 0;

        public void ExposeData()
        {
            Scribe_Values.Look(ref enrolled, "enrolled", false);
            Scribe_Values.Look(ref graduated, "graduated", false);
            Scribe_Values.Look(ref track, "track", AcademyTrack.Basics);
            Scribe_Values.Look(ref semesterProgress, "semesterProgress", 0f);
            Scribe_Values.Look(ref termsCompleted, "termsCompleted", 0);
        }
    }

    // === Mechanic 17: Mentoring ===
    public class MentorPairRecord : IExposable
    {
        public int mentorId = -1;
        public int apprenticeId = -1;
        public float bondProgress = 0f; // 0..100
        public bool completed = false;

        public void ExposeData()
        {
            Scribe_Values.Look(ref mentorId, "mentorId", -1);
            Scribe_Values.Look(ref apprenticeId, "apprenticeId", -1);
            Scribe_Values.Look(ref bondProgress, "bondProgress", 0f);
            Scribe_Values.Look(ref completed, "completed", false);
        }
    }

    // === Mechanic 18: 12 Awakening Paths ===
    public enum AwakeningPathKind
    {
        AcademyInitiation = 0,
        MeditationEnlightenment = 1,
        CrystalResonance = 2,
        AlchemicalElixir = 3,
        NearDeathCrisis = 4,
        StormLightning = 5,
        DreamVision = 6,
        MentorAwakening = 7,
        ForbiddenVoidPact = 8,
        BloodlineCatalyst = 9,
        RunicRitual = 10,
        AnomalyExposure = 11
    }

    public class AwakeningRecord : IExposable
    {
        public AwakeningPathKind path = AwakeningPathKind.MeditationEnlightenment;
        public bool recorded = false;
        public int awakenedTick = -1;

        public void ExposeData()
        {
            Scribe_Values.Look(ref path, "path", AwakeningPathKind.MeditationEnlightenment);
            Scribe_Values.Look(ref recorded, "recorded", false);
            Scribe_Values.Look(ref awakenedTick, "awakenedTick", -1);
        }
    }

    // === Mechanic 19: Magical Literacy ===
    public class LiteracyState : IExposable
    {
        public float score = 10f; // 0..100
        public int studySessions = 0;

        public int Rank
        {
            get
            {
                if (score >= 75f) return 3; // Grand Scribe
                if (score >= 45f) return 2; // Archivist
                if (score >= 20f) return 1; // Apprentice Reader
                return 0;                   // Illiterate
            }
        }

        public float TranslationErrorChance() => Mathf.Clamp(0.45f - score * 0.0042f, 0.02f, 0.45f);

        public void ExposeData()
        {
            Scribe_Values.Look(ref score, "score", 10f);
            Scribe_Values.Look(ref studySessions, "studySessions", 0);
        }
    }

    // === Mechanic 20: Magical Heredity snapshot ===
    public class HeredityInfo
    {
        public bool hasBiotechGene;
        public string geneAffinity;
        public bool hasMageParent;
        public int magicGeneCount;
        public int generationHint;
    }

    /// <summary>
    /// Flat per-pawn serialization wrapper for Stage 3 (Mechanics 16, 18, 19).
    /// Keeps full V7/V8/alpha.1 save compatibility.
    /// </summary>
    public class PawnV9EduRecord : IExposable
    {
        public int pawnId;
        public AcademyStudentState academy;
        public AwakeningRecord awakening;
        public LiteracyState literacy;

        public void ExposeData()
        {
            Scribe_Values.Look(ref pawnId, "pawnId", -1);
            Scribe_Deep.Look(ref academy, "academy");
            Scribe_Deep.Look(ref awakening, "awakening");
            Scribe_Deep.Look(ref literacy, "literacy");
        }
    }

    /// <summary>
    /// Real gameplay logic for V9.0 Stage 3 (Mechanics 16-20).
    /// Reuses existing AwakeningAndControlUtil, GameComponent_ConcordanceV6, and ManaOdyssey.Core.MagicGenes.
    /// </summary>
    public static class ConcordanceV9EducationAndHeredity
    {
        private static readonly string[] AcademyBuildingDefs =
        {
            "MOC_AcademyClassroom",
            "MOC_AcademicLectern",
            "MOC_AcademyRosterDesk",
            "MOC_ArchiveOfAllTime",
            "MOC_LibraryCopier",
            "MOC_ScrollTechniqueCabinet"
        };

        public static void ProcessRareTick(
            GameComponent_ConcordanceV9 gc,
            ConcordanceV9Settings cfg,
            List<Pawn> mages,
            int ticksElapsed)
        {
            bool doAcademy = cfg.IsModuleActive(ConcordanceV9Module.AcademyAndMentoring);
            bool doLiteracy = cfg.IsModuleActive(ConcordanceV9Module.MagicalLiteracy);
            bool doHeredity = cfg.IsModuleActive(ConcordanceV9Module.MagicHeredity);
            if (!doAcademy && !doLiteracy && !doHeredity) return;

            float dt = ticksElapsed / 250f;
            var v6 = GameComponent_ConcordanceV6.Self;

            if (doAcademy || doLiteracy)
            {
                for (int i = 0; i < mages.Count; i++)
                {
                    Pawn p = mages[i];
                    if (p == null || p.Dead || !p.Spawned) continue;

                    Map map = p.Map;
                    int facilities = map != null ? CountAcademyBuildings(map) : 0;
                    bool hasLibrary = map != null && HasDefOnMap(map, "MOC_LibraryCopier");

                    if (doLiteracy)
                    {
                        var lit = gc.GetOrCreateLiteracy(p);
                        float passive = 0.03f * dt;
                        if (hasLibrary) passive += 0.08f * dt;
                        if (facilities > 0) passive += 0.04f * dt;
                        if (p.CurJobDef == JobDefOf.Research) passive += 0.14f * dt;
                        lit.score = Mathf.Clamp(lit.score + passive, 0f, 100f);
                        SyncLiteracyHediff(p, lit);
                    }

                    if (doAcademy)
                    {
                        var acad = gc.GetOrCreateAcademy(p);
                        if (acad.enrolled && !acad.graduated)
                        {
                            float litBonus = doLiteracy ? 1f + gc.GetOrCreateLiteracy(p).score * 0.004f : 1f;
                            float roomBonus = 1f + Mathf.Min(facilities, 5) * 0.22f;
                            float intelBonus = 0.85f + (p.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0) * 0.04f;
                            float gain = 0.45f * litBonus * roomBonus * intelBonus * dt;
                            acad.semesterProgress = Mathf.Clamp(acad.semesterProgress + gain, 0f, 100f);
                            v6?.AddAcademyProgress(p, gain);
                        }
                    }

                    if (doHeredity)
                    {
                        SyncBloodlineHediff(p);
                    }
                }
            }

            if (doAcademy && gc.mentorPairs != null && gc.mentorPairs.Count > 0)
            {
                ProcessMentoringPairs(gc, mages, dt, doLiteracy);
            }
        }

        private static void ProcessMentoringPairs(GameComponent_ConcordanceV9 gc, List<Pawn> mages, float dt, bool doLiteracy)
        {
            var byId = new Dictionary<int, Pawn>(mages.Count);
            for (int i = 0; i < mages.Count; i++)
                if (mages[i] != null) byId[mages[i].thingIDNumber] = mages[i];

            for (int i = gc.mentorPairs.Count - 1; i >= 0; i--)
            {
                var pair = gc.mentorPairs[i];
                if (pair == null || pair.completed) continue;
                if (!byId.TryGetValue(pair.mentorId, out Pawn mentor) || !byId.TryGetValue(pair.apprenticeId, out Pawn apprentice))
                    continue;
                if (mentor.Map == null || mentor.Map != apprentice.Map) continue;

                bool close = mentor.Position.InHorDistOf(apprentice.Position, 12f);
                float gain = (close ? 1.15f : 0.35f) * dt;
                pair.bondProgress = Mathf.Clamp(pair.bondProgress + gain, 0f, 100f);

                apprentice.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(close ? 22f * dt : 8f * dt, true);
                var acad = gc.GetOrCreateAcademy(apprentice);
                if (acad.enrolled && !acad.graduated)
                    acad.semesterProgress = Mathf.Clamp(acad.semesterProgress + gain * 0.55f, 0f, 100f);
                if (doLiteracy)
                {
                    var lit = gc.GetOrCreateLiteracy(apprentice);
                    lit.score = Mathf.Clamp(lit.score + gain * 0.35f, 0f, 100f);
                }

                if (pair.bondProgress >= 100f)
                {
                    pair.completed = true;
                    ApplyBondHediff(mentor);
                    ApplyBondHediff(apprentice);
                    AwakeningAndControlUtil.GrantBonusSpellPoints(apprentice, 2);
                    AwakeningAndControlUtil.GrantBonusSpellPoints(mentor, 1);
                    Messages.Message("MOC_V9_Msg_MentorCompleted".Translate(mentor.LabelShortCap, apprentice.LabelShortCap),
                        apprentice, MessageTypeDefOf.PositiveEvent, false);
                }
            }
        }

        private static void ApplyBondHediff(Pawn p)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_MentoredBond");
            if (def != null && p?.health?.hediffSet != null && !p.health.hediffSet.HasHediff(def))
                p.health.AddHediff(def);
        }

        private static void SyncLiteracyHediff(Pawn p, LiteracyState lit)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ArcaneLiteracy");
            if (def == null || p?.health?.hediffSet == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (lit.score >= 20f)
            {
                if (h == null) h = p.health.AddHediff(def);
                h.Severity = Mathf.Clamp(lit.score / 100f, 0.05f, 1.0f);
            }
            else if (h != null)
            {
                p.health.RemoveHediff(h);
            }
        }

        private static void SyncBloodlineHediff(Pawn p)
        {
            var info = InspectHeredity(p);
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_BloodlineResonance");
            if (def == null || p?.health?.hediffSet == null) return;
            bool qualify = info.hasBiotechGene || info.hasMageParent;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (qualify && h == null) p.health.AddHediff(def);
            else if (!qualify && h != null) p.health.RemoveHediff(h);
        }

        // === Public Actions ===

        public static int CountAcademyBuildings(Map map)
        {
            if (map == null) return 0;
            int total = 0;
            for (int i = 0; i < AcademyBuildingDefs.Length; i++)
            {
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(AcademyBuildingDefs[i]);
                if (td != null) total += map.listerThings.ThingsOfDef(td).Count;
            }
            return total;
        }

        private static bool HasDefOnMap(Map map, string defName)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            return td != null && map.listerThings.ThingsOfDef(td).Count > 0;
        }

        public static bool TryEnrollAcademy(Pawn p, AcademyTrack track)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || p == null) return false;
            var acad = gc.GetOrCreateAcademy(p);
            acad.enrolled = true;
            acad.graduated = false;
            acad.track = track;
            if (acad.semesterProgress < 1f) acad.semesterProgress = 1f;
            Messages.Message("MOC_V9_Msg_Enrolled".Translate(p.LabelShortCap, ("MOC_V9_Track_" + track).Translate()),
                p, MessageTypeDefOf.NeutralEvent, false);
            return true;
        }

        public static bool TryTakeAcademyExam(Pawn p)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || p == null) return false;
            var acad = gc.GetOrCreateAcademy(p);
            if (!acad.enrolled || acad.semesterProgress < 80f)
            {
                Messages.Message("MOC_V9_Msg_ExamNotReady".Translate(acad.semesterProgress.ToString("0")),
                    p, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            float lit = gc.GetOrCreateLiteracy(p).score;
            int intel = p.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0;
            float chance = Mathf.Clamp(0.45f + intel * 0.03f + lit * 0.003f, 0.45f, 0.98f);
            if (Rand.Chance(chance))
            {
                acad.graduated = true;
                acad.enrolled = false;
                acad.termsCompleted++;
                acad.semesterProgress = 100f;

                HediffDef gradDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_AcademyGraduate");
                if (gradDef != null && p.health?.hediffSet != null && !p.health.hediffSet.HasHediff(gradDef))
                    p.health.AddHediff(gradDef);
                if (ConcordanceDefOf.MOC_LicensedMage != null && p.health?.hediffSet != null && !p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_LicensedMage))
                    p.health.AddHediff(ConcordanceDefOf.MOC_LicensedMage);

                AwakeningAndControlUtil.GrantBonusSpellPoints(p, 2);
                Messages.Message("MOC_V9_Msg_Graduated".Translate(p.LabelShortCap, ("MOC_V9_Track_" + acad.track).Translate()),
                    p, MessageTypeDefOf.PositiveEvent, false);
                return true;
            }
            else
            {
                acad.semesterProgress = Mathf.Max(50f, acad.semesterProgress - 15f);
                Messages.Message("MOC_V9_Msg_ExamFailed".Translate(p.LabelShortCap), p, MessageTypeDefOf.NegativeEvent, false);
                return false;
            }
        }

        public static bool TryAssignMentor(Pawn mentor, Pawn apprentice)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || mentor == null || apprentice == null || mentor == apprentice) return false;
            var mCore = mentor.TryGetComp<CompManaCore>();
            bool qualified = (mCore != null && mCore.Stage >= 2) ||
                             gc.GetOrCreateAcademy(mentor).graduated;
            if (!qualified)
            {
                Messages.Message("MOC_V9_Msg_MentorNotQualified".Translate(mentor.LabelShortCap),
                    mentor, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            if (gc.mentorPairs == null) gc.mentorPairs = new List<MentorPairRecord>();
            for (int i = gc.mentorPairs.Count - 1; i >= 0; i--)
            {
                if (gc.mentorPairs[i].apprenticeId == apprentice.thingIDNumber && !gc.mentorPairs[i].completed)
                    gc.mentorPairs.RemoveAt(i);
            }
            gc.mentorPairs.Add(new MentorPairRecord
            {
                mentorId = mentor.thingIDNumber,
                apprenticeId = apprentice.thingIDNumber,
                bondProgress = 0f,
                completed = false
            });
            Messages.Message("MOC_V9_Msg_MentorAssigned".Translate(mentor.LabelShortCap, apprentice.LabelShortCap),
                apprentice, MessageTypeDefOf.NeutralEvent, false);
            return true;
        }

        public static MentorPairRecord FindActivePairForApprentice(GameComponent_ConcordanceV9 gc, Pawn apprentice)
        {
            if (gc?.mentorPairs == null || apprentice == null) return null;
            for (int i = 0; i < gc.mentorPairs.Count; i++)
            {
                var r = gc.mentorPairs[i];
                if (r != null && !r.completed && r.apprenticeId == apprentice.thingIDNumber) return r;
            }
            return null;
        }

        public static bool TryStudySession(Pawn p)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || p?.Map == null) return false;
            bool freeCopy = HasDefOnMap(p.Map, "MOC_LibraryCopier") || HasDefOnMap(p.Map, "MOC_ScrollTechniqueCabinet");
            if (!freeCopy && !ConsumeSilver(p.Map, 20))
            {
                Messages.Message("MOC_V9_Msg_NotEnoughSilver".Translate(20), p, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            var lit = gc.GetOrCreateLiteracy(p);
            float gain = freeCopy ? 14f : 9f;
            lit.score = Mathf.Clamp(lit.score + gain, 0f, 100f);
            lit.studySessions++;
            p.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(120f, true);
            SyncLiteracyHediff(p, lit);

            var acad = gc.GetOrCreateAcademy(p);
            if (acad.enrolled && !acad.graduated)
                acad.semesterProgress = Mathf.Clamp(acad.semesterProgress + 8f, 0f, 100f);

            Messages.Message("MOC_V9_Msg_StudyDone".Translate(p.LabelShortCap, lit.score.ToString("0")),
                p, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TryAwakenViaPath(Pawn target, AwakeningPathKind path)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || target == null) return false;
            if (AwakeningAndControlUtil.IsAlreadyMage(target))
            {
                Messages.Message("MOC_V9_Msg_AlreadyMage".Translate(target.LabelShortCap),
                    target, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            Map map = target.Map;
            string sourceKey = ("MOC_V9_Awk_" + path);
            bool ok = false;

            switch (path)
            {
                case AwakeningPathKind.AcademyInitiation:
                    if (CountAcademyBuildings(map) == 0)
                    {
                        Messages.Message("MOC_V9_Msg_NeedAcademy".Translate(), target, MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    ok = AwakeningAndControlUtil.LegalAwaken(target, 1, 12f, 0.05f, null, false, sourceKey);
                    break;

                case AwakeningPathKind.MeditationEnlightenment:
                    if ((target.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0) < 4)
                    {
                        Messages.Message("MOC_V9_Msg_NeedIntel".Translate(4), target, MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    ok = AwakeningAndControlUtil.LegalAwaken(target, 1, 16f, 0f, null, false, sourceKey);
                    break;

                case AwakeningPathKind.CrystalResonance:
                    if (!ConsumeSilver(map, 60))
                    {
                        Messages.Message("MOC_V9_Msg_NotEnoughSilver".Translate(60), target, MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    ok = AwakeningAndControlUtil.LegalAwaken(target, 2, 18f, 0f, null, true, sourceKey);
                    break;

                case AwakeningPathKind.AlchemicalElixir:
                    if (!ConsumeThing(map, "MO_Heartmoss", 3) || !ConsumeThing(map, "MO_Manabloom", 2))
                    {
                        Messages.Message("MOC_V9_Msg_NeedHerbs".Translate(), target, MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    ok = AwakeningAndControlUtil.IllegalAwaken(target, 2, 0.25f, 0.25f, true, false, null,
                        ConcordanceDefOf.MOC_AwakeningRecoil, 0.35f, sourceKey);
                    break;

                case AwakeningPathKind.NearDeathCrisis:
                    if ((target.health?.summaryHealth?.SummaryHealthPercent ?? 1f) > 0.85f)
                    {
                        Messages.Message("MOC_V9_Msg_NeedWounded".Translate(), target, MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    ok = AwakeningAndControlUtil.IllegalAwaken(target, 2, 0.1f, 0.30f, true, false, null,
                        ConcordanceDefOf.MOC_CoreFracture, 0.40f, sourceKey);
                    break;

                case AwakeningPathKind.StormLightning:
                    bool storm = map?.weatherManager != null && map.weatherManager.RainRate > 0.20f;
                    if (!storm)
                    {
                        Messages.Message("MOC_V9_Msg_NeedRain".Translate(), target, MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    ok = AwakeningAndControlUtil.LegalAwaken(target, 2, 14f, 0f, "Weather", false, sourceKey);
                    break;

                case AwakeningPathKind.DreamVision:
                    ok = AwakeningAndControlUtil.LegalAwaken(target, 1, 20f, 0f, "Dream", false, sourceKey);
                    break;

                case AwakeningPathKind.MentorAwakening:
                    bool hasMentor = false;
                    var mages = gc.GetColonyMagesCached();
                    for (int i = 0; i < mages.Count; i++)
                    {
                        if (mages[i] != target && (mages[i].TryGetComp<CompManaCore>()?.Stage ?? 0) >= 2)
                        {
                            hasMentor = true;
                            break;
                        }
                    }
                    if (!hasMentor)
                    {
                        Messages.Message("MOC_V9_Msg_NeedMentorOnMap".Translate(), target, MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    ok = AwakeningAndControlUtil.LegalAwaken(target, 2, 10f, 0.05f, null, false, sourceKey);
                    break;

                case AwakeningPathKind.ForbiddenVoidPact:
                    ok = AwakeningAndControlUtil.IllegalAwaken(target, 3, 1.0f, 0.45f, true, true, null,
                        ConcordanceDefOf.MOC_AbyssalDebt, 0.50f, sourceKey);
                    break;

                case AwakeningPathKind.BloodlineCatalyst:
                    var info = InspectHeredity(target);
                    if (!info.hasBiotechGene && !info.hasMageParent)
                    {
                        Messages.Message("MOC_V9_Msg_NeedBloodline".Translate(), target, MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    ok = AwakeningAndControlUtil.LegalAwaken(target, 2, 8f, 0.05f, info.geneAffinity, false, sourceKey);
                    break;

                case AwakeningPathKind.RunicRitual:
                    if (!HasDefOnMap(map, "MOC_ContourNode"))
                    {
                        Messages.Message("MOC_V9_Msg_NeedContourNode".Translate(), target, MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    ok = AwakeningAndControlUtil.LegalAwaken(target, 2, 16f, 0f, "Runes", false, sourceKey);
                    break;

                case AwakeningPathKind.AnomalyExposure:
                    if (!ConcordanceV9DLC.HasAnomaly)
                    {
                        Messages.Message("MOC_V9_Msg_NeedAnomalyDlc".Translate(), target, MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    ok = AwakeningAndControlUtil.IllegalAwaken(target, 3, 0.55f, 0.50f, true, true, null,
                        DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ChannelBurn"), 0.30f, sourceKey);
                    break;
            }

            if (ok)
            {
                var rec = gc.GetOrCreateAwakening(target);
                rec.path = path;
                rec.recorded = true;
                rec.awakenedTick = Find.TickManager?.TicksGame ?? 0;
                gc.InvalidateMageCache();
                Messages.Message("MOC_V9_Msg_AwakenedByPath".Translate(target.LabelShortCap, sourceKey.Translate()),
                    target, MessageTypeDefOf.PositiveEvent, false);
            }
            return ok;
        }

        // === Mechanic 20: Heredity & Biotech MagicGenes ===
        public static HeredityInfo InspectHeredity(Pawn p)
        {
            var info = new HeredityInfo();
            if (p == null) return info;

            if (ConcordanceV9DLC.HasBiotech && p.genes != null)
            {
                MagicGenes.Read(p, out bool gm, out string gAff);
                info.hasBiotechGene = gm;
                info.geneAffinity = gAff;
                var genes = p.genes.GenesListForReading;
                if (genes != null)
                {
                    for (int i = 0; i < genes.Count; i++)
                        if (MagicGenes.IsMagic(genes[i].def)) info.magicGeneCount++;
                }
            }

            int gen = 1;
            var rels = p.relations?.DirectRelations;
            if (rels != null)
            {
                for (int i = 0; i < rels.Count; i++)
                {
                    var rel = rels[i];
                    if (rel?.def == PawnRelationDefOf.Parent && rel.otherPawn != null)
                    {
                        var pc = rel.otherPawn.TryGetComp<CompManaCore>();
                        if (pc != null && pc.IsMage)
                        {
                            info.hasMageParent = true;
                            gen = 2;
                        }
                    }
                }
            }
            info.generationHint = gen;
            return info;
        }

        /// <summary>Matches real MANA ODYSSEY MagicGenes_Inherit rules: 50% one parent, 100% both parents.</summary>
        public static float EstimateChildMagicChance(Pawn parentA, Pawn parentB)
        {
            if (parentA == null || parentB == null || parentA == parentB) return 0f;
            var hA = InspectHeredity(parentA);
            var hB = InspectHeredity(parentB);
            bool mA = hA.hasBiotechGene || (parentA.TryGetComp<CompManaCore>()?.IsMage == true);
            bool mB = hB.hasBiotechGene || (parentB.TryGetComp<CompManaCore>()?.IsMage == true);
            if (hA.hasBiotechGene && hB.hasBiotechGene) return 1.0f;
            if (hA.hasBiotechGene || hB.hasBiotechGene) return 0.50f;
            if (mA && mB) return 0.35f;
            if (mA || mB) return 0.15f;
            return 0.0f;
        }

        private static bool ConsumeSilver(Map map, int count) => ConsumeThingDef(map, ThingDefOf.Silver, count);

        private static bool ConsumeThing(Map map, string defName, int count)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            return td != null && ConsumeThingDef(map, td, count);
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
