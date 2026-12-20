using System;
using System.Collections.Generic;
using ManaOdyssey.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    /// <summary>Stage 12: 10 colony arcane doctrines.</summary>
    public enum ColonyDoctrineKind
    {
        None = 0,
        AcademicOrder = 1,
        GuildIndustry = 2,
        ArcanePeace = 3,
        WarCollege = 4,
        LivingNature = 5,
        ShadowVeil = 6,
        CivicLaw = 7,
        DreamCommunion = 8,
        StarExploration = 9,
        PureAscension = 10
    }

    /// <summary>Stage 12: 6 hybrid syntheses formed from paired doctrines.</summary>
    public enum DoctrineHybridKind
    {
        None = 0,
        TechnoMagi = 1,       // AcademicOrder + GuildIndustry
        PhilosopherKings = 2, // AcademicOrder + CivicLaw
        AstralNomads = 3,     // StarExploration + PureAscension
        DreamWardens = 4,     // LivingNature + DreamCommunion
        ShadowLegislators = 5,// ShadowVeil + CivicLaw
        SolarConcord = 6      // ArcanePeace + WarCollege
    }

    /// <summary>Stage 12: 20 active mage professions.</summary>
    public enum MageProfessionKind
    {
        None = 0,
        CoreSurgeon = 1,
        SpellWeaver = 2,
        RuneScribe = 3,
        GolemEngineer = 4,
        LeyTechnician = 5,
        ArtifactKeeper = 6,
        AcademyMentor = 7,
        DuelChampion = 8,
        DomainArchitect = 9,
        SpellInterceptor = 10,
        Inquisitor = 11,
        CouncilEnvoy = 12,
        BeastTamer = 13,
        DreamGuide = 14,
        FamiliarBinder = 15,
        PocketCurator = 16,
        PortalNavigator = 17,
        RelicDecoder = 18,
        AlchemicalTrader = 19,
        CodexMaster = 20
    }

    public class PawnProfessionRecord : IExposable
    {
        public int pawnId = -1;
        public MageProfessionKind profession = MageProfessionKind.None;
        public int masteryXp = 0;
        public int Rank => masteryXp >= 200 ? 3 : masteryXp >= 80 ? 2 : 1;

        public void ExposeData()
        {
            Scribe_Values.Look(ref pawnId, "pawnId", -1);
            Scribe_Values.Look(ref profession, "profession", MageProfessionKind.None);
            Scribe_Values.Look(ref masteryXp, "masteryXp", 0);
        }
    }

    /// <summary>
    /// Stage 12 (alpha.11): 10 Colony Doctrines + 6 Hybrid Syntheses + 20 Active Mage Professions
    /// + active runtime bonuses for the 8 Cross-DLC synergies.
    /// </summary>
    public static class ConcordanceV9Society
    {
        public static DoctrineHybridKind ComputeHybrid(ColonyDoctrineKind a, ColonyDoctrineKind b)
        {
            if (a == ColonyDoctrineKind.None || b == ColonyDoctrineKind.None || a == b)
                return DoctrineHybridKind.None;
            bool Has(ColonyDoctrineKind k) => a == k || b == k;
            if (Has(ColonyDoctrineKind.AcademicOrder) && Has(ColonyDoctrineKind.GuildIndustry)) return DoctrineHybridKind.TechnoMagi;
            if (Has(ColonyDoctrineKind.AcademicOrder) && Has(ColonyDoctrineKind.CivicLaw)) return DoctrineHybridKind.PhilosopherKings;
            if (Has(ColonyDoctrineKind.StarExploration) && Has(ColonyDoctrineKind.PureAscension)) return DoctrineHybridKind.AstralNomads;
            if (Has(ColonyDoctrineKind.LivingNature) && Has(ColonyDoctrineKind.DreamCommunion)) return DoctrineHybridKind.DreamWardens;
            if (Has(ColonyDoctrineKind.ShadowVeil) && Has(ColonyDoctrineKind.CivicLaw)) return DoctrineHybridKind.ShadowLegislators;
            if (Has(ColonyDoctrineKind.ArcanePeace) && Has(ColonyDoctrineKind.WarCollege)) return DoctrineHybridKind.SolarConcord;
            return DoctrineHybridKind.None;
        }

        public static PawnProfessionRecord GetProfession(GameComponent_ConcordanceV9 gc, Pawn p)
        {
            if (gc?.pawnProfessions == null || p == null) return null;
            for (int i = 0; i < gc.pawnProfessions.Count; i++)
                if (gc.pawnProfessions[i] != null && gc.pawnProfessions[i].pawnId == p.thingIDNumber)
                    return gc.pawnProfessions[i];
            return null;
        }

        public static void SetDoctrine(GameComponent_ConcordanceV9 gc, ColonyDoctrineKind primary, ColonyDoctrineKind secondary)
        {
            if (gc == null) return;
            gc.primaryDoctrine = primary;
            gc.secondaryDoctrine = secondary == primary ? ColonyDoctrineKind.None : secondary;
            DoctrineHybridKind hyb = ComputeHybrid(gc.primaryDoctrine, gc.secondaryDoctrine);
            if (hyb != DoctrineHybridKind.None)
            {
                Messages.Message("MOC_V9_Doc_HybridActive".Translate(("MOC_V9_Hyb_" + hyb).Translate()),
                    MessageTypeDefOf.PositiveEvent, false);
            }
        }

        public static void AssignProfession(GameComponent_ConcordanceV9 gc, Pawn p, MageProfessionKind prof)
        {
            if (gc == null || p == null) return;
            if (gc.pawnProfessions == null) gc.pawnProfessions = new List<PawnProfessionRecord>();
            var rec = GetProfession(gc, p);
            if (rec == null)
            {
                rec = new PawnProfessionRecord { pawnId = p.thingIDNumber, profession = prof, masteryXp = 10 };
                gc.pawnProfessions.Add(rec);
            }
            else
            {
                rec.profession = prof;
                rec.masteryXp = Mathf.Max(rec.masteryXp, 10);
            }
            HediffDef pDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ProfessionMastery");
            if (pDef != null && prof != MageProfessionKind.None)
                EnsureHediff(p, pDef, rec.Rank == 3 ? 0.90f : rec.Rank == 2 ? 0.55f : 0.15f);
            Messages.Message("MOC_V9_Prof_Assigned".Translate(p.LabelShortCap, ("MOC_V9_Prof_" + prof).Translate()),
                p, MessageTypeDefOf.TaskCompletion, false);
        }

        public static void ProcessRareTick(GameComponent_ConcordanceV9 gc, ConcordanceV9Settings cfg, List<Pawn> mages, int rareTicks)
        {
            if (gc == null || cfg == null || rareTicks <= 0) return;

            bool doSoc = cfg.IsModuleActive(ConcordanceV9Module.DoctrinesAndProfessions);
            bool doDlc = cfg.IsModuleActive(ConcordanceV9Module.CrossDLCSynergies);
            if (!doSoc && !doDlc) return;

            // Runtime bonus from active Cross-DLC synergies
            if (doDlc)
            {
                int synCount = ConcordanceV9DLC.ActiveSynergyCount();
                if (synCount > 0)
                    gc.manaGridEnergy = Mathf.Min(gc.manaGridCapacity, gc.manaGridEnergy + synCount * 0.25f);
            }

            if (!doSoc) return;

            DoctrineHybridKind hybrid = ComputeHybrid(gc.primaryDoctrine, gc.secondaryDoctrine);
            HediffDef docDef = gc.primaryDoctrine != ColonyDoctrineKind.None
                ? DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_DoctrineBuff")
                : null;
            HediffDef profDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ProfessionMastery");

            if (gc.primaryDoctrine == ColonyDoctrineKind.GuildIndustry || hybrid == DoctrineHybridKind.TechnoMagi)
                gc.manaGridEnergy = Mathf.Min(gc.manaGridCapacity, gc.manaGridEnergy + 0.9f);
            if (gc.primaryDoctrine == ColonyDoctrineKind.AcademicOrder || hybrid == DoctrineHybridKind.PhilosopherKings)
                V7Reflect.BoostCurrentResearch(1.2f, mages != null && mages.Count > 0 ? mages[0] : null);

            if (mages == null) return;
            for (int i = 0; i < mages.Count; i++)
            {
                Pawn p = mages[i];
                if (p == null || p.Dead || !p.Spawned) continue;

                if (docDef != null)
                    EnsureHediff(p, docDef, hybrid != DoctrineHybridKind.None ? 0.75f : 0.25f);

                var pr = GetProfession(gc, p);
                if (pr != null && pr.profession != MageProfessionKind.None)
                {
                    pr.masteryXp = Mathf.Min(300, pr.masteryXp + 1);
                    if (profDef != null)
                        EnsureHediff(p, profDef, pr.Rank == 3 ? 0.90f : pr.Rank == 2 ? 0.55f : 0.15f);

                    switch (pr.profession)
                    {
                        case MageProfessionKind.LeyTechnician:
                        case MageProfessionKind.GolemEngineer:
                            gc.manaGridEnergy = Mathf.Min(gc.manaGridCapacity, gc.manaGridEnergy + 0.35f * pr.Rank);
                            break;
                        case MageProfessionKind.RuneScribe:
                        case MageProfessionKind.RelicDecoder:
                        case MageProfessionKind.CodexMaster:
                            V7Reflect.BoostCurrentResearch(0.45f * pr.Rank, p);
                            break;
                        case MageProfessionKind.AcademyMentor:
                        case MageProfessionKind.SpellWeaver:
                            var lit = gc.GetOrCreateLiteracy(p);
                            if (lit != null) lit.xp = Mathf.Min(500, lit.xp + 1);
                            break;
                        case MageProfessionKind.DreamGuide:
                        case MageProfessionKind.FamiliarBinder:
                            var cast = p.TryGetComp<CompManaCast>();
                            if (cast != null) cast.SetMana(Mathf.Min(cast.MaxMana, cast.Mana + 0.6f * pr.Rank));
                            break;
                    }
                }
            }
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
            else
            {
                h.Severity = sev;
            }
        }
    }
}
